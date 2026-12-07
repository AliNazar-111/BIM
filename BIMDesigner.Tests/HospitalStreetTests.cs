using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A hospital by Health Technical Memorandum 05-02, Firecode, round 200: its hospital streets (3.37 to 3.40, 3.45), escape lifts (3.49, 3.50),
/// protected lobbies into stairs, lifts and intensive care (5.34, 3.65), intensive care's sub-compartments (3.66), its linings by Table 4, and a
/// health centre's minor procedure rooms (2.33 to 2.35).
/// </summary>
public class HospitalStreetTests
{
    private const string Brick = "Exterior - Brick on Block 330mm";
    private const string Partition = "Interior - Partition 125mm";
    private const string Compartment = "Separating Wall - Dense Blockwork 215mm";
    private const string Fd30 = "Fire Door FD30S - 900 x 2100";
    private const string Fd60 = "Fire Door FD60S - 1000 x 2100";
    private const string LiftDoor = "Lift Landing Door - Sliding 900 x 2100";
    private const string BedLift = "Bed Passenger Lift - Car 1800 x 2700, HTM 08-02";

    private static readonly string[] StreetRules = { "(3.37", "(3.38", "(3.39", "(3.45", "(3.49", "(3.66" };

    private static Wall Wall(BimDocument document, Guid level, double x0, double y0, double x1, double y1, string type)
    {
        var wall = new Wall { Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = level, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type)
    {
        var door = new Door { HostWallId = wall.Id, DistanceAlongWall = along, LevelId = wall.LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, Guid level, double x, double y, string name, string number)
    {
        var room = new Room { LevelId = level, Location = new Point2D(x, y), Name = name, Number = number };
        document.Add(room);
        return room;
    }

    private static Component Place(BimDocument document, Guid level, string type, double x, double y)
    {
        var kind = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = kind.Id, TypeKind = kind.Kind, LevelId = level, Location = new Point2D(x, y), Elevation = 0 };
        document.Add(piece);
        return piece;
    }

    /// <summary>
    /// A hospital street on a storey from x 0 to <paramref name="length"/>, its walls' centres <paramref name="width"/> apart - an outside wall
    /// along its south, compartment walls along its north, 3300 apart leaving 3014.5 clear - outside walls at its ends with final exits where
    /// asked, and more in its south wall at <paramref name="southExits"/>; walls of 30 minutes across it at <paramref name="cuts"/>, each with an
    /// FD30S door in its middle; a room of it between each, Hospital Street HS1, HS2 and on. North of it, 8 m deep to an outside wall, the rooms
    /// given, N1, N2 and on, each between compartment walls, its wall to the street of the type given with a door from the street in its middle -
    /// a lift's landing door into a lift, an FD60S in a compartment wall, an FD30S in another.
    /// </summary>
    private static (List<Room> Streets, List<Room> North, Dictionary<double, Wall> Dividers, Dictionary<string, Door> Doors) Street(BimDocument document, Guid level, double length, double[] cuts,
        (double From, double To, string Name, string Wall)[] north, bool westExit = true, bool eastExit = true, double width = 3300, double[]? southExits = null)
    {
        var exterior = document.TypesOf<DoorType>().First(each => each.Function == DoorFunction.Exterior).Name;
        var deep = width + 8000;
        var south = Wall(document, level, 0, 0, length, 0, Brick);
        foreach (var x in southExits ?? Array.Empty<double>()) Door(document, south, x, exterior);
        var west = Wall(document, level, 0, 0, 0, deep, Brick);
        var east = Wall(document, level, length, 0, length, deep, Brick);
        Wall(document, level, 0, deep, length, deep, Brick);
        if (westExit) Door(document, west, width / 2, exterior);
        if (eastExit) Door(document, east, width / 2, exterior);

        var ends = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        foreach (var x in cuts) Door(document, Wall(document, level, x, 0, x, width, Partition), width / 2, Fd30);
        var streets = new List<Room>();
        for (var k = 0; k + 1 < ends.Count; k++) streets.Add(Room(document, level, (ends[k] + ends[k + 1]) / 2, width / 2, "Hospital Street", $"HS{k + 1}"));

        // The north side: each room's wall to the street, compartment walls in the gaps, a compartment wall at each room's sides.
        var rooms = new List<Room>();
        var dividers = new Dictionary<double, Wall>();
        var doors = new Dictionary<string, Door>();
        var at = 0.0;
        foreach (var (from, to, name, type) in north.OrderBy(each => each.From))
        {
            if (from > at + 1) Wall(document, level, at, width, from, width, Compartment);
            var front = Wall(document, level, from, width, to, width, type);
            var kind = name.StartsWith("Lift", StringComparison.Ordinal) ? LiftDoor : type == Compartment ? Fd60 : Fd30;
            doors[$"{name} N{rooms.Count + 1}"] = Door(document, front, (to - from) / 2, kind);
            foreach (var x in new[] { from, to }.Where(x => x > 1 && x < length - 1 && !dividers.ContainsKey(x)))
                dividers[x] = Wall(document, level, x, width, x, deep, Compartment);
            rooms.Add(Room(document, level, (from + to) / 2, width + 4000, name, $"N{rooms.Count + 1}"));
            at = to;
        }

        if (at < length - 1) Wall(document, level, at, width, length, width, Compartment);
        return (streets, rooms, dividers, doors);
    }

    private static BimDocument Hospital()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        return document;
    }

