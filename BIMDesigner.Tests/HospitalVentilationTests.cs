using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// Healthcare premises' ventilation by Health Technical Memorandum 03-01 Part A, round 203: Appendix 2's and chapter 8's rooms, their air
/// changes by their supply or extract over their volume - hand-checked against Appendix 7's standard layout 1 - their pressure by the balance
/// of the two, fresh air (8.6) and an operating theatre's four quadrants (8.37).
/// </summary>
[Collection("Wpf")]
public class HospitalVentilationTests
{
    private const string Htm = "Health Technical Memorandum 03-01";

    /// <summary>A hospital storey so long and so deep in the 330 brick, cut across by 125 partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Outside) Box(double length, double depth, double[] cuts, params string[] names)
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
        return (document, rooms, walls);
    }

    private static Component Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private const string Diffuser = "Supply Diffuser - Square 600, 80 l/s", Theatre = "Supply Diffuser - Four-Way Blow 600, 250 l/s, Theatre", Grille = "Extract Grille - Square 600, 80 l/s";

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return HospitalVentilation.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreSortedIntoAppendix2AndChapter8()
    {
        HealthAirKind? Kind(string name) => HospitalVentilation.KindOf(new Room { Name = name });
        Assert.Equal(new HealthAirKind("operating theatre", AirMode.Supply, 22, AirPressure.Positive, "8.36, Appendix 7"), Kind("Operating Theatre 1"));
        Assert.Equal(new HealthAirKind("anaesthetic room", AirMode.Both, 15, AirPressure.Positive, "8.42, 8.44"), Kind("Anaesthetic Room"));
        Assert.Equal(new HealthAirKind("dirty utility or sluice", AirMode.Extract, 6, AirPressure.Negative, "Appendix 2, 8.47"), Kind("Dirty Utility"));
        Assert.Equal(new HealthAirKind("clean utility", AirMode.Supply, 6, AirPressure.Positive, "Appendix 2"), Kind("Clean Utility"));
        Assert.Equal(new HealthAirKind("single room", AirMode.Any, 6, AirPressure.NeutralOrNegative, "Appendix 2"), Kind("Single Room"));
        Assert.Equal(3, Kind("Single Room En-suite")!.AirChanges);
        Assert.Equal(AirMode.SupplyOrNatural, Kind("Ward")!.Mode);
        Assert.Equal((15.0, AirPressure.Neutral), (Kind("Recovery")!.AirChanges, Kind("Recovery")!.Pressure));
        Assert.Equal((10.0, 12.0), (Kind("Post-Mortem Room")!.AirChanges, Kind("Post-Mortem Room")!.ExtractChanges));
        Assert.Equal(AirMode.Extract, Kind("Isolation Room - Infectious Diseases")!.Mode);
        Assert.Equal("critical care area", Kind("ICU Bay")!.Name);
        Assert.Null(Kind("Isolation Room"));
        Assert.Null(Kind("Lecture Theatre"));
        Assert.Null(Kind("Ward Office"));
        Assert.Null(Kind("Theatre Store"));

        // Appendix 7's standard layout 1: a theatre of 165 m³ at 1.01 m³/s, 22 air changes; its anaesthetic room of 57 m³ at 0.24, 15.
        Assert.Equal(22.04, HospitalVentilation.Changes(1010, 165), 2);
        Assert.Equal(15.16, HospitalVentilation.Changes(240, 57), 2);

        // Pressure by the balance: more supplied, positive; within a tenth, neutral; no more supplied than extracted within a tenth.
        Assert.True(HospitalVentilation.Holds(AirPressure.Positive, 300, 200));
        Assert.False(HospitalVentilation.Holds(AirPressure.Positive, 200, 200));
        Assert.True(HospitalVentilation.Holds(AirPressure.Neutral, 200, 185));
        Assert.False(HospitalVentilation.Holds(AirPressure.Neutral, 200, 170));
        Assert.True(HospitalVentilation.Holds(AirPressure.NeutralOrNegative, 210, 200));
        Assert.False(HospitalVentilation.Holds(AirPressure.NeutralOrNegative, 230, 200));
    }

    [Fact]
    public void AnOperatingTheatreIsSupplied22AirChangesFromFourQuadrants()
    {
        // A theatre 6.67 m square clear and 3 m high, 133.5 m³: 22 air changes are 22 x 133.5 / 3.6 = 816 l/s.
        var (document, rooms, _) = Box(7000, 7000, Array.Empty<double>(), "Operating Theatre");
        var theatre = rooms[0];
        var middle = Place(document, Theatre, 3500, 3500);

        // One diffuser of 250 l/s at its middle: 6.7 air changes, one quadrant.
        var said = Said(document, theatre);
        Assert.Equal(2, said.Count);
        Assert.Contains($"it is supplied 250 l/s, 6.7 air changes an hour of its 133 m³ - {Htm} (8.36, Appendix 7) asks 22 of an operating theatre: 816 l/s", said);
        Assert.Contains(said, each => each.StartsWith("its supply terminals are in 1 of its ceiling's four quadrants", StringComparison.Ordinal) && each.Contains("(8.37)"));

        // One at the middle of each quadrant, 1000 l/s - 27.0 air changes - and two extract grilles, 160 l/s: positive, met.
        document.Remove(middle);
        foreach (var (x, y) in new[] { (1833.0, 1833.0), (5167.0, 1833.0), (1833.0, 5167.0), (5167.0, 5167.0) }) Place(document, Theatre, x, y);
        Place(document, Grille, 600, 3500);
        Place(document, Grille, 6400, 3500);
        Assert.Empty(Said(document, theatre));

        // Thirteen grilles, 1040 l/s out against 1000 in: no longer positive to the corridor.
        for (var i = 0; i < 11; i++) Place(document, Grille, 1000 + 450 * i, 600);
        Assert.Contains($"it is supplied 1000 l/s and extracted 1040 l/s - {Htm} (8.36, Appendix 7) asks an operating theatre at a positive pressure to the corridor - more supplied than extracted", Assert.Single(Said(document, theatre)));
    }

    [Fact]
    public void ASluiceIsExtractedAtANegativePressureAndAWardMayOpenItsWindows()
    {
        // A dirty utility 2.7725 by 3.67 clear, 30.5 m³: 6 air changes, 51 l/s; a ward beside it.
        var (document, rooms, outside) = Box(8000, 4000, new[] { 3000.0 }, "Dirty Utility", "Ward");
        var (sluice, ward) = (rooms[0], rooms[1]);
        Assert.Contains($"it is supplied 0 l/s and extracted 0 l/s - {Htm} (Appendix 2, 8.47) asks mechanical extract of a dirty utility or sluice, 6 air changes an hour - 51 l/s for its 31 m³", Assert.Single(Said(document, sluice)));
        Assert.Contains($"{Htm} (Appendix 2) asks mechanical supply or opening windows of a general ward", Assert.Single(Said(document, ward)));

        // An 80 l/s grille: 9.4 air changes, negative - met. A casement in the ward's outside wall: naturally ventilated, met.
        Place(document, Grille, 1500, 2000);
        Assert.Empty(Said(document, sluice));
        var casement = document.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200");
        document.Add(new BimWindow { TypeId = casement.Id, LevelId = outside[0].LevelId, HostWallId = outside[0].Id, DistanceAlongWall = 5500, SillHeight = 900 });
        Assert.Empty(Said(document, ward));

        // An 80 l/s diffuser in the sluice too: balanced, no longer negative.
        Place(document, Diffuser, 1500, 1000);
        Assert.Contains("asks a dirty utility or sluice at a negative pressure to the corridor - more extracted than supplied", Assert.Single(Said(document, sluice)));
    }

    [Fact]
    public void ARecoveryRoomIsBalancedAndGivesItsPeople10LitresASecond()
    {
        // A recovery room 7.67 by 3.67 clear, 84.4 m³: 15 air changes, 352 l/s.
        var (document, rooms, _) = Box(8000, 4000, Array.Empty<double>(), "Recovery");
        var recovery = rooms[0];
        for (var i = 0; i < 5; i++) Place(document, Diffuser, 1000 + 1400 * i, 1000);
        for (var i = 0; i < 4; i++) Place(document, Grille, 1000 + 1400 * i, 3000);

        // 400 l/s in, 17.1 air changes; 320 out - a fifth less, not balanced (8.57).
        Assert.Contains($"it is supplied 400 l/s and extracted 320 l/s - {Htm} (8.14, 8.57) asks a recovery room at a neutral pressure - as much extracted as supplied, within a tenth", Assert.Single(Said(document, recovery)));
        Place(document, Grille, 6600, 3000);
        Assert.Empty(Said(document, recovery));

        // For 50 people, 500 l/s of fresh air (8.6).
        recovery.OccupantCount = 50;
        Assert.Contains($"it is supplied 400 l/s for its 50 people - {Htm} (8.6) asks fresh air of 10 l/s a person at least: 500 l/s", Assert.Single(Said(document, recovery)));
    }
}
