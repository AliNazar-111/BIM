using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// The way into a block of flats by Approved Document M Volume 1 (round 163): the principal communal entrance (1.9, 2.14, 3.14), the other
/// communal doors along the approach route (2.15, 3.15), the flats' own entrances off the common parts (1.14, 2.20, 3.22), the lifts (1.11,
/// 2.16, 3.16), and a flat upstairs reached step-free (2.6).
/// </summary>
[Collection("Wpf")]
public class EntrancesTests
{
    private const string Brick = "Exterior - Brick on Block 330mm";

    private sealed record Built(BimDocument Document, Door Entrance, Door Inner, Door FlatOne, Door FlatTwo, Door Plant, Room Lobby, Room FlatOneRoom, Door? Upstairs);

    private static Wall Wall(BimDocument document, Guid level, Point2D from, Point2D to, string type = "Interior - Partition 125mm")
    {
        var wall = new Wall { Start = from, End = to, TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = level, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type = "Single - 900 x 2100")
    {
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id, LevelId = wall.LevelId, DistanceAlongWall = along };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, Guid level, string name, double x, double y, string dwelling = "")
    {
        var room = new Room { LevelId = level, Location = new Point2D(x, y), Name = name, Dwelling = dwelling };
        document.Add(room);
        return room;
    }

    /// <summary>
    /// A block 12 m by 8 m. On the ground floor: an entrance lobby in the middle of the south side, so wide, entered through the outside wall at
    /// x 6 m and opening at its back into a corridor running the block's length, y 3 to 5 m; a plant room west of the lobby, a bin store east;
    /// two flats north of the corridor, entered from it at x 3 m and 9 m. With a storey over it, the same corridor there and a third flat entered
    /// from it at x 3 m.
    /// </summary>
    private static Built Block(ClearanceStandard standard, double lobbyWide = 3000, bool upstairs = false)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Block of flats";
        document.ProjectInformation.ClearanceStandard = standard;
        Door? upper = null;
        Door entrance = null!, inner = null!, one = null!, two = null!, plant = null!;
        Room lobby = null!, flat = null!;
        foreach (var level in upstairs ? document.Levels.Take(2) : document.Levels.Take(1))
        {
            var ground = level == document.Levels[0];
            var corners = new[] { new Point2D(0, 0), new Point2D(12000, 0), new Point2D(12000, 8000), new Point2D(0, 8000) };
            var outside = Enumerable.Range(0, 4).Select(i => Wall(document, level.Id, corners[i], corners[(i + 1) % 4], Brick)).ToList();
            var south = Wall(document, level.Id, new Point2D(0, 3000), new Point2D(12000, 3000));
            var north = Wall(document, level.Id, new Point2D(0, 5000), new Point2D(12000, 5000));
            Wall(document, level.Id, new Point2D(6000, 5000), new Point2D(6000, 8000));
            Room(document, level.Id, "Corridor", 1500, 4000);
            if (ground)
            {
                Wall(document, level.Id, new Point2D(6000 - lobbyWide / 2, 0), new Point2D(6000 - lobbyWide / 2, 3000));
                Wall(document, level.Id, new Point2D(6000 + lobbyWide / 2, 0), new Point2D(6000 + lobbyWide / 2, 3000));
                entrance = Door(document, outside[0], 6000);
                inner = Door(document, south, 6000);
                plant = Door(document, south, 1500);
                one = Door(document, north, 3000);
                two = Door(document, north, 9000);
                lobby = Room(document, level.Id, "Entrance Lobby", 6000, 1500);
                Room(document, level.Id, "Plant Room", 1000, 1500);
                Room(document, level.Id, "Bin Store", 11000, 1500);
                flat = Room(document, level.Id, "Living Room", 3000, 6500, "Flat 1");
                Room(document, level.Id, "Living Room", 9000, 6500, "Flat 2");
            }
            else
            {
                upper = Door(document, north, 3000);
                Room(document, level.Id, "Store", 6000, 1500);
                Room(document, level.Id, "Living Room", 3000, 6500, "Flat 3");
                Room(document, level.Id, "Living Room", 9000, 6500, "Flat 4");
            }
        }

