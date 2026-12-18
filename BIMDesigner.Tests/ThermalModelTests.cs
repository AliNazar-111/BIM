using BIMDesigner.Core.Energy;

namespace BIMDesigner.Tests;

/// <summary>
/// A building run through a year of weather hour by hour: against steady states worked by hand, and against ASHRAE Standard 140's test buildings
/// at Denver - within the span of the reference programs' results (Standard 140-2020, Section 5.2).
/// </summary>
public class ThermalModelTests
{
    private const double Year = 8760 * 3600.0;

    private static ThermalLayer Layer(double thickness, double conductivity, double density = 0, double heat = 0) => new(thickness, conductivity, density, heat);

    private static ThermalRoom Room(double leaks = 0, double supply = 0, double extract = 0, double? heat = null, double? cool = null, double gains = 0) => new()
    {
        Name = "Room", Volume = 50, Floor = 20, Leaks = Enumerable.Repeat(leaks, 24).ToArray(), Supply = supply, Extract = extract, Convective = Enumerable.Repeat(gains, 24).ToArray(),
        HeatTo = heat is null ? null : _ => heat, CoolTo = cool is null ? null : _ => cool
    };

    private static ThermalSurface Surface(double area, FarSide beyond, params ThermalLayer[] layers) => new() { Name = "Wall", Room = 0, Area = area, Layers = layers, Beyond = beyond, Bearing = 180 };

    private static ThermalYear Run(WeatherFile weather, ThermalRoom room, double recovery = 0, double rise = 0, params ThermalSurface[] surfaces) =>
        new ThermalModel { Weather = weather, Rooms = new[] { room }, Surfaces = surfaces, Windows = Array.Empty<ThermalWindow>(), Recovery = recovery, FanRise = rise }.Run();

    [Fact]
    public void ASteadyYearsHeatIsWhatIsWorkedByHand()
    {
        // 0 °C outside all year and 20 in, with walls nothing passes: 0.01 m³/s leaking in takes 0.01·1.2923·1006·20 = 260.0 W.
        var still = WeatherYears.Still(0);
        var alike = Surface(60, FarSide.Alike, Layer(0.0125, 0.25, 800, 840));
        Assert.Equal(260.0, Run(still, Room(leaks: 0.01, heat: 20), surfaces: alike).Heating[0] / Year, 1);

        // The same through fans, four fifths of its heat given back: a fifth, 52.0; warmed 1 K by the fans too, 39.0.
        Assert.Equal(52.0, Run(still, Room(supply: 0.01, extract: 0.01, heat: 20), 0.8, surfaces: alike).Heating[0] / Year, 1);
        Assert.Equal(39.0, Run(still, Room(supply: 0.01, extract: 0.01, heat: 20), 0.8, 1, surfaces: alike).Heating[0] / Year, 1);

        // 50 m² of wall of 20 m²K/W, the rest of the room as warm: with its faces' resistances, 0.2 to 0.8 in still air, U is 0.048 to 0.0495 and 48 to 49.5 W is lost.
        Assert.InRange(Run(still, Room(heat: 20), 0, 0, alike, Surface(50, FarSide.Outdoors, Layer(0.8, 0.04))).Heating[0] / Year, 48, 49.5);

        // A heavy wall of the same resistance and 0.14 of its own loses a little less: what it holds comes to nothing over a steady year.
        Assert.InRange(Run(still, Room(heat: 20), 0, 0, alike, Surface(50, FarSide.Outdoors, Layer(0.8, 0.04), Layer(0.2, 1.4, 2000, 1000))).Heating[0] / Year, 47.7, 49.2);
    }

    [Fact]
    public void ARoomSettlesWhereWhatItGainsIsWhatItLoses()
    {
        // 260 W given off and 0.01 m³/s leaking in at 0 °C: 20 °C, in its air and its walls alike.
        var settled = Run(WeatherYears.Still(0), Room(leaks: 0.01, gains: 260), surfaces: Surface(60, FarSide.Alike, Layer(0.0125, 0.25, 800, 840)));
        Assert.Equal(20, settled.Air[0][8000], 1);
        Assert.Equal(20, settled.Operative[0][8000], 1);
        Assert.Equal(0, settled.Heating[0]);

        // Cooled to 18: the 2 K that is over is taken out, 26 W.
        var cooled = Run(WeatherYears.Still(0), Room(leaks: 0.01, gains: 260, cool: 18), surfaces: Surface(60, FarSide.Alike, Layer(0.0125, 0.25, 800, 840)));
        Assert.Equal(26, cooled.Cooling[0] / Year, 0);
    }

