using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's medical gas pipeline system by Health Technical Memorandum 02-01 Part A, round 209: terminal units by Table 1 (3.1),
/// their mounting heights (3.21) and in a bathroom (3.6), critical care's on both sides of the bed (3.13), area valve service units and their
/// alarms (3.58, 3.65, 3.66, Table 1), and a main cylinder store's and a manifold room's doors (17.46, 17.68, 17.83, 17.89).
/// </summary>
[Collection("Wpf")]
public class MedicalGasesTests
{
    private const string Htm = "Health Technical Memorandum 02-01 Part A";
    private const string Bed = "Hospital Bed - 1000 x 2370";
    private const string Oxygen = "Medical Gas Terminal Unit - Oxygen", Air = "Medical Gas Terminal Unit - Medical Air 400 kPa", Surgical = "Medical Gas Terminal Unit - Surgical Air 700 kPa",
        Vacuum = "Medical Gas Terminal Unit - Vacuum", Scavenging = "Medical Gas Terminal Unit - AGSS", Valve = "Medical Gas Area Valve Service Unit - 4 Gas", Alarm = "Medical Gas Area Alarm Panel";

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

    private static void Place(BimDocument document, string type, double x, double y, double? elevation = null)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = elevation ?? family.DefaultElevation });
    }

    private static void Door(BimDocument document, Wall wall, string type, double along, bool outwards) =>
        document.Add(new Door { HostWallId = wall.Id, DistanceAlongWall = along, LevelId = wall.LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id, FlipFacing = outwards });

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return MedicalGases.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void GasesAreReadByTheirNamesAndRoomsByTable1()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        Assert.Equal(MedicalGas.Oxygen, MedicalGases.GasOf(Type(Oxygen)));
        Assert.Equal(MedicalGas.MedicalAir, MedicalGases.GasOf(Type(Air)));
        Assert.Equal(MedicalGas.SurgicalAir, MedicalGases.GasOf(Type(Surgical)));
        Assert.Equal(MedicalGas.Vacuum, MedicalGases.GasOf(Type(Vacuum)));
        Assert.Equal(MedicalGas.Scavenging, MedicalGases.GasOf(Type(Scavenging)));
        Assert.Null(MedicalGases.GasOf(Type(Valve)));
        Assert.True(MedicalGases.Valve(Type(Valve)));
        Assert.True(MedicalGases.Alarm(Type(Alarm)));
        Assert.All(new[] { Oxygen, Air, Surgical, Vacuum, Scavenging }, name => Assert.Equal("Pr_70_55_51_52", Type(name).ClassificationCode));
        Assert.Equal("Pr_65_54_33_55", Type(Valve).ClassificationCode);
        Assert.Equal("Pr_75_50_51_52", Type(Alarm).ClassificationCode);

        int[]? Units(string name) => MedicalGases.ProvisionOf(new Room { Name = name })?.Units;
        Assert.Equal(new[] { 4, 0, 2, 0, 4, 0 }, Units("ICU Bay"));
        Assert.Equal(new[] { 1, 0, 0, 0, 1, 0 }, Units("Ward 3 Bay A"));
        Assert.Equal(new[] { 4, 0, 4, 2, 4, 2 }, Units("Operating Theatre 1"));
        Assert.Equal(new[] { 2, 0, 2, 2, 2, 2 }, Units("Day Case Theatre"));
        Assert.Equal(new[] { 1, 0, 1, 0, 1, 1 }, Units("Anaesthetic Room"));
        Assert.Equal(new[] { 2, 0, 2, 0, 2, 0 }, Units("Theatre Recovery"));
        Assert.Equal(new[] { 1, 0, 0, 0, 1, 0 }, Units("MRI Scanner"));
        Assert.Null(Units("MRI Control Room"));
        Assert.Null(Units("Theatre Store"));
        Assert.Null(Units("Consulting Room"));

        // A ward bay with no terminal units drawn anywhere: said once.
        var (ward, rooms, _) = Box(6000, 6000, Array.Empty<double>(), "Ward Bay");
        Assert.Equal($"no medical gas terminal units are drawn - {Htm} (3.1, Table 1) gives an in-patient bed space 1 oxygen and 1 vacuum terminal units, and each room or space of a kind it lists its own", Assert.Single(Said(ward, rooms[0])));
    }

    [Fact]
    public void ABedSpaceHasItsTerminalUnitsCriticalCaresOnBothSidesAndTheStoreyItsValves()
    {
        // A ward bay of two beds, units for one; a critical care bay of one bed, two oxygen units on its right, one of them 300 up; no AVSU.
        var (document, rooms, _) = Box(12000, 6000, new[] { 6002.5 }, "Ward Bay", "ICU Bay");
        Place(document, Bed, 1800, 4500);
        Place(document, Bed, 4300, 4500);
        Place(document, Oxygen, 1700, 5805);
        Place(document, Vacuum, 1900, 5805);
        Place(document, Bed, 8950, 4300);
        Place(document, Oxygen, 9600, 5805);
        Place(document, Oxygen, 9750, 5805, 300);
        var said = Said(document, rooms[0]);
        Assert.Equal(2, said.Count);
        Assert.Contains($"its terminal units come to 1 oxygen of 2 and 1 vacuum of 2 - {Htm} (3.1, Table 1) gives an in-patient bed space 1 oxygen and 1 vacuum terminal units, 2 bed spaces here", said);
        Assert.Contains($"there is no area valve service unit on its storey - {Htm} (3.65, 3.68) asks the terminal units of each department and kind of room isolated by an AVSU, a set on each floor", said);
        said = Said(document, rooms[1]);
        Assert.Equal(3, said.Count);
        Assert.Contains($"its terminal units come to 2 oxygen of 4, 0 medical air of 2 and 0 vacuum of 4 - {Htm} (3.1, Table 1) gives a critical care bed space 4 oxygen, 2 medical air and 4 vacuum terminal units", said);
        Assert.Contains($"its oxygen terminal unit is 360 above the floor - {Htm} (3.21, Figure 2) mounts terminal units 900 to 1600 above the finished floor", said);
        Assert.Contains($"the terminal units of its bed are all on one side of it - {Htm} (3.13) asks critical care's terminal units on both sides of the bed, from its A and B circuits", said);

        // Each ward bed its oxygen and vacuum; the critical care bed 4, 2 and 4 either side of it; 3 AVSU sets - 1 for the ward's 2 beds, 2 for
        // critical care's 1 - and an alarm: met. Two sets only: short of 3.
        (document, rooms, _) = Box(12000, 6000, new[] { 6002.5 }, "Ward Bay", "ICU Bay");
        Place(document, Bed, 1800, 4500);
        Place(document, Bed, 4300, 4500);
        foreach (var x in new[] { 1700.0, 4200 }) Place(document, Oxygen, x, 5805);
        foreach (var x in new[] { 1900.0, 4400 }) Place(document, Vacuum, x, 5805);
        Place(document, Bed, 8950, 4300);
        foreach (var x in new[] { 7700.0, 7850, 10050, 10200 }) Place(document, Oxygen, x, 5805);
        foreach (var x in new[] { 8000.0, 9900 }) Place(document, Air, x, 5805);
        foreach (var x in new[] { 8150.0, 8300, 9600, 9750 }) Place(document, Vacuum, x, 5805);
        foreach (var x in new[] { 1000.0, 2000 }) Place(document, Valve, x, 225);
        Place(document, Alarm, 4000, 195);
        Assert.Equal($"there are 2 area valve service units on its storey for 2 in-patient beds and 1 critical care bed - {Htm} (Table 1) gives a set for each 30 ward beds and two for each 6 critical care beds, on dual circuits: 3", Assert.Single(Said(document, rooms[0])));
        Assert.Empty(Said(document, rooms[1]));
        Place(document, Valve, 3000, 225);
        Assert.Empty(Said(document, rooms[0]));
    }

    [Fact]
    public void ABathroomsUnitIsHighAndClearOfTheBathATheatreFullyFittedAndTheGasStoresOpenOutside()
    {
        // An assisted bathroom's oxygen unit 1160 up and 260 from the bath; a theatre with none, its AVSU 600 up, no alarm on the storey; a main
        // cylinder store with a single door opening in; a manifold room with no door out.
        var (document, rooms, south) = Box(14000, 5000, new[] { 3002.5, 8002.5, 11002.5 }, "Assisted Bathroom", "Operating Theatre", "Main Cylinder Store", "Manifold Room");
        Place(document, "Bath - 1800 x 800", 1100, 600);
        Place(document, Oxygen, 2300, 195, 1100);
        Place(document, Valve, 5000, 225, 600);
        Door(document, south, "Single - 1000 x 2100", 9500, false);
        var said = Said(document, rooms[0]);
        Assert.Equal(3, said.Count);
        Assert.Contains($"its oxygen terminal unit is 1160 above the floor - {Htm} (3.6) mounts one in a bathroom 1400 to 1600 high, 600 at least from any bath or shower and not over a sink", said);
        Assert.Contains($"its oxygen terminal unit is 260 from the bath - {Htm} (3.6) keeps one in a bathroom 600 at least from any bath or shower", said);
        Assert.Contains($"there is no medical gas alarm panel on its storey - {Htm} (3.66, Table 1) asks a local alarm for each area valve service unit", said);
        said = Said(document, rooms[1]);
        Assert.Equal(2, said.Count);
        Assert.Contains($"its terminal units come to 0 oxygen of 4, 0 medical air of 4, 0 surgical air of 2, 0 vacuum of 4 and 0 anaesthetic gas scavenging of 2 - {Htm} (3.1, Table 1) gives an acute operating theatre 4 oxygen, 4 medical air, 2 surgical air, 4 vacuum and 2 anaesthetic gas scavenging terminal units", said);
        Assert.Contains($"its area valve service unit runs from 600 to 1050 above the floor - {Htm} (3.58) mounts AVSUs between 1000 and 1800, to be worked without stooping or overreaching", said);
        Assert.Equal($"its door to the outside is not a pair opening outwards - {Htm} (17.46) asks a main cylinder store double doors that open outwards, kept clear outside", Assert.Single(Said(document, rooms[2])));
        Assert.Equal($"it has no door straight to the outside - {Htm} (17.89) asks a manifold room an entrance opening directly to the outside, not through corridors or other rooms", Assert.Single(Said(document, rooms[3])));

        // The unit 1440 up on the far wall, 870 from the bath; the theatre's 16 units, its AVSU 1150 up, an alarm; double doors opening out: met.
        (document, rooms, south) = Box(14000, 5000, new[] { 3002.5, 8002.5, 11002.5 }, "Assisted Bathroom", "Operating Theatre", "Main Cylinder Store", "Manifold Room");
        Place(document, "Bath - 1800 x 800", 1100, 600);
        Place(document, Oxygen, 2910, 3000, 1440);
        var x = 3400.0;
        foreach (var (type, count) in new[] { (Oxygen, 4), (Air, 4), (Surgical, 2), (Vacuum, 4), (Scavenging, 2) })
            for (var i = 0; i < count; i++, x += 150) Place(document, type, x, 4805);
        Place(document, Valve, 5000, 225);
        Place(document, Alarm, 6000, 195);
        Door(document, south, "Double - 1800 x 2100", 9500, true);
        Door(document, south, "Double - 1800 x 2100", 12500, true);
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));
    }
}
