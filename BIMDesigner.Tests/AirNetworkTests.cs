using BIMDesigner.Core.Energy;

namespace BIMDesigner.Tests;

/// <summary>The air through a home's windows and doors, against what is worked by hand: one window alone, the wind through two, the rise through a high and a low one, and what comes in going out.</summary>
public class AirNetworkTests
{
    private const double Atmosphere = 101325;

    private static AirNetwork Of(int rooms, params AirOpening[] openings) => new(Enumerable.Range(0, rooms).ToArray(), rooms, openings, new double[rooms]);

    private static IReadOnlyList<AirFlow> Flows(AirNetwork network, double[] temperatures, double outside, double wind = 0, double from = 0, double[]? fans = null) =>
        network.Solve(temperatures, outside, Atmosphere, wind, from, network.Shares(opening => opening.Rule!(default)), fans ?? new double[temperatures.Length]);

    /// <summary>The fresh air into the rooms, m³/s of the air outside.</summary>
    private static double Fresh(IEnumerable<AirFlow> flows, double outside) => flows.Where(flow => flow.From == AirOpening.Outside).Sum(flow => flow.Mass) / AirNetwork.Density(outside, Atmosphere);

    [Fact]
    public void OneWindowAloneExchangesAirByItsWarmth()
    {
        // 1 m² and 1 m high, 25 °C inside and 15 out: Cd·A/3·√(g·H·ΔT/T) = 0.62 / 3·√(9.81·10 / 293.15) = 0.1196 m³/s.
        var network = Of(1, new AirOpening { Name = "Window", From = 0, Area = 1, Height = 1, Middle = 1.5, Bearing = 180 });
        var flows = Flows(network, new[] { 25.0 }, 15);
        Assert.InRange(Fresh(flows, 15), 0.1196 * 0.98, 0.1196 * 1.02);

        // As much goes out as comes in.
        Assert.Equal(flows.Where(flow => flow.From == AirOpening.Outside).Sum(flow => flow.Mass), flows.Where(flow => flow.To == AirOpening.Outside).Sum(flow => flow.Mass), 4);

        // Four times as high, twice the air. As warm inside as out, in still air, none.
        var high = Of(1, new AirOpening { Name = "Window", From = 0, Area = 1, Height = 4, Middle = 2, Bearing = 180 });
        Assert.InRange(Fresh(Flows(high, new[] { 25.0 }, 15), 15), 0.2392 * 0.98, 0.2392 * 1.02);
        Assert.Equal(0, Fresh(Flows(network, new[] { 15.0 }, 15), 15), 3);

        // As warm inside as out with the wind at it, 4 m/s: what the wind stirs at one opening, 0.025·A·V = 0.1.
        Assert.Equal(0.1, Fresh(Flows(network, new[] { 15.0 }, 15, 4, 180), 15), 3);
    }

    [Fact]
    public void TheWindBlowsThroughWindowsOnOppositeSides()
    {
        // Swami and Chandra's pressures: square on, 0.6·ln 2.734 = 0.603 of the wind's; behind, 0.6·ln 0.545 = -0.364.
        Assert.Equal(0.6 * Math.Log(2.734), AirNetwork.PressureOn(0), 6);
        Assert.Equal(0.6 * Math.Log(0.545), AirNetwork.PressureOn(180), 6);
        Assert.Equal(AirNetwork.PressureOn(60), AirNetwork.PressureOn(-60), 9);
        Assert.True(AirNetwork.PressureOn(90) < 0);

        // Two of 1 m² and a 3 m/s wind from the south: Cd·A/√2·V·√(0.603 + 0.364) = 0.62 / 1.414·3·0.9837 = 1.294 m³/s, in at the south and out at the north.
        AirOpening Window(double bearing) => new() { Name = $"{bearing}", From = 0, Area = 1, Height = 1, Middle = 1.5, Bearing = bearing };
        var network = Of(1, Window(180), Window(0));
        var through = Flows(network, new[] { 20.0 }, 20, 3, 180);
        Assert.InRange(through.Where(flow => flow.To == AirOpening.Outside).Sum(flow => flow.Mass) / AirNetwork.Density(20, Atmosphere), 1.294 * 0.99, 1.294 * 1.01);
        Assert.InRange(Fresh(through, 20), 1.294 * 0.99, 1.294 * 1.01);
    }