    [Fact]
    public void AHeavyRoomSwingsLessThanALightOneAndLater()
    {
        // Warmer by day than by night, 10 to 30 °C: behind plasterboard the room follows; behind dense block it lags.
        var weather = WeatherYears.Made((_, hour) => 20 + 10 * Math.Sin((hour - 9) * Math.PI / 12));
        double[] Day(params ThermalLayer[] layers) => Run(weather, Room(leaks: 0.03), surfaces: Surface(80, FarSide.Outdoors, layers)).Operative[0].Skip(200 * 24).Take(24).ToArray();
        var light = Day(Layer(0.1, 0.04, 12, 840), Layer(0.0125, 0.25, 800, 840));
        var heavy = Day(Layer(0.1, 0.04, 12, 840), Layer(0.2, 1.4, 2000, 1000));
        Assert.InRange(light.Average(), 19.8, 20.2);
        Assert.InRange(heavy.Average(), 19.8, 20.2);
        Assert.True(heavy.Max() - heavy.Min() < 0.35 * (light.Max() - light.Min()), $"Heavy {heavy.Max() - heavy.Min():0.0} K, light {light.Max() - light.Min():0.0}.");
    }

    [Fact]
    public void HeatPassesBetweenRoomsAndNoneIsMade()
    {
        // Two rooms with a wall between, one heated to 20 and leaking none, the other leaking 0.01 m³/s at 0 °C: what the heated one gives is what the other loses.
        var wall = new[] { Layer(0.1, 0.5, 1200, 1000) };
        var rooms = new[] { Room(heat: 20), Room(leaks: 0.01) };
        var surfaces = new[]
        {
            new ThermalSurface { Name = "Between", Room = 0, Area = 12, Layers = wall, Beyond = FarSide.Room, Next = 1, Bearing = 90 },
            new ThermalSurface { Name = "Between", Room = 1, Area = 12, Layers = wall, Beyond = FarSide.Room, Next = 0, Bearing = 270 }
        };
        var year = new ThermalModel { Weather = WeatherYears.Still(0), Rooms = rooms, Surfaces = surfaces, Windows = Array.Empty<ThermalWindow>() }.Run();
        var lost = 0.01 * 1.29228 * 1006 * year.Air[1][8000];
        Assert.InRange(year.Heating[0] / Year, lost * 0.98, lost * 1.02);
        Assert.InRange(year.Air[1][8000], 5, 15);
    }

