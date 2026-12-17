using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A profiled steel deck (round 238): a galvanised sheet folded into ribs at a spacing, each the shape of the concrete cast into it - so wide at its
/// top, between the crests of the sheet either side, and so wide at its bottom, on the sheet's trough. Open ribs - trapezoidal - are wider at their
/// top; re-entrant ribs, dovetailed, at their bottom. Its sheet's thickness is as sold, its zinc with it; worked out at its core, 0.04 mm less for
/// Z275 (BS EN 1993-1-3 3.2.4). It is the layer of a floor type marked a structural deck, as thick as it is deep.
/// </summary>
public sealed class DeckType : ElementType
{
    /// <summary>The zinc of Z275 coating, both faces, mm: what a sheet's core is thinner than it is sold.</summary>
    public const double Coating = 0.04;

    public DeckType(string name) : base(name)
    {
    }

    public override BuiltInCategory Category => BuiltInCategory.Profiles;

    /// <summary>How deep its ribs are, mm: the layer's thickness.</summary>
    public double Depth { get; set; } = 60;

    /// <summary>How far apart its ribs are, centre to centre, mm.</summary>
    public double Pitch { get; set; } = 300;

    /// <summary>How wide the concrete in a rib is at its top, between the sheet's crests, mm.</summary>
    public double RibTop { get; set; } = 180;

    /// <summary>How wide the concrete in a rib is at its bottom, on the sheet's trough, mm.</summary>
    public double RibBottom { get; set; } = 120;

    /// <summary>The sheet's thickness as sold, its zinc with it, mm.</summary>
    public double Thickness { get; set; } = 0.9;

    /// <summary>The steel's yield strength fyp, N/mm²: 350 for S350GD (BS EN 10346).</summary>
    public double YieldStrength { get; set; } = 350;

    /// <summary>What the sheet is made of; galvanised steel unless set.</summary>
    public Guid MaterialId { get; set; }

    /// <summary>The maker's m and k for longitudinal shear, N/mm², from their tests (BS EN 1994-1-1 9.7.3, B.3); none given where nought.</summary>
    public double ShearM { get; set; }

    public double ShearK { get; set; }

    /// <summary>The maker's sagging moment resistance of the sheet alone, kNm/m, and its second moment of area, cm⁴/m: worked out from its shape where nought.</summary>
    public double GivenMoment { get; set; }

    public double GivenInertia { get; set; }

    /// <summary>The sheet's thickness at its core, mm.</summary>
    public double Core => Math.Max(0.1, Thickness - Coating);

    /// <summary>Whether its ribs are dovetailed: narrower at their top than at their bottom.</summary>
    public bool ReEntrant => RibTop < RibBottom;

    /// <summary>The width of the sheet's crest between two ribs, mm.</summary>
    public double Crest => Math.Max(0, Pitch - RibTop);

    /// <summary>The length of one web of the sheet, from trough to crest, mm.</summary>
    public double Web => Math.Sqrt(Depth * Depth + Math.Pow((RibTop - RibBottom) / 2, 2));

    /// <summary>The length of sheet a rib takes, unfolded: its trough, its two webs and a crest, mm.</summary>
    public double Developed => RibBottom + Crest + 2 * Web;

    /// <summary>The area of the sheet's core a metre wide, mm²/m: Ap.</summary>
    public double SteelArea => Core * Developed * 1000 / Pitch;

    /// <summary>What a square metre of the sheet weighs, kg, its zinc with it: its thickness unfolded by 7850 kg/m³.</summary>
    public double Mass => Thickness * Developed / Pitch * 7.85;

    /// <summary>How much concrete its ribs take a square metre, as a depth, mm: a rib's mean width by its depth, over the rib spacing.</summary>
    public double Fill => (RibTop + RibBottom) / 2 * Depth / Pitch;

    /// <summary>The mean width of the concrete in a rib, b0, mm: an open rib's mean width, a re-entrant rib's least (BS EN 1994-1-1 Figure 9.2).</summary>
    public double RibWidth => ReEntrant ? RibTop : (RibTop + RibBottom) / 2;

