using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// A hospital's adult in-patient accommodation by Health Building Note 04-01, round 204: a single-bed room of 19.0 m² and its en-suite (3.1,
/// 5.6), a multi-bed room of 64.0 m² for four beds (3.2), each bed's clear space 3600 by 3700 (4.24), daylight (4.23), clinical wash-hand
/// basins (4.33, 4.34), en-suite doors off the bed areas (5.11), an isolation room's lobby (5.15) and the ward's rooms (5.13, 5.21, 5.37).
/// </summary>
[Collection("Wpf")]
public class InPatientRoomsTests
{
    private const string Hbn = "Health Building Note 04-01";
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

    private static Door Opening(BimDocument document, Wall wall, double along)
    {
        var single = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100");
        var door = new Door { HostWallId = wall.Id, DistanceAlongWall = along, LevelId = wall.LevelId, TypeId = single.Id };
        document.Add(door);
        return door;
    }

    private static void Glaze(BimDocument document, Wall wall, double along)
    {
        var casement = document.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200");
        document.Add(new BimWindow { TypeId = casement.Id, LevelId = wall.LevelId, HostWallId = wall.Id, DistanceAlongWall = along, SillHeight = 900 });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return InPatientRooms.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void BedroomsAreSortedAndABedsSpaceIsMeasuredFromItsHead()
    {
        bool Bedroom(string name) => InPatientRooms.Bedroom(new Room { Name = name });
        Assert.True(Bedroom("Single Room"));
        Assert.True(Bedroom("Bay A"));
        Assert.True(Bedroom("Side Room 3"));
        Assert.True(Bedroom("Isolation Room"));
        Assert.False(Bedroom("Ward Office"));
        Assert.False(Bedroom("Isolation Lobby"));
        Assert.False(Bedroom("ICU Bay"));
        Assert.False(Bedroom("Single Room En-suite"));
        Assert.False(Bedroom("Ward Corridor"));
        Assert.False(Bedroom("Dirty Utility"));

        Assert.True(InPatientRooms.IsSingle(new Room { Name = "Single Room" }, 0));
        Assert.True(InPatientRooms.IsSingle(new Room { Name = "Bay" }, 1));
        Assert.False(InPatientRooms.IsSingle(new Room { Name = "Bay A" }, 0));
        Assert.False(InPatientRooms.IsSingle(new Room { Name = "Single Room" }, 2));

        // A bed at (2000, 3000) facing south, 2370 long: its head at y 4185, its clear space 3600 across, x 200 to 3800, and 3700 deep, down to y 485.
        var document = BimDocument.CreateDefault();
        var bed = Place(document, Bed, 2000, 3000);
        var space = InPatientRooms.SpaceOf(bed, document.TypesOf<ComponentType>().First(type => type.Name == Bed));
        Assert.Equal((200.0, 3800.0, 485.0, 4185.0), (Math.Round(space.Min(p => p.X)), Math.Round(space.Max(p => p.X)), Math.Round(space.Min(p => p.Y)), Math.Round(space.Max(p => p.Y))));
    }

    [Fact]
    public void ASingleBedRoomHasItsDaylightItsBasinAndAFullEnSuiteOffItsBedSpace()
    {
        // A single-bed room 4.2725 by 5.17 clear, 22.1 m², and its en-suite; a dirty utility and an assisted bathroom beside them.
        var (document, rooms, outside, cuts) = Box(9500, 5500, new[] { 4500.0, 6500.0, 8000.0 }, "Single Room", "En-suite", "Dirty Utility", "Assisted Bathroom");
        var (room, suite) = (rooms[0], rooms[1]);

        // Its bed's head on the north wall's face, y 5335: its centre 1185 below; its space x 837.5 to the partition's face at 4437.5, y 1635 to 5335.
        // The en-suite's door at y 400 to 1400, short of it.
        var bed = Place(document, Bed, 2637.5, 4150);
        var door = Opening(document, cuts[0], 900);
        var said = Said(document, room);
        Assert.Equal(3, said.Count);
        Assert.Contains($"it has no window - {Hbn} (4.23) asks all bed areas natural daylight", said);
        Assert.Contains($"it has no clinical wash-hand basin - {Hbn} (4.33) asks one in each single-bed room, where staff see it as they come and go", said);
        Assert.Contains($"its en-suite En-suite 2 has no WC, shower or wash-hand basin - {Hbn} (5.6) asks a single-bed room's en-suite shower room a WC, a shower and a wash-hand basin", said);

        // A window in the south wall, a clinical basin by the door, a WC, a shower and a basin in the en-suite: met.
        Glaze(document, outside[0], 2200);
        Place(document, Clinical, 4200, 2000);
        Place(document, "WC - Close Coupled", 5500, 4800);
        Place(document, "Shower Tray - 900 x 900", 5500, 1000);
        Place(document, "Basin - Wall Hung", 5500, 3000);
        Assert.Empty(Said(document, room));

        // The en-suite's door moved to y 2500 to 3500, beside the bed: it opens onto its space.
        door.DistanceAlongWall = 3000;
        Assert.Contains($"the door to its en-suite En-suite 2 opens onto a bed's clear space - {Hbn} (5.11) asks en-suite doors not to open directly onto immediate bed areas, for privacy and dignity", Assert.Single(Said(document, room)));

        // The door back, the bed 162.5 east: its space to x 4600, 162.5 past the partition's face over its 3700 - 0.60 m² of it.
        door.DistanceAlongWall = 900;
        bed.Location = new Point2D(2800, 4150);
        Assert.Contains($"the clear space of its bed, 3600 mm wide by 3700 mm deep from the bed's head, runs 0.60 m² beyond its walls - {Hbn} (4.24)", Assert.Single(Said(document, room)));
    }

    [Fact]
    public void AMultiBedRoomIs16SquareMetresABedAndItsBedSpacesDoNotOverlap()
    {
        // A bay 8.7725 wide clear, four beds - two heads on the north wall, two on the south - 3600 apart; its en-suite, a treatment room and a dirty utility beside it.
        (BimDocument, Room, List<Wall>, List<Wall>) Bay(double depth)
        {
            var (document, rooms, outside, cuts) = Box(15000, depth, new[] { 9000.0, 10500.0, 12000.0 }, "Bay A", "Assisted Shower Room", "Treatment Room", "Dirty Utility");
            var clear = depth - 165;
            foreach (var x in new[] { 1965.0, 5565.0 })
            {
                Place(document, Bed, x, clear - 1185);
                Place(document, Bed, x, 165 + 1185, 180);
            }

            return (document, rooms[0], outside, cuts);
        }

        // 7.17 deep clear: 62.9 m² for four beds, 64.0 asked; the north beds' spaces reach down to 3635, the south's up to 3865 - 230 over 3600, twice: 1.66 m².
        var (document, bay, outside, cuts) = Bay(7500);
        var said = Said(document, bay);
        Assert.Equal(5, said.Count);
        Assert.Contains($"it is 62.9 m² for its 4 beds - {Hbn} (3.2) gives a multi-bed room 64.0 m² for four beds, 16 m² a bed: 64.0 m²", said);
        Assert.Contains($"its beds' clear spaces, 3600 by 3700 mm, overlap by 1.66 m² - {Hbn} (4.24) asks each bed a clear space of its own: beds 3600 mm apart, centre to centre", said);
        Assert.Contains($"it has 0 clinical wash-hand basins - {Hbn} (4.34) asks a multi-bed room two: one close to its entrance, the other for staff at its far end", said);
        Assert.Contains($"no en-suite opens off it - {Hbn} (4.28, 5.9) asks a multi-bed room en-suite sanitary facilities, which its patients reach without crossing circulation", said);
        Assert.Contains($"it has no window - {Hbn} (4.23) asks all bed areas natural daylight", said);

        // 7.4 deep clear: 64.9 m², the spaces meeting at 3865 and no more; a door to the shower room, two basins, a window: met.
        (document, bay, outside, cuts) = Bay(7730);
        Opening(document, cuts[0], 3865);
        Place(document, Clinical, 8700, 1000, 90);
        Place(document, Clinical, 400, 3865, 270);
        Glaze(document, outside[0], 3865);
        Assert.Empty(Said(document, bay));

        // The treatment room a linen store: a ward with multi-bed bays wants one.
        document.All<Room>().First(room => room.Name == "Treatment Room").Name = "Linen Store";
        Assert.Contains($"it is a multi-bed room and the storey has no treatment room - {Hbn} (5.21) asks a ward with multi-bed bays a treatment room, where clinical procedures are carried out in private", Assert.Single(Said(document, bay)));
    }

    [Fact]
    public void AnIsolationRoomIsEnteredThroughItsLobbyAndAWardHasADirtyUtilityFor15Beds()
    {
        // An isolation room 3.7725 by 4.67 clear, 17.6 m², entered from the room beside it, a corridor.
        var (document, rooms, _, cuts) = Box(9000, 5000, new[] { 4000.0, 6000.0 }, "Isolation Room", "Corridor", "Dirty Utility");
        var (isolation, between) = (rooms[0], rooms[1]);
        Opening(document, cuts[0], 2500);
        var said = Said(document, isolation);
        Assert.Contains($"it is 17.6 m² - {Hbn} (3.1) gives a single-bed room 19.0 m², with its en-suite shower room's 4.5 m² beside it, 23.5 m² in all", said);
        Assert.Contains($"it is entered from Corridor 2, not through a lobby - {Hbn} (5.15, 4.36) asks an isolation suite a single-bed room, its en-suite shower room and a ventilated entrance lobby", said);
        Assert.Contains(said, each => each.StartsWith("there is no assisted bathroom or shower room", StringComparison.Ordinal) && each.Contains("(5.13)"));

        // The room beside it its lobby: met.
        between.Name = "Isolation Lobby";
        Assert.DoesNotContain(Said(document, isolation), each => each.Contains("(5.15, 4.36)"));

        // The isolation room a ward of 16 beds, not drawn: one dirty utility for 15 at most - two asked.
        isolation.Name = "Ward";
        isolation.OccupantCount = 16;
        Assert.Contains($"the storey's in-patient rooms hold 16 beds and it has 1 dirty utility room - {Hbn} (5.37, 4.69) asks one with bedpan processing for 15 beds at most: 2", Said(document, isolation));
        isolation.OccupantCount = 15;
        Assert.DoesNotContain(Said(document, isolation), each => each.Contains("(5.37, 4.69)"));
    }
}
