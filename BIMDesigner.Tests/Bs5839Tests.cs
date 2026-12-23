using System.Globalization;
using System.Text.RegularExpressions;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// A UK building's fire detection and alarm system where BS 5839-1 (2025) puts its parts, how loud its alarm is, and in the US how loud its horns are
/// by NFPA 72 and carbon monoxide detection by the IBC (915) (round 257).
/// </summary>
[Collection("Wpf")]
public class Bs5839Tests
{
    private const double Half = 62.5, High = 3000, Foot = 304.8;

    private static BimDocument Building(string type, bool us = false)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.ClearanceStandard = us ? ClearanceStandard.Irc : ClearanceStandard.ApprovedDocumentM;
        document.ProjectInformation.BuildingType = type;
        return document;
    }

    private static Wall Wall(BimDocument document, double x0, double y0, double x1, double y1, string type = "Interior - Partition 125mm")
    {
        var wall = new Wall
        {
            Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id,
            LevelId = document.Levels[0].Id, UnconnectedHeight = High
        };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type = "Single Glazed - 800 x 2100")
    {
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id, LevelId = wall.LevelId, DistanceAlongWall = along };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, string name, double x, double y, double height = High)
    {
        var room = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Name = name, UpperLimitOffset = height };
        document.Add(room);
        return room;
    }

    /// <summary>A room by itself, its walls' faces x to x + width and y to y + depth, mm.</summary>
    private static Room Box(BimDocument document, double x, double y, double width, double depth, string name, double height = High)
    {
        var (x0, y0, x1, y1) = (x - Half, y - Half, x + width + Half, y + depth + Half);
        Wall(document, x0, y0, x1, y0);
        Wall(document, x1, y0, x1, y1);
        Wall(document, x1, y1, x0, y1);
        Wall(document, x0, y1, x0, y0);
        return Room(document, name, x + width / 2, y + depth / 2, height);
    }

    private static ComponentType Type(BimDocument document, ComponentForm form, bool us = false) =>
        document.TypesOf<ComponentType>().Where(type => type.Form == form).OrderByDescending(type => type.TypeMark.StartsWith("US-", StringComparison.Ordinal) == us).First();

    /// <summary>A fitting up against a ceiling so high, or standing at a height over the floor.</summary>
    private static Component Put(BimDocument document, ComponentForm form, double x, double y, double? foot = null, bool us = false, double ceiling = High)
    {
        var type = Type(document, form, us);
        var piece = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = foot ?? ceiling - type.Height };
        document.Add(piece);
        return piece;
    }

    private static string Said(BimDocument document, Room room) => Alarms.Verdict(document, room) ?? string.Empty;

    private static IReadOnlyList<PlacementProblem> Problems(BimDocument document, Component piece) => Alarms.Problems(document, piece, document.ProjectInformation.ClearanceStandard);

    /// <summary>The square metres a verdict says are out of reach.</summary>
    private static double Bare(string said)
    {
        var match = Regex.Match(said, @"([\d.,]+) m² of its ceiling is out of");
        return match.Success ? double.Parse(match.Groups[1].Value, CultureInfo.CurrentCulture) : 0;
    }

    /// <summary>
    /// An office 10 m by 6 m and a meeting room 6 m square beside it, walls on the lines x 0, 10000, 16000 and y 0, 6000, a door between them at
    /// (10000, 3000), and a sounder in the office at (1000, 3000).
    /// </summary>
    private static (BimDocument Document, Room Office, Room Meeting, Door Between) TwoRooms(string door = "Single Glazed - 800 x 2100")
    {
        var document = Building("Office");
        Wall(document, 0, 0, 16000, 0);
        Wall(document, 16000, 0, 16000, 6000);
        Wall(document, 16000, 6000, 0, 6000);
        Wall(document, 0, 6000, 0, 0);
        var between = Door(document, Wall(document, 10000, 0, 10000, 6000), 3000, door);
        var office = Room(document, "Open Office", 5000, 3000);
        var meeting = Room(document, "Meeting Room", 13000, 3000);
        Put(document, ComponentForm.FireAlarmSounder, 1000, 3000, 2300);
        return (document, office, meeting, between);
    }

    [Fact]
    public void TheSoundFallsSixDecibelsADoublingAndEachDoorTakesItsShare()
    {
        // 20 log 3.048: a horn rated at 10 ft is 9.68 dB louder at 1 m.
        Assert.Equal(9.680, AlarmSound.TenFeet, 3);

        // A usual door 20 dB(A), a fire door 30, a door rated for sound its own.
        var document = Building("Office");
        DoorType Of(string name) => document.TypesOf<DoorType>().First(type => type.Name == name);
        Assert.Equal(20, AlarmSound.Loss(Of("Single Glazed - 800 x 2100")));
        Assert.Equal(30, AlarmSound.Loss(Of("Fire Door FD30S - 900 x 2100")));
        var rated = Of("Single Glazed - 800 x 2100").Duplicate("Single - Rw 40");
        rated.AcousticRating = 40;
        Assert.Equal(40, AlarmSound.Loss(rated));

        // 100 dB(A) at 1 m, 8 m off in the same room: 100 - 20 log 8 = 81.94; a second sounder by it, 3.01 more.
        var (two, office, meeting, between) = TwoRooms();
        Assert.Equal(81.94, AlarmSound.At(two, office, new Point2D(9000, 3000))!.Value, 2);
        Put(two, ComponentForm.FireAlarmSounder, 1000, 3000, 2300);
        Assert.Equal(84.95, AlarmSound.At(two, office, new Point2D(9000, 3000))!.Value, 2);
        two.Remove(two.All<Component>().Last());

        // Through the door to a point 4 m beyond it: 9 + 4 = 13 m, 100 - 20 log 13 - 20 = 57.72; a fire door, 47.72.
        Assert.Equal(57.72, AlarmSound.At(two, meeting, new Point2D(14000, 3000))!.Value, 2);
        between.TypeId = two.TypesOf<DoorType>().First(type => type.Name == "Fire Door FD30S - 900 x 2100").Id;
        Assert.Equal(47.72, AlarmSound.At(two, meeting, new Point2D(14000, 3000))!.Value, 2);

        // A sounder with no output given: the loudness is not worked out at all.
        Assert.True(AlarmSound.Known(two));
        Type(two, ComponentForm.FireAlarmSounder).SoundOutput = 0;
        Assert.False(AlarmSound.Known(two));
    }

    [Fact]
    public void DetectorsReachSevenAndAHalfMetresOrFiveThreeAndTheGapsAreShaded()
    {
        // A room 20 by 10 m, one smoke detector in its middle: of its 200 m², a 7.5 m circle less the two ends cut off 5 m out,
        // 176.71 - 2 x 19.36 = 137.99, is reached; 62.0 m² is not.
        var document = Building("Office");
        var room = Box(document, 0, 0, 20000, 10000, "Open Office");
        var middle = Put(document, ComponentForm.SmokeDetector, 10000, 5000);
        var said = Said(document, room);
        Assert.Contains("BS 5839-1 (2025) asks every point of a ceiling within 7.5 m of a smoke detector", said);
        Assert.InRange(Bare(said), 62.0 * 0.97, 62.0 * 1.03);
        Assert.NotEmpty(FireAlarmSystem.Gaps(document, document.Levels[0].Id));

        // Two, 5 m in from each end: the farthest point 7.07 m from one - reached.
        document.Remove(middle);
        Put(document, ComponentForm.SmokeDetector, 5000, 5000);
        Put(document, ComponentForm.SmokeDetector, 15000, 5000);
        Assert.DoesNotContain("of its ceiling", Said(document, room));
        Assert.Empty(FireAlarmSystem.Gaps(document, document.Levels[0].Id));

        // Heat detectors there reach 5.3 m: each 10 m square has a 5.3 m circle less four slivers past its sides, 88.25 - 4 x 0.71 = 85.42,
        // and 200 - 2 x 85.42 = 29.2 m² is out of reach.
        foreach (var piece in document.All<Component>().ToList()) document.Remove(piece);
        Put(document, ComponentForm.HeatDetector, 5000, 5000);
        Put(document, ComponentForm.HeatDetector, 15000, 5000);
        said = Said(document, room);
        Assert.Contains("within 5.3 m of a heat detector", said);
        Assert.InRange(Bare(said), 29.2 * 0.95, 29.2 * 1.05);
    }

    [Fact]
    public void ANarrowCorridorsDetectorsReachAlongItAndDeepBeamsAreWalls()
    {
        // A corridor 1.9 m wide, 30 m long: two smoke detectors 15 m apart reach the whole of it along it; 17 m apart, its middle is 8.5 m from each.
        var document = Building("Office");
        var corridor = Box(document, 0, 0, 30000, 1900, "Corridor");
        var (west, east) = (Put(document, ComponentForm.SmokeDetector, 7500, 950), Put(document, ComponentForm.SmokeDetector, 22500, 950));
        Assert.DoesNotContain("of its ceiling", Said(document, corridor));
        west.Location = new Point2D(6500, 950);
        east.Location = new Point2D(23500, 950);
        var said = Said(document, corridor);
        Assert.Contains("along a corridor under 2 m wide, where their reaches need not overlap", said);
        Assert.InRange(Bare(said), 2.0, 4.5);

        // A room 12 by 6 m, 3 m high, a UB 305 across its middle - 303 deep, more than a tenth of 3000, flush with the ceiling: a wall. One
        // detector 600 mm off it, which would reach all the room were it smooth, leaves the far side's 36 m² (21.2.12).
        BimDocument Beamed(string beam)
        {
            var made = Building("Office");
            Box(made, 0, 0, 12000, 6000, "Open Office");
            made.Add(new Beam { TypeId = made.TypesOf<BeamType>().First(type => type.Name == beam).Id, LevelId = made.Levels[1].Id, Start = new Point2D(6000, -Half), End = new Point2D(6000, 6000 + Half) });
            Put(made, ComponentForm.SmokeDetector, 6600, 3000);
            return made;
        }

        document = Beamed("UB 305x165x40");
        var room = document.All<Room>().Single();
        said = Said(document, room);
        Assert.Contains("as if they were walls (21.2.12)", said);
        Assert.InRange(Bare(said), 36 * 0.95, 36 * 1.05);

        // A UB 254, 251 deep, less than a tenth: a smooth ceiling, the farthest corner 7.25 m away; and too deep for the twice-its-depth rule.
        document = Beamed("UB 254x146x31");
        room = document.All<Room>().Single();
        Assert.DoesNotContain("of its ceiling", Said(document, room));
        Assert.Empty(Problems(document, document.All<Component>().Single()));
    }

    [Fact]
    public void TableThreeSaysHowHighADetectorMayGo()
    {
        string Under(ComponentForm form, double height)
        {
            var document = Building("Warehouse");
            var room = Box(document, 0, 0, 10000, 10000, "Store", height);
            Put(document, form, 5000, 5000, ceiling: height);
            return Said(document, room);
        }

        // Smoke: 10.5 m, a tenth of the room to 12.5.
        Assert.DoesNotContain("Table 3", Under(ComponentForm.SmokeDetector, 10000));
        Assert.Contains("of its ceiling is over 10.5 m high - BS 5839-1 (2025, Table 3) lets smoke detectors go to 10.5 m", Under(ComponentForm.SmokeDetector, 11000));
        Assert.Contains("its ceiling is 13.0 m high at its highest", Under(ComponentForm.SmokeDetector, 13000));

        // Heat: 7.5 m, 9.0 m for Class A1.
        Assert.DoesNotContain("Table 3", Under(ComponentForm.HeatDetector, 7000));
        Assert.Contains("of its ceiling is over 7.5 m high - BS 5839-1 (2025, Table 3) lets heat detectors go to 7.5 m - 9.0 m where they are of Class A1", Under(ComponentForm.HeatDetector, 8000));
        Assert.Contains("of its ceiling is over 9.0 m high", Under(ComponentForm.HeatDetector, 9500));
    }

    [Fact]
    public void EachPartIsWhereBs5839PutsIt()
    {
        var document = Building("Office");
        var room = Box(document, 0, 0, 10000, 10000, "Open Office");
        var ceiling = new Ceiling { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<CeilingType>().First().Id, HeightOffset = High };
        ceiling.SetBoundary(new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 10000), new Point2D(0, 10000) });
        document.Add(ceiling);
        var detector = Put(document, ComponentForm.SmokeDetector, 5000, 5000);
        Assert.Empty(Problems(document, detector));

        // 700 under the ceiling: its sensing element more than 600 down; 500, within it.
        detector.Elevation -= 700;
        Assert.Contains(Problems(document, detector), problem => problem.Rule.Contains("smoke detector's sensing element within 600"));
        detector.Elevation += 200;
        Assert.Empty(Problems(document, detector));

        // A heat detector 200 down, more than 150; 100, within it.
        var heat = Put(document, ComponentForm.HeatDetector, 3000, 3000, High - 200 - Type(document, ComponentForm.HeatDetector).Height);
        Assert.Contains(Problems(document, heat), problem => problem.Rule.Contains("heat detector's sensing element within 150"));
        heat.Elevation += 100;
        Assert.Empty(Problems(document, heat));

        // 400 from the wall's face, short of 500; 600, clear.
        var byWall = Put(document, ComponentForm.SmokeDetector, 400, 7000);
        Assert.Contains(Problems(document, byWall), problem => problem.Said.StartsWith("it is 400 from the wall") && problem.Rule.Contains("500 mm from a wall"));
        byWall.Location = new Point2D(600, 7000);
        Assert.Empty(Problems(document, byWall));

        // A supply diffuser 800 mm from its middle, its edge well within 1 m; 3 m off, clear.
        var diffuser = Put(document, ComponentForm.SupplyTerminal, 5800, 5000);
        Assert.Contains(Problems(document, detector), problem => problem.Rule.Contains("1 m from an air inlet"));
        diffuser.Location = new Point2D(8000, 5000);
        Assert.Empty(Problems(document, detector));

        // A beam 203 deep: no nearer than 406 to its middle line - 300 is, 450 is not.
        document.Add(new Beam { TypeId = document.TypesOf<BeamType>().First(type => type.Name == "UB 203x133x25").Id, LevelId = document.Levels[1].Id, Start = new Point2D(2000, -Half), End = new Point2D(2000, 10000 + Half) });
        var byBeam = Put(document, ComponentForm.SmokeDetector, 2300, 8000);
        Assert.Contains(Problems(document, byBeam), problem => problem.Rule.Contains("twice the depth of a beam"));
        byBeam.Location = new Point2D(2450, 8000);
        Assert.Empty(Problems(document, byBeam));

        // A call point 1.4 m up to its middle; 1645 is too high, 1045 too low, 1105 within.
        var call = Put(document, ComponentForm.FireAlarmCallPoint, 9900, 5000, 1355);
        Assert.Empty(Problems(document, call));
        foreach (var foot in new[] { 1600.0, 1000 })
        {
            call.Elevation = foot;
            Assert.Contains(Problems(document, call), problem => problem.Rule.Contains("(2025, 19.8)"));
        }

        call.Elevation = 1060;
        Assert.Empty(Problems(document, call));

        // No heat detector where people sleep - a hotel's bedroom.
        room.Name = "Bedroom 1";
        document.ProjectInformation.BuildingType = "Hotel";
        Assert.Contains(Problems(document, heat), problem => problem.Rule.Contains("no longer has heat detectors where people sleep"));
        Assert.DoesNotContain(Problems(document, detector), problem => problem.Rule.Contains("where people sleep"));

        // A home's own alarm system is not BS 5839-1's.
        document.ProjectInformation.BuildingType = "House";
        Assert.Empty(Problems(document, heat));
    }

    /// <summary>A corridor 2 m wide along an open office, the building so long, its two doors to the outside at the corridor's ends.</summary>
    private static (BimDocument Document, Room Corridor, Room Office) Offices(double length)
    {
        const string brick = "Exterior - Brick on Block 330mm";
        var document = Building("Office");
        Wall(document, 0, 0, length, 0, brick);
        var east = Wall(document, length, 0, length, 10000, brick);
        Wall(document, length, 10000, 0, 10000, brick);
        var west = Wall(document, 0, 10000, 0, 0, brick);
        Door(document, Wall(document, 0, 2000, length, 2000), length / 2);
        Door(document, east, 1000, "Fire Exit Double - Panic Bars 1800 x 2100");
        Door(document, west, 9000, "Fire Exit Double - Panic Bars 1800 x 2100");
        return (document, Room(document, "Corridor", length / 2, 1000), Room(document, "Open Office", length / 2, 6000));
    }

    [Fact]
    public void ACallPointIsByEachExitAndNoMoreThanFortyFiveMetresWalkAway()
    {
        // 40 m long: one by the west exit only - the east exit has none by it; one by each, and nothing is said of them.
        var (document, corridor, office) = Offices(40000);
        Put(document, ComponentForm.FireAlarmCallPoint, 1000, 200, 1355);
        Assert.Contains("no manual call point by its final exit, the door to the outside", Said(document, corridor));
        Put(document, ComponentForm.FireAlarmCallPoint, 39000, 200, 1355);
        Assert.DoesNotContain("call point", Said(document, corridor) + Said(document, office));

        // 40 m long, the office's far corners are 19 m along the corridor and 21.5 m across the office from either: within 45 m. 60 m long, the
        // office entered only at its middle, they are 29 m and 31 m - 60 m (19.5).
        Assert.DoesNotContain("walked", Said(document, corridor) + Said(document, office));
        (document, corridor, office) = Offices(60000);
        Put(document, ComponentForm.FireAlarmCallPoint, 1000, 200, 1355);
        var east = Put(document, ComponentForm.FireAlarmCallPoint, 59000, 200, 1355);
        Assert.Contains("from the nearest manual call point, walked - BS 5839-1 (2025, 19.5) asks no more than 45 m", Said(document, corridor) + Said(document, office));

        // One in the office by its door as well: its corners 31 m from it.
        Put(document, ComponentForm.FireAlarmCallPoint, 30000, 2300, 1355);
        Assert.DoesNotContain("walked", Said(document, corridor) + Said(document, office));

        // Sprinklers do not change what is asked, as they do in the US: without the east one its exit has none by it.
        document.Remove(east);
        document.ProjectInformation.Sprinklered = true;
        Assert.Contains("no manual call point by its final exit", Said(document, corridor));
    }

    [Fact]
    public void TheAlarmIsSixtyFiveDecibelsThroughoutAndSeventyFiveAtTheBedhead()
    {
        // The meeting room, 36 m², under 60 and no corridor: 60 dB(A) is asked. Its farthest point from the door, (15562.5, 562.5), is 6.07 m from
        // it and 15.07 m from the sounder: 100 - 23.56 - 20 = 56.4.
        var (document, office, meeting, _) = TwoRooms();
        var said = Said(document, meeting);
        Assert.Contains("the alarm is about 56 dB(A) at its quietest, worked out from the sounders with the doors shut - BS 5839-1 (2025) asks 60 dB(A)", said);
        Assert.DoesNotContain("the alarm is", Said(document, office));

        // The office's own farthest point is 8.9 m from the sounder: 81 dB(A). Over a background noise of 70 it is enough; of 80, 85 is asked.
        office.BackgroundNoise = 70;
        Assert.DoesNotContain("the alarm is", Said(document, office));
        office.BackgroundNoise = 80;
        Assert.Contains("the alarm is about 81 dB(A) at its quietest, worked out from the sounders with the doors shut - BS 5839-1 (2025) asks 85 dB(A): 5 dB over the 80 dB(A) of background noise given for it", Said(document, office));

        // A sounder in the meeting room: enough.
        Put(document, ComponentForm.FireAlarmSounder, 13000, 3000, 2300);
        Assert.DoesNotContain("the alarm is", Said(document, meeting));

        // A hotel bedroom with a bed, the sounder out in the corridor through its fire door: well short of 75 at the bedhead; one in it, enough.
        var hotel = Building("Hotel");
        Wall(hotel, 0, 0, 10000, 0);
        Wall(hotel, 10000, 0, 10000, 6000);
        Wall(hotel, 10000, 6000, 0, 6000);
        Wall(hotel, 0, 6000, 0, 0);
        Door(hotel, Wall(hotel, 0, 2000, 10000, 2000), 5000, "Fire Door FD30S - 900 x 2100");
        Room(hotel, "Corridor", 5000, 1000);
        var bedroom = Room(hotel, "Bedroom 1", 5000, 4000);
        Put(hotel, ComponentForm.Bed, 3000, 4000, 0);
        Put(hotel, ComponentForm.FireAlarmSounder, 5000, 1000, 2300);
        Assert.Contains("at the head of its bed, worked out from the sounders with the doors shut - BS 5839-1 (2025) asks 75 dB(A) at the bedhead with the doors closed", Said(hotel, bedroom));
        Put(hotel, ComponentForm.FireAlarmSounder, 7000, 4000, 2300);
        Assert.DoesNotContain("the alarm is", Said(hotel, bedroom));
    }

    [Fact]
    public void AUsHornIsSeventyFiveAtThePillowAndFifteenOverTheAmbient()
    {
        // A hotel guest room behind its door, the horn in the corridor: short at the pillow (18.4.6.1); a horn in it, enough.
        var hotel = Building("Hotel", us: true);
        Wall(hotel, 0, 0, 10000, 0);
        Wall(hotel, 10000, 0, 10000, 6000);
        Wall(hotel, 10000, 6000, 0, 6000);
        Wall(hotel, 0, 6000, 0, 0);
        Door(hotel, Wall(hotel, 0, 2000, 10000, 2000), 5000, "Interior Door - 32 x 80 in");
        Room(hotel, "Corridor", 5000, 1000);
        var guest = Room(hotel, "Guest Room 101", 5000, 4000);
        Put(hotel, ComponentForm.Bed, 3000, 4000, 0, us: true);
        Put(hotel, ComponentForm.FireAlarmSounder, 5000, 1000, 2100, us: true);
        Assert.Contains("worked out from the horns with the doors shut - NFPA 72 (18.4.6.1) asks 75 dBA at the pillow where people sleep", Said(hotel, guest));
        Put(hotel, ComponentForm.FireAlarmSounder, 7000, 4000, 2100, us: true);
        Assert.DoesNotContain("the alarm is", Said(hotel, guest));

        // An office 30 ft square, its horn - 88 dBA at 10 ft, 97.68 at 1 m - on a wall's middle: its quietest point, pulled in from a far corner, is
        // 9.53 m off, 78.1 dBA. Over an ambient of 60 that is enough; of 65, 80 is asked in public mode (18.4.4.1).
        var document = Building("Office", us: true);
        var office = Box(document, 0, 0, 30 * Foot, 30 * Foot, "Office 1");
        Put(document, ComponentForm.FireAlarmSounder, 15 * Foot, 30, 2100, us: true);
        Assert.Equal(97.68, Type(document, ComponentForm.FireAlarmSounder, us: true).SoundOutput, 2);
        Assert.DoesNotContain("the alarm is", Said(document, office));
        office.BackgroundNoise = 60;
        Assert.DoesNotContain("the alarm is", Said(document, office));
        office.BackgroundNoise = 65;
        Assert.Contains("the alarm is about 78 dBA at its quietest, worked out from the horns with the doors shut - NFPA 72 (18.4.4.1) asks 15 dB over the 65 dBA of background noise given for it in public mode, 80 dBA", Said(document, office));
    }

    /// <summary>A guest room and a boiler room off a corridor, the corridor's door to the outside at its west end.</summary>
    private static (BimDocument Document, Room Guest, Room Boiler) Hotel(string type = "Hotel", string guestName = "Guest Room 101")
    {
        var document = Building(type, us: true);
        Wall(document, 0, 0, 20000, 0);
        Wall(document, 20000, 0, 20000, 10000);
        Wall(document, 20000, 10000, 0, 10000);
        var west = Wall(document, 0, 10000, 0, 0);
        var corridor = Wall(document, 0, 4000, 20000, 4000);
        Wall(document, 10000, 4000, 10000, 10000);
        Door(document, corridor, 5000, "Interior Door - 32 x 80 in");
        Door(document, corridor, 15000, "Interior Door - 32 x 80 in");
        Door(document, west, 8000, "Exterior Door - 36 x 80 in");
        Room(document, "Corridor", 10000, 2000);
        var guest = Room(document, guestName, 5000, 7000);
        var boiler = Room(document, "Boiler Room", 15000, 7000);
        return (document, guest, boiler);
    }

    [Fact]
    public void CarbonMonoxideDetectionIsInTheSleepingUnitsOfABuildingThatBurnsFuel()
    {
        // Nothing burns: nothing asked.
        var (document, guest, boiler) = Hotel();
        Assert.DoesNotContain("carbon monoxide", Said(document, guest));

        // A gas boiler in the boiler room, open to the corridor: the guest room asks it, in it or by its door (915.1.4, 915.2.2).
        var gas = Put(document, ComponentForm.Boiler, 15000, 9000, 1100);
        Assert.True(Type(document, ComponentForm.Boiler).BurnsGas);
        Assert.Contains("no carbon monoxide detection in it or by its door - the building has Boiler - Gas Combi burning fuel in the Boiler Room, open to the rest of it, with no detection on that room's ceiling (915.1.4)", Said(document, guest));

        // Detection on the boiler room's ceiling does for it (915.1.4, exception 2).
        var onCeiling = Put(document, ComponentForm.CarbonMonoxideAlarm, 15000, 7000);
        Assert.DoesNotContain("carbon monoxide", Said(document, guest));
        document.Remove(onCeiling);

        // An alarm in the corridor 1 m from the guest room's door, (5000, 4000): within 10 ft; 3.5 m off, not.
        var outside = Put(document, ComponentForm.CarbonMonoxideAlarm, 5000, 3000);
        Assert.DoesNotContain("carbon monoxide", Said(document, guest));
        outside.Location = new Point2D(5000, 500);
        Assert.Contains("no carbon monoxide detection in it or by its door", Said(document, guest));

        // A gas fireplace in the guest room itself: in it, the corridor's not enough (915.2.2).
        outside.Location = new Point2D(5000, 3000);
        Put(document, ComponentForm.GasFire, 2000, 9500, 0, us: true);
        Assert.Contains("burns fuel in it (915.1.2), and the IBC (915.1.1, 915.2.2) asks it in the sleeping unit itself", Said(document, guest));
        Put(document, ComponentForm.CarbonMonoxideAlarm, 5000, 7000);
        Assert.DoesNotContain("carbon monoxide", Said(document, guest));

        // An office is not asked; a school's classroom is (915.2.3).
        (document, guest, _) = Hotel("Office", "Office 101");
        Put(document, ComponentForm.Boiler, 15000, 9000, 1100);
        Assert.DoesNotContain("carbon monoxide", Said(document, guest));
        (document, guest, _) = Hotel("Elementary School", "Classroom 1");
        Put(document, ComponentForm.Boiler, 15000, 9000, 1100);
        Assert.Contains("no carbon monoxide detection in it - the building has Boiler - Gas Combi burning fuel in the Boiler Room", Said(document, guest));
        Assert.Contains("915.2.3", Said(document, guest));

        // A dormitory's private garage, open to the corridor, nothing burning: asked (915.1.5).
        (document, guest, boiler) = Hotel("Student Housing", "Bedroom 1");
        boiler.Name = "Garage";
        Assert.Contains("an attached private garage, the Garage, open to it and no more than a storey away (915.1.5)", Said(document, guest));
    }

    [Fact]
    public void TheSoundAndTheNoiseAreKeptAndShown()
    {
        var (document, office, _, _) = TwoRooms();
        office.BackgroundNoise = 55;
        var sounder = Type(document, ComponentForm.FireAlarmSounder);
        Assert.Equal(100, sounder.SoundOutput);
        sounder.SoundOutput = 103;
        var path = Path.Combine(Path.GetTempPath(), $"bs5839-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var read = ProjectFile.Load(path);
            Assert.Equal(55, read.All<Room>().Single(room => room.Name == "Open Office").BackgroundNoise);
            Assert.Equal(103, read.FindType<ComponentType>(sounder.Id)!.SoundOutput);
        }
        finally { File.Delete(path); }

        // Shown on a room where the building has sounders: "Not given", or the level; a US horn's output at 10 ft.
        string? Shown(IEnumerable<BIMDesigner.Core.Parameters.ParameterValue> values, string name) => values.FirstOrDefault(value => value.Name.StartsWith(name, StringComparison.Ordinal))?.Value?.ToString();
        BIMDesigner.Core.Parameters.ParameterValue Noise() => office.GetInstanceParameters(document).First(value => value.Name == "Background Noise");
        Assert.Equal("55 dB(A)", Noise().Value);
        Assert.True(Noise().TrySet("Not given"));
        Assert.Null(office.BackgroundNoise);
        Assert.True(Noise().TrySet("62.5 dB(A)"));
        Assert.Equal(62.5, office.BackgroundNoise);
        Assert.Equal("103", Shown(sounder.GetTypeParameters(document), "Sound Output (dB(A) at 1 m"));
    }
}
