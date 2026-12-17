using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A floor spanning one way onto what carries it, checked as what it is made of: concrete on a profiled deck (round 238), precast hollowcore units
/// (round 239). Its type and level, what it is and what of, its longest span and its depth, mm, and its checks; no checks where it could not be judged,
/// which its limits say.
/// </summary>
public interface ISpanningFloorCheck
{
    string Name { get; }

    Floor Floor { get; }

    string Kind { get; }

    string Of { get; }

    double Span { get; }

    double Depth { get; }

    string Grade { get; }

    string By { get; }

    IReadOnlyList<StrengthCheck> Checks { get; }

    string Limits { get; }

    StrengthCheck? Worst { get; }

    double Ratio { get; }

    bool Enough { get; }
}

/// <summary>A floor on a profiled deck, checked (round 238): its type and level, its deck, its longest span between what carries it, its depths, mm, and its checks.</summary>
public sealed record DeckCheck(string Name, Floor Floor, DeckType Deck, double Span, double Depth, double Topping, string Grade, string By, IReadOnlyList<StrengthCheck> Checks, string Limits)
    : ISpanningFloorCheck
{
    public StrengthCheck? Worst => Checks.Count == 0 ? null : Checks.MaxBy(check => check.Ratio);

    public double Ratio => Worst?.Ratio ?? 0;

    public bool Enough => Ratio <= 1 + 1e-9;

    public string Kind => "Composite slab";

    public string Of => Deck.Name;
}

/// <summary>
/// Composite slabs - concrete cast on a profiled steel deck, its ribs filled - by BS EN 1994-1-1, each over its longest span between the beams or
/// walls it bears on, simply supported as 9.4.2(5) lets a continuous one be. The sheet first, alone, as the concrete is cast on it unpropped (9.3,
/// 9.5, 9.6): the wet concrete 1 kN/m³ heavier than set (BS EN 1991-1-1 Table A.1), more of it where the sheet sags past a tenth of the slab's
/// depth (9.3.2(2)), and the people working on it 1.5 kN/m² over 3 m of its span and 0.75 kN/m² over the rest (BS EN 1991-1-6 4.11.1, as used
/// in the UK); its moment resistance and its sag against span/180. Then the slab: its plastic moment resistance with the sheet its tension steel
/// (9.7.2(5)), its vertical shear by BS EN 1992-1-1 6.2.2 over the ribs (9.7.5), its longitudinal shear by the m-k method where the maker's m and
/// k are given (9.7.3), how far it sags under what is put on it once set - the average of its cracked and uncracked sections at n = 2 Ea/Ecm
/// (5.4.2.2(11)) - with the sheet's own sag, against span/250 and what comes after against span/500 (BS EN 1992-1-1 7.4.1(4), (5)), and its
/// least depths (9.2.1(2)).
/// </summary>
public static class DeckDesign
{
    private const double SteelModulus = 210000, WorkingArea = 3, Working = 1.5, Elsewhere = 0.75;

    public static IReadOnlyList<DeckCheck> Of(BimDocument document, StructuralAnalysis analysis) => Of(document, analysis.Loading);

    public static IReadOnlyList<DeckCheck> Of(BimDocument document, StructuralLoading loading)
    {
        var checks = new List<DeckCheck>();
        foreach (var span in loading.Spans)
        {
            if (span.Span <= 0 || document.FindType<SlabType>(span.Floor.TypeId) is not { } type || Decks.In(document, type.Structure) is not { } found) continue;
            checks.Add(Check(document, span, type, found.Index, found.Deck));
        }

        return checks;
    }