    [Fact]
    public void WarmAirRisesOutOfAHighWindowAndDrawsFreshInAtALowOne()
    {
        // Half a square metre each, 3 m between them: Cd·A·√(g·h·ΔT/T) = 0.62·0.5·√(9.81·3·10 / 293.15) = 0.3106 m³/s.
        var network = Of(1, new AirOpening { Name = "Low", From = 0, Area = 0.5, Middle = 1 }, new AirOpening { Name = "High", From = 0, Area = 0.5, Middle = 4 });
        Assert.InRange(Fresh(Flows(network, new[] { 25.0 }, 15), 15), 0.3106 * 0.97, 0.3106 * 1.03);

        // Up a stair between two storeys, warmer below: the air changes places through it, 0.055·√(g·Δρ/ρ·A^2.5), 2 m² and 2 K.
        var stair = Of(2, new AirOpening { Name = "Stair", From = 0, To = 1, Area = 2, Middle = 2.7, Level = true });
        var up = Flows(stair, new[] { 22.0, 20.0 }, 10).Where(flow => flow is { From: 0, To: 1 }).Sum(flow => flow.Mass);
        var lighter = 2 / 294.15;
        Assert.InRange(up / AirNetwork.Density(22, Atmosphere), 0.055 * Math.Sqrt(9.81 * lighter * Math.Pow(2, 2.5)) * 0.98, 0.055 * Math.Sqrt(9.81 * lighter * Math.Pow(2, 2.5)) * 1.02);

        // Cooler below: it lies there.
        Assert.Equal(0, Flows(stair, new[] { 20.0, 22.0 }, 10).Where(flow => flow is { From: 0, To: 1 }).Sum(flow => flow.Mass), 3);
    }

    [Fact]
    public void WhatComesIntoEachRoomGoesOutOfIt()
    {
        // A living room, a hall and two bedrooms, their doors and windows open, at their own temperatures, in a wind, with fans in two of them.
        var network = Of(4,
            new AirOpening { Name = "South", From = 0, Area = 1.1, Height = 1.1, Middle = 1.5, Bearing = 180 },
            new AirOpening { Name = "Door", From = 0, To = 1, Area = 1.6, Height = 2, Middle = 1 },
            new AirOpening { Name = "Door", From = 1, To = 2, Area = 1.6, Height = 2, Middle = 1 },
            new AirOpening { Name = "Gap", From = 1, To = 3, Area = 0.0076 },
            new AirOpening { Name = "North", From = 2, Area = 0.2, Height = 1.1, Middle = 1.5, Bearing = 0 },
            new AirOpening { Name = "West", From = 3, Area = 0.4, Height = 1.1, Middle = 1.5, Bearing = 270, Rule = _ => 0.5 });
        var fans = new[] { 0.01, 0, 0, -0.015 };
        var flows = Flows(network, new[] { 26.0, 25, 24, 27.5 }, 18, 2.5, 220, fans);
        for (var room = 0; room < 4; room++)
        {
            var into = flows.Where(flow => flow.To == room).Sum(flow => flow.Mass) + fans[room];
            var out_ = flows.Where(flow => flow.From == room).Sum(flow => flow.Mass);
            Assert.True(Math.Abs(into - out_) < 0.02 * Math.Max(into, 0.01), $"Room {room}: {into:0.0000} kg/s in and {out_:0.0000} out.");
        }

        // A window shut passes nothing.
        var shut = Of(1, new AirOpening { Name = "Shut", From = 0, Area = 1, Height = 1, Middle = 1.5, Bearing = 180, Rule = _ => 0 });
        Assert.Empty(Flows(shut, new[] { 30.0 }, 10, 5, 180));
    }
}
