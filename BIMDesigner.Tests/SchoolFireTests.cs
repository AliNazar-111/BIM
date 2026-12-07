using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A school's fire safety by Building Bulletin 100 (round 197), which Approved Document B (0.14) has a school designed by: its compartments by
/// Table 9, its rooms' occupants by Table 2, its places of special fire hazard (3.1), its call points (4.2.1.1) and a boiler room's heat
/// detection (3.1.8).
/// </summary>
[Collection("Wpf")]
public class SchoolFireTests
{
    /// <summary>A building so long and deep, cut by partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(string use, double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        foreach (var x in cuts) document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, depth), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, depth / 2), Name = name }).ToList();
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

    [Fact]
    public void ASchoolsCompartmentsAreKeptTo800SquareMetresWithoutSprinklers()
    {
        // Table 9: 800 m² a storey without sprinklers, single storey or more; with them 2000, none on a single storey.
        Assert.Equal(800, FireCompartments.SchoolLargest(single: true, sprinklered: false));
        Assert.Equal(800, FireCompartments.SchoolLargest(single: false, sprinklered: false));
        Assert.Equal(2000, FireCompartments.SchoolLargest(single: false, sprinklered: true));
        Assert.Null(FireCompartments.SchoolLargest(single: true, sprinklered: true));

        // A single storey hall of some 900 m²: a library may have it in one compartment (Table 8.1); a school may not.
        var (document, rooms) = Box("Primary School", 32000, 30000, Array.Empty<double>(), "Hall");
        Assert.True(rooms[0].GetBoundary(document).Area / 1e6 > 800);
        Assert.Contains(FireCompartments.Problems(document), problem => problem.Room == rooms[0] && problem.Said.Contains("Building Bulletin 100 (6.3.2, Table 9)") && problem.Said.Contains("allows 800 m²"));
        document.ProjectInformation.Sprinklered = true;
        Assert.DoesNotContain(FireCompartments.Problems(document), problem => problem.Said.Contains("Table 9"));
        document.ProjectInformation.Sprinklered = false;
        document.ProjectInformation.BuildingType = "Library";
        Assert.DoesNotContain(FireCompartments.Problems(document), problem => problem.Said.Contains("compartment"));
    }

    [Fact]
    public void ASchoolsRoomsHoldTheOccupantsTable2Gives()
    {
        var (document, rooms) = Box("Secondary School", 30000, 10000, new[] { 7000.0, 17000, 24000 }, "Classroom 1", "Dining Hall", "Main Hall", "Sports Hall");
        var group = HorizontalEscape.Purpose(document);
        int People(Room room) => HorizontalEscape.Occupants(document, room, room.GetBoundary(document).Polygon, group)!.Value.People;
        double Area(Room room) => room.GetBoundary(document).Area / 1e6;

        // A classroom its design capacity: 30 pupils and a teacher, or its occupant count.
        Assert.Equal(31, People(rooms[0]));
        rooms[0].OccupantCount = 25;
        Assert.Equal(25, People(rooms[0]));
        // A dining room 0.9 m² a person, an assembly hall 0.45, a sports hall 5.
        Assert.Equal((int)Math.Ceiling(Area(rooms[1]) / 0.9 - 1e-9), People(rooms[1]));
        Assert.Equal((int)Math.Ceiling(Area(rooms[2]) / 0.45 - 1e-9), People(rooms[2]));
        Assert.Equal((int)Math.Ceiling(Area(rooms[3]) / 5.0 - 1e-9), People(rooms[3]));
    }

    [Fact]
    public void ASchoolsLaboratoryIsAPlaceOfSpecialFireHazard()
    {
        // BB 100 3.1: a laboratory, a kitchen, a store of chemicals or PE mats; not in an office.
        foreach (var (name, hazard) in new[] { ("Science Lab", true), ("Kitchen", true), ("PE Store", true), ("Chemical Store", true), ("Classroom 1", false) })
            Assert.Equal(hazard, Schools.Hazard(new Room { Name = name }));

        // The wall between a school's laboratory and its corridor encloses a place of special fire hazard: REI 30 (Table A1 item 12).
        var (document, _) = Box("Secondary School", 12000, 10000, new[] { 3000.0 }, "Corridor", "Science Lab");
        var wall = document.Walls.Last();
        var unrated = document.GetWallType(wall)!.Duplicate("Partition - Not Rated");
        unrated.FireRating = string.Empty;
        document.AddType(unrated);
        wall.TypeId = unrated.Id;
        Assert.NotNull(FireCompartments.Problem(document, wall, document.GetWallType(wall)!));
        document.ProjectInformation.BuildingType = "Office";
        Assert.Null(FireCompartments.Problem(document, wall, document.GetWallType(wall)!));
    }

    [Fact]
    public void ASchoolHasCallPointsInItsHallNearItsHazardsAndHeatDetectionInItsBoilerRoom()
    {
        // A hall, a laboratory and a boiler room; the one call point in the hall, the lab 10 m on and more from it.
        var (document, rooms) = Box("Primary School", 30000, 10000, new[] { 12000.0, 24000 }, "Main Hall", "Science Lab", "Boiler Room");
        Put(document, "Manual Call Point - BS EN 54-11 Type A", 1000, 600);
        Put(document, "Fire Alarm Sounder - BS EN 54-3", 6000, 600);
        Put(document, "Fire Alarm Panel - BS EN 54-2", 2000, 600);
        string Said(Room room) => Alarms.Verdict(document, room) ?? string.Empty;

        Assert.DoesNotContain("assembly hall", Said(rooms[0]));
        Assert.Contains("no call point in it or within 5 m of it - Building Bulletin 100 (4.2.1.1) asks a call point in or near each place of high hazard in a school", Said(rooms[1]));
        Assert.Contains("no heat detector in it - Building Bulletin 100 (3.1.8)", Said(rooms[2]));
        // The boiler room's far end 29 m and more away: within 45 m.
        Assert.DoesNotContain("from the nearest call point", Said(rooms[2]));

        // A call point in the lab and in the boiler room - a place of special fire hazard too - and a heat detector in it: met.
        Assert.Contains("no call point in it or within 5 m of it", Said(rooms[2]));
        Put(document, "Manual Call Point - BS EN 54-11 Type A", 13000, 600);
        Put(document, "Manual Call Point - BS EN 54-11 Type A", 25000, 600);
        Put(document, "Heat Detector - BS EN 54-5", 27000, 5000);
        Assert.DoesNotContain("Building Bulletin 100", Said(rooms[1]));
        Assert.DoesNotContain("Building Bulletin 100", Said(rooms[2]));
    }
}
