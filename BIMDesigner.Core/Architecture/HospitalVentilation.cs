using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>How Health Technical Memorandum 03-01 asks a room ventilated: supplied, extracted, both, supplied or natural where it can be, any of them.</summary>
public enum AirMode
{
    Supply,
    Extract,
    Both,
    SupplyOrNatural,
    Any
}

/// <summary>The pressure Health Technical Memorandum 03-01 asks a room held at to the corridor: none given, positive, negative, neutral, neutral or negative.</summary>
public enum AirPressure
{
    None,
    Positive,
    Negative,
    Neutral,
    NeutralOrNegative
}

/// <summary>
/// A healthcare room as Health Technical Memorandum 03-01 Part A has it: how it is ventilated, its air changes an hour by the supply - by the
/// extract for one only extracted - and its extract's own where a second is given, its pressure, and where the memorandum says so.
/// </summary>
public sealed record HealthAirKind(string Name, AirMode Mode, double AirChanges, AirPressure Pressure, string Clause, double ExtractChanges = 0);

/// <summary>
/// Healthcare premises' ventilation (round 203), by Health Technical Memorandum 03-01, Specialised ventilation for healthcare premises, Part A
/// (2021) - for a hospital, or a health centre, clinic or surgery, in England.
///
/// Each room sorted by its name into Appendix 2's rows and chapter 8's and Tables 2 to 6's rooms: a general ward, supplied or naturally
/// ventilated, 6 air changes an hour; a single room, any way, 6, at neutral or negative pressure; its WC extracted at 3, a ward's communal toilet
/// at 6, negative; a clean utility supplied at 6, positive, a dirty utility or sluice extracted at 6, negative; an operating theatre supplied at
/// 22, positive (8.36, Appendix 7), its anaesthetic room 15 supplied and extracted (8.42, 8.44), a lay-up preparation room 22, a recovery room 15
/// balanced (8.57), a sterile pack store 6, positive (8.50); critical care and a neutropaenic, transplant or oncology ward supplied at 10,
/// positive (Table 3); an infectious diseases isolation room extracted at 10, negative (Table 4); a birthing room 10 balanced, a neonatal unit 10
/// positive (Table 5); a treatment, procedure, dental or resuscitation room 10 balanced, an endoscopy or bronchoscopy room 10 negative (Table 2);
/// catheterisation and imaging 10 positive; an endoscope reprocessing room extracted at 10; an emergency department's waiting area 6; a
/// post-mortem room supplied at 10 and extracted at 12, negative; a specimen store extracted, negative; a pharmacy's aseptic clean room 20,
/// positive (Table 6).
///
/// What a room is given: its supply terminals' rated airflows, and its extract terminals' and fans' - their extract rate, else their
/// continuous one - l/s; open, its windows' effective area by Approved Document O's Appendix D, as round 196 works it. Its air changes are 3.6
/// times the flow over its volume, m³. Its pressure is read from the balance: positive where more is supplied than extracted, negative where
/// more is extracted, neutral within a tenth either way. Fresh air 10 l/s a person where it is supplied and its Occupant Count given (8.6). An
/// operating theatre's ceiling in four quadrants, a supply terminal in each (8.37).
///
/// Not done: filters, noise, temperature and humidity (Appendix 2's other columns); door protection and leakage (Appendices 4 to 6); positive
/// pressure ventilated lobbies' isolation suites, air passing room to room by transfer grilles and stabilisers; ultra-clean ventilation
/// canopies; containment level 3 laboratories (the ACDP's guide); plant (chapters 4, 6 and 9).
/// </summary>
public static class HospitalVentilation
{
    /// <summary>Fresh air a person, l/s (8.6); the share either way that still counts as balanced.</summary>
    public const double PerPerson = 10, Balanced = 0.1;

