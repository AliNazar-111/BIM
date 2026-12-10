using System.Text.RegularExpressions;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A healthcare building's floor, wall and ceiling finishes by Health Building Note 00-10 Parts A and B (2013), read from each room's finishes
/// as written, room by room as its "Types of finish by room space" table sorts them: sheet or seamless floors in clinical, wet and
/// heavy-traffic rooms (Part A 2.3, chapter 4), slip-resistant where wet (2.9), coved skirtings 100 mm high in clinical areas and their
/// corridors (2.9), no manholes in a clinical area (2.9), matting at an entrance (2.18); walls wiped clean in clinical and wet rooms (Part B
/// 2.16), a theatre's, post-mortem room's and aseptic suite's own wall finish, humidity-resistant paint in a wet room (chapter 5); ceilings
/// jointless in a theatre or aseptic suite (3.24), smooth and imperforate in moderate clinical rooms, humidity-resistant in wet rooms.
/// </summary>
public static class HealthFinishes
{
    private const string Hbn = "Health Building Note 00-10";

    /// <summary>The least height of a coved skirting, mm (Part A 2.9).</summary>
    public const double Cove = 100;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string text, params string[] some) => some.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

    private static bool Named(Room room, params string[] some) => HealthNames.Named(room, some);

    /// <summary>A theatre suite's clinical rooms - an operating theatre, its anaesthetic room, its scrub - not a lecture theatre, nor the theatres' store, office or staff room.</summary>
    public static bool Theatre(Room room) => Named(room, "theatre", "anaesthetic", "scrub") && !HealthNames.Support(room);

    public static bool Aseptic(Room room) => Named(room, "aseptic");

    public static bool PostMortem(Room room) => Named(room, "post-mortem", "post mortem", "postmortem", "autopsy");

    private static bool Assisted(Room room) => Named(room, "assisted bath", "assisted shower");

    /// <summary>Clinical wet: a dirty utility, an assisted bathroom or shower.</summary>
    public static bool ClinicalWet(Room room) => InfectionControl.DirtyUtility(room) || Assisted(room);

    /// <summary>Moderate clinical, for its ceiling: a treatment room, or a clinical wet room.</summary>
    public static bool Moderate(Room room) => InfectionControl.Treatment(room) || ClinicalWet(room);

    /// <summary>A clinical room: dry - a bedroom, a consulting room, a clean utility, a treatment room - wet, or specialist.</summary>
    public static bool Clinical(Room room) =>
        InfectionControl.Clinical(room) || InPatientRooms.Bedroom(room) || CriticalCare.BedArea(room) || Theatre(room) || Aseptic(room) || PostMortem(room) || ClinicalWet(room) || Named(room, "x-ray", "xray");

    /// <summary>A wet room, its floor slip-resistant: a WC, shower room, bathroom or en-suite, a cleaners' room, a post-mortem room.</summary>
    public static bool Wet(Room room) => InPatientRooms.Sanitary(room) || InfectionControl.Cleaners(room) || PostMortem(room) || Assisted(room);

    /// <summary>Heavy traffic: a corridor or hospital street, an entrance, a lift lobby, a stair, a plant room.</summary>
    public static bool HeavyTraffic(Room room) => Named(room, "corridor", "street", "entrance", "lift lobby", "stair", "plant room", "plantroom");

    /// <summary>A floor finish that is not a sheet or seamless one: tiles, boards, timber, stone, carpet.</summary>
    public static bool Jointed(string floor) =>
        Has(floor, "tile", "lvt", "plank", "laminate", "timber", "wood", "oak", "board", "parquet", "carpet", "textile", "stone", "slate", "brick", "cobble");

    /// <summary>A floor finish said to be slip-resistant: slip-resistant, safety flooring, or rated R10 to R13.</summary>
    public static bool SlipResistant(string floor) => Has(floor, "slip", "safety") || Regex.IsMatch(floor, @"\bR1[0-3]\b", RegexOptions.IgnoreCase);

    /// <summary>A coved skirting's height as written, mm - none where no height is given.</summary>
    public static double? CoveHeight(string finish) =>
        Regex.Match(finish, @"(\d{2,3})\s*mm", RegexOptions.IgnoreCase) is { Success: true } found ? double.Parse(found.Groups[1].Value) : null;

    /// <summary>What a healthcare building's rooms' finishes fall short of, as Health Building Note 00-10 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        var outlines = document.All<Room>().Select(room => (Room: room, Boundary: room.GetBoundary(document)))
            .Where(entry => entry.Boundary.IsEnclosed && entry.Boundary.Polygon.Count >= 3).ToDictionary(entry => entry.Room, entry => (IReadOnlyList<Point2D>)entry.Boundary.Polygon);
        var ordered = outlines.Keys.OrderBy(room => document.FindLevel(room.LevelId)?.Elevation ?? 0).ThenBy(room => room.Number, NaturalOrder.Instance)
            .ThenBy(room => room.Name, StringComparer.Ordinal).ToList();
        var chambers = document.All<Component>().Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId)))
            .Where(entry => entry.Type is { Form: ComponentForm.DrainAccess } type && !Has(type.Name, "rodding")).ToList();

        foreach (var room in ordered)
        {
            var (floor, walls, ceiling, skirting) = (room.FloorFinish.Trim(), room.WallFinish.Trim(), room.CeilingFinish.Trim(), room.BaseFinish.Trim());
            var clinical = Clinical(room);
            var wet = Wet(room);
            var traffic = HeavyTraffic(room);
            var corridor = Named(room, "corridor", "street");

            // Part A 2.9: no manhole or inspection chamber in a clinical area.
            if (clinical && chambers.FirstOrDefault(entry => RoomsOf.Holds(document, room, outlines[room], entry.Piece)) is { Type: { } chamber })
                found.Add((room, $"a manhole or inspection chamber, {chamber.Name}, is in it - {Hbn} Part A (2.9) asks none in a clinical area"));

            if (floor.Length > 0)
            {
                // Part A chapter 4: sheet or seamless in clinical, wet and heavy-traffic rooms - a carpet in a clinical or sanitary room is HBN 00-09's to say.
                var carpetSaid = Has(floor, "carpet") && (InfectionControl.Clinical(room) || InPatientRooms.Sanitary(room) || InfectionControl.Cleaners(room));
                if ((clinical || wet || traffic) && Jointed(floor) && !carpetSaid)
                    found.Add((room, $"its floor is {floor} - {Hbn} Part A (2.7, chapter 4) asks {(clinical ? "a clinical room" : wet ? "a wet room" : "a corridor, entrance, lift lobby, stair or plant room")} a sheet or seamless floor finish, flat and without joints or pronounced texture"));

                // Part A 2.9, chapter 4: slip-resistant where wet.
                if (wet && !SlipResistant(floor))
                    found.Add((room, $"its floor is {floor}, not slip-resistant - {Hbn} Part A (2.9, chapter 4) asks a WC, shower room, cleaners' room or other wet room a slip-resistant sheet or seamless floor"));

                // Part A 2.16 to 2.18: matting at an entrance from outside.
                if (Named(room, "entrance") && !Has(floor, "mat") && (Circulation.DoorsOf(document, room) ?? []).Any(entry => entry.Other is null))
                    found.Add((room, $"its floor is {floor} with no entrance matting - {Hbn} Part A (2.16 to 2.18) asks matting at an entrance, for people on foot, trolleys and wheelchairs, slip-resistant in all weathers"));
            }

            // Part A 2.9: a continuous return from floor to wall - coved skirtings 100 mm high - in clinical areas and their corridors.
            if ((clinical || corridor) && (floor.Length > 0 || skirting.Length > 0))
            {
                var said = skirting.Length > 0 ? skirting : floor;
                if (!Has(said, "cove"))
                    found.Add((room, $"its floor meets its walls with no coved skirting - {Hbn} Part A (2.9) asks clinical areas and their corridors a continuous return from floor to wall: coved skirtings at least 100 mm high"));
                else if (CoveHeight(said) is { } high && high < Cove)
                    found.Add((room, $"its coved skirting is {high:0} mm high - {Hbn} Part A (2.9) asks it at least 100 mm high"));
            }

            if (walls.Length > 0)
            {
                // Part B 2.16: impermeable, wiped clean, unharmed by detergents and disinfectants.
                if ((clinical || wet) && Has(walls, "paper", "fabric", "textile", "hessian", "fair-faced", "fair faced", "exposed brick", "exposed block", "cork"))
                    found.Add((room, $"its walls are {walls} - {Hbn} Part B (2.16) asks wall finishes impermeable, easily wiped and unharmed by detergents and disinfectants"));
                else if ((Theatre(room) || PostMortem(room)) && !Has(walls, "thick film", "epoxy", "polyurethane", "two-pack", "2-pack", "pvc", "sheet", "cladding", "hygienic", "stainless", "glass"))
                    found.Add((room, $"its walls are {walls} - {Hbn} Part B (chapter 5) asks a theatre suite or post-mortem room a thick film paint system, 150 to 300 microns"));
                else if (Aseptic(room) && !Has(walls, "sheet", "vinyl", "pvc"))
                    found.Add((room, $"its walls are {walls} - {Hbn} Part B (chapter 5) asks an aseptic suite sheet vinyl walls"));
                else if ((wet || ClinicalWet(room)) && Has(walls, "emulsion", "paint")
                         && !Has(walls, "heavy duty", "heavy-duty", "humidity", "moisture", "bathroom", "pvc", "sheet", "cladding", "tile", "epoxy", "thick film", "vinyl"))
                    found.Add((room, $"its walls are {walls} - {Hbn} Part B (2.16, chapter 5) asks a wet room heavy duty or humidity-resistant paint, or PVC sheet"));
            }

            if (ceiling.Length > 0)
            {
                // Part B 3.24, chapter 5: a theatre or aseptic suite jointless, nothing reached through it; moderate clinical rooms smooth and imperforate; wet rooms humidity-resistant.
                if ((Theatre(room) || Aseptic(room)) && Has(ceiling, "tile", "grid", "lay-in", "lay in", "mineral fibre", "mineral fiber", "perforated", "textured", "demountable"))
                    found.Add((room, $"its ceiling is {ceiling} - {Hbn} Part B (3.24, chapter 5) asks a theatre suite or aseptic suite a jointless, smooth, imperforate ceiling, with no access through it"));
                else if (Moderate(room) && (Has(ceiling, "exposed", "lay-in", "lay in", "textured", "perforated", "mineral fibre", "mineral fiber") || Has(ceiling, "tile") && !Has(ceiling, "concealed")))
                    found.Add((room, $"its ceiling is {ceiling} - {Hbn} Part B (chapter 5) asks a treatment room, dirty utility or assisted bathroom a jointless or concealed-grid ceiling, smooth, imperforate and resistant to high humidity"));
                else if (wet && !clinical && Has(ceiling, "textured", "perforated", "mineral fibre", "mineral fiber"))
                    found.Add((room, $"its ceiling is {ceiling} - {Hbn} Part B (3.16, chapter 5) asks a WC, shower room or cleaners' room a smooth ceiling resistant to high humidity"));
            }
        }

        return found;
    }
}
