using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// Healthcare premises' generic clinical and clinical support spaces by Health Building Note 00-03, round 206: consulting rooms (3.1),
/// consulting/examination and examination rooms (Figure 4, 3.4, 3.23), waiting areas hand-checked against Table 1, multi-bed rooms (2.12),
/// recovery/assessment rooms (5.8), meeting rooms (4.17), play areas (7.5) and baby feeding rooms (7.8).
/// </summary>
[Collection("Wpf")]
public class ClinicalSpacesTests
{
    private const string Hbn = "Health Building Note 00-03";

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

    private static void Place(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        document.Add(new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation });
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return ClinicalSpaces.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreSortedAndAWaitingAreaIsSizedAsTable1Has()
    {
        string? Kind(string name) => ClinicalSpaces.KindOf(new Room { Name = name });
        Assert.Equal("consulting room", Kind("Consulting Room 3"));
        Assert.Equal("consulting/examination room", Kind("Consulting/Examination Room"));
        Assert.Equal("examination room", Kind("Examination Room"));
        Assert.Equal("waiting area", Kind("Outpatients Waiting"));
        Assert.Equal("recovery/assessment room", Kind("Recovery"));
        Assert.Equal("seated recovery area", Kind("Seated Recovery"));
        Assert.Equal("children's play area", Kind("Children's Play Area"));
        Assert.Equal("baby feeding room", Kind("Baby Feeding Room"));
        Assert.Null(Kind("Examination/Physical Therapy Room"));
        Assert.Null(Kind("Consultant's Office"));
        Assert.Null(Kind("Ward Store"));

        // Table 1: 10 places 22.5 m², 20 places 39, 30 places 55.5, 40 places 74.
        Assert.Equal((22.5, 39.0, 55.5, 74.0), (ClinicalSpaces.Waiting(10), ClinicalSpaces.Waiting(20), ClinicalSpaces.Waiting(30), ClinicalSpaces.Waiting(40)));
    }

    [Fact]
    public void ConsultingRoomsAre12SquareMetresCombinedOnes16AndAWaitingAreaHasItsAllowanceAndDaylight()
    {
        // A consulting room 2.7725 by 3.67 clear, 10.2 m²; a consulting/examination room 4.375 by 3.67, 16.1 m²; a waiting area 5.2725 by 3.67, 19.4 m².
        var (document, rooms, outside, _) = Box(13000, 4000, new[] { 3000.0, 7500.0 }, "Consulting Room", "Consulting/Examination Room", "Waiting Area");
        var (consulting, combined, waiting) = (rooms[0], rooms[1], rooms[2]);
        waiting.OccupantCount = 8;
        Assert.Contains($"it is 10.2 m² - {Hbn} (3.1) asks a standard consulting room around 12 m², for future flexibility; 8 m² is the absolute minimum", Assert.Single(Said(document, consulting)));
        Assert.Contains($"it has no clinical wash-hand basin - {Hbn} (3.23, 3.60) asks one in a consulting/examination room, easily reached from both its consultation and its examination areas", Assert.Single(Said(document, combined)));

        // Eight places: 7 ambulant at 1.5, 1 wheelchair at 3 and 3 children at 2 - 19.5 m².
        var said = Said(document, waiting);
        Assert.Equal(2, said.Count);
        Assert.Contains($"it is 19.4 m² for 8 places - {Hbn} (7.29, 7.30, Table 1) sizes a waiting area at 1.5 m² an ambulant place and 3 a wheelchair place - a tenth of them - with a children's play area of 2 m² a child for a tenth, three at least: 19.5 m²", said);
        Assert.Contains($"it has no window - {Hbn} (7.26) asks natural light in a waiting area", said);

        // Seven places, 18 m²; a window; a basin in the combined room: met.
        waiting.OccupantCount = 7;
        var casement = document.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200");
        document.Add(new BimWindow { TypeId = casement.Id, LevelId = outside[0].LevelId, HostWallId = outside[0].Id, DistanceAlongWall = 10000, SillHeight = 900 });
        Place(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 5000, 600);
        Assert.Empty(Said(document, waiting));
        Assert.Empty(Said(document, combined));
    }

    [Fact]
    public void ExaminationRecoveryMeetingPlayAndFeedingRoomsAndBaysOfFourBeds()
    {
        // Two examination rooms, 12.0 and 12.4 m², a door between them; a recovery room 3.875 by 3.67, 14.2 m², for two; a bay for six.
        var (document, rooms, _, cuts) = Box(16000, 4000, new[] { 3500.0, 7000.0, 11000.0 }, "Examination Room", "Examination Room", "Recovery", "Bay A");
        var (first, second, recovery, bay) = (rooms[0], rooms[1], rooms[2], rooms[3]);
        var single = document.TypesOf<DoorType>().First(type => type.Name == "Single - 1000 x 2100");
        document.Add(new Door { HostWallId = cuts[0].Id, DistanceAlongWall = 2000, LevelId = cuts[0].LevelId, TypeId = single.Id });
        recovery.OccupantCount = 2;
        bay.OccupantCount = 6;
        Assert.Contains($"a door joins it to Examination Room 2 - {Hbn} (3.4) asks no adjoining doors between examination rooms, for patients' privacy", Assert.Single(Said(document, first)));
        Assert.Empty(Said(document, second));
        Assert.Contains($"it is 14.2 m² for 2 couches - {Hbn} (5.8) sizes a recovery/assessment room at 9 m² a couch or reclining chair and 4 to 6 m² for clinical support: 22.0 m²", Assert.Single(Said(document, recovery)));
        Assert.Contains($"it holds 6 beds - {Hbn} (2.12) prefers 4 at most in a multi-bed room, for better separation of the sexes, privacy and dignity", Assert.Single(Said(document, bay)));

        // One couch drawn in the recovery room: 13 m² - met.
        Place(document, "Examination Couch - Three-Section 1950 x 700", 9000, 2000);
        Assert.Empty(Said(document, recovery));

        // A meeting room 13.8 m² for eight, 16 asked; a play area 14.2 m² for eight children, 16 asked; a feeding room with no basin.
        (document, rooms, _, _) = Box(12000, 4000, new[] { 4000.0, 8000.0 }, "Meeting Room", "Children's Play Area", "Baby Feeding Room");
        rooms[0].OccupantCount = 8;
        rooms[1].OccupantCount = 8;
        Assert.Contains($"it is 13.8 m² for 8 places - {Hbn} (4.17) sizes a meeting room at 2 m² a stacking chair, 4 a wheelchair place: 16.0 m²", Assert.Single(Said(document, rooms[0])));
        Assert.Contains($"it is 14.2 m² for 8 children - {Hbn} (7.5) sizes a children's play area at 2 m² a child, 6 m² at least: 16.0 m²", Assert.Single(Said(document, rooms[1])));
        Assert.Contains($"it has no hand-wash basin - {Hbn} (7.8) asks a baby feeding room comfortable seating and a hand-wash basin with non-touch taps", Assert.Single(Said(document, rooms[2])));
        Place(document, "Basin - Wall Hung", 10000, 600);
        Assert.Empty(Said(document, rooms[2]));
    }
}