    /// <summary>What Firecode's rules given say of a model, worked out once as the warnings are - in a cache of the model while they are.</summary>
    private static List<string> Said(BimDocument document, params string[] rules)
    {
        using var kept = ModelCache.Begin(document);
        return Hospitals.Problems(document).Select(problem => $"{problem.Room.Name} {problem.Room.Number}: {problem.Said}").Where(text => rules.Any(text.Contains)).ToList();
    }

    private static List<string> DoorsSaid(BimDocument document)
    {
        using var kept = ModelCache.Begin(document);
        return document.All<Door>().SelectMany(door => document.FindType<DoorType>(door.TypeId) is { } type ? Hospitals.Problems(document, door, type).Select(problem => problem.Said) : Array.Empty<string>()).ToList();
    }

    private static (double, double, string, string)[] Wards(double length, double each = 30000) =>
        Enumerable.Range(0, (int)(length / each)).Select(k => (k * each, (k + 1) * each, "Ward", Compartment)).ToArray();

    [Fact]
    public void AHospitalStreetIsACompartmentOfItsOwn3000WideInSubCompartmentsOf30MetresAtMost()
    {
        // 90 m long, walls across it at 30 and 60 m, a ward of 30 m off each part: three sub-compartments, nothing said.
        var cuts = new[] { 30000.0, 60000.0 };
        var document = Hospital();
        var level = document.Levels[0];
        Street(document, level.Id, 90000, cuts, Wards(90000));
        Assert.Equal(3, Hospitals.SubCompartments(document, level.Id).Count(sub => sub.Any(Hospitals.Street)));
        Assert.Empty(Said(document, StreetRules));

        // 3000 between the walls' centres: 3000 - 165 - 120.5 = 2714.5 clear - the separating wall 241 thick with its plaster - each of its three rooms.
        var narrow = Hospital();
        Street(narrow, narrow.Levels[0].Id, 90000, cuts, Wards(90000), width: 3000);
        var said = Said(narrow, "(3.37b");
        Assert.Equal(3, said.Count);
        Assert.Equal("Hospital Street HS1: it is a hospital street 2715 wide - Health Technical Memorandum 05-02 (3.37b, Figure 7) asks a hospital street 3000 clear at least", said[0]);

        // One wall across it, at 30 m: two sub-compartments, the east one 60 m long - 30062.5 to 89835 clear, its walk end to end about 59.4 m.
        var two = Hospital();
        Street(two, two.Levels[0].Id, 90000, new[] { 30000.0 }, Wards(90000));
        said = Said(two, "(3.37c");
        Assert.Contains($"Hospital Street HS1: the hospital street on the {level.Name} is 2 sub-compartments - Health Technical Memorandum 05-02 (3.37c, Figures 7 and 8) asks a hospital street divided into three sub-compartments at least, each 30 m long at most, by walls of 30 minutes across it with 30 minute fire doors", said);
        var part = Assert.Single(said, text => text.StartsWith("Hospital Street HS2: its sub-compartment", StringComparison.Ordinal));
        Assert.Matches(@"is 59\.[4-6] m long - Health Technical Memorandum 05-02 \(3\.37c\) asks each of a hospital street's sub-compartments 30 m long at most", part);

        // An office off it behind a wall of 30 minutes, its door an FD30S: in the street's compartment.
        var office = Hospital();
        Street(office, office.Levels[0].Id, 90000, cuts, new[] { (0.0, 30000.0, "Ward", Compartment), (30000.0, 45000.0, "Office", Partition), (45000.0, 60000.0, "Ward", Compartment), (60000.0, 90000.0, "Ward", Compartment) });
        Assert.Equal($"Hospital Street HS1: the hospital street on the {level.Name} is one compartment with Office N2 - Health Technical Memorandum 05-02 (3.37a, f, Figures 7 and 8) asks a hospital street built as a compartment of its own, compartment walls of 60 minutes between it and the departments, holding no accommodation but sanitary",
            Assert.Single(Said(office, StreetRules)));
    }

