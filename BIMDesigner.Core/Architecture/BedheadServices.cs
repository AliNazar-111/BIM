using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's bedhead services by Health Technical Memorandum 08-03 (2013): twin socket-outlets for each bed, cot or trolley
/// space as its chapter 15 matrix suggests by clinical location - 4 for an acute or maternity bed, 14 for a critical care, coronary care,
/// emergency admissions or resuscitation space or a dialysis station, 10 for high dependency, burns or neonatal intensive care, 6 for recovery
/// or a neonatal cot, 8 for a treatment room; a socket at low level for each electrically operated bed (7.8, Figure 1); every circuit of a
/// room on one phase (7.12); no socket or switch within 200 mm of a medical gas terminal unit's centre (7.13); no ceiling luminaire right over
/// a patient's head (8.4 Note); a ceiling pull-cord call in a patient's shower, bathroom or toilet (10.44).
/// </summary>
public static class BedheadServices
{
    private const string Htm = "Health Technical Memorandum 08-03";

    /// <summary>How near a socket or switch may come to a gas terminal unit's centre, mm (7.13).</summary>
    public const double ClearOfGas = 200;

    /// <summary>The highest a socket's underside stands to be at low level, for an electric bed, mm (7.8, Figure 1).</summary>
    public const double LowLevel = 600;

    /// <summary>How far from its head a bed's patient's head is taken to lie, mm (8.4 Note).</summary>
    public const double HeadZone = 700;

    /// <summary>
    /// A row of the chapter 15 matrix: what it is called, the twin socket-outlets it suggests, what they are counted by - a bed, cot or trolley
    /// space, a station, or the room - and, for a nursery, the most spaces counted; and the calls it ticks - nurse call, staff emergency call,
    /// cardiac call, intruder or attack alarm (a project option, "P", left out).
    /// </summary>
    public sealed record Row(string Name, double Twin, string Per, int Most = int.MaxValue, bool Nurse = false, bool Staff = false, bool Cardiac = false, bool Attack = false)
    {
        public bool PerRoom => Per == "room";
    }

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    private static bool Word(Room room, params string[] words) => HealthNames.Word(room, words);

    /// <summary>A room that holds no bedhead services, whatever else its name says.</summary>
    private static bool Support(Room room) =>
        Named(room, "store", "office", "utility", "corridor", "lobby", "staff", "reception", "waiting", "kitchen", "pantry", "toilet", "shower", "bathroom", "en-suite", "ensuite",
            "changing", "plant", "seminar", "meeting", "cleaner", "disposal", "workshop", "station", "base", "relatives", "interview", "equipment", "lecture") || Word(room, "wc");

    /// <summary>The chapter 15 matrix's row for a room, by its name; none where the matrix has none.</summary>
    public static Row? RowOf(Room room)
    {
        if (Support(room) && !Named(room, "dialysis station")) return null;
        if (Named(room, "neonatal intensive") || Word(room, "nicu")) return new("neonatal intensive care", 10, "cot space", Nurse: true, Staff: true, Cardiac: true);
        if (Named(room, "neonatal", "special care baby") || Word(room, "scbu")) return new("a neonatal unit", 6, "cot space", Nurse: true, Staff: true);
        if (Named(room, "nursery") && !Named(room, "school")) return new("a maternity nursery", 2, "cot space", 2, Nurse: true, Staff: true);
        if (Named(room, "burns")) return new("a burns unit", 10, "bed space", Nurse: true, Staff: true);
        if (Named(room, "coronary care") || Word(room, "ccu")) return new("a coronary care unit", 14, "bed space", Nurse: true, Staff: true, Cardiac: true);
        if (Named(room, "high dependency") || Word(room, "hdu")) return new("a high dependency unit", 10, "bed space", Nurse: true, Staff: true, Cardiac: true);
        if (CriticalCare.BedArea(room)) return new("a critical care area", 14, "bed space", Nurse: true, Staff: true, Cardiac: true);
        if (Named(room, "resus")) return new("a resuscitation room", 14, "trolley space", Staff: true, Cardiac: true);
        if (Named(room, "recovery", "post-anaesthe", "post anaesthe")) return new("post-anaesthetic recovery", 6, "bed space", Staff: true);
        if (Named(room, "dialysis")) return new("dialysis", 14, "station", Nurse: true, Staff: true);
        if (Named(room, "chemotherapy")) return new("a chemotherapy treatment bay", 4, "bed space", Nurse: true, Staff: true);
        if (Named(room, "admission") && !Named(room, "lounge", "discharge")) return new("emergency admissions", 14, "bed space", Nurse: true, Staff: true, Cardiac: true);
        if (HealthNames.Birthing(room)) return new("a birthing room", 4, "room", Nurse: true, Staff: true);
        if (Named(room, "electroconvulsive") || Word(room, "ect")) return new("an electroconvulsive therapy room", 6, "room", Staff: true);
        if (Named(room, "plaster", "major treatment")) return new("a major treatment or plaster room", 6, "trolley space", Staff: true);
        if (Named(room, "treatment") && (Word(room, "a&e", "ed") || Named(room, "accident", "emergency department")))
            return new("an A&E treatment room", 8, "room", Nurse: true, Staff: true, Attack: true);
        if (Named(room, "treatment")) return new("a treatment room", 8, "room", Staff: true);
        if (Named(room, "mental health")) return new("a mental health single room", 2, "room", Attack: true);
        if (Named(room, "day patient", "day case", "day unit", "day surgery") && !Named(room, "theatre")) return new("a day patient room", 4, "bed space", Nurse: true, Staff: true);
        if (InPatientRooms.Bedroom(room)) return new("acute care", 4, "bed space", Nurse: true, Staff: true);
        return null;
    }

