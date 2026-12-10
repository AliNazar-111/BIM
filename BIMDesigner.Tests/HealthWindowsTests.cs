using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's basins and windows by Health Building Note 00-10 Parts C and D, round 213: a basin's rim 780 to 800 mm for ambulant
/// users or 680 to 700 mm for wheelchair users, an assisted space's a wheelchair or adjustable-height basin, an accessible WC's left to Approved
/// Document M (Part C 2.51 to 2.55); an operating theatre's and an isolation room's windows unopenable, their trickle vents sealed (Part D 3.15
/// Note), a window that opens in a room patients use above the ground floor held by a restrictor (3.25 to 3.27), PAS 24 where medicines or
/// cash are kept (3.24).
/// </summary>
[Collection("Wpf")]
public class HealthWindowsTests
{
    private const string PartC = "Health Building Note 00-10 Part C", PartD = "Health Building Note 00-10 Part D";

    private static BimDocument Hospital()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        return document;
    }

    /// <summary>A storey's run of rooms 20 m long and 5 m deep, starting at y, in the 330 brick, cut across by 125 partitions every 4 m, a room named in each.</summary>
    private static (List<Room> Rooms, Wall South) Box(BimDocument document, Level level, double y, params string[] names)
    {
        var (length, depth) = (4000.0 * names.Length, 5000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, y), new Point2D(length, y), new Point2D(length, y + depth), new Point2D(0, y + depth) };
        var walls = new List<Wall>();
        for (var i = 0; i < 4; i++)
        {
            var wall = new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level.Id, UnconnectedHeight = 3000 };
            document.Add(wall);
            walls.Add(wall);
        }

        for (var i = 1; i < names.Length; i++)
            document.Add(new Wall { Start = new Point2D(4000 * i, y), End = new Point2D(4000 * i, y + depth), TypeId = inside.Id, LevelId = level.Id, UnconnectedHeight = 3000 });
        var rooms = names.Select((name, i) => new Room { LevelId = level.Id, Location = new Point2D(4000 * i + 2000, y + depth / 2), Name = name, Number = $"{level.Name[0]}{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (rooms, walls[0]);
    }

    private static void Place(BimDocument document, ComponentType type, double x, double y, double? elevation = null) =>
        document.Add(new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = elevation ?? type.DefaultElevation });

    private static void Glaze(BimDocument document, Wall wall, WindowType type, double along) =>
        document.Add(new Window { HostWallId = wall.Id, TypeId = type.Id, LevelId = wall.LevelId, DistanceAlongWall = along, SillHeight = 900 });

    private static WindowType Copy(BimDocument document, string name, string copy, Action<WindowType> set)
    {
        var type = document.TypesOf<WindowType>().First(each => each.Name == name).Duplicate(copy);
        set(type);
        document.AddType(type);
        return type;
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return SanitaryAssemblies.Problems(document).Concat(HealthWindows.Problems(document)).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void BasinsRoomsAndWindowsAreReadAsWritten()
    {
        var document = Hospital();
        ComponentType Basin(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        Assert.True(SanitaryAssemblies.Ambulant(780) && SanitaryAssemblies.Ambulant(800) && !SanitaryAssemblies.Ambulant(801));
        Assert.True(SanitaryAssemblies.Wheelchair(680) && SanitaryAssemblies.Wheelchair(700) && !SanitaryAssemblies.Wheelchair(720));
        Assert.False(SanitaryAssemblies.Adjustable(Basin("Basin - Wall Hung")));
        Assert.True(SanitaryAssemblies.Adjustable(Basin("Basin - Wall Hung").Duplicate("Basin - Adjustable Height, Two-Height")));
        Assert.True(HealthWindows.Theatre(new Room { Name = "Operating Theatre 1" }) && HealthWindows.Theatre(new Room { Name = "Theatre 2" }));
        Assert.All(new[] { "Lecture Theatre", "Theatre Anaesthetic Room", "Theatre Store", "Theatre Recovery" }, name => Assert.False(HealthWindows.Theatre(new Room { Name = name })));
        Assert.False(HealthWindows.Isolation(new Room { Name = "Isolation Room 3" }));
        Assert.True(HealthWindows.Isolation(new Room { Name = "Isolation Room 3 (PPVL)" }) && HealthWindows.Isolation(new Room { Name = "Negative Pressure Isolation Room" }));
        Assert.False(HealthWindows.Isolation(new Room { Name = "Isolation Lobby" }));
        Assert.All(new[] { "Pharmacy", "Controlled Drug Store", "Medicines Room", "Cash Office" }, name => Assert.True(HealthWindows.Secure(new Room { Name = name })));
        Assert.False(HealthWindows.Secure(new Room { Name = "Nuclear Medicines Hot Lab" }));
        var fixedLight = document.TypesOf<WindowType>().First(each => each.Name == "Fixed Light - 600 x 600");
        Assert.False(WindowLights.Opens(fixedLight));
        Assert.True(WindowLights.Opens(document.TypesOf<WindowType>().First(each => each.Name == "Casement - 1200 x 1200")));
        fixedLight.Security = "PAS 24:2016";
        Assert.True(HealthWindows.Pas24(fixedLight));
        fixedLight.Security = "LPS 1175 SR2";
        Assert.True(HealthWindows.Pas24(fixedLight));
        fixedLight.Security = "Secured by Design";
        Assert.False(HealthWindows.Pas24(fixedLight));
        // Not a healthcare building: nothing.
        document.ProjectInformation.BuildingType = "Office";
        Assert.Empty(HealthWindows.Problems(document));
        Assert.Empty(SanitaryAssemblies.Problems(document));
    }

    [Fact]
    public void ABasinsRimIsAmbulantOrWheelchairAndAnAssistedSpacesIsLowOrAdjustable()
    {
        var document = Hospital();
        var (rooms, _) = Box(document, document.Levels[0], 0, "Consulting Room", "Assisted Bathroom", "Accessible WC", "Patient WC");
        ComponentType Type(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        var (wallHung, clinical, finger) = (Type("Basin - Wall Hung"), Type("Basin - Clinical Wash-Hand 500, No Plug or Overflow"), Type("Basin - Finger Rinse 350"));
        Assert.Equal(850, wallHung.DefaultElevation + wallHung.Height);
        var adjustable = wallHung.Duplicate("Basin - Adjustable Height");
        document.AddType(adjustable);

        Place(document, wallHung, 1000, 4600);
        Place(document, clinical, 3000, 4600, 540);
        Place(document, wallHung, 5000, 4600, 490);
        Place(document, adjustable, 7000, 4600);
        Place(document, wallHung, 10000, 4600);
        Place(document, Type("WC - Back to Wall, Hospital Pattern, Rimless 750, 480 Seat"), 11000, 4500);
        Place(document, wallHung, 13000, 4600, 390);
        Place(document, finger, 15000, 4600);

        Assert.Equal($"its basin, Basin - Wall Hung, has its rim 850 mm high - {PartC} (2.54) asks 780 to 800 mm for ambulant and semi-ambulant users, or 680 to 700 mm for wheelchair and seated users",
            Assert.Single(Said(document, rooms[0])));
        Assert.Equal($"its basin, Basin - Wall Hung, has its rim 790 mm high and is not adjustable - {PartC} (2.55) asks an assisted space a wheelchair basin, its rim 680 to 700 mm high (2.54), or an adjustable-height one",
            Assert.Single(Said(document, rooms[1])));
        // An accessible WC's basin is Approved Document M's, its rim 720 to 740 mm (2.51, 2.52).
        Assert.Empty(Said(document, rooms[2]));
        // A wheelchair basin at 690 is one of the two heights; a finger-rinse basin at 730 is neither.
        Assert.Equal($"its basin, Basin - Finger Rinse 350, has its rim 730 mm high - {PartC} (2.54) asks 780 to 800 mm for ambulant and semi-ambulant users, or 680 to 700 mm for wheelchair and seated users",
            Assert.Single(Said(document, rooms[3])));
    }

    [Fact]
    public void TheatresAreSealedPatientsWindowsUpstairsRestrictedAndPharmaciesToPas24()
    {
        var document = Hospital();
        var (upstairs, south) = Box(document, document.Levels[1], 0, "Operating Theatre 1", "Isolation Room 2 (PPVL)", "Ward Bay A", "Ward Bay B", "Pharmacy");
        var (downstairs, front) = Box(document, document.Levels[0], 0, "Ward Bay C");
        var casement = document.TypesOf<WindowType>().First(each => each.Name == "Casement - 1200 x 1200");
        casement.TrickleVent = 0;
        var vented = Copy(document, "Fixed Light - 600 x 600", "Fixed Light - Trickle Vent", type => (type.TrickleVent, type.Security) = (5000, string.Empty));
        var restricted = Copy(document, "Casement - 1200 x 1200", "Casement - Restricted 100 mm", type => type.Restrictor = true);
        var plain = Copy(document, "Fixed Light - 600 x 600", "Fixed Light - Plain", type => (type.TrickleVent, type.Security) = (0, string.Empty));
        var secured = Copy(document, "Fixed Light - 600 x 600", "Fixed Light - PAS 24", type => (type.TrickleVent, type.Security) = (0, "PAS 24:2016"));

        Glaze(document, south, casement, 2000);
        Glaze(document, south, vented, 6000);
        Glaze(document, south, casement, 10000);
        Glaze(document, south, restricted, 14000);
        Glaze(document, south, plain, 17000);
        Glaze(document, south, secured, 19000);
        Glaze(document, front, casement, 2000);

        Assert.Equal($"its window, Casement - 1200 x 1200, opens - {PartD} (3.15 Note) asks only unopenable windows in an operating theatre, to keep its air-flow pattern whatever the weather outside and keep insects out",
            Assert.Single(Said(document, upstairs[0])));
        Assert.Equal($"its window, Fixed Light - Trickle Vent, has a trickle vent - {PartD} (3.15 Note) asks a trickle vent in a ventilated isolation room sealed", Assert.Single(Said(document, upstairs[1])));
        Assert.Equal($"its window, Casement - 1200 x 1200, opens above the ground floor with no restrictor - {PartD} (3.25 to 3.27) asks the risk of patients falling from windows assessed and, "
                     + "where there is one, a restrictor holding each opening light to 100 mm at most, overridden only by a removable key, on tamper-proof fixings - or a tamper-proof safety screen (3.28)",
            Assert.Single(Said(document, upstairs[2])));
        Assert.Empty(Said(document, upstairs[3]));
        Assert.Equal($"its window, Fixed Light - Plain, has no security rating - {PartD} (3.24) asks the windows of a room holding medicines or controlled drugs, a pharmacy, or a cash office to PAS 24",
            Assert.Single(Said(document, upstairs[4])));
        // On the ground floor a patient's window that opens is no fall to guard against.
        Assert.Empty(Said(document, downstairs[0]));

        // A restrictor set as a type parameter, and kept in the file.
        var parameter = casement.GetTypeParameters(document).First(each => each.Definition == WindowTypeParameters.Restrictor);
        Assert.Equal("Restrictor (100 mm)", parameter.Definition.Name);
        Assert.True(restricted.Restrictor && !casement.Restrictor);
        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.True(loaded.TypesOf<WindowType>().Single(each => each.Name == "Casement - Restricted 100 mm").Restrictor);
        Assert.False(loaded.TypesOf<WindowType>().Single(each => each.Name == "Casement - 1200 x 1200").Restrictor);
    }
}
