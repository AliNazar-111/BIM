using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// Healthcare premises' acoustics by Health Technical Memorandum 08-01, round 202: Table 3's rooms, Table 4's DnT,w, 2.61's Rw - checked by
/// hand against section 9's worked examples - the walls and floors between rooms, a door's 2.66 and 2.75, a store's 9.3, absorption's 2.110
/// and 2.63, a floor's 2.104 and doors across a corridor's 2.84.
/// </summary>
[Collection("Wpf")]
public class HospitalAcousticsTests
{
    private const string Htm = "Health Technical Memorandum 08-01";

    /// <summary>
    /// A hospital storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part - its
    /// number the part's, from 1.
    /// </summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Partitions) Box(double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var partitions = cuts.Select(x => new Wall { Start = new Point2D(x, 0), End = new Point2D(x, depth), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 }).ToList();
        foreach (var wall in partitions) document.Add(wall);
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms, partitions);
    }

    private static List<(Core.Elements.Element Element, string Said)> Problems(BimDocument document)
    {
        using var kept = ModelCache.Begin(document);
        return HospitalAcoustics.Problems(document).ToList();
    }

    private static List<string> Said(BimDocument document, Core.Elements.Element element) =>
        Problems(document).Where(problem => problem.Element == element).Select(problem => problem.Said).ToList();

    private static void Retype(BimDocument document, Wall wall, string name) => wall.TypeId = document.TypesOf<WallType>().First(type => type.Name == name).Id;

    /// <summary>A Class C ceiling finish, 0.6 of its floor: past the 0.48 2.110 asks.</summary>
    private static void Absorbent(params Room[] rooms)
    {
        foreach (var room in rooms) room.CeilingFinish = "Mineral Fibre Ceiling Tile";
    }

    [Fact]
    public void Table4AndThe261EquationsGiveSection9sWorkedExamples()
    {
        // Table 4, read as printed.
        Assert.Equal((47.0, false), HospitalAcoustics.Asked(SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium));
        Assert.Equal((42.0, false), HospitalAcoustics.Asked(SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.Medium));
        Assert.Equal((47.0, false), HospitalAcoustics.Asked(SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Sensitive));
        Assert.Equal((37.0, false), HospitalAcoustics.Asked(SpeechPrivacy.Private, NoiseMade.Low, NoiseSensitivity.NotSensitive));
        Assert.Equal((52.0, false), HospitalAcoustics.Asked(SpeechPrivacy.Confidential, NoiseMade.High, NoiseSensitivity.Sensitive));
        Assert.Equal((52.0, false), HospitalAcoustics.Asked(SpeechPrivacy.Moderate, NoiseMade.VeryHigh, NoiseSensitivity.Medium));
        Assert.Equal((57.0, true), HospitalAcoustics.Asked(SpeechPrivacy.Moderate, NoiseMade.VeryHigh, NoiseSensitivity.Sensitive));
        Assert.Null(HospitalAcoustics.Asked(SpeechPrivacy.NotPrivate, NoiseMade.Low, NoiseSensitivity.Medium).DnTw);
        Assert.Null(HospitalAcoustics.Asked(SpeechPrivacy.Moderate, NoiseMade.Low, NoiseSensitivity.Medium).DnTw);

        // 9.4: two consulting rooms of 34 m³, 11 m² of lightweight partition between - 47 + 10 lg(11/34) + 14 = 56.1, Rw 56.
        Assert.Equal(56, HospitalAcoustics.Needed(47, 11, 34, masonry: false));
        // 9.6: a concrete floor of 20 m² between bedrooms of 60 and 72 m³ - 47 - 4.8 + 11 = 53.2, 47 - 5.6 + 11 = 52.4: 53 and 52.
        Assert.Equal(53, HospitalAcoustics.Needed(47, 20, 60, masonry: true));
        Assert.Equal(52, HospitalAcoustics.Needed(47, 20, 72, masonry: true));
        // 9.8: theatres of 60 m³ with no absorption, 47 + 3 = 50, 15 m² between - 50 - 6.0 + 14 = 58.0, Rw 58.
        Assert.Equal(58, HospitalAcoustics.Needed(50, 15, 60, masonry: false));
        // 9.10: a consulting room into a dirty utility of 18 m³ across 6 m², 56; the utility's high noise into the consulting room of 60 m³, 46.
        Assert.Equal(56, HospitalAcoustics.Needed(47, 6, 18, masonry: false));
        Assert.Equal(46, HospitalAcoustics.Needed(42, 6, 60, masonry: false));
        // 9.12, 9.13: a bedroom into a linen store of 10 m³ across 3.5 m², 56; the store taken as big as the bedroom, 50 m³, 49.
        Assert.Equal(56, HospitalAcoustics.Needed(47, 3.5, 10, masonry: false));
        Assert.Equal(49, HospitalAcoustics.Needed(47, 3.5, 50, masonry: false));
    }

    [Fact]
    public void RoomsAreSortedIntoTable3ByTheirNames()
    {
        // One room 5.67 by 9.67 clear, 54.8 m².
        var (document, rooms, _) = Box(6000, 10000, Array.Empty<double>(), "Consulting Room");
        var room = rooms[0];
        HospitalRoomKind Kind(string name)
        {
            room.Name = name;
            return HospitalAcoustics.KindOf(document, room)!;
        }

        Assert.Equal(new HospitalRoomKind("consulting room", SpeechPrivacy.Confidential, NoiseMade.Typical, NoiseSensitivity.Medium), Kind("Consulting Room"));
        Assert.Equal(new HospitalRoomKind("multi-bed room", SpeechPrivacy.Moderate, NoiseMade.Typical, NoiseSensitivity.Medium), Kind("Ward"));
        Assert.Equal("single-bed room", Kind("Single Bedroom").Name);
        Assert.Equal("ward kitchen or pantry", Kind("Ward Kitchen").Name);
        Assert.Equal("main kitchen", Kind("Kitchen").Name);
        Assert.Equal("lecture theatre", Kind("Lecture Theatre").Name);
        Assert.Equal(new HospitalRoomKind("operating theatre suite", SpeechPrivacy.Private, NoiseMade.Typical, NoiseSensitivity.Sensitive), Kind("Operating Theatre"));
        Assert.Equal(new HospitalRoomKind("storeroom", SpeechPrivacy.NotPrivate, NoiseMade.Low, NoiseSensitivity.NotSensitive, Store: true), Kind("Linen Store"));
        Assert.Equal(new HospitalRoomKind("dirty utility or sluice", SpeechPrivacy.NotPrivate, NoiseMade.High, NoiseSensitivity.NotSensitive), Kind("Dirty Utility"));
        Assert.Equal("clean utility", Kind("Clean Utility").Name);
        room.Name = "Riser";
        Assert.Null(HospitalAcoustics.KindOf(document, room));

        // Over 35 m², a large meeting room; a waiting room's 54 people at 1 m² a person over 20, a large one - 12 by its count, small.
        Assert.Equal("large meeting room", Kind("Meeting Room").Name);
        Assert.Equal("large waiting room", Kind("Waiting").Name);
        room.OccupantCount = 12;
        Assert.Equal("small waiting room", Kind("Waiting").Name);

        // An office by the people in it: its count 1, 3, else its floor at 6 m² a person - 9, open-plan.
        room.OccupantCount = 1;
        Assert.Equal(SpeechPrivacy.Private, Kind("Office").Privacy);
        room.OccupantCount = 3;
        Assert.Equal(SpeechPrivacy.Moderate, Kind("Office").Privacy);
        room.OccupantCount = 0;
        Assert.Equal("open-plan office", Kind("Office").Name);

        // A children's hospital's ward makes high noise.
        document.ProjectInformation.BuildingType = "Children's Hospital";
        Assert.Equal(new HospitalRoomKind("children's or older people's multi-bed room", SpeechPrivacy.Moderate, NoiseMade.High, NoiseSensitivity.Medium), Kind("Ward"));
    }

    [Fact]
    public void TwoConsultingRoomsNeedRw55AndTheirAbsorption()
    {
        // Two consulting rooms 8 m by 4 m outside, the 125 partition at x 4 m: each 3.7725 by 3.67 clear, 13.845 m², 41.5 m³ at 3 m. The
        // partition's length between them sampled every 250 along its 4 m, the first and last in the brick: 3.5 m, 10.5 m² at 3 m high.
        var (document, rooms, partitions) = Box(8000, 4000, new[] { 4000.0 }, "Consulting Room", "Consulting Room");
        var wall = partitions[0];
        Assert.Equal(3.7725 * 3.67, rooms[0].GetBoundary(document).Area / 1e6, 3);

        // No absorption: 0.48 x 13.845 = 6.6 m² asked of each; 47 + 3 = 50 into either - 50 + 10 lg(10.5/41.5) + 14 = 58.0, Rw 58.
        Assert.Contains(Said(document, rooms[0]), said => said.StartsWith("its absorbers - the surfaces of it given an absorption class - give 0.0 m² of absorption", StringComparison.Ordinal)
            && said.Contains($"{Htm} (2.106, 2.110) asks of a consulting room the equivalent of a Class C absorber over 80% of its floor, 6.6 m²"));
        var said = Assert.Single(Said(document, wall));
        Assert.Matches(@"^it divides the Consulting Room [12] from the Consulting Room [12] at Rw 38 dB", said);
        Assert.Contains($"{Htm} (Tables 3 and 4) asks DnT,w 47 dB of a consulting room's noise into a consulting room - 50 as the Consulting Room", said);
        Assert.Contains("Rw 58 of a lightweight wall of 10.5 m² into 42 m³ by 2.61", said);

        // A Class C ceiling in each, 0.6 x 13.845 = 8.3 m²: 47 + 10 lg(10.5/41.5) + 14 = 55.0, Rw 55 - the 125 partition's 38 short of it.
        Absorbent(rooms.ToArray());
        Assert.Empty(Said(document, rooms[0]));
        Assert.Contains("asks DnT,w 47 dB of a consulting room's noise into a consulting room, Rw 55 of a lightweight wall", Assert.Single(Said(document, wall)));

        // The library's healthcare partition, Rw 56: met.
        Retype(document, wall, "Stud Wall - Two Layers Each Side 130mm, Rw 56");
        Assert.Empty(Problems(document));

        // A door between them: 2.83 discourages it; the wall held to Rw 40 with a door in it (2.66), the door itself to 30 (2.75).
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100").Id, LevelId = wall.LevelId, DistanceAlongWall = 2000 };
        document.Add(door);
        var told = Said(document, door);
        Assert.Contains(told, each => each.Contains($"{Htm} (2.83) discourages interconnecting doors between consulting rooms"));
        Assert.Contains(told, each => each.Contains("its sound reduction not given") && each.Contains("(2.73, 2.75) asks a solid-core door, 21 kg/m² at least, sealed all round"));
        Assert.Empty(Said(document, wall));
    }

    [Fact]
    public void ACorridorsWallWithADoorInItIsHeldToRw40()
    {
        // A corridor 1.7725 clear west of a consulting room, both 9.67 deep, a 1000 door between: the wall sampled along 9.5 m, 28.5 m².
        var (document, rooms, partitions) = Box(8000, 10000, new[] { 2000.0 }, "Corridor", "Consulting Room");
        var (corridor, consulting) = (rooms[0], rooms[1]);
        var wall = partitions[0];
        Absorbent(corridor, consulting);
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100").Id, LevelId = wall.LevelId, DistanceAlongWall = 5000 };
        document.Add(door);

        // The consulting room's confidential speech into the corridor, 47: 47 + 10 lg(28.5/51.4) + 14 = 58.4, Rw 58 - 40 with a door in it.
        var said = Assert.Single(Said(document, wall));
        Assert.StartsWith("it divides the Consulting Room 2 from the Corridor 1 at Rw 38 dB", said);
        Assert.Contains("asks DnT,w 47 dB of a consulting room's noise into a corridor, Rw 58 of a lightweight wall of 28.5 m² into 51 m³ by 2.61 - 40 with a door in it", said);
        Assert.Contains("(2.66)", said);
        Assert.Contains(Said(document, door), each => each.Contains("Rw 30 to 35 dB, where Table 4 asks DnT,w 47 dB of the wall it is in"));

        // The library's acoustic stud wall, Rw 43, and its sealed solid-core door, Rw 35: met.
        Retype(document, wall, "Stud Wall - Acoustic 125mm");
        door.TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Acoustic Door - 1000 x 2100, FD30S Rw 35 Seals").Id;
        Assert.Empty(Problems(document));

        // The door taken out: the wall held to the full 58 again.
        document.Remove(door);
        Assert.Contains("Rw 58 of a lightweight wall", Assert.Single(Said(document, wall)));
    }

    [Fact]
    public void ALinenStoreIsTakenAsBigAsTheBedroomBesideIt()
    {
        // A bedroom 5.7725 by 3.67 clear, 21.2 m², 63.6 m³; a linen store 1.7725 by 3.67, 19.5 m³; 10.5 m² of the partition between them.
        var (document, rooms, partitions) = Box(8000, 4000, new[] { 6000.0 }, "Single Bedroom", "Linen Store");
        var (bedroom, store) = (rooms[0], rooms[1]);
        var wall = partitions[0];
        Absorbent(bedroom);

        // The bedroom's confidential speech into the store, 47; the store asks no absorption (2.106) and its own noise nothing of the bedroom.
        // By the store's 19.5 m³ it would be 58; taken as big as the bedroom (9.3), 47 + 10 lg(10.5/63.6) + 14 = 53.2, Rw 53.
        Assert.Empty(Said(document, store));
        var said = Assert.Single(Said(document, wall));
        Assert.Contains("asks DnT,w 47 dB of a single-bed room's noise into a storeroom, Rw 53 of a lightweight wall of 10.5 m² into 64 m³ by 2.61", said);
        Assert.Contains("the Linen Store 2 taken as big as the Single Bedroom 1, a small room not normally occupied (9.3)", said);

        // Dense block, masonry: 47 - 7.8 + 11 = 50.2, Rw 50 - its 45 short.
        Retype(document, wall, "Block Wall - Dense 100mm");
        Assert.Contains("Rw 50 of a masonry wall", Assert.Single(Said(document, wall)));
        Retype(document, wall, "Stud Wall - Two Layers Each Side 130mm, Rw 56");
        Assert.Empty(Said(document, wall));
    }

    [Fact]
    public void ABirthingRoomIsNotPutBesideATheatre()
    {
        var (document, rooms, partitions) = Box(12000, 6000, new[] { 6000.0 }, "Birthing Room", "Operating Theatre");
        Absorbent(rooms.ToArray());
        Assert.Contains(Said(document, partitions[0]), said => said.StartsWith("it divides the Birthing Room 1 from the Operating Theatre 2", StringComparison.Ordinal)
            && said.Contains($"{Htm} (Table 4) asks that a birthing room's very high noise not be next to an operating theatre suite at all: avoid it in the layout")
            && said.Contains("DnT,w 57 dB at least"));
    }

    [Fact]
    public void AFloorOverAConsultingRoomIsHeldToTable4And2104()
    {
        // A ward over a consulting room, each 6.67 by 9.67 clear, a concrete floor between of Rw 45 and no impact figure.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var (ground, first) = (document.Levels[0], document.Levels.First(level => level.Elevation > 0));
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(7000, 0), new Point2D(7000, 10000), new Point2D(0, 10000) };
        foreach (var level in new[] { ground, first })
            for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level.Id, UnconnectedHeight = 3000 });
        var consulting = new Room { LevelId = ground.Id, Location = new Point2D(3500, 5000), Name = "Consulting Room", Number = "G1" };
        var ward = new Room { LevelId = first.Id, Location = new Point2D(3500, 5000), Name = "Ward", Number = "F1" };
        document.Add(consulting);
        document.Add(ward);
        Absorbent(consulting, ward);
        var type = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm");
        type.AcousticRating = 45;
        type.ImpactRating = 0;
        var floor = new Floor { LevelId = first.Id, TypeId = type.Id };
        floor.SetBoundary(corners);
        document.Add(floor);

        // 2.104: 65 at most over a consulting room, of medium sensitivity. Table 4: the consulting room's confidential speech up into the ward,
        // 47; the ward's moderate down, 37. 2.61 for concrete, the ward's volume over the area of one over the other its height, 3 m: 47 +
        // 10 lg(1/3) + 11 = 53.2, Rw 53 - as 9.6's 20 m² under 60 m³.
        var said = Said(document, floor);
        Assert.Contains(said, each => each.StartsWith("it is the Ward F1's floor over the Consulting Room G1, its impact sound not given", StringComparison.Ordinal) && each.Contains("(2.104) asks L'nT,w 65 dB at most"));
        Assert.Contains(said, each => each.StartsWith("it divides the Ward F1 from the Consulting Room G1 under it at Rw 45 dB", StringComparison.Ordinal)
            && each.Contains("asks DnT,w 47 dB of a consulting room's noise into a multi-bed room, Rw 53 of a masonry floor"));

        // Rw 53 and L'nT,w 62: met; L'nT,w 68, not.
        type.AcousticRating = 53;
        type.ImpactRating = 62;
        Assert.Empty(Said(document, floor));
        type.ImpactRating = 68;
        Assert.Contains("it lets L'nT,w 68 dB of impact sound into the Consulting Room G1 under the Ward F1", Assert.Single(Said(document, floor)));
    }

    [Fact]
    public void ConfidentialRoomsDoorsAreNotStraightAcrossACorridor()
    {
        // Consulting rooms south of a corridor 2 m wide, an interview room and an office for three north of it, each door 1000 off it.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var ground = document.Levels[0].Id;
        WallType Type(string name) => document.TypesOf<WallType>().First(type => type.Name == name);
        Wall Add(double x0, double y0, double x1, double y1, string type = "Interior - Partition 125mm")
        {
            var wall = new Wall { Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = Type(type).Id, LevelId = ground, UnconnectedHeight = 3000 };
            document.Add(wall);
            return wall;
        }

        Room Name(double x, double y, string name, string number)
        {
            var room = new Room { LevelId = ground, Location = new Point2D(x, y), Name = name, Number = number };
            document.Add(room);
            return room;
        }

        Door Hang(Wall wall, double along)
        {
            var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Acoustic Door - 1000 x 2100, FD30S Rw 35 Seals").Id, LevelId = ground, DistanceAlongWall = along };
            document.Add(door);
            return door;
        }

        var corners = new[] { (0.0, 0.0), (8000.0, 0.0), (8000.0, 10000.0), (0.0, 10000.0) };
        for (var i = 0; i < 4; i++) Add(corners[i].Item1, corners[i].Item2, corners[(i + 1) % 4].Item1, corners[(i + 1) % 4].Item2, "Exterior - Brick on Block 330mm");
        var south = Add(0, 4000, 8000, 4000);
        var north = Add(0, 6000, 8000, 6000);
        Add(4000, 0, 4000, 4000);
        Add(4000, 6000, 4000, 10000);
        Name(4000, 5000, "Corridor", "C1");
        Name(2000, 2000, "Consulting Room", "1");
        Name(6000, 2000, "Consulting Room", "2");
        Name(2000, 8000, "Interview Room", "3");
        Name(6000, 8000, "Office", "4").OccupantCount = 3;
        Hang(south, 2000);
        var interview = Hang(north, 2000);
        Hang(south, 6000);
        Hang(north, 6000);

        // The interview room's door straight across from the first consulting room's; the office, for three, is not private.
        List<string> Across() => Problems(document).Select(problem => problem.Said).Where(said => said.Contains("(2.84)")).ToList();
        var said = Assert.Single(Across());
        Assert.Contains("straight across from the", said);
        Assert.Contains($"{Htm} (2.84) asks doors to confidential and private rooms to be as far apart as can be, and not directly opposite each other", said);

        // The interview room's door moved 1.2 m along: clear of the other.
        interview.DistanceAlongWall = 3200;
        Assert.Empty(Across());
    }
}
