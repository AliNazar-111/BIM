using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Rendering;

namespace BIMDesigner.Tests;

/// <summary>A year of weather read from an EnergyPlus file, what it leaves out found from what it says, and the sun and the sky it gives on a surface.</summary>
public class WeatherFileTests
{
    [Fact]
    public void AYearOfWeatherIsReadFromItsFile()
    {
        var denver = WeatherYears.Denver;
        Assert.Equal(WeatherFile.Hours, denver.Year.Count);
        Assert.Contains("Denver", denver.Place, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(-7, denver.UtcOffset);
        Assert.Equal(1650, denver.Elevation, 0);

        // Its sun on the level over the year, as ASHRAE 140's programs have it: 1,663 to 1,670 kWh/m².
        Assert.InRange(denver.Year.Sum(hour => hour.Global) / 1000, 1660, 1672);

        // A leap year's 29 February is left out; a place with no name is said by where it is.
        var leap = WeatherFile.Parse("leap.epw", WeatherYears.Lines((i, day, hour) => WeatherYears.Line(day, hour, i / 24), 2024, "LOCATION,unknown,-,unknown,x,0,51.50,-0.25,0.0,10.0"));
        Assert.Equal(WeatherFile.Hours, leap.Year.Count);
        Assert.Equal((2, 28), (leap.Year[58 * 24].Month, leap.Year[58 * 24].Day));
        Assert.Equal((3, 1, 60.0), (leap.Year[59 * 24].Month, leap.Year[59 * 24].Day, leap.Year[59 * 24].DryBulb));
        Assert.Equal("51.50° N, 0.25° W", leap.Place);
    }

    [Fact]
    public void WhatAFileLeavesOutIsFoundFromWhatItSays()
    {
        // 20 °C, its dew point 10: a clear sky's emissivity is 0.787 + 0.764·ln(283.15 / 273) = 0.8149, of 418.7 W/m² is 341.2; under full cloud 1.154 of it, 393.8.
        var clear = WeatherFile.Parse("a.epw", WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 20, 10)));
        Assert.Equal(341.2, clear.Year[0].Infrared, 1);
        var cloudy = WeatherFile.Parse("a.epw", WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 20, 10, cloud: 10)));
        Assert.Equal(393.8, cloudy.Year[0].Infrared, 1);

        // At noon on the longest day, 500 W/m² on the level and 400 straight at the sun, 61.4° up at half past twelve: the sky gives 500 - 400·sin 61.4 = 149.
        var noon = 171 * 24 + 12;
        var sunny = WeatherFile.Parse("a.epw", WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 20, 10, global: hour == 13 ? 500 : 0, normal: hour == 13 ? 400 : 0, diffuse: hour == 13 ? 9999 : 0)));
        Assert.Equal(149, sunny.Year[noon].Diffuse, 0);

        // Given the sky's and not the sun's: the same sum the other way.
        var other = WeatherFile.Parse("a.epw", WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 20, 10, global: hour == 13 ? 500 : 0, normal: 9999, diffuse: hour == 13 ? 148.8 : 0)));
        Assert.Equal(400, other.Year[noon].Normal, 0);

        // A gap takes the hour before's.
        var gap = WeatherFile.Parse("a.epw", WeatherYears.Lines((i, day, hour) => WeatherYears.Line(day, hour, i == 100 ? 99.9 : i / 100, 5, i == 100 ? 999999 : 100000)));
        Assert.Equal((0.0, 100000.0), (gap.Year[100].DryBulb, gap.Year[100].Pressure));
    }

    [Fact]
    public void AFileThatIsNoYearOfWeatherIsRefusedAndSaidWhy()
    {
        string Why(IEnumerable<string> lines) => Assert.Throws<WeatherFileException>(() => WeatherFile.Parse("x.epw", lines)).Message;
        var good = WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 10, 5));
        Assert.Contains("no LOCATION line", Why(new[] { "Name,Value", "1,2" }));
        Assert.Contains("holds 8,759 hours", Why(good.SkipLast(1)));
        Assert.Contains("Line 5 of the weather file x.epw", Why(good.Take(4).Append("not,weather").Concat(good.Skip(5))));
        Assert.Contains("latitude", Why(good.Skip(1).Prepend("LOCATION,Nowhere")));

        // Two hours the wrong way round.
        var swapped = good.ToList();
        (swapped[10], swapped[11]) = (swapped[11], swapped[10]);
        Assert.Contains("hours one after another", Why(swapped));
        Assert.Contains("not where it was", Assert.Throws<WeatherFileException>(() => WeatherFile.Read(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.epw"))).Message);
    }

    [Theory]
    [InlineData("London_LHR_DSY1_2020High50.epw", true)]
    [InlineData("Manchester_DSY1_2020High50_.epw", true)]
    [InlineData("London_LHR_DSY2_2020High50.epw", false)]
    [InlineData("London_LHR_DSY1_2050High50.epw", false)]
    [InlineData("London_LHR_DSY1_2020High90.epw", false)]
    [InlineData("London_LHR_DSY1_2020Low50.epw", false)]
    [InlineData("London_LHR_DSY1.epw", false)]
    [InlineData("GBR_London.Gatwick.037760_IWEC.epw", false)]
    public void TheWeatherTm59AsksForIsKnownByItsName(string name, bool asked) => Assert.Equal(asked, WeatherYears.Still(10, name).IsDesignSummer);

    [Fact]
    public void TheSunAndTheSkyFallOnASurfaceAsItLies()
    {
        // On the level it is what the file says: the sun by the sine of its height, and the sky.
        var hour = new WeatherHour(6, 21, 13, 20, 10, 101325, 350, 500, 400, 147, 0, 0);
        var sky = SolarSky.Of(hour, 62, 180);
        var (direct, diffuse) = sky.On(0, 0);
        Assert.Equal(400 * Math.Sin(62 * Math.PI / 180) + 147, direct + diffuse, 6);

        // Facing south the sun strikes at cos 62; facing north not at all, and half the sky and a tenth of the sun on the level come to it.
        Assert.Equal(Math.Cos(62 * Math.PI / 180), sky.Facing(90, 180), 9);
        Assert.Equal(0, sky.On(90, 0).Direct);
        Assert.Equal((sky.Dome / 2 + sky.Horizon) + 500 * 0.2 / 2, sky.On(90, 0).Diffuse, 6);

        // Shaded, the sun's and the sky's parts go, and the ground's stays.
        Assert.Equal(0, sky.On(90, 180, 0, 0).Direct);
        Assert.Equal(50, sky.On(90, 180, 0, 0).Diffuse, 9);

        // After sunset there is no sun.
        Assert.Equal(0, SolarSky.Of(hour with { Global = 0, Normal = 0, Diffuse = 0 }, -5, 320).On(0, 0).Direct);
    }

    [Fact]
    public void GlassLetsLessThroughTheNearerEdgeOnTheSunIs()
    {
        for (var panes = 1; panes <= 3; panes++)
        {
            Assert.Equal(1, GlassAngle.At(1, panes), 6);
            Assert.Equal(0, GlassAngle.At(0, panes), 6);
            Assert.InRange(GlassAngle.At(Math.Cos(Math.PI / 4), panes), 0.96, 1);
            Assert.InRange(GlassAngle.At(0.5, panes), 0.84, 0.95);
        }

        // More panes, less at an angle; from all over the sky, some nine tenths of what is let through square on.
        Assert.True(GlassAngle.At(0.4, 3) < GlassAngle.At(0.4, 2) && GlassAngle.At(0.4, 2) < GlassAngle.At(0.4, 1));
        Assert.InRange(GlassAngle.Diffuse(2), 0.84, 0.92);

        // What goes straight through is less than the g-value, the rest taken in by the glass and given off inside.
        Assert.InRange(ThermalModel.StraightThrough(1.4, 0.63), 0.5, 0.63);
        Assert.InRange(ThermalModel.StraightThrough(5.7, 0.85), 0.38, 0.85);
    }

    [Fact]
    public void WhatStandsBeforeAWindowIsReadOffItsShade()
    {
        static SkyShade Of(Func<double, double, double> lit)
        {
            var table = new double[SkyShade.Rows, SkyShade.Columns];
            for (var row = 0; row < SkyShade.Rows; row++)
            for (var column = 0; column < SkyShade.Columns; column++)
            {
                var (altitude, azimuth) = SkyShade.Towards(row, column);
                table[row, column] = lit(altitude, azimuth);
            }

            return new SkyShade(table, 90, 180);
        }

        Assert.Equal(1, Of((_, _) => 1).Open, 9);
        Assert.Equal(0, Of((_, _) => 0).Open, 9);

        // Half lit all over: half.
        Assert.Equal(0.5, Of((_, _) => 0.5).Open, 9);
        Assert.Equal(0.5, Of((_, _) => 0.5).Sunlit(33, 187), 9);

        // Everything over 45° shut out by a deep balcony: of an upright window's even sky, under 45° is ½ + 1/π = 0.818.
        Assert.Equal(0.5 + 1 / Math.PI, Of((altitude, _) => altitude < 45 ? 1 : altitude > 45 ? 0 : 0.5).Open, 2);

        // Between two parts of the sky, between what they let by; round north too.
        var east = Of((_, azimuth) => azimuth < 180 ? 1 : 0);
        Assert.Equal(0.25, east.Sunlit(30, 177.5), 9);
        Assert.Equal(0.5, east.Sunlit(30, 355), 9);
    }

    [Fact]
    public void AYearsSunOnEachFaceIsAsAshrae140sProgramsHaveIt()
    {
        // Standard 140-2020's yearly sun at Denver, kWh/m², by the programs its results are given by - the level, and a wall each way.
        var denver = WeatherYears.Denver;
        var sums = new double[5];
        var start = new DateTime(2023, 1, 1, 7, 0, 0, DateTimeKind.Utc);
        for (var hour = 0; hour < WeatherFile.Hours; hour++)
        {
            var (altitude, azimuth) = SunPosition.Of(denver.Latitude, denver.Longitude, start.AddHours(hour + 0.5));
            var sky = SolarSky.Of(denver.Year[hour], altitude, azimuth);
            double On(double tilt, double bearing) => sky.On(tilt, bearing).Direct + sky.On(tilt, bearing).Diffuse;
            sums[0] += On(0, 0) / 1000;
            for (var side = 0; side < 4; side++) sums[side + 1] += On(90, 90 * side) / 1000;
        }

        Assert.InRange(sums[0], 1660, 1675);
        Assert.InRange(sums[1], 399, 477);
        Assert.InRange(sums[2], 1017, 1068);
        Assert.InRange(sums[3], 1291, 1387);
        Assert.InRange(sums[4], 903, 997);
    }
}