    /// <summary>Whether the building is healthcare premises the memorandum is for: a hospital, or a health centre, clinic or surgery, in England.</summary>
    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    /// <summary>The room of Appendix 2, chapter 8 or Tables 2 to 6 a room of healthcare premises is, by its name; none for one they leave to the Building Regulations.</summary>
    public static HealthAirKind? KindOf(Room room)
    {
        var words = HealthNames.WordsOf(room.Name);
        bool Word(params string[] some) => some.Any(words.Contains);
        bool Named(params string[] some) => HealthNames.Has(room.Name, some);
        if (Named("en-suite", "ensuite", "en suite")) return new("single room's WC", AirMode.Extract, 3, AirPressure.Negative, "Appendix 2");
        if (Named("toilet", "wc", "w.c", "lavator", "washroom", "bathroom", "shower")) return new("ward's communal toilet", AirMode.Extract, 6, AirPressure.Negative, "Appendix 2");
        if (Named("dirty utility", "sluice", "disposal")) return new("dirty utility or sluice", AirMode.Extract, 6, AirPressure.Negative, "Appendix 2, 8.47");
        if (Named("clean utility")) return new("clean utility", AirMode.Supply, 6, AirPressure.Positive, "Appendix 2");
        if (Named("sterile pack", "sterile store")) return new("sterile pack store", AirMode.Supply, 6, AirPressure.Positive, "8.50");
        if (Named("specimen store")) return new("specimen store", AirMode.Extract, 0, AirPressure.Negative, "Appendix 2");
        if (Named("endoscope reprocessing", "endoscope decontamination", "reprocessing")) return new("endoscope reprocessing room", AirMode.Extract, 10, AirPressure.Negative, "Appendix 2");
        if (HealthNames.Support(room)) return null;

        // A recovery room is one whatever it recovers from: Theatre Recovery, Endoscopy Recovery, a recovery bay.
        if (Named("sedation") && Named("recovery")) return new("sedation recovery room", AirMode.Both, 10, AirPressure.None, "8.16, Appendix 2");
        if (Named("recovery")) return new("recovery room", AirMode.Both, 15, AirPressure.Neutral, "8.14, 8.57");
        if (Named("lay-up", "lay up", "layup")) return new("lay-up preparation room", AirMode.Supply, 22, AirPressure.Positive, "8.35, Appendix 7");
        if (Named("anaesthetic", "anesthetic")) return new("anaesthetic room", AirMode.Both, 15, AirPressure.Positive, "8.42, 8.44");
        if (Named("operating", "theatre")) return new("operating theatre", AirMode.Supply, 22, AirPressure.Positive, "8.36, Appendix 7");
        if (Named("post-mortem", "post mortem", "postmortem", "autopsy")) return new("post-mortem room", AirMode.Both, 10, AirPressure.Negative, "Appendix 2", 12);
        if (Named("aseptic", "clean room", "cleanroom")) return new("pharmacy aseptic clean room", AirMode.Supply, 20, AirPressure.Positive, "Table 6");
        if (Named("endoscop", "bronchoscop")) return new("endoscopy or bronchoscopy procedure room", AirMode.Both, 10, AirPressure.Negative, "Table 2");
        if (Named("catheter", "cath lab")) return new("catheterisation room", AirMode.Both, 10, AirPressure.Positive, "Appendix 2");
        if (Named("imaging", "x-ray", "xray", "radiograph", "fluoroscop", "angiograph", "interventional") || Word("mri", "ct"))
            return new("imaging room", AirMode.Both, 10, AirPressure.Positive, "8.129, Appendix 2");
        if (Named("neonatal", "special care baby") || Word("nicu", "scbu")) return new("neonatal unit", AirMode.Both, 10, AirPressure.Positive, "Table 5");
        if (HealthNames.Birthing(room)) return new("birthing room", AirMode.Both, 10, AirPressure.Neutral, "Table 5");
        if (Named("isolation") && Named("infectious", "negative pressure", "category 2", "category 3"))
            return new("infectious diseases isolation room", AirMode.Extract, 10, AirPressure.Negative, "Table 4");
        if (Named("isolation")) return null;
        if (Named("bone marrow", "neutropaenic", "neutropenic", "haematology", "oncology", "transplant") || Word("bmt"))
            return new("neutropaenic patients' ward", AirMode.Supply, 10, AirPressure.Positive, "Table 3");
        if (Named("intensive care", "critical care", "high dependency") || Word("icu", "itu", "hdu", "ccu"))
            return new("critical care area", AirMode.Supply, 10, AirPressure.Positive, "Table 3");
        if (Named("sedation")) return new("sedation recovery room", AirMode.Both, 10, AirPressure.None, "8.16, Appendix 2");
        if (Named("treatment", "procedure", "dental", "resus")) return new("treatment room", AirMode.Both, 10, AirPressure.Neutral, "Table 2");
        if (Named("waiting") && (Named("emergency", "a&e", "a & e", "accident") || Word("ed")))
            return new("emergency department waiting area", AirMode.Both, 6, AirPressure.None, "Appendix 2");
        if (Named("single", "side room", "bedroom", "patient room")) return new("single room", AirMode.Any, 6, AirPressure.NeutralOrNegative, "Appendix 2");
        if (HealthNames.Ward(room) || Named("multi-bed", "multi bed", "dormitory") || HealthNames.BedBay(room)) return new("general ward", AirMode.SupplyOrNatural, 6, AirPressure.None, "Appendix 2");
        return null;
    }

