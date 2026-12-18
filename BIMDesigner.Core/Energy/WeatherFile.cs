using System.Globalization;
using System.Text.RegularExpressions;
using BIMDesigner.Core.Rendering;

namespace BIMDesigner.Core.Energy;

/// <summary>
/// An hour of a weather year, as an EnergyPlus weather file gives it: the air's temperature and dew point, °C, at the hour's end; its
/// pressure, Pa; the long-wave radiation down from the sky, W/m² on the level; the sun's on the level, straight at it and from the rest of
/// the sky over the hour before, W/m²; where the wind is from, degrees from north, and its speed, m/s, 10 m up at the weather station.
/// </summary>
public readonly record struct WeatherHour(
    int Month, int Day, int Hour, double DryBulb, double DewPoint, double Pressure, double Infrared, double Global, double Normal, double Diffuse, double WindFrom, double WindSpeed);

/// <summary>A weather file that could not be read, and why, as the user is told it.</summary>
public sealed class WeatherFileException : Exception
{
    public WeatherFileException(string message) : base(message)
    {
    }
}

/// <summary>
/// A year of hourly weather from an EnergyPlus weather file (.epw): the place it is for and its 8,760 hours, by the clock's standard time
/// there - Greenwich Mean Time for the UK, all year. A leap year's 29 February is left out.
///
/// The hour's end is the time its temperatures are of; its sun is the hour's before it. Where the file leaves one of the sun's three
/// figures out it is found from the other two; where it leaves out the sky's long-wave radiation, from the dew point and the cloud (Clark and
/// Allen's clear sky, Walton's cloud). A gap in the temperatures, the pressure or the wind is filled from the hour before.
/// </summary>
public sealed partial class WeatherFile
{
    /// <summary>The hours of the year.</summary>
    public const int Hours = 8760;

    private WeatherFile(string name, string place, string source, double latitude, double longitude, double offset, double elevation, WeatherHour[] hours)
    {
        (Name, Place, Source, Latitude, Longitude, UtcOffset, Elevation, Year) = (name, place, source, latitude, longitude, offset, elevation, hours);
        MeanTemperature = hours.Average(hour => hour.DryBulb);
        MeanPressure = hours.Average(hour => hour.Pressure);
    }

    /// <summary>The file's name, without its folder.</summary>
    public string Name { get; }

    /// <summary>The place, as the file says it - by its latitude and longitude where it gives no name.</summary>
    public string Place { get; }

    /// <summary>Where its data is from, as the file says it.</summary>
    public string Source { get; }

    public double Latitude { get; }

    public double Longitude { get; }

    /// <summary>The place's standard time, hours ahead of Greenwich.</summary>
    public double UtcOffset { get; }

    /// <summary>Metres over the sea.</summary>
    public double Elevation { get; }

    public IReadOnlyList<WeatherHour> Year { get; }

    /// <summary>The year's mean air temperature, °C.</summary>
    public double MeanTemperature { get; }

    /// <summary>The year's mean air pressure, Pa.</summary>
    public double MeanPressure { get; }

    /// <summary>The year's warmest hour, °C.</summary>
    public double Warmest => Year.Max(hour => hour.DryBulb);

