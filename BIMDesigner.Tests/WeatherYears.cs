using System.Globalization;
using System.IO.Compression;
using BIMDesigner.Core.Energy;

namespace BIMDesigner.Tests;

/// <summary>Weather for the tests: Denver's typical year, which ASHRAE Standard 140's buildings are run through, and years made up to be worked out by hand.</summary>
internal static class WeatherYears
{
    private static readonly Lazy<WeatherFile> DenverYear = new(() =>
    {
        using var packed = typeof(WeatherYears).Assembly.GetManifestResourceStream("Denver-TMY3.epw.gz")!;
        using var reader = new StreamReader(new GZipStream(packed, CompressionMode.Decompress));
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return WeatherFile.Parse("Denver-TMY3.epw", lines);
    });

    public static WeatherFile Denver => DenverYear.Value;

    /// <summary>An hour as a file writes it: its day, its hour from 1 to 24, and what is said of it - missing where nothing is.</summary>
    public static string Line(DateTime day, int hour, double dry = 99.9, double dew = 99.9, double pressure = 101325, double infrared = 9999, double global = 0, double normal = 0, double diffuse = 0, double from = 0, double speed = 0, double cloud = 0) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{day.Year},{day.Month},{day.Day},{hour},0,,{dry},{dew},50,{pressure},0,0,{infrared},{global},{normal},{diffuse},0,0,0,0,{from},{speed},{cloud},{cloud}");

    /// <summary>A file's lines, its hours each said by its number in the year.</summary>
    public static List<string> Lines(Func<int, DateTime, int, string> say, int year = 2021, string location = "LOCATION,Testford,-,GBR,Made up,000000,51.50,0.00,0.0,10.0")
    {
        var lines = new List<string> { location, "COMMENTS 1,Made up for a test", "DATA PERIODS,1,1,Data,Sunday,1/1,12/31" };
        var start = new DateTime(year, 1, 1);
        var days = DateTime.IsLeapYear(year) ? 366 : 365;
        for (var i = 0; i < days * 24; i++) lines.Add(say(i, start.AddDays(i / 24), i % 24 + 1));
        return lines;
    }

    /// <summary>A year with no sun and no wind, at one temperature, the sky as warm as the air.</summary>
    public static WeatherFile Still(double temperature, string name = "Still.epw", double wind = 0) => Made((_, _) => temperature, name, wind);

    /// <summary>A year with no sun, its temperature by the day and the hour from nought, the sky as warm as the air.</summary>
    public static WeatherFile Made(Func<int, int, double> temperature, string name = "Made.epw", double wind = 0) => WeatherFile.Parse(name, Lines((i, day, hour) =>
    {
        var now = temperature(i / 24, i % 24);
        return Line(day, hour, now, now - 5, infrared: ThermalModel.Boltzmann * Math.Pow(now + 273.15, 4), speed: wind);
    }));
}
