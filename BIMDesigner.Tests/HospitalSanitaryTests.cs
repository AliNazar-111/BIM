using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's WCs, basins' fittings, baths and showers by Health Building Note 00-10 Part C (2013), round 218: hospital pattern
/// WCs, back-to-wall or wall-hung, flushing 6 litres at most (2.65), their pans 520 to 550 mm long or 700 for assisted use (2.63) and their
/// seats 475 to 480 mm high for adults (2.64); an ambulant basin projecting 250 mm beyond a fitting above it (2.56) and its dispensers within a
/// 750 mm zone centred on it (2.57); an unassisted bath 700 wide and 1700 long (2.72, 2.73); no electric shower (2.80).
/// </summary>
[Collection("Wpf")]
public class HospitalSanitaryTests
{
    private const string Hbn = "Health Building Note 00-10 Part C";

    /// <summary>A hospital storey's run of rooms 4 m wide and 5 m deep in the 330 brick, cut by 125 partitions; the north wall's inner face at y 4835.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        var (length, depth) = (4000.0 * names.Length, 5000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level, UnconnectedHeight = 3000 });
        for (var i = 1; i < names.Length; i++) document.Add(new Wall { Start = new Point2D(4000 * i, 0), End = new Point2D(4000 * i, depth), TypeId = inside.Id, LevelId = level, UnconnectedHeight = 3000 });
        var rooms = names.Select((name, i) => new Room { LevelId = level, Location = new Point2D(4000 * i + 2000, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);

    private static ComponentType Copy(BimDocument document, string name, string copy, Action<ComponentType> set)
    {
        var type = Type(document, name).Duplicate(copy);
        set(type);
        document.AddType(type);
        return type;
    }

    /// <summary>A fitting against the north wall, its back on the wall's face: its middle at x and half its depth off the wall.</summary>
    private static Component Put(BimDocument document, ComponentType type, double x, double? elevation = null)
    {
        var piece = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, 4835 - type.Depth / 2), Elevation = elevation ?? type.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return SanitaryAssemblies.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void WcsAreHospitalPatternTheirPansAndSeatsTheRightSizeAndTheirFlushesSmall()
    {
        var (document, rooms) = Box("Patient WC", "Assisted WC", "Staff WC", "Children's WC", "Accessible WC");
        var hospital = Type(document, "WC - Back to Wall, Hospital Pattern, Rimless 550");
        Assert.True(SanitaryAssemblies.HospitalPattern(hospital) && SanitaryAssemblies.HospitalPattern(Type(document, "WC - Wall Hung")));
        Assert.False(SanitaryAssemblies.HospitalPattern(Type(document, "WC - Close Coupled")));
        var heavy = Copy(document, "WC - Wall Hung", "WC - Wall Hung, 7.5 Litre", type => (type.FlushVolume, type.PartFlushVolume) = (7.5, 6));

        // A close-coupled WC, its seat 420; a 550 pan in an assisted WC; a wall-hung WC, its seat 420; a 7.5 litre one for children; a
        // close-coupled one in the accessible WC - its seat and pan left to Approved Document M.
        var patient = Put(document, Type(document, "WC - Close Coupled"), 2000);
        Put(document, hospital, 6000);
        Put(document, Type(document, "WC - Wall Hung"), 10000);
        Put(document, heavy, 14000);
        var accessible = Put(document, Type(document, "WC - Close Coupled, 480 Seat"), 18000);
        const string closeCoupled = " is close-coupled, its cistern on show - " + Hbn + " (2.65) asks hospital pattern WCs, rimless wash-down pans back-to-wall or wall-hung, "
            + "their cisterns and services concealed";
        Assert.Equal(new[]
        {
            "its WC, WC - Close Coupled," + closeCoupled,
            $"its WC, WC - Close Coupled, has its seat 420 mm high - {Hbn} (2.64) recommends a single toilet height of 475 to 480 mm for adult users"
        }, Said(document, rooms[0]));
        Assert.Equal($"its WC, WC - Back to Wall, Hospital Pattern, Rimless 550, has a pan 550 mm long - {Hbn} (2.63) recommends 700 mm for wheelchair and assisted use",
            Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"its WC, WC - Wall Hung, has its seat 420 mm high - {Hbn} (2.64) recommends a single toilet height of 475 to 480 mm for adult users", Assert.Single(Said(document, rooms[2])));
        Assert.Equal(new[]
        {
            $"its WC, WC - Wall Hung, 7.5 Litre, flushes 7.5 litres - {Hbn} (2.65) asks no more than 6 litres full flush",
            $"its WC's smaller flush, 6 litres, is more than two-thirds of its full 7.5 - {Hbn} (2.65) asks a dual flush's smaller volume two-thirds of the full one at most"
        }, Said(document, rooms[3]));
        Assert.Equal("its WC, WC - Close Coupled, 480 Seat," + closeCoupled, Assert.Single(Said(document, rooms[4])));

        // Hospital pattern WCs, their seats 478: a wall-hung one for the patient, a 750 back-to-wall pan for the accessible WC.
        patient.TypeId = Type(document, "WC - Wall Hung, Hospital Pattern, Rimless 550").Id;
        accessible.TypeId = Type(document, "WC - Back to Wall, Hospital Pattern, Rimless 750, 480 Seat").Id;
        Assert.Empty(Said(document, rooms[0]));
        Assert.Empty(Said(document, rooms[4]));
    }

    [Fact]
    public void AnAmbulantBasinProjectsBeyondTheFittingsAboveItAndHasItsDispensersWithinReach()
    {
        var (document, rooms) = Box("Consulting Room");
        // A clinical basin, 400 deep, its rim at 790; a hand dryer above it, 180 deep; a towel dispenser 600 to the side of its middle.
        var basin = Type(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow");
        Put(document, basin, 2000, 540);
        var dryer = Put(document, Type(document, "Hand Dryer - Wall Mounted"), 2000);
        var towels = Put(document, Type(document, "Paper Towel Dispenser"), 2600);
        Assert.Equal(new[]
        {
            $"its basin, {basin.Name}, projects 220 mm beyond Hand Dryer - Wall Mounted above it - {Hbn} (2.56) asks an ambulant basin to project 250 mm at least beyond any fitting "
            + "above it, up to 1800 mm, so tall users bending over it do not hit their heads",
            $"its Paper Towel Dispenser is 600 mm from the middle of its basin - {Hbn} (2.57) asks an ambulant basin's fittings within a 750 mm zone centred on it, for comfortable reach"
        }, Said(document, rooms[0]));

        // The towels over the basin, 300 off its middle - 280 short of its front edge; the dryer 1600 along the wall, clear of it.
        towels.Location = towels.Location + new Vector2D(-300, 0);
        dryer.Location = dryer.Location + new Vector2D(-1600, 0);
        Assert.Empty(Said(document, rooms[0]));
        // Above 1800 a fitting is clear of a tall user's head.
        dryer.Location = dryer.Location + new Vector2D(1600, 0);
        dryer.Elevation = 1850;
        Assert.Empty(Said(document, rooms[0]));
    }

    [Fact]
    public void AnUnassistedBathIs700By1700AndNoShowerIsElectric()
    {
        var (document, rooms) = Box("Patient Bathroom", "Assisted Bathroom", "Shower Room");
        var narrow = Copy(document, "Bath - 1700 x 700", "Bath - 1600 x 650", type => (type.Width, type.Depth) = (1600, 650));
        var bath = Put(document, narrow, 2000);
        Put(document, Type(document, "Bath - Assisted, Variable Height 2400 x 800"), 6000);
        var shower = Put(document, Type(document, "Shower - Electric 9.5 kW"), 10000);
        Assert.Equal($"its bath, Bath - 1600 x 650, is 1600 by 650 mm - {Hbn} (2.72, 2.73) finds a bath 700 to 800 mm wide and 1700 mm long suitable for all unassisted use, a narrower one restrictive for larger adults - its inside 600 mm wide at the least",
            Assert.Single(Said(document, rooms[0])));
        Assert.Empty(Said(document, rooms[1]));
        Assert.Equal($"its shower, Shower - Electric 9.5 kW, is electric - {Hbn} (2.80) asks a concealed, wall-mounted TMV3-approved thermostatic mixing valve in all showers",
            Assert.Single(Said(document, rooms[2])));

        bath.TypeId = Type(document, "Bath - 1700 x 700").Id;
        shower.TypeId = Type(document, "Shower - Level Access 1200 x 1200").Id;
        Assert.Empty(Said(document, rooms[0]));
        Assert.Empty(Said(document, rooms[2]));
    }
}