    [Fact]
    public void AtTheGroundItsFinalExitsAreAtItsEnds180MetresApartAndNoEntranceIsOver90MetresFromOne()
    {
        // 120 m in four parts of 30 m, a ward off each, final exits at both ends: nothing said.
        var cuts = new[] { 30000.0, 60000.0, 90000.0 };
        var both = Hospital();
        Street(both, both.Levels[0].Id, 120000, cuts, Wards(120000));
        Assert.Empty(Said(both, StreetRules));
        var name = both.Levels[0].Name;

        // No final exit at its east end: one final exit; the east ward's entrance at x 105 m, its point 3092.5 up, is 104.7 m from the west exit's
        // at x 265 by the doors across the street at y 1650 - 89.7 m to the last, then 15.1 m across - more than 90.
        var one = Hospital();
        Street(one, one.Levels[0].Id, 120000, cuts, Wards(120000), eastExit: false);
        var said = Said(one, StreetRules);
        Assert.Contains($"Hospital Street HS1: the hospital street on the {name} has one final exit - Health Technical Memorandum 05-02 (3.37d, Figure 7) asks a hospital street at the ground two final exits at least, one at every extremity", said);
        var far = Assert.Single(said, text => text.Contains("(3.37d iii", StringComparison.Ordinal));
        Assert.Matches($@"^Hospital Street HS1: the Ward's entrance from the hospital street on the {name} is 10[45]\.\d m from a final exit along it - Health Technical Memorandum 05-02 \(3\.37d iii, Figure 7\) asks a compartment's exit into a hospital street 90 m at most from a final exit$", far);

        // Its second final exit in the south wall at 45 m, not at the east end: that end has none.
        var middle = Hospital();
        Street(middle, middle.Levels[0].Id, 120000, cuts, Wards(120000), eastExit: false, southExits: new[] { 45000.0 });
        Assert.Equal($"Hospital Street HS4: it is an end of the hospital street on the {name} with no final exit - Health Technical Memorandum 05-02 (3.37d i, Figure 7) asks a hospital street at the ground a final exit at every extremity",
            Assert.Single(Said(middle, StreetRules)));

        // 200 m in eight parts of 25 m, a ward near the middle: its final exits 199.5 m apart straight, x 265 to 199735, 199.7 walked through the doors across it; the ward's entrance at 95 m
        // about 94.9 m from the west one.
        var longer = Hospital();
        Street(longer, longer.Levels[0].Id, 200000, Enumerable.Range(1, 7).Select(k => k * 25000.0).ToArray(), new[] { (85000.0, 105000.0, "Ward", Compartment) });
        said = Said(longer, StreetRules);
        Assert.Equal(2, said.Count);
        Assert.Matches($@"^Hospital Street HS1: the hospital street on the {name} has final exits 199\.[4-9] m apart along it - Health Technical Memorandum 05-02 \(3\.37d ii, Figure 7\) asks a hospital street's final exits 180 m apart at most, measured along it$", said[0]);
        Assert.Matches(@"the Ward's entrance from the hospital street on the .+ is 9[45]\.\d m from a final exit along it", said[1]);
    }