    [Fact]
    public void ARunCanBeFollowedAndStopped()
    {
        var model = new ThermalModel { Weather = WeatherYears.Still(0), Rooms = new[] { Room() }, Surfaces = new[] { Surface(60, FarSide.Alike, Layer(0.0125, 0.25, 800, 840)) }, Windows = Array.Empty<ThermalWindow>() };
        var told = new Told();
        model.Run(told);
        Assert.Equal(told.Shares.OrderBy(share => share), told.Shares);
        Assert.Equal(1, told.Shares[^1]);
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => model.Run(null, stop.Token));
    }

    private sealed class Told : IProgress<double>
    {
        public List<double> Shares { get; } = new();

        public void Report(double value) => Shares.Add(value);
    }

    /// <summary>One of Standard 140's buildings: 8 m by 6 and 2.7 high, two windows of 6 m² facing south - or one each way, east and west - light or heavy, leaking half its air an hour, 200 W given off in it.</summary>
    private static ThermalModel Case(bool heavy, bool nightFan = false, double? heat = null, double? cool = null, bool eastAndWest = false)
    {
        var wall = heavy ? new[] { Layer(0.009, 0.14, 530, 900), Layer(0.0615, 0.04, 10, 1400), Layer(0.1, 0.51, 1400, 1000) } : new[] { Layer(0.009, 0.14, 530, 900), Layer(0.066, 0.04, 12, 840), Layer(0.012, 0.16, 950, 840) };
        var roof = new[] { Layer(0.019, 0.14, 530, 900), Layer(0.1118, 0.04, 12, 840), Layer(0.010, 0.16, 950, 840) };
        var floor = heavy ? new[] { Layer(1.007, 0.04), Layer(0.08, 1.13, 1400, 1000) } : new[] { Layer(1.003, 0.04), Layer(0.025, 0.14, 650, 1200) };
        var room = new ThermalRoom
        {
            Name = "Zone", Volume = 129.6, Floor = 48, Convective = Enumerable.Repeat(80.0, 24).ToArray(), Radiant = Enumerable.Repeat(120.0, 24).ToArray(),
            Leaks = Enumerable.Range(0, 24).Select(hour => 129.6 * 0.5 / 3600 + (nightFan && hour is (>= 18 or < 7) ? 1703.16 / 3600 : 0)).ToArray(),
            HeatTo = heat is null ? null : _ => heat, CoolTo = cool is null ? null : _ => cool
        };
        ThermalSurface Face(string name, double area, ThermalLayer[] layers, double tilt, double bearing) => new() { Name = name, Room = 0, Area = area, Layers = layers, Tilt = tilt, Bearing = bearing };
        var (south, side) = eastAndWest ? (21.6, 10.2) : (9.6, 16.2);
        return new ThermalModel
        {
            Weather = WeatherYears.Denver, Rooms = new[] { room }, Height = 2.7,
            Surfaces = new[]
            {
                Face("North", 21.6, wall, 90, 0), Face("South", south, wall, 90, 180), Face("East", side, wall, 90, 90), Face("West", side, wall, 90, 270), Face("Roof", 48, roof, 0, 0),
                new ThermalSurface { Name = "Floor", Room = 0, Area = 48, Layers = floor, Tilt = 180, Beyond = FarSide.Steady, FarTemperature = 10, FarCoefficient = 1000 }
            },
            Windows = (eastAndWest ? new[] { 90.0, 270 } : new[] { 180.0, 180 }).Select(bearing => new ThermalWindow { Name = "Window", Room = 0, Area = 6, Glass = 6, UValue = 2.87, Solar = 0.769, Bearing = bearing }).ToArray()
        };
    }

    [Theory]
    [InlineData("600FF", false, false, 62.4, 68.4, -13.8, -9.9, 24.3, 26.1)]
    [InlineData("900FF", true, false, 43.3, 46.0, 0.6, 2.2, 24.5, 25.7)]
    [InlineData("650FF", false, true, 61.1, 66.8, -17.8, -16.7, 17.6, 18.9)]
    [InlineData("950FF", true, true, 36.1, 37.1, -13.4, -12.5, 14.4, 15.0)]
    public void Ashrae140sUnheatedBuildingsAreAsWarmAsItsProgramsHaveThem(string name, bool heavy, bool nightFan, double most, double mostTo, double least, double leastTo, double mean, double meanTo)
    {
        var air = Case(heavy, nightFan).Run().Air[0];
        Assert.True(air.Max() >= most && air.Max() <= mostTo, $"{name}'s warmest hour is {air.Max():0.0} °C.");
        Assert.True(air.Min() >= least && air.Min() <= leastTo, $"{name}'s coldest hour is {air.Min():0.0} °C.");
        Assert.True(air.Average() >= mean && air.Average() <= meanTo, $"{name}'s mean is {air.Average():0.0} °C.");
    }

    [Theory]
    [InlineData("600", false, false, 3.75, 4.98, 5.00, 6.83)]
    [InlineData("900", true, false, 1.04, 2.28, 2.35, 2.60)]
    [InlineData("620", false, true, 3.67, 5.38, 2.76, 5.19)]
    public void Ashrae140sHeatedBuildingsTakeWhatItsProgramsSay(string name, bool heavy, bool eastAndWest, double heating, double heatingTo, double cooling, double coolingTo)
    {
        // MWh over the year, kept between 20 and 27 °C.
        var year = Case(heavy, heat: 20, cool: 27, eastAndWest: eastAndWest).Run();
        var (warms, cools) = (year.Heating[0] / 3.6e9, year.Cooling[0] / 3.6e9);
        Assert.True(warms >= heating && warms <= heatingTo, $"{name} takes {warms:0.00} MWh of heating.");
        Assert.True(cools >= cooling && cools <= coolingTo, $"{name} takes {cools:0.00} MWh of cooling.");
    }
}