    /// <summary>A room's air as given: its supply and extract, l/s, its supply terminals, and its windows' effective area open, m².</summary>
    public static (double Supply, double Extract, IReadOnlyList<Component> Supplies, double Open) Air(BimDocument document, Room room, IReadOnlyList<Point2D> outline)
    {
        var pieces = document.All<Component>().Where(piece => RoomsOf.Holds(document, room, outline, piece))
            .Select(piece => (Piece: piece, Type: document.FindType<ComponentType>(piece.TypeId))).Where(entry => entry.Type is not null).ToList();
        var supplies = pieces.Where(entry => entry.Type!.Form == ComponentForm.SupplyTerminal).ToList();
        var extract = pieces.Where(entry => entry.Type!.Form is ComponentForm.ExtractTerminal or ComponentForm.ExtractFan)
            .Sum(entry => entry.Type!.Form == ComponentForm.ExtractTerminal ? entry.Type.RatedAirflow : entry.Type.ExtractRate > 0 ? entry.Type.ExtractRate : entry.Type.ContinuousRate);
        var (windows, _) = WindowRules.Of(document, room, outline);
        return (supplies.Sum(entry => entry.Type!.RatedAirflow), extract, supplies.Select(entry => entry.Piece).ToList(), windows.Sum(entry => SchoolVentilation.Effective(document, entry.Window)));
    }

    /// <summary>Air changes an hour from a flow, l/s, through a volume, m³.</summary>
    public static double Changes(double flow, double volume) => flow * 3.6 / volume;

    /// <summary>The words for a pressure asked.</summary>
    private static string Said(AirPressure pressure) => pressure switch
    {
        AirPressure.Positive => "at a positive pressure to the corridor - more supplied than extracted",
        AirPressure.Negative => "at a negative pressure to the corridor - more extracted than supplied",
        AirPressure.Neutral => "at a neutral pressure - as much extracted as supplied, within a tenth",
        _ => "at a neutral or negative pressure - no more supplied than extracted, within a tenth"
    };

    /// <summary>Whether the flows hold the pressure asked.</summary>
    public static bool Holds(AirPressure pressure, double supply, double extract) => pressure switch
    {
        AirPressure.Positive => supply > extract * 1.01,
        AirPressure.Negative => extract > supply * 1.01,
        AirPressure.Neutral => Math.Abs(supply - extract) <= Balanced * Math.Max(supply, extract) + 1e-9,
        AirPressure.NeutralOrNegative => supply <= extract * (1 + Balanced) + 1e-9,
        _ => true
    };

