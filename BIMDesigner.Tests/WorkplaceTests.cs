using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// The welfare of people at work in a building other than a home (round 170), by the Workplace (Health, Safety and Welfare) Regulations 1992
/// and HSE's Approved Code of Practice L24: toilets and washbasins by Table 1, a washbasin by every toilet, no toilet opening into a room
/// where food is prepared or eaten, drinking water, and 11 m³ for each person in a workroom.
/// </summary>
[Collection("Wpf")]
public class WorkplaceTests
{
    private sealed record Office(BimDocument Document, Room Open, Room Toilet, Room Kitchen, Room Lobby, Wall ToiletWall, Wall KitchenWall);

    private static Wall Wall(BimDocument document, double ax, double ay, double bx, double by, string type = "Interior - Partition 125mm")
    {
        var wall = new Wall { Start = new Point2D(ax, ay), End = new Point2D(bx, by), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along)
    {
        var door = new Door { HostWallId = wall.Id, LevelId = wall.LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 900 x 2100").Id, DistanceAlongWall = along };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, string name, double x, double y)
    {
        var room = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Name = name };
        document.Add(room);
        return room;
    }

    private static Component Fit(BimDocument document, string type, double x, double y)
    {
        var fitting = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = fitting.Id, TypeKind = fitting.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y) };
        document.Add(piece);
        return piece;
    }

