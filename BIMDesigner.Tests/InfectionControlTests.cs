using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's infection prevention and control by Health Building Note 00-09, round 210: clinical wash-hand basins (3.30 to
/// 3.32), carpets (3.82), hot-air hand dryers (3.60, 3.99), a treatment room's, dirty utility's, cleaners' room's and ward kitchen's fittings
/// (3.72, 3.81, 3.89, 3.147), the emergency department's isolation room (3.21), waste holds (3.155) and equipment stores (3.103).
/// </summary>
[Collection("Wpf")]
public class InfectionControlTests
{
    private const string Hbn = "Health Building Note 00-09";

    /// <summary>A hospital storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Cuts) Box(double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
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
        return (document, rooms, parts);
    }

    private static void Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return InfectionControl.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void FittingsAndRoomsAreReadByTheirNames()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        Assert.True(InfectionControl.ClinicalBasin(Type("Basin - Clinical Wash-Hand 500, No Plug or Overflow")));
        Assert.False(InfectionControl.ClinicalBasin(Type("Basin - Wall Hung")));
        Assert.True(InfectionControl.Disposal(Type("Slop Hopper - Hospital Pattern 500 x 550")));
        Assert.True(InfectionControl.Disposal(Type("Macerator - Pulp Disposal 450 x 600")));
        Assert.True(InfectionControl.Janitorial(Type("Janitorial Sink - Floor Standing 600 x 500")));
        Assert.True(InfectionControl.HotAir(Type("Hand Dryer - Wall Mounted")));
        Assert.False(InfectionControl.HotAir(Type("Paper Towel Dispenser")));
        Assert.Equal("Pr_40_20_96_35", Type("Basin - Clinical Wash-Hand 500, No Plug or Overflow").ClassificationCode);
        Assert.Equal("Pr_40_20_96_95", Type("Basin - Hand Rinse 400").ClassificationCode);
        Assert.Equal("Pr_40_20_93_37", Type("Slop Hopper - Hospital Pattern 500 x 550").ClassificationCode);
        Assert.Equal("Pr_40_20_96_44", Type("Janitorial Sink - Floor Standing 600 x 500").ClassificationCode);
        Assert.All(new[] { "Treatment Room", "Dirty Utility", "Consulting Room", "Ward Bay", "ICU Bay" }, name => Assert.True(InfectionControl.Clinical(new Room { Name = name })));
        Assert.All(new[] { "Office", "Ward Kitchen", "Linen Store" }, name => Assert.False(InfectionControl.Clinical(new Room { Name = name })));
    }

    [Fact]
    public void ClinicalRoomsUtilitiesCleanersAndKitchensHaveTheirFittingsAndFloors()
    {
        // A carpeted treatment room with a plain basin and a hot-air dryer; a dirty utility with only its clinical basin; a bare cleaners' room; a
        // ward kitchen with a sink and no basin.
        var (document, rooms, _) = Box(14000, 4000, new[] { 4002.5, 8002.5, 10502.5 }, "Treatment Room", "Dirty Utility", "Cleaners' Room", "Ward Kitchen");
        rooms[0].FloorFinish = "Carpet Tiles";
        Place(document, "Basin - Wall Hung", 2000, 3625);
        Place(document, "Hand Dryer - Wall Mounted", 3000, 3745);
        Place(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 6000, 3635);
        Place(document, "Sink Unit - 1000", 12000, 3535);
        var said = Said(document, rooms[0]);
        Assert.Equal(4, said.Count);
        Assert.Contains($"its basin, Basin - Wall Hung, is not a clinical wash-hand basin - {Hbn} (3.30 to 3.32) asks clinical wash-hand basins wall-mounted with concealed fixings, with no plug, no recess for one and no overflow", said);
        Assert.Contains($"its floor is Carpet Tiles - {Hbn} (3.82, 3.92, 3.115) asks no carpet where body fluids may be spilt or the floor is wet: a sealed, impervious floor, coved to the walls (3.110)", said);
        Assert.Contains($"it has a hot-air hand dryer - {Hbn} (3.60) asks none in clinical areas, being noisy and disturbing the air: paper towels", said);
        Assert.Contains($"it has no clinical wash-hand basin - {Hbn} (3.81) asks a treatment room one", said);
        Assert.Equal($"it has no slop hopper or macerator, and no sink for washing equipment - {Hbn} (3.72) asks a dirty utility a clinical wash-hand basin, a slop hopper for body fluids and a separate sink for decontaminating equipment", Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"it has no janitorial unit or sink with a slop hopper, and no wash-hand basin - {Hbn} (3.89) asks a cleaners' room a sink and a slop hopper or a janitorial unit, reached freely, as well as a wash-hand basin", Assert.Single(Said(document, rooms[2])));
        Assert.Equal($"it has a sink and no wash-hand basin - {Hbn} (3.147) asks a ward kitchen a separate wash-hand basin for its staff, with non-touch taps, liquid soap and paper towels", Assert.Single(Said(document, rooms[3])));

        // A sheet vinyl floor, a clinical basin and paper towels; the utility's slop hopper and sink; the cleaners' janitorial sink and basin; the
        // kitchen's basin: met.
        (document, rooms, _) = Box(14000, 4000, new[] { 4002.5, 8002.5, 10502.5 }, "Treatment Room", "Dirty Utility", "Cleaners' Room", "Ward Kitchen");
        rooms[0].FloorFinish = "Sheet Vinyl, Coved";
        Place(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 2000, 3635);
        Place(document, "Paper Towel Dispenser", 3000, 3715);
        Place(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 6000, 3635);
        Place(document, "Slop Hopper - Hospital Pattern 500 x 550", 5000, 440);
        Place(document, "Sink Unit - 1000", 7000, 465);
        Place(document, "Janitorial Sink - Floor Standing 600 x 500", 9200, 415);
        Place(document, "Basin - Wall Hung", 9200, 3625);
        Place(document, "Sink Unit - 1000", 12000, 3535);
        Place(document, "Basin - Wall Hung", 13300, 3625);
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));
    }

    [Fact]
    public void AWardHasItsWasteHoldAndEquipmentStoreQuietEnSuitesAndTheEmergencyDepartmentAnIsolationRoom()
    {
        // A ward bay with its en-suite, a hot-air dryer in it, off the bay; an emergency department's majors; no disposal hold, equipment store
        // or isolation room.
        var (document, rooms, cuts) = Box(14000, 5000, new[] { 6002.5, 8502.5 }, "Ward Bay", "En-suite", "A&E Majors");
        Place(document, "Hospital Bed - 1000 x 2370", 2500, 3500);
        Place(document, "WC - Close Coupled", 7250, 4495);
        Place(document, "Hand Dryer - Wall Mounted", 8380, 2000);
        document.Add(new Door { HostWallId = cuts[0].Id, DistanceAlongWall = 1500, LevelId = cuts[0].LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 1000 x 2100").Id });
        var said = Said(document, rooms[0]);
        Assert.Equal(2, said.Count);
        Assert.Contains($"there is no disposal hold on its storey - {Hbn} (3.155) asks secure storage for waste at the entrance to each ward, reached from the ward and the hospital corridor", said);
        Assert.Contains($"there is no store for large equipment - {Hbn} (3.103) asks one for beds, mattresses, hoists, wheelchairs and trolleys not in use, kept out of the clinical areas", said);
        Assert.Equal($"it has a hot-air hand dryer and opens off the Ward Bay - {Hbn} (3.99) asks none in or beside where patients may be sleeping: paper towels", Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"the emergency department has no isolation room - {Hbn} (3.21) asks a dedicated room for patients with a known or suspected infectious disease, under negative pressure with an en-suite where airborne isolation is needed", Assert.Single(Said(document, rooms[2])));

        // Paper towels in the en-suite; a disposal hold, an equipment store and an isolation room beside: met.
        (document, rooms, cuts) = Box(20000, 5000, new[] { 6002.5, 8502.5, 14002.5, 16002.5, 18002.5 }, "Ward Bay", "En-suite", "A&E Majors", "Disposal Hold", "Equipment Store", "Isolation Room");
        Place(document, "Hospital Bed - 1000 x 2370", 2500, 3500);
        Place(document, "WC - Close Coupled", 7250, 4495);
        Place(document, "Paper Towel Dispenser", 8380, 2000);
        document.Add(new Door { HostWallId = cuts[0].Id, DistanceAlongWall = 1500, LevelId = cuts[0].LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 1000 x 2100").Id });
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));
    }
}
