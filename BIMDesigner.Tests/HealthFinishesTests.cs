using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's finishes by Health Building Note 00-10 Parts A and B, round 212: sheet or seamless floors in clinical, wet and
/// heavy-traffic rooms, slip-resistant where wet, coved skirtings 100 mm high, no manholes in clinical areas, entrance matting (Part A 2.7,
/// 2.9, 2.18, chapter 4); walls wiped clean, a theatre's thick film paint, an aseptic suite's sheet vinyl, humidity-resistant paint where
/// wet (Part B 2.16, chapter 5); ceilings jointless in a theatre, smooth and imperforate in moderate clinical rooms, humidity-resistant where
/// wet (3.16, 3.24, chapter 5).
/// </summary>
[Collection("Wpf")]
public class HealthFinishesTests
{
    private const string Hbn = "Health Building Note 00-10";

    /// <summary>A hospital storey so long and so deep in the 330 brick, its south wall kept, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, Wall South) Box(double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        var walls = new List<Wall>();
        for (var i = 0; i < 4; i++)
        {
            var wall = new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 };
            document.Add(wall);
            walls.Add(wall);
        }

        foreach (var x in cuts) document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, depth), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms, walls[0]);
    }

    private static void Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return HealthFinishes.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreSortedByTheTableAndFinishesReadAsWritten()
    {
        Assert.True(HealthFinishes.Theatre(new Room { Name = "Operating Theatre 1" }));
        Assert.False(HealthFinishes.Theatre(new Room { Name = "Lecture Theatre" }));
        Assert.All(new[] { "Treatment Room", "Ward Bay", "Dirty Utility", "Consulting Room", "Post-mortem Room", "Aseptic Suite" }, name => Assert.True(HealthFinishes.Clinical(new Room { Name = name })));
        Assert.All(new[] { "Office", "Linen Store", "Main Entrance" }, name => Assert.False(HealthFinishes.Clinical(new Room { Name = name })));
        Assert.All(new[] { "En-suite", "Cleaners' Room", "Staff WC" }, name => Assert.True(HealthFinishes.Wet(new Room { Name = name })));
        Assert.All(new[] { "Corridor", "Main Entrance", "Plant Room", "Lift Lobby" }, name => Assert.True(HealthFinishes.HeavyTraffic(new Room { Name = name })));
        Assert.True(HealthFinishes.Moderate(new Room { Name = "Treatment Room" }));
        Assert.True(HealthFinishes.Jointed("Porcelain Tiles"));
        Assert.False(HealthFinishes.Jointed("Sheet Vinyl, Welded"));
        Assert.True(HealthFinishes.SlipResistant("Safety Vinyl"));
        Assert.True(HealthFinishes.SlipResistant("Sheet rubber, R11"));
        Assert.False(HealthFinishes.SlipResistant("Sheet Vinyl"));
        Assert.Equal(75, HealthFinishes.CoveHeight("Coved skirting 75 mm"));
        Assert.Null(HealthFinishes.CoveHeight("Coved skirting"));
    }

    [Fact]
    public void FloorsAreSheetOrSeamlessSlipResistantWhereWetCovedAndClearOfManholesAndEntrancesMatted()
    {
        // A tiled treatment room with an inspection chamber in it, an en-suite in plain sheet vinyl, a corridor coved 75 mm high, an office
        // carpeted, an entrance tiled from its door outside.
        var (document, rooms, south) = Box(20000, 4000, new[] { 4002.5, 7002.5, 12002.5, 15002.5 }, "Treatment Room", "En-suite", "Corridor", "Office", "Main Entrance");
        rooms[0].FloorFinish = "Porcelain Tiles";
        rooms[1].FloorFinish = "Sheet Vinyl";
        (rooms[2].FloorFinish, rooms[2].BaseFinish) = ("Sheet Vinyl", "Coved skirting 75 mm");
        rooms[3].FloorFinish = "Carpet Tiles";
        rooms[4].FloorFinish = "Porcelain Tiles";
        Place(document, "Inspection Chamber - 450 Plastic", 2000, 2000);
        document.Add(new Door { HostWallId = south.Id, DistanceAlongWall = 17500, LevelId = south.LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 1000 x 2100").Id });
        Assert.Equal(new[]
        {
            $"a manhole or inspection chamber, Inspection Chamber - 450 Plastic, is in it - {Hbn} Part A (2.9) asks none in a clinical area",
            $"its floor is Porcelain Tiles - {Hbn} Part A (2.7, chapter 4) asks a clinical room a sheet or seamless floor finish, flat and without joints or pronounced texture",
            $"its floor meets its walls with no coved skirting - {Hbn} Part A (2.9) asks clinical areas and their corridors a continuous return from floor to wall: coved skirtings at least 100 mm high"
        }, Said(document, rooms[0]));
        Assert.Equal($"its floor is Sheet Vinyl, not slip-resistant - {Hbn} Part A (2.9, chapter 4) asks a WC, shower room, cleaners' room or other wet room a slip-resistant sheet or seamless floor", Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"its coved skirting is 75 mm high - {Hbn} Part A (2.9) asks it at least 100 mm high", Assert.Single(Said(document, rooms[2])));
        Assert.Empty(Said(document, rooms[3]));
        Assert.Equal(new[]
        {
            $"its floor is Porcelain Tiles - {Hbn} Part A (2.7, chapter 4) asks a corridor, entrance, lift lobby, stair or plant room a sheet or seamless floor finish, flat and without joints or pronounced texture",
            $"its floor is Porcelain Tiles with no entrance matting - {Hbn} Part A (2.16 to 2.18) asks matting at an entrance, for people on foot, trolleys and wheelchairs, slip-resistant in all weathers"
        }, Said(document, rooms[4]));

        // Welded sheet vinyl coved 100 mm and a rodding eye, slip-resistant safety vinyl, a 150 mm cove, sheet vinyl with entrance matting: met.
        (rooms[0].FloorFinish, rooms[0].BaseFinish) = ("Sheet Vinyl, Welded", "Coved, 100 mm");
        rooms[1].FloorFinish = "Slip-resistant Safety Vinyl, Coved";
        rooms[2].BaseFinish = "Coved skirting 150 mm";
        rooms[4].FloorFinish = "Sheet Vinyl with Entrance Matting";
        document.Remove(document.All<Component>().Single());
        Place(document, "Rodding Eye - 100", 2000, 2000);
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));
    }

    [Fact]
    public void WallsAndCeilingsSuitTheirRooms()
    {
        // A theatre in emulsion under lay-in tiles, a dirty utility papered under an exposed grid, a WC in emulsion under textured plaster, an
        // aseptic suite in emulsion.
        var (document, rooms, _) = Box(16000, 4000, new[] { 4002.5, 8002.5, 12002.5 }, "Operating Theatre", "Dirty Utility", "Staff WC", "Aseptic Suite");
        (rooms[0].WallFinish, rooms[0].CeilingFinish) = ("Emulsion", "Mineral Fibre Lay-in Tiles");
        (rooms[1].WallFinish, rooms[1].CeilingFinish) = ("Vinyl Wallpaper", "Exposed Grid Tiles");
        (rooms[2].WallFinish, rooms[2].CeilingFinish) = ("Emulsion", "Textured Plaster");
        rooms[3].WallFinish = "Emulsion";
        Assert.Equal(new[]
        {
            $"its walls are Emulsion - {Hbn} Part B (chapter 5) asks a theatre suite or post-mortem room a thick film paint system, 150 to 300 microns",
            $"its ceiling is Mineral Fibre Lay-in Tiles - {Hbn} Part B (3.24, chapter 5) asks a theatre suite or aseptic suite a jointless, smooth, imperforate ceiling, with no access through it"
        }, Said(document, rooms[0]));
        Assert.Equal(new[]
        {
            $"its walls are Vinyl Wallpaper - {Hbn} Part B (2.16) asks wall finishes impermeable, easily wiped and unharmed by detergents and disinfectants",
            $"its ceiling is Exposed Grid Tiles - {Hbn} Part B (chapter 5) asks a treatment room, dirty utility or assisted bathroom a jointless or concealed-grid ceiling, smooth, imperforate and resistant to high humidity"
        }, Said(document, rooms[1]));
        Assert.Equal(new[]
        {
            $"its walls are Emulsion - {Hbn} Part B (2.16, chapter 5) asks a wet room heavy duty or humidity-resistant paint, or PVC sheet",
            $"its ceiling is Textured Plaster - {Hbn} Part B (3.16, chapter 5) asks a WC, shower room or cleaners' room a smooth ceiling resistant to high humidity"
        }, Said(document, rooms[2]));
        Assert.Equal($"its walls are Emulsion - {Hbn} Part B (chapter 5) asks an aseptic suite sheet vinyl walls", Assert.Single(Said(document, rooms[3])));

        // Thick film paint under a jointless ceiling, heavy duty emulsion under a concealed grid, humidity-resistant paint under moisture-resistant
        // board, sheet vinyl walls: met.
        (rooms[0].WallFinish, rooms[0].CeilingFinish) = ("Thick Film Paint System, 200 microns", "Jointless Plasterboard, Smooth");
        (rooms[1].WallFinish, rooms[1].CeilingFinish) = ("Heavy Duty Emulsion", "Concealed Grid, Smooth Imperforate Tiles");
        (rooms[2].WallFinish, rooms[2].CeilingFinish) = ("Humidity-resistant Paint", "Smooth Moisture-resistant Plasterboard");
        (rooms[3].WallFinish, rooms[3].CeilingFinish) = ("Sheet Vinyl", "Sheet Vinyl on Jointless Plasterboard");
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));
    }
}