    /// <summary>What a healthcare premises' rooms fall short of in ventilation, as Health Technical Memorandum 03-01 asks - said of a room.</summary>
    public static IReadOnlyList<(Room Room, string Said)> Problems(BimDocument document)
    {
        if (!Applies(document)) return [];
        var found = new List<(Room, string)>();
        const string Htm = "Health Technical Memorandum 03-01";
        foreach (var room in document.All<Room>())
        {
            if (KindOf(room) is not { } kind || room.GetBoundary(document) is not { IsEnclosed: true } boundary || boundary.Polygon.Count < 3
                || RoomHeadroom.Measure(document, room) is not { Volume: > 0 } space) continue;
            var volume = space.Volume / 1e9;
            var (supply, extract, supplies, open) = Air(document, room, boundary.Polygon);
            var mechanical = supply > 0 || extract > 0;
            var given = $"supplied {supply:0} l/s and extracted {extract:0} l/s";

            // How it is ventilated.
            var wanting = kind.Mode switch
            {
                AirMode.Supply when supply <= 0 => "mechanical supply",
                AirMode.Extract when extract <= 0 => "mechanical extract",
                AirMode.Both when supply <= 0 || extract <= 0 => "mechanical supply and extract",
                AirMode.SupplyOrNatural when supply <= 0 && open <= 0 => "mechanical supply or opening windows",
                AirMode.Any when !mechanical && open <= 0 => "mechanical supply or extract, or opening windows",
                _ => null
            };
            if (wanting is not null)
            {
                found.Add((room, $"it is {given}{(open > 0 ? $", its windows open {open:0.00} m²" : string.Empty)} - {Htm} ({kind.Clause}) asks {wanting} of {A(kind.Name)}{(kind.AirChanges > 0 ? $", {kind.AirChanges:0} air changes an hour - {kind.AirChanges * volume / 3.6:0} l/s for its {volume:0} m³" : string.Empty)}: supply terminals or extract grilles in it, with their rated airflow"));
                continue;
            }

            // Its air changes: by its supply, or its extract where it is only extracted - any way, the greater - and a second for its extract.
            if (mechanical && kind.AirChanges > 0)
            {
                var (flow, by) = kind.Mode switch
                {
                    AirMode.Extract => (extract, "extracted"),
                    AirMode.Any => supply >= extract ? (supply, "supplied") : (extract, "extracted"),
                    _ => (supply, "supplied")
                };
                if (kind.Mode != AirMode.SupplyOrNatural || supply > 0)
                {
                    var changes = Changes(flow, volume);
                    if (changes < kind.AirChanges - 0.05)
                        found.Add((room, $"it is {by} {flow:0} l/s, {changes:0.0} air changes an hour of its {volume:0} m³ - {Htm} ({kind.Clause}) asks {kind.AirChanges:0} of {A(kind.Name)}: {kind.AirChanges * volume / 3.6:0} l/s"));
                }
            }

            if (kind.ExtractChanges > 0 && Changes(extract, volume) < kind.ExtractChanges - 0.05)
                found.Add((room, $"it is extracted {extract:0} l/s, {Changes(extract, volume):0.0} air changes an hour of its {volume:0} m³ - {Htm} ({kind.Clause}) asks its extract at {kind.ExtractChanges:0} of {A(kind.Name)}: {kind.ExtractChanges * volume / 3.6:0} l/s"));

            // Its pressure, by the balance of what is supplied and extracted.
            if (mechanical && !Holds(kind.Pressure, supply, extract))
                found.Add((room, $"it is {given} - {Htm} ({kind.Clause}) asks {A(kind.Name)} {Said(kind.Pressure)}"));

            // 8.6: fresh air for those in it.
            if (supply > 0 && room.OccupantCount > 0 && supply < PerPerson * room.OccupantCount - 0.05)
                found.Add((room, $"it is supplied {supply:0} l/s for its {room.OccupantCount} people - {Htm} (8.6) asks fresh air of {PerPerson:0} l/s a person at least: {PerPerson * room.OccupantCount:0} l/s"));

            // 8.37: an operating theatre's ceiling in four quadrants, a supply terminal at the middle of each.
            if (kind.Name == "operating theatre" && supply > 0)
            {
                var outline = boundary.Polygon;
                var (midX, midY) = ((outline.Min(p => p.X) + outline.Max(p => p.X)) / 2, (outline.Min(p => p.Y) + outline.Max(p => p.Y)) / 2);
                var quadrants = supplies.Select(piece => (piece.Location.X >= midX ? 1 : 0) + (piece.Location.Y >= midY ? 2 : 0)).Distinct().Count();
                if (quadrants < 4)
                    found.Add((room, $"its supply terminals are in {quadrants} of its ceiling's four quadrants - {Htm} (8.37) asks an operating theatre's ceiling divided into four quadrants and a supply terminal at the middle of each, so that all of it is ventilated"));
            }
        }

        return found;
    }

    /// <summary>A noun with its article: an operating theatre, a general ward.</summary>
    private static string A(string noun) => ("aeiou".Contains(char.ToLowerInvariant(noun[0])) ? "an " : "a ") + noun;
}