    /// <summary>Mental health care - the building or the room named so, psychiatric or secure - where a pull cord is a ligature point.</summary>
    public static bool MentalHealth(BimDocument document, Room room) =>
        HealthNames.Has(document.ProjectInformation.BuildingType ?? string.Empty, "mental health", "psychiatric", "secure unit", "medium secure", "low secure")
        || Named(room, "mental health", "psychiatric", "secure");

    /// <summary>How many twin socket-outlets a socket counts for: one, or half where its name says it is a single one.</summary>
    public static double Twins(ComponentType type) => Has(type.Name, "single") ? 0.5 : 1;

    /// <summary>A bed electrically operated, by its name: a hospital, profiling or electric bed, or a critical care one.</summary>
    public static bool Electric(ComponentType type) => type.Form == ComponentForm.Bed && Has(type.Name, "hospital", "profiling", "electric", "critical care", "icu");

    /// <summary>A patient's sanitary space, by its name: a WC, shower room, bathroom or en-suite in patient accommodation, or one named for patients or assisted - not staff's or visitors'.</summary>
    public static bool PatientSanitary(Room room) =>
        InPatientRooms.Sanitary(room) && Named(room, "patient", "assisted", "en-suite", "ensuite", "en suite", "ward", "isolation") && !Named(room, "staff", "visitor", "public");

