using System.Globalization;
using System.Text.RegularExpressions;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// A US building's fire alarm system and a US home's alarms where the IBC, the IRC and NFPA 72 (2019) put them (round 250): the building's group and its
/// people, how far a detector and a strobe reach, beams and sloping ceilings, pull stations by the exits, and Chapter 29's distances in a home.
/// </summary>
[Collection("Wpf")]
public class FireAlarmSpacingTests
{
    private const double Foot = 304.8, Half = 62.5, High = 3000;

    private static BimDocument Us(string building)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        document.ProjectInformation.BuildingType = building;
        return document;
    }

    private static Wall Wall(BimDocument document, double x0, double y0, double x1, double y1, string type = "Interior - Partition 125mm", int level = 0)
    {
        var wall = new Wall
        {
            Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id,
            LevelId = document.Levels[level].Id, UnconnectedHeight = High
        };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type = "Interior Door - 32 x 80 in")
    {
        var door = new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id, LevelId = wall.LevelId, DistanceAlongWall = along };
        document.Add(door);
        return door;
    }

    private static Room Room(BimDocument document, string name, double x, double y, double height = High, string dwelling = "", int level = 0)
    {
        var room = new Room { LevelId = document.Levels[level].Id, Location = new Point2D(x, y), Name = name, UpperLimitOffset = height, Dwelling = dwelling };
        document.Add(room);
        return room;
    }

    /// <summary>A room by itself, its walls' faces x to x + width and y to y + depth, mm.</summary>
    private static Room Box(BimDocument document, double x, double y, double width, double depth, string name, double height = High, int level = 0)
    {
        var (x0, y0, x1, y1) = (x - Half, y - Half, x + width + Half, y + depth + Half);
        Wall(document, x0, y0, x1, y0, level: level);
        Wall(document, x1, y0, x1, y1, level: level);
        Wall(document, x1, y1, x0, y1, level: level);
        Wall(document, x0, y1, x0, y0, level: level);
        return Room(document, name, x + width / 2, y + depth / 2, height, level: level);
    }

    private static ComponentType Type(BimDocument document, ComponentForm form) =>
        document.TypesOf<ComponentType>().Where(type => type.Form == form).OrderByDescending(type => type.TypeMark.StartsWith("US-", StringComparison.Ordinal)).First();

    /// <summary>A fitting up against the ceiling, or standing at a height over the floor.</summary>
    private static Component Put(BimDocument document, ComponentForm form, double x, double y, double? foot = null, int level = 0, Vector2D? facing = null)
    {
        var type = Type(document, form);
        var piece = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[level].Id, Location = new Point2D(x, y), Elevation = foot ?? High - type.Height };
        if (facing is { } way) piece.FaceToward(way);
        document.Add(piece);
        return piece;
    }

    /// <summary>A 75 cd horn and strobe with its back on a wall's face at a point, facing out of it, its foot 2100 over the floor: 83 in.</summary>
    private static Component Strobe(BimDocument document, double x, double y, double wayX, double wayY)
    {
        var way = new Vector2D(wayX, wayY);
        var depth = Type(document, ComponentForm.FireAlarmSounder).Depth;
        return Put(document, ComponentForm.FireAlarmSounder, x + wayX * depth / 2, y + wayY * depth / 2, 2100, facing: way);
    }

    private static string Said(BimDocument document, Room room) => Alarms.Verdict(document, room) ?? string.Empty;

    /// <summary>The square metres a verdict says are out of reach.</summary>
    private static double Bare(string said, string of)
    {
        var match = Regex.Match(said, @"([\d.,]+) m² of " + of);
        return match.Success ? double.Parse(match.Groups[1].Value, CultureInfo.CurrentCulture) : 0;
    }

    private static void Ceiling(BimDocument document, double x, double y, double width, double depth, double height)
    {
        var ceiling = new Ceiling { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<CeilingType>().First().Id, HeightOffset = height };
        ceiling.SetBoundary(new[] { new Point2D(x, y), new Point2D(x + width, y), new Point2D(x + width, y + depth), new Point2D(x, y + depth) });
        document.Add(ceiling);
    }

    private static IReadOnlyList<PlacementProblem> Problems(BimDocument document, Component piece) => Alarms.Problems(document, piece, ClearanceStandard.Irc);

    [Fact]
    public void TheTablesGiveNfpa72sFigures()
    {
        // 0.7 of 30 ft, as half a 30 ft square's diagonal: 21.2 ft. A 50 ft heat detector to 10 ft high; 0.64 of it at 20 ft; 0.34 of it at 30 ft.
        Assert.Equal(21.213, Nfpa72.Reach(Nfpa72.SmokeSpacing) / Foot, 3);
        Assert.Equal(50, Nfpa72.HeatSpacing(50 * Foot, 10 * Foot) / Foot, 6);
        Assert.Equal(32, Nfpa72.HeatSpacing(50 * Foot, 20 * Foot) / Foot, 6);
        Assert.Equal(17, Nfpa72.HeatSpacing(50 * Foot, 30 * Foot) / Foot, 6);

        // Never asked closer than 0.4 of the ceiling's height: a 25 ft detector at 30 ft, 12 ft and not 8.5.
        Assert.Equal(12, Nfpa72.HeatSpacing(25 * Foot, 30 * Foot) / Foot, 6);

        // Table 18.5.5.5.1(a): 75 cd a 45 ft square, 110 a 54 ft one; four of 30 cd a 60 ft one; a 60 ft one asks 135 of one. (b): 110 cd on a ceiling, 53 ft.
        Assert.Equal(new[] { 0.0, 20, 45, 54 }, new[] { 14.0, 15, 75, 110 }.Select(candela => Math.Round(Nfpa72.WallSquare(candela) / Foot, 6)));
        Assert.Equal(60, Nfpa72.FourSquare(30) / Foot, 6);
        Assert.Equal(135, Nfpa72.WallCandela(60 * Foot));
        Assert.Null(Nfpa72.WallCandela(131 * Foot));
        Assert.Equal(53, Nfpa72.CeilingSquare(110, 9 * Foot) / Foot, 6);
        Assert.Equal(0, Nfpa72.CeilingSquare(110, 31 * Foot));
        Assert.Equal(60, Nfpa72.CeilingCandela(40 * Foot, 9 * Foot));

        // IBC Table 907.5.2.3.2: none to 5 units, 2 to 25, 9 to 100, 5 % to 1,000, then 3 to each 100 more.
        Assert.Equal(new[] { 0, 2, 2, 4, 9, 50, 53 }, new[] { 5, 6, 25, 26, 100, 1000, 1001 }.Select(Nfpa72.VisibleUnits));
    }

    [Fact]
    public void ABuildingsGroupIsToldByItsTypeAndItsPeopleAskAFireAlarm()
    {
        var document = Us("Office");
        foreach (var (type, group) in new[]
                 {
                     ("Office", IbcGroup.Business), ("Medical Clinic", IbcGroup.Business), ("University", IbcGroup.Business), ("Elementary School", IbcGroup.Educational), ("Day Care", IbcGroup.Educational),
                     ("Retail Store", IbcGroup.Mercantile), ("Hotel", IbcGroup.Transient), ("Student Housing", IbcGroup.Dormitory), ("Residence Hall", IbcGroup.Dormitory), ("Nursing Home", IbcGroup.Nursing),
                     ("Assisted Living Facility", IbcGroup.AssistedLiving), ("Hospital", IbcGroup.Hospital), ("Restaurant", IbcGroup.Assembly), ("Warehouse", IbcGroup.Storage), ("Self Storage", IbcGroup.SelfStorage),
                     ("Factory", IbcGroup.Factory), ("Courthouse", IbcGroup.Business)
                 })
        {
            document.ProjectInformation.BuildingType = type;
            Assert.Equal((type, group), (type, IbcOccupancy.Group(document)));
            Assert.True(IbcOccupancy.Applies(document), type);
        }

        // A US residence is a home, by the IRC - not a hall of residence; in England the word alone is not taken as one.
        document.ProjectInformation.BuildingType = "Private Residence";
        Assert.Equal(BuildingUse.House, FireDesign.UseOf(document));
        document.ProjectInformation.BuildingType = "Residence Hall";
        Assert.Equal(BuildingUse.Other, FireDesign.UseOf(document));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        document.ProjectInformation.BuildingType = "Residence";
        Assert.Equal(BuildingUse.Other, FireDesign.UseOf(document));

        // An office 30 by 50 ft is 1,500 sq ft, 10 people at 150 gross; a conference room 30 by 20 ft, 40 at 15 net. 50 in all: no alarm asked of Group B.
        document = Us("Office");
        var office = Box(document, 0, 0, 30 * Foot, 50 * Foot, "Open Office");
        var meeting = Box(document, 0, 20000, 30 * Foot, 20 * Foot, "Conference Room");
        Assert.Equal(50, IbcOccupancy.Loads(document).Total);
        Assert.Null(IbcOccupancy.AlarmAsked(document));
        Assert.Null(Alarms.Verdict(document, office));
        Assert.Null(Alarms.Verdict(document, meeting));

        // 490 in the conference room by its own number, and 10 in the office: 500, asked (907.2.2) - said on the largest room, no other.
        meeting.OccupantCount = 490;
        Assert.Contains("it holds 500 people in Group B, 500 or more (907.2.2)", IbcOccupancy.AlarmAsked(document));
        Assert.StartsWith("Alarms: no fire alarm control unit, manual pull station or horns in the building - it holds 500 people in Group B, 500 or more (907.2.2), where the IBC (907.2) asks", Said(document, office));
        Assert.Null(Alarms.Verdict(document, meeting));

        // 101 on the storey over the lowest level of exit discharge: asked too, and 100 not.
        document = Us("Office");
        Box(document, 0, 0, 30 * Foot, 50 * Foot, "Open Office");
        var upstairs = Box(document, 0, 0, 30 * Foot, 50 * Foot, "Open Office", level: 1);
        upstairs.OccupantCount = 100;
        Assert.Null(IbcOccupancy.AlarmAsked(document));
        upstairs.OccupantCount = 101;
        Assert.Contains("101 of its people in Group B are above the lowest level of exit discharge, more than 100 (907.2.2)", IbcOccupancy.AlarmAsked(document));

        // A school's classrooms: 1,020 sq ft at 20 net is 51 people, more than 50 (907.2.3).
        document = Us("Elementary School");
        Box(document, 0, 0, 30 * Foot, 34 * Foot, "Classroom 1");
        Assert.Contains("it holds 51 people in Group E, more than 50 (907.2.3)", IbcOccupancy.AlarmAsked(document));
    }

    [Fact]
    public void AnOfficeIsNoLongerAskedAHomesSmokeAlarms()
    {
        // Before round 250 every US room was told of the IRC's smoke alarm on every storey.
        var document = Us("Office");
        var office = Box(document, 0, 0, 5000, 5000, "Office 1");
        Assert.Null(Alarms.Verdict(document, office));
        Put(document, ComponentForm.ConsumerUnit, 200, 200, 1200);
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Text.Contains("smoke alarm"));

        // A house still is, and a flat over a shop.
        document.ProjectInformation.BuildingType = "House";
        Assert.Contains("no smoke alarm on this storey - IRC R314.3", Said(document, office));
        Assert.Contains(MepSystems.Problems(document), problem => problem.Text.Contains("no smoke alarm on"));
        document.ProjectInformation.BuildingType = "Retail Store";
        Assert.Null(Alarms.Verdict(document, office));
        office.Dwelling = "Apt 1";
        Assert.Contains("no smoke alarm on this storey", Said(document, office));
    }

    [Fact]
    public void ASmokeDetectorReachesTwentyOneFeetOfItsCeiling()
    {
        // A room 10 ft by 40: from its middle to a corner √(5² + 20²) = 20.6 ft - reached by one detector. 10 by 43: 22.1 - not.
        var document = Us("Office");
        var narrow = Box(document, 0, 0, 40 * Foot, 10 * Foot, "Office 1");
        Put(document, ComponentForm.SmokeDetector, 20 * Foot, 5 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, narrow));
        var longer = Box(document, 0, 5000, 46 * Foot, 10 * Foot, "Office 2");
        Put(document, ComponentForm.SmokeDetector, 23 * Foot, 5000 + 5 * Foot);
        Assert.Contains("of its ceiling is out of its detector's reach - NFPA 72 (17.7.3.2.3.1)", Said(document, longer));

        // A room 40 ft square, one in its middle: the square less a circle of 21.21 ft, whose four segments beyond the walls are 11.5 sq ft each -
        // 1600 - (1413.7 - 46.0) = 232.3 sq ft, 21.6 m².
        document = Us("Office");
        var square = Box(document, 0, 0, 40 * Foot, 40 * Foot, "Office 1");
        var middle = Put(document, ComponentForm.SmokeDetector, 20 * Foot, 20 * Foot);
        Assert.InRange(Bare(Said(document, square), "its ceiling"), 21.6 * 0.97, 21.6 * 1.03);

        // What the plan shades: the same.
        Assert.InRange(FireAlarmSystem.Gaps(document, document.Levels[0].Id).Sum(Polygon2D.Area) / 1e6, 21.6 * 0.97, 21.6 * 1.03);

        // Four, 20 ft apart and 10 ft from the walls: all of it, and nothing shaded.
        document.Remove(middle);
        foreach (var (x, y) in new[] { (10, 10), (30, 10), (10, 30), (30, 30) }) Put(document, ComponentForm.SmokeDetector, x * Foot, y * Foot);
        Assert.DoesNotContain("ceiling", Said(document, square));
        Assert.Empty(FireAlarmSystem.Gaps(document, document.Levels[0].Id));

        // With no detector in it a room is not asked one - unless detection is throughout (17.5.3.1).
        var other = Box(document, 0, 20000, 3000, 3000, "Office 2");
        Assert.Null(Alarms.Verdict(document, other));
        document.ProjectInformation.DetectionThroughout = true;
        Assert.Contains("no automatic fire detector in it - the project's detection is throughout", Said(document, other));
    }

    [Fact]
    public void RoomsOpenToEachOtherAreOneCeilingAndOneLight()
    {
        // 40 ft by 20, parted by a line across its middle: a detector on it 10 ft from each side, 22.4 ft from the corners - 21.2 reached; one in the
        // west half's middle covers that half, 14.1 ft from its corners, and reaches 21.2 into the other.
        var document = Us("Office");
        var west = Box(document, 0, 0, 40 * Foot, 20 * Foot, "Conference Room");
        west.Location = new Point2D(5 * Foot, 10 * Foot);
        var east = Room(document, "Waiting Area", 35 * Foot, 10 * Foot);
        document.Add(new RoomSeparator { LevelId = document.Levels[0].Id, Start = new Point2D(20 * Foot, -Half), End = new Point2D(20 * Foot, 20 * Foot + Half) });
        Assert.InRange(west.GetBoundary(document).Area / 1e6, 36, 38);
        Put(document, ComponentForm.SmokeDetector, 10 * Foot, 10 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, west));
        Assert.DoesNotContain("detector", Said(document, east));

        // Detection throughout: the east half's far part is out of its reach, by its one detector's place in the west - not a room with none.
        document.ProjectInformation.DetectionThroughout = true;
        Assert.InRange(Bare(Said(document, east), "its ceiling"), 1, 36);
        Assert.DoesNotContain("no automatic fire detector", Said(document, east));

        // One strobe on the west end's wall sees 45 ft deep across the line: both halves; behind a wall in its place, not.
        Strobe(document, 0, 10 * Foot, 1, 0);
        Assert.DoesNotContain("visible", Said(document, west) + Said(document, east));
        Assert.DoesNotContain("strobe", Said(document, west) + Said(document, east));
        document.Remove(document.All<RoomSeparator>().Single());
        Wall(document, 20 * Foot, -Half, 20 * Foot, 20 * Foot + Half);
        Assert.Contains("no visible alarm in it", Said(document, east));
    }

    [Fact]
    public void BeamsPartACeilingIntoPocketsOrHalveTheSpacingAcrossThem()
    {
        // A room 60 by 30 ft and 3 m high, 1,800 sq ft: over the 900 a small room's beams are taken as smooth in. Two W12x26 across it 20 ft apart,
        // 310 deep - more than a tenth of 3000 - their pockets 6.1 m wide, more than 0.4 of it: one in the middle pocket leaves the other two, 1,200 sq ft, 111.5 m².
        BimDocument Beamed(string type, params double[] at)
        {
            var made = Us("Office");
            Box(made, 0, 0, 60 * Foot, 30 * Foot, "Open Office");
            var beam = made.TypesOf<BeamType>().First(each => each.Name == type);
            foreach (var x in at) made.Add(new Beam { TypeId = beam.Id, LevelId = made.Levels[1].Id, Start = new Point2D(x * Foot, -Half), End = new Point2D(x * Foot, 30 * Foot + Half) });
            return made;
        }

        var document = Beamed("W12x26", 20, 40);
        var room = document.All<Room>().Single();
        Put(document, ComponentForm.SmokeDetector, 30 * Foot, 15 * Foot);
        var said = Said(document, room);
        Assert.Contains("NFPA 72 (17.7.3.2.4.2) asks a smoke detector in each pocket between beams", said);
        Assert.InRange(Bare(said, "its ceiling"), 111.5 * 0.97, 111.5 * 1.03);
        Put(document, ComponentForm.SmokeDetector, 10 * Foot, 15 * Foot);
        Put(document, ComponentForm.SmokeDetector, 50 * Foot, 15 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, room));

        // W10x12, 251 deep, less than a tenth: a smooth ceiling, two detectors 30 ft apart cover it.
        document = Beamed("W10x12", 20, 40);
        room = document.All<Room>().Single();
        Put(document, ComponentForm.SmokeDetector, 15 * Foot, 15 * Foot);
        Put(document, ComponentForm.SmokeDetector, 45 * Foot, 15 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, room));

        // The deep ones 3 ft apart, 914 - less than 0.4 of 3000: half the spacing across them, 15 ft. The same two do not do; four do.
        document = Beamed("W12x26", Enumerable.Range(1, 19).Select(i => i * 3.0).ToArray());
        room = document.All<Room>().Single();
        Put(document, ComponentForm.SmokeDetector, 15 * Foot, 15 * Foot);
        Put(document, ComponentForm.SmokeDetector, 45 * Foot, 15 * Foot);
        Assert.Contains("NFPA 72 (17.7.3.2.4.2) asks smoke detectors half their", Said(document, room));
        document = Beamed("W12x26", Enumerable.Range(1, 19).Select(i => i * 3.0).ToArray());
        room = document.All<Room>().Single();
        foreach (var x in new[] { 7.5, 22.5, 37.5, 52.5 }) Put(document, ComponentForm.SmokeDetector, x * Foot, 15 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, room));
    }

    [Fact]
    public void WhatADetectorDoesNotReachIsShadedOnThePlanFilledNotOnlyOutlined()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (System.Windows.Application.Current is null) new BIMDesigner.UI.App().InitializeComponent();

                // 60 ft by 30, a detector 15 ft from the west end: 21 ft of reach, so the ceiling past 36 ft along its middle is bare.
                var document = Us("Office");
                var room = Box(document, 0, 0, 60 * Foot, 30 * Foot, "Office");
                Put(document, ComponentForm.SmokeDetector, 15 * Foot, 15 * Foot);
                var level = document.Levels[0].Id;
                var gaps = FireAlarmSystem.Gaps(document, level);
                Assert.NotEmpty(gaps);

                var plan = new BIMDesigner.UI.Controls.PlanView { Document = document, ActiveLevelId = level };
                object Call(string name, object with) => typeof(BIMDesigner.UI.Controls.PlanView)
                    .GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(plan, new[] { with })!;
                var shape = (System.Windows.Media.Geometry)Call("Outlines", gaps);
                System.Windows.Point On(double x, double y) => (System.Windows.Point)Call("ModelToScreen", new Point2D(x * Foot, y * Foot));
                Assert.True(shape.FillContains(On(50, 15)));
                Assert.True(shape.FillContains(On(37, 15)));
                Assert.False(shape.FillContains(On(35, 15)));
                Assert.False(shape.FillContains(On(15, 15)));
                Assert.False(shape.FillContains(On(62, 15)));

                // A second one where the first ends: nothing left to shade.
                Put(document, ComponentForm.SmokeDetector, 45 * Foot, 15 * Foot);
                Assert.Empty(FireAlarmSystem.Gaps(document, level));
                Assert.DoesNotContain("ceiling", Said(document, room));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [Fact]
    public void AHeatDetectorReachesLessTheHigherItsCeilingAndUnderBeams()
    {
        // A room 40 ft square, one listed for 50 ft in its middle, 28.3 ft from its corners: 35.4 ft of reach under 10 ft, 22.6 under 20 (32 ft of spacing).
        BimDocument Hot(double height)
        {
            var made = Us("Warehouse");
            Box(made, 0, 0, 40 * Foot, 40 * Foot, "Warehouse", height);
            Put(made, ComponentForm.HeatDetector, 20 * Foot, 20 * Foot, height - 55);
            return made;
        }

        var document = Hot(10 * Foot);
        Assert.DoesNotContain("ceiling", Said(document, document.All<Room>().Single()));
        document = Hot(20 * Foot);
        Assert.Contains("(Table 17.6.3.5.1)", Said(document, document.All<Room>().Single()));

        // One listed for 25 ft, 17.7 ft of reach: not even under 10 ft.
        document = Hot(10 * Foot);
        Type(document, ComponentForm.HeatDetector).ListedSpacing = 25 * Foot;
        Assert.Contains("NFPA 72 (17.6.3.1.1)", Said(document, document.All<Room>().Single()));

        // Under a beam over 18 in deep and bays over 8 ft wide, each bay its own (17.6.3.3.1): the bay without one is bare.
        document = Hot(10 * Foot);
        var room = document.All<Room>().Single();
        var beam = document.TypesOf<BeamType>().First(type => type.Name == "Concrete 300x500");
        document.Add(new Beam { TypeId = beam.Id, LevelId = document.Levels[0].Id, StartOffset = 10 * Foot, EndOffset = 10 * Foot, Start = new Point2D(25 * Foot, -Half), End = new Point2D(25 * Foot, 40 * Foot + Half) });
        var said = Said(document, room);
        Assert.Contains("NFPA 72 (17.6.3.3.1)", said);

        // 15 ft by 40 beyond the beam: 600 sq ft, 55.7 m².
        Assert.InRange(Bare(said, "its ceiling"), 55.7 * 0.97, 55.7 * 1.03);
    }

    [Fact]
    public void AStrobeCoversARoomByItsCandela()
    {
        // A conference room 30 ft square: nothing asked until a system is designed, then one strobe - 75 cd on a wall's middle, good for 45 ft.
        var document = Us("Office");
        var room = Box(document, 0, 0, 30 * Foot, 30 * Foot, "Conference Room");
        Assert.Null(Alarms.Verdict(document, room));
        var bare = Box(document, 0, 60000, 30 * Foot, 30 * Foot, "Conference Room 2");
        Strobe(document, 15 * Foot, 0, 0, 1);
        Assert.DoesNotContain("strobe", Said(document, room));
        Assert.Contains("no visible alarm in it - the IBC (907.5.2.3.1)", Said(document, bare));

        // In its corner it is as wide each way as to the farther side: 60 ft, 135 cd.
        document = Us("Office");
        room = Box(document, 0, 0, 30 * Foot, 30 * Foot, "Conference Room");
        Strobe(document, 100, 0, 0, 1);
        Assert.Contains("one where it is would need 135 cd", Said(document, room));

        // 60 ft wide and 30 deep: from the middle of its long side 135 cd too; two of 75, 15 ft from its ends, cover it.
        document = Us("Office");
        room = Box(document, 0, 0, 60 * Foot, 30 * Foot, "Conference Room");
        var one = Strobe(document, 30 * Foot, 0, 0, 1);
        var said = Said(document, room);
        Assert.Contains("beyond its wall strobe's 75 cd, good for a square", said);
        Assert.Contains("one where it is would need 135 cd - NFPA 72 (18.5.5.5.1, Table 18.5.5.5.1(a))", said);

        // 7.5 ft each end by 30: 450 sq ft, 41.8 m².
        Assert.InRange(Bare(said, "it"), 41.8 * 0.96, 41.8 * 1.04);
        document.Remove(one);
        Strobe(document, 15 * Foot, 0, 0, 1);
        Strobe(document, 45 * Foot, 0, 0, 1);
        Assert.DoesNotContain("strobe", Said(document, room));

        // On its ceiling 110 cd is good for 53 ft: not for 60.
        document = Us("Office");
        room = Box(document, 0, 0, 60 * Foot, 30 * Foot, "Conference Room");
        Put(document, ComponentForm.VisualAlarm, 30 * Foot, 15 * Foot);
        Assert.Contains("beyond its ceiling strobe's 110 cd", Said(document, room));
        Type(document, ComponentForm.VisualAlarm).Candela = 0;
        Assert.Contains("its visible alarm's candela is not given on its type", Said(document, room));
    }

    [Fact]
    public void ACeilingStrobeHangsFromItsCeilingItsLensBelowAndIsWiredFromAbove()
    {
        // 60 deep: its base the upper 30, its lens the lower; wired at its top. The UK's beacon stays on its wall, wired from behind.
        var document = Us("Office");
        var strobe = document.TypesOf<ComponentType>().Single(type => type.Name == "Strobe - Ceiling, 110 cd");
        Assert.True(ComponentModel.HangsFromCeiling(strobe));
        var parts = ComponentModel.Parts(strobe);
        Assert.Equal((30.0, 60.0), (parts.Single(part => part.Finish != ComponentModel.PartFinish.Glass).Bottom, parts.Single(part => part.Finish != ComponentModel.PartFinish.Glass).Top));
        Assert.Equal((0.0, 30.0), (parts.Single(part => part.Finish == ComponentModel.PartFinish.Glass).Bottom, parts.Single(part => part.Finish == ComponentModel.PartFinish.Glass).Top));
        var wired = Connectors.Of(strobe).Single();
        Assert.Equal((0.0, 60.0, 1.0), (wired.Forward, wired.Up, wired.Points.Up));

        var beacon = document.TypesOf<ComponentType>().Single(type => type.Name == "Visual Alarm Beacon - BS EN 54-23");
        Assert.False(ComponentModel.HangsFromCeiling(beacon));
        Assert.Equal(-45, Connectors.Of(beacon).Single().Forward);
    }

    [Fact]
    public void ACorridorsStrobesAreFifteenFeetFromItsEndsAndAHundredApart()
    {
        // 160 ft by 6: strobes 10, 80 and 150 ft along it - 70 ft apart. Without the middle one, 140 apart.
        var document = Us("Office");
        var corridor = Box(document, 0, 0, 160 * Foot, 6 * Foot, "Corridor");
        Strobe(document, 10 * Foot, 0, 0, 1);
        var middle = Strobe(document, 80 * Foot, 6 * Foot, 0, -1);
        Strobe(document, 150 * Foot, 0, 0, 1);
        Assert.DoesNotContain("visible", Said(document, corridor));
        document.Remove(middle);
        Assert.Contains("not between two within", Said(document, corridor));

        // The middle one alone: its ends 80 ft from it.
        document = Us("Office");
        corridor = Box(document, 0, 0, 160 * Foot, 6 * Foot, "Corridor");
        Strobe(document, 80 * Foot, 0, 0, 1);
        Assert.Contains("NFPA 72 (18.5.5.6.5) asks a corridor's within", Said(document, corridor));
    }

    /// <summary>An office a corridor's length long and 10 m deep: a corridor 2 m wide along its south, an exit at each end of it, one office off it.</summary>
    private static (BimDocument Document, Room Corridor, Room Office) Offices(double length)
    {
        const string brick = "Exterior - Brick on Block 330mm";
        var document = Us("Office");
        Wall(document, 0, 0, length, 0, brick);
        var east = Wall(document, length, 0, length, 10000, brick);
        Wall(document, length, 10000, 0, 10000, brick);
        var west = Wall(document, 0, 10000, 0, 0, brick);
        var between = Wall(document, 0, 2000, length, 2000);
        Door(document, between, length / 2);
        Door(document, east, 1000, "Exterior Door - 36 x 80 in");
        Door(document, west, 9000, "Exterior Door - 36 x 80 in");
        return (document, Room(document, "Corridor", length / 2, 1000), Room(document, "Open Office", length / 2, 6000));
    }

    [Fact]
    public void APullStationIsByEachExitAndNoMoreThanTwoHundredFeetsWalkAway()
    {
        // 50 m long: a pull station by its west exit only - the east exit has none within 5 ft; one by each, and nothing is said.
        var (document, corridor, office) = Offices(50000);
        Put(document, ComponentForm.FireAlarmCallPoint, 1000, 195, 1100);
        Assert.Contains("no manual pull station within", Said(document, corridor));
        Assert.DoesNotContain("walked", Said(document, corridor) + Said(document, office));
        Put(document, ComponentForm.FireAlarmCallPoint, 49000, 195, 1100);
        Assert.DoesNotContain("pull station", Said(document, corridor) + Said(document, office));

        // 80 m long, only the west one: the far corner of the office is more than 200 ft's walk from it. Sprinklered, neither is asked (907.4.2.1).
        (document, corridor, office) = Offices(80000);
        Put(document, ComponentForm.FireAlarmCallPoint, 1000, 195, 1100);
        Assert.Contains("from the nearest manual pull station, walked", Said(document, corridor) + Said(document, office));
        document.ProjectInformation.Sprinklered = true;
        Assert.DoesNotContain("pull station", Said(document, corridor) + Said(document, office));

        // Detectors and no pull station at all: one is asked even where it is sprinklered (907.2).
        (document, _, office) = Offices(50000);
        document.ProjectInformation.Sprinklered = true;
        foreach (var piece in document.All<Component>().ToList()) document.Remove(piece);
        Put(document, ComponentForm.SmokeDetector, 5000, 5000);
        Assert.Contains("no manual pull station in the building", Said(document, office));
    }

    [Fact]
    public void ADevicesHeightAndPlaceAreItsRules()
    {
        var document = Us("Office");
        var room = Box(document, 0, 0, 30 * Foot, 30 * Foot, "Office 1");
        Ceiling(document, 0, 0, 30 * Foot, 30 * Foot, High);

        // A detector up against the ceiling, 14 in down, and 24 in from a diffuser.
        var detector = Put(document, ComponentForm.SmokeDetector, 15 * Foot, 15 * Foot);
        Assert.Empty(Problems(document, detector));
        detector.Elevation -= 14 * 25.4;
        Assert.Contains(Problems(document, detector), problem => problem.Said.EndsWith("under the ceiling.") && problem.Rule.Contains("17.7.3.2.1"));
        detector.Elevation += 14 * 25.4;
        var diffuser = Put(document, ComponentForm.SupplyTerminal, 15 * Foot + 305 + 65 + 24 * 25.4, 15 * Foot);
        Assert.Contains(Problems(document, detector), problem => problem.Rule.Contains("36") || problem.Rule.Contains("914"));
        diffuser.Location = new Point2D(15 * Foot + 305 + 65 + 37 * 25.4, 15 * Foot);
        Assert.Empty(Problems(document, detector));

        // A heat detector 2 in from the wall on the ceiling: in its corner; 5 in is not, nor one on the wall 5 in down.
        var heat = Put(document, ComponentForm.HeatDetector, 65 + 2 * 25.4, 15 * Foot);
        Assert.Contains(Problems(document, heat), problem => problem.Said.Contains("in the corner of the ceiling"));
        heat.Location = new Point2D(65 + 5 * 25.4, 15 * Foot);
        Assert.Empty(Problems(document, heat));
        heat.Location = new Point2D(65, 15 * Foot);
        heat.Elevation -= 5 * 25.4;
        Assert.Empty(Problems(document, heat));

        // A pull station's handle 42 to 48 in: the library's at 1100 is 45.9; at 1200, 49.8.
        var pull = Put(document, ComponentForm.FireAlarmCallPoint, 30, 3000, 1100);
        Assert.Empty(Problems(document, pull));
        pull.Elevation = 1200;
        Assert.Contains(Problems(document, pull), problem => problem.Rule.Contains("907.4.2.2"));

        // A horn and strobe's lens 80 to 96 in: at 2100 it is; at 1900 and at 2350 it is not.
        var strobe = Strobe(document, 15 * Foot, 0, 0, 1);
        Assert.Empty(Problems(document, strobe));
        foreach (var foot in new[] { 1900.0, 2350 })
        {
            strobe.Elevation = foot;
            Assert.Contains(Problems(document, strobe), problem => problem.Rule.Contains("18.5.5.1"));
        }

        // A control unit with a smoke detector in its room is met; without one, not - but in a security room, watched all the time.
        var panel = Put(document, ComponentForm.FireAlarmPanel, 60, 6000, 1300);
        Assert.Empty(Problems(document, panel));
        document.Remove(detector);
        Assert.Contains(Problems(document, panel), problem => problem.Rule.Contains("907.4.1"));
        room.Name = "Security Office";
        Assert.Empty(Problems(document, panel));

        // England's own system is not asked NFPA 72's places, but BS 5839-1's (round 257): its call point 1.4 m up, near enough; its gaps by 7.5 m.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        Assert.Empty(Alarms.Problems(document, pull, ClearanceStandard.ApprovedDocumentM));
        Assert.DoesNotContain("NFPA 72", Said(document, room));
        Assert.Contains("BS 5839-1", Said(document, room));
    }

    [Fact]
    public void AHotelsRoomsHaveSmokeAlarmsAndSomeOfThemStrobes()
    {
        // Six guest rooms and a corridor, Group R-1: an alarm in each room (907.2.11.1), detection along the corridor (907.2.8.2), strobes in two (Table 907.5.2.3.2).
        var document = Us("Hotel");
        var rooms = Enumerable.Range(0, 6).Select(i => Box(document, i * 5000, 4000, 4500, 6000, $"Guest Room {i + 1}")).ToList();
        var corridor = Box(document, 0, 0, 29500, 2000, "Corridor");
        Assert.Contains("no smoke alarm in this sleeping room - the IBC (907.2.11.1)", Said(document, rooms[1]));
        Put(document, ComponentForm.SmokeAlarm, 7000, 7000);
        Assert.DoesNotContain("smoke alarm", Said(document, rooms[1]));
        Assert.Contains("it is Group R-1 (907.2.8.1)", string.Join(" ", rooms.Append(corridor).Select(room => Said(document, room))));

        Put(document, ComponentForm.FireAlarmPanel, 15000, 60, 1300);
        Assert.Contains("the IBC (907.2.8.2) asks an automatic smoke detection system", Said(document, corridor));
        Assert.Contains("0 of its 6 sleeping units have a visible alarm - the IBC (907.5.2.3.2, Table 907.5.2.3.2) asks 2", string.Join(" ", rooms.Append(corridor).Select(room => Said(document, room))));

        // For the pillow (18.5.5.8): 110 cd on the ceiling, less than 24 in under it, is not the 177 asked there.
        Put(document, ComponentForm.VisualAlarm, 7000, 7000);
        var bed = Put(document, ComponentForm.Bed, 7000, 8500, 0);
        Assert.Contains("asks 110 cd", Said(document, rooms[1]));
        Type(document, ComponentForm.VisualAlarm).Candela = 177;
        Assert.DoesNotContain("pillow", Said(document, rooms[1]));
        Assert.Equal(ComponentForm.Bed, document.FindType<ComponentType>(bed.TypeId)!.Form);
    }

    [Fact]
    public void ASlopingCeilingHasItsDetectorsByItsPeak()
    {
        // A room 20 ft by 30 under a gable of 30°, its ridge along the middle of the 20: a detector there is by the peak, one 8 ft off is not.
        var document = Us("Office");
        var room = Box(document, 0, 0, 20 * Foot, 30 * Foot, "Studio", 8000);
        var roof = new Roof { LevelId = document.Levels[1].Id, TypeId = document.TypesOf<RoofType>().First().Id };
        roof.SetBoundary(new[] { new Point2D(-300, -300), new Point2D(20 * Foot + 300, -300), new Point2D(20 * Foot + 300, 30 * Foot + 300), new Point2D(-300, 30 * Foot + 300) });
        roof.SetEdges(Enumerable.Range(0, 4).Select(i => new RoofEdge { DefinesSlope = i % 2 == 1, SlopeDegrees = 30 }));
        document.Add(roof);
        double Under(double x) => roof.UndersideAt(document, new Point2D(x, 15 * Foot)) - 55;
        var detector = Put(document, ComponentForm.SmokeDetector, 2 * Foot, 15 * Foot, Under(2 * Foot));
        Assert.InRange(FireAlarmSystem_FromPeak(document, room, detector.Location), 8 * Foot - 250, 8 * Foot + 250);
        var said = Said(document, room);
        Assert.Contains("NFPA 72 (17.7.3.3) asks the first row within", said);
        Assert.Contains("its ceiling rises 6.9 in 12", said);
        detector.Location = new Point2D(10 * Foot, 15 * Foot);
        detector.Elevation = Under(10 * Foot);
        Assert.DoesNotContain("17.7.3.3", Said(document, room));

        // A home's smoke alarm the same (Chapter 29).
        document.ProjectInformation.BuildingType = "House";
        var alarm = Put(document, ComponentForm.SmokeAlarm, 2 * Foot, 20 * Foot, Under(2 * Foot) + 10);
        Assert.Contains(Problems(document, alarm), problem => problem.Said.Contains("the highest line of a sloping ceiling"));
        alarm.Location = new Point2D(10 * Foot, 20 * Foot);
        alarm.Elevation = Under(10 * Foot) + 10;
        Assert.DoesNotContain(Problems(document, alarm), problem => problem.Said.Contains("sloping"));
    }

    private static double FireAlarmSystem_FromPeak(BimDocument document, Room room, Point2D at) =>
        (double)typeof(FireAlarmSystem).GetMethod("FromPeak", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, new object[] { document, room, at })!;

    /// <summary>A house: a hall 12 m long and 1.5 m deep, two bedrooms north of it off its ends, a living room east of it through a door.</summary>
    private static (BimDocument Document, Room Hall, Room West, Room East, Room Living) House()
    {
        var document = Us("House");
        Wall(document, 0, 0, 18000, 0);
        Wall(document, 18000, 0, 18000, 6000);
        Wall(document, 18000, 6000, 0, 6000);
        Wall(document, 0, 6000, 0, 0);
        var north = Wall(document, 0, 1500, 12000, 1500);
        Wall(document, 6000, 1500, 6000, 6000);
        var east = Wall(document, 12000, 0, 12000, 6000);
        Door(document, north, 1000);
        Door(document, north, 11000);
        Door(document, east, 750);
        var rooms = (Room(document, "Hall", 6000, 750), Room(document, "Bedroom 1", 3000, 4000), Room(document, "Bedroom 2", 9000, 4000), Room(document, "Living Room", 15000, 3000));
        Put(document, ComponentForm.SmokeAlarm, 3000, 4000);
        Put(document, ComponentForm.SmokeAlarm, 9000, 4000);
        return (document, rooms.Item1, rooms.Item2, rooms.Item3, rooms.Item4);
    }

    [Fact]
    public void AHomesSmokeAlarmIsWithinTwentyOneFeetOfEachBedroomsDoorAlongTheWay()
    {
        // An alarm by the hall's west end, 800 from the west door: 10.2 m from the east bedroom's door, more than 21 ft, 6401.
        var (document, _, west, east, _) = House();
        var alarm = Put(document, ComponentForm.SmokeAlarm, 800, 750);
        Put(document, ComponentForm.SmokeAlarm, 15000, 3000);
        Assert.DoesNotContain("outside it", Said(document, west));

        // The living room's own is 3.75 + 1.25 = 5 m from the east door along the way, through the hall's door - near enough for it. Without it, not.
        Assert.DoesNotContain("by its door outside it", Said(document, east));

        // Were that room a bathroom, one in it would not be the one outside the bedroom.
        var living = document.All<Room>().Single(room => Polygon2D.Contains(room.GetBoundary(document).Polygon, new Point2D(15000, 3000)));
        var called = living.Name;
        living.Name = "Bathroom";
        Assert.Contains("no smoke alarm by its door outside it, the nearest", Said(document, east));
        living.Name = called;
        document.Remove(document.All<Component>().Single(piece => piece.Location.X > 14000));
        Assert.Contains("no smoke alarm by its door outside it, the nearest", Said(document, east));
        Assert.Contains("NFPA 72 (29.8.1.1) within", Said(document, east));
        Put(document, ComponentForm.ConsumerUnit, 200, 200, 1200);
        Assert.Contains(MepSystems.Problems(document), problem => problem.Element == east && problem.Text.Contains("29.8.1.1"));

        // In the middle of the hall: 5 m from each.
        alarm.Location = new Point2D(6000, 750);
        Assert.DoesNotContain("outside it", Said(document, west) + Said(document, east));
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Text.Contains("29.8.1.1"));

        // Not one in the other bedroom, on the far side of its wall.
        document.Remove(alarm);
        Assert.Contains("no smoke alarm by its door outside it - IRC R314.3", Said(document, west));
    }

    [Fact]
    public void AHallPartedFromTheLivingRoomByADoorHasAnAlarmEachSideAndALargeLevelEnoughOfThem()
    {
        // One in the living room only: none in the hall between its door and the bedrooms (29.8.1.2); one in the hall only: none beyond the door.
        var (document, hall, west, east, living) = House();
        var alarm = Put(document, ComponentForm.SmokeAlarm, 12800, 750);
        Assert.Contains("no smoke alarm in it, between the bedrooms and the door to the living areas - NFPA 72 (29.8.1.2)", Said(document, hall));
        alarm.Location = new Point2D(6000, 750);
        Assert.Contains("no smoke alarm on the living areas' side of its door - NFPA 72 (29.8.1.2)", Said(document, hall));
        Put(document, ComponentForm.SmokeAlarm, 15000, 3000);
        Assert.Empty(Said(document, hall));

        // The level is 1,100 sq ft or so, asking 3 for its area where a place is more than 30 ft from one; it has 4, one in each room.
        Assert.DoesNotContain("29.8.1.3", Said(document, hall) + Said(document, west) + Said(document, east) + Said(document, living));

        // 40 ft square, 1,600 sq ft: 4 for its area. One in a corner is 56 ft from the other; one in its middle 28 - near enough by itself.
        document = Us("House");
        var great = Box(document, 0, 0, 40 * Foot, 40 * Foot, "Great Room");
        alarm = Put(document, ComponentForm.SmokeAlarm, Foot, Foot);
        Assert.Contains("NFPA 72 (29.8.1.3) asks every point within", Said(document, great));
        Assert.Contains("4 here", Said(document, great));
        alarm.Location = new Point2D(20 * Foot, 20 * Foot);
        Assert.Empty(Said(document, great));
    }

    [Fact]
    public void AHomesSmokeAlarmIsKeptFromItsCookerAlongTheWaySmokeGoes()
    {
        // A kitchen 20 ft by 13 with a cooker in its corner, and a hall beyond its wall, its door 16 ft along.
        var document = Us("House");
        var kitchen = Box(document, 0, 0, 20 * Foot, 4000, "Kitchen");
        var hallWall = document.All<Wall>().First(wall => Math.Abs(wall.Start.Y - (4000 + Half)) < 1 && Math.Abs(wall.End.Y - (4000 + Half)) < 1);
        Wall(document, -Half, 4000 + Half, -Half, 5500);
        Wall(document, -Half, 5500, 20 * Foot + Half, 5500);
        Wall(document, 20 * Foot + Half, 5500, 20 * Foot + Half, 4000 + Half);
        Room(document, "Hall", 3000, 4800);
        Door(document, hallWall, hallWall.Start.X > 100 ? hallWall.Length - 16 * Foot : 16 * Foot);
        Put(document, ComponentForm.Cooker, 400, 3600, 0);

        // 5 ft from it in the room: the IRC's 6 ft. 8 ft: NFPA 72's 10, there being places farther off. 12 ft: neither.
        var alarm = Put(document, ComponentForm.SmokeAlarm, 781 + 5 * Foot, 3600);
        Assert.Contains(Problems(document, alarm), problem => problem.Rule.Contains("IRC R314.3.1"));
        alarm.Location = new Point2D(781 + 55 + 8 * Foot, 3600);
        Assert.Contains(Problems(document, alarm), problem => problem.Rule.Contains("29.11.3.4(4), (5)"));
        alarm.Location = new Point2D(781 + 55 + 12 * Foot, 3600);
        Assert.DoesNotContain(Problems(document, alarm), problem => problem.Said.Contains("cooker"));

        // Through the wall, 2 ft from it straight but 25 ft round by the door: nothing.
        alarm.Location = new Point2D(400, 4700);
        Assert.DoesNotContain(Problems(document, alarm), problem => problem.Said.Contains("cooker"));
        Assert.NotNull(kitchen);

        // In the air of a supply register, and in a garage.
        Put(document, ComponentForm.SupplyTerminal, 400 + 55 + 305 + 500, 4700);
        Assert.Contains(Problems(document, alarm), problem => problem.Rule.Contains("29.11.3.4(8)"));
        document.All<Room>().Single(room => room.Name == "Hall").Name = "Garage";
        Assert.Contains(Problems(document, alarm), problem => problem.Rule.Contains("29.11.3.4(2)"));

        // An apartment's by the IBC's own words.
        document.ProjectInformation.BuildingType = "Apartments";
        alarm.Location = new Point2D(781 + 5 * Foot, 3600);
        Assert.Contains(Problems(document, alarm), problem => problem.Rule.Contains("The IBC (907.2.11.3)"));
    }

    [Fact]
    public void ACandelaAListedSpacingAndDetectionThroughoutAreKept()
    {
        var document = Us("Office");
        Assert.Equal((75.0, 110.0, 50 * Foot), (Type(document, ComponentForm.FireAlarmSounder).Candela, Type(document, ComponentForm.VisualAlarm).Candela, Type(document, ComponentForm.HeatDetector).ListedSpacing));
        Type(document, ComponentForm.VisualAlarm).Candela = 177;
        Type(document, ComponentForm.HeatDetector).ListedSpacing = 0;
        document.ProjectInformation.DetectionThroughout = true;
        var json = ProjectFile.ToJson(document);
        var again = ProjectFile.FromJson(json);
        Assert.Equal((177.0, 0.0, true), (Type(again, ComponentForm.VisualAlarm).Candela, Type(again, ComponentForm.HeatDetector).ListedSpacing, again.ProjectInformation.DetectionThroughout));
        Assert.Equal(177, Type(again, ComponentForm.VisualAlarm).Duplicate("Brighter").Candela);

        // A file from before says neither: the library's own types take the library's.
        var older = ProjectFile.FromJson(Regex.Replace(json, "\"(candela|listedSpacing)\"\\s*:\\s*[\\d.]+\\s*,?", string.Empty, RegexOptions.IgnoreCase));
        Assert.Equal((75.0, 110.0, 50 * Foot), (Type(older, ComponentForm.FireAlarmSounder).Candela, Type(older, ComponentForm.VisualAlarm).Candela, Type(older, ComponentForm.HeatDetector).ListedSpacing));

        // In Properties: in feet and inches a US project's; in a metric one only where it has one.
        Assert.Contains(Type(document, ComponentForm.FireAlarmSounder).GetTypeParameters(document), parameter => parameter.Name.StartsWith("Candela"));
        using var units = Units.Use(UnitSystem.Imperial);
        Assert.Contains(Type(document, ComponentForm.HeatDetector).GetTypeParameters(document), parameter => parameter.Name == "Listed Spacing");
    }
}
