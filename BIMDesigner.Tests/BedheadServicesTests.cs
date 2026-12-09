using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's bedhead services by Health Technical Memorandum 08-03 (2013), round 215: twin socket-outlets by the chapter 15
/// matrix, a low socket for each electric bed (7.8), one phase a room (7.12), sockets and switches clear of gas outlets (7.13), no ceiling
/// light over a patient's head (8.4 Note), a pull-cord call in a patient's sanitary space (10.44).
/// </summary>
[Collection("Wpf")]
public class BedheadServicesTests
{
    private const string Htm = "Health Technical Memorandum 08-03";

    /// <summary>A hospital storey's run of rooms 6 m wide and 6 m deep in the 330 brick, cut by 125 partitions, a room named in each; the south wall's inner face at y 165.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        var (length, depth) = (6000.0 * names.Length, 6000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level, UnconnectedHeight = 3000 });
        for (var i = 1; i < names.Length; i++) document.Add(new Wall { Start = new Point2D(6000 * i, 0), End = new Point2D(6000 * i, depth), TypeId = inside.Id, LevelId = level, UnconnectedHeight = 3000 });
        var rooms = names.Select((name, i) => new Room { LevelId = level, Location = new Point2D(6000 * i + 3000, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);

    private static Component Put(BimDocument document, string type, double x, double y, double? elevation = null)
    {
        var family = Type(document, type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = elevation ?? family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A hospital bed with its head to the north wall - a bed's head is at its back, facing south as it comes - its middle at x.</summary>
    private static Component Bed(BimDocument document, double x) => Put(document, "Hospital Bed - 1000 x 2370", x, 6000 - 165 - 2370 / 2.0);

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return BedheadServices.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreReadAgainstTheMatrixAndFittingsByTheirNames()
    {
        (double, string)? Row(string name) => BedheadServices.RowOf(new Room { Name = name }) is { } row ? (row.Twin, row.Per) : null;
        Assert.Equal((4, "bed space"), Row("Ward Bay A"));
        Assert.Equal((14, "bed space"), Row("Critical Care Bay 1"));
        Assert.Equal((10, "bed space"), Row("HDU Bay"));
        Assert.Equal((14, "bed space"), Row("CCU Bed 2"));
        Assert.Equal((10, "cot space"), Row("Neonatal Intensive Care"));
        Assert.Equal((6, "cot space"), Row("Neonatal Unit"));
        Assert.Equal((14, "trolley space"), Row("Resus Room"));
        Assert.Equal((6, "bed space"), Row("Recovery Bay"));
        Assert.Equal((14, "station"), Row("Dialysis Station 3"));
        Assert.Equal((14, "bed space"), Row("Emergency Admissions Bay"));
        Assert.Equal((8, "room"), Row("Treatment Room"));
        Assert.Equal((6, "trolley space"), Row("Plaster Room"));
        Assert.Equal((4, "room"), Row("Birthing Room 1"));
        Assert.All(new[] { "Ward Office", "Dirty Utility", "Patient En-suite", "Staff Room", "Consulting Room" }, name => Assert.Null(Row(name)));

        var (document, _) = Box("Store");
        Assert.True(BedheadServices.Electric(Type(document, "Hospital Bed - 1000 x 2370")));
        Assert.False(BedheadServices.Electric(Type(document, "Bed - Single 900 x 1900")));
        Assert.Equal(1, BedheadServices.Twins(Type(document, "Socket - Double")));
        Assert.Equal(0.5, BedheadServices.Twins(Type(document, "Socket - Double").Duplicate("Socket - Single")));
        Assert.True(BedheadServices.PatientSanitary(new Room { Name = "Patient En-suite" }));
        Assert.True(BedheadServices.PatientSanitary(new Room { Name = "Assisted Bathroom" }));
        Assert.False(BedheadServices.PatientSanitary(new Room { Name = "Staff WC" }));
        document.ProjectInformation.BuildingType = "Office";
        Assert.Empty(BedheadServices.Problems(document));
    }

    [Fact]
    public void BedSpacesHaveTheMatrixsSocketsALowOneForEachElectricBedAndNoLightOverAHead()
    {
        var (document, rooms) = Box("Ward Bay A", "Critical Care Bay 1", "Treatment Room");
        // Two electric beds in the ward bay, three sockets: one low by the first bed, two up on the trunking by it; a ceiling light over its head.
        Bed(document, 1500);
        Bed(document, 4500);
        Put(document, "Socket - Double", 900, 5700);
        Put(document, "Socket - Double", 2100, 5700, 1200);
        Put(document, "Socket - Double", 2300, 5700, 1200);
        Put(document, "Ceiling Light - Flush", 1500, 5500);
        Put(document, "Ceiling Light - Flush", 3000, 4000);
        Assert.Equal(new[]
        {
            $"it has 3 twin socket-outlets for 2 bed spaces - {Htm} (chapter 15) suggests 4 for each bed space of acute care, 8 in all, as its matrix of bedhead services has it",
            $"1 of its 2 electric beds has no socket at low level by it - {Htm} (7.8, Figure 1) asks sockets mounted low, under 600 mm, in each bed space to serve an electrically operated bed",
            $"its ceiling light, Ceiling Light - Flush, is right over a patient's head - {Htm} (8.4 Note) asks no ceiling-mounted luminaire directly above a patient's head, its glare kept within CIBSE LG2"
        }, Said(document, rooms[0]));

        // A critical care bed space with fourteen twin sockets, one of them low: nothing.
        Bed(document, 9000);
        Put(document, "Socket - Double", 8200, 5700);
        for (var i = 0; i < 13; i++) Put(document, "Socket - Double", 6500 + 350 * i, 5700, 1200);
        Assert.Empty(Said(document, rooms[1]));

        // A treatment room with seven of its eight.
        for (var i = 0; i < 7; i++) Put(document, "Socket - Double", 12500 + 500 * i, 300);
        Assert.Equal($"it has 7 twin socket-outlets - {Htm} (chapter 15) suggests 8 for a treatment room, as its matrix of bedhead services has it", Assert.Single(Said(document, rooms[2])));
        Put(document, "Socket - Double", 16500, 300);
        Assert.Empty(Said(document, rooms[2]));
    }

    [Fact]
    public void SocketsKeepClearOfGasOutletsAndPatientsSanitarySpacesHavePullCords()
    {
        var (document, rooms) = Box("Treatment Room", "Patient En-suite", "Staff WC");
        // An oxygen outlet, its centre 1400 high; a socket beside it, its centre as high, 150 along.
        var oxygen = Type(document, "Medical Gas Terminal Unit - Oxygen");
        Put(document, oxygen.Name, 3000, 300);
        var socket = Type(document, "Socket - Double");
        var near = Put(document, socket.Name, 3150, 300, oxygen.DefaultElevation + oxygen.Height / 2 - socket.Height / 2);
        for (var i = 0; i < 7; i++) Put(document, socket.Name, 500 + 300 * i, 300);
        Assert.Equal($"its socket, Socket - Double, is 150 mm from the centre of its gas outlet, Medical Gas Terminal Unit - Oxygen - {Htm} (7.13) asks no socket-outlet or switch within 200 mm of a medical gas terminal unit's centre",
            Assert.Single(Said(document, rooms[0])));
        near.Location = new Point2D(3300, 300);
        Assert.Empty(Said(document, rooms[0]));

        // The patient's en-suite wants its pull cord; the staff WC does not.
        Assert.Equal($"it has no pull-cord call - {Htm} (10.44) asks a patient's shower, bathroom or toilet a ceiling-mounted pull-cord call unit close to the wall, its cord red with two red 50 mm bangles at different heights",
            Assert.Single(Said(document, rooms[1])));
        Assert.Empty(Said(document, rooms[2]));
        Put(document, "Emergency Assistance Alarm - Pull Cord", 6400, 300);
        Assert.Empty(Said(document, rooms[1]));
    }

    [Fact]
    public void ARoomsCircuitsAreOnOnePhase()
    {
        var (document, rooms) = Box("Treatment Room", "Electrical Store");
        var board = Type(document, "Consumer Unit - 12 Way").Duplicate("Distribution Board - TP&N");
        board.Phases = 3;
        document.AddType(board);
        var panel = Put(document, board.Name, 9000, 5600);
        MepSystem Circuit(params Component[] fittings)
        {
            var (system, refusal) = MepSystems.Make(document, SystemKind.Power, fittings.Prepend(panel).ToList());
            Assert.True(system is not null, refusal);
            document.Add(system!);
            return system!;
        }

        var first = Circuit(Enumerable.Range(0, 4).Select(i => Put(document, "Socket - Double", 500 + 400 * i, 300)).ToArray());
        var second = Circuit(Enumerable.Range(0, 4).Select(i => Put(document, "Socket - Double", 3500 + 400 * i, 300)).ToArray());
        (first.Phase, second.Phase) = (1, 2);
        Assert.Equal($"its circuits are on different phases - {first.Name} on L1, {second.Name} on L2 - {Htm} (7.12) asks all circuits in the same room from the same phase", Assert.Single(Said(document, rooms[0])));
        second.Phase = 1;
        Assert.Empty(Said(document, rooms[0]));
    }
}
