using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// Healthcare premises' sanitary spaces by Health Building Note 00-02, round 208: an independent wheelchair WC's length and open side (5.60,
/// 5.65), a semi-ambulant WC's width (5.52), nappy changing apart from the WCs (3.36, 3.38), an assisted WC's toilet 1150 clear on one side and its
/// basin (5.12, 5.14, 5.15, Figure 79), an assisted bath (2.18 to 2.20, Figure 9), level showers and shower rooms with WCs (4.3, 4.64), and staff changing
/// (3.3, 3.11, 3.14).
/// </summary>
[Collection("Wpf")]
public class SanitarySpacesTests
{
    private const string Hbn = "Health Building Note 00-02";

    /// <summary>A hospital storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(double length, double depth, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        foreach (var x in cuts) document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, depth), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 });

        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static void Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return SanitarySpaces.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void FittingsAreReadByTheirNames()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        Assert.True(SanitarySpaces.Tray(Type("Shower Tray - 900 x 900")));
        Assert.False(SanitarySpaces.Tray(Type("Shower - Level Access 1200 x 1200")));
        Assert.Equal(4, SanitarySpaces.Lockers(Type("Lockers - Bank of 4, 2 Tier")));
        Assert.Equal(0, SanitarySpaces.Lockers(Type("WC - Close Coupled")));
        Assert.True(SanitarySpaces.Adjustable(Type("Bath - Assisted, Variable Height 2400 x 800")));
        Assert.False(SanitarySpaces.Adjustable(Type("Bath - 1800 x 800")));
        Assert.True(SanitarySpaces.ChangingTable(Type("Nappy Changing Unit - 1200 x 700, with Steps")));
        Assert.True(SanitarySpaces.Assisted(new Room { Name = "Assisted WC" }));
        Assert.Equal((1.1, 0.75), (SanitarySpaces.Locker, SanitarySpaces.LockerMany));
    }

    [Fact]
    public void AWheelchairWcIsLongerAndWiderAPatientsWcWideEnoughAndNappiesChangedApart()
    {
        // A wheelchair WC 1575 by 2270 clear, its pan's centreline 500 off the wall: 1075 to the open side. A patients' WC 875 wide. A baby
        // change with a WC in it.
        var (document, rooms) = Box(4400, 2600, new[] { 1802.5, 2802.5 }, "Accessible WC", "Patient WC", "Baby Change");
        Place(document, "WC - Close Coupled", 665, 2095);
        Place(document, "WC - Close Coupled", 2302.5, 2095);
        Place(document, "WC - Close Coupled", 3300, 2095);
        Place(document, "Nappy Changing Unit - 1200 x 700, with Steps", 3600, 515);
        var said = Said(document, rooms[0]);
        Assert.Equal(2, said.Count);
        Assert.Contains($"it is 2270 long - {Hbn} (5.60) asks an independent wheelchair WC 2300 long, for 1600 clear in front of a 700 pan - 100 more than Approved Document M's 2200", said);
        Assert.Contains($"its WC's centreline is 1075 from the wall on its open side - {Hbn} (5.65) asks 1400 clear there for independent wheelchair transfer, room for nine wheelchair users in ten - Approved Document M's 1000 serves six in ten", said);
        Assert.Equal($"it is 875 wide - {Hbn} (5.52) asks a semi-ambulant WC 900 clear at least, 1000 preferred for walking aids", Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"it has nappy changing in a WC - {Hbn} (3.38) asks nappy changing apart from the WCs in healthcare premises, not Approved Document M's fold-down table in a WC (5.14d): a nappy changing room of its own", Assert.Single(Said(document, rooms[2])));

        // The wheelchair WC 1975 by 2370, 1475 to the open side; the patients' WC 975 wide; the baby change a room of its own with its table and basin: met.
        (document, rooms) = Box(5065, 2700, new[] { 2202.5, 3302.5 }, "Accessible WC", "Patient WC", "Baby Change");
        Place(document, "WC - Close Coupled", 665, 2195);
        Place(document, "WC - Close Coupled", 2752.5, 2195);
        Place(document, "Nappy Changing Unit - 1200 x 700, with Steps", 4100, 515);
        Place(document, "Basin - Wall Hung", 4600, 2325);
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));

        // Its basin gone: the baby change asks one.
        (document, rooms) = Box(5065, 2700, new[] { 2202.5, 3302.5 }, "Accessible WC", "Patient WC", "Baby Change");
        Place(document, "Nappy Changing Unit - 1200 x 700, with Steps", 4100, 515);
        Assert.Equal($"it has no wash-hand basin - {Hbn} (3.36) asks a nappy changing room a changing table, a seat, a wash-hand basin with sensor-operated taps and a bin for soiled nappies", Assert.Single(Said(document, rooms[2])));
    }

    [Fact]
    public void AnAssistedWcsToiletStandsClearOnOneSideAndAnAssistedBathInTheMiddle()
    {
        // An assisted WC 2475 wide, its pan in the corner 500 off the wall - 1975 clear on its other side, the hoist's 1150 and more - a
        // hand-rinse basin; an assisted bathroom 3135 by 3170, an ordinary bath against its wall - 0 and 2370 clear along its sides - and no basin.
        var (document, rooms) = Box(6065, 3500, new[] { 2702.5 }, "Assisted WC", "Assisted Bathroom");
        Place(document, "WC - Close Coupled", 665, 2995);
        Place(document, "Basin - Hand Rinse 400", 1500, 3210);
        Place(document, "Bath - 1800 x 800", 3800, 565);
        Assert.Equal($"it has only a hand-rinse basin - {Hbn} (5.12) asks a wheelchair wash-hand basin in an assisted WC; a hand-rinse basin by the toilet would be in the way of those assisting (5.12)",
            Assert.Single(Said(document, rooms[0])));
        var said = Said(document, rooms[1]);
        Assert.Equal(3, said.Count);
        Assert.Contains($"it has no wash-hand basin - {Hbn} (2.18) asks a wheelchair wash-hand basin in an assisted bathroom; a hand-rinse basin by the toilet would be in the way of those assisting (5.12)", said);
        Assert.Contains($"its bath is not one of adjustable height - {Hbn} (2.18, 2.19) asks an assisted bathroom a variable-height bath, 800 wide and 2400 long as laid out", said);
        Assert.Contains($"its bath has 2370 and 0 clear along its sides - {Hbn} (2.20, Figure 9) asks an assisted bath in the middle of the room: 1100 along one side for a hoist transfer, 800 along the other for staff to assist", said);

        // The pan in the middle, 1237.5 either side, a wheelchair basin; a variable-height bath 800 off one wall and 1570 off the other, a basin: met.
        (document, rooms) = Box(6065, 3500, new[] { 2702.5 }, "Assisted WC", "Assisted Bathroom");
        Place(document, "WC - Close Coupled", 1402.5, 2995);
        Place(document, "Basin - Wall Hung", 1402.5, 375);
        Place(document, "Bath - Assisted, Variable Height 2400 x 800", 4100, 1365);
        Place(document, "Basin - Wall Hung", 5600, 3125);
        Assert.Empty(Said(document, rooms[0]));
        Assert.Empty(Said(document, rooms[1]));

        // An assisted WC 2070 wide, its pan in the middle: 1035 either side, the 1150 on neither (5.14, 5.15, Figure 79).
        (document, rooms) = Box(2400, 3500, Array.Empty<double>(), "Assisted WC");
        Place(document, "WC - Close Coupled", 1200, 2995);
        Place(document, "Basin - Wall Hung", 1200, 375);
        Assert.Equal($"its WC's centreline is 1035 and 1035 from the nearest wall or fitting either side - {Hbn} (5.14, 5.15, Figure 79) asks an assisted WC's toilet 1150 clear at least on one side of its centreline - the basin side - for a mobile hoist and staff assisting (its ergonomic drawing shows 1400 either side)",
            Assert.Single(Said(document, rooms[0])));
    }

    [Fact]
    public void PatientsShowerOnALevelFloorWithAWcAndStaffChangeApartWithRoomForTheirLockers()
    {
        // A patients' shower on a tray with no WC; a staff changing room 3875 by 4670, 18.1 m², for 20 lockers - five banks of four - for men
        // and women alike, with no individual changing room.
        var (document, rooms) = Box(9000, 5000, new[] { 2002.5, 6002.5 }, "Patient Shower", "Staff Changing", "Store");
        Place(document, "Shower Tray - 900 x 900", 700, 4385);
        foreach (var (x, y) in new[] { (2700.0, 390.0), (3950, 390), (5200, 390), (2700, 4610), (3950, 4610) }) Place(document, "Lockers - Bank of 4, 2 Tier", x, y);
        var said = Said(document, rooms[0]);
        Assert.Equal(2, said.Count);
        Assert.Contains($"its shower stands on a tray - {Hbn} (4.3, 4.87) asks a level wet-floor shower in patient areas, a tray being a tripping hazard; trays only in staff and visitors' ambulant shower rooms", said);
        Assert.Contains($"it has a shower and no WC - {Hbn} (4.64) asks a shower room a toilet as well, for patients' privacy and dignity; one without only in staff areas", said);
        said = Said(document, rooms[1]);
        Assert.Equal(3, said.Count);
        Assert.Contains($"it is 18.1 m² for 20 lockers - {Hbn} (3.14) asks 1.10 m² a full-height locker up to 30, changing in the space between them: 22.0 m²", said);
        Assert.Contains($"its staff changing is for men and women alike - {Hbn} (3.3) asks separate changing facilities for male and female staff", said);
        Assert.Contains($"there is no individual changing room - {Hbn} (3.11, 3.13) asks one at least, besides the open changing between the lockers", said);

        // A level-access shower and a WC; men's changing 4875 by 4670, 22.8 m², for the 20 lockers, women's changing and an individual changing room: met.
        (document, rooms) = Box(15000, 5000, new[] { 2002.5, 7002.5, 12002.5, 13502.5 }, "Patient Shower Room", "Staff Changing - Men", "Staff Changing - Women", "Individual Changing", "Store");
        Place(document, "Shower - Level Access 1200 x 1200", 800, 4200);
        Place(document, "WC - Close Coupled", 1650, 1000);
        foreach (var (x, y) in new[] { (2700.0, 390.0), (3950, 390), (5200, 390), (2700, 4610), (3950, 4610) }) Place(document, "Lockers - Bank of 4, 2 Tier", x, y);
        Assert.All(rooms, room => Assert.Empty(Said(document, room)));

        // Only the men's: none for women.
        (document, rooms) = Box(12000, 5000, new[] { 2002.5, 7002.5, 8502.5 }, "Store", "Staff Changing - Men", "Individual Changing", "Office");
        Assert.Equal($"there is staff changing for men and none for women - {Hbn} (3.3) asks separate changing facilities for male and female staff", Assert.Single(Said(document, rooms[1])));
    }
}