    /// <summary>What a healthcare building's bedhead services fall short of, as Health Technical Memorandum 08-03 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var pieces = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))).Where(entry => entry.Type is not null)
            .Select(entry => (entry.Piece, Type: entry.Type!)).ToList();
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));
        Point3D Centre(Component piece, ComponentType type) => new(piece.Location.X, piece.Location.Y, Toilets.Above(document, piece, type) + type.Height / 2);
        var plan = Toilets.Plan(document);
        var phases = Phases(document);

        foreach (var room in ordered)
        {
            var said = new List<string>();
            void Say(string text) { if (!said.Contains(text)) said.Add(text); }
            var here = pieces.Where(entry => In(room, entry.Piece, entry.Type)).ToList();
            var sockets = here.Where(entry => entry.Type.Form == ComponentForm.Socket).ToList();
            var beds = here.Where(entry => entry.Type.Form is ComponentForm.Bed or ComponentForm.Cot).ToList();

            // Chapter 15: the matrix's twin socket-outlets for each space.
            if (RowOf(room) is { } row)
            {
                var spaces = row.PerRoom ? 1 : Math.Min(Math.Max(beds.Count, 1), row.Most);
                var need = row.Twin * spaces;
                var have = sockets.Sum(entry => Twins(entry.Type));
                if (have + 1e-9 < need)
                    Say(row.PerRoom
                        ? $"it has {have:0.#} twin socket-outlets - {Htm} (chapter 15) suggests {row.Twin:0} for {row.Name}, as its matrix of bedhead services has it"
                        : $"it has {have:0.#} twin socket-outlets for {spaces} {row.Per}{(spaces == 1 ? string.Empty : "s")} - {Htm} (chapter 15) suggests {row.Twin:0} for each {row.Per} of "
                          + $"{row.Name}, {need:0} in all, as its matrix of bedhead services has it");

                // 7.12: every circuit of the room on the same phase.
                var on = here.SelectMany(entry => phases.TryGetValue(entry.Piece, out var circuit) ? new[] { circuit } : Array.Empty<(MepSystem Circuit, int Phase)>())
                    .Distinct().OrderBy(each => each.Phase).ThenBy(each => each.Circuit.Name, NaturalOrder.Instance).ToList();
                if (on.Select(each => each.Phase).Distinct().Count() > 1)
                    Say($"its circuits are on different phases - {string.Join(", ", on.Select(each => $"{each.Circuit.Name} on L{each.Phase}"))} - {Htm} (7.12) asks all circuits in the same room from the same phase");
            }

            // 7.8, Figure 1: a socket at low level for each electrically operated bed, in its bed space.
            var electric = beds.Where(entry => Electric(entry.Type)).ToList();
            var unserved = electric.Count(bed =>
            {
                var space = ComponentModel.FrameOf(bed.Piece, 0).Outline(-InPatientRooms.SpaceWidth / 2, InPatientRooms.SpaceWidth / 2, -bed.Type.Depth / 2 - 200, -bed.Type.Depth / 2 + InPatientRooms.SpaceDepth);
                return !sockets.Any(entry => Toilets.Above(document, entry.Piece, entry.Type) <= LowLevel + 0.5 && Polygon2D.Contains(space, entry.Piece.Location));
            });
            if (unserved > 0)
                Say((unserved == electric.Count ? electric.Count == 1 ? "its electric bed" : $"its {electric.Count} electric beds" : $"{unserved} of its {electric.Count} electric beds")
                    + (unserved == 1 ? " has no socket at low level by it" : " have no socket at low level by them")
                    + $" - {Htm} (7.8, Figure 1) asks sockets mounted low, under {LowLevel:0} mm, in each bed space to serve an electrically operated bed");

            // 8.4 Note: no ceiling-mounted luminaire right over a patient's head.
            foreach (var light in here.Where(entry => entry.Type.Form == ComponentForm.CeilingLight))
                if (beds.Any(bed => Polygon2D.Contains(ComponentModel.FrameOf(bed.Piece, 0).Outline(-bed.Type.Width / 2, bed.Type.Width / 2, -bed.Type.Depth / 2, -bed.Type.Depth / 2 + HeadZone), light.Piece.Location)))
                    Say($"its ceiling light, {light.Type.Name}, is right over a patient's head - {Htm} (8.4 Note) asks no ceiling-mounted luminaire directly above a patient's head, its glare kept within CIBSE LG2");

            // 7.13: no socket or switch within 200 mm of a gas terminal unit's centre.
            var outlets = here.Where(entry => MedicalGases.GasOf(entry.Type) is not null).ToList();
            foreach (var point in here.Where(entry => entry.Type.Form is ComponentForm.Socket or ComponentForm.Switch))
                foreach (var outlet in outlets)
                {
                    var (a, b) = (Centre(point.Piece, point.Type), Centre(outlet.Piece, outlet.Type));
                    var apart = Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
                    if (apart < ClearOfGas - 0.5)
                        Say($"its {(point.Type.Form == ComponentForm.Socket ? "socket" : "switch")}, {point.Type.Name}, is {apart:0} mm from the centre of its gas outlet, {outlet.Type.Name} - "
                            + $"{Htm} (7.13) asks no socket-outlet or switch within {ClearOfGas:0} mm of a medical gas terminal unit's centre");
                }

            // 10.44: a ceiling pull-cord call in a patient's shower, bathroom or toilet - an accessible one's left to Approved Document M, and none
            // asked in mental health care, where a cord is a ligature point.
            if (PatientSanitary(room) && !MentalHealth(document, room) && !(plan.TryGetValue(room, out var fitted) && fitted.Accessible)
                && !here.Any(entry => entry.Type.Form == ComponentForm.AssistanceAlarm))
                Say($"it has no pull-cord call - {Htm} (10.44) asks a patient's shower, bathroom or toilet a ceiling-mounted pull-cord call unit close to the wall, its cord red "
                    + "with two red 50 mm bangles at different heights");

            found.AddRange(said.Select(text => (room, text)));
        }

        return found;
    }

    /// <summary>Each fitting on a circuit of a three-phase board, with its circuit and the phase it is on - as set, or as the board shares it out; three-phase circuits left out.</summary>
    private static Dictionary<Component, (MepSystem Circuit, int Phase)> Phases(BimDocument document)
    {
        var on = new Dictionary<Component, (MepSystem, int)>();
        foreach (var board in document.All<Component>().Where(piece => document.FindType<ComponentType>(piece.TypeId) is { Form: ComponentForm.ConsumerUnit, Phases: 3 }))
        {
            if (Circuits.Demand(document, board) is not { Phases.Count: 3 } demand) continue;
            for (var i = 0; i < 3; i++)
                foreach (var design in demand.Phases[i].Circuits.Where(design => !design.ThreePhase))
                    foreach (var member in MepSystems.MembersOf(document, design.Circuit))
                        on[member] = (design.Circuit, i + 1);
        }

        return on;
    }
}
