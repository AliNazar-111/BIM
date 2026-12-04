using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// A school's premises (round 194): The School Premises (England) Regulations 2012 - pupils' toilets and washbasins by the Department for
/// Education's advice, boys' and girls', changing rooms and showers, medical accommodation - and Building Bulletin 103's classrooms; the
/// Workplace Regulations kept to the staff.
/// </summary>
[Collection("Wpf")]
public class SchoolTests
{
    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A building so long and 10 m deep, cut by partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(string use, double length, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, 10000), new Point2D(0, 10000) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        foreach (var x in cuts) document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, 10000), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, 5000), Name = name }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static List<string> Said(BimDocument document, Room room) => Schools.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();

    [Fact]
    public void APrimarySchoolsPupilsHaveToiletsOfTheirOwnBoysAndGirlsApart()
    {
        // Two classrooms - 30 pupils each, the project's Pupils not set: 60, aged 4 to 11, asking 3 toilets and 3 washbasins (one of each for every
        // 20). Two WCs and two basins in the boys', two WCs in a room named for no one: 4 toilets, 2 washbasins - short of basins.
        var (document, rooms) = Box("Primary School", 18200, new[] { 7000.0, 12200, 15200 }, "Classroom 1", "Classroom 2", "Boys WC", "Toilets");
        Assert.True(Schools.Is(document));
        Assert.Equal(SchoolPhase.Primary, Schools.PhaseOf(document));
        foreach (var x in new[] { 12800.0, 13800 }) Put(document, "WC - Close Coupled", x, 9400);
        foreach (var x in new[] { 12800.0, 13800 }) Put(document, "Basin - Pedestal", x, 600);
        foreach (var x in new[] { 15800.0, 16800 }) Put(document, "WC - Close Coupled", x, 9400);

        var boys = Said(document, rooms[2]);
        Assert.Contains("60 pupils - 30 a classroom, the project's Pupils not being set, aged 4 to 11, and 4 toilets and 2 washbasins for them - The School Premises (England) Regulations 2012 (4(1)) ask suitable toilet and washing facilities for the sole use of pupils, and the Department for Education's advice reckons 3 toilets and 3 washbasins adequate: one and a washbasin for every 20 pupils", boys);
        // A room of two toilets named for neither, and the pupils' toilets named for boys only (4(2)).
        Assert.Contains(Said(document, rooms[3]), said => said.StartsWith("2 toilets in a room named for neither boys nor girls", StringComparison.Ordinal));
        Assert.Contains(boys, said => said.StartsWith("the pupils' toilets are named for boys only", StringComparison.Ordinal));

        // Classroom 2, 5.2 m between its walls' lines: under 50 m² - restrictive (BB 103).
        var small = rooms[1].GetBoundary(document).Area / 1e6;
        Assert.True(small < 50, $"{small:0.0}");
        Assert.Contains(Said(document, rooms[1]), said => said.StartsWith($"{small:0.0} m² for a class of 30 - Building Bulletin 103 recommends 55 to 62 m² (zone C)", StringComparison.Ordinal));
        Assert.DoesNotContain(Said(document, rooms[0]), said => said.Contains("Building Bulletin 103", StringComparison.Ordinal));

        // No medical room (5(1)).
        Assert.Contains(Schools.Problems(document), problem => problem.Said.StartsWith("no medical room", StringComparison.Ordinal));

        // 40 pupils set: 2 toilets and 2 washbasins asked, met. The other room named for girls: boys and girls apart.
        document.ProjectInformation.Pupils = 40;
        rooms[3].Name = "Girls WC";
        Assert.DoesNotContain(Schools.Problems(document), problem => problem.Said.Contains("(4(1))") || problem.Said.Contains("(4(2))"));

        // A nursery's under-fives: a toilet and a washbasin for every 10 (Needed); no boys' and girls' rooms asked.
        Assert.Equal((5, 5), Schools.Needed(SchoolPhase.Nursery, 45));
        Assert.Equal((5, 0), Schools.Needed(SchoolPhase.Secondary, 100));

        // The Pupils saved and opened.
        var path = Path.Combine(Path.GetTempPath(), $"school-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            Assert.Equal(40, ProjectFile.Load(path).ProjectInformation.Pupils);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ASecondarySchoolsPupilsHaveChangingRoomsWithShowers()
    {
        var (document, rooms) = Box("Secondary School", 12000, new[] { 6000.0 }, "Sports Hall", "Changing Room");
        Assert.Equal(SchoolPhase.Secondary, Schools.PhaseOf(document));
        Assert.Contains(Said(document, rooms[1]), said => said.StartsWith("no shower in the changing room", StringComparison.Ordinal));
        Put(document, "Shower Tray - 900 x 900", 9000, 9000);
        Assert.DoesNotContain(Schools.Problems(document), problem => problem.Said.Contains("(4(4))"));

        // A primary school is not asked them.
        document.ProjectInformation.BuildingType = "Infant School";
        rooms[1].Name = "Hall Store";
        Assert.DoesNotContain(Schools.Problems(document), problem => problem.Said.Contains("(4(4))"));
    }

    [Fact]
    public void AMedicalRoomHasAWashbasinAndAToiletNear()
    {
        // A medical room beside a WC, 125 mm of partition between: near. A washbasin in it.
        var (document, rooms) = Box("Primary School", 9000, new[] { 6000.0 }, "Medical Room", "WC");
        Put(document, "WC - Close Coupled", 7500, 9400);
        var basin = Put(document, "Basin - Pedestal", 3000, 600);
        Assert.Empty(Said(document, rooms[0]));
        document.Remove(basin);
        Assert.Equal("no washbasin in it - The School Premises (England) Regulations 2012 (5(1)(b)) ask the accommodation for the short-term care of sick and injured pupils to include a washing facility",
            Assert.Single(Said(document, rooms[0])));
    }

    [Fact]
    public void ANurseryPlayroomHas23SquareMetresAPlace()
    {
        // 26 places taken, its occupant count not set: 59.8 m² asked; the room 6 m by 10 m between its walls' lines is less.
        var (document, rooms) = Box("Nursery", 6000, Array.Empty<double>(), "Playroom");
        var area = rooms[0].GetBoundary(document).Area / 1e6;
        Assert.Contains($"{area:0.0} m² for 26 places - the Early Years Foundation Stage's statutory framework, as Building Bulletin 103 gives it, asks 2.3 m² a place for 3 and 4 year olds: 59.8 m² (26 places taken, its occupant count not set)",
            Said(document, rooms[0]));
        rooms[0].OccupantCount = 20;
        Assert.DoesNotContain(Said(document, rooms[0]), said => said.Contains("2.3 m²"));
    }

    [Fact]
    public void AClassroomsPupilsAreNotPeopleAtWork()
    {
        // Fifteen pupils' desks in a classroom: no person at work counted, no 11 m³ each asked of it.
        var (document, rooms) = Box("Primary School", 12000, new[] { 9000.0 }, "Classroom 1", "Staff WC");
        for (var i = 0; i < 15; i++) Put(document, "Pupil Desk - Double 1200 x 600", 800 + 1500 * (i % 5), 1500 + 2500 * (i / 5));
        Assert.Equal(0, Workplace.PeopleAtWork(document));
        Assert.DoesNotContain(Workplace.Problems(document), problem => problem.Said.Contains("11 m³"));

        // Ten staff set, the staff's one WC and basin: Table 1 asks 2 of each - the pupils' toilets not counted.
        document.ProjectInformation.PeopleAtWork = 10;
        Put(document, "WC - Close Coupled", 10000, 9400);
        Put(document, "Basin - Pedestal", 11000, 600);
        Assert.Contains(Workplace.Problems(document), problem => problem.Said.StartsWith("10 people at work, and 1 WC and 1 washbasin in the building", StringComparison.Ordinal));
    }
}
