using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// A hospital's fire safety by Health Technical Memorandum 05-02, Firecode (round 199), which Approved Document B Volume 2 (0.10) has a
/// healthcare building follow: its rooms read by name, its compartments and sub-compartments for progressive horizontal evacuation (3.8 to 3.27),
/// the walk to the next one (3.30, 3.34, 3.35), Table 1's departments and Table 6's fire hazard rooms, Table 5's periods and Table 2's stairs.
/// </summary>
public class HospitalTests
{
    private const string Brick = "Exterior - Brick on Block 330mm";
    private const string Partition = "Interior - Partition 125mm";
    private const string Compartment = "Separating Wall - Dense Blockwork 215mm";

    /// <summary>
    /// A single storey ward block of <paramref name="n"/> compartments side by side, each <paramref name="span"/> long and 16 m deep: a corridor
    /// 2 m wide along the middle, <paramref name="perSide"/> wards either side of it with <paramref name="beds"/> hospital beds each, a compartment
    /// wall of 60 minutes between with an FD60S door across the corridor, and final exits at the corridor's two ends - the east one left out where
    /// <paramref name="eastExit"/> is false.
    /// </summary>
    private static (BimDocument Document, List<Room> Wards, List<Room> Corridors, List<Wall> Compartments) WardBlock(int n = 2, double span = 15000, int perSide = 3, int beds = 2, bool eastExit = true)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        Guid Type(string name) => document.TypesOf<WallType>().First(each => each.Name == name).Id;
        Wall Wall(double x0, double y0, double x1, double y1, string type)
        {
            var wall = new Wall { Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = Type(type), LevelId = level, UnconnectedHeight = 3000 };
            document.Add(wall);
            return wall;
        }

        void Door(Wall wall, double along, string type) =>
            document.Add(new Door { HostWallId = wall.Id, DistanceAlongWall = along, LevelId = level, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id });

        var length = n * span;
        var outside = new[] { Wall(0, 0, length, 0, Brick), Wall(length, 0, length, 16000, Brick), Wall(length, 16000, 0, 16000, Brick), Wall(0, 16000, 0, 0, Brick) };
        var exterior = document.TypesOf<DoorType>().First(each => each.Function == DoorFunction.Exterior).Name;
        Door(outside[3], 8000, exterior);
        if (eastExit) Door(outside[1], 8000, exterior);

        var compartments = new List<Wall>();
        for (var k = 1; k < n; k++)
        {
            var wall = Wall(k * span, 0, k * span, 16000, Compartment);
            compartments.Add(wall);
            Door(wall, 8000, "Fire Door FD60S - 1000 x 2100");
        }

        var bed = document.TypesOf<ComponentType>().First(each => each.Name == "Hospital Bed - 1000 x 2370");
        var wards = new List<Room>();
        var corridors = new List<Room>();
        var width = span / perSide;
        for (var c = 0; c < n; c++)
        {
            var a = c * span;
            var south = Wall(a, 7000, a + span, 7000, Partition);
            var north = Wall(a, 9000, a + span, 9000, Partition);
            for (var k = 1; k < perSide; k++)
            {
                Wall(a + k * width, 0, a + k * width, 7000, Partition);
                Wall(a + k * width, 9000, a + k * width, 16000, Partition);
            }

            var corridor = new Room { LevelId = level, Location = new Point2D(a + width / 2, 8000), Name = "Corridor", Number = $"C{c + 1}" };
            document.Add(corridor);
            corridors.Add(corridor);
            for (var k = 0; k < perSide; k++)
            foreach (var (y, wall) in new[] { (3500.0, south), (12500.0, north) })
            {
                var ward = new Room { LevelId = level, Location = new Point2D(a + (k + 0.5) * width, y), Name = "Ward", Number = $"{wards.Count + 1}" };
                document.Add(ward);
                wards.Add(ward);
                Door(wall, (k + 0.5) * width, "Single - 900 x 2100");
                for (var b = 0; b < beds; b++)
                    document.Add(new Component { TypeId = bed.Id, TypeKind = bed.Kind, LevelId = level, Location = new Point2D(a + k * width + 1200 + b * 1400, y), Elevation = 0 });
            }
        }