    /// <summary>
    /// A hospital on two storeys: on the upper, a street 54 m long - a part 18 m long at each end, one between - an intensive care unit off the
    /// middle one, two rooms 9 m by 8 m with an FD30S between; Stair 1 at its west end and Stair 2 at its east, each 5 m by 8 m, a stair 1200 wide
    /// up from the ground; Lift 1 beside Stair 1 and Lift 2 at <paramref name="lift2"/>, bed lifts in shafts 2600 wide, each car 450 behind the
    /// shaft's front wall, with landing doors on both
    /// storeys - Lift 2 of the type given.
    /// </summary>
    private static (BimDocument Document, Dictionary<string, Door> Doors, Dictionary<double, Wall> Dividers) Upper(double lift2 = 46400, string lift2Type = BedLift, bool stair2Door = true,
        (double, double, string, string)? extra = null)
    {
        var document = Hospital();
        var (ground, upper) = (document.Levels[0].Id, document.Levels[1].Id);
        var north = new List<(double From, double To, string Name, string Wall)>
        {
            (0.0, 5000.0, "Stair 1", Compartment), (5000.0, 7600.0, "Lift 1", Compartment), (18000.0, 27000.0, "Intensive Care", Compartment),
            (27000.0, 36000.0, "Clean Utility", Compartment), (lift2, lift2 + 2600, "Lift 2", Compartment), (49000.0, 54000.0, "Stair 2", Compartment)
        };
        if (extra is { } more) north.Add(more);
        var (_, _, dividers, doors) = Street(document, upper, 54000, new[] { 18000.0, 36000.0 }, north.ToArray(), westExit: false, eastExit: false);

        // The unit's two rooms: a wall of 30 minutes between, an FD30S in it.
        dividers[27000].TypeId = document.TypesOf<WallType>().First(each => each.Name == Partition).Id;
        Door(document, dividers[27000], 4000, Fd30);
        if (!stair2Door) document.Remove(doors.First(entry => entry.Key.StartsWith("Stair 2", StringComparison.Ordinal)).Value);

        // On the ground: the stairs' and lifts' enclosures, a stair in each stair, a landing door in each shaft.
        var stairType = document.TypesOf<StairType>().First().Id;
        foreach (var (from, to, name) in new[] { (0.0, 5000.0, "Stair 1"), (5000.0, 7600.0, "Lift 1"), (lift2, lift2 + 2600, "Lift 2"), (49000.0, 54000.0, "Stair 2") })
        {
            var front = Wall(document, ground, from, 3300, to, 3300, Compartment);
            Wall(document, ground, from, 3300, from, 11300, Compartment);
            Wall(document, ground, to, 3300, to, 11300, Compartment);
            Wall(document, ground, from, 11300, to, 11300, Compartment);
            Room(document, ground, (from + to) / 2, 7300, name, string.Empty);
            if (name.StartsWith("Lift", StringComparison.Ordinal))
            {
                Door(document, front, 1300, LiftDoor);
                var car = name == "Lift 2" ? lift2Type : BedLift;
                Place(document, ground, car, (from + to) / 2, 3750 + document.TypesOf<ComponentType>().First(each => each.Name == car).Depth / 2);
            }
            else
                document.Add(new Stair { TypeId = stairType, LevelId = ground, TopLevelId = upper, Start = new Point2D((from + to) / 2, 4300), Angle = 90, Width = 1200 });
        }

        return (document, doors, dividers);
    }