        return new Built(document, entrance, inner, one, two, plant, lobby, flat, upper);
    }

    private static IReadOnlyList<(string Said, string Rule)> Said(Built built, Door door) =>
        Entrances.DoorProblems(built.Document, door, built.Document.FindType<DoorType>(door.TypeId)!, built.Document.ProjectInformation.ClearanceStandard);

    private static void Retype(BimDocument document, Door door, string type) => door.TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id;

    [Fact]
    public void TheWayIntoABlockIsFound()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        Assert.True(Entrances.Block(document));
        Assert.Equal(built.Entrance, Entrances.CommunalEntrance(document));
        Assert.Equal(Entrances.Role.CommunalEntrance, Entrances.RoleOf(document, built.Entrance));
        Assert.Equal(Entrances.Role.CommunalDoor, Entrances.RoleOf(document, built.Inner));
        Assert.Equal(Entrances.Role.PrivateEntrance, Entrances.RoleOf(document, built.FlatOne));
        Assert.Equal(Entrances.Role.PrivateEntrance, Entrances.RoleOf(document, built.FlatTwo));

        // A plant room's door is no way in; nor is anything in a house but its front door.
        Assert.Equal(Entrances.Role.None, Entrances.RoleOf(document, built.Plant));
        var (house, _) = StairTests.House();
        Assert.False(Entrances.Block(house));
    }

    [Fact]
    public void TheCommunalEntranceCommunalDoorsAndAFlatsDoorAreWideEnough()
    {
        // 900 doors, 760 clear: under M4(2) 850 asked through each - by 2.14 at the communal entrance, 2.15 further in, 2.20 at a flat's door.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var clear = Doors.ClearWidth(built.Document.FindType<DoorType>(built.Entrance.TypeId)!);
        Assert.Equal(760, clear, 0);
        Assert.Contains(Said(built, built.Entrance), problem => problem.Rule.Contains("M4(2) 2.14d, e") && problem.Said.Contains($"{clear:0} clear"));
        Assert.Contains(Said(built, built.Inner), problem => problem.Rule.Contains("M4(2) 2.15, 2.14d, e"));
        Assert.Contains(Said(built, built.FlatOne), problem => problem.Rule.Contains("M4(2) 2.20d, e"));
        Assert.Empty(Said(built, built.Plant));

        // Said once in the door's Regulations - not again as any external door's 850 (2.21).
        var said = Doors.Problems(built.Document, built.Entrance, ClearanceStandard.ApprovedDocumentM);
        Assert.Single(said, problem => problem.Said.Contains(" clear"));

        // 1000 doors give 850: nothing said of their widths.
        foreach (var door in new[] { built.Entrance, built.Inner, built.FlatOne }) Retype(built.Document, door, "Single - 1000 x 2100");
        Assert.DoesNotContain(Said(built, built.Entrance), problem => problem.Said.Contains(" clear"));
        Assert.DoesNotContain(Said(built, built.FlatOne), problem => problem.Said.Contains(" clear"));

        // Under M4(1): 775 at the communal entrance (1.9a) and a flat's door (1.14a); nothing of the doors between.
        var visitable = Block(ClearanceStandard.ApprovedDocumentM1);
        Assert.Contains(Said(visitable, visitable.Entrance), problem => problem.Rule.Contains("M4(1) 1.9a") && problem.Said.Contains("760 clear"));
        Assert.Contains(Said(visitable, visitable.FlatOne), problem => problem.Rule.Contains("M4(1) 1.14a"));
        Assert.Empty(Said(visitable, visitable.Inner));
        foreach (var door in new[] { visitable.Entrance, visitable.FlatOne }) Retype(visitable.Document, door, "Single - 1000 x 2100");
        Assert.Empty(Said(visitable, visitable.Entrance));
        Assert.Empty(Said(visitable, visitable.FlatOne));
    }

    [Fact]
    public void TheCommunalEntranceIsLitByALightSwitchedOnByItself()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        bool Unlit() => Said(built, built.Entrance).Any(problem => problem.Said.Contains("switched on by itself") && problem.Rule.Contains("2.14c"));
        Assert.True(Unlit());
        Assert.DoesNotContain(Said(built, built.Inner), problem => problem.Said.Contains("switched on by itself"));
        Assert.DoesNotContain(Said(built, built.FlatOne), problem => problem.Said.Contains("switched on by itself"));

        // A plain wall light beside it does not do; the library's dusk to dawn one does.
        var plain = document.TypesOf<ComponentType>().First(type => type.Name == "Wall Light");
        var light = new Component { TypeId = plain.Id, TypeKind = plain.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(6800, -200), Rotation = 180, Elevation = 1700 };
        document.Add(light);
        Assert.True(Unlit());
        var outdoor = document.TypesOf<ComponentType>().First(type => type.Name == "Wall Light - Outdoor, Dusk to Dawn");
        Assert.True(outdoor.AutoSwitched);
        light.TypeId = outdoor.Id;
        Assert.False(Unlit());

        // Inside the lobby, it is no light at the entrance.
        light.Location = new Point2D(6800, 400);
        Assert.True(Unlit());
    }

    [Fact]
    public void TheWidthANibMakesIsKeptBeyondAFlatsDoor()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var door = built.FlatOne;
        Retype(document, door, "Single - 1000 x 2100");
        var type = document.FindType<DoorType>(door.TypeId)!;
        Assert.Equal(built.FlatOneRoom, Doors.RoomsBeside(document, door).Swing);

        // A wall standing into the flat 150 past the door's leading edge, from 600 north of the corridor wall: the nib is there at the door's face,
        // but kept only to it - 2.20f asks 1200.
        var (from, to) = door.GetSpan(type);
        var latch = door.FlipHand ? from - 150 : to + 150;
        var nib = Wall(document, document.Levels[0].Id, new Point2D(latch, 5600), new Point2D(latch, 8000));
        Assert.Null(Doors.Nib(document, door, type) is { } near && near < 300 ? near : null);
        var kept = Doors.NibKept(document, door, type, 300, 1200);
        Assert.NotNull(kept);
        Assert.InRange(kept!.Value, 600 - 62.5 - 50, 600 - 62.5);
        Assert.Contains(Said(built, door), problem => problem.Said.Contains("runs") && problem.Said.Contains("before a wall") && problem.Rule.Contains("M4(2) 2.20f") && problem.Rule.Contains("1200"));

        // Starting 1400 north of it, the width is kept 1200: nothing said. A wheelchair user's asks 1800 (3.22e).
        nib.Start = new Point2D(latch, 6400);
        Assert.DoesNotContain(Said(built, door), problem => problem.Said.Contains("before a wall"));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM3;
        Assert.Contains(Said(built, door), problem => problem.Said.Contains("leading edge runs") && problem.Rule.Contains("M4(3) 3.22e") && problem.Rule.Contains("1800"));
    }

    [Fact]
    public void ALobbysDoorsAreApartAndSoAreTheirSwings()
    {
        // The lobby 2772 deep inside: the doors 2772 apart, the entrance's swing well clear of the inner door, which opens into the corridor.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        Assert.Equal(built.Lobby, Doors.RoomsBeside(document, built.Entrance).Swing);
        Assert.DoesNotContain(Said(built, built.Entrance), problem => problem.Rule.Contains("lobby or porch"));

        // Turned to open into the lobby, the two swings come within 1500 of each other.
        built.Inner.FlipFacing = !built.Inner.FlipFacing;
        Assert.Equal(built.Lobby, Doors.RoomsBeside(document, built.Inner).Swing);
        Assert.Contains(Said(built, built.Entrance), problem => problem.Said.Contains("between its swing") && problem.Rule.Contains("M4(2) 2.14i"));
    }

    [Fact]
    public void AWheelchairUsersCommunalEntranceHasRoomToTurnInside()
    {
        var wide = Block(ClearanceStandard.ApprovedDocumentM3);
        Assert.DoesNotContain(Said(wide, wide.Entrance), problem => problem.Rule.Contains("3.14d"));
        var narrow = Block(ClearanceStandard.ApprovedDocumentM3, lobbyWide: 1400);
        Assert.Contains(Said(narrow, narrow.Entrance), problem => problem.Said.Contains("1500 turning circle") && problem.Rule.Contains("M4(3) 3.14d"));

        // And a 200 nib beside its following edge (3.14h); under M4(2), none asked.
        var wheel = Block(ClearanceStandard.ApprovedDocumentM3);
        Assert.DoesNotContain(Said(wheel, wheel.Entrance), problem => problem.Said.Contains("following edge is"));
        var adaptable = Block(ClearanceStandard.ApprovedDocumentM);
        Assert.DoesNotContain(Said(adaptable, adaptable.Entrance), problem => problem.Rule.Contains("following edge"));
    }

    [Fact]
    public void ARevealOver200IsSaid()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var type = document.FindType<DoorType>(built.Entrance.TypeId)!;
        var brick = document.GetWallType(document.Find<Wall>(built.Entrance.HostWallId)!)!.Structure.TotalWidth;
        Assert.Equal((brick - (type.Thickness > 0 ? type.Thickness : 100)) / 2, Doors.Reveal(document, built.Entrance, type)!.Value, 3);
        Assert.DoesNotContain(Said(built, built.Entrance), problem => problem.Rule.Contains("2.14g"));

        // In a wall so thick that the reveal is over 200.
        var thick = document.TypesOf<WallType>().OrderByDescending(each => each.Structure.TotalWidth).First();
        Assert.True((thick.Structure.TotalWidth - (type.Thickness > 0 ? type.Thickness : 100)) / 2 > 200);
        document.Find<Wall>(built.Entrance.HostWallId)!.TypeId = thick.Id;
        Assert.Contains(Said(built, built.Entrance), problem => problem.Said.Contains("reveal") && problem.Rule.Contains("M4(2) 2.14g"));
    }

    private static Component Lift(BimDocument document, ComponentType type)
    {
        var lift = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(10000, 3000 - 62.5 - type.Depth / 2 - 100) };
        document.Add(lift);
        return lift;
    }

    [Fact]
    public void AFlatsLiftIsSizedByVolume1()
    {
        // The bin store taken for the lift's shaft, its landing door in the corridor wall by the car.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var corridor = document.Walls.Single(wall => wall.LevelId == document.Levels[0].Id && wall.Start == new Point2D(0, 3000));
        Door(document, corridor, 10000, "Lift Landing Door - Sliding 900 x 2100");
        var eight = document.TypesOf<ComponentType>().First(type => type.Name == "Passenger Lift - 8 Person, Car 1100 x 1400");
        var lift = Lift(document, eight);
        IReadOnlyList<PlacementProblem> Said() => Lifts.Problems(document, lift, document.ProjectInformation.ClearanceStandard);
        Assert.Single(Lifts.Of(document)[0].Landings);
        Assert.Empty(Said());

        // A car 1000 by 1250: short of 2.16's 1100 by 1400, enough for M4(1)'s 900 by 1250.
        var small = eight.Duplicate("Small Lift");
        small.Width = 1000;
        small.Depth = 1250;
        document.AddType(small);
        lift.TypeId = small.Id;
        Assert.Contains(Said(), problem => problem.Said.Contains("its car is 1000 wide and 1250 deep") && problem.Rule.Contains("M4(2) 2.16b, c"));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM1;
        Assert.DoesNotContain(Said(), problem => problem.Said.Contains("its car"));
        small.Width = 850;
        Assert.Contains(Said(), problem => problem.Rule.Contains("M4(1) 1.11d"));

        // The landing in front of its door: 1500 square, clear (2.16a) - a table standing in the corridor there is in it.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        lift.TypeId = eight.Id;
        var table = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Table);
        document.Add(new Component { TypeId = table.Id, TypeKind = table.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(10000, 4300) });
        Assert.Contains(Said(), problem => problem.Said.Contains("the 1500 x 1500 in front of its landing door") && problem.Rule.Contains("M4(2) 2.16a"));
    }

    [Fact]
    public void AFlatUpstairsIsReachedByALiftUnderM42()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM, upstairs: true);
        var document = built.Document;
        Assert.Equal(Entrances.Role.PrivateEntrance, Entrances.RoleOf(document, built.Upstairs!));
        var said = Entrances.Problems(document);
        Assert.Contains(said, problem => problem.Element == built.Upstairs && problem.Said.Contains($"Flat 3's entrance is on the {document.Levels[1].Name}, where no lift stops") && problem.Said.Contains("M4(2) 2.6"));

        // A lift with a landing door on both storeys: step-free.
        foreach (var level in document.Levels.Take(2))
            Door(document, document.Walls.Single(wall => wall.LevelId == level.Id && wall.Start == new Point2D(0, 3000)), 10000, "Lift Landing Door - Sliding 900 x 2100");
        Lift(document, document.TypesOf<ComponentType>().First(type => type.Name == "Passenger Lift - 8 Person, Car 1100 x 1400"));
        Assert.Empty(Entrances.Problems(document));

        // Under M4(1) a stair would do (1.10).
        var visitable = Block(ClearanceStandard.ApprovedDocumentM1, upstairs: true);
        Assert.Empty(Entrances.Problems(visitable.Document));
    }

    /// <summary>The ground floor corridor's room, and its north wall moved so that the corridor is so wide between its walls.</summary>
    private static Room Corridor(Built built, double clear = 0)
    {
        var document = built.Document;
        if (clear > 0)
        {
            var north = document.Walls.Single(wall => wall.LevelId == document.Levels[0].Id && wall.Start.X == 0 && wall.End.X == 12000 && wall.Start.Y > 3000 && wall.Start.Y < 8000);
            north.Start = new Point2D(0, 3062.5 + clear + 62.5);
            north.End = new Point2D(12000, 3062.5 + clear + 62.5);
        }

        var corridor = document.All<Room>().Single(room => room.LevelId == document.Levels[0].Id && room.Name == "Corridor");
        if (clear > 0) corridor.Location = new Point2D(1500, 3062.5 + clear / 2);
        return corridor;
    }

    [Fact]
    public void ABlocksCorridorIsTheApproachRoute()
    {
        // 1875 between its walls - read to a 25 cell, no narrower and a cell wider at most: the communal parts of the approach route, said as
        // such; nothing short.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var said = Visitable.HallVerdict(built.Document, Corridor(built));
        Assert.Matches(@"^Approach route: (1880|1890|1900) clear at its narrowest", said);
        Assert.DoesNotContain("asks", said);

        // 1075: short of 2.9c's 1200 - not a home's hall's 900 (2.22a).
        said = Visitable.HallVerdict(built.Document, Corridor(built, 1075));
        Assert.Contains("M4(2) 2.9c) asks the communal parts of the approach route 1200 clear", said);
        Assert.DoesNotContain("2.22", said);

        // Under M4(1), 900 (1.6c): 1075 is enough, 775 is not.
        built.Document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM1;
        Assert.DoesNotContain("asks", Visitable.HallVerdict(built.Document, Corridor(built)));
        Assert.Contains("M4(1) 1.6c", Visitable.HallVerdict(built.Document, Corridor(built, 775)));
    }

    [Fact]
    public void AWheelchairUsersCorridorHasPlacesToTurn()
    {
        // 1875 wide, a place 1500 across all along it: nothing said of 3.9d.
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        Assert.DoesNotContain("3.9d", Visitable.HallVerdict(built.Document, Corridor(built)));

        // 1300 wide: 1200 met (3.9b), but its ends 6 m from the lobby, the only place 1500 across.
        var said = Visitable.HallVerdict(built.Document, Corridor(built, 1300));
        Assert.DoesNotContain("3.9b", said);
        Assert.Contains("M4(3) 3.9d) asks a level space 1500 square to pass or turn", said);
        Assert.Contains("m from one", said);
    }

    [Fact]
    public void EachFlatHasItsOwnWcOnItsEntranceStorey()
    {
        // Under M4(1) each flat is a home of its own, entered by its door off the corridor: neither has a WC.
        var built = Block(ClearanceStandard.ApprovedDocumentM1);
        var document = built.Document;
        Assert.Equal(new[] { "Flat 1", "Flat 2" }, Visitable.Homes(document).Select(home => home.Name));
        Assert.Equal(built.FlatOne, Visitable.Homes(document)[0].Entrance);
        var said = Visitable.Problems(document);
        Assert.Contains(said, problem => problem.Element == built.FlatOne && problem.Said.StartsWith("Flat 1: no room on") && problem.Said.Contains("M4(1) 1.17a"));
        Assert.Contains(said, problem => problem.Element == built.FlatTwo && problem.Said.StartsWith("Flat 2: no room on"));

        // A WC in Flat 1, its door from the living room opening into it: Flat 1 has its WC; its door is asked to open outwards (1.17d).
        var level = document.Levels[0].Id;
        var partition = Wall(document, level, new Point2D(1500, 5000), new Point2D(1500, 8000));
        var wcRoom = Room(document, level, "WC", 700, 7000, "Flat 1");
        var wc = document.TypesOf<ComponentType>().First(type => Bathrooms.IsWc(type));
        document.Add(new Component { TypeId = wc.Id, TypeKind = wc.Kind, LevelId = level, Location = new Point2D(700, 7400) });
        var door = Door(document, partition, 1500);
        if (Doors.RoomsBeside(document, door).Swing != wcRoom) door.FlipFacing = !door.FlipFacing;
        Assert.Equal(wcRoom, Doors.RoomsBeside(document, door).Swing);
        Assert.DoesNotContain(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 1"));
        Assert.Contains(Visitable.DoorProblems(document, door, document.FindType<DoorType>(door.TypeId)!, ClearanceStandard.ApprovedDocumentM1),
            problem => problem.Rule.Contains("M4(1) 1.17d"));
        door.FlipFacing = !door.FlipFacing;
        Assert.DoesNotContain(Visitable.DoorProblems(document, door, document.FindType<DoorType>(door.TypeId)!, ClearanceStandard.ApprovedDocumentM1),
            problem => problem.Rule.Contains("1.17d"));
    }

    [Fact]
    public void EachWheelchairUsersFlatHasItsStorage()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        Assert.Contains(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 1: no wheelchair storage") && problem.Said.Contains("3.25a"));
        Assert.Contains(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 2: no wheelchair storage"));

        // Put down in Flat 1's living room: Flat 2 still wants its own.
        var store = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.WheelchairStorage);
        document.Add(new Component { TypeId = store.Id, TypeKind = store.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(1000, 7300), Rotation = 90 });
        Assert.DoesNotContain(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 1: no wheelchair storage"));
        Assert.Contains(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 2: no wheelchair storage"));
    }

    private static Component Bay(BimDocument document, string type, double x, double y)
    {
        var bayType = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var bay = new Component { TypeId = bayType.Id, TypeKind = bayType.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y) };
        document.Add(bay);
        return bay;
    }

    private static IReadOnlyList<PlacementProblem> Said(BimDocument document, Component bay) =>
        Outside.Problems(document, bay, document.ProjectInformation.ClearanceStandard);

    [Fact]
    public void ABlocksBayNearestItsEntranceHasRoomBesideIt()
    {
        // A bay 5 m out from the communal entrance, another touching it to the east: clear to the west - met; not asked to widen to 3.3 m,
        // being a block's, not a house's own.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var near = Bay(document, "Parking Bay - 2400 x 4800", 6000, -5000);
        var footprint = ComponentModel.Footprint(document.FindType<ComponentType>(near.TypeId)!, ComponentModel.FrameOf(near, 0));
        Assert.Equal(2400, footprint.Max(point => point.X) - footprint.Min(point => point.X), 0);
        var east = Bay(document, "Parking Bay - 2400 x 4800", 8400, -5000);
        Assert.Empty(Said(document, near));
        Assert.DoesNotContain(Said(document, east), problem => problem.Rule.Contains("2.12"));

        // A third touching it to the west: the bay nearest the entrance has no 900 beside it.
        Bay(document, "Parking Bay - 2400 x 4800", 3600, -5000);
        Assert.Contains(Said(document, near), problem => problem.Rule.Contains("M4(2) 2.12b") && problem.Said.Contains("nearest the communal entrance"));
        Assert.DoesNotContain(Said(document, east), problem => problem.Rule.Contains("2.12b"));
    }

    [Fact]
    public void AWheelchairUsersCommunalBayHasRoomBothSides()
    {
        // Only standard bays: none a wheelchair user's - said on the first.
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var standard = Bay(document, "Parking Bay - 2400 x 4800", 9000, -5000);
        Assert.Contains(Said(document, standard), problem => problem.Rule.Contains("M4(3) 3.12a, b") && problem.Said.Contains("none of the 1 parking bay"));

        // A wheelchair user's bay, its own zone to the east, clear to the west: met.
        var wheel = Bay(document, "Parking Bay - Accessible 3600 x 6000", 4800, -6000);
        Assert.DoesNotContain(Said(document, standard), problem => problem.Rule.Contains("3.12a"));
        Assert.Empty(Said(document, wheel));

        // A standard bay against its west side: not 1200 clear there.
        var against = Bay(document, "Parking Bay - 2400 x 4800", 4800 - 1800 - 1200, -6000);
        Assert.Contains(Said(document, wheel), problem => problem.Rule.Contains("M4(3) 3.12b"));

        // Another wheelchair user's bay there instead, its own zone on that side: shared, met (3.12 Note).
        document.Remove(against);
        Bay(document, "Parking Bay - Accessible 3600 x 6000", 4800 - 3600, -6000);
        Assert.DoesNotContain(Said(document, wheel), problem => problem.Rule.Contains("3.12b"));
    }

    [Fact]
    public void AWheelchairUsersBayHas2200Over()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var wheel = Bay(document, "Parking Bay - Accessible 3600 x 6000", 4800, -6000);
        var carport = new Roof { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<RoofType>().First(type => type.Name == "Roof - Warm Flat 320mm").Id, HeightOffset = 1800 };
        carport.SetBoundary(new[] { new Point2D(2000, -9500), new Point2D(7500, -9500), new Point2D(7500, -2500), new Point2D(2000, -2500) });
        document.Add(carport);
        Assert.Contains(Said(document, wheel), problem => problem.Rule.Contains("M4(3) 3.12d") && problem.Said.Contains("is clear over it"));
        carport.HeightOffset = 2800;
        Assert.DoesNotContain(Said(document, wheel), problem => problem.Rule.Contains("3.12d"));
    }

    /// <summary>A fitting of the library's on the outside face of the block's south wall, at so far along it, its bottom so high.</summary>
    private static Component OnSouthFace(Built built, string type, double x, double bottom)
    {
        var document = built.Document;
        var wall = document.Find<Wall>(built.Entrance.HostWallId)!;
        var fitting = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component
        {
            TypeId = fitting.Id, TypeKind = fitting.Kind, LevelId = wall.LevelId, HostId = wall.Id, FlipFacing = true, Rotation = 180,
            Location = new Point2D(x, -document.GetWallType(wall)!.Structure.TotalWidth / 2 - fitting.Depth / 2), Elevation = bottom
        };
        document.Add(piece);
        return piece;
    }

    [Fact]
    public void ADoorEntryPanelAtTheCommunalEntranceIsWithinReach()
    {
        // A panel 700 from the entrance's middle, its middle 950 up: met.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var panel = OnSouthFace(built, "Door Entry Panel - Audio and Video", 6700, 810);
        IReadOnlyList<PlacementProblem> Said() => Services.Problems(document, panel, document.ProjectInformation.ClearanceStandard);
        Assert.Empty(Said());

        // Its middle 1240 up: too high (2.14k).
        panel.Elevation = 1100;
        Assert.Contains(Said(), problem => problem.Said.Contains("its middle is 1240 above the ground") && problem.Rule.Contains("M4(2) 2.14k"));

        // Back at 950, beside a porch's side wall standing out from the face 300 further along: too near a projecting corner.
        panel.Elevation = 810;
        var porch = Wall(document, document.Levels[0].Id, new Point2D(7300, 0), new Point2D(7300, -1200));
        panel.Location = new Point2D(7000, panel.Location.Y);
        Assert.Contains(Said(), problem => problem.Said.Contains("from a corner") && problem.Rule.Contains("300"));

        // Under M4(1), and far from any entrance, nothing is asked of it.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM1;
        Assert.Empty(Said());
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        document.Remove(porch);
        panel.Location = new Point2D(10500, panel.Location.Y);
        panel.Elevation = 1500;
        Assert.Empty(Said());
    }

    [Fact]
    public void AWheelchairUsersFrontDoorHasASpurForADoorOpener()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var door = built.FlatOne;
        var type = document.FindType<DoorType>(door.TypeId)!;
        bool Unspurred() => Said(built, door).Any(problem => problem.Rule.Contains("M4(3) 3.22l"));
        Assert.True(Unspurred());

        // A fused spur over its latch side does not do; over its hinge side, does.
        var wall = document.Find<Wall>(door.HostWallId)!;
        var structure = document.GetWallType(wall)!.Structure;
        var (from, to) = door.GetSpan(type);
        var (hinge, latch) = door.FlipHand ? (to, from) : (from, to);
        var spurType = document.TypesOf<ComponentType>().First(each => each.Name == "Fused Spur - Switched 13 A, Door Opener");
        Assert.Equal(ComponentForm.FusedSpur, spurType.Form);
        var spur = new Component { TypeId = spurType.Id, TypeKind = spurType.Kind, LevelId = wall.LevelId, HostId = wall.Id, Location = wall.PointAt(structure, latch + 150, 80), Elevation = 2150 };
        document.Add(spur);
        Assert.True(Unspurred());
        spur.Location = wall.PointAt(structure, hinge - 150, 80);
        Assert.False(Unspurred());

        // Under M4(2), none is asked.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        document.Remove(spur);
        Assert.DoesNotContain(Said(built, door), problem => problem.Rule.Contains("3.22l"));
    }

    [Fact]
    public void AnEntryPhoneInsideAFlatIsWhereSwitchesGo()
    {
        // In Flat 1, on its corridor wall: 950 up, met; 1400 up, over M4(2)'s 1200 (2.30b) - a wheelchair user's 1000 too (3.44b).
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var wall = document.Find<Wall>(built.FlatOne.HostWallId)!;
        var handsetType = document.TypesOf<ComponentType>().First(each => each.Name == "Door Entry Handset - Video");
        var handset = new Component { TypeId = handsetType.Id, TypeKind = handsetType.Kind, LevelId = wall.LevelId, HostId = wall.Id, Location = new Point2D(1500, 5062.5 + 15), Elevation = 850 };
        document.Add(handset);
        IReadOnlyList<PlacementProblem> Said() => Services.Problems(document, handset, document.ProjectInformation.ClearanceStandard);
        Assert.DoesNotContain(Said(), problem => problem.Said.Contains("its middle"));
        handset.Elevation = 1300;
        Assert.Contains(Said(), problem => problem.Said.Contains("its middle") && problem.Rule.Contains("M4(2) 2.30b"));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM3;
        Assert.Contains(Said(), problem => problem.Rule.Contains("M4(3) 3.44b"));
    }

    /// <summary>Flat 1 split into a bathroom along its west end, a living room by its door and a bedroom behind; the rooms, by name.</summary>
    private static (Room Bathroom, Room Living, Room Bedroom) Rooms(Built built)
    {
        var document = built.Document;
        var level = document.Levels[0].Id;
        Wall(document, level, new Point2D(1500, 5000), new Point2D(1500, 8000));
        Wall(document, level, new Point2D(1500, 6500), new Point2D(6000, 6500));
        built.FlatOneRoom.Location = new Point2D(3500, 5800);
        return (Room(document, level, "Bathroom", 750, 6500, "Flat 1"), built.FlatOneRoom, Room(document, level, "Bedroom", 3500, 7300, "Flat 1"));
    }

    private static Component Fit(BimDocument document, string type, Point2D at, Guid? level = null)
    {
        var fitting = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = fitting.Id, TypeKind = fitting.Kind, LevelId = level ?? document.Levels[0].Id, Location = at };
        document.Add(piece);
        return piece;
    }

    [Fact]
    public void AFlatsBathroomIsOnItsPrincipalBedroomsStorey()
    {
        // No double bed: no principal bedroom to tell the storey by - nothing said. A double bed: a bathroom with a WC, basin and bath asked (2.29a).
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var (bathroom, _, bedroom) = Rooms(built);
        bool Wanting(string paragraph) => Visitable.Problems(document).Any(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains(paragraph));
        Assert.False(Wanting("2.29a"));
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(3500, 7300));
        var home = Visitable.Homes(document).Single(each => each.Name == "Flat 1");
        Assert.Equal(bedroom, Visitable.PrincipalBedroom(document, home));
        Assert.True(Wanting("M4(2) 2.29a"));
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, new Point2D(750, 7500));
        Fit(document, "Basin - Pedestal", new Point2D(750, 6800));
        Assert.True(Wanting("2.29a"));
        var bath = Fit(document, "Bath - 1700 x 700", new Point2D(750, 5900));
        Assert.False(Wanting("2.29a"));

        // A wheelchair user's of two bedspaces: an installed level access shower asked, not a tray or a bath (3.41a, b).
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM3;
        Assert.Equal(2, Visitable.Bedspaces(document, home));
        Assert.True(Wanting("M4(3) 3.41a, b"));
        document.Remove(bath);
        Fit(document, "Shower - Level Access 1200 x 1200", new Point2D(750, 5800));
        Assert.False(Wanting("3.41"));

        // Six bedspaces: wheelchair adaptable, a bath (3.42a); wheelchair accessible, a bath and the level access shower both (3.43c).
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(4800, 7300));
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(2300, 7300));
        Assert.Equal(6, Visitable.Bedspaces(document, home));
        Assert.False(document.ProjectInformation.WheelchairAccessible);
        Assert.True(Wanting("M4(3) 3.42a"));
        Assert.False(Wanting("3.43c"));
        document.ProjectInformation.WheelchairAccessible = true;
        Assert.True(Wanting("M4(3) 3.43c"));
        Fit(document, "Bath - 1700 x 700", new Point2D(750, 7000));
        Assert.False(Wanting("3.43c"));
    }

    [Fact]
    public void AWheelchairUsersLivingSpaceIsAsBigAsTable32Asks()
    {
        // Flat 1 a maisonette: its living room of 16 m² by its door, its bedroom upstairs with a double bed - two bedspaces: Table 3.2's 25 m²
        // asked of its living, dining and kitchen rooms. (A bed in a one-room flat makes its room a bedroom, and leaves nothing to measure.)
        var built = Block(ClearanceStandard.ApprovedDocumentM3, upstairs: true);
        var document = built.Document;
        var upstairs = document.All<Room>().Single(room => room.Dwelling == "Flat 3");
        upstairs.Dwelling = "Flat 1";
        upstairs.Name = "Bedroom";
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(3000, 6800), document.Levels[1].Id);
        bool Wanting(string paragraph) => Visitable.Problems(document).Any(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains(paragraph));
        Assert.Equal(25, Visitable.LivingAsked(2));
        Assert.Equal(37, Visitable.LivingAsked(8));
        Assert.Contains(Visitable.Problems(document), problem => problem.Said.StartsWith("Flat 1: its living, dining and kitchen rooms come to 16.0 m², for 2 bedspaces") && problem.Said.Contains("3.31b, Table 3.2") && problem.Said.Contains("25 m²"));

        // Flat 2's room made Flat 1's kitchen: 32 m² together, enough.
        var other = document.All<Room>().Single(room => room.Dwelling == "Flat 2" && room.LevelId == document.Levels[0].Id);
        other.Dwelling = "Flat 1";
        other.Name = "Kitchen";
        Assert.False(Wanting("3.31b"));
    }

    [Fact]
    public void AWheelchairUsersKitchenWorktopIsAsLongAsItsTableAsks()
    {
        // A sink unit, an oven and hob and two base units, 2800 along the worktop, two bedspaces: an adaptable home's 4330 asked (3.33a).
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(3000, 6600));
        foreach (var (type, x) in new[] { ("Sink Unit - 1000", 700.0), ("Oven and Hob - 600", 1500.0), ("Base Unit - 600", 2100.0), ("Base Unit - 600", 2700.0) })
            Fit(document, type, new Point2D(x, 7500));
        IEnumerable<string> Said() => Visitable.Problems(document).Where(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains("worktop")).Select(problem => problem.Said);
        Assert.Contains(Said(), said => said.Contains("come to 2800 along the worktop") && said.Contains("3.33a, Table 3.3") && said.Contains("4330"));

        // Wheelchair accessible: Table 3.4's 6130.
        document.ProjectInformation.WheelchairAccessible = true;
        Assert.Contains(Said(), said => said.Contains("3.34a, Table 3.4") && said.Contains("6130"));

        // Three more base units, 4600: enough for an adaptable home, not an accessible one.
        foreach (var x in new[] { 3300.0, 3900.0, 4500.0 }) Fit(document, "Base Unit - 600", new Point2D(x, 7500));
        Assert.Contains(Said(), said => said.Contains("4600") && said.Contains("6130"));
        document.ProjectInformation.WheelchairAccessible = false;
        Assert.Empty(Said());
        Assert.Equal((4730, 8530), (Visitable.WorktopAsked(4, false), Visitable.WorktopAsked(8, true)));
    }

    [Fact]
    public void AMaisonettesLivingAreaIsOnItsEntranceStorey()
    {
        // Flat 1 a maisonette: its bedroom downstairs, by its door off the corridor; its living room and kitchen upstairs.
        var built = Block(ClearanceStandard.ApprovedDocumentM, upstairs: true);
        var document = built.Document;
        built.FlatOneRoom.Name = "Bedroom";
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(3000, 6800));
        var upstairs = document.All<Room>().Single(room => room.Dwelling == "Flat 3");
        upstairs.Dwelling = "Flat 1";
        bool Wanting(string paragraph) => Visitable.Problems(document).Any(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains(paragraph));

        // Under M4(2): no living area on the entrance storey (2.24a).
        Assert.True(Wanting("M4(2) 2.24a"));

        // Under M4(3): the principal living area not on it (3.31a); the kitchen upstairs too (3.32a).
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM3;
        Assert.True(Wanting("M4(3) 3.31a"));
        Fit(document, "Sink Unit - 1000", new Point2D(1000, 7500), document.Levels[1].Id);
        Fit(document, "Oven and Hob - 600", new Point2D(2000, 7500), document.Levels[1].Id);
        Assert.True(Wanting("M4(3) 3.32a"));

        // A home with its living room by its front door: nothing said.
        var flat = Block(ClearanceStandard.ApprovedDocumentM);
        Assert.DoesNotContain(Visitable.Problems(flat.Document), problem => problem.Said.Contains("2.24a"));
    }

    [Fact]
    public void AWheelchairUsersFlatHasAWetRoomOnItsEntranceStorey()
    {
        // Flat 1's bathroom with a WC and a basin, but no level access shower: not the wet room 3.37a asks.
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var (bathroom, living, _) = Rooms(built);
        bool Wanting(string paragraph) => Visitable.Problems(document).Any(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains(paragraph));
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, new Point2D(750, 7500));
        Fit(document, "Basin - Pedestal", new Point2D(750, 6800));
        Assert.True(Wanting("M4(3) 3.37a"));
        Fit(document, "Shower - Level Access 1200 x 1200", new Point2D(750, 5800));
        Assert.False(Wanting("3.37a"));

        // Its door from the living room, opening into it: asked to open outwards (3.37c).
        var partition = document.Walls.Single(wall => wall.Start == new Point2D(1500, 5000));
        var door = Door(document, partition, 900);
        if (Doors.RoomsBeside(document, door).Swing != bathroom) door.FlipFacing = !door.FlipFacing;
        Assert.Equal(bathroom, Doors.RoomsBeside(document, door).Swing);
        var type = document.FindType<DoorType>(door.TypeId)!;
        Assert.Contains(Visitable.DoorProblems(document, door, type, ClearanceStandard.ApprovedDocumentM3), problem => problem.Rule.Contains("M4(3) 3.37c"));
        door.FlipFacing = !door.FlipFacing;
        Assert.Equal(living, Doors.RoomsBeside(document, door).Swing);
        Assert.DoesNotContain(Visitable.DoorProblems(document, door, type, ClearanceStandard.ApprovedDocumentM3), problem => problem.Rule.Contains("3.37c"));
    }

    [Fact]
    public void FourBedspacesWantTwoWcs()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        Rooms(built);
        bool Wanting() => Visitable.Problems(document).Any(problem => problem.Said.StartsWith("Flat 1:") && problem.Said.Contains("M4(3) 3.36b"));
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, new Point2D(750, 7500));
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(2600, 7300));
        Assert.False(Wanting());

        // Two double beds: four bedspaces, one room with a WC.
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(4600, 7300));
        Assert.True(Wanting());

        // Flat 2's room made Flat 1's cloakroom, a WC in it.
        var cloakroom = document.All<Room>().Single(room => room.Dwelling == "Flat 2");
        cloakroom.Dwelling = "Flat 1";
        cloakroom.Name = "Cloakroom";
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, new Point2D(9000, 7500));
        Assert.False(Wanting());
    }

    [Fact]
    public void AWheelchairAccessibleHomesBasinsAreWallHungAndItsWcHigh()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        Rooms(built);
        IEnumerable<string> Said() => Visitable.Problems(document).Where(problem => problem.Said.StartsWith("Flat 1:") && (problem.Said.Contains("3.36g") || problem.Said.Contains("3.36h"))).Select(problem => problem.Said);
        var pedestal = Fit(document, "Basin - Pedestal", new Point2D(750, 6800));
        var low = document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Duplicate("WC - Low");
        low.Height = 600;
        document.AddType(low);
        var wc = Fit(document, "WC - Low", new Point2D(750, 7500));

        // Adaptable: none of this asked.
        Assert.Empty(Said());

        // Accessible: the pedestal basin stands on the floor; the WC's seat 330 up.
        document.ProjectInformation.WheelchairAccessible = true;
        Assert.Contains(Said(), said => said.Contains("stands on the floor") && said.Contains("3.36h"));
        Assert.Contains(Said(), said => said.Contains("its seat is 330 up") && said.Contains("3.36g"));

        // A wall hung basin, its rim 850 up: met; hung 150 higher, its rim 1000 up: too high.
        document.Remove(pedestal);
        document.Remove(wc);
        var hung = Fit(document, "Basin - Wall Hung", new Point2D(750, 6800));
        hung.Elevation = 550;
        Assert.Empty(Said());
        hung.Elevation = 700;
        Assert.Contains(Said(), said => said.Contains("rim is 1000 above the floor"));
    }

    [Fact]
    public void AFittingGivenAnotherTypeGoesToItsUsualHeight()
    {
        // A pedestal basin on the floor made a wall hung one: hung at the wall hung basin's 550; undone, back on the floor. One set to a height
        // of its own keeps it.
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var basin = Fit(document, "Basin - Pedestal", new Point2D(750, 6800));
        var hung = document.TypesOf<ComponentType>().First(type => type.Name == "Basin - Wall Hung");
        var change = new BIMDesigner.Core.Documents.Commands.SetElementsTypeCommand(new[] { basin }, hung, document);
        change.Redo();
        Assert.Equal((hung.Id, 550.0), (basin.TypeId, basin.Elevation));
        change.Undo();
        Assert.Equal(0, basin.Elevation);
        basin.Elevation = 120;
        new BIMDesigner.Core.Documents.Commands.SetElementsTypeCommand(new[] { basin }, hung, document).Redo();
        Assert.Equal(120, basin.Elevation);
    }

    [Fact]
    public void WhetherAWheelchairUserDwellingIsAccessibleIsSavedWithTheProject()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        built.Document.ProjectInformation.WheelchairAccessible = true;
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"accessible-{Guid.NewGuid():N}.bimx");
        try
        {
            BIMDesigner.Infrastructure.Serialization.ProjectFile.Save(built.Document, path);
            Assert.True(BIMDesigner.Infrastructure.Serialization.ProjectFile.Load(path).ProjectInformation.WheelchairAccessible);
            built.Document.ProjectInformation.WheelchairAccessible = false;
            BIMDesigner.Infrastructure.Serialization.ProjectFile.Save(built.Document, path);
            Assert.False(BIMDesigner.Infrastructure.Serialization.ProjectFile.Load(path).ProjectInformation.WheelchairAccessible);
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Fact]
    public void AMaisonettesStairHasASocketForAStairLift()
    {
        // Flat 1 on both storeys, its own stair rising east in its ground floor room: no socket by its foot or head (3.30d).
        var built = Block(ClearanceStandard.ApprovedDocumentM3, upstairs: true);
        var document = built.Document;
        document.All<Room>().Single(room => room.Dwelling == "Flat 3").Dwelling = "Flat 1";
        var stair = new Stair { TypeId = document.TypesOf<StairType>().First().Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(600, 7300), Angle = 0, Width = 900 };
        document.Add(stair);
        bool Wanting() => Visitable.Problems(document).Any(problem => problem.Element == stair && problem.Said.Contains("M4(3) 3.30d"));
        Assert.True(Wanting());

        // A socket by its foot.
        var flight = Stairs.Flights(document, stair).First();
        var first = flight.Layout.Steps.First(step => step.Outline.Count >= 3);
        Fit(document, "Socket - Double", first.RiserFrom.MidpointTo(first.RiserTo) - first.Up * 600);
        Assert.False(Wanting());
    }

    [Fact]
    public void AWheelchairUsersFlatHasEntryPhonesInItsLivingRoomAndPrincipalBedroom()
    {
        var built = Block(ClearanceStandard.ApprovedDocumentM3);
        var document = built.Document;
        var (_, living, bedroom) = Rooms(built);
        Fit(document, "Bed - Double 1350 x 1900", new Point2D(3500, 7300));
        IEnumerable<Element> Wanting() => Visitable.Problems(document).Where(problem => problem.Said.Contains("M4(3) 3.44i")).Select(problem => problem.Element);
        Assert.Contains(living, Wanting());
        Assert.Contains(bedroom, Wanting());
        Fit(document, "Door Entry Handset - Video", new Point2D(3500, 5200));
        Fit(document, "Door Entry Handset - Video", new Point2D(3500, 7800));
        Assert.Empty(Visitable.Problems(document).Where(problem => problem.Said.StartsWith("Flat 1") && problem.Said.Contains("M4(3) 3.44i")).Select(problem => problem.Said));
    }

    [Fact]
    public void AMaisonettesUpperDoorOntoTheCommonPartsIsNotItsEntrance()
    {
        // Flat 1's rooms on both storeys, a door off the corridor on each: its entrance is the one on its lower storey; upstairs, the door
        // onto the common parts is a way out, and no lift is wanted for it.
        var built = Block(ClearanceStandard.ApprovedDocumentM, upstairs: true);
        var document = built.Document;
        document.All<Room>().Single(room => room.Dwelling == "Flat 3").Dwelling = "Flat 1";
        Assert.Equal(Entrances.Role.PrivateEntrance, Entrances.RoleOf(document, built.FlatOne));
        Assert.Equal(Entrances.Role.None, Entrances.RoleOf(document, built.Upstairs!));
        Assert.DoesNotContain(Entrances.Problems(document), problem => problem.Said.Contains("Flat 1's entrance"));
    }

    [Fact]
    public void AFlatsEntranceStoreyIsWhereItsDoorIs()
    {
        // Upstairs, in Flat 3, a door off its living room hard by the corridor wall: on the flat's entrance storey, a 300 nib is asked (2.22d).
        var built = Block(ClearanceStandard.ApprovedDocumentM, upstairs: true);
        var document = built.Document;
        var upper = document.Levels[1].Id;
        var partition = Wall(document, upper, new Point2D(4000, 5000), new Point2D(4000, 8000));
        Room(document, upper, "Bedroom", 5000, 6500, "Flat 3");
        var door = Door(document, partition, 600);
        door.FlipHand = true;
        var type = document.FindType<DoorType>(door.TypeId)!;
        Assert.InRange(Doors.Nib(document, door, type)!.Value, 0, 299);
        Assert.True(Entrances.OnFlatsEntranceStorey(document, door));
        Assert.Contains(Doors.Problems(document, door, ClearanceStandard.ApprovedDocumentM), problem => problem.Said.Contains("its leading edge is") && problem.Rule.Contains("2.22"));
    }

    [Fact]
    public void TheCommunalEntrancesLandingIsAskedByItsOwnParagraph()
    {
        // An approach path up to the communal entrance, nothing over the landing: 2.14b's 1200 wide and 900 deep, not 2.20b's 900 by 600.
        var built = Block(ClearanceStandard.ApprovedDocumentM);
        var document = built.Document;
        var path = new GroundRegion { LevelId = document.Levels[0].Id, Surface = GroundSurface.Path, Approach = true };
        path.SetPath(new[] { new Point2D(6000, -6300), new Point2D(6000, -300) }, 1500);
        document.Add(path);
        Assert.Equal(built.Entrance, Entrances.CommunalEntrance(document));
        Assert.Contains(Approaches.EntranceProblems(document, built.Entrance, ClearanceStandard.ApprovedDocumentM),
            problem => problem.Said.Contains("nothing covers") && problem.Rule.Contains("M4(2) 2.14a, b") && problem.Rule.Contains("1200 wide and 900 deep"));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM3;
        Assert.Contains(Approaches.EntranceProblems(document, built.Entrance, ClearanceStandard.ApprovedDocumentM3),
            problem => problem.Rule.Contains("M4(3) 3.14a, b") && problem.Rule.Contains("1200 wide and 1200 deep"));
    }
}
