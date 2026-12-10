using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// A healthcare building's lighting circuits by Health Technical Memorandum 06-01 (2017), chapter 15: in a room of clinical risk grade C
/// and above - a Group 1 or 2 medical location - two lighting circuits from two different sources, one of them the secondary power supply
/// (15.78, 15.79), and in grades A and B its whole lighting on the secondary supply, for 100% standby lighting (15.93); a lighting circuit
/// radial, its protective device 10 A at most (15.73); none on a Medical IT system (15.81); an operating theatre's lamps on a dedicated
/// tertiary supply - a battery inverter unit fed from the secondary supply - never the Medical IT system (15.82, 15.95); and, where the
/// building has a secondary supply, its emergency luminaires on circuits from it (15.97).
/// </summary>
public static class MedicalLighting
{
    private const string Htm = "Health Technical Memorandum 06-01";

    /// <summary>The largest protective device a lighting circuit has, A (15.73).</summary>
    public const double MostBreaker = 10;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>An operating theatre's lamp, by its type's name: an operating, theatre or surgical light (15.82).</summary>
    public static bool OperatingLight(ComponentType type) =>
        type.Kind == BuiltInCategory.LightingFixtures && Has(type.Name, "operating", "surgical") && Has(type.Name, "light", "lamp", "luminaire");

    /// <summary>A light the room's general lighting is made of: a lighting fixture, not an emergency light, exit sign or operating lamp.</summary>
    public static bool General(ComponentType type) =>
        type.Kind == BuiltInCategory.LightingFixtures && type.Form is not (ComponentForm.EmergencyLight or ComponentForm.ExitSign) && !OperatingLight(type);

    private static bool Secondary(MepSystem circuit) => circuit.Supply is CircuitSupply.Essential or CircuitSupply.Ups;

    private static string SupplyName(CircuitSupply supply) => supply switch
    {
        CircuitSupply.Essential => "essential",
        CircuitSupply.Ups => "UPS",
        CircuitSupply.MedicalIt => "Medical IT",
        _ => "normal"
    };

    /// <summary>What a healthcare building's lighting circuits fall short of, as Health Technical Memorandum 06-01 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var circuits = Circuits.Of(document);
        if (ordered.Count == 0 || circuits.Count == 0) return [];