    [Fact]
    public void AboveTheGroundItReachesTwoStairsInSeparatePartsAndEscapeLiftsServeIntensiveCare()
    {
        // Two stairs, 49.1 m apart along it; the unit's entrances 20.3 m from one; two bed lifts in its end parts; the unit two sub-compartments.
        var (document, _, _) = Upper();
        var upper = document.FindLevel(document.Levels[1].Id)!;
        Assert.Equal(2, VerticalEscape.Stairs(document).Count);
        Assert.Empty(Said(document, StreetRules));
        Assert.Empty(DoorsSaid(document));

        // Lift 2 a 17 person lift, 2000 by 1400: one escape lift.
        var (small, _, _) = Upper(lift2Type: "Passenger Lift - 17 Person, Car 2000 x 1400");
        Assert.Equal($"Intensive Care N3: the {upper.Name} is {upper.Elevation / 1000:0.0} m up with very high dependency patients - Intensive Care N3 - and one escape lift serving it, a lift too small for a bed - 2000 by 1400 - Health Technical Memorandum 05-02 (3.49, 3.50, Figure 9) asks two escape lifts at least, remote from each other, each car 1800 wide and 2700 deep to take a patient's bed with its equipment and attendants",
            Assert.Single(Said(small, StreetRules)));

        // Lift 2 beside Lift 1, at 10 m - N3 now, the unit N4: both in the west part.
        var (together, _, _) = Upper(lift2: 10000);
        Assert.Equal($"Intensive Care N4: the {upper.Name} has very high dependency patients - Intensive Care N4 - and its 2 escape lifts open into one sub-compartment - Health Technical Memorandum 05-02 (3.49) asks escape lifts remote from each other, so a fire leaves one always available: put their landings in separate sub-compartments",
            Assert.Single(Said(together, StreetRules)));

        // A day room off the west part, with Stair 1's and Lift 1's doors: 3.38a.
        var (shared, _, _) = Upper(extra: (8000, 17000, "Day Room", Compartment));
        Assert.Equal($"Hospital Street HS1: its sub-compartment of the hospital street on the {upper.Name} has the entrances of Day Room N3 and of a stair - Health Technical Memorandum 05-02 (3.38a) asks a department's entrance from a hospital street in another of its sub-compartments than a stair's or a lift's, so smoke from a department does not reach the way down",
            Assert.Single(Said(shared, StreetRules)));

        // Stair 2 not entered from the street: one stair; it said not in the street; the walk one way from the east end to Stair 1, about 51 m.
        var (oneStair, _, _) = Upper(stair2Door: false);
        var said = Said(oneStair, StreetRules);
        Assert.Contains($"Hospital Street HS1: the hospital street on the {upper.Name} has one stair - Health Technical Memorandum 05-02 (3.37e, 3.40, Figure 8) asks a hospital street above the ground access to two stairways at least, each in a separate sub-compartment of it", said);
        Assert.Contains($"Stair 2 N6: it is a stair on the {upper.Name}, not entered from the hospital street - Health Technical Memorandum 05-02 (3.45) asks a hospital's stairs, where it has hospital streets, in the hospital street", said);
        Assert.Contains(said, text => System.Text.RegularExpressions.Regex.IsMatch(text, @"^Hospital Street HS1: the hospital street on the .+ has 5[01]\.\d m of escape one way - Health Technical Memorandum 05-02 \(3\.37e ii, Figure 8\) asks a hospital street above the ground 15 m at most in a single direction of escape$"));

        // The unit undivided - the wall between its rooms a compartment wall again: two compartments, each one sub-compartment.
        var (undivided, _, dividers) = Upper();
        undivided.Remove(undivided.All<Door>().First(door => door.HostWallId == dividers[27000].Id));
        dividers[27000].TypeId = undivided.TypesOf<WallType>().First(each => each.Name == Compartment).Id;
        Assert.Contains($"Intensive Care N3: its intensive care department on the {upper.Name} - Intensive Care N3 - is one sub-compartment - Health Technical Memorandum 05-02 (3.66) asks a department providing intensive care divided into two sub-compartments at least, its nursing area apart from its utility area", Said(undivided, StreetRules));
    }

