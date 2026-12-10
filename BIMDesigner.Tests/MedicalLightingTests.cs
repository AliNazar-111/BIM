using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's lighting circuits by Health Technical Memorandum 06-01 (2017) chapter 15, round 217: a room's clinical risk grade
/// from its name (4.18 to 4.22); two lighting circuits from two sources in grade C and above, one of them essential (15.78, 15.79), all
/// essential in grades A and B (15.93); radials of 10 A at most (15.73), never on Medical IT (15.81); an operating light on a dedicated
/// battery inverter (15.82, 15.95); emergency lights on the essential supply where there is one (15.97).
/// </summary>
[Collection("Wpf")]
public class MedicalLightingTests
{
    private const string Htm = "Health Technical Memorandum 06-01";

    private const string Theatre = "Operating Theatre Light - Twin Head Pendant, LED";

    /// <summary>A hospital storey's run of rooms 4 m wide and 5 m deep in the 330 brick, cut by 125 partitions, a room named in each.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        var (length, depth) = (4000.0 * names.Length, 5000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level, UnconnectedHeight = 3000 });
        for (var i = 1; i < names.Length; i++) document.Add(new Wall { Start = new Point2D(4000 * i, 0), End = new Point2D(4000 * i, depth), TypeId = inside.Id, LevelId = level, UnconnectedHeight = 3000 });
        var rooms = names.Select((name, i) => new Room { LevelId = level, Location = new Point2D(4000 * i + 2000, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static MepSystem Circuit(BimDocument document, Component board, params Component[] fittings)
    {
        var (system, refusal) = MepSystems.Make(document, SystemKind.Power, fittings.Prepend(board).ToList());
        Assert.True(system is not null, refusal);
        document.Add(system!);
        return system!;
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return MedicalLighting.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void ARoomsClinicalRiskGradeIsReadFromItsName()
    {
        char? Grade(string name) => MedicalLocations.GradeOf(new Room { Name = name });
        Assert.All(new[] { "Operating Theatre 1", "Anaesthetic Room", "Resus Room", "Cardiac Catheter Lab", "Coronary Care Ward", "MRI Scanner Room", "CT Room" }, name => Assert.Equal('A', Grade(name)));
        Assert.All(new[] { "Labour Room 2", "Endoscopy Room", "Dialysis Bay", "X-Ray Room", "Ultrasound Room", "Physiotherapy Gym" }, name => Assert.Equal('B', Grade(name)));
        Assert.All(new[] { "Ward Bay A", "Treatment Room", "Recovery Bay" }, name => Assert.Equal('C', Grade(name)));
        Assert.Equal('D', Grade("Consulting Room 4"));
        Assert.All(new[] { "Ward Office", "Main Corridor", "Linen Store" }, name => Assert.Null(Grade(name)));

        var document = BimDocument.CreateDefault();
        var light = document.TypesOf<ComponentType>().First(each => each.Name == Theatre);
        Assert.True(MedicalLighting.OperatingLight(light));
        Assert.False(MedicalLighting.General(light));
        Assert.True(MedicalLighting.General(document.TypesOf<ComponentType>().First(each => each.Name == "Ceiling Light - Flush")));
        Assert.False(MedicalLighting.General(document.TypesOf<ComponentType>().First(each => each.Name == "Emergency Light - Non-maintained LED 3 h")));
        Assert.Equal("Pr_70_70_48", LibraryClassification.CodeFor(light));
    }

    [Fact]
    public void ClinicalRoomsHaveTwoLightingSourcesOneEssentialAndGradesAAndBAllEssential()
    {
        var (document, rooms) = Box("Ward Bay A", "Labour Room", "Electrical Store");
        var board = Put(document, "Consumer Unit - 12 Way", 10000, 4800);
        // A ward bay's two lights on one circuit.
        var first = Circuit(document, board, Put(document, "Ceiling Light - Flush", 1000, 2500), Put(document, "Ceiling Light - Flush", 3000, 2500));
        Assert.Equal($"its lights are all on one circuit, {first.Name} - {Htm} (15.78) asks a room of clinical risk grade C and above - a Group 1 or 2 medical location - two lighting "
            + "circuits from two different sources of supply, one of them the secondary power supply", Assert.Single(Said(document, rooms[0])));

        // A third light on a second circuit, both on the normal supply; then the second essential.
        var second = Circuit(document, board, Put(document, "Ceiling Light - Flush", 2000, 1000));
        Assert.Equal($"none of its lighting circuits, {first.Name}, {second.Name}, is on the essential supply - {Htm} (15.78, 15.79) asks one of a clinical room's two lighting circuits "
            + "from the secondary power supply, for its standby lighting", Assert.Single(Said(document, rooms[0])));
        second.Supply = CircuitSupply.Essential;
        Assert.Empty(Said(document, rooms[0]));

        // A labour room, grade B: two circuits, one essential - the other wants to be too.
        var normal = Circuit(document, board, Put(document, "Ceiling Light - Flush", 5000, 2500));
        var essential = Circuit(document, board, Put(document, "Ceiling Light - Flush", 7000, 2500));
        essential.Supply = CircuitSupply.Essential;
        Assert.Equal($"its lighting circuit {normal.Name} is on the normal supply - {Htm} (15.93) has a room of clinical risk grade B in general with its whole lighting on the secondary power supply, "
            + "for 100% standby lighting", Assert.Single(Said(document, rooms[1])));
        normal.Supply = CircuitSupply.Essential;
        Assert.Empty(Said(document, rooms[1]));

        // An emergency light in the store on a normal circuit: the building has a secondary supply, so it wants it.
        var emergency = Circuit(document, board, Put(document, "Emergency Light - Non-maintained LED 3 h", 10000, 2500));
        Assert.Equal($"its emergency light, Emergency Light - Non-maintained LED 3 h, is on circuit {emergency.Name}, on the normal supply - {Htm} (15.97) asks emergency luminaires, "
            + "self-contained or central battery, connected to circuits from the secondary supply where one is available", Assert.Single(Said(document, rooms[2])));
        emergency.Supply = CircuitSupply.Essential;
        Assert.Empty(Said(document, rooms[2]));
    }

    [Fact]
    public void ATheatresLightsAreTenAmpRadialsOffMedicalItAndItsOperatingLightHasItsOwnInverter()
    {
        var (document, rooms) = Box("Operating Theatre 1", "Electrical Store");
        var board = Put(document, "Consumer Unit - 12 Way", 6000, 4800);
        var general = Circuit(document, board, Put(document, "Ceiling Light - Flush", 1000, 1000), Put(document, "Ceiling Light - Flush", 3000, 1000));
        var it = Circuit(document, board, Put(document, "Ceiling Light - Flush", 1000, 4000));
        var lamp = Circuit(document, board, Put(document, Theatre, 2000, 2500));
        (general.Supply, general.Breaker, it.Supply) = (CircuitSupply.Essential, 16, CircuitSupply.MedicalIt);
        Assert.Equal(new[]
        {
            $"its lighting circuit {general.Name} is protected at 16 A - {Htm} (15.73) asks lighting circuits wired radial, their protective device 10 A at most",
            $"its lighting circuit {it.Name} is on a Medical IT system - {Htm} (15.81) asks no lighting circuit connected to a Medical IT system",
            $"its operating light, {Theatre}, is on circuit {lamp.Name}, on the normal supply - {Htm} (15.82, 15.95) asks an operating theatre's lamps a dedicated tertiary supply, "
            + "a battery inverter unit lasting 3 h at least, itself fed from the secondary power supply"
        }, Said(document, rooms[0]));

        // A 10 A circuit, the second on the essential supply; the operating light on its own UPS circuit - then a socket on that circuit too.
        (general.Breaker, it.Supply, lamp.Supply) = (10, CircuitSupply.Essential, CircuitSupply.Ups);
        Assert.Empty(Said(document, rooms[0]));
        var shared = Circuit(document, board, Put(document, Theatre, 2000, 3500), Put(document, "Socket - Double", 300, 300));
        shared.Supply = CircuitSupply.Ups;
        Assert.Equal($"its operating light, {Theatre}, shares circuit {shared.Name} with other fittings - {Htm} (15.82) asks an operating theatre's lamps a dedicated tertiary supply of their own",
            Assert.Single(Said(document, rooms[0])));
        lamp.Supply = CircuitSupply.MedicalIt;
        Assert.Contains($"its operating light, {Theatre}, is on the Medical IT circuit {lamp.Name} - {Htm} (15.82) asks operating theatre lights never on a Medical IT system or its UPS, "
            + "but on a dedicated tertiary supply of their own", Said(document, rooms[0]));
    }
}