    /// <summary>How high the sheet's centroid is over its underside, e, mm.</summary>
    public double Centroid => Section(Crest).Centroid;

    /// <summary>
    /// The sheet's section a metre wide - its centroid over its underside, mm, and its second moment of area about it, mm⁴/m - with its crest so wide:
    /// a thin sheet of its core thickness, its trough, crest and webs each a line.
    /// </summary>
    public (double Centroid, double Inertia, double Area) Section(double crest)
    {
        var t = Core;
        var length = RibBottom + crest + 2 * Web;
        var e = (crest * Depth + 2 * Web * Depth / 2) / length;
        var inertia = crest * t * Math.Pow(Depth - e, 2) + RibBottom * t * e * e + 2 * Web * t * (Depth * Depth / 12 + Math.Pow(Depth / 2 - e, 2));
        return (e, inertia * 1000 / Pitch, t * length * 1000 / Pitch);
    }

    /// <summary>
    /// How much of its crest works in compression, sagging: BS EN 1993-1-5 4.4 for an internal element under even compression, kσ 4, ψ 1 -
    /// λp = (b/t) / (28.4 ε √kσ), ρ = (λp - 0.22) / λp² past 0.673. Its webs are taken to work whole.
    /// </summary>
    public double CrestShare
    {
        get
        {
            var epsilon = Math.Sqrt(235 / YieldStrength);
            var slenderness = Crest / Core / (28.4 * epsilon * 2);
            return slenderness <= 0.673 ? 1 : Math.Min(1, (slenderness - 0.22) / (slenderness * slenderness));
        }
    }

    /// <summary>Its section sagging, its crest as much of it as works: its centroid, mm, its second moment of area, mm⁴/m, and its least elastic modulus, mm³/m.</summary>
    public (double Centroid, double Inertia, double Modulus) Effective
    {
        get
        {
            var (e, inertia, _) = Section(Crest * CrestShare);
            return (e, inertia, inertia / Math.Max(e, Depth - e));
        }
    }

    /// <summary>What the sheet alone carries sagging, kNm/m: the maker's figure, or Weff fyp / γM0, γM0 1.0 (BS EN 1993-1-3 6.1.4.1).</summary>
    public double MomentResistance => GivenMoment > 0 ? GivenMoment : Effective.Modulus * YieldStrength / 1.0 / 1e6;

    /// <summary>Its second moment of area to work out how far it sags, mm⁴/m: the maker's, or its effective section's.</summary>
    public double Inertia => GivenInertia > 0 ? GivenInertia * 1e4 : Effective.Inertia;

    /// <summary>Why a deck of these sizes could not be made, or null where it can.</summary>
    public static string? Unmade(double depth, double pitch, double top, double bottom, double thickness) =>
        depth is < 30 or > 250 ? "A deck is between 30 and 250 mm deep."
        : thickness is < 0.5 or > 3 ? "A deck's sheet is between 0.5 and 3 mm thick."
        : bottom < 20 || top < 20 ? "A rib is at least 20 mm wide, top and bottom."
        : top > pitch - 10 || bottom > pitch - 10 ? "A rib is narrower than the ribs are apart, or there is no crest between them."
        : Math.Abs(top - bottom) / 2 > depth * 2 ? "A rib's sides lean no more than two across to one up."
        : null;

    public DeckType Duplicate(string name) => WithCommonOf(new DeckType(name)
    {
        Depth = Depth, Pitch = Pitch, RibTop = RibTop, RibBottom = RibBottom, Thickness = Thickness, YieldStrength = YieldStrength, MaterialId = MaterialId,
        ShearM = ShearM, ShearK = ShearK, GivenMoment = GivenMoment, GivenInertia = GivenInertia
    });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        bool Shape(double depth, double pitch, double top, double bottom, double thickness, Action apply)
        {
            if (!double.IsFinite(depth + pitch + top + bottom + thickness) || Unmade(depth, pitch, top, bottom, thickness) is not null) return false;
            apply();
            return true;
        }

