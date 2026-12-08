using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A nursery's premises by the early years foundation stage's statutory framework for group and school-based providers (September 2026), round
/// 207: floor space by age (3.83), a sleep room seen into and babies kept at 16 to 20 °C (3.86), a baby room (3.87), adults' toilets and nappy
/// changing (3.88), and somewhere for parents and for staff's breaks (3.89).
/// </summary>
[Collection("Wpf")]
public class EarlyYearsTests
{
    private const string Eyfs = "the early years foundation stage's statutory framework";

    /// <summary>A storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Cuts) Box(string use, double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var parts = new List<Wall>();
        foreach (var x in cuts)
        {
            var wall = new Wall { Start = new Point2D(x, 0), End = new Point2D(x, depth), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 };
            document.Add(wall);
            parts.Add(wall);
        }

        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms, parts);
    }

    private static void Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return EarlyYears.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreSortedByAgeAndEachAgeAsksItsFloorSpace()
    {
        EarlyAge? Age(string name) => EarlyYears.AgeOf(new Room { Name = name });
        Assert.Equal(EarlyAge.UnderTwo, Age("Baby Room"));
        Assert.Equal(EarlyAge.Two, Age("Toddler Room"));
        Assert.Equal(EarlyAge.ThreeToFive, Age("Pre-school Room"));
        Assert.Equal(EarlyAge.ThreeToFive, Age("Playroom 2"));
        Assert.Null(Age("Baby Changing"));
        Assert.Null(Age("Sleep Room"));
        Assert.Null(Age("Staff Room"));
        Assert.Null(Age("Infant Classroom"));
        Assert.True(EarlyYears.SleepRoom(new Room { Name = "Sleep Room" }));
        Assert.False(EarlyYears.SleepRoom(new Room { Name = "Staff Rest Room" }));
        Assert.Equal((3.5, 2.5, 2.3), (EarlyYears.PerChild(EarlyAge.UnderTwo), EarlyYears.PerChild(EarlyAge.Two), EarlyYears.PerChild(EarlyAge.ThreeToFive)));
    }

    [Fact]
    public void ADayNurseryGivesEachAgeItsSpaceSeesItsSleepersAndHasItsAdultsRooms()
    {
        // A baby room 4.7725 by 4.67 clear, 22.3 m², for 9; a toddler room 3.875 by 4.67, 18.1 m², for 8; a sleep room off it through a plain door; a staff room.
        var (document, rooms, cuts) = Box("Day Nursery", 14000, 5000, new[] { 5000.0, 9000.0, 11000.0 }, "Baby Room", "Toddler Room", "Sleep Room", "Staff Room");
        var (baby, toddler, sleep, staff) = (rooms[0], rooms[1], rooms[2], rooms[3]);
        (baby.OccupantCount, toddler.OccupantCount) = (9, 8);
        var plain = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100");
        var door = new Door { HostWallId = cuts[1].Id, DistanceAlongWall = 2500, LevelId = cuts[1].LevelId, TypeId = plain.Id };
        document.Add(door);

        var said = Said(document, baby);
        Assert.Equal(4, said.Count);
        Assert.Contains($"it is 22.3 m² for 9 children - {Eyfs} (3.83) asks 3.5 m² for a child under two, of the usable area of the rooms they use: 31.5 m²", said);
        Assert.Contains($"there is no toilet for adults - {Eyfs} (3.88) asks an adequate number of toilets and hand basins, with separate toilets for adults as a rule: a WC in a room named for staff, adults or visitors", said);
        Assert.Contains($"there is nowhere to change nappies - {Eyfs} (3.88) asks suitable, hygienic changing facilities for any children in nappies, their privacy considered: a nappy changing room or a changing unit", said);
        Assert.Contains($"there is no office or meeting room - {Eyfs} (3.89) asks an area where staff may talk to parents and carers confidentially", said);
        Assert.Contains($"it is 18.1 m² for 8 children - {Eyfs} (3.83) asks 2.5 m² for a two-year-old, of the usable area of the rooms they use: 20.0 m²", Assert.Single(Said(document, toddler)));
        Assert.Contains($"no vision panel or window lets staff see into it - {Eyfs} (3.86) asks sleeping children always within sight and hearing of staff, and frequently checked", Assert.Single(Said(document, sleep)));

        // Six babies, 21.0 m²; seven toddlers, 17.5 m²; a vision panel in the sleep room's door; a WC in the staff room, now its office too; a changing unit: met.
        (baby.OccupantCount, toddler.OccupantCount) = (6, 7);
        door.TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Fire Door FD30S Vision Panel - 1000 x 2100").Id;
        staff.Name = "Staff Room and Office";
        Place(document, "WC - Close Coupled", 13000, 4500);
        Place(document, "Nappy Changing Unit - 1200 x 700, with Steps", 2500, 600);
        Assert.Empty(Said(document, baby));
        Assert.Empty(Said(document, toddler));
        Assert.Empty(Said(document, sleep));

        // The baby room heated to 22 °C: 16 to 20 recommended for babies.
        baby.DesignTemperature = 22;
        Assert.Contains($"it is heated to 22 °C - {Eyfs} (3.86) recommends 16 to 20 °C for babies, so they are neither too hot nor too cold", Assert.Single(Said(document, baby)));
    }

    [Fact]
    public void CotsWantABabyRoomAndASchoolsNurseryClassItsSpace()
    {
        // Cots in a toddler room of a nursery with no baby room.
        var (document, rooms, _) = Box("Day Nursery", 10000, 5000, new[] { 6000.0 }, "Toddler Room", "Office");
        Place(document, "Cot - 600 x 1200", 1500, 2500);
        var said = Said(document, rooms[0]);
        Assert.Contains($"it has cots in it and the nursery has no baby room - {Eyfs} (3.87) asks a separate baby room for children under two, who are only to sleep in a cot at 12 months and under (3.86)", said);
        Assert.Contains(said, each => each.StartsWith("there is nowhere to change nappies", StringComparison.Ordinal));

        // A primary school's nursery class, 7.67 by 4.67 clear, 35.8 m², for 26: 59.8 m² asked; the school's own rooms are the school premises' checks.
        (document, rooms, _) = Box("Primary School", 8000, 5000, Array.Empty<double>(), "Nursery Class");
        rooms[0].OccupantCount = 26;
        Assert.Contains($"it is 35.8 m² for 26 children - {Eyfs} (3.83) asks 2.3 m² for a child of three to five, of the usable area of the rooms they use: 59.8 m²", Assert.Single(Said(document, rooms[0])));
    }
}