        return (document, wards, corridors, compartments);
    }

    private static List<string> Said(BimDocument document) => Hospitals.Problems(document).Select(problem => $"{problem.Room.Name} {problem.Room.Number}: {problem.Said}").ToList();

    [Fact]
    public void Table5GivesAHospitalsElementsOfStructureTheirPeriodAndTable2ItsStairs()
    {
        // Table 5: a single storey 30; up to 12 m 60, 30 with sprinklers; over 12 m 90, 60; over 30 m only with sprinklers, 90.
        Assert.Equal(30, Hospitals.Period(1, 0, false).Minutes);
        Assert.Equal(60, Hospitals.Period(3, 8, false).Minutes);
        Assert.Equal(30, Hospitals.Period(3, 8, true).Minutes);
        Assert.Equal(90, Hospitals.Period(5, 15, false).Minutes);
        Assert.Equal(60, Hospitals.Period(5, 15, true).Minutes);
        Assert.Contains("not allowed without sprinklers", Hospitals.Period(11, 33, false).Said);
        Assert.Equal(90, Hospitals.Period(11, 33, true).Minutes);
        Assert.Equal(60, Hospitals.BasementPeriod(4, false));
        Assert.Equal(90, Hospitals.BasementPeriod(12, false));
        Assert.Equal(60, Hospitals.BasementPeriod(12, true));

        // Table 2: two stairs to 100 beds on an upper storey, three to 200, four to 300, five to 400.
        Assert.Equal(new[] { 2, 2, 3, 3, 4, 5 }, new[] { 0, 100, 101, 200, 201, 400 }.Select(Hospitals.StairsFor));

        // A hospital's period is Firecode's, a hospice's too; a care home's Approved Document B's.
        var (document, _, _, _) = WardBlock();
        Assert.True(Hospitals.Applies(document));
        Assert.Contains("Health Technical Memorandum 05-02 Table 5", FireDesign.PeriodOf(document).Said);
        document.ProjectInformation.BuildingType = "Hospice";
        Assert.True(Hospitals.Applies(document));
        document.ProjectInformation.BuildingType = "Care home";
        Assert.False(Hospitals.Applies(document));
        Assert.Contains("Approved Document B Volume 2 Table B2", FireDesign.PeriodOf(document).Said);
    }

    [Fact]
    public void AHospitalsRoomsAreReadByTheirNames()
    {
        Room Named(string name) => new() { Name = name };
        Assert.True(Hospitals.InPatient(Named("Ward 4")));
        Assert.True(Hospitals.PatientAccess(Named("Consulting Room 2")));
        Assert.True(Hospitals.Outpatient(Named("Consulting Room 2")));
        Assert.True(Hospitals.VeryHighDependency(Named("Operating Theatre 1")));
        Assert.True(Hospitals.VeryHighDependency(Named("ICU")));
        Assert.False(Hospitals.InPatient(Named("Ward Office")));
        Assert.False(Hospitals.PatientAccess(Named("Ward Kitchen")));
        Assert.True(Hospitals.HazardRoom(Named("Ward Kitchen")));
        Assert.True(Hospitals.HazardRoom(Named("Linen Store")));
        Assert.True(Hospitals.HazardRoom(Named("Cleaner's Room")));
        Assert.Equal(("main kitchen", Hospitals.Separation.Suppressed, Hospitals.Separation.NotAllowed), Hospitals.Department(Named("Main Kitchen")));
        Assert.Equal(("pathology department", Hospitals.Separation.Sixty, Hospitals.Separation.Suppressed), Hospitals.Department(Named("Pathology Laboratory")));
        Assert.False(Hospitals.HazardRoom(Named("Main Kitchen")));
        Assert.Null(Hospitals.Department(Named("Office")));
    }

    [Fact]
    public void AStoreyOfPatientsIsTwoCompartmentsAtLeastEachWithAnExitIntoTheOtherAndOut()
    {
        // Two compartments of six wards each, two beds a ward: 24 beds on a storey of some 480 m², 12 in each compartment - met.
        var (document, wards, _, compartments) = WardBlock();
        Assert.Equal(2, Hospitals.Compartments(document, document.Levels[0].Id).Count);
        Assert.Empty(Said(document));

        // The compartment wall a plain partition: one compartment (3.8b).
        var wall = compartments[0].TypeId;
        compartments[0].TypeId = document.TypesOf<WallType>().First(each => each.Name == Partition).Id;
        Assert.Contains(Said(document), text => text.Contains("with patient-access areas and one compartment - Health Technical Memorandum 05-02 (3.8b, Figure 2) asks a storey up to 12 m up of less than 1000 m² two compartments at least", StringComparison.Ordinal));
        compartments[0].TypeId = wall;

        // Three beds a ward: 36 on a storey under 1000 m² (3.8a); four: 24 in a compartment (3.9).
        (document, _, _, _) = WardBlock(beds: 3);
        Assert.Contains(Said(document), text => text.Contains("holds 36 patients' beds - Health Technical Memorandum 05-02 (3.8a) allows 30 patients at most", StringComparison.Ordinal));
        (document, _, _, _) = WardBlock(beds: 4);
        Assert.Contains(Said(document), text => text.Contains("holds 24 beds - Health Technical Memorandum 05-02 (3.9) allows 20 at most in a compartment with sleeping accommodation", StringComparison.Ordinal));

        // No final exit at the east end: its compartment has only the way into the other (3.16, Figure 2).
        (document, _, _, _) = WardBlock(eastExit: false);
        Assert.Contains(Said(document), text => text.StartsWith("Ward 7: its compartment on the", StringComparison.Ordinal) && text.Contains("has an exit into one other compartment and none to a stair or final exit - Health Technical Memorandum 05-02 (3.16, 3.20, Figure 2)", StringComparison.Ordinal));
    }

    [Fact]
    public void ACompartmentOver750SquareMetresIsDividedIntoSubCompartmentsEachWithTwoExits()
    {
        // Two compartments of 800 m² - 50 m by 16 - four wards a side: a storey of 1600 m² wants three compartments (3.11), each over 750 m² sub-compartments (3.25).
        var (document, _, corridors, _) = WardBlock(span: 50000, perSide: 4, beds: 1);
        var level = document.Levels[0].Id;
        var said = Said(document);
        Assert.Contains(said, text => text.Contains("Health Technical Memorandum 05-02 (3.11, Figure 2) asks a storey up to 12 m up of 1000 m² or more three compartments at least", StringComparison.Ordinal));
        Assert.Equal(2, said.Count(text => text.Contains("and not divided - Health Technical Memorandum 05-02 (3.24, 3.25) asks a compartment with patient-access areas over 750 m²", StringComparison.Ordinal)));

        // The wards and their corridor one sub-compartment: each ward's 30 minute door into the corridor its only one, so a room off it.
        Assert.Equal(2, Hospitals.SubCompartments(document, level).Count);

        // A 30 minute wall across the west compartment's corridor, an FD30S door in it: two sub-compartments, each with two exits.
        var across = new Wall { Start = new Point2D(25000, 7000), End = new Point2D(25000, 9000), TypeId = document.TypesOf<WallType>().First(each => each.Name == Partition).Id, LevelId = level, UnconnectedHeight = 3000 };
        document.Add(across);
        document.Add(new Door { HostWallId = across.Id, DistanceAlongWall = 1000, LevelId = level, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Fire Door FD30S - 900 x 2100").Id });
        document.Add(new Room { LevelId = level, Location = new Point2D(37500, 8000), Name = "Corridor", Number = "C1b" });
        Assert.Equal(3, Hospitals.SubCompartments(document, level).Count);
        said = Said(document);
        Assert.Single(said, text => text.Contains("(3.24, 3.25)", StringComparison.Ordinal));
        Assert.DoesNotContain(said, text => text.Contains("(3.27", StringComparison.Ordinal));

        // The FD30S door made an unrated one: a sub-compartment wall's door, 30 minutes (5.22) - and the corridor one sub-compartment again. A
        // ward's door into the corridor unrated is no sub-compartment's.
        var crossDoor = document.All<Door>().First(door => door.HostWallId == across.Id);
        var fd30 = crossDoor.TypeId;
        var plain = document.TypesOf<DoorType>().First(each => each.Name == "Single - 900 x 2100").Duplicate("Single - Not Rated");
        plain.FireRating = string.Empty;
        document.AddType(plain);
        crossDoor.TypeId = plain.Id;
        Assert.Equal("it is in a sub-compartment wall across the Corridor, not fire-rated.", Assert.Single(Hospitals.Problems(document, crossDoor, plain)).Said);
        Assert.Equal(2, Hospitals.SubCompartments(document, level).Count);
        var wardDoor = document.All<Door>().First(door => Doors.RoomsBeside(document, door) is var (a, b) && (a?.Name == "Ward" || b?.Name == "Ward"));
        Assert.Empty(Hospitals.Problems(document, wardDoor, plain));
        crossDoor.TypeId = fd30;

        // The west end's final exit gone: the west sub-compartment's only exit is the door into the east one (3.27).
        document.Remove(document.All<Door>().First(door => door.HostWallId == document.Walls.First(each => each.Start == new Point2D(0, 16000)).Id));
        Assert.Contains(Said(document), text => text.StartsWith("Ward 1: its sub-compartment on the", StringComparison.Ordinal) && text.Contains("has one exit - Health Technical Memorandum 05-02 (3.27, Figure 4)", StringComparison.Ordinal));
    }

    [Fact]
    public void TheWalkIs30MetresToTheNextSubCompartmentAnd60ToTwoCompartments()
    {
        // 15 m compartments: the corridor's far end 15 m from the door into the next compartment at most.
        var (document, _, corridors, _) = WardBlock();
        var verdict = HorizontalEscape.Verdict(document, corridors[0])!;
        Assert.Contains("m from the next sub-compartment, compartment, stair or final exit at most", verdict);
        Assert.DoesNotContain("(3.3", verdict);
        Assert.DoesNotContain("Table 2.1", verdict);

        // 70 m compartments, no east exit: the east corridor 35 m and more from the door into the west compartment (3.35) and 140 m from the
        // final exit at the west end, its second way (3.34).
        (document, _, corridors, _) = WardBlock(span: 70000, perSide: 4, beds: 1, eastExit: false);
        verdict = HorizontalEscape.Verdict(document, corridors[1])!;
        Assert.Contains("Health Technical Memorandum 05-02 (3.35, Figure 6) allows 30 m from any point of a sub-compartment", verdict);
        Assert.Contains("Health Technical Memorandum 05-02 (3.34, Figure 5) allows 60 m from any point of a compartment to each of two adjoining compartments", verdict);
    }

    [Fact]
    public void Table1DepartmentsAreKeptFromPatientsAndTable6RoomsEnclosedIn30Minutes()
    {
        var (document, wards, _, _) = WardBlock();
        var level = document.Levels[0].Id;

        // The first south ward a main kitchen: in one compartment with the wards (2.62), and its partition with the next ward only 30 minutes,
        // with no sprinklers - Table 1 asks 60 minutes imperforate with automatic suppression.
        wards[0].Name = "Main Kitchen";
        Assert.Contains(Said(document), text => text.StartsWith("Main Kitchen 1: it is a main kitchen, a Table 1 fire hazard department, in one compartment with patient-access areas", StringComparison.Ordinal));
        var between = document.Walls.First(wall => wall.Start == new Point2D(5000, 0));
        var partition = document.GetWallType(between)!;
        var (said, rule) = Assert.Single(Hospitals.Problems(document, between, partition));
        Assert.Equal("it divides the Main Kitchen, a main kitchen, from the Ward, a patient-access area - rated 30 minutes, no sprinklers in the building.", said);
        Assert.StartsWith("Health Technical Memorandum 05-02 (2.61a, Table 1) asks a main kitchen kept apart from a patient-access area, or where beside it, 60-minute imperforate construction", rule);

        // The ward beside it an operating theatre: a main kitchen may not be beside a very high dependency area at all.
        wards[2].Name = "Operating Theatre";
        Assert.Equal("it divides the Main Kitchen, a main kitchen, from the Operating Theatre, a very high dependency area.", Assert.Single(Hospitals.Problems(document, between, partition)).Said);

        // A linen store, a fire hazard room: its 30 minute partitions meet 5.42; an unrated one does not, unless there are sprinklers (5.43).
        wards[2].Name = "Linen Store";
        Assert.Empty(Hospitals.Problems(document, between, partition));
        wards[0].Name = "Ward";
        var unrated = partition.Duplicate("Partition - Not Rated");
        unrated.FireRating = string.Empty;
        document.AddType(unrated);
        between.TypeId = unrated.Id;
        Assert.Equal("it encloses the Linen Store, a fire hazard room, not fire-rated.", Assert.Single(Hospitals.Problems(document, between, unrated)).Said);
        document.ProjectInformation.Sprinklered = true;
        Assert.Empty(Hospitals.Problems(document, between, unrated));
        document.ProjectInformation.Sprinklered = false;
        between.TypeId = partition.Id;

        // Its door unrated in a 30 minute wall: a fire hazard room's door, 30 minutes (5.42).
        var plain = document.TypesOf<DoorType>().First(each => each.Name == "Single - 900 x 2100").Duplicate("Single - Not Rated");
        plain.FireRating = string.Empty;
        document.AddType(plain);
        var storeDoor = document.All<Door>().First(door => Doors.RoomsBeside(document, door) is var (a, b) && (a == wards[2] || b == wards[2]));
        storeDoor.TypeId = plain.Id;
        Assert.Equal("it is the door of the Linen Store, a fire hazard room, not fire-rated.", Assert.Single(Hospitals.Problems(document, storeDoor, plain)).Said);

        // The FD60S door in the compartment wall made FD30S: a compartment wall's door as the wall, 60 minutes (5.17a).
        var across = document.All<Door>().First(door => document.GetWallType(document.Find<Wall>(door.HostWallId)!)!.Name == Compartment);
        var fd30 = document.TypesOf<DoorType>().First(each => each.Name == "Fire Door FD30S - 900 x 2100");
        across.TypeId = fd30.Id;
        Assert.Equal("it is in a compartment wall, rated 30 minutes.", Assert.Single(Hospitals.Problems(document, across, fd30)).Said);
    }
}
