using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// One connection point of a fitting: where a pipe, a duct or a cable joins it, what it carries
/// and which way - a basin's hot and cold supplies and its waste, a radiator's flow and return, a
/// socket's power. It sits in the fitting's own frame - across it, front to back and up from its
/// base - pointing the way the pipe or cable leaves it, as IFC4 places a port on its element.
/// </summary>
public sealed record Connector(string Name, SystemKind Kind, ConnectorFlow Direction, double Size, double Across, double Forward, double Up)
{
    /// <summary>The way it points in the fitting's frame - back into the wall, down through the floor, up into the ceiling.</summary>
    public (double Across, double Forward, double Up) Points { get; init; } = (0, 0, -1);

    /// <summary>
    /// Whether it feeds the system it is on rather than taking from it: a boiler's flow, a
    /// cylinder's hot water, the stop valve on the incoming main, a consumer unit. A fitting
    /// feeding a system is its source, not one of its members.
    /// </summary>
    public bool Feeds { get; init; }

    /// <summary>
    /// Whether it may be left unconnected without anything being wanting: a cooker hood that
    /// recirculates, a carbon monoxide alarm on a battery, a boiler's condensate not drawn yet.
    /// </summary>
    public bool Optional { get; init; }

    /// <summary>What it is joined with: the kind's own pipe, duct or cable - or a control cable, as a room thermostat's is.</summary>
    public ConnectorDomain Domain { get; init; } = Kind.Domain();

    /// <summary>Whether it can feed more than one system: a consumer unit's circuits, a boiler's heating zones.</summary>
    public bool FeedsMany => Feeds && Kind is SystemKind.Power or SystemKind.Heating or SystemKind.ChilledWater;
}

/// <summary>A connector where it is in the building: the point it is at and the way it points.</summary>
public readonly record struct PlacedConnector(Connector Connector, Point3D At, (double X, double Y, double Z) Points);

/// <summary>
/// The connectors each fitting has, by its form and size - the sizes a home's are in the UK: 15
/// mm supplies to taps and radiators, 22 mm to a bath and from a boiler, a 32 mm waste from a
/// basin and 40 mm from a bath, shower, sink or machine, a 100 mm soil pipe from a WC
/// (Approved Document H, Table 1's traps).
/// </summary>
public static class Connectors
{
    private static readonly (double, double, double) Back = (0, -1, 0);
    private static readonly (double, double, double) Front = (0, 1, 0);
    private static readonly (double, double, double) Down = (0, 0, -1);
    private static readonly (double, double, double) Up = (0, 0, 1);
    private static readonly (double, double, double) Right = (1, 0, 0);

    /// <summary>The connectors of a fitting of this type; none for furniture, or anything else with no services.</summary>
    public static IReadOnlyList<Connector> Of(ComponentType type)
    {
        var (w, d, h) = (type.Width, type.Depth, type.Height);
        var (halfW, halfD) = (w / 2, d / 2);
        Connector Pipe(string name, SystemKind kind, ConnectorFlow direction, double size, double across, double forward, double up, (double, double, double) points) =>
            new(name, kind, direction, size, across, forward, up) { Points = points };
        Connector Cable(string name, double across, double forward, double up, (double, double, double) points) =>
            new(name, SystemKind.Power, ConnectorFlow.In, 0, across, forward, up) { Points = points };

        switch (type.Form)
        {
            case ComponentForm.Basin:
            {
                // The tap tails under the bowl, hot on the left as you face it, and the waste below the bowl.
                var tails = Math.Max(h - 150, h * 0.5);
                return new[]
                {
                    Pipe("Hot Supply", SystemKind.HotWater, ConnectorFlow.In, 15, -Math.Min(60, halfW * 0.4), -halfD + Math.Min(70, d * 0.3), tails, Down),
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, Math.Min(60, halfW * 0.4), -halfD + Math.Min(70, d * 0.3), tails, Down),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 32, 0, -halfD + d * 0.45, Math.Max(h - 180, 0), Down)
                };
            }

