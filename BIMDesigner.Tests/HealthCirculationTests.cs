using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// Healthcare premises' circulation by Health Building Note 00-04, round 201: corridors 1500 clear, 2150 where beds go (3.7, 3.9); a bed's
/// door from a corridor (8.19), a vision panel across a corridor (8.56), 450 beside a leading edge (8.7), no door standing into a corridor but a
/// service cupboard's (3.17, 3.18); lobbies by their doors and beds (4.5 to 4.9); stairs' goings and handrails (5.13, 7.5, 7.11); lifts' cars
/// and doors (6.9, 6.29, 6.30).
/// </summary>
public class HealthCirculationTests
{
    private const string Brick = "Exterior - Brick on Block 330mm", Partition = "Interior - Partition 125mm", Wide = "Single - 1000 x 2100";
    private const string Hbn = "Health Building Note 00-04";

    private static Wall Wall(BimDocument document, Point2D from, Point2D to, string type = Partition, int level = 0)
    {
        var wall = new Wall { Start = from, End = to, TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = document.Levels[level].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type = Wide)
    {
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id, LevelId = wall.LevelId, DistanceAlongWall = along };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, string name, string number, double x, double y)
    {
        var room = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Name = name, Number = number };
        document.Add(room);
        return room;
    }

    /// <summary>Turns a door to open into a room - or out of it.</summary>
    private static void Swing(BimDocument document, Door door, Room room, bool into)
    {
        var sweep = DoorSwing.Sweeps(document, door).First();
        var inside = Polygon2D.Contains(room.GetBoundary(document).Polygon, new Point2D(sweep.Average(point => point.X), sweep.Average(point => point.Y)));
        if (inside != into) door.FlipFacing = !door.FlipFacing;
    }

    private static void Retype(BimDocument document, Door door, string type) => door.TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id;

    private static List<PlacementProblem> Heard(BimDocument document, Door door)
    {
        using var kept = ModelCache.Begin(document);
        return Doors.Problems(document, door, document.ProjectInformation.ClearanceStandard).ToList();
    }

    private static List<PlacementProblem> Hbns(BimDocument document, Door door) => Heard(document, door).Where(problem => problem.Rule.StartsWith(Hbn, StringComparison.Ordinal)).ToList();

    private static string Verdict(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return Circulation.Verdict(document, room)!;
    }

    private sealed record Ward(BimDocument Document, Wall CorridorWall, Room Corridor, Room West, Room East, Door WestDoor, Door EastDoor);

    /// <summary>
    /// A storey 20 m by 10 m of the building type given: a corridor along the south - its partition's centre <paramref name="corridor"/> up,
    /// that less 165 and 62.5 clear - two rooms north of it split at x 10 m, the west one named as given, each off a 1000 door from the corridor
    /// at 5 and 15 m opening into it.
    /// </summary>
    private static Ward Build(double corridor = 1800, string west = "Office", string building = "Hospital")
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = building;
        var corners = new[] { new Point2D(0, 0), new Point2D(20000, 0), new Point2D(20000, 10000), new Point2D(0, 10000) };
        for (var i = 0; i < 4; i++) Wall(document, corners[i], corners[(i + 1) % 4], Brick);
        var corridorWall = Wall(document, new Point2D(0, corridor), new Point2D(20000, corridor));
        Wall(document, new Point2D(10000, corridor), new Point2D(10000, 10000));
        var hall = Room(document, "Corridor", "C1", 10000, corridor / 2);
        var westRoom = Room(document, west, "W1", 5000, 6000);
        var eastRoom = Room(document, "Office", "O2", 15000, 6000);
        var westDoor = Door(document, corridorWall, 5000);
        var eastDoor = Door(document, corridorWall, 15000);
        Swing(document, westDoor, westRoom, into: true);
        Swing(document, eastDoor, eastRoom, into: true);
        return new Ward(document, corridorWall, hall, westRoom, eastRoom, westDoor, eastDoor);
    }

    [Fact]
    public void AHealthcareCorridorIs1500ClearAnd2150WhereBedsGo()
    {
        // 1700 - 165 - 62.5 = 1472.5 clear, two offices off it: over Approved Document M's 1200, under the note's 1500 (3.7, Appendix 2).
        var narrow = Build(1700);
        var said = Verdict(narrow.Document, narrow.Corridor);
        Assert.Contains($"1473 clear at its narrowest - {Hbn} (3.7, Appendix 2) recommends 1500 unobstructed in healthcare premises", said);
        Assert.DoesNotContain("(3.14a, b)", said);
        Assert.Contains(Warnings.RoomShortfalls(narrow.Document, narrow.Corridor), shortfall => shortfall.StartsWith($"Corridor - 1473 clear at its narrowest - {Hbn} (3.7", StringComparison.Ordinal));

        // 1800 - 227.5 = 1572.5: enough for general traffic.
        var general = Build();
        Assert.DoesNotContain(Hbn, Verdict(general.Document, general.Corridor));

        // A ward off it: beds go along it - 2150 (3.9).
        var ward = Build(west: "Ward");
        Assert.Contains($"1573 clear at its narrowest, with the Ward W1 opening off it - {Hbn} (3.9) recommends 2150 clear for beds and trolleys", Verdict(ward.Document, ward.Corridor));

        // 2400 - 227.5 = 2172.5: enough for beds.
        var wide = Build(2400, "Ward");
        Assert.DoesNotContain(Hbn, Verdict(wide.Document, wide.Corridor));

        // A health centre's corridor as a hospital's; an office's not the note's.
        var centre = Build(1700, building: "Health Centre");
        Assert.Contains($"{Hbn} (3.7", Verdict(centre.Document, centre.Corridor));
        var office = Build(1700, "Ward", "Office");
        Assert.DoesNotContain(Hbn, Verdict(office.Document, office.Corridor));
    }

    [Fact]
    public void ABedsDoorFromACorridorIs1550ClearOr1200OffACorridor2900Wide()
    {
        // The ward's 1000 door: 1000 - 100 - 40 = 860 clear, off a corridor 1572.5 wide - 1550 asked (8.19).
        var ward = Build(west: "Ward");
        var document = ward.Document;
        var said = Assert.Single(Hbns(document, ward.WestDoor));
        Assert.Equal("it gives 860 clear, into the Ward W1 off the Corridor C1, 1573 wide opposite it.", said.Said);
        Assert.StartsWith($"{Hbn} (8.19) recommends 1550 effective clear width, both leaves open, for a bed turning into a room from a corridor", said.Rule);

        // A pair 1800 wide: 1800 - 100 - 80 = 1620 with both leaves open - but swinging both ways, panelled, it wants a vision panel (8.56).
        Retype(document, ward.WestDoor, "Double - 1800 x 2100");
        Assert.Equal("it swings both ways, with no vision panel.", Assert.Single(Hbns(document, ward.WestDoor)).Said);

        // A French pair 1500 wide, 1320 clear: short of 1550 off a corridor 1572.5 wide...
        Retype(document, ward.WestDoor, "French Double - 1500 x 2100");
        Assert.Equal("it gives 1320 clear with both leaves open, into the Ward W1 off the Corridor C1, 1573 wide opposite it.", Assert.Single(Hbns(document, ward.WestDoor)).Said);

        // ... enough off one 3200 - 227.5 = 2972.5 wide, over 2900: 1200 asked.
        var wide = Build(3200, "Ward");
        Retype(wide.Document, wide.WestDoor, "French Double - 1500 x 2100");
        Assert.Empty(Hbns(wide.Document, wide.WestDoor));

        // The library's bed door: 1620 clear, fire-rated, glazed.
        Retype(document, ward.WestDoor, "Bed Door - Double 1800 x 2100, FD30S Vision Panels");
        Assert.Empty(Hbns(document, ward.WestDoor));

        // An office's door off the same corridor: no bed through it.
        Assert.Empty(Hbns(document, ward.EastDoor));
    }

    [Fact]
    public void ADoorAcrossACorridorHasAVisionPanelAndADoorsLeadingEdge450Beside()
    {
        // A partition across the corridor at x 10 m, a flush 1000 door in it: Corridor C1 west of it, C2 east - no vision panel (8.56).
        var ward = Build();
        var document = ward.Document;
        ward.Corridor.Location = new Point2D(5000, 900);
        var across = Door(document, Wall(document, new Point2D(10000, 0), new Point2D(10000, 1800)), 900);
        Room(document, "Corridor", "C2", 15000, 900);
        var said = Assert.Single(Hbns(document, across), problem => problem.Rule.Contains("(8.56)"));
        Assert.Matches("^it divides the Corridor C[12] from the Corridor C[12] with no vision panel\\.$", said.Said);
        Assert.Single(Heard(document, across), problem => problem.Said.Contains("vision panel", StringComparison.Ordinal));

        // Corridors either side, it is the corridor's own door: not one standing into it (3.17; Approved Document M 3.14g).
        Assert.DoesNotContain(Heard(document, across), problem => problem.Said.StartsWith("it opens into the Corridor", StringComparison.Ordinal));

        // An FD30S with a vision panel: no vision panel asked.
        Retype(document, across, "Fire Door FD30S Vision Panel - 1000 x 2100");
        Assert.DoesNotContain(Hbns(document, across), problem => problem.Rule.Contains("(8.56)"));

        // The east office's door moved 350 off the partition at x 10 m: Approved Document M's 300 met one way round, the note's 450 not (8.7).
        var nib = Build();
        nib.EastDoor.DistanceAlongWall = 10000 + 62.5 + 350 + 500;
        var rules = new[] { false, true }.Select(hand =>
        {
            nib.EastDoor.FlipHand = hand;
            Swing(nib.Document, nib.EastDoor, nib.East, into: true);
            return Heard(nib.Document, nib.EastDoor).Select(problem => problem.Rule).ToList();
        }).ToList();
        Assert.Single(rules, each => each.Any(rule => rule.StartsWith($"{Hbn} (8.7, Appendix 2) recommends 450 clear beside a door's leading edge", StringComparison.Ordinal)));
        Assert.DoesNotContain(rules, each => each.Any(rule => rule.StartsWith("Approved Document M Volume 2 (3.10c", StringComparison.Ordinal)));

        // In an office the same door is Approved Document M's, and met.
        var office = Build(building: "Office");
        office.EastDoor.DistanceAlongWall = 10000 + 62.5 + 350 + 500;
        foreach (var hand in new[] { false, true })
        {
            office.EastDoor.FlipHand = hand;
            Swing(office.Document, office.EastDoor, office.East, into: true);
            Assert.DoesNotContain(Heard(office.Document, office.EastDoor), problem => problem.Rule.Contains("leading edge"));
        }
    }

    [Fact]
    public void NoDoorStandsIntoAHealthcareCorridorButALockedServiceCupboards()
    {
        // A store's 1000 door turned to open into the corridor: Approved Document M lets a small store's (3.14g); the note does not (3.17, 3.18).
        var ward = Build(west: "Store");
        var document = ward.Document;
        Swing(document, ward.WestDoor, ward.West, into: false);
        var said = Assert.Single(Heard(document, ward.WestDoor), problem => problem.Said.StartsWith("it opens into the Corridor", StringComparison.Ordinal));
        Assert.Equal("it opens into the Corridor, standing 900 into it when fully open.", said.Said);
        Assert.StartsWith($"{Hbn} (3.17, 3.18, Appendix 2)", said.Rule);

        // A switch cupboard's: may.
        ward.West.Name = "Switch Cupboard";
        Assert.DoesNotContain(Heard(document, ward.WestDoor), problem => problem.Said.StartsWith("it opens into the Corridor", StringComparison.Ordinal));

        // An office's store: Approved Document M's exception holds.
        var office = Build(west: "Store", building: "Office");
        Swing(office.Document, office.WestDoor, office.West, into: false);
        Assert.DoesNotContain(Heard(office.Document, office.WestDoor), problem => problem.Said.StartsWith("it opens into the Corridor", StringComparison.Ordinal));
    }

    [Fact]
    public void AHealthcareLobbyIsWideAndLongEnoughForItsDoorsAndBeds()
    {
        // An entrance lobby 2000 - 165 - 62.5 = 1772.5 wide, 3000 - 165 - 62.5 = 2772.5 between its doors' faces, both 1000 doors opening into it,
        // 437.5 beside each leading edge: the note takes nothing off for it (Appendix 2) - 900 + 900 + 1570 = 3370 asked (4.9), Approved Document M
        // asking 3370 too.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var corners = new[] { new Point2D(0, 0), new Point2D(12000, 0), new Point2D(12000, 8000), new Point2D(0, 8000) };
        var outside = new List<Wall>();
        for (var i = 0; i < 4; i++) outside.Add(Wall(document, corners[i], corners[(i + 1) % 4], Brick));
        var inner = Wall(document, new Point2D(0, 3000), new Point2D(5000, 3000));
        Wall(document, new Point2D(5000, 0), new Point2D(5000, 3000));
        Wall(document, new Point2D(2000, 0), new Point2D(2000, 3000));
        var lobby = Room(document, "Entrance Lobby", "L1", 1000, 1500);
        var hall = Room(document, "Reception", "R1", 6000, 5000);
        Room(document, "Store", "S1", 3500, 1500);
        var outer = Door(document, outside[0], 1000);
        var inside = Door(document, inner, 1000);
        Swing(document, outer, lobby, into: true);
        Swing(document, inside, lobby, into: true);
        var said = Verdict(document, lobby);
        Assert.Contains("2773 long between its doors - Approved Document M Volume 2 (2.29a, Diagram 10) asks 3370: the leaves swinging into it, 1800, and 1570 for a wheelchair with a companion pushing;", said);
        Assert.Contains($"2773 long between its doors - {Hbn} (4.9, Appendix 2) recommends 1570 clear of the furthest any door swings into it, 3370 here", said);
        Assert.DoesNotContain("wide - Health Building Note", said);

        // The inner door turned to open into the reception: 900 + 1570 = 2470 - met.
        Swing(document, inside, hall, into: true);
        Assert.DoesNotContain(Hbn, Verdict(document, lobby));

        // The reception a ward: a bed's way - 2150 wide (4.8), 900 + 4100 = 5000 long (4.9).
        hall.Name = "Ward";
        said = Verdict(document, lobby);
        Assert.Contains($"1773 wide - {Hbn} recommends 2150 on a bed's way (4.8)", said);
        Assert.Contains($"2773 long between its doors - {Hbn} (4.9, Appendix 2) recommends 4100 clear of the furthest any door swings into it for beds and trolleys, 5000 here", said);
    }

    [Fact]
    public void AHealthcareStairsGoingsAre280AndItsHandrails40To45Across()
    {
        static (BimDocument, Stair) Stair(string building, string type)
        {
            var document = BimDocument.CreateDefault();
            document.ProjectInformation.BuildingType = building;
            var stair = new Stair { TypeId = document.TypesOf<StairType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(0, 0), Angle = 90, Width = 1200, Railings = StairRailings.BothSides };
            document.Add(stair);
            return (document, stair);
        }

        // The library's concrete stair, goings of 250: Approved Document K's general access stair, short of the note's 280 (5.13).
        var (document, stair) = Stair("Hospital", "Stair - Concrete");
        var said = Stairs.Problems(document, stair).Where(each => each.Contains(Hbn)).ToList();
        Assert.Equal($"Each going is 250: {Hbn} (5.13, Appendix 2) recommends 280 at least in healthcare buildings, 300 preferred.", Assert.Single(said));

        // Its handrail 50 across: Approved Document K's 32 to 50, not the note's 40 to 45 (7.5).
        document.FindType<StairType>(stair.TypeId)!.HandrailWidth = 50;
        Assert.Contains($"Its handrail is 50 across: {Hbn} (7.5, Appendix 2) recommends 40 to 45 for a round one in healthcare premises.", Stairs.Problems(document, stair));

        // The library's healthcare stair: nothing the note says - in a children's hospital too, its second rail at 600 (7.11).
        var (healthcare, good) = Stair("Hospital", "Stair - Concrete, Healthcare 170 Rise, 300 Going");
        Assert.DoesNotContain(Stairs.Problems(healthcare, good), each => each.Contains(Hbn));
        var (children, plain) = Stair("Children's Hospital", "Stair - Concrete");
        Assert.Contains($"It has no second handrail at 600: {Hbn} (7.11) recommends one on stairs and landings in children's healthcare facilities.", Stairs.Problems(children, plain));
        var (childrens, railed) = Stair("Children's Hospital", "Stair - Concrete, Healthcare 170 Rise, 300 Going");
        Assert.DoesNotContain(Stairs.Problems(childrens, railed), each => each.Contains(Hbn));

        // An office's concrete stair: Approved Document K's alone.
        var (office, officeStair) = Stair("Office", "Stair - Concrete");
        Assert.DoesNotContain(Stairs.Problems(office, officeStair), each => each.Contains(Hbn));
    }

    [Fact]
    public void AHealthcareLiftIs1600By1400ItsDoors1100ClearABedLifts1370()
    {
        // A corridor along the south, its wall on y 2000; a lift's car centred behind a landing door at x 7.5 m, 450 behind the wall.
        static (BimDocument, Component, Door) Lift(string building, string car, string door)
        {
            var document = BimDocument.CreateDefault();
            document.ProjectInformation.BuildingType = building;
            var corners = new[] { new Point2D(0, 0), new Point2D(16000, 0), new Point2D(16000, 8000), new Point2D(0, 8000) };
            for (var i = 0; i < 4; i++) Wall(document, corners[i], corners[(i + 1) % 4], Brick);
            var corridor = Wall(document, new Point2D(0, 2000), new Point2D(16000, 2000));
            Room(document, "Corridor", "C1", 8000, 1000);
            var kind = document.TypesOf<ComponentType>().First(each => each.Name == car);
            var piece = new Component { TypeId = kind.Id, TypeKind = kind.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(7500, 2000 + 450 + kind.Depth / 2), Elevation = 0 };
            document.Add(piece);
            return (document, piece, Door(document, corridor, 7500, door));
        }

        static List<PlacementProblem> Said(BimDocument document, Component lift)
        {
            using var kept = ModelCache.Begin(document);
            return Lifts.Problems(document, lift, document.ProjectInformation.ClearanceStandard).Where(problem => problem.Rule.StartsWith(Hbn, StringComparison.Ordinal)).ToList();
        }

        // The 8 person lift, 1100 by 1400, its 900 door 800 clear and 2050 high: the note's 1600 by 1400 (6.9) and 1100 by 2000 (6.29).
        var (document, lift, _) = Lift("Hospital", "Passenger Lift - 8 Person, Car 1100 x 1400", "Lift Landing Door - Sliding 900 x 2100");
        var said = Said(document, lift);
        Assert.Equal(2, said.Count);
        Assert.Equal("its car is 1100 wide and 1400 deep.", said[0].Said);
        Assert.StartsWith($"{Hbn} (6.9, Appendix 2) recommends a general traffic lift's car 1600 wide and 1400 deep", said[0].Rule);
        Assert.Equal($"its landing door on the {document.Levels[0].Name} gives 800 clear and 2050 high.", said[1].Said);
        Assert.StartsWith($"{Hbn} (6.29)", said[1].Rule);

        // The 17 person lift, 2000 by 1400, with the library's healthcare landing door, 1100 clear: nothing said.
        var (big, bigLift, _) = Lift("Hospital", "Passenger Lift - 17 Person, Car 2000 x 1400", "Lift Landing Door - Sliding 1200 x 2100, HBN 00-04");
        Assert.Empty(Said(big, bigLift));

        // The bed lift behind the 1100 door: a trolley or bed lift's 1370 (6.30); behind the bed lift's door, 1400 clear and 2150 high, met.
        var (beds, bedLift, bedDoor) = Lift("Hospital", "Bed Passenger Lift - Car 1800 x 2700, HTM 08-02", "Lift Landing Door - Sliding 1200 x 2100, HBN 00-04");
        var bedSaid = Assert.Single(Said(beds, bedLift));
        Assert.Equal($"its landing door on the {beds.Levels[0].Name} gives 1100 clear and 2050 high.", bedSaid.Said);
        Assert.StartsWith($"{Hbn} (6.30) recommends a trolley or bed lift's doors 1370 clear and 2100 high", bedSaid.Rule);
        Retype(beds, bedDoor, "Lift Landing Door - Sliding 1500 x 2200, Bed Lift");
        Assert.Empty(Said(beds, bedLift));

        // The corridor the bed lift lands on carries beds: 1772.5 clear, 2150 asked (3.9).
        Assert.Contains($"1773 clear at its narrowest, with a lift 1800 by 2700 for beds and trolleys landing on it - {Hbn} (3.9)", Verdict(beds, beds.All<Room>().Single()));

        // An office's 8 person lift: Approved Document M's, met.
        var (office, officeLift, _) = Lift("Office", "Passenger Lift - 8 Person, Car 1100 x 1400", "Lift Landing Door - Sliding 900 x 2100");
        Assert.Empty(Said(office, officeLift));
    }
}
