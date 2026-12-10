using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's call systems by Health Technical Memorandum 08-03 (2013), round 216: the calls the chapter 15 matrix ticks for each
/// space, a lamp over the door of a room calls are made from (10.14), the staff base's indicator on the storey (10.16), and a patient's
/// sanitary space's reset unit by its entrance door (3.17).
/// </summary>
[Collection("Wpf")]
public class CallSystemsTests
{
    private const string Htm = "Health Technical Memorandum 08-03";

    private const string Bedhead = "Nurse Call - Bedhead Unit, Patient Call, Staff Emergency and Reset";

    /// <summary>A hospital storey's run of rooms 6 m wide and 6 m deep in the 330 brick, cut by 125 partitions, a room named in each.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Cuts) Box(params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        var (length, depth) = (6000.0 * names.Length, 6000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level, UnconnectedHeight = 3000 });
        var cuts = new List<Wall>();
        for (var i = 1; i < names.Length; i++)
        {
            var cut = new Wall { Start = new Point2D(6000 * i, 0), End = new Point2D(6000 * i, depth), TypeId = inside.Id, LevelId = level, UnconnectedHeight = 3000 };
            document.Add(cut);
            cuts.Add(cut);
        }

        var rooms = names.Select((name, i) => new Room { LevelId = level, Location = new Point2D(6000 * i + 3000, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms, cuts);
    }

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = Type(document, type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A door 1000 wide in a partition, its middle 1500 along it from the south wall.</summary>
    private static void Door(BimDocument document, Wall cut) =>
        document.Add(new Door { HostWallId = cut.Id, DistanceAlongWall = 1500, LevelId = cut.LevelId, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 1000 x 2100").Id });

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return CallSystems.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void TheMatrixsCallsAndTheNurseCallPiecesAreReadByTheirNames()
    {
        (bool, bool, bool, bool)? Calls(string name) => BedheadServices.RowOf(new Room { Name = name }) is { } row ? (row.Nurse, row.Staff, row.Cardiac, row.Attack) : null;
        Assert.Equal((true, true, false, false), Calls("Ward Bay A"));
        Assert.Equal((true, true, true, false), Calls("Critical Care Bay 1"));
        Assert.Equal((true, true, true, false), Calls("CCU Bed 2"));
        Assert.Equal((true, true, false, false), Calls("Burns Unit"));
        Assert.Equal((false, true, true, false), Calls("Resus Room"));
        Assert.Equal((false, true, false, false), Calls("Recovery Bay"));
        Assert.Equal((false, true, false, false), Calls("Treatment Room"));
        Assert.Equal((true, true, false, true), Calls("A&E Treatment Room"));
        Assert.Equal(8, BedheadServices.RowOf(new Room { Name = "A&E Treatment Room" })!.Twin);
        Assert.Equal((false, false, false, true), Calls("Mental Health Single Room"));

        var (document, _, _) = Box("Store");
        var bedhead = Type(document, Bedhead);
        Assert.True(CallSystems.Patient(bedhead) && CallSystems.Staff(bedhead) && !CallSystems.Reset(bedhead) && !CallSystems.Cardiac(bedhead));
        Assert.True(CallSystems.Cardiac(Type(document, "Nurse Call - Cardiac Alarm Switch")));
        Assert.True(CallSystems.Staff(Type(document, "Nurse Call - Staff Emergency Switch")));
        Assert.True(CallSystems.Reset(Type(document, "Nurse Call - Reset Unit")));
        Assert.True(CallSystems.Overdoor(Type(document, "Nurse Call - Overdoor Indicator")));
        Assert.True(CallSystems.Panel(Type(document, "Nurse Call - Staff Base Indicator Panel")));
        Assert.True(CallSystems.Attack(Type(document, "Attack Alarm - Wall Push-Button")));
        Assert.False(CallSystems.Patient(Type(document, "Emergency Assistance Alarm - Pull Cord")));

        // Each classed by Uniclass 2015, and offered to English projects only.
        var us = BimDocument.CreateDefault();
        us.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        foreach (var (name, code) in new[]
        {
            (Bedhead, "Pr_75_75_04_57"), ("Nurse Call - Cardiac Alarm Switch", "Pr_75_75_04_58"), ("Nurse Call - Staff Emergency Switch", "Pr_75_75_04_66"),
            ("Nurse Call - Reset Unit", "Pr_75_75_04_64"), ("Nurse Call - Overdoor Indicator", "Pr_75_75_04_60"), ("Nurse Call - Staff Base Indicator Panel", "Pr_75_75_04_65"),
            ("Attack Alarm - Wall Push-Button", "Pr_75_80_42_22"), ("Socket - Double, Unswitched, Medical IT", null)
        })
        {
            var type = document.ElementTypes.Single(each => each.Name == name);
            if (code is not null) Assert.Equal(code, LibraryClassification.CodeFor(type));
            Assert.True(ProjectTemplates.Fits(document, type), name);
            Assert.False(ProjectTemplates.Fits(us, type), name);
        }

        document.ProjectInformation.BuildingType = "Office";
        Assert.Empty(CallSystems.Problems(document));
    }

    [Fact]
    public void EachSpaceHasTheCallsItsMatrixRowTicksAndTheStoreyAStaffBaseIndicator()
    {
        var (document, rooms, _) = Box("CCU Bay", "Treatment Room", "Mental Health Single Room", "Ward Office");
        // Two beds in the coronary care bay, one bedhead unit and one cardiac switch between them; no staff base indicator on the storey.
        Put(document, "Hospital Bed - 1000 x 2370", 1500, 6000 - 165 - 2370 / 2.0);
        Put(document, "Hospital Bed - 1000 x 2370", 4500, 6000 - 165 - 2370 / 2.0);
        Put(document, Bedhead, 1500, 5835);
        Put(document, "Nurse Call - Cardiac Alarm Switch", 1900, 5835);
        Assert.Equal(new[]
        {
            $"it has 1 nurse call for 2 bed spaces - {Htm} (chapter 15, 10.10, 10.12) suggests one for each bed space of a coronary care unit, as its matrix of bedhead services has it",
            $"it has 1 staff emergency call for 2 bed spaces - {Htm} (chapter 15, 10.23) suggests one for each bed space of a coronary care unit, as its matrix of bedhead services has it",
            $"it has 1 cardiac call for 2 bed spaces - {Htm} (chapter 15, 9.1) suggests one for each bed space of a coronary care unit, as its matrix of bedhead services has it",
            $"its calls show at no staff communications base on its storey - {Htm} (10.11, 10.16, 10.21) asks a call to show, by lamp or display and a tone that is never switched off, "
            + "at the staff base, the lamps along the route leading staff from there to the call"
        }, Said(document, rooms[0]));

        // The second bed's unit and cardiac switch, and the indicator panel in the ward office: the bay is met.
        Put(document, Bedhead, 4500, 5835);
        Put(document, "Nurse Call - Cardiac Alarm Switch", 4900, 5835);
        Put(document, "Nurse Call - Staff Base Indicator Panel", 21000, 5835);
        Assert.Empty(Said(document, rooms[0]));

        // A treatment room wants a staff emergency switch, not a nurse call; a mental health single room an attack alarm.
        Assert.Equal($"it has no staff emergency call - {Htm} (chapter 15, 10.23) suggests one for a treatment room, as its matrix of bedhead services has it", Assert.Single(Said(document, rooms[1])));
        Assert.Equal($"it has no intruder or attack alarm - {Htm} (chapter 15, 9.5, 9.8) suggests one for a mental health single room, as its matrix of bedhead services has it",
            Assert.Single(Said(document, rooms[2])));
        Put(document, "Nurse Call - Staff Emergency Switch", 9000, 5835);
        Put(document, "Attack Alarm - Wall Push-Button", 15000, 5835);
        Assert.Empty(Said(document, rooms[1]));
        Assert.Empty(Said(document, rooms[2]));
    }

    [Fact]
    public void CallsHaveALampOverTheDoorAndAPatientsSanitarySpaceItsResetByItsDoor()
    {
        // An en-suite opening off a single room, the room off the ward corridor; the indicator panel in the corridor.
        var (document, rooms, cuts) = Box("Patient En-suite", "Ward Single Room", "Ward Corridor");
        var (ensuite, single) = (rooms[0], rooms[1]);
        Door(document, cuts[0]);
        Door(document, cuts[1]);
        var push = Type(document, Bedhead).Duplicate("Nurse Call - Patient Call Push");
        document.AddType(push);
        Put(document, "Hospital Bed - 1000 x 2370", 9000, 6000 - 165 - 2370 / 2.0);
        Put(document, Bedhead, 9000, 5835);
        Put(document, push.Name, 3000, 5835);
        Put(document, "Nurse Call - Staff Base Indicator Panel", 15000, 5835);
        const string noLamp = $"its calls have no lamp over its door - {Htm} (10.11, 10.14) asks a lamp outside and above the door of a room calls are made from, lit steady for a call "
            + "and flashing for an emergency, to lead staff to it";
        const string tail = $" - {Htm} (3.17) asks a patient's sanitary space's call reset near its entrance door, for clinical staff to work as they come in, so the call is answered even if made by accident";
        Assert.Equal(new[] { noLamp, "its call has no reset unit by its door" + tail }, Said(document, ensuite));
        Assert.Equal(noLamp, Assert.Single(Said(document, single)));

        // A lamp over the single room's door on the corridor side: the en-suite, an inner room, shares it (10.19).
        Put(document, "Nurse Call - Overdoor Indicator", 12062.5, 1500);
        Assert.Empty(Said(document, single));
        Assert.Equal("its call has no reset unit by its door" + tail, Assert.Single(Said(document, ensuite)));

        // A reset unit by the WC, 3000 along the partition from the door and 62.5 off its line - 3001 away; then by the door, 700 along.
        var reset = Put(document, "Nurse Call - Reset Unit", 6000 - 62.5, 4500);
        Assert.Equal("its call reset unit is 3001 mm from its door" + tail, Assert.Single(Said(document, ensuite)));
        reset.Location = new Point2D(6000 - 62.5, 2200);
        Assert.Empty(Said(document, ensuite));
    }
}