            case ComponentForm.Bath:
                // The taps at the head end, on the rim; the waste under that end.
                return new[]
                {
                    Pipe("Hot Supply", SystemKind.HotWater, ConnectorFlow.In, 22, -halfW + 90, -75, h - 20, Down),
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 22, -halfW + 90, 75, h - 20, Down),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, -halfW + 200, 0, 40, Down)
                };

            case ComponentForm.Shower when type.Load > 0:
                // An electric shower heats its own water: the cold main and its own circuit to it, at about 1.5 m.
                return new[]
                {
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, 0, -halfD, 1500, Back),
                    Cable("Power", 60, -halfD, 1600, Back),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, 0, 0, 0, Down)
                };

            case ComponentForm.Shower:
                // The mixer on the wall behind, at about a metre; the waste in the middle of the tray.
                return new[]
                {
                    Pipe("Hot Supply", SystemKind.HotWater, ConnectorFlow.In, 15, -75, -halfD, 1100, Back),
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, 75, -halfD, 1100, Back),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, 0, 0, 0, Down)
                };

            case ComponentForm.Sink:
            {
                // Taps behind the bowl, which is to the left of a sink with a drainer.
                var bowl = w >= 800 ? -w * 0.2 : 0;
                return new[]
                {
                    Pipe("Hot Supply", SystemKind.HotWater, ConnectorFlow.In, 15, bowl - 60, -halfD + 60, h - 40, Down),
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, bowl + 60, -halfD + 60, h - 40, Down),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, bowl, -halfD + Math.Min(250, d * 0.45), Math.Max(h - 200, 0), Down)
                };
            }

            case ComponentForm.Toilet:
                // The cistern fed from the side, the pan's outlet out of the back into the soil pipe.
                return new[]
                {
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, halfW - 40, -halfD + 60, Math.Max(h - 150, 0), Right),
                    Pipe("Soil", SystemKind.Foul, ConnectorFlow.Out, 100, 0, -halfD, 180, Back)
                };

            case ComponentForm.WallHungToilet:
                return new[]
                {
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, halfW - 60, -halfD, Math.Max(h - 150, 0), Back),
                    Pipe("Soil", SystemKind.Foul, ConnectorFlow.Out, 100, 0, -halfD, 230, Back)
                };

            case ComponentForm.WashingMachine:
            case ComponentForm.Dishwasher:
                // Its fill hose to a valve and its drain to a standpipe or trap behind it; it plugs into a socket.
                return new[]
                {
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, halfW - 80, -halfD, 550, Back),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, -halfW + 80, -halfD, 500, Back)
                };

            case ComponentForm.Radiator:
            case ComponentForm.TowelRail:
            {
                // Flow in at one bottom corner and return out at the other, down to the floor.
                var end = halfW - Math.Min(30, halfW * 0.1);
                return new[]
                {
                    Pipe("Flow", SystemKind.Heating, ConnectorFlow.In, 15, -end, 0, 0, Down),
                    Pipe("Return", SystemKind.Heating, ConnectorFlow.Out, 15, end, 0, 0, Down)
                };
            }

            case ComponentForm.Boiler:
            {
                // Along its underside, left to right as a combi's are: heating flow, hot water, gas,
                // cold main, heating return - and its condensate, and the fused spur feeding it.
                var forward = -halfD + Math.Min(80, d * 0.3);
                var combi = type.HotWater == BoilerHotWater.Combi;
                var connectors = new List<Connector>
                {
                    Pipe("Heating Flow", SystemKind.Heating, ConnectorFlow.Out, 22, -Math.Min(150, halfW * 0.7), forward, 0, Down) with { Feeds = true },
                    Pipe("Heating Return", SystemKind.Heating, ConnectorFlow.In, 22, Math.Min(150, halfW * 0.7), forward, 0, Down),
                    Pipe("Condensate", SystemKind.Foul, ConnectorFlow.Out, 22, halfW - Math.Min(40, halfW * 0.2), forward, 0, Down) with { Optional = true },
                    Cable("Power", halfW - Math.Min(60, halfW * 0.3), -halfD, 40, Back)
                };
                if (type.Fuel == ApplianceFuel.Gas)
                    connectors.Insert(1, Pipe("Gas", SystemKind.Gas, ConnectorFlow.In, 22, 0, forward, 0, Down));
                if (combi)
                {
                    connectors.Insert(1, Pipe("Hot Water", SystemKind.HotWater, ConnectorFlow.Out, 15, -Math.Min(75, halfW * 0.35), forward, 0, Down) with { Feeds = true });
                    connectors.Insert(3, Pipe("Cold Main", SystemKind.ColdWater, ConnectorFlow.In, 15, Math.Min(75, halfW * 0.35), forward, 0, Down));
                }

                return connectors;
            }

            case ComponentForm.HeatPump:
                // A monobloc unit outside: its heating flow and return out of the back, low, through the wall to the house; its power.
                return new[]
                {
                    Pipe("Heating Flow", SystemKind.Heating, ConnectorFlow.Out, 28, -Math.Min(150, halfW * 0.4), -halfD, Math.Min(250, h * 0.3), Back) with { Feeds = true },
                    Pipe("Heating Return", SystemKind.Heating, ConnectorFlow.In, 28, Math.Min(150, halfW * 0.4), -halfD, Math.Min(250, h * 0.3), Back),
                    Cable("Power", halfW - Math.Min(80, halfW * 0.3), -halfD, h * 0.6, Back)
                };

            case ComponentForm.Chiller:
            {
                // Its chilled water flow out and return in at its end, low, sized for its water at a 6 K rise; its power beside them.
                var main = ChilledWater.ConnectionSize(type.CoolingOutput);
                var apart = Math.Min(halfD * 0.5, main * 1.5 + 50);
                return new[]
                {
                    Pipe("Chilled Water Flow", SystemKind.ChilledWater, ConnectorFlow.Out, main, halfW, -apart, Math.Min(450, h * 0.3), Right) with { Feeds = true },
                    Pipe("Chilled Water Return", SystemKind.ChilledWater, ConnectorFlow.In, main, halfW, apart, Math.Min(450, h * 0.3), Right),
                    Cable("Power", halfW, 0, Math.Min(900, h * 0.6), Right)
                };
            }

            case ComponentForm.FanCoilUnit:
            {
                // At its valve end: its chilled water flow and return - and its heating's on four pipes - its condensate under the
                // drip tray, and its fused spur. Its air is taken in and given out through the ceiling grilles it is ducted to.
                var low = Math.Min(60, h * 0.25);
                var connectors = new List<Connector>
                {
                    Pipe("Chilled Water Flow", SystemKind.ChilledWater, ConnectorFlow.In, 15, halfW, -halfD + Math.Min(60, d * 0.15), h * 0.45, Right),
                    Pipe("Chilled Water Return", SystemKind.ChilledWater, ConnectorFlow.Out, 15, halfW, -halfD + Math.Min(110, d * 0.25), h * 0.45, Right),
                    Pipe("Condensate", SystemKind.Foul, ConnectorFlow.Out, 22, halfW, halfD - Math.Min(60, d * 0.15), low, Right) with { Optional = true },
                    Cable("Power", halfW, halfD - Math.Min(120, d * 0.3), h * 0.7, Right)
                };
                if (type.HeatOutput > 0)
                {
                    connectors.Insert(2, Pipe("Heating Flow", SystemKind.Heating, ConnectorFlow.In, 15, halfW, -halfD + Math.Min(160, d * 0.35), h * 0.7, Right));
                    connectors.Insert(3, Pipe("Heating Return", SystemKind.Heating, ConnectorFlow.Out, 15, halfW, -halfD + Math.Min(210, d * 0.45), h * 0.7, Right));
                }

                return connectors;
            }

            case ComponentForm.ChilledBeam:
                // Its chilled water flow and return out of its top at one end; an active beam's primary air into its top at the other.
                return type.Airflow > 0
                    ? new[]
                    {
                        Pipe("Chilled Water Flow", SystemKind.ChilledWater, ConnectorFlow.In, 15, -halfW + Math.Min(80, w * 0.1), -Math.Min(40, halfD * 0.3), h, Up),
                        Pipe("Chilled Water Return", SystemKind.ChilledWater, ConnectorFlow.Out, 15, -halfW + Math.Min(80, w * 0.1), Math.Min(40, halfD * 0.3), h, Up),
                        Pipe("Primary Air", SystemKind.SupplyAir, ConnectorFlow.In, 125, halfW - Math.Min(150, w * 0.15), 0, h, Up) with { Optional = true }
                    }
                    : new[]
                    {
                        Pipe("Chilled Water Flow", SystemKind.ChilledWater, ConnectorFlow.In, 15, -halfW + Math.Min(80, w * 0.1), -Math.Min(40, halfD * 0.3), h, Up),
                        Pipe("Chilled Water Return", SystemKind.ChilledWater, ConnectorFlow.Out, 15, -halfW + Math.Min(80, w * 0.1), Math.Min(40, halfD * 0.3), h, Up)
                    };

            case ComponentForm.AirHandlingUnit:
            {
                // Its four spigots on top: the supply out and the return back in at the end toward the building, the intake from outside and the
                // exhaust out to it at the other end - the exhaust over the return's deck, the intake over the supply's; a unit outdoors takes its
                // air in and lets it out through its own hoods, unducted. On its access side its coils' flows and returns, its condensate under the
                // cooling coil, and its power at the back.
                var spigots = AirHandling.SpigotsOf(type);
                var connectors = new List<Connector>
                {
                    Pipe("Supply", SystemKind.SupplyAir, ConnectorFlow.Out, spigots[0].Size, spigots[0].Across, spigots[0].Forward, h, Up) with { Feeds = true },
                    Pipe("Return", SystemKind.ReturnAir, ConnectorFlow.In, spigots[1].Size, spigots[1].Across, spigots[1].Forward, h, Up) with { Feeds = true, Optional = true },
                    Pipe("Intake", SystemKind.OutsideAir, ConnectorFlow.In, spigots[2].Size, spigots[2].Across, spigots[2].Forward, h, Up) with { Feeds = true, Optional = true },
                    Pipe("Exhaust", SystemKind.OutsideAir, ConnectorFlow.Out, spigots[3].Size, spigots[3].Across, spigots[3].Forward, h, Up) with { Feeds = true, Optional = true },
                    Cable("Power", -halfW + Math.Min(300, halfW * 0.3), -halfD, h * 0.5, Back)
                };
                if (type.HeatOutput > 0)
                {
                    var size = AirHandling.CoilPipe(type.HeatOutput, Heating.BoilerFlow - Heating.BoilerDrop / 2, Heating.BoilerDrop);
                    connectors.Add(Pipe("Heating Flow", SystemKind.Heating, ConnectorFlow.In, size, -w * 0.05, halfD, h * 0.3, Front));
                    connectors.Add(Pipe("Heating Return", SystemKind.Heating, ConnectorFlow.Out, size, -w * 0.05 - Math.Min(150, w * 0.04), halfD, h * 0.15, Front));
                }

                if (type.CoolingOutput > 0)
                {
                    var size = AirHandling.CoilPipe(type.CoolingOutput, (ChilledWater.UsualFlow + ChilledWater.UsualReturn) / 2, ChilledWater.UsualReturn - ChilledWater.UsualFlow);
                    connectors.Add(Pipe("Chilled Water Flow", SystemKind.ChilledWater, ConnectorFlow.In, size, w * 0.12, halfD, h * 0.3, Front));
                    connectors.Add(Pipe("Chilled Water Return", SystemKind.ChilledWater, ConnectorFlow.Out, size, w * 0.12 - Math.Min(150, w * 0.04), halfD, h * 0.15, Front));
                    connectors.Add(Pipe("Condensate", SystemKind.Foul, ConnectorFlow.Out, 32, w * 0.12 + Math.Min(150, w * 0.04), halfD, Math.Min(80, h * 0.05), Front) with { Optional = true });
                }

                return connectors;
            }

            case ComponentForm.VavBox:
            {
                // Its round inlet at the back, from the supply duct, its outlet across its front to the diffusers it serves; a reheat coil's
                // flow and return on its side; its controller's supply - a fan-assisted box's power - on the other.
                var connectors = new List<Connector>
                {
                    Pipe("Inlet", SystemKind.SupplyAir, ConnectorFlow.In, AirHandling.InletOf(type), 0, -halfD, h / 2, Back),
                    Pipe("Outlet", SystemKind.SupplyAir, ConnectorFlow.Out, AirHandling.OutletOf(type), 0, halfD, h / 2, Front),
                    Cable("Power", -halfW, -halfD + Math.Min(150, d * 0.2), h / 2, (-1, 0, 0)) with { Optional = type.SpecificFanPower <= 0 }
                };
                if (type.HeatOutput > 0)
                {
                    connectors.Add(Pipe("Heating Flow", SystemKind.Heating, ConnectorFlow.In, 15, halfW, halfD - Math.Min(200, d * 0.3), h * 0.65, Right));
                    connectors.Add(Pipe("Heating Return", SystemKind.Heating, ConnectorFlow.Out, 15, halfW, halfD - Math.Min(120, d * 0.2), h * 0.35, Right));
                }

                return connectors;
            }

            case ComponentForm.ReturnTerminal:
                // A grille in the ceiling: its plenum's spigot on top, the duct back to the air handling unit going up from it.
                return new[] { Pipe("Return", SystemKind.ReturnAir, ConnectorFlow.Out, w >= 400 ? 250 : 125, 0, 0, h, Up) };

            case ComponentForm.HeatRecoveryUnit:
            {
                // Its four spigots on top - supply out to the rooms, extract in from the wet rooms, intake in
                // from outside and exhaust out to it - its condensate under it, and its power.
                var spigot = 125;
                var row = Math.Min(halfW * 0.6, 160);
                return new[]
                {
                    Pipe("Supply", SystemKind.SupplyAir, ConnectorFlow.Out, spigot, -row, -halfD * 0.4, h, Up) with { Feeds = true },
                    Pipe("Extract", SystemKind.ExtractAir, ConnectorFlow.In, spigot, -row / 3, -halfD * 0.4, h, Up) with { Feeds = true },
                    Pipe("Intake", SystemKind.OutsideAir, ConnectorFlow.In, spigot, row / 3, -halfD * 0.4, h, Up) with { Feeds = true },
                    Pipe("Exhaust", SystemKind.OutsideAir, ConnectorFlow.Out, spigot, row, -halfD * 0.4, h, Up) with { Feeds = true },
                    Pipe("Condensate", SystemKind.Foul, ConnectorFlow.Out, 22, 0, 0, 0, Down) with { Optional = true },
                    Cable("Power", halfW - Math.Min(60, halfW * 0.3), -halfD, h * 0.8, Back)
                };
            }

            case ComponentForm.ExtractUnit:
                // A central extract unit: the extract in and the exhaust out on top, its power.
                return new[]
                {
                    Pipe("Extract", SystemKind.ExtractAir, ConnectorFlow.In, 125, -Math.Min(halfW * 0.5, 90), 0, h, Up) with { Feeds = true },
                    Pipe("Exhaust", SystemKind.OutsideAir, ConnectorFlow.Out, 125, Math.Min(halfW * 0.5, 90), 0, h, Up) with { Feeds = true },
                    Cable("Power", halfW - Math.Min(40, halfW * 0.3), -halfD, h * 0.5, Back)
                };

            case ComponentForm.SupplyTerminal:
                // A valve in the ceiling: its duct comes down onto it from above.
                return new[] { Pipe("Supply", SystemKind.SupplyAir, ConnectorFlow.In, 125, 0, 0, h, Up) };

            case ComponentForm.ExtractTerminal:
                return new[] { Pipe("Extract", SystemKind.ExtractAir, ConnectorFlow.Out, 125, 0, 0, h, Up) };

            case ComponentForm.OutsideTerminal:
                // A grille on the outside wall, its duct going back through the wall into the house.
                return new[] { Pipe("Outside Air", SystemKind.OutsideAir, ConnectorFlow.Both, 125, 0, -halfD, h / 2, Back) };

            case ComponentForm.UnderfloorHeating:
                // The loop's two ends at the back of it, where they go off to the manifold.
                return new[]
                {
                    Pipe("Flow", SystemKind.Heating, ConnectorFlow.In, 16, -Math.Min(40, halfW * 0.3), -halfD, 0, Back),
                    Pipe("Return", SystemKind.Heating, ConnectorFlow.Out, 16, Math.Min(40, halfW * 0.3), -halfD, 0, Back)
                };

            case ComponentForm.HeatInterfaceUnit:
                // The network's flow in and return out of its foot, the cold in and the hot out beside them (round 258).
                return new[]
                {
                    Pipe("Network Flow", SystemKind.Heating, ConnectorFlow.In, 22, -w * 0.3, -halfD + Math.Min(60, d * 0.3), 0, Down),
                    Pipe("Network Return", SystemKind.Heating, ConnectorFlow.Out, 22, -w * 0.1, -halfD + Math.Min(60, d * 0.3), 0, Down),
                    Pipe("Cold Feed", SystemKind.ColdWater, ConnectorFlow.In, 15, w * 0.1, -halfD + Math.Min(60, d * 0.3), 0, Down),
                    Pipe("Hot Draw-off", SystemKind.HotWater, ConnectorFlow.Out, 15, w * 0.3, -halfD + Math.Min(60, d * 0.3), 0, Down) with { Feeds = true }
                };

            case ComponentForm.HotWaterCylinder when type.GasInput > 0:
                // A gas water heater: cold in and hot out of its top, and the gas to its burner's control low on its front.
                return new[]
                {
                    Pipe("Cold Feed", SystemKind.ColdWater, ConnectorFlow.In, 22, -w * 0.2, 0, h, Up),
                    Pipe("Hot Draw-off", SystemKind.HotWater, ConnectorFlow.Out, 22, w * 0.2, 0, h, Up) with { Feeds = true },
                    Pipe("Gas", SystemKind.Gas, ConnectorFlow.In, 15, 0, halfD, Math.Min(300, h * 0.2), Front)
                };

            case ComponentForm.HotWaterCylinder:
                // Cold in at the bottom, hot out of the top; the boiler's coil through it, flow in high and return out low; its immersion heater.
                return new[]
                {
                    Pipe("Cold Feed", SystemKind.ColdWater, ConnectorFlow.In, 22, 0, -halfD, 150, Back),
                    Pipe("Hot Draw-off", SystemKind.HotWater, ConnectorFlow.Out, 22, 0, 0, h, Up) with { Feeds = true },
                    Pipe("Coil Flow", SystemKind.Heating, ConnectorFlow.In, 22, -w * 0.25, -halfD, h * 0.55, Back),
                    Pipe("Coil Return", SystemKind.Heating, ConnectorFlow.Out, 22, w * 0.25, -halfD, h * 0.2, Back),
                    Cable("Immersion Heater", 0, halfD, h * 0.6, Front)
                };

            case ComponentForm.PumpingStation:
                // The drains run into its chamber, which takes them as an outfall would; the rising main leaves its top; its pump's supply.
                return new[]
                {
                    Pipe("Inlet", SystemKind.Foul, ConnectorFlow.In, 100, 0, -halfD, h * 0.6, Back) with { Feeds = true },
                    Pipe("Rising Main", SystemKind.Foul, ConnectorFlow.Out, 50, Math.Min(150, halfW * 0.5), 0, h, Up),
                    Cable("Pump", -Math.Min(150, halfW * 0.5), 0, h, Up)
                };

            case ComponentForm.FoulOutfall:
                // Where the foul drain meets the sewer: the root its drains run to.
                return new[] { Pipe("Sewer", SystemKind.Foul, ConnectorFlow.In, 100, 0, 0, 0, Down) with { Feeds = true } };

            case ComponentForm.SurfaceWaterOutfall:
            case ComponentForm.Soakaway:
                return new[] { Pipe(type.Form == ComponentForm.Soakaway ? "Soakaway" : "Sewer", SystemKind.Rainwater, ConnectorFlow.In, 100, 0, 0, 0, Down) with { Feeds = true } };

            case ComponentForm.StopValve:
                return new[] { Pipe("Cold Main", SystemKind.ColdWater, ConnectorFlow.Out, 22, 0, 0, h, Up) with { Feeds = true } };

            case ComponentForm.Sprinkler:
                // Its half-inch thread at the top, the pipe in the ceiling void over it.
                return new[] { Pipe("Sprinkler", SystemKind.Sprinkler, ConnectorFlow.In, 15, 0, 0, h, Up) };

            case ComponentForm.SprinklerValve:
                // The sprinklers' main out of the top of the valve set.
                return new[] { Pipe("Sprinkler Main", SystemKind.Sprinkler, ConnectorFlow.Out, 28, 0, 0, h, Up) with { Feeds = true } };

            case ComponentForm.GasMeter:
                return new[] { Pipe("Gas Outlet", SystemKind.Gas, ConnectorFlow.Out, 22, 0, -halfD, h * 0.3, Back) with { Feeds = true } };

            case ComponentForm.ConsumerUnit:
                // Its circuits leave from the top.
                return new[] { new Connector("Circuits", SystemKind.Power, ConnectorFlow.Out, 0, 0, -halfD + Math.Min(40, d * 0.3), h) { Points = Up, Feeds = true } };

            case ComponentForm.Socket:
            case ComponentForm.ShaverSocket:
                return new[] { Cable("Power", 0, -halfD, h / 2, Back) };

            // A charge point on its own circuit, its cable in at its back near the foot (Approved Document S 6.2e).
            case ComponentForm.EvChargePoint:
                return new[] { Cable("Power", 0, -halfD, Math.Min(150, h / 4), Back) };

            case ComponentForm.EmergencyLight:
                // Fed unswitched from the lighting circuit of where it lights, as BS 5266-1 asks, so it lights when that circuit fails.
                return new[] { Cable("Power", 0, 0, h, Up) };

            case ComponentForm.ExitSign:
                return new[] { Cable("Power", 0, -halfD, h / 2, Back) };

            case ComponentForm.AssistanceAlarm:
                // Its controller on a fused spur, the cable into the pull switch's back.
                return new[] { Cable("Power", 0, -halfD, h - 45, Back) };

            case ComponentForm.HandDryer when type.Load > 0:
                // A dryer on its own spur, its cable into its back.
                return new[] { Cable("Power", 0, -halfD, h * 0.8, Back) };

            case ComponentForm.Urinal:
                // The flush from the cold supply into its top, behind; its waste out of the wall behind its foot.
                return new[]
                {
                    Pipe("Cold Supply", SystemKind.ColdWater, ConnectorFlow.In, 15, 0, -halfD, h + 150, Back),
                    Pipe("Waste", SystemKind.Foul, ConnectorFlow.Out, 40, 0, -halfD, Math.Min(60, h / 4), Back)
                };

            // A switch on its lighting circuit, and the switch wire to the lights it turns on; a light on
            // its circuit and on what switches it.
            case ComponentForm.Switch:
            case ComponentForm.WallLight:
                return new[]
                {
                    Cable("Power", 0, -halfD, h / 2, Back),
                    new Connector("Switch Wire", SystemKind.Switching, ConnectorFlow.Both, 0, 0, -halfD, h / 2) { Points = Back }
                };

            case ComponentForm.CeilingLight:
                return new[]
                {
                    Cable("Power", 0, 0, h, Up),
                    new Connector("Switch Wire", SystemKind.Switching, ConnectorFlow.Both, 0, 0, 0, h) { Points = Up }
                };

            case ComponentForm.ExtractFan:
            {
                // Its duct out through the wall behind it - 100 mm for a small fan, 150 mm for a kitchen's - straight
                // outside, so on an extract air system only where it is ducted with others.
                var duct = type.ExtractRate > 30 ? 150 : type.ExtractRate > 15 ? 125 : 100;
                return new[]
                {
                    Pipe("Extract", SystemKind.ExtractAir, ConnectorFlow.Out, duct, 0, -halfD, h / 2, Back) with { Optional = true },
                    Cable("Power", halfW * 0.6, -halfD, h / 2, Back)
                };
            }

            case ComponentForm.CookerHood:
                return new[]
                {
                    Pipe("Extract", SystemKind.ExtractAir, ConnectorFlow.Out, 150, 0, -halfD + d * 0.4, h, Up) with { Optional = true },
                    Cable("Power", halfW - Math.Min(60, halfW * 0.2), -halfD, Math.Max(h - 120, 0), Back)
                };

            case ComponentForm.Cooker when type.GasInput > 0:
                // A gas cooker: its bayonet low at the back, and a plug for its ignition and its oven's light.
                return new[]
                {
                    Pipe("Gas", SystemKind.Gas, ConnectorFlow.In, 15, -halfW + Math.Min(100, halfW * 0.4), -halfD, 150, Back),
                    Cable("Power", halfW - Math.Min(100, halfW * 0.4), -halfD, 150, Back) with { Optional = true }
                };

            case ComponentForm.Cooker:
                return new[] { Cable("Power", 0, -halfD, 150, Back) };

            case ComponentForm.TumbleDryer when type.GasInput > 0:
                // A gas dryer: its gas low at the back.
                return new[] { Pipe("Gas", SystemKind.Gas, ConnectorFlow.In, 15, halfW - Math.Min(80, halfW * 0.3), -halfD, 150, Back) };

            case ComponentForm.GasFire:
                // Its gas up through the hearth at the back corner, to its tap.
                return new[] { Pipe("Gas", SystemKind.Gas, ConnectorFlow.In, 15, -halfW + Math.Min(60, halfW * 0.3), -halfD + Math.Min(60, d * 0.3), 0, Down) };

            case ComponentForm.OvenHousing:
                return new[] { Cable("Power", 0, -halfD, 300, Back) with { Optional = true } };

            case ComponentForm.SmokeAlarm:
            case ComponentForm.HeatAlarm:
                // Mains powered, with the cable linking it to the others alongside.
                return new[]
                {
                    Cable("Power", 0, 0, h, Up),
                    new Connector("Interlink", SystemKind.FireAlarm, ConnectorFlow.Both, 0, 0, 0, h) { Points = Up }
                };

            // A fire detection and alarm system to BS 5839-1 (round 138): the panel on a circuit of its own from the board, and its loop out to
            // the call points, sounders, beacons and detectors - each on the loop - in fire-resisting cable (Approved Document B Volume 2 5.30).
            case ComponentForm.FireAlarmPanel:
                return new[]
                {
                    Cable("Power", 0, -halfD, h - 30, Back),
                    new Connector("Loop", SystemKind.FireAlarm, ConnectorFlow.Both, 0, 0, -halfD, h - 60) { Points = Back }
                };

            // One on the ceiling is wired from above, as the detectors are; one on a wall from behind (round 250).
            case ComponentForm.VisualAlarm when type.Placement != ComponentPlacement.FaceBased:
                return new[] { new Connector("Loop", SystemKind.FireAlarm, ConnectorFlow.Both, 0, 0, 0, h) { Points = Up } };

            case ComponentForm.FireAlarmCallPoint or ComponentForm.FireAlarmSounder or ComponentForm.VisualAlarm:
                return new[] { new Connector("Loop", SystemKind.FireAlarm, ConnectorFlow.Both, 0, 0, -halfD, h / 2) { Points = Back } };

            case ComponentForm.SmokeDetector or ComponentForm.HeatDetector:
                return new[] { new Connector("Loop", SystemKind.FireAlarm, ConnectorFlow.Both, 0, 0, 0, h) { Points = Up } };

            case ComponentForm.CarbonMonoxideAlarm:
                return new[] { Cable("Power", 0, 0, h, Up) with { Optional = true } };

            case ComponentForm.Thermostat:
                // Wired to the zone it controls.
                return new[] { new Connector("Zone Control", SystemKind.Heating, ConnectorFlow.Both, 0, 0, -halfD, h / 2) { Points = Back, Domain = ConnectorDomain.Electrical } };

            default:
                return Array.Empty<Connector>();
        }
    }

    /// <summary>The connectors of a placed fitting, where they are in the building.</summary>
    public static IReadOnlyList<PlacedConnector> Placed(BimDocument document, Component component)
    {
        if (document.FindType<ComponentType>(component.TypeId) is not { } type) return Array.Empty<PlacedConnector>();
        var connectors = Of(type);
        if (connectors.Count == 0) return Array.Empty<PlacedConnector>();

        var frame = ComponentModel.FrameOf(component, ComponentHosting.BaseElevation(document, component, type));
        var (across, facing) = (frame.Mirrored ? -frame.Across : frame.Across, frame.Facing);
        return connectors.Select(connector =>
        {
            var plan = frame.Plan(connector.Across, connector.Forward);
            var (a, f, u) = connector.Points;
            var way = across * a + facing * f;
            return new PlacedConnector(connector, new Point3D(plan.X, plan.Y, frame.Base + connector.Up), (way.X, way.Y, u));
        }).ToList();
    }
}