    /// <summary>
    /// An office 12 m by 8 m: the open office west of x 8 m; east of it a WC room at the north, x 8 to 12 m, y 5 to 8 m, a lobby below it, y 3
    /// to 5 m, and a kitchen at the south, y 0 to 3 m. The WC room's door is into the lobby; the lobby's and the kitchen's into the office.
    /// </summary>
    private static Office Build()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Office";
        var corners = new[] { (0.0, 0.0), (12000.0, 0.0), (12000.0, 8000.0), (0.0, 8000.0) };
        for (var i = 0; i < 4; i++) Wall(document, corners[i].Item1, corners[i].Item2, corners[(i + 1) % 4].Item1, corners[(i + 1) % 4].Item2, "Exterior - Brick on Block 330mm");
        var spine = Wall(document, 8000, 0, 8000, 8000);
        var toiletWall = Wall(document, 8000, 5000, 12000, 5000);
        var kitchenWall = Wall(document, 8000, 3000, 12000, 3000);
        Door(document, toiletWall, 2000);
        Door(document, spine, 4000);
        Door(document, spine, 1500);
        return new Office(document, Room(document, "Open Office", 4000, 4000), Room(document, "WC", 10000, 6500), Room(document, "Kitchen", 10000, 1500),
            Room(document, "Lobby", 10000, 4000), toiletWall, kitchenWall);
    }

    private static IEnumerable<string> Said(BimDocument document, Room room) =>
        Workplace.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said);

    [Fact]
    public void Table1AsksToiletsAndWashbasinsByThePeopleAtWork()
    {
        Assert.Equal(new[] { 0, 1, 1, 2, 2, 3, 5, 6, 6, 7 }, new[] { 0, 1, 5, 6, 25, 26, 100, 101, 125, 126 }.Select(Workplace.Needed));
    }

    [Fact]
    public void AnOfficesToiletsAreCountedAgainstItsDesks()
    {
        // Ten desks, one WC and one washbasin: Table 1 asks two of each.
        var office = Build();
        var document = office.Document;
        for (var i = 0; i < 10; i++) Fit(document, "Desk - 1500 x 750", 1000 + 1700 * (i % 4), 1000 + 2000 * (i / 4));
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, 9000, 7300);
        Fit(document, "Basin - Wall Hung", 11000, 7500);
        Fit(document, "Sink Unit - 1000", 10000, 500);
        Assert.Equal(10, Workplace.PeopleAtWork(document));
        Assert.Contains(Said(document, office.Toilet), said => said.StartsWith("10 desks") && said.Contains("1 WC and 1 washbasin") && said.Contains("ask 2 of each"));

        // A second of each: met. Thirty people at work, as the project says: three asked.
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, 10000, 7300);
        Fit(document, "Basin - Wall Hung", 11500, 6000);
        Assert.DoesNotContain(Said(document, office.Toilet), said => said.Contains("Table 1"));
        document.ProjectInformation.PeopleAtWork = 30;
        Assert.Contains(Said(document, office.Toilet), said => said.StartsWith("30 people at work") && said.Contains("ask 3 of each"));

        // A hand rinse basin is no washbasin to wash forearms in.
        document.ProjectInformation.PeopleAtWork = 0;
        document.All<Component>().Where(piece => document.FindType<ComponentType>(piece.TypeId)?.Name == "Basin - Wall Hung").Skip(1).ToList().ForEach(piece => document.Remove(piece));
        Fit(document, "Basin - Hand Rinse 400", 11500, 6000);
        Assert.Contains(Said(document, office.Toilet), said => said.Contains("2 WCs and 1 washbasin"));
    }

    [Fact]
    public void AToiletHasAWashbasinByItAndOpensIntoNoRoomWithFood()
    {
        // The WC room with no basin, its door into the lobby with none either: said. A basin in the lobby: met.
        var office = Build();
        var document = office.Document;
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, 9000, 7300);
        Fit(document, "Sink Unit - 1000", 10000, 500);
        Assert.Contains(Said(document, office.Toilet), said => said.Contains("(21(2)(a))"));
        Fit(document, "Basin - Wall Hung", 11000, 4000);
        Assert.DoesNotContain(Said(document, office.Toilet), said => said.Contains("21(2)(a)"));
        Assert.DoesNotContain(Said(document, office.Toilet), said => said.Contains("L24 205"));

        // The lobby taken away, the WC room's door straight into the kitchen: its air could reach where food is prepared (205).
        document.Remove(office.Lobby);
        document.Remove(office.KitchenWall);
        Assert.Contains(Said(document, office.Toilet), said => said.Contains("opens straight into the kitchen") && said.Contains("L24 205"));
    }

    [Fact]
    public void ThereIsDrinkingWaterOutsideTheToilets()
    {
        var office = Build();
        var document = office.Document;
        Fit(document, document.TypesOf<ComponentType>().First(Bathrooms.IsWc).Name, 9000, 7300);
        Fit(document, "Basin - Wall Hung", 11000, 7500);
        Assert.Contains(Said(document, office.Toilet), said => said.Contains("(22; L24 210)"));
        Fit(document, "Sink Unit - 1000", 10000, 500);
        Assert.DoesNotContain(Said(document, office.Toilet), said => said.Contains("L24 210"));
    }

    [Fact]
    public void AWorkroomHas11CubicMetresForEachPerson()
    {
        // The kitchen made a small office: 3.9 by 2.8, 4 desks in it - short of 44 m³.
        var office = Build();
        var document = office.Document;
        office.Kitchen.Name = "Small Office";
        foreach (var x in new[] { 9000.0, 10000.0, 11000.0, 10000.0 }) Fit(document, "Desk - 1500 x 750", x, 1500);
        var height = Math.Min(office.Kitchen.Height > 0 ? office.Kitchen.Height : 2400, 3000) / 1000;
        var volume = office.Kitchen.GetBoundary(document).Area / 1e6 * height;
        Assert.True(volume < 44);
        Assert.Contains(Said(document, office.Kitchen), said => said.Contains($"{volume:0.0} m³ for 4 people at work") && said.Contains("(10; L24 97)"));

        // Called a meeting room: left out (98). With one desk: enough.
        office.Kitchen.Name = "Meeting Room";
        Assert.DoesNotContain(Said(document, office.Kitchen), said => said.Contains("L24 97"));
        office.Kitchen.Name = "Small Office";
        document.All<Component>().Where(piece => document.FindType<ComponentType>(piece.TypeId)?.Form == ComponentForm.Desk).Skip(1).ToList().ForEach(piece => document.Remove(piece));
        Assert.DoesNotContain(Said(document, office.Kitchen), said => said.Contains("L24 97"));
    }

    [Fact]
    public void AHomeIsNoWorkplaceHere()
    {
        var office = Build();
        office.Document.ProjectInformation.BuildingType = "House";
        Assert.False(Workplace.Applies(office.Document));
        Assert.Empty(Workplace.Problems(office.Document));
    }
}
