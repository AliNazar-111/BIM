using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A school's acoustics by Building Bulletin 93 (round 195): each room's reverberation time by Sabine against Tables 6 and 7, the walls between
/// rooms against Table 3a, those onto corridors and their doors against Table 4a, and a corridor's absorption by Approved Document E's Method A.
/// </summary>
[Collection("Wpf")]
public class SchoolAcousticsTests
{
    /// <summary>A building so long and 10 m deep, cut by partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Partitions) Box(string use, double length, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, 10000), new Point2D(0, 10000) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var partitions = cuts.Select(x => new Wall { Start = new Point2D(x, 0), End = new Point2D(x, 10000), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 }).ToList();
        foreach (var wall in partitions) document.Add(wall);
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, 5000), Name = name }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms, partitions);
    }

    private static List<string> Said(BimDocument document, Core.Elements.Element element) =>
        SchoolAcoustics.Problems(document).Where(problem => problem.Element == element).Select(problem => problem.Said).ToList();

    [Fact]
    public void BuildingBulletin93sTablesAreReadAsPrinted()
    {
        // Table 1's rows by a room's name and the school's ages.
        var (document, rooms, _) = Box("Primary School", 6000, Array.Empty<double>(), "Classroom 1");
        Assert.Equal(("primary classroom", 0.6), (SchoolAcoustics.KindOf(document, rooms[0])!.Name, SchoolAcoustics.KindOf(document, rooms[0])!.MostTmf));
        document.ProjectInformation.BuildingType = "Secondary School";
        Assert.Equal(0.8, SchoolAcoustics.KindOf(document, rooms[0])!.MostTmf);
        rooms[0].Name = "Music Room";
        Assert.Equal((ActivityNoise.VeryHigh, NoiseTolerance.Low), (SchoolAcoustics.KindOf(document, rooms[0])!.Activity, SchoolAcoustics.KindOf(document, rooms[0])!.Tolerance));
        rooms[0].Name = "Staff WC";
        Assert.Equal("toilet", SchoolAcoustics.KindOf(document, rooms[0])!.Name);

        // Table 3a: an average activity into a medium tolerance 45; a very high into a low 55; a low into a high asks nothing.
        Assert.Equal(45, SchoolAcoustics.Asked(ActivityNoise.Average, NoiseTolerance.Medium));
        Assert.Equal(55, SchoolAcoustics.Asked(ActivityNoise.VeryHigh, NoiseTolerance.Low));
        Assert.Equal(35, SchoolAcoustics.Asked(ActivityNoise.Average, NoiseTolerance.High));
        Assert.Null(SchoolAcoustics.Asked(ActivityNoise.Low, NoiseTolerance.High));

        // Table 7: a sports hall of 400 m², 2.0 - 130 / 500 = 1.74 s; under 280, 1.5; over 530, 2.0.
        Assert.Equal(1.74, SchoolAcoustics.SportsHall(400), 9);
        Assert.Equal(1.5, SchoolAcoustics.SportsHall(250));
        Assert.Equal(2.0, SchoolAcoustics.SportsHall(600));
    }

    [Fact]
    public void AClassroomsReverberationIsWorkedOutBySabineAndKeptByAnAcousticCeiling()
    {
        // Plastered, screeded and open to the floor over it: every surface hard, 0.05.
        var (document, rooms, _) = Box("Primary School", 7000, Array.Empty<double>(), "Classroom 1");
        var room = rooms[0];
        var boundary = room.GetBoundary(document);
        var worked = SchoolAcoustics.Reverberation(document, room)!.Value;
        var (area, perimeter) = (boundary.Area / 1e6, boundary.Perimeter / 1000);
        var height = worked.Volume / area;
        Assert.Equal(0.05 * area, worked.Ceiling, 6);
        Assert.Equal(0.05 * area, worked.Floor, 6);
        Assert.Equal(0.05 * perimeter * height, worked.Walls, 6);
        Assert.Equal(0.161 * worked.Volume / (0.05 * (2 * area + perimeter * height)), worked.Tmf, 6);
        Assert.Contains(Said(document, room), said => said.Contains("Building Bulletin 93 (Table 6) asks 0.6 s at most of a primary classroom", StringComparison.Ordinal));

        // A ceiling of Class A tiles over all of it: 0.90 of its area.
        var tile = document.TypesOf<CeilingType>().Single(type => type.Name == "Ceiling - Acoustic Tile Class A 20mm");
        var ceiling = new Ceiling { TypeId = tile.Id, LevelId = room.LevelId, HeightOffset = 2700 };
        ceiling.SetBoundary(boundary.Polygon);
        document.Add(ceiling);
        var kept = SchoolAcoustics.Reverberation(document, room)!.Value;
        Assert.Equal(0.90 * area, kept.Ceiling, 1);
        Assert.True(kept.Tmf < 0.6, $"{kept.Tmf:0.00}");
        Assert.Empty(Said(document, room));
    }

    [Fact]
    public void AWallBetweenTwoClassroomsGivesTheDnTwTable3aAsks()
    {
        var (document, rooms, partitions) = Box("Primary School", 14000, new[] { 7000.0 }, "Classroom 1", "Classroom 2");
        var wall = partitions[0];
        var type = document.GetWallType(wall)!.Duplicate("Partition - Rw 40");
        type.AcousticRating = 40;
        document.AddType(type);
        wall.TypeId = type.Id;

        // DnT,w = 40 + 10 lg(0.32 V / S): the classroom beyond's volume, the wall's area to its height - under 45.
        var space = RoomHeadroom.Measure(document, rooms[1])!;
        var shared = wall.Length * Math.Min(wall.GetHeight(document), space.Volume / space.Area) / 1e6;
        var dnt = 40 + 10 * Math.Log10(0.32 * space.Volume / 1e9 / shared);
        Assert.True(dnt < 45, $"{dnt:0.0}");
        // The wall's length between the rooms is sampled - its ends inside the outside walls not counted - so a fraction of a dB either way.
        var said = Assert.Single(Said(document, wall));
        Assert.Matches(@"^from the Classroom [12] into the Classroom [12] it gives DnT,w about (\d+) dB", said);
        Assert.InRange(double.Parse(System.Text.RegularExpressions.Regex.Match(said, @"about (\d+) dB").Groups[1].Value), Math.Floor(dnt - 0.5), Math.Ceiling(dnt + 0.5));
        Assert.Contains("Building Bulletin 93 (Table 3a) asks 45 dB of a primary classroom's noise into a primary classroom", said);

        type.AcousticRating = 50;
        Assert.Empty(Said(document, wall));
        type.AcousticRating = 0;
        Assert.Contains("its sound reduction not given", Assert.Single(Said(document, wall)));
    }

    [Fact]
    public void ACorridorsWallAndDoorIntoAClassroomAreHeldToTable4a()
    {
        var (document, rooms, partitions) = Box("Primary School", 12000, new[] { 2000.0 }, "Corridor", "Classroom 1");
        var wall = partitions[0];
        var type = document.GetWallType(wall)!.Duplicate("Partition - Rw 35");
        type.AcousticRating = 35;
        document.AddType(type);
        wall.TypeId = type.Id;
        var doorType = document.TypesOf<DoorType>().First(each => each.Width == 900).Duplicate("Door - Unrated 900");
        doorType.AcousticRating = 0;
        document.AddType(doorType);
        var door = new Door { TypeId = doorType.Id, LevelId = wall.LevelId, HostWallId = wall.Id, DistanceAlongWall = 3000 };
        document.Add(door);

        Assert.Contains(Said(document, wall), said => said.StartsWith("it divides the Classroom 1 from the Corridor at Rw 35 dB", StringComparison.Ordinal) && said.Contains("(Table 4a) asks 40 dB"));
        Assert.Contains(Said(document, door), said => said.Contains("its sound reduction not given - Building Bulletin 93 (Table 4a) asks a doorset of Rw 30 dB at least into a primary classroom"));

        // The corridor, five times as long as it is wide, bare: Method A's Class C over its floor (BB 93 1.7).
        Assert.Contains(SoundInsulation.Reverberation(document), problem => problem.Room == rooms[0] && problem.Said.StartsWith("it is a corridor of a school", StringComparison.Ordinal)
                                                                             && problem.Said.Contains("Building Bulletin 93 (1.7)"));
    }

    [Fact]
    public void AFloorBetweenTwoRoomsIsHeldToTables3aAnd5()
    {
        // A secondary classroom on the ground, a music room over it on the first floor, a concrete floor between of Rw 45 and no impact figure.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Secondary School";
        var (ground, first) = (document.Levels[0], document.Levels.First(level => level.Elevation > 0));
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var corners = new[] { new Point2D(0, 0), new Point2D(7000, 0), new Point2D(7000, 10000), new Point2D(0, 10000) };
        foreach (var level in new[] { ground, first })
            for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level.Id, UnconnectedHeight = 3000 });
        var classroom = new Room { LevelId = ground.Id, Location = new Point2D(3500, 5000), Name = "Classroom 1" };
        var music = new Room { LevelId = first.Id, Location = new Point2D(3500, 5000), Name = "Music Room" };
        document.Add(classroom);
        document.Add(music);
        var type = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm");
        type.AcousticRating = 45;
        type.ImpactRating = 0;
        var floor = new Floor { LevelId = first.Id, TypeId = type.Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        List<string> Said() => SchoolAcoustics.Problems(document).Where(problem => problem.Element == floor).Select(problem => problem.Said).ToList();

        // Table 5: no impact figure, and 60 asked into a secondary classroom. Table 3a: a music room's very high noise into a classroom's medium
        // tolerance, 55 - Rw 45 with 10 lg(0.32 V / S) falls short.
        Assert.Contains(Said(), said => said.StartsWith("it is the Music Room's floor over the Classroom 1, its impact sound not given", StringComparison.Ordinal) && said.Contains("L'nT,w 60 dB at most into a secondary classroom"));
        var space = RoomHeadroom.Measure(document, classroom)!;
        var area = Math.Min(classroom.GetBoundary(document).Area, music.GetBoundary(document).Area) / 1e6;
        var dnt = 45 + 10 * Math.Log10(0.32 * space.Volume / 1e9 / area);
        Assert.Contains(Said(), said => said.StartsWith($"from the Music Room into the Classroom 1 under it, it gives DnT,w about {dnt:0} dB", StringComparison.Ordinal) && said.Contains("asks 55 dB"));

        // Rw 60 and L'nT,w 58: met.
        type.AcousticRating = 60;
        type.ImpactRating = 58;
        Assert.Empty(Said());

        // The music room under the classroom instead: 58 into a music room, where Table 5 asks 55.
        (classroom.Name, music.Name) = ("Music Room", "Classroom 1");
        Assert.Contains(Said(), said => said.StartsWith("it lets L'nT,w 58 dB of impact sound into the Music Room under the Classroom 1", StringComparison.Ordinal) && said.Contains("asks 55 dB"));

        // Table 5's rows.
        Assert.Equal(55, SchoolAcoustics.ImpactLimit(new SchoolRoomKind("practice room", ActivityNoise.VeryHigh, NoiseTolerance.Low, 35, null)));
        Assert.Equal(65, SchoolAcoustics.ImpactLimit(new SchoolRoomKind("toilet", ActivityNoise.Average, NoiseTolerance.High, 50, 1.5)));
    }
}
