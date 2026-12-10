using System.Text.RegularExpressions;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// A healthcare building's final circuits by Health Technical Memorandum 06-01 (2017), chapter 15, in its medical locations as its
/// definitions group them: Group 2 where a failed supply can endanger life - surgical operations, intracardiac procedures, vital treatment;
/// Group 1 where applied parts are used but a failed supply does not threaten the patient; Group 0 where no applied parts are used. A
/// room's group is read from its name: an operating theatre and its anaesthetic room, a critical care bed area, a catheter laboratory, an
/// angiography room, a resuscitation room, neonatal intensive care in Group 2 (15.44, 4.22); bedrooms and wards, treatment, examination
/// and procedure rooms, endoscopy, dialysis, delivery, imaging, therapy and recovery in Group 1 (4.20, 4.21); a consulting room in Group 0
/// (4.19). Every final circuit of a Group 2 location but its Medical IT system, and a Group 1 location's up to 63 A, has a 30 mA RCD
/// (15.7) of type A or B, not AC (15.8); a Group 1 location's sockets come from two circuits, one on the secondary supply (15.9, 15.48); a
/// Group 2 location's critical sockets are on a Medical IT system (15.25, 4.22), on two of its circuits (15.22), with TN sockets beside
/// them (15.26, 15.44, 15.45); a Medical IT system's sockets are unswitched, blue and marked (15.27); no socket in a medical location has
/// an indicator lamp (15.29).
/// </summary>
public static partial class MedicalLocations
{
    private const string Htm = "Health Technical Memorandum 06-01";