    private static DeckCheck Check(BimDocument document, FloorSpan span, SlabType type, int index, DeckType deck)
    {
        var structure = type.Structure;
        var fill = Decks.FillOf(structure, index);
        var material = fill is null ? null : document.FindMaterial(fill.MaterialId);
        var concrete = AnalyticalModel.MaterialOf(document, material);
        var topping = fill?.Thickness ?? 0;
        var depth = topping + deck.Depth;
        var name = $"{type.Name}, {document.FindLevel(span.Floor.LevelId)?.Name ?? "no level"}";
        DeckCheck Unchecked(string why, string by = "BS EN 1994-1-1") => new(name, span.Floor, deck, span.Span, depth, topping, concrete.Quality, by, Array.Empty<StrengthCheck>(), why);

        if (document.ProjectInformation.ClearanceStandard.IsUs())
            return Unchecked("In a US project a composite deck-slab is designed from its maker's load tables, tested as ANSI/SDI C-2017 has them: not worked out here.", "ANSI/SDI C-2017");
        if (fill is null)
            return Unchecked("The deck stands alone, its ribs not filled: it is not a composite slab, and what is laid on it is not checked here.");
        if (concrete.Kind != AnalyticalMaterialKind.Concrete)
            return Unchecked($"What fills its ribs, {material?.Name ?? "the layer over it"}, is not concrete: not a composite slab to check.");

        var c = System.Globalization.CultureInfo.InvariantCulture;
        var fck = ConcreteDesign.StrengthOf(concrete.Quality);
        var length = span.Span / 1000;
        var set = (material?.Density ?? 2400) * 9.81 / 1000;
        var wet = set + 1;
        var held = (topping + deck.Fill) / 1000;
        var sheet = deck.Mass * 9.81 / 1000;
        var notes = new List<string>();
        var list = new List<StrengthCheck>();

        // The sheet alone, the concrete wet on it: how far it sags, a tenth of the slab's depth or more adding 0.7 of that depth of concrete over the span.
        double Sag(double load, double inertia) => 5 * load * Math.Pow(span.Span, 4) / (384 * SteelModulus * inertia);
        var casting = held * wet + sheet;
        var sag = Sag(casting, deck.Inertia);
        if (sag > depth / 10)
        {
            casting += 0.7 * sag / 1000 * wet;
            notes.Add($"the sheet sags {sag.ToString("0.0", c)} mm under the wet concrete, past a tenth of the slab's depth: 0.7 of it more concrete taken over the span (9.3.2(2))");
            sag = Sag(casting, deck.Inertia);
        }

        var area = Math.Min(WorkingArea, length);
        var working = Elsewhere * length * length / 8 + (Working - Elsewhere) * (area * length / 4 - area * area / 8);
        var castingMoment = 1.35 * casting * length * length / 8 + 1.5 * working;
        list.Add(new StrengthCheck("Sheet bending as it is cast", castingMoment, deck.MomentResistance, "kNm/m", deck.GivenMoment > 0 ? "BS EN 1994-1-1 9.5, the maker's resistance" : "BS EN 1994-1-1 9.5, BS EN 1993-1-3 6.1.4.1",
            deck.GivenMoment > 0 ? string.Empty : $"its crest {deck.CrestShare.ToString("0%", c)} effective (BS EN 1993-1-5 4.4)",
            $"1.35 x {casting.ToString("0.00", c)} kN/m² wet concrete and sheet, 1.5 x people working on it"));
        list.Add(new StrengthCheck("Sheet sag as it is cast", sag, span.Span / 180, "mm", "BS EN 1994-1-1 9.6(2), its recommended value", string.Empty, "the wet concrete and the sheet"));

        // The slab, set: its loads, the worse of 6.10a and 6.10b as the UK National Annex has them.
        var psi = StructuralLoading.Psi(document, LoadNature.Imposed);
        var (g, q) = (span.Dead, span.Imposed);
        var ultimate = Math.Max(1.35 * g + 1.5 * psi.Combination * q, 1.25 * g + 1.5 * q);
        var moment = ultimate * length * length / 8;
        var shear = ultimate * length / 2;
        var under = $"{ultimate.ToString("0.00", c)} kN/m² - G {g.ToString("0.00", c)}, Q {q.ToString("0.00", c)} ({span.Said}) - by BS EN 1990 6.10a/b";

        // Plastic moment resistance, its neutral axis over the sheet: Np = Ap fyp, x = Np / 0.85 fcd b, M = Np (dp - x/2).
        var dp = depth - deck.Centroid;
        var np = deck.SteelArea * deck.YieldStrength;
        var x = np / (0.85 * fck / 1.5 * 1000);
        var resistance = np * (dp - x / 2) / 1e6;
        if (x > topping) notes.Add($"its plastic neutral axis, {x.ToString("0", c)} mm down, is in the ribs: 9.7.2(6) would give it a little less");
        list.Add(new StrengthCheck("Composite bending", moment, resistance, "kNm/m", "BS EN 1994-1-1 9.7.2(5)", $"dp {dp.ToString("0", c)} mm, x {x.ToString("0.0", c)} mm, full shear connection", under));

        // Vertical shear over the ribs: BS EN 1992-1-1 6.2.2 with the sheet as the tension steel, the ribs' width b0 a metre.
        var ribs = deck.RibWidth * 1000 / deck.Pitch;
        var vRdc = PlateDesign.OneWayEurocode(dp, deck.SteelArea / (ribs * dp), fck);
        list.Add(new StrengthCheck("Vertical shear", shear, vRdc * ribs * dp / 1000, "kN/m", "BS EN 1994-1-1 9.7.5, BS EN 1992-1-1 6.2.2", $"b0 {ribs.ToString("0", c)} mm a metre", under));

        // Longitudinal shear by the m-k method, Ls a quarter of the span under an even load: V = b dp / γVs (m Ap / b Ls + k), γVs 1.25.
        if (deck.ShearM > 0 || deck.ShearK > 0)
        {
            var shearSpan = span.Span / 4;
            var longitudinal = 1000 * dp / 1.25 * (deck.ShearM * deck.SteelArea / (1000 * shearSpan) + deck.ShearK) / 1000;
            list.Add(new StrengthCheck("Longitudinal shear", shear, longitudinal, "kN/m", "BS EN 1994-1-1 9.7.3", $"m {deck.ShearM.ToString("0.###", c)}, k {deck.ShearK.ToString("0.####", c)} N/mm², Ls {Units.Metres(shearSpan, "0.00")}", under));
        }
        else notes.Add("longitudinal shear is not checked: it rests on the maker's m and k from their tests (9.7.3), which this deck's type does not give");

        // How far it sags: the sheet's own as it was cast, and once set what is put on it - finishes, partitions, ψ2 of the imposed load - on the
        // average of its cracked and uncracked sections, in steel at n = 2 Ea/Ecm.
        var ecm = 22000 * Math.Pow((fck + 8) / 10, 0.3);
        var n = 2 * SteelModulus / ecm;
        var inertia = (Uncracked(deck, topping, dp, n) + Cracked(deck, dp, n)) / 2;
        var later = Math.Max(0, g - held * set - sheet) + psi.QuasiPermanent * q;
        var after = Sag(later, inertia);
        list.Add(new StrengthCheck("Sag, all told", sag + after, span.Span / 250, "mm", "BS EN 1992-1-1 7.4.1(4)",
            $"the sheet's {sag.ToString("0.0", c)} as cast and {after.ToString("0.0", c)} after, I {(inertia / 1e4).ToString("0", c)} cm⁴/m at n {n.ToString("0.0", c)}",
            $"{later.ToString("0.00", c)} kN/m² put on it once set, ψ2 {psi.QuasiPermanent.ToString("0.0", c)} of the imposed"));
        list.Add(new StrengthCheck("Sag after it is cast", after, span.Span / 500, "mm", "BS EN 1992-1-1 7.4.1(5)", string.Empty, "finishes, partitions and ψ2 of the imposed load"));

        // Its least depths.
        list.Add(new StrengthCheck("Concrete over the ribs", 40, topping, "mm", "BS EN 1994-1-1 9.2.1(2)", "at least 40 mm, 50 mm where it is a composite beam's flange or a diaphragm", string.Empty));
        list.Add(new StrengthCheck("Overall depth", 80, depth, "mm", "BS EN 1994-1-1 9.2.1(2)", "at least 80 mm, 90 mm where it is a composite beam's flange or a diaphragm", string.Empty));

        if (span.Overhang > 300) notes.Add($"it runs {Units.Metres(span.Overhang, "0.00")} past a beam to its edge: a cantilever is not checked");
        notes.Add("propping, web crippling over the beams, the mesh in it and its fire resistance are not checked");
        var said = $"{deck.Name} under {depth.ToString("0", c)} mm of {concrete.Quality}, {topping.ToString("0", c)} mm over its ribs, spanning {Units.Metres(span.Span, "0.00")} between the beams or walls it bears on. "
                   + char.ToUpperInvariant(notes[0][0]) + string.Join("; ", notes)[1..] + ".";
        return new DeckCheck(name, span.Floor, deck, span.Span, depth, topping, $"{concrete.Quality}, S{deck.YieldStrength:0} sheet", "BS EN 1994-1-1", list, said);
    }

    /// <summary>
    /// The slab's second moment of area uncracked, mm⁴/m in steel: the concrete over its ribs and in them, over n, and the sheet, about their
    /// centroid. Each rib a trapezium so wide at its top and its bottom.
    /// </summary>
    public static double Uncracked(DeckType deck, double topping, double dp, double n)
    {
        var (top, bottom, rib) = (deck.RibTop, deck.RibBottom, deck.Depth);
        var count = 1000 / deck.Pitch;
        var ribArea = (top + bottom) / 2 * rib;
        var ribDown = rib * (top + 2 * bottom) / (3 * (top + bottom));
        var ribOwn = Math.Pow(rib, 3) * (top * top + 4 * top * bottom + bottom * bottom) / (36 * (top + bottom));
        var parts = new[]
        {
            (Area: 1000 * topping / n, Down: topping / 2, Own: 1000 * Math.Pow(topping, 3) / 12 / n),
            (Area: count * ribArea / n, Down: topping + ribDown, Own: count * ribOwn / n),
            (Area: deck.SteelArea, Down: dp, Own: deck.Section(deck.Crest).Inertia)
        };
        var centroid = parts.Sum(part => part.Area * part.Down) / parts.Sum(part => part.Area);
        return parts.Sum(part => part.Own + part.Area * Math.Pow(part.Down - centroid, 2));
    }

    /// <summary>Its second moment of area cracked, mm⁴/m in steel: the concrete in compression over its neutral axis, over n, and the sheet - b x² / 2n = Ap (dp - x).</summary>
    public static double Cracked(DeckType deck, double dp, double n)
    {
        var (b, ap) = (1000.0, deck.SteelArea);
        var x = (-ap + Math.Sqrt(ap * ap + 2 * b * ap * dp / n)) / (b / n);
        return b * Math.Pow(x, 3) / (3 * n) + ap * Math.Pow(dp - x, 2) + deck.Section(deck.Crest).Inertia;
    }
}