    [GeneratedRegex(@"DSY\s*_?\s*1(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex FirstSummer();

    [GeneratedRegex(@"2020s?\s*_?\s*High\s*_?\s*50(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Twenties();

    /// <summary>
    /// Whether it is the weather CIBSE's TM59 (2017) asks for by its name: design summer year 1 for the 2020s, high emissions, 50th percentile -
    /// CIBSE names its files for it, "London_LHR_DSY1_2020High50.epw".
    /// </summary>
    public bool IsDesignSummer => Named(Name) || Named($"{Place} {Source}");

    private static bool Named(string text) => FirstSummer().IsMatch(text) && Twenties().IsMatch(text);

    /// <summary>Reads a weather file; a <see cref="WeatherFileException"/> says what is wrong with one that cannot be.</summary>
    public static WeatherFile Read(string path)
    {
        var name = Path.GetFileName(path);
        try
        {
            return Parse(name, File.ReadLines(path));
        }
        catch (Exception problem) when (problem is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new WeatherFileException($"The weather file {name} is not where it was. Choose it again.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            throw new WeatherFileException($"The weather file {name} could not be opened: {problem.Message}");
        }
    }

    /// <summary>Reads a weather file's lines.</summary>
    public static WeatherFile Parse(string name, IEnumerable<string> lines)
    {
        static double Number(IReadOnlyList<string> fields, int at) =>
            at < fields.Count && double.TryParse(fields[at].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

        string[]? location = null;
        var data = false;
        var hours = new List<WeatherHour>(Hours);
        var (sun, clouds, sky) = (new List<(double Global, double Normal, double Diffuse)>(Hours), new List<double>(Hours), new List<double>(Hours));
        double temperature = double.NaN, dew = double.NaN, pressure = double.NaN, from = 0, speed = 0;
        var line = 0;
        foreach (var text in lines)
        {
            line++;
            if (location is null)
            {
                if (line > 20) break;
                if (text.TrimStart('\uFEFF').StartsWith("LOCATION", StringComparison.OrdinalIgnoreCase)) location = text.Split(',');
                continue;
            }

            if (!data)
            {
                data = text.StartsWith("DATA PERIODS", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (string.IsNullOrWhiteSpace(text)) continue;
            var fields = text.Split(',');
            var (month, day, hour) = (Number(fields, 1), Number(fields, 2), Number(fields, 3));
            if (fields.Length < 22 || double.IsNaN(month) || double.IsNaN(day) || double.IsNaN(hour))
                throw new WeatherFileException($"Line {line:N0} of the weather file {name} does not read as an hour of weather.");
            if (month == 2 && day == 29) continue;

            // Each figure's own number for "missing", by the format; a gap takes the hour before's.
            static double Or(double value, double missing, double before) => double.IsNaN(value) || value >= missing ? before : value;
            temperature = Or(Number(fields, 6), 99.9, temperature);
            dew = Or(Number(fields, 7), 99.9, dew);
            pressure = Or(Number(fields, 9), 999999, pressure) is > 30000 and var read ? read : pressure;
            (from, speed) = (Or(Number(fields, 20), 999, from), Or(Number(fields, 21), 999, speed));
            static double Sun(double value) => double.IsNaN(value) || value >= 9999 ? double.NaN : Math.Max(0, value);
            sky.Add(Number(fields, 12) is > 0 and < 9999 and var down ? down : double.NaN);
            sun.Add((Sun(Number(fields, 13)), Sun(Number(fields, 14)), Sun(Number(fields, 15))));
            clouds.Add(Number(fields, 23) is >= 0 and <= 10 and var opaque ? opaque : Number(fields, 22) is >= 0 and <= 10 and var cover ? cover : 5);
            hours.Add(new WeatherHour((int)month, (int)day, (int)hour, temperature, dew, pressure, 0, 0, 0, 0, from, speed));
        }

        if (location is null) throw new WeatherFileException($"{name} is not an EnergyPlus weather file: it has no LOCATION line at its top.");
        var (latitude, longitude, offset, elevation) = (Number(location, 6), Number(location, 7), Number(location, 8), Number(location, 9));
        if (double.IsNaN(latitude) || double.IsNaN(longitude) || Math.Abs(latitude) > 90 || Math.Abs(longitude) > 180)
            throw new WeatherFileException($"The weather file {name} does not give its place's latitude and longitude.");
        if (hours.Count != Hours)
            throw new WeatherFileException($"The weather file {name} holds {hours.Count:N0} hours, not a year of 8,760 one after another.");
        if (hours.Any(hour => double.IsNaN(hour.DryBulb)))
            throw new WeatherFileException($"The weather file {name} gives no air temperature at its start.");
        for (var i = 0; i < Hours; i++)
            if (hours[i].Hour != i % 24 + 1)
                throw new WeatherFileException($"The weather file {name} is not a year of hours one after another: {hours[i].Day}/{hours[i].Month} has hour {hours[i].Hour} where {i % 24 + 1} should be.");
        if (double.IsNaN(offset)) offset = Math.Round(longitude / 15);

        var start = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-offset);
        var year = new WeatherHour[Hours];
        for (var i = 0; i < Hours; i++)
        {
            var hour = hours[i];
            var altitude = SunPosition.Of(latitude, longitude, start.AddHours(i + 0.5)).Altitude;
            var (global, normal, diffuse) = Whole(sun[i], altitude);
            var dewPoint = double.IsNaN(hour.DewPoint) ? hour.DryBulb - 5 : hour.DewPoint;
            var level = double.IsNaN(hour.Pressure) ? 101325 * Math.Pow(1 - 2.25577e-5 * (double.IsNaN(elevation) ? 0 : elevation), 5.2559) : hour.Pressure;
            year[i] = hour with
            {
                DewPoint = dewPoint, Pressure = level, Global = global, Normal = normal, Diffuse = diffuse,
                Infrared = double.IsNaN(sky[i]) ? FromSky(hour.DryBulb, dewPoint, clouds[i]) : sky[i]
            };
        }

        string Said(int at) => at < location.Length ? location[at].Trim() : string.Empty;
        var place = string.Join(", ", new[] { Said(1), Said(3) }.Where(part => part.Length > 0 && part != "-" && !part.Equals("unknown", StringComparison.OrdinalIgnoreCase)));
        if (place.Length == 0) place = string.Create(CultureInfo.InvariantCulture, $"{Math.Abs(latitude):0.00}° {(latitude < 0 ? "S" : "N")}, {Math.Abs(longitude):0.00}° {(longitude < 0 ? "W" : "E")}");
        return new WeatherFile(name, place, Said(4), latitude, longitude, offset, double.IsNaN(elevation) ? 0 : elevation, year);
    }

    /// <summary>The sun's three figures, one that is missing found from the other two - and the sky's share of the sun on the level, where that is all there is, by Erbs, Klein and Duffie.</summary>
    private static (double Global, double Normal, double Diffuse) Whole((double Global, double Normal, double Diffuse) read, double altitude)
    {
        var (global, normal, diffuse) = read;
        var up = Math.Sin(Math.Max(0, altitude) * Math.PI / 180);
        if (double.IsNaN(global)) global = double.IsNaN(diffuse) ? 0 : diffuse + (double.IsNaN(normal) ? 0 : normal * up);
        if (double.IsNaN(diffuse))
        {
            if (double.IsNaN(normal))
            {
                var clear = up > 0.02 ? Math.Clamp(global / (1367 * up), 0, 1) : 0;
                var share = clear <= 0.22 ? 1 - 0.09 * clear
                    : clear <= 0.8 ? 0.9511 - 0.1604 * clear + 4.388 * clear * clear - 16.638 * Math.Pow(clear, 3) + 12.336 * Math.Pow(clear, 4)
                    : 0.165;
                diffuse = global * share;
            }
            else diffuse = Math.Max(0, global - normal * up);
        }

        if (double.IsNaN(normal)) normal = up > 0.02 ? Math.Clamp((global - diffuse) / up, 0, 1100) : 0;
        return (global, normal, diffuse);
    }

    /// <summary>The long-wave radiation down from the sky, W/m², from the air's temperature and dew point, °C, and the cloud in tenths.</summary>
    private static double FromSky(double temperature, double dew, double cloud)
    {
        var clear = 0.787 + 0.764 * Math.Log((dew + 273.15) / 273);
        return clear * (1 + 0.0224 * cloud - 0.0035 * cloud * cloud + 0.00028 * cloud * cloud * cloud) * ThermalModel.Boltzmann * Math.Pow(temperature + 273.15, 4);
    }
}