    /// <summary>The largest final circuit of a Group 1 location an RCD protects, A (15.7).</summary>
    public const double Group1Rcd = 63;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    [GeneratedRegex(@"\b(mri|ct|ecg|eeg|icu|itu|nicu|cath|ccu|pet|ldrp)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Words();

    [GeneratedRegex(@"\bled\b", RegexOptions.IgnoreCase)]
    private static partial Regex Led();

    private static bool Word(Room room, string word) => Words().Matches(room.Name).Any(match => match.Value.Equals(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>A room that is no medical location, whatever else its name says: a store, office, utility, corridor, staff room or the like.</summary>
    private static bool Support(Room room) =>
        Named(room, "store", "office", "utility", "corridor", "lobby", "staff", "reception", "waiting", "kitchen", "pantry", "toilet", "wc", "shower", "bathroom", "en-suite",
            "ensuite", "changing", "plant", "seminar", "meeting", "cleaner", "disposal", "workshop", "station", "base", "relatives", "interview", "control room", "equipment");

    /// <summary>A medical location's group, 0, 1 or 2, by its room's name (Definitions; 4.19 to 4.22; 15.44); none for a room that is not one.</summary>
    public static int? GroupOf(Room room)
    {
        if (Support(room)) return null;
        if (Named(room, "operating", "anaesthetic", "catheter", "angiograph", "interventional", "resus", "neonatal intensive", "premature")
            || Named(room, "theatre") && !Named(room, "lecture") || Word(room, "cath") || Word(room, "nicu") || CriticalCare.BedArea(room))
            return 2;
        if (InPatientRooms.Bedroom(room) || Hospitals.InPatient(room)
            || Named(room, "treatment", "examination", "procedure", "endoscop", "dialysis", "delivery", "labour", "birthing", "x-ray", "xray", "imaging", "radiolog",
                "ultrasound", "nuclear", "physio", "therapy", "recovery", "urology", "plaster", "minor injur", "minors", "minor op", "computed tomography", "scanner", "mammograph", "fluoroscop")
            || Word(room, "mri") || Word(room, "ct") || Word(room, "ecg") || Word(room, "eeg"))
            return 1;
        if (Named(room, "consult")) return 0;
        return null;
    }

    /// <summary>
    /// A medical location's clinical risk grade from a loss of supply, by its room's name (4.17 to 4.22, Figure 3): A for life support or
    /// complex surgery - its Group 2 locations, a cardiac ward or coronary care unit, MRI, CT and PET scanners; B for complex treatment and
    /// diagnostics - labour, delivery and birthing, endoscopy, A&E minors, dialysis, nuclear medicine, radiography, urology, therapy and
    /// ultrasound; C for general patient care - its other Group 1 locations; D for ambulant care - a consulting room; none for support.
    /// </summary>
    public static char? GradeOf(Room room)
    {
        if (GroupOf(room) is not { } group) return null;
        if (group == 2 || Named(room, "coronary care", "cardiac ward", "cardiology ward") || Word(room, "ccu") || Word(room, "mri") || Word(room, "ct") || Word(room, "pet")
            || Named(room, "magnetic resonance", "computed tomography", "scanner"))
            return 'A';
        if (group == 1 && (Named(room, "labour", "delivery", "birthing", "endoscop", "minors", "minor injur", "dialysis", "nuclear", "x-ray", "xray", "radiograph", "imaging",
                "radiolog", "urology", "therapy", "physio", "ultrasound", "mammograph", "fluoroscop") || Word(room, "ldrp")))
            return 'B';
        return group == 1 ? 'C' : 'D';
    }

    /// <summary>A room whose imaging may not need a Medical IT system if no life support is used in it: CT, MRI, PET or angiography (4.22).</summary>
    public static bool ImagingOnly(Room room) => Named(room, "angiograph", "computed tomography", "scanner", "pet ") || Word(room, "mri") || Word(room, "ct");

    /// <summary>A socket marked for a Medical IT system, unswitched and blue, by its type's name (15.27).</summary>
    public static bool MedicalSocket(ComponentType type) => Has(type.Name, "unswitched", "medical");

    /// <summary>A socket with a lamp, neon or LED indicator, by its type's name (15.29).</summary>
    public static bool Indicator(ComponentType type) => Has(type.Name, "neon", "indicator", "illuminated", "pilot light") || Led().IsMatch(type.Name);

    /// <summary>What a healthcare building's medical locations' final circuits fall short of, as Health Technical Memorandum 06-01 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.Where(room => GroupOf(room) is 1 or 2).OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0)
            .ThenBy(room => room.Number, NaturalOrder.Instance).ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        if (ordered.Count == 0) return [];

        // Each circuit's fittings, with their types.
        var fed = Circuits.Of(document).SelectMany(circuit => MepSystems.MembersOf(document, circuit)
                .Select(piece => (Circuit: circuit, Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))))
            .Where(entry => entry.Type is not null).Select(entry => (entry.Circuit, entry.Piece, Type: entry.Type!)).ToList();
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));
        string Names(IEnumerable<MepSystem> circuits) => string.Join(", ", circuits.Select(circuit => circuit.Name));

        foreach (var room in ordered)
        {
            var group = GroupOf(room)!.Value;
            var said = new List<string>();
            void Say(string text) { if (!said.Contains(text)) said.Add(text); }
            var here = fed.Where(entry => In(room, entry.Piece, entry.Type)).ToList();
            var circuits = here.Select(entry => entry.Circuit).Distinct().OrderBy(circuit => circuit.Name, NaturalOrder.Instance).ToList();

            foreach (var circuit in circuits)
            {
                // 15.7: a 30 mA RCD on every final circuit of a Group 2 location but its Medical IT system's, and on a Group 1 location's up to 63 A.
                var breaker = circuit.Breaker > 0 ? circuit.Breaker : Circuits.Design(document, circuit)?.Breaker ?? 0;
                if (!circuit.Rcd && circuit.Supply != CircuitSupply.MedicalIt && (group == 2 || breaker <= Group1Rcd))
                    Say(group == 2
                        ? $"its circuit {circuit.Name} has no 30 mA RCD - {Htm} (15.7) asks every final circuit of a Group 2 medical location, other than its Medical IT system, an RCD of 30 mA at most"
                        : $"its circuit {circuit.Name} has no 30 mA RCD - {Htm} (15.7) asks a Group 1 medical location's final circuits up to {Group1Rcd:0} A an RCD of 30 mA at most");
                // 15.8: type A or B, never AC.
                if (circuit.Rcd && circuit.Supply != CircuitSupply.MedicalIt && circuit.RcdType == RcdType.AC)
                    Say($"its circuit {circuit.Name}'s RCD is type AC - {Htm} (15.8) asks a Group {group} medical location's RCDs type A, or type B where smooth DC fault currents may arise - type AC is not permitted");
            }

            var sockets = here.Where(entry => entry.Type.Form == ComponentForm.Socket).ToList();
            var socketCircuits = sockets.Select(entry => entry.Circuit).Distinct().OrderBy(circuit => circuit.Name, NaturalOrder.Instance).ToList();
            var medical = socketCircuits.Where(circuit => circuit.Supply == CircuitSupply.MedicalIt).ToList();
            if (socketCircuits.Count > 0)
            {
                if (group == 1)
                {
                    // 15.9, 15.48: two different circuits, interleaved, one supported by the secondary power supply.
                    if (socketCircuits.Count == 1)
                        Say($"its sockets are all on one circuit, {socketCircuits[0].Name} - {Htm} (15.9, 15.48) asks a Group 1 medical location's sockets from two different circuits, "
                            + "interleaved, one of them supported by the secondary power supply");
                    else if (socketCircuits.All(circuit => circuit.Supply == CircuitSupply.Normal))
                        Say($"none of its socket circuits, {Names(socketCircuits)}, is on the essential supply - {Htm} (15.9) asks one of a Group 1 medical location's two socket circuits "
                            + "supported by the secondary power supply");
                }
                else
                {
                    // 15.25, 4.22: critical sockets on a Medical IT system - two of its circuits (15.22); TN sockets beside them (15.26, 15.44, 15.45).
                    if (medical.Count == 0 && !ImagingOnly(room))
                        Say($"none of its sockets is on a Medical IT system - {Htm} (15.25, 4.22) asks a Group 2 medical location's sockets for medical equipment critical to a patient's "
                            + "safety on a Medical IT system, isolated from earth and watched by an insulation monitor");
                    else if (medical.Count == 1)
                        Say($"its Medical IT sockets are all on one circuit, {medical[0].Name} - {Htm} (15.22) asks two Medical IT final circuits, interleaved - two circuits from one "
                            + "transformer at the least - subject to the Electrical Safety Group's risk assessment");
                    else if (socketCircuits.Count == 1)
                        Say($"its sockets are all on one circuit, {socketCircuits[0].Name} - {Htm} (15.47, 15.48) asks a Group 2 medical location's sockets duplicated, N+1, on interleaved circuits");
                    if (medical.Count > 0 && medical.Count == socketCircuits.Count)
                        Say($"its sockets are all on its Medical IT system - {Htm} (15.26, 15.44, 15.45) asks a Group 2 medical location TN sockets as well, with an RCD, for equipment "
                            + "a Medical IT system cannot take - a mobile X-ray unit among them");
                }
            }

            // 15.27: a Medical IT system's sockets unswitched, blue and marked "Medical Equipment Only".
            foreach (var entry in sockets.Where(entry => entry.Circuit.Supply == CircuitSupply.MedicalIt && !MedicalSocket(entry.Type)).DistinctBy(entry => (entry.Circuit, entry.Type)))
                Say($"its socket, {entry.Type.Name}, is on the Medical IT circuit {entry.Circuit.Name} - {Htm} (15.27) asks a Medical IT system's sockets unswitched, coloured blue and "
                    + "marked \"Medical Equipment Only\"");
            // 15.29: no indicator lamps on sockets in a medical location - the sockets in it, on a circuit or not.
            var everySocket = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
                .Where(entry => entry.Type is { Form: ComponentForm.Socket } type && Indicator(type) && In(room, entry.Piece, type)).Select(entry => entry.Type!.Name).Distinct();
            foreach (var name in everySocket)
                Say($"its socket, {name}, has an indicator lamp - {Htm} (15.29) asks no lamp, neon or LED indicators on sockets in medical locations");

            found.AddRange(said.Select(text => (room, text)));
        }

        return found;
    }
}
