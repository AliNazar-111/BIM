using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// A school's ventilation by Building Bulletin 101 (round 196): a teaching space's summertime openings (7.6), its mechanical outdoor air for
/// CO2 under 1000 ppm (2.4, Annex A), and a practical space's extract (5.4, Table 52).
/// </summary>
[Collection("Wpf")]
public class SchoolVentilationTests
{
    /// <summary>A classroom-sized box 7 m by 10 m on the ground, its south wall the first.</summary>
    private static (BimDocument Document, Room Room, Wall South) Room(string use, string name)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var corners = new[] { new Point2D(0, 0), new Point2D(7000, 0), new Point2D(7000, 10000), new Point2D(0, 10000) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 }).ToList();
        foreach (var wall in walls) document.Add(wall);
        var room = new Room { LevelId = ground, Location = new Point2D(3500, 5000), Name = name };
        document.Add(room);
        return (document, room, walls[0]);
    }

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static List<string> Said(BimDocument document, Room room) => SchoolVentilation.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();

    [Fact]
    public void Table52sExtractRatesAreReadAsPrinted()
    {
        // A laboratory under 37 m² 7.5 l/s a square metre, over 70 m² 4, between 11.42 - 0.106 A: at 50 m², 6.12; an art room and a workshop 2.5.
        Assert.Equal(7.5, SchoolVentilation.Exhaust("science laboratory", "Lab 1", 30));
        Assert.Equal(4, SchoolVentilation.Exhaust("science laboratory", "Lab 1", 80));
        Assert.Equal(11.42 - 0.106 * 50, SchoolVentilation.Exhaust("science laboratory", "Lab 1", 50)!.Value, 9);
        Assert.Equal(2.5, SchoolVentilation.Exhaust("design and technology, ICT or art room", "Art Room", 60));
        Assert.Equal(2.5, SchoolVentilation.Exhaust("design and technology workshop", "Workshop", 60));
        Assert.Null(SchoolVentilation.Exhaust("primary classroom", "Classroom 1", 60));
    }

    [Fact]
    public void AClassroomsWindowsOpenThreePerCentOfItsFloorInEffectiveArea()
    {
        var (document, room, south) = Room("Primary School", "Classroom 1");
        var floor = room.GetBoundary(document).Area / 1e6;
        var casement = document.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200");
        var first = new BimWindow { TypeId = casement.Id, LevelId = south.LevelId, HostWallId = south.Id, DistanceAlongWall = 2000, SillHeight = 900 };
        document.Add(first);

        // One casement: its opening lights' equivalent area by AD O's Appendix D, times 0.61 - short of 3% of the floor.
        var effective = SchoolVentilation.Effective(document, first);
        Assert.Equal(0.61 * Overheating.Lights(document, first).Sum(light => Overheating.EquivalentArea(light.Hinge, light.Across, light.Angle)), effective, 9);
        Assert.Contains($"its windows open {effective:0.00} m² in effective area - Building Bulletin 101 (7.6) asks a primary classroom's openable windows or vents for summertime 3% of its {floor:0.0} m² floor at least, {0.03 * floor:0.00} m²", Assert.Single(Said(document, room)));

        // Enough of them: met.
        var count = (int)Math.Ceiling(0.03 * floor / effective);
        for (var i = 1; i < count; i++)
            document.Add(new BimWindow { TypeId = casement.Id, LevelId = south.LevelId, HostWallId = south.Id, DistanceAlongWall = 2000 + 1400 * i % 5000, SillHeight = 900 + 1400 * (i / 4) });
        Assert.Empty(Said(document, room));
    }

    [Fact]
    public void AMechanicallyVentilatedClassroomHas8LitresASecondAPerson()
    {
        // Two 80 l/s diffusers, 160 l/s, for 32 people - 30 pupils and 2 staff, its occupant count not set: 256 asked.
        var (document, room, _) = Room("Secondary School", "Classroom 1");
        Put(document, "Supply Diffuser - Square 600, 80 l/s", 2000, 3000);
        Put(document, "Supply Diffuser - Square 600, 80 l/s", 5000, 7000);
        Assert.Contains(Said(document, room), said => said.StartsWith("its mechanical ventilation supplies 160 l/s for 32 people, 32 taken - 30 pupils and 2 staff", StringComparison.Ordinal) && said.EndsWith("256 l/s at least"));

        // A class of 15: 120 asked, met.
        room.OccupantCount = 15;
        Assert.DoesNotContain(Said(document, room), said => said.Contains("(2.4)"));
    }

    [Fact]
    public void ALaboratoryHasTheExtractTable52Asks()
    {
        var (document, room, _) = Room("Secondary School", "Science Lab");
        var floor = room.GetBoundary(document).Area / 1e6;
        Assert.InRange(floor, 37, 70);
        var rate = 11.42 - 0.106 * floor;
        Assert.Contains(Said(document, room), said => said.StartsWith("its extract is 0 l/s - Building Bulletin 101 (5.4, Table 52) asks 11.42 less 0.106 times its area", StringComparison.Ordinal)
                                                      && said.EndsWith($"{rate * floor:0} l/s for its {floor:0.0} m²"));
        foreach (var x in new[] { 1000.0, 2000, 3000, 4000, 5000, 6000 }) Put(document, "Extract Fan - 150 (60 l/s)", x, 9800);
        Assert.DoesNotContain(Said(document, room), said => said.Contains("Table 52"));
    }
}