    [Fact]
    public void StairsLiftsAndIntensiveCareAreEnteredThroughProtectedLobbies()
    {
        // A storey 20 m by 10 m: a corridor west of a compartment wall at 10 m, intensive care east of it, an FD60S between.
        var document = Hospital();
        var level = document.Levels[0].Id;
        foreach (var (x0, y0, x1, y1) in new[] { (0.0, 0.0, 20000.0, 0.0), (20000.0, 0.0, 20000.0, 10000.0), (20000.0, 10000.0, 0.0, 10000.0), (0.0, 10000.0, 0.0, 0.0) })
            Wall(document, level, x0, y0, x1, y1, Brick);
        var exterior = document.TypesOf<DoorType>().First(each => each.Function == DoorFunction.Exterior).Name;
        Door(document, document.Walls.First(), 5000, exterior);
        Door(document, Wall(document, level, 10000, 0, 10000, 10000, Compartment), 5000, Fd60);
        Room(document, level, 5000, 5000, "Corridor", "C1");
        Room(document, level, 15000, 5000, "Intensive Care", "ICU1");
        Assert.Equal("it opens into the intensive care department's compartment from the Corridor with no protected lobby.", Assert.Single(DoorsSaid(document)));

        // A lobby 2 m by 3 m inside the compartment wall, an FD30S into the unit: nothing said of the door.
        Wall(document, level, 10000, 3500, 12000, 3500, Partition);
        Door(document, Wall(document, level, 12000, 3500, 12000, 6500, Partition), 1500, Fd30);
        Wall(document, level, 12000, 6500, 10000, 6500, Partition);
        Room(document, level, 11000, 5000, "Lobby", "L1");
        Assert.Empty(DoorsSaid(document));

        // A stair enclosure off the corridor, its door straight from it: 5.34.
        var stair = Wall(document, level, 0, 7000, 4000, 7000, Compartment);
        Wall(document, level, 4000, 7000, 4000, 10000, Compartment);
        Door(document, stair, 2000, Fd60);
        Room(document, level, 2000, 8500, "Stair 1", "S1");
        Assert.Equal("it opens from the Corridor into the Stair 1 with no protected lobby between.", Assert.Single(DoorsSaid(document)));

        // In a hospital street, no lobby is wanted (5.34, Figure 15): the corridor renamed one.
        document.All<Room>().First(room => room.Name == "Corridor").Name = "Hospital Street";
        Assert.Empty(DoorsSaid(document));
    }

    [Fact]
    public void AHospitalsLiningsAreClassBExceptInARoomOf4SquareMetresOrLess()
    {
        // A ward 4 m square in plastered brick on block, 13.5 m² inside: B-s3, d2 asked by Table 4, met by cement plaster, A1.
        var document = Hospital();
        var level = document.Levels[0].Id;
        var walls = new List<Wall>();
        var corners = new[] { new Point2D(0, 0), new Point2D(0, 4000), new Point2D(4000, 4000), new Point2D(4000, 0) };
        for (var i = 0; i < 4; i++) walls.Add(Wall(document, level, corners[i].X, corners[i].Y, corners[(i + 1) % 4].X, corners[(i + 1) % 4].Y, Brick));
        var ward = Room(document, level, 2000, 2000, "Ward", "1");
        Assert.Equal("Linings: B-s3, d2 asked of a room, met - walls of Cement Plaster A1", Combustibility.LiningVerdict(document, ward));

        // One wall lined in softwood, D-s2, d0: below B, and Firecode allows no part lower - Volume 2's 6.4 would have let 6.7 m² of C pass.
        var copy = (WallType)document.TypesOf<WallType>().First(each => each.Name == Brick).Duplicate($"{Brick} - softwood in");
        copy.Structure.Layers[^1].MaterialId = document.Materials.First(each => each.Name == "Timber, Softwood").Id;
        document.AddType(copy);
        walls[0].TypeId = copy.Id;
        Assert.Equal("Linings: the Timber, Softwood on its walls is D-s2, d0 - Health Technical Memorandum 05-02 (Table 4, 4.3) asks B-s3, d2 of a room's walls and ceiling in a hospital, no part of them lower", Combustibility.LiningVerdict(document, ward));

        // A store 2 m square, 2.8 m² inside: C-s3, d2.
        var small = Hospital();
        var corners2 = new[] { new Point2D(0, 0), new Point2D(0, 2000), new Point2D(2000, 2000), new Point2D(2000, 0) };
        for (var i = 0; i < 4; i++) Wall(small, small.Levels[0].Id, corners2[i].X, corners2[i].Y, corners2[(i + 1) % 4].X, corners2[(i + 1) % 4].Y, Brick);
        var store = Room(small, small.Levels[0].Id, 1000, 1000, "Linen Store", "2");
        Assert.Equal("Linings: C-s3, d2 asked of a room of 4 m² or less, met - walls of Cement Plaster A1", Combustibility.LiningVerdict(small, store));
    }

