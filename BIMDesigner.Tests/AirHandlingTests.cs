using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Handover;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Air handling (round 244): air handling units supplying through VAV boxes to diffusers and drawing the room air back through return
/// grilles; what each moves at its design; their ducts sized to the unit's available pressure and insulated as Approved Document L
/// Volume 2's Table 4.6 asks; the unit's fan power held to its Table 6.9 and its heat recovery to 6.58; an office's outdoor air at a
/// box's least (Approved Document F Volume 2 1.32) and its recirculation (1.37); all of it saved and sent out.
/// </summary>
[Collection("Wpf")]
public class AirHandlingTests
{
    private const string Unit = "Air Handling Unit - 2.0 m³/s, Heat Recovery";
    private const string Box = "VAV Box - 200 l/s";
    private const string Diffuser = "Supply Diffuser - Square 600, 80 l/s";
    private const string Grille = "Return Air Grille - Square 600, 80 l/s";

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(type => type.Name == name);

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = Type(document, type);
        var component = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(component);
        return component;
    }

    private static BimDocument Office()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Office";
        return document;
    }

    private static Point3D End(BimDocument document, Component fitting, string name) =>
        Connectors.Placed(document, fitting).First(placed => placed.Connector.Name == name).At;

    private static Duct Lay(BimDocument document, MepSystem system, Point3D from, Point3D to, double size = 250)
    {
        var spiral = document.TypesOf<DuctType>().First(type => type.Material == DuctMaterial.GalvanisedSteel && type.Shape == DuctShape.Round && !type.Inches);
        var duct = new Duct
        {
            TypeId = spiral.Id, LevelId = document.Levels[0].Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z,
            Width = size, Height = size, Kind = system.Kind, SystemId = system.Id
        };
        document.Add(duct);
        return duct;
    }

    private static MepSystem Make(BimDocument document, SystemKind kind, params Component[] picked)
    {
        var system = MepSystems.Make(document, kind, picked).System!;
        document.Add(system);
        return system;
    }

    /// <summary>An air handling unit supplying two diffusers through a VAV box: its duct to the box's inlet, from the box's outlet to a tee, and on to each diffuser.</summary>
    private static (Component Unit, Component Box, Component[] Diffusers, MepSystem Supply, Duct ToBox, Duct FromBox) Supplied(BimDocument document, double x = 0, double y = 0)
    {
        var unit = Put(document, Unit, x, y - 6000);
        var box = Put(document, Box, x + 5000, y + 3000);
        var diffusers = new[] { Put(document, Diffuser, x + 2500, y + 4500), Put(document, Diffuser, x + 7500, y + 4500) };
        var supply = Make(document, SystemKind.SupplyAir, new[] { unit, box }.Concat(diffusers).ToArray());
        var toBox = Lay(document, supply, End(document, unit, "Supply"), End(document, box, "Inlet"), 315);
        var outlet = End(document, box, "Outlet");
        var tee = outlet with { Y = y + 4500, Z = outlet.Z + 100 };
        var fromBox = Lay(document, supply, outlet, tee, 315);
        foreach (var diffuser in diffusers) Lay(document, supply, tee, End(document, diffuser, "Supply"), 200);
        return (unit, box, diffusers, supply, toBox, fromBox);
    }

    private static string? Said(BimDocument document, Element element) =>
        AirHandling.Problems(document).FirstOrDefault(problem => ReferenceEquals(problem.Element, element))?.Text;

    [Fact]
    public void TheUnitsAndBoxesHaveTheirSpigotsSizedForTheirAir()
    {
        var document = Office();
        string[] Names(string type) => Connectors.Of(Type(document, type)).Select(connector => connector.Name).ToArray();
        Assert.Equal(new[] { "Supply", "Return", "Intake", "Exhaust", "Power", "Heating Flow", "Heating Return", "Chilled Water Flow", "Chilled Water Return", "Condensate" }, Names(Unit));
        Assert.Equal(new[] { "Inlet", "Outlet", "Power" }, Names(Box));
        Assert.Equal(new[] { "Inlet", "Outlet", "Power", "Heating Flow", "Heating Return" }, Names("VAV Box - 250 l/s, Reheat"));
        Assert.Equal(new[] { "Return" }, Names(Grille));

        // 2 m³/s at 4 m/s: √(4 x 2 / 4π) = 0.798 m, up to 800 - within its 1800 deep casing's 810. The US's 4000 cfm, 1888 l/s: 775 up to 800, but its 1500 deep casing holds 630.
        Assert.Equal(800, AirHandling.SpigotOf(Type(document, Unit)));
        Assert.Equal(630, AirHandling.SpigotOf(Type(document, "Air Handler - 4000 cfm")));

        // A box's inlet at 8 m/s: 200 l/s √(4 x 0.2 / 8π) = 178, up to 200; its outlet the round of its 350 x 250 face, √(4 x 87 500 / π) = 334.
        Assert.Equal(200, AirHandling.InletOf(Type(document, Box)));
        Assert.Equal(334, AirHandling.OutletOf(Type(document, Box)));
        Assert.Equal(200, Connectors.Of(Type(document, Box)).First().Size);

        // The coils' pipes carry their water within the heating pipes' limits: 30 kW over a 10 K drop, 0.718 kg/s.
        var coil = Connectors.Of(Type(document, Unit)).First(connector => connector.Name == "Heating Flow").Size;
        Assert.Equal(HeatingPipes.Required(PipeMaterial.GalvanisedSteel, 30_000 / (HeatingPipes.SpecificHeat * 10), 50)!.Outside, coil);

        // A fan-assisted box needs its power; a plain one's controller is optional.
        Assert.True(Connectors.Of(Type(document, Box)).Single(connector => connector.Name == "Power").Optional);
        Type(document, Box).SpecificFanPower = 0.4;
        Assert.False(Connectors.Of(Type(document, Box)).Single(connector => connector.Name == "Power").Optional);

        // Its spigots in its model where its connectors are, and tagged on plan.
        Assert.Equal("AHU", ComponentModel.PlanLabel(Type(document, Unit)));
        Assert.Equal("VAV", ComponentModel.PlanLabel(Type(document, Box)));
        Assert.Equal("RA", ComponentModel.PlanLabel(Type(document, Grille)));
        Assert.Contains(ComponentModel.Parts(Type(document, Unit)), part => part.Shape == ComponentModel.PartShape.Upright && Math.Abs(part.To - part.From - 800) < 1e-6 && Math.Abs(part.Bottom - 2000) < 1e-6);
    }

    [Fact]
    public void AVavBoxPassesTheAirOfTheDiffusersBeyondIt()
    {
        var document = Office();
        var (unit, box, diffusers, supply, toBox, fromBox) = Supplied(document);
        var network = DuctNetworks.Trace(document, supply);

        // Each diffuser on the unit's system draws the 80 l/s it is selected for; the box passes both's, 160 l/s, and is no end of a run itself.
        Assert.All(diffusers, diffuser => Assert.Equal(80, network.Draws[diffuser], 6));
        Assert.Equal(160, network.Boxes[box], 6);
        Assert.Equal(diffusers.ToHashSet(), network.Beyond[box].ToHashSet());
        Assert.Equal(160, network.Loads[toBox].Flow, 6);
        Assert.Equal(2, network.Loads[toBox].Terminals);
        Assert.Equal(160, network.Loads[fromBox].Flow, 6);
        Assert.Same(box, network.Leaving[fromBox]);
        Assert.False(network.FirstDuct.ContainsKey(box));
        Assert.Empty(network.Unreached);

        // Through the box its maker's 50 Pa at 200 l/s, as the square of the air: 50 (160 / 200)² = 32 Pa on each run; its outlet no bend of the ducts'.
        var paths = DuctNetworks.Paths(document, network);
        Assert.Equal(2, paths.Count);
        Assert.All(paths, path => Assert.Equal(32, path.Boxes, 6));
        Assert.All(paths, path => Assert.Equal(path.Friction + path.Fittings + path.Device + 32, path.Pressure, 6));
        Assert.Equal(0, DuctNetworks.JunctionLoss(document, network, fromBox));
        Assert.Equal(32, DuctNetworks.IndexOf(document, network).Boxes, 6);
        Assert.Contains(", 32 through the VAV boxes", DuctNetworks.Describe(document, toBox));

        // Its ducts are kept to what the unit's fans have for them, 400 Pa - not a home's Table 1.8 - and sized to it with no home's 2.5 m/s.
        Assert.Equal(400, DuctNetworks.LimitOf(document, network, 160));
        Assert.Equal((double.PositiveInfinity, double.PositiveInfinity), DuctNetworks.Velocities(document, toBox, network.Loads[toBox]));
        Assert.DoesNotContain(DuctNetworks.Problems(document), problem => problem.Text.Contains("Table 1.8"));

        // What the box says, and the unit: all 160 l/s outdoor air, nothing returned.
        Assert.Equal("2 terminals beyond it want 160 l/s at their design - its most 200 l/s, its least 60 l/s", AirHandling.Describe(document, box));
        Assert.Equal(new AirFlows(160, 0, 160, 0), AirHandling.Flows(document, unit));
        Assert.StartsWith("Supplies 160 l/s, 100", AirHandling.Describe(document, unit));
        Assert.Null(Said(document, box));

        // The diffusers want more than the box's most; its least above its most.
        Type(document, Box).Airflow = 150;
        Assert.Equal("the terminals beyond it want 160 l/s at their design - it passes 150 l/s at most", Said(document, box));
        Type(document, Box).Airflow = 200;
        Type(document, Box).MinimumAirflow = 250;
        Assert.StartsWith("its least airflow, 250 l/s, is more than its most, 200 l/s", Said(document, box));
        Type(document, Box).MinimumAirflow = 60;

        // A diffuser on the unit's system with no rated airflow says so.
        Type(document, Diffuser).RatedAirflow = 0;
        Assert.Contains("its rated airflow is not given", Said(document, diffusers[0]));
    }

    [Fact]
    public void ABoxWithNothingBeyondItYetIsTakenAtItsMost()
    {
        var document = Office();
        var unit = Put(document, Unit, 0, -6000);
        var box = Put(document, Box, 5000, 3000);
        var supply = Make(document, SystemKind.SupplyAir, unit, box);
        var duct = Lay(document, supply, End(document, unit, "Supply"), End(document, box, "Inlet"), 315);
        var network = DuctNetworks.Trace(document, supply);
        Assert.Equal(200, network.Boxes[box], 6);
        Assert.Equal(200, network.Draws[box], 6);
        Assert.Equal(200, network.Loads[duct].Flow, 6);
        Assert.Same(duct, network.FirstDuct[box]);
        Assert.False(network.Beyond.ContainsKey(box));
        Assert.Equal("Nothing ducted beyond it yet: taken at its most 200 l/s, its least 60 l/s", AirHandling.Describe(document, box));
        Assert.Equal(200, AirHandling.Flows(document, unit).Supply, 6);
    }

    [Fact]
    public void ReturnAirComesBackAndTheUnitTakesInAndLetsOutWhatItDoesNotRecirculate()
    {
        var document = Office();
        var (unit, _, _, _, _, _) = Supplied(document);
        var grille = Put(document, Grille, 5000, 1500);
        var back = Make(document, SystemKind.ReturnAir, unit, grille);
        var returning = Lay(document, back, End(document, grille, "Return"), End(document, unit, "Return"), 315);
        Assert.True(SystemKind.ReturnAir.DrawsBack());
        Assert.Equal("Return Air", SystemKind.ReturnAir.Title());

        // 160 l/s supplied, 80 returned. All outdoor air: 160 taken in, and the 80 returned all let out.
        var returned = DuctNetworks.Trace(document, back);
        Assert.Equal(80, returned.Loads[returning].Flow, 6);
        Assert.Equal(new AirFlows(160, 80, 160, 80), AirHandling.Flows(document, unit));

        // 75% outdoor air: 120 taken in, 40 recirculated, and of the 80 returned 40 let out.
        var type = Type(document, Unit);
        type.OutdoorAirShare = 0.75;
        var flows = AirHandling.Flows(document, unit);
        Assert.Equal(new AirFlows(160, 80, 120, 40), flows);
        Assert.Equal(40, flows.Recirculated, 6);

        // Its intake's louvre draws what it takes in, its exhaust's what it lets out - each by the spigot its duct runs back to.
        var intake = Put(document, "Outside Terminal - 125", -3000, -6000);
        var exhaust = Put(document, "Outside Terminal - 125", -3000, -4000);
        var outside = Make(document, SystemKind.OutsideAir, unit, intake, exhaust);
        Lay(document, outside, End(document, unit, "Intake"), End(document, intake, "Outside Air"), 250);
        Lay(document, outside, End(document, unit, "Exhaust"), End(document, exhaust, "Outside Air"), 250);
        var air = DuctNetworks.Trace(document, outside);
        Assert.Equal(120, air.Draws[intake], 6);
        Assert.Equal(40, air.Draws[exhaust], 6);

        // Recirculating with nothing coming back says so.
        document.Remove(returning);
        Assert.Contains(AirHandling.Problems(document), problem => ReferenceEquals(problem.Element, unit) && problem.Text.StartsWith("it recirculates 25% of what it supplies, but no return air comes back to it"));
    }

    [Fact]
    public void TheUnitsFanPowerIsHeldToTable69AndItRecoversHeatAs658Asks()
    {
        // Table 6.9: 2.0 W/(l/s) with heating and cooling, 1.9 heating only, 1.5 otherwise; 1.0 more for HEPA filters, 0.1 for a humidifier.
        var document = Office();
        var (unit, box, _, _, _, _) = Supplied(document);
        var type = Type(document, Unit);
        Assert.Equal((2.0, "a central balanced system with heating and cooling"), AirHandling.FanPowerLimit(document, unit, type));
        type.Hepa = true;
        type.Humidifier = true;
        Assert.Equal((3.1, "a central balanced system with heating and cooling, 2.0 - and 1.0 for its HEPA filters, 0.1 for its humidifier"), AirHandling.FanPowerLimit(document, unit, type));
        (type.Hepa, type.Humidifier) = (false, false);
        type.CoolingOutput = 0;
        Assert.Equal(1.9, AirHandling.FanPowerLimit(document, unit, type).Limit);
        type.HeatOutput = 0;
        Assert.Equal(1.5, AirHandling.FanPowerLimit(document, unit, type).Limit);

        // Heated by its boxes' reheat coils, and cooled by its own coil: with heating and cooling.
        type.CoolingOutput = 40_000;
        Assert.Equal(1.5, AirHandling.FanPowerLimit(document, unit, type).Limit);
        box.TypeId = Type(document, "VAV Box - 250 l/s, Reheat").Id;
        Assert.Equal(2.0, AirHandling.FanPowerLimit(document, unit, type).Limit);

        // 1.8 is within 2.0; 2.2 is not.
        Assert.Null(Said(document, unit));
        type.SpecificFanPower = 2.2;
        Assert.Equal("its specific fan power is 2.2 W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) asks no more than 2.0 of a central balanced system with heating and cooling", Said(document, unit));
        type.SpecificFanPower = 0;
        Assert.StartsWith("its specific fan power is not given - Approved Document L Volume 2 (6.52, Table 6.9) asks no more than 2.0", Said(document, unit));
        type.SpecificFanPower = 1.8;

        // Balanced - air comes back to it - with no heat recovery: 6.58. Supplying alone it is not a balanced system.
        type.HeatRecovery = 0;
        Assert.Null(Said(document, unit));
        var grille = Put(document, Grille, 5000, 1500);
        Make(document, SystemKind.ReturnAir, unit, grille);
        Assert.Contains("Approved Document L Volume 2 (6.58)", Said(document, unit));

        // Its available pressure is what its ducts are sized to.
        type.HeatRecovery = 0.75;
        type.AvailablePressure = 0;
        Assert.StartsWith("its available pressure is not given", Said(document, unit));
        type.AvailablePressure = 400;

        // A fan assisted box: 0.5 W/(l/s).
        var boxType = Type(document, "VAV Box - 250 l/s, Reheat");
        boxType.SpecificFanPower = 0.6;
        Assert.Equal("its fan's specific fan power is 0.6 W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) keeps a fan assisted terminal VAV unit's to 0.5", Said(document, box));

        // A home's or the US's are not held to Approved Document L Volume 2.
        type.SpecificFanPower = 2.5;
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.Null(Said(document, unit));
        Assert.Null(Said(document, box));
    }

    [Fact]
    public void ItsSupplyDuctsAreInsulatedAsTable46AsksWorkedByIso12241()
    {
        // 21 mm at 0.025 W/mK round a duct at 35 °C in still air at 15 °C: the face at 21.2 °C, convection 1.32 (6.2 / 0.6)^¼ = 2.367
        // and radiation 0.05 σ (288.15² + 294.35²)(582.5) = 0.280 W/m²K - 16.42 W/m², against Table 4.6's 16.34 for its indicative 21 mm.
        Assert.Equal(16.424, AirHandling.DuctFlux(21, 0.025, 35, 15), 2);
        // 36 mm round one at 13 °C in air at 25 °C gains 6.36 W/m², against the table's 6.45 for 36 mm.
        Assert.Equal(-6.363, AirHandling.DuctFlux(36, 0.025, 13, 25), 2);

        // At 0.04 W/mK: 30 mm loses 17.82, 35 mm 15.94 - 35 for heating; cooling 55 mm gains 6.60, 60 mm 6.16 - 60.
        Assert.Equal(17.824, AirHandling.DuctFlux(30, 0.04, 35, 15), 2);
        Assert.Equal(6.159, -AirHandling.DuctFlux(60, 0.04, 13, 25), 2);

        var document = Office();
        var (unit, _, _, supply, toBox, _) = Supplied(document);
        var (thickness, rule) = DuctNetworks.InsulationAsked(document, toBox)!.Value;
        Assert.Equal(60, thickness);
        Assert.StartsWith("Approved Document L Volume 2 (4.25, Table 4.6) insulates a duct delivering cooled air so it gains no more than 6.45 W/m²", rule);
        Assert.Contains(DuctNetworks.Problems(document, supply), problem => ReferenceEquals(problem.Element, toBox) && problem.Text.StartsWith("not insulated - Approved Document L Volume 2 (4.25"));
        toBox.Insulation = 60;
        Assert.DoesNotContain(DuctNetworks.Problems(document, supply), problem => ReferenceEquals(problem.Element, toBox) && problem.Text.Contains("4.25"));

        // Heating only: 35 mm. Neither: none.
        var type = Type(document, Unit);
        type.CoolingOutput = 0;
        Assert.Equal(35, DuctNetworks.InsulationAsked(document, toBox)!.Value.Thickness);
        type.HeatOutput = 0;
        Assert.Null(DuctNetworks.InsulationAsked(document, toBox));
        Assert.Null(AirHandling.InsulationAsked(document, unit));
    }

    /// <summary>Two offices side by side, 10 m by 6 m, their walls round them.</summary>
    private static (BimDocument Document, Room First, Room Second) Offices()
    {
        var document = Office();
        var partition = document.TypesOf<WallType>().First(each => each.Name == "Interior - Partition 125mm").Id;
        void Wall(double x1, double y1, double x2, double y2) =>
            document.Add(new Wall { Start = new Point2D(x1, y1), End = new Point2D(x2, y2), TypeId = partition, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        Wall(0, 0, 20000, 0);
        Wall(20000, 0, 20000, 6000);
        Wall(20000, 6000, 0, 6000);
        Wall(0, 6000, 0, 0);
        Wall(10000, 0, 10000, 6000);
        var first = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(5000, 3000), Name = "Open Office" };
        var second = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(15000, 3000), Name = "Open Office" };
        document.Add(first);
        document.Add(second);
        return (document, first, second);
    }

    [Fact]
    public void ABoxTurnedDownToItsLeastStillGivesItsOfficeItsOutdoorAir()
    {
        // Twelve people in 60 m²: 10 l/s a person, 120, against 1 l/s a square metre, 60 - 120 l/s; the box's two diffusers serve it all.
        var (document, room, _) = Offices();
        room.OccupantCount = 12;
        var (_, box, diffusers, _, _, _) = Supplied(document, 0, 0);
        Assert.Equal((120.0, 12), WindowRules.OfficeOutdoorAir(document, room, room.GetBoundary(document).Polygon));

        // At its least, 60 l/s, all outdoor air: 60 of the 120 asked.
        Assert.Equal("at its least airflow, 60 l/s, it gives 60 l/s of outdoor air - Approved Document F Volume 2 (1.32) asks 120 l/s for the office rooms its diffusers serve: 10 l/s a person or 1 l/s a square metre, whichever is more",
            Said(document, box));
        Type(document, Box).MinimumAirflow = 120;
        Assert.Null(Said(document, box));

        // Half of it recirculated: 60 l/s of outdoor air at its least again - and the room's diffusers give it 80 of its 120 at their design.
        Type(document, Unit).OutdoorAirShare = 0.5;
        Assert.StartsWith("at its least airflow, 120 l/s, it gives 60 l/s of outdoor air", Said(document, box));
        Assert.Contains("its supply terminals give 80 l/s of outdoor air for 12 people", WindowRules.Verdict(document, room) ?? string.Empty);
        Assert.Equal(0.5, AirHandling.OutdoorShareOf(document, diffusers[0]));
    }

    [Fact]
    public void AnOfficesRecirculationCanRunOnOutdoorAirBeDisinfectedOrTakeHepaFilters()
    {
        var (document, _, _) = Offices();
        var unit = Put(document, Unit, 10000, -6000);
        var first = Put(document, Diffuser, 5000, 3000);
        var second = Put(document, Diffuser, 15000, 3000);
        Make(document, SystemKind.SupplyAir, unit, first, second);
        var type = Type(document, Unit);
        string? Recirculating() => AirHandling.Problems(document).FirstOrDefault(problem => ReferenceEquals(problem.Element, unit) && problem.Text.Contains("(1.37)"))?.Text;

        // All outdoor air: nothing goes round.
        Assert.Null(Recirculating());
        type.OutdoorAirShare = 0.3;
        Assert.Equal("it recirculates 70% of its air between 2 rooms with nothing to lower the risk of an airborne infection going round them - Approved Document F Volume 2 (1.37) has an office's recirculating system able to run on 100% outdoor air, disinfect what it recirculates with UV-C, or take HEPA filters",
            Recirculating());

        foreach (var safeguard in new[] { RecirculationSafeguard.FullOutdoorAir, RecirculationSafeguard.UltravioletC, RecirculationSafeguard.HepaReady })
        {
            type.Safeguard = safeguard;
            Assert.Null(Recirculating());
        }

        type.Safeguard = RecirculationSafeguard.None;
        type.Hepa = true;
        Assert.Null(Recirculating());
        type.Hepa = false;

        // Serving one room, it recirculates nothing between rooms.
        MepSystems.FedBy(document, unit, SystemKind.SupplyAir)[0].Members.Remove(second.Id);
        Assert.Null(Recirculating());
        Assert.Equal("UV-C irradiation", AirHandling.Title(RecirculationSafeguard.UltravioletC));
    }

    [Fact]
    public void ItIsSavedAndSentOutAsIfcsAirHandlerAirTerminalBoxAndGrille()
    {
        var document = Office();
        var (unit, box, _, _, _, _) = Supplied(document);
        var grille = Put(document, Grille, 5000, 1500);
        var back = Make(document, SystemKind.ReturnAir, unit, grille);
        Lay(document, back, End(document, grille, "Return"), End(document, unit, "Return"), 315);
        var type = Type(document, Unit);
        (type.OutdoorAirShare, type.Safeguard, type.Hepa, type.Humidifier) = (0.3, RecirculationSafeguard.UltravioletC, true, true);

        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var kept = Type(loaded, Unit);
        Assert.Equal((2000.0, 400.0, 0.75, 1.8, 30_000.0, 40_000.0), (kept.Airflow, kept.AvailablePressure, kept.HeatRecovery, kept.SpecificFanPower, kept.HeatOutput, kept.CoolingOutput));
        Assert.Equal((0.3, RecirculationSafeguard.UltravioletC, true, true), (kept.OutdoorAirShare, kept.Safeguard, kept.Hepa, kept.Humidifier));
        Assert.Equal((200.0, 60.0, 50.0), (Type(loaded, Box).Airflow, Type(loaded, Box).MinimumAirflow, Type(loaded, Box).PressureLoss));
        Assert.Equal(2500, Type(loaded, "VAV Box - 250 l/s, Reheat").HeatOutput);
        Assert.Equal(1, Type(loaded, "Fan Coil Unit - Ceiling Void 3.0 kW").OutdoorAirShare);
        var returned = loaded.All<MepSystem>().Single(each => each.Kind == SystemKind.ReturnAir);
        Assert.Equal("Return 1", returned.Name);
        Assert.Single(loaded.All<Duct>(), duct => duct.Kind == SystemKind.ReturnAir);

        using var model = IfcExport.Build(document);
        Assert.Equal(IfcUnitaryEquipmentTypeEnum.AIRHANDLER, Assert.Single(model.Instances.OfType<IIfcUnitaryEquipment>()).PredefinedType);
        var ifcBox = Assert.Single(model.Instances.OfType<IIfcAirTerminalBox>());
        Assert.Equal(IfcAirTerminalBoxTypeEnum.VARIABLEFLOWPRESSUREINDEPENDANT, ifcBox.PredefinedType);
        var common = ifcBox.IsDefinedBy.Select(by => by.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Single(set => set.Name == "Pset_AirTerminalBoxTypeCommon")
            .HasProperties.OfType<IIfcPropertySingleValue>().ToDictionary(property => property.Name.ToString(), property => property.NominalValue?.Value);
        Assert.Equal(false, common["HasFan"]);
        Assert.Equal("NONE", common["ReheatType"]?.ToString());
        Assert.Contains(model.Instances.OfType<IIfcAirTerminal>(), terminal => terminal.PredefinedType == IfcAirTerminalTypeEnum.GRILLE);
        Assert.Contains(model.Instances.OfType<IIfcDistributionSystem>(), each => each.PredefinedType == IfcDistributionSystemEnum.AIRCONDITIONING && each.Name == "Return 1");

        // Read back, the air conditioning system its name says returns is return air; the ventilation one supply.
        var read = IfcImport.Read(model).Document;
        Assert.Contains(read.All<MepSystem>(), each => each.Kind == SystemKind.ReturnAir);
        Assert.Contains(read.All<MepSystem>(), each => each.Kind == SystemKind.SupplyAir);
    }

    [Fact]
    public void UnitsAndBoxesAreClassifiedCostedKeptUpAndOfferedToTheirCountry()
    {
        var document = Office();
        var (unit, box, _, _, _, _) = Supplied(document);
        var type = Type(document, Unit);
        Assert.Equal("Pr_60_65_03_87", LibraryClassification.CodeFor(type));
        type.HeatRecovery = 0;
        Assert.Equal("Pr_60_65_03_86", LibraryClassification.CodeFor(type));
        type.HeatRecovery = 0.75;
        Assert.Equal("Pr_70_65_04_94", LibraryClassification.CodeFor(Type(document, Box)));
        Assert.Equal("Pr_70_65_04_92", LibraryClassification.CodeFor(Type(document, "VAV Box - 250 l/s, Reheat")));
        Type(document, Box).SpecificFanPower = 0.4;
        Assert.Equal("Pr_70_65_04_93", LibraryClassification.CodeFor(Type(document, Box)));
        Type(document, Box).SpecificFanPower = 0;
        Assert.Equal("Pr_70_65_04_03", LibraryClassification.CodeFor(Type(document, Grille)));

        // A unit that cools is air conditioning (NRM1 5.6); one that does not, ventilation (5.7); both D3040 with their boxes.
        Assert.Equal(("5.6", "D3040"), (CostPlanning.Nrm1(document, unit).Code, CostPlanning.UniFormat(document, unit).Code));
        type.CoolingOutput = 0;
        Assert.Equal("5.7", CostPlanning.Nrm1(document, unit).Code);
        type.CoolingOutput = 40_000;
        Assert.Equal("D3040", CostPlanning.UniFormat(document, box).Code);

        // Kept up: its filters every three months, a service each year; a box checked each year.
        var asset = Assets.Of(document).Single(each => ReferenceEquals(each.Element, unit));
        Assert.Equal(AssetKind.AirHandlingUnit, asset.Kind);
        Assert.Equal("AHU-01", asset.Tag);
        Assert.Contains(MaintenanceLibrary.For(document, asset), task => task.Name == "Check the filters and change them");
        Assert.Contains(MaintenanceLibrary.For(document, asset), task => task.Name == "Service the air handling unit");
        var boxAsset = Assets.Of(document).Single(each => ReferenceEquals(each.Element, box));
        Assert.Equal("VAV-01", boxAsset.Tag);
        Assert.Contains(MaintenanceLibrary.For(document, boxAsset), task => task.Name == "Check the VAV box");

        // Its fans on its circuit: 1.8 W/(l/s) x 2000 l/s, 3.6 kW; its coils' water on the heating and chilled water.
        Assert.Equal(3600, Circuits.LoadOf(type), 6);
        Assert.True(ChilledWater.IsTerminal(ComponentForm.AirHandlingUnit));
        Assert.Equal(40_000, ChilledWater.OutputOf(type));

        // England's are offered to England; the US's in cfm to the US.
        Assert.True(ProjectTemplates.Fits(document, type));
        Assert.False(ProjectTemplates.Fits(document, Type(document, "Air Handler - 4000 cfm")));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.True(ProjectTemplates.Fits(document, Type(document, "VAV Box - 400 cfm")));
        Assert.True(ProjectTemplates.Fits(document, Type(document, "Return Grille - 24 x 24 in, 300 cfm")));
        Assert.False(ProjectTemplates.Fits(document, Type(document, Box)));
        Assert.Equal(4000 * Ventilation.LitresPerCfm, Type(document, "Air Handler - 4000 cfm").Airflow, 6);
    }
}