        // Each circuit's fittings, with their types; whether the building has a secondary supply at all.
        var fed = circuits.SelectMany(circuit => MepSystems.MembersOf(document, circuit)
                .Select(piece => (Circuit: circuit, Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))))
            .Where(entry => entry.Type is not null).Select(entry => (entry.Circuit, entry.Piece, Type: entry.Type!)).ToList();
        var secondary = circuits.Any(circuit => circuit.Supply == CircuitSupply.Essential);
        bool In(Room room, Component piece, ComponentType type) =>
            RoomsOf.Holds(document, room, outlines[room], piece)
            || type.IsHosted && piece.LevelId == room.LevelId
            && new[] { new Vector2D(60, 0), new Vector2D(-60, 0), new Vector2D(0, 60), new Vector2D(0, -60) }.Any(nudge => Polygon2D.Contains(outlines[room], piece.Location + nudge));
        string Names(IEnumerable<MepSystem> some) => string.Join(", ", some.Select(circuit => circuit.Name));

        foreach (var room in ordered)
        {
            var said = new List<string>();
            void Say(string text) { if (!said.Contains(text)) said.Add(text); }
            var here = fed.Where(entry => In(room, entry.Piece, entry.Type)).ToList();
            var grade = MedicalLocations.GradeOf(room);

            if (grade is 'A' or 'B' or 'C')
            {
                var lighting = here.Where(entry => General(entry.Type)).Select(entry => entry.Circuit).Distinct().OrderBy(circuit => circuit.Name, NaturalOrder.Instance).ToList();

                // 15.78, 15.79, 15.93: two lighting circuits from two sources, one the secondary supply - all of them in grades A and B.
                var normal = lighting.Where(circuit => circuit.Supply == CircuitSupply.Normal).ToList();
                if (lighting.Count == 1)
                    Say($"its lights are all on one circuit, {lighting[0].Name} - {Htm} (15.78) asks a room of clinical risk grade C and above - a Group 1 or 2 medical location - two "
                        + "lighting circuits from two different sources of supply, one of them the secondary power supply");
                if (grade is 'A' or 'B' && normal.Count > 0)
                    Say($"its lighting circuit{(normal.Count == 1 ? string.Empty : "s")} {Names(normal)} {(normal.Count == 1 ? "is" : "are")} on the normal supply - {Htm} (15.93) has a room "
                        + $"of clinical risk grade {grade} in general with its whole lighting on the secondary power supply, for 100% standby lighting");
                else if (grade == 'C' && lighting.Count > 1 && !lighting.Any(Secondary))
                    Say($"none of its lighting circuits, {Names(lighting)}, is on the essential supply - {Htm} (15.78, 15.79) asks one of a clinical room's two lighting circuits "
                        + "from the secondary power supply, for its standby lighting");

                foreach (var circuit in lighting)
                {
                    // 15.81: no lighting on a Medical IT system.
                    if (circuit.Supply == CircuitSupply.MedicalIt)
                        Say($"its lighting circuit {circuit.Name} is on a Medical IT system - {Htm} (15.81) asks no lighting circuit connected to a Medical IT system");
                    // 15.73: a radial, 10 A at most.
                    var breaker = circuit.Breaker > 0 ? circuit.Breaker : Circuits.Design(document, circuit)?.Breaker ?? 0;
                    if (circuit.Use == CircuitUse.RingFinal)
                        Say($"its lighting circuit {circuit.Name} is a ring - {Htm} (15.73) asks lighting circuits wired radial, their protective device {MostBreaker:0} A at most");
                    else if (breaker > MostBreaker + 1e-9)
                        Say($"its lighting circuit {circuit.Name} is protected at {breaker:0} A - {Htm} (15.73) asks lighting circuits wired radial, their protective device {MostBreaker:0} A at most");
                }
            }

            // 15.82, 15.95: an operating theatre's lamps on a dedicated tertiary supply, a battery inverter unit fed from the secondary supply - never Medical IT.
            foreach (var entry in here.Where(entry => OperatingLight(entry.Type)).DistinctBy(entry => (entry.Circuit, entry.Type)))
            {
                if (entry.Circuit.Supply == CircuitSupply.MedicalIt)
                    Say($"its operating light, {entry.Type.Name}, is on the Medical IT circuit {entry.Circuit.Name} - {Htm} (15.82) asks operating theatre lights never on a Medical IT "
                        + "system or its UPS, but on a dedicated tertiary supply of their own");
                else if (entry.Circuit.Supply != CircuitSupply.Ups)
                    Say($"its operating light, {entry.Type.Name}, is on circuit {entry.Circuit.Name}, on the {SupplyName(entry.Circuit.Supply)} supply - {Htm} (15.82, 15.95) asks an "
                        + "operating theatre's lamps a dedicated tertiary supply, a battery inverter unit lasting 3 h at least, itself fed from the secondary power supply");
                else if (fed.Any(other => other.Circuit == entry.Circuit && !OperatingLight(other.Type)))
                    Say($"its operating light, {entry.Type.Name}, shares circuit {entry.Circuit.Name} with other fittings - {Htm} (15.82) asks an operating theatre's lamps a dedicated "
                        + "tertiary supply of their own");
            }

            // 15.97: emergency luminaires on circuits from the secondary supply, where the building has one.
            if (secondary)
                foreach (var entry in here.Where(entry => entry.Type.Form is ComponentForm.EmergencyLight or ComponentForm.ExitSign && entry.Circuit.Supply == CircuitSupply.Normal)
                             .DistinctBy(entry => (entry.Circuit, entry.Type)))
                    Say($"its emergency light, {entry.Type.Name}, is on circuit {entry.Circuit.Name}, on the normal supply - {Htm} (15.97) asks emergency luminaires, self-contained "
                        + "or central battery, connected to circuits from the secondary supply where one is available");

            found.AddRange(said.Select(text => (room, text)));
        }

        return found;
    }
}
