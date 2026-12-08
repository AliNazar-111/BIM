using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// A hospital's critical care unit by Health Building Note 04-02, round 205: bed spaces of 25.5 m² (4.14) - hand-checked against Figure 6's
/// 4-bed bay, 13.5 by 10.6 m, 143.0 m² - a 2.5 m circulation space at each bed's foot (6.10), basins (4.3), daylight (4.15), a 3 m ceiling
/// (4.17), single-bed rooms rectangular and entered a door and a half wide (6.5), isolation rooms through balanced gowning lobbies (6.4,
/// 6.6), a fifth of the beds isolated (6.9) and the unit's rooms (6.14, 7.1, 7.6).
/// </summary>
[Collection("Wpf")]
public class CriticalCareTests
{
    private const string Hbn = "Health Building Note 04-02";
    private const string Bed = "Hospital Bed - 1000 x 2370", Clinical = "Basin - Clinical Wash-Hand 500, No Plug or Overflow";

    /// <summary>A hospital storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Outside, List<Wall> Cuts) Box(double length, double depth, double[] cuts, params string[] names)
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
        return (document, rooms, walls, parts);
    }

    private static Component Place(BimDocument document, string type, double x, double y, double rotation = 0)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Rotation = rotation, Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return CriticalCare.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void BedAreasAreSortedAndABedSpaceIs25AndAHalfSquareMetres()
    {
        bool Area(string name) => CriticalCare.BedArea(new Room { Name = name });
        Assert.True(Area("ICU Bay"));
        Assert.True(Area("HDU Bay 2"));
        Assert.True(Area("Critical Care Isolation Room"));
        Assert.False(Area("Critical Care Isolation Lobby"));
        Assert.False(Area("ICU Staff Base"));
        Assert.False(Area("Critical Care Clean Utility"));
        Assert.False(Area("Critical Care Ice-Making Bay"));
        Assert.False(Area("NICU Cot Bay"));
        Assert.False(Area("Ward"));

        // 25.5 m² 5500 deep, as Figure 6 draws its bed spaces: 4636 wide. A bed at (5000, 6000) facing south, its head at y 7185: its space x
        // 2681.8 to 7318.2, down to y 1685; its foot's circulation space on down to -815.
        Assert.Equal(4636.36, CriticalCare.SpaceWidth, 2);
        var document = BimDocument.CreateDefault();
        var bed = Place(document, Bed, 5000, 6000);
        var type = document.TypesOf<ComponentType>().First(each => each.Name == Bed);
        var space = CriticalCare.SpaceOf(bed, type);
        Assert.Equal((2681.8, 7318.2, 1685.0, 7185.0), (Math.Round(space.Min(p => p.X), 1), Math.Round(space.Max(p => p.X), 1), Math.Round(space.Min(p => p.Y), 1), Math.Round(space.Max(p => p.Y), 1)));
        Assert.Equal(25.5, Polygon2D.Area(space) / 1e6, 6);
        var foot = CriticalCare.FootOf(bed, type);
        Assert.Equal((-815.0, 1685.0), (Math.Round(foot.Min(p => p.Y), 1), Math.Round(foot.Max(p => p.Y), 1)));

        // Rectangular - a rectangle turned any way - and an L 6 by 5 with a 3 by 2 corner out: 24 of the box's 30 m².
        Assert.True(CriticalCare.Rectangular(new[] { new Point2D(0, 0), new Point2D(4000, 4000), new Point2D(1000, 7000), new Point2D(-3000, 3000) }));
        Assert.False(CriticalCare.Rectangular(new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 3000), new Point2D(3000, 3000), new Point2D(3000, 5000), new Point2D(0, 5000) }));
    }

    [Fact]
    public void AnIsolationRoomIsEnteredADoorAndAHalfWideThroughABalancedLobby()
    {
        // An isolation room 5.2725 by 4.67 clear, 24.6 m², entered from the room beside it, a corridor.
        var (document, rooms, _, cuts) = Box(12000, 5000, new[] { 5500.0, 7500.0 }, "Critical Care Isolation Room", "Critical Care Corridor", "Critical Care Clean Utility");
        var (room, between) = (rooms[0], rooms[1]);
        var single = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100");
        var door = new Door { HostWallId = cuts[0].Id, DistanceAlongWall = 2500, LevelId = cuts[0].LevelId, TypeId = single.Id };
        document.Add(door);
        var said = Said(document, room);
        Assert.Equal(8, said.Count);
        Assert.Contains($"it is 24.6 m² - {Hbn} (4.14) asks a critical care bed space 25.5 m² at least, for staff all round the bed, five of them in an emergency, and two visitors; its example isolation room is 26.0 m², 5450 by 4800", said);
        Assert.Contains($"it has 0 clinical wash-hand basins for its 1 bed space - {Hbn} (4.3) asks one in each critical care bed space", said);
        Assert.Contains($"it has no window - {Hbn} (4.15) asks all critical care bed spaces natural daylight, with outside views wherever possible", said);
        Assert.Contains($"it is entered from Critical Care Corridor 2, not through a lobby - {Hbn} (6.4) asks a critical care isolation room a lobby of its own, for source and protective isolation", said);
        Assert.Contains($"the unit holds 1 bed and 0 isolation rooms entered through a lobby - {Hbn} (6.9) asks a fifth of its beds at least in isolation rooms with lobbies: 1; up to half where it takes neutropenic patients", said);
        Assert.Contains(said, each => each.StartsWith("there is no interview room", StringComparison.Ordinal) && each.Contains("(6.14)"));
        Assert.Contains(said, each => each.StartsWith("there is no ice-making machine bay", StringComparison.Ordinal) && each.Contains("(7.1)"));
        Assert.Contains(said, each => each.StartsWith("there is no clinical equipment decontamination room", StringComparison.Ordinal) && each.Contains("(7.6)"));

        // The room beside it its gowning lobby: entered through it - but by a single 1000 door, and the lobby not ventilated.
        between.Name = "Critical Care Isolation Lobby";
        said = Said(document, room);
        Assert.DoesNotContain(said, each => each.Contains("(6.4)") || each.Contains("(6.9)"));
        Assert.Contains($"its entrance from Critical Care Isolation Lobby 2 is 1000 wide - {Hbn} (6.5) asks a critical care single-bed room's entrance a door and a half wide at least, 1500, for its bed and bulky equipment to pass easily", said);
        Assert.Contains($"its lobby Critical Care Isolation Lobby 2 is supplied 0 l/s and extracted 0 l/s - {Hbn} (6.6) asks an isolation room's gowning lobby a balanced supply and extract, at a relatively high rate, so it works as an airlock", said);

        // A door and a half, the lobby supplied 80 l/s and extracted 80: met. A ceiling 2700 high: short of 3 m.
        door.TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Isolation Door - Unequal Pair 1500 x 2100, FD30S Sealed").Id;
        Place(document, "Supply Diffuser - Square 600, 80 l/s", 6500, 1500);
        Place(document, "Extract Grille - Square 600, 80 l/s", 6500, 3500);
        said = Said(document, room);
        Assert.DoesNotContain(said, each => each.Contains("(6.5)") || each.Contains("(6.6)"));
        room.UpperLimitOffset = room.BaseOffset + 2700;
        Assert.Contains($"its ceiling is 2700 high at its lowest - {Hbn} (4.17) recommends 3 m in critical care bed areas, for ceiling pendants and hoists", Said(document, room));
    }

    [Fact]
    public void AFourBedBayGivesEachBed25AndAHalfSquareMetresAnd2AndAHalfMetresAtItsFoot()
    {
        // Figure 6's 4-bed bay, 10.6 by 13.5 m clear, 143.1 m²: two beds' heads on its north wall, two on its south, so far apart across.
        (BimDocument, Room) Bay(double depth, double apart)
        {
            var (document, rooms, outside, _) = Box(10930, depth, Array.Empty<double>(), "ICU Bay");
            var first = 165 + CriticalCare.SpaceWidth / 2;
            foreach (var x in new[] { first, first + apart })
            {
                Place(document, Bed, x, depth - 165 - 1185);
                Place(document, Bed, x, 165 + 1185, 180);
            }

            return (document, rooms[0]);
        }

        // 13.5 deep, the beds 4636 apart: the north spaces down to 8165, their feet to 5665; the south spaces up to 5665, their feet to 8165 - met.
        var (document, bay) = Bay(13830, CriticalCare.SpaceWidth);
        var said = Said(document, bay);
        Assert.Contains($"it has 0 clinical wash-hand basins for its 4 bed spaces - {Hbn} (4.3) asks one in each critical care bed space", said);
        Assert.Contains($"the unit holds 4 beds and 0 isolation rooms entered through a lobby - {Hbn} (6.9) asks a fifth of its beds at least in isolation rooms with lobbies: 1; up to half where it takes neutropenic patients", said);
        Assert.DoesNotContain(said, each => each.Contains("(4.14)") || each.Contains("(6.10)"));

        // 13.0 deep: each bed's foot runs 500 into the space of the bed facing it, 500 by 4636.4 - 2.32 m², four times: 9.27 m².
        (document, bay) = Bay(13330, CriticalCare.SpaceWidth);
        Assert.Contains($"the 2.5 m circulation space at the foot of 4 of its 4 beds' spaces is cut by its walls or another bed's space, 9.27 m² of it - {Hbn} (6.10) asks a 2.5 m-wide unobstructed circulation space at the foot of each bed space, for infection control and equipment", Said(document, bay));

        // 13.5 deep, the beds 4000 apart: each pair's spaces overlap 636.4 by 5500, 3.50 m², north and south: 7.00 m².
        (document, bay) = Bay(13830, 4000);
        said = Said(document, bay);
        Assert.Contains($"its beds' spaces, 4636 by 5500 mm, overlap by 7.00 m² - {Hbn} (4.14) asks each critical care bed space 25.5 m² of its own: beds 4636 apart, centre to centre", said);
        Assert.DoesNotContain(said, each => each.Contains("(6.10)"));
    }
}