    [Fact]
    public void AHealthCentresMinorProcedureRoomAboveTheGroundHasAPlaceOfRelativeSafety()
    {
        // A health centre's upper storey, 20 m by 8 m: a corridor 2 m wide along its south, a treatment room and a waiting area off it - one
        // sub-compartment, no stair: the treatment room has nowhere to go first.
        BimDocument Centre(bool divided, int storey)
        {
            var document = BimDocument.CreateDefault();
            document.ProjectInformation.BuildingType = "Health centre";
            var level = document.Levels[storey].Id;
            foreach (var (x0, y0, x1, y1) in new[] { (0.0, 0.0, 20000.0, 0.0), (20000.0, 0.0, 20000.0, 8000.0), (20000.0, 8000.0, 0.0, 8000.0), (0.0, 8000.0, 0.0, 0.0) })
                Wall(document, level, x0, y0, x1, y1, Brick);
            var corridor = Wall(document, level, 0, 2000, 20000, 2000, Partition);
            Door(document, corridor, 5000, "Single - 900 x 2100");
            Door(document, corridor, 15000, "Single - 900 x 2100");
            Wall(document, level, 10000, 2000, 10000, 8000, Partition);
            Room(document, level, 5000, 5000, "Treatment Room", "1");
            Room(document, level, 15000, 5000, "Waiting Area", "2");
            Room(document, level, 5000, 1000, "Corridor", "C1");
            if (divided)
            {
                Door(document, Wall(document, level, 10000, 0, 10000, 2000, Partition), 1000, Fd30);
                Room(document, level, 15000, 1000, "Corridor", "C2");
            }

            return document;
        }

        var upper = Centre(false, 1);
        var level = upper.Levels[1];
        Assert.Equal($"Treatment Room 1: it is a room for minor procedures on the {level.Name}, {level.Elevation / 1000:0.0} m up, its patients perhaps under a local anaesthetic and needing help to escape, with no other sub-compartment to go into from its own nor a stair enclosed in 30 minutes - Health Technical Memorandum 05-02 (2.34, 2.35) asks a health centre's minor procedure rooms an escape first to a place of relative safety - a separate sub-compartment of 30 minutes, or a refuge in a stair enclosed in 30 minutes, large enough for the patients having or recovering from procedures - or straight out at the ground",
            Assert.Single(Hospitals.Problems(upper).Select(problem => $"{problem.Room.Name} {problem.Room.Number}: {problem.Said}")));

        // The corridor divided by a wall of 30 minutes with an FD30S: the treatment room's part has another to go into.
        Assert.Empty(Hospitals.Problems(Centre(true, 1)));

        // At the ground its way is straight out.
        Assert.Empty(Hospitals.Problems(Centre(false, 0)));
    }
}