        // The deck layer of each type built on it is as thick as the deck is deep, so it follows - and back again on undo, which sets this the same way.
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.Depth, () => Depth, v => Shape(v, Pitch, RibTop, RibBottom, Thickness, () =>
        {
            Depth = v;
            if (document is null) return;
            foreach (var type in Decks.UsedBy(document, this))
            {
                var structure = type is SlabType slab ? slab.Structure : ((WallType)type).Structure;
                foreach (var layer in structure.Layers.Where(layer => layer.DeckTypeId == Id)) layer.Thickness = v;
            }
        }));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.Pitch, () => Pitch, v => Shape(Depth, v, RibTop, RibBottom, Thickness, () => Pitch = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.RibTop, () => RibTop, v => Shape(Depth, Pitch, v, RibBottom, Thickness, () => RibTop = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.RibBottom, () => RibBottom, v => Shape(Depth, Pitch, RibTop, v, Thickness, () => RibBottom = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.Thickness, () => Thickness, v => Shape(Depth, Pitch, RibTop, RibBottom, v, () => Thickness = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.Yield, () => YieldStrength, v =>
        {
            if (!double.IsFinite(v) || v < 200 || v > 600) return false;
            YieldStrength = v;
            return true;
        });
        if (document is not null)
            yield return ParameterValue.BindChoice(DeckTypeParameters.Material,
                () => document.FindMaterial(MaterialId)?.Name ?? "<by category>",
                v => MaterialId = document.Materials.FirstOrDefault(material => material.Name == v)?.Id ?? Guid.Empty,
                new[] { "<by category>" }.Concat(document.Materials.Select(material => material.Name).OrderBy(name => name)).ToArray());

        bool Given(double v, double most, Action apply)
        {
            if (!double.IsFinite(v) || v < 0 || v > most) return false;
            apply();
            return true;
        }

        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.ShearM, () => ShearM, v => Given(v, 1000, () => ShearM = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.ShearK, () => ShearK, v => Given(v, 10, () => ShearK = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.GivenMoment, () => GivenMoment, v => Given(v, 100, () => GivenMoment = v));
        yield return ParameterValue.BindValidated<double>(DeckTypeParameters.GivenInertia, () => GivenInertia, v => Given(v, 10000, () => GivenInertia = v));

        yield return ParameterValue.ReadOnly(DeckTypeParameters.Shape, () => ReEntrant ? "Re-entrant" : "Trapezoidal");
        yield return ParameterValue.ReadOnly(DeckTypeParameters.SteelArea, () => Math.Round(SteelArea));
        yield return ParameterValue.ReadOnly(DeckTypeParameters.Mass, () => Math.Round(Mass, 2));
        yield return ParameterValue.ReadOnly(DeckTypeParameters.Fill, () => Math.Round(Fill / 1000, 4));
        yield return ParameterValue.ReadOnly(DeckTypeParameters.Moment, () => Math.Round(MomentResistance, 2));
        yield return ParameterValue.ReadOnly(DeckTypeParameters.Inertia, () => Math.Round(Inertia / 1e4, 1));
        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }

    /// <summary>
    /// The decks a project starts with: trapezoidal decks 60 mm deep at 300 - 0.9 and 1.2 mm - and 80 mm at 300, 1.0 mm, and a re-entrant deck 51 mm
    /// deep at 152.5, 0.9 mm, of S350; in a US project's sizes, 2 in and 3 in composite decks at 12 in, 20 gage (0.0358 in at its core), of 50 ksi
    /// steel. Shapes as such decks commonly are, for the maker's own to be put in.
    /// </summary>
    public static IReadOnlyList<DeckType> Library(Guid steel)
    {
        DeckType Deck(string name, string mark, double depth, double pitch, double top, double bottom, double thickness, double fy) => new(name)
        {
            Depth = depth, Pitch = pitch, RibTop = top, RibBottom = bottom, Thickness = thickness, YieldStrength = fy, MaterialId = steel, TypeMark = mark
        };

        const double inch = 25.4;
        return new[]
        {
            Deck("Trapezoidal Deck 60 x 0.9", "DK1", 60, 300, 180, 120, 0.9, 350),
            Deck("Trapezoidal Deck 60 x 1.2", "DK2", 60, 300, 180, 120, 1.2, 350),
            Deck("Trapezoidal Deck 80 x 1.0", "DK3", 80, 300, 190, 130, 1.0, 350),
            Deck("Re-entrant Deck 51 x 0.9", "DK4", 51, 152.5, 120, 140, 0.9, 350),
            Deck("Composite Deck 2 in, 20 ga", "DK5", 2 * inch, 12 * inch, 7 * inch, 5 * inch, 0.0358 * inch + Coating, 50 * 6.89476),
            Deck("Composite Deck 3 in, 20 ga", "DK6", 3 * inch, 12 * inch, 7.25 * inch, 4.75 * inch, 0.0358 * inch + Coating, 50 * 6.89476)
        };
    }
}

public static class DeckTypeParameters
{
    public static readonly ParameterDefinition Depth = new("Deck Depth", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Pitch = new("Rib Spacing", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition RibTop = new("Rib Width at Top", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition RibBottom = new("Rib Width at Bottom", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Thickness = new("Sheet Thickness (mm)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Yield = new("Yield Strength (N/mm²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Material = new("Sheet Material", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.MaterialsAndFinishes);
    public static readonly ParameterDefinition ShearM = new("Longitudinal Shear m (N/mm², 0 = not given)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition ShearK = new("Longitudinal Shear k (N/mm², 0 = not given)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition GivenMoment = new("Maker's Moment Resistance (kNm/m, 0 = worked out)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition GivenInertia = new("Maker's Second Moment of Area (cm⁴/m, 0 = worked out)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Shape = new("Rib Shape", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition SteelArea = new("Steel Area (mm²/m)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Mass = new("Mass (kg/m²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Fill = new("Concrete in the Ribs (m³/m²)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Moment = new("Moment Resistance, Sheet Alone (kNm/m)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Inertia = new("Second Moment of Area (cm⁴/m)", ParameterDataType.Number, ParameterBinding.Type, ParameterGroup.Structural);

    /// <summary>On a floor type with a deck layer: which deck it is, and what fills its ribs.</summary>
    public static readonly ParameterDefinition Deck = new("Structural Deck", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Usage = new("Deck Usage", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
}

/// <summary>A rib of a deck under a floor: how far across the floor its middle is, mm, and the stretches along it the floor covers, each from so far to so far.</summary>
public readonly record struct DeckRib(double Across, IReadOnlyList<(double From, double To)> Stretches);

/// <summary>
/// Structural decks (round 238): which layer of a build-up is one, what a square metre of it holds - its sheet, and the concrete of the layer over it
/// in its ribs - and where its ribs run under a floor, along the way it spans.
/// </summary>
public static class Decks
{
    /// <summary>The label of a deck layer's function, as Revit names it.</summary>
    public const string Label = "Structural Deck [1]";

    /// <summary>A layer's deck, where it is one and its deck type is in the project.</summary>
    public static DeckType? Of(BimDocument document, MaterialLayer layer) =>
        layer.DeckTypeId == Guid.Empty ? null : document.FindType<DeckType>(layer.DeckTypeId);

    /// <summary>A build-up's deck layer - the first - its place in the build-up, and its deck; null where it has none.</summary>
    public static (int Index, MaterialLayer Layer, DeckType Deck)? In(BimDocument document, CompoundStructure structure)
    {
        for (var i = 0; i < structure.Layers.Count; i++)
            if (Of(document, structure.Layers[i]) is { } deck)
                return (i, structure.Layers[i], deck);
        return null;
    }

    /// <summary>A floor's deck layer, where its type has one.</summary>
    public static (int Index, MaterialLayer Layer, DeckType Deck)? In(BimDocument document, Slab slab) =>
        slab is Floor && document.FindType<SlabType>(slab.TypeId) is { } type ? In(document, type.Structure) : null;

    /// <summary>What fills a deck layer's ribs: the first layer over it with thickness, where it is bound to it; none where it stands alone or is the top.</summary>
    public static MaterialLayer? FillOf(CompoundStructure structure, int index)
    {
        if (structure.Layers[index].DeckUsage == DeckUsage.StandaloneDeck) return null;
        for (var i = index - 1; i >= 0; i--)
            if (structure.Layers[i].Thickness > 0)
                return structure.Layers[i];
        return null;
    }

    /// <summary>
    /// What a build-up holds a square metre, layer by layer, as layers of solid material: each layer its own thickness of its material, but a deck
    /// layer the sheet's own thickness unfolded - of the deck's material - and, bound to the layer over it, that layer's material to the depth its
    /// ribs hold; and a layer of hollowcore units the depth of concrete they hold, their cores left out (round 239). What weighs it, measures it and
    /// sounds it reads this.
    /// </summary>
    public static IReadOnlyList<(MaterialLayer Layer, Guid MaterialId, double Thickness)> Amounts(BimDocument document, CompoundStructure structure)
    {
        var amounts = new List<(MaterialLayer, Guid, double)>();
        for (var i = 0; i < structure.Layers.Count; i++)
        {
            var layer = structure.Layers[i];
            if (Hollowcores.Of(document, layer) is { } unit)
            {
                amounts.Add((layer, layer.MaterialId, unit.SolidThickness));
                continue;
            }

            if (Of(document, layer) is not { } deck)
            {
                amounts.Add((layer, layer.MaterialId, layer.Thickness));
                continue;
            }

            amounts.Add((layer, deck.MaterialId == Guid.Empty ? layer.MaterialId : deck.MaterialId, deck.Thickness * deck.Developed / deck.Pitch));
            if (FillOf(structure, i) is { } fill) amounts.Add((fill, fill.MaterialId, deck.Fill));
        }

        return amounts;
    }

    /// <summary>The depth of a layer's own material a square metre holds, mm: its thickness, the ribs' concrete with it where a deck is bound to it.</summary>
    public static double Held(BimDocument document, CompoundStructure structure, MaterialLayer layer) =>
        Amounts(document, structure).Where(amount => ReferenceEquals(amount.Layer, layer) && amount.MaterialId == layer.MaterialId).Sum(amount => amount.Thickness);

    /// <summary>The way a deck's ribs run under a floor - the way it spans, as drawn, or across its short way - a unit vector, and square across it, to its left.</summary>
    public static (Vector2D Along, Vector2D Across) Ways(Slab floor)
    {
        Vector2D along;
        if (floor is Floor { SpanDirection: { } degrees }) along = new Vector2D(Math.Cos(degrees * Math.PI / 180), Math.Sin(degrees * Math.PI / 180));
        else
        {
            var (minX, maxX, minY, maxY) = (floor.Boundary.Min(p => p.X), floor.Boundary.Max(p => p.X), floor.Boundary.Min(p => p.Y), floor.Boundary.Max(p => p.Y));
            along = maxX - minX <= maxY - minY ? Vector2D.UnitX : Vector2D.UnitY;
        }

        return (along, along.PerpendicularLeft());
    }

    /// <summary>The span direction a floor of a decked type is given when drawn with none: across its short way, degrees, as the analysis would take it.</summary>
    public static double ShortWay(IReadOnlyList<Point2D> outline)
    {
        var (minX, maxX, minY, maxY) = (outline.Min(p => p.X), outline.Max(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.Y));
        return maxX - minX <= maxY - minY ? 0 : 90;
    }

    /// <summary>The wall, floor and roof types built on a deck: a deck is used through them, not placed.</summary>
    public static IReadOnlyList<ElementType> UsedBy(BimDocument document, DeckType deck) =>
        document.ElementTypes.Where(type => type switch
        {
            SlabType slab => slab.Structure.Layers.Any(layer => layer.DeckTypeId == deck.Id),
            WallType wall => wall.Structure.Layers.Any(layer => layer.DeckTypeId == deck.Id),
            _ => false
        }).ToList();

    /// <summary>The span direction a new floor is drawn with: the one given, else across its short way where its type has a deck, hollowcore units or CLT panels, else none.</summary>
    public static double? SpanFor(BimDocument document, Guid typeId, IReadOnlyList<Point2D> outline, double? given) =>
        given ?? (outline.Count >= 3 && document.FindType<SlabType>(typeId) is FloorType type
                  && (In(document, type.Structure) is not null || Hollowcores.In(document, type.Structure) is not null || Clts.In(document, type.Structure) is not null) ? ShortWay(outline) : null);

    /// <summary>
    /// Where a deck's ribs are under a floor: the first half a spacing in from its edge, the way across, then one each spacing on - each rib the
    /// stretches along it the floor covers, its whole width inside the floor, less the holes in it.
    /// </summary>
    public static IReadOnlyList<DeckRib> Ribs(Slab floor, DeckType deck, IReadOnlyList<IReadOnlyList<Point2D>>? pieces = null)
    {
        var (along, across) = Ways(floor);
        var loops = pieces ?? new[] { floor.Boundary };
        var holes = pieces is null ? floor.Holes : Array.Empty<IReadOnlyList<Point2D>>();
        var all = loops.Concat(holes).Where(loop => loop.Count >= 3).ToList();
        if (all.Count == 0) return Array.Empty<DeckRib>();
        var (low, high) = (all.SelectMany(loop => loop).Min(p => V(p, across)), all.SelectMany(loop => loop).Max(p => V(p, across)));
        var half = Math.Max(deck.RibTop, deck.RibBottom) / 2;
        var ribs = new List<DeckRib>();
        for (var v = low + deck.Pitch / 2; v + half <= high + 1e-6; v += deck.Pitch)
        {
            var stretches = Inside(all, along, across, v);
            foreach (var edge in new[] { v - half, v + half })
                stretches = Overlap(stretches, Inside(all, along, across, edge));
            stretches = stretches.Where(each => each.To - each.From >= 1).ToList();
            if (stretches.Count > 0) ribs.Add(new DeckRib(v, stretches));
        }

        return ribs;
    }

    internal static double V(Point2D p, Vector2D across) => p.X * across.X + p.Y * across.Y;

    /// <summary>Where a line along the ribs, so far across, is inside the floor: the stretches between its crossings of all the loops, even-odd.</summary>
    internal static List<(double From, double To)> Inside(IReadOnlyList<IReadOnlyList<Point2D>> loops, Vector2D along, Vector2D across, double v)
    {
        var crossings = new List<double>();
        foreach (var loop in loops)
            for (var i = 0; i < loop.Count; i++)
            {
                var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
                var (va, vb) = (V(a, across) - v, V(b, across) - v);
                if (va > 0 == vb > 0) continue;
                var t = va / (va - vb);
                var at = a + (b - a) * t;
                crossings.Add(at.X * along.X + at.Y * along.Y);
            }

        crossings.Sort();
        var stretches = new List<(double, double)>();
        for (var i = 0; i + 1 < crossings.Count; i += 2) stretches.Add((crossings[i], crossings[i + 1]));
        return stretches;
    }

    internal static List<(double From, double To)> Overlap(IReadOnlyList<(double From, double To)> a, IReadOnlyList<(double From, double To)> b)
    {
        var both = new List<(double, double)>();
        foreach (var x in a)
        foreach (var y in b)
            if (Math.Min(x.To, y.To) - Math.Max(x.From, y.From) > 0)
                both.Add((Math.Max(x.From, y.From), Math.Min(x.To, y.To)));
        return both;
    }

    /// <summary>The concrete in a rib, across it and down from the deck's top, mm: its top between the crests, its bottom on the trough; drawn in by an inset.</summary>
    public static IReadOnlyList<(double Across, double Down)> RibSection(DeckType deck, double inset = 0) => new[]
    {
        (-deck.RibTop / 2 + inset, 0.0), (deck.RibTop / 2 - inset, 0.0), (deck.RibBottom / 2 - inset, -deck.Depth + inset), (-deck.RibBottom / 2 + inset, -deck.Depth + inset)
    };

    /// <summary>The sheet over one rib spacing, round a rib's middle, across and down from the deck's top, mm: half a crest, a web, the trough, a web, half a crest.</summary>
    public static IReadOnlyList<(double Across, double Down)> SheetLine(DeckType deck) => new[]
    {
        (-deck.Pitch / 2, 0.0), (-deck.RibTop / 2, 0.0), (-deck.RibBottom / 2, -deck.Depth), (deck.RibBottom / 2, -deck.Depth), (deck.RibTop / 2, 0.0), (deck.Pitch / 2, 0.0)
    };

    /// <summary>The sheet over one rib spacing as a thin band: its line, and back along it its thickness lower - drawn at least so thick to be seen.</summary>
    public static IReadOnlyList<(double Across, double Down)> SheetBand(DeckType deck, double least = 0)
    {
        var line = SheetLine(deck);
        var t = Math.Max(deck.Thickness, least);
        return line.Concat(line.Reverse().Select(point => (point.Across, point.Down - t))).ToList();
    }

    /// <summary>
    /// The library's composite floors, their concrete over a deck bound to it: 130 mm on the 60 mm trapezoidal deck, 150 on the 80, 130 on the
    /// 51 mm re-entrant one; 5 1/2 in on the 2 in deck and 6 1/4 in on the 3 in in a US project's sizes.
    /// </summary>
    public static IReadOnlyList<FloorType> FloorLibrary(IReadOnlyList<DeckType> decks, Guid concrete, Guid steel)
    {
        FloorType Floor(string name, string mark, string deck, double topping, string fire)
        {
            var chosen = decks.First(each => each.Name == deck);
            var layer = new MaterialLayer(LayerFunction.Structure, steel, chosen.Depth) { DeckTypeId = chosen.Id, DeckUsage = DeckUsage.BoundLayerAbove };
            return new FloorType(name, new CompoundStructure(new MaterialLayer(LayerFunction.Structure, concrete, topping), layer))
            {
                TypeMark = mark, AssemblyCode = "B1010", Function = SlabFunction.Structural, FireRating = fire, CoarseScaleFillColour = ColourRgb.FromHex("8E8E8E"),
                Description = $"Concrete cast on {chosen.Name}, its ribs filled - a composite slab"
            };
        }

        const double inch = 25.4;
        return new[]
        {
            Floor("Floor - Composite Slab 130mm on 60mm Trapezoidal Deck", "CF1", "Trapezoidal Deck 60 x 0.9", 70, "60 min"),
            Floor("Floor - Composite Slab 150mm on 80mm Trapezoidal Deck", "CF2", "Trapezoidal Deck 80 x 1.0", 70, "60 min"),
            Floor("Floor - Composite Slab 130mm on 51mm Re-entrant Deck", "CF3", "Re-entrant Deck 51 x 0.9", 79, "60 min"),
            Floor("Floor - Composite Slab 5 1/2 in on 2 in Deck", "CF4", "Composite Deck 2 in, 20 ga", 3.5 * inch, "1 hr"),
            Floor("Floor - Composite Slab 6 1/4 in on 3 in Deck", "CF5", "Composite Deck 3 in, 20 ga", 3.25 * inch, "1 hr")
        };
    }

    /// <summary>
    /// The decks and composite floors a project is given - new, or saved before it had them: galvanised steel and concrete cast in situ as the
    /// project has them, or added.
    /// </summary>
    public static void AddLibrary(BimDocument document)
    {
        var steel = document.Materials.FirstOrDefault(material => material.Name == "Steel, Galvanised");
        if (steel is null)
        {
            steel = new Material("Steel, Galvanised")
            {
                Density = 7850, ThermalConductivity = 50, SurfaceColour = ColourRgb.FromHex("A9AFB4"), CutColour = ColourRgb.FromHex("858B90"), CostPerCubicMetre = 11000m
            };
            document.AddMaterial(steel);
        }

        var concrete = document.Materials.FirstOrDefault(material => material.Name == "Concrete, Cast In Situ");
        if (concrete is null)
        {
            concrete = new Material("Concrete, Cast In Situ")
            {
                Density = 2400, ThermalConductivity = 2.3, SurfaceColour = ColourRgb.FromHex("9E9E9E"), CutColour = ColourRgb.FromHex("8A8A8A"), CostPerCubicMetre = 120m
            };
            document.AddMaterial(concrete);
        }

        var decks = DeckType.Library(steel.Id);
        foreach (var deck in decks) document.AddType(deck);
        foreach (var floor in FloorLibrary(decks, concrete.Id, steel.Id))
            if (document.ElementTypes.All(type => type.Name != floor.Name))
                document.AddType(floor);
    }
}
