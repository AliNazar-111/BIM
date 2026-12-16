using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// How a truss's webs are laid out (round 237). Parallel chords: Pratt - verticals, the diagonals sloping down to the middle, in tension under
/// a load from above; Howe - verticals, the diagonals sloping up to the middle, in compression; Warren - diagonals each way in turn, posts at
/// its ends. Pitched, its top chord rising to the middle from its heels: Pratt and Howe the same, and Fink - the W of a trussed rafter.
/// </summary>
public enum TrussLayout
{
    Pratt,
    Howe,
    Warren,
    PitchedPratt,
    PitchedHowe,
    Fink
}

/// <summary>Which chord a truss bears on at its ends - Revit's Bearing Chord: its bottom, standing on what holds it, or its top, hung from it.</summary>
public enum TrussBearing
{
    Bottom,
    Top
}

/// <summary>Where a chord is held sideways, out of the truss's plane: at each panel point - by the purlins, joists or ties fixed there - or at its ends only.</summary>
public enum TrussRestraint
{
    PanelPoints,
    Ends
}

/// <summary>What a bar of a truss is: its top chord, its bottom chord, or a web between them.</summary>
public enum TrussRole
{
    TopChord,
    BottomChord,
    Web
}

/// <summary>A bar of a truss in its own plane: from so far along its span, mm, and so high over its bottom chord's line, to so far and so high.</summary>
public readonly record struct TrussBar(TrussRole Role, double S0, double H0, double S1, double H1);

/// <summary>A bar of a truss in the building: what it is, its two ends - on the lines of the chords it joins - and its section.</summary>
public sealed record TrussMember(TrussRole Role, Point3D From, Point3D To, BeamType Type);

/// <summary>
/// A truss type (round 237): its layout, how many panels its span is cut into, how deep it is between its chords' lines - or, pitched, the
/// pitch of its top chord - and the beam types its top chord, bottom chord and webs are of.
/// </summary>
public sealed class TrussType : ElementType
{
    public TrussType(string name) : base(name)
    {
    }

    public override BuiltInCategory Category => BuiltInCategory.StructuralTrusses;

    public TrussLayout Layout { get; set; } = TrussLayout.Pratt;

    /// <summary>How many panels its span is cut into, each as wide; a Fink's is its own, its bottom chord in thirds.</summary>
    public int Panels { get; set; } = 6;

    /// <summary>A truss with parallel chords: how far apart their lines are, mm - the depth its chords work at.</summary>
    public double Height { get; set; } = 1500;

    /// <summary>A pitched one: the pitch of its top chord, degrees.</summary>
    public double Pitch { get; set; } = 22.5;

    public Guid TopChordTypeId { get; set; }

    public Guid BottomChordTypeId { get; set; }

    public Guid WebTypeId { get; set; }

    /// <summary>Whether its top chord rises from its heels to its middle.</summary>
    public bool IsPitched => Layout is TrussLayout.PitchedPratt or TrussLayout.PitchedHowe or TrussLayout.Fink;

    public TrussType Duplicate(string name) => WithCommonOf(new TrussType(name)
    {
        Layout = Layout, Panels = Panels, Height = Height, Pitch = Pitch, TopChordTypeId = TopChordTypeId, BottomChordTypeId = BottomChordTypeId, WebTypeId = WebTypeId
    });

    public override IEnumerable<ParameterValue> GetTypeParameters(BimDocument? document = null)
    {
        yield return ParameterValue.BindChoice(TrussTypeParameters.Layout,
            () => EnumText.Humanise(Layout),
            v => { if (EnumText.TryParse<TrussLayout>(v, out var layout)) Layout = layout; },
            EnumText.Choices<TrussLayout>());
        if (Layout != TrussLayout.Fink)
            yield return ParameterValue.BindValidated<int>(TrussTypeParameters.Panels, () => Panels, v =>
            {
                if (v < 2 || v > 40) return false;
                Panels = v;
                return true;
            });
        if (IsPitched)
            yield return ParameterValue.BindValidated<double>(TrussTypeParameters.Pitch, () => Pitch, v =>
            {
                if (!double.IsFinite(v) || v < 5 || v > 60) return false;
                Pitch = v;
                return true;
            });
        else
            yield return ParameterValue.BindValidated<double>(TrussTypeParameters.Height, () => Height, v =>
            {
                if (!double.IsFinite(v) || v < 200 || v > 10000) return false;
                Height = v;
                return true;
            });

        if (document is not null)
        {
            var names = document.TypesOf<BeamType>().Select(type => type.Name).ToArray();
            ParameterValue Member(ParameterDefinition definition, TrussRole role, Action<Guid> set) => ParameterValue.BindChoice(definition,
                () => Trusses.MemberType(document, this, role).Name,
                v => { if (document.TypesOf<BeamType>().FirstOrDefault(type => type.Name == v) is { } chosen) set(chosen.Id); },
                names);
            yield return Member(TrussTypeParameters.TopChord, TrussRole.TopChord, id => TopChordTypeId = id);
            yield return Member(TrussTypeParameters.BottomChord, TrussRole.BottomChord, id => BottomChordTypeId = id);
            yield return Member(TrussTypeParameters.Web, TrussRole.Web, id => WebTypeId = id);
        }

        foreach (var parameter in GetCommonTypeParameters()) yield return parameter;
    }

    /// <summary>
    /// The trusses a project starts with, their members of the project's beam types by name: steel trusses of hollow sections - Pratt, Howe and
    /// Warren with parallel chords, Pratt and Howe pitched at 15° - and a timber Fink trussed rafter at 35°.
    /// </summary>
    public static IReadOnlyList<TrussType> Library(IEnumerable<BeamType> beams)
    {
        var all = beams.ToList();
        Guid Of(string name) => all.FirstOrDefault(type => type.Name == name)?.Id ?? Guid.Empty;
        TrussType Steel(string name, TrussLayout layout, int panels, double height, double pitch, string chords, string webs, string mark) => new(name)
        {
            Layout = layout, Panels = panels, Height = height, Pitch = pitch, TopChordTypeId = Of(chords), BottomChordTypeId = Of(chords), WebTypeId = Of(webs), TypeMark = mark
        };

        return new[]
        {
            Steel("Pratt Truss - Steel 1500", TrussLayout.Pratt, 6, 1500, 22.5, "SHS 150x150x8.0", "CHS 88.9x5.0", "TR1"),
            Steel("Howe Truss - Steel 1500", TrussLayout.Howe, 6, 1500, 22.5, "SHS 150x150x8.0", "CHS 114.3x6.3", "TR2"),
            Steel("Warren Truss - Steel 1200", TrussLayout.Warren, 8, 1200, 22.5, "SHS 100x100x6.3", "CHS 88.9x5.0", "TR3"),
            Steel("Pitched Pratt Truss - Steel 15°", TrussLayout.PitchedPratt, 6, 1500, 15, "SHS 100x100x6.3", "CHS 88.9x5.0", "TR4"),
            Steel("Pitched Howe Truss - Steel 15°", TrussLayout.PitchedHowe, 6, 1500, 15, "SHS 100x100x6.3", "CHS 88.9x5.0", "TR5"),
            Steel("Fink Trussed Rafter - Timber 35°", TrussLayout.Fink, 3, 1500, 35, "Timber C24 47x150 Joist", "Timber C24 47x150 Joist", "TR6")
        };
    }
}

public static class TrussTypeParameters
{
    public static readonly ParameterDefinition Layout = new("Truss Layout", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Panels = new("Panels", ParameterDataType.Integer, ParameterBinding.Type, ParameterGroup.Construction);
    public static readonly ParameterDefinition Height = new("Truss Height", ParameterDataType.Length, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Pitch = new("Pitch", ParameterDataType.Angle, ParameterBinding.Type, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition TopChord = new("Top Chord Type", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition BottomChord = new("Bottom Chord Type", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
    public static readonly ParameterDefinition Web = new("Web Type", ParameterDataType.Text, ParameterBinding.Type, ParameterGroup.Structural);
}

/// <summary>
/// A truss (round 237): drawn on plan from where it bears at one end to where it bears at the other, on its level - its bearing chord's
/// underside there, raised by its offset, or hung from it by its top chord's top - its members laid out by its type in the upright plane
/// over that line. In the analytical model each chord is a member running on through the panel points, each web a member pinned at its
/// ends, the truss's ends on what is under them.
/// </summary>
public sealed class Truss : Element
{
    public override BuiltInCategory Category => BuiltInCategory.StructuralTrusses;

    public Point2D Start { get; set; }

    public Point2D End { get; set; }

    /// <summary>How far over its level its bearing chord's underside is - or, hung, its top chord's top - mm.</summary>
    public double Offset { get; set; }

    public TrussBearing Bearing { get; set; } = TrussBearing.Bottom;

    /// <summary>Where its top chord is held sideways: at its panel points, by the purlins or joists on it, unless set otherwise.</summary>
    public TrussRestraint TopChordHeld { get; set; } = TrussRestraint.PanelPoints;

    /// <summary>Where its bottom chord is: at its ends only, unless ties are set at its panel points.</summary>
    public TrussRestraint BottomChordHeld { get; set; } = TrussRestraint.Ends;

    /// <summary>Its span on plan, mm.</summary>
    public double Length => Start.DistanceTo(End);

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        var type = Trusses.TypeOf(document, this);
        yield return ParameterValue.BindChoice(TrussParameters.ReferenceLevel,
            () => document.FindLevel(LevelId)?.Name ?? "<none>",
            v => { if (document.Levels.FirstOrDefault(level => level.Name == v) is { } level) LevelId = level.Id; },
            document.Levels.Select(level => level.Name).ToArray());
        yield return ParameterValue.BindValidated<double>(TrussParameters.Offset, () => Offset, v =>
        {
            if (!double.IsFinite(v) || Math.Abs(v) > 20000) return false;
            Offset = v;
            return true;
        });
        if (type.IsPitched)
            yield return ParameterValue.ReadOnly(TrussParameters.Bearing, () => EnumText.Humanise(TrussBearing.Bottom));
        else
            yield return ParameterValue.BindChoice(TrussParameters.Bearing,
                () => EnumText.Humanise(Bearing),
                v => { if (EnumText.TryParse<TrussBearing>(v, out var bearing)) Bearing = bearing; },
                EnumText.Choices<TrussBearing>());
        yield return ParameterValue.BindChoice(TrussParameters.TopChordHeld,
            () => EnumText.Humanise(TopChordHeld),
            v => { if (EnumText.TryParse<TrussRestraint>(v, out var held)) TopChordHeld = held; },
            EnumText.Choices<TrussRestraint>());
        yield return ParameterValue.BindChoice(TrussParameters.BottomChordHeld,
            () => EnumText.Humanise(BottomChordHeld),
            v => { if (EnumText.TryParse<TrussRestraint>(v, out var held)) BottomChordHeld = held; },
            EnumText.Choices<TrussRestraint>());
        yield return ParameterValue.ReadOnly(TrussParameters.Span, () => Length);
        yield return ParameterValue.ReadOnly(TrussParameters.Height, () => Math.Round(Trusses.OverallHeight(document, this)));
        yield return ParameterValue.ReadOnly(TrussParameters.PanelWidth, () => Math.Round(Length / Trusses.PanelsOf(type)));
        yield return ParameterValue.ReadOnly(TrussParameters.Members, () => Trusses.Layout(document, this).Count);
        yield return ParameterValue.ReadOnly(TrussParameters.Mass, () => Math.Round(Trusses.Mass(document, this), 1));
        yield return AnalyticalParameters.Said(document, this);
        foreach (var parameter in GetCommonParameters(document)) yield return parameter;
    }
}

public static class TrussParameters
{
    public static readonly ParameterDefinition ReferenceLevel = new("Reference Level", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Offset = new("Offset From Level", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Constraints);
    public static readonly ParameterDefinition Bearing = new("Bearing Chord", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition TopChordHeld = new("Top Chord Held Sideways At", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition BottomChordHeld = new("Bottom Chord Held Sideways At", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Structural);
    public static readonly ParameterDefinition Span = new("Span", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Height = new("Overall Height", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition PanelWidth = new("Panel Width", ParameterDataType.Length, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Members = new("Members", ParameterDataType.Integer, ParameterBinding.Instance, ParameterGroup.Dimensions);
    public static readonly ParameterDefinition Mass = new("Mass", ParameterDataType.Number, ParameterBinding.Instance, ParameterGroup.Dimensions);
}

/// <summary>Trusses (round 237): their layouts, their members where they are, their body in 3D, and what they weigh.</summary>
public static class Trusses
{
    private static readonly TrussType Fallback = new("Pratt Truss");

    private static readonly BeamType FallbackChord = BeamType.Library().First(type => type.Name == "SHS 100x100x6.3");

    private static readonly BeamType FallbackWeb = BeamType.Library().First(type => type.Name == "CHS 88.9x5.0");

    public static TrussType TypeOf(BimDocument document, Truss truss) => document.FindType<TrussType>(truss.TypeId) ?? Fallback;

    /// <summary>The beam type a chord or the webs of a truss type are of: the one it names, else the project's first square hollow section for a chord and round one for a web.</summary>
    public static BeamType MemberType(BimDocument document, TrussType type, TrussRole role)
    {
        var id = role switch
        {
            TrussRole.TopChord => type.TopChordTypeId,
            TrussRole.BottomChord => type.BottomChordTypeId,
            _ => type.WebTypeId
        };
        if (document.FindType<BeamType>(id) is { } named) return named;
        var section = role == TrussRole.Web ? BeamSection.HollowRound : BeamSection.HollowRectangular;
        return document.TypesOf<BeamType>().FirstOrDefault(each => each.Section == section) ?? (role == TrussRole.Web ? FallbackWeb : FallbackChord);
    }

    /// <summary>How many panels a type's span is cut into: a Fink's bottom chord in thirds; a Warren's, or a pitched truss's, an even number, the two halves alike.</summary>
    public static int PanelsOf(TrussType type) => type.Layout switch
    {
        TrussLayout.Fink => 3,
        TrussLayout.Warren or TrussLayout.PitchedPratt or TrussLayout.PitchedHowe => Math.Max(2, type.Panels + type.Panels % 2),
        _ => Math.Max(2, type.Panels)
    };

    /// <summary>How far its top chord's line rises over its bottom chord's, mm, at its middle: a pitched one's by its pitch over half its span.</summary>
    public static double Rise(TrussType type, double span) => type.IsPitched ? span / 2 * Math.Tan(type.Pitch * Math.PI / 180) : type.Height;

    /// <summary>Whether a truss hangs from its top chord: one with parallel chords, set to; a pitched one always bears on its heels.</summary>
    public static bool Hung(TrussType type, Truss truss) => truss.Bearing == TrussBearing.Top && !type.IsPitched;

    /// <summary>The height its bearing chord bears at: its level, and its offset over it, mm.</summary>
    public static double Elevation(BimDocument document, Truss truss) => (document.FindLevel(truss.LevelId)?.Elevation ?? 0) + truss.Offset;

    /// <summary>
    /// A layout's bars in the truss's own plane, along its span from its start and up from its bottom chord's line: the chords - a pitched
    /// top chord in two, from each heel to the apex - and the webs. Pratt and Howe have a vertical at each panel point, a pitched one's
    /// between its heels; each panel a diagonal, a Pratt's sloping down to the middle and a Howe's up to it, none in a pitched one's panels
    /// at its heels. A Warren's diagonals go each way in turn, posts at its ends. A Fink's webs run up from its bottom chord's third points,
    /// one to its apex and one to the middle of the slope beside it.
    /// </summary>
    public static IReadOnlyList<TrussBar> Layout(TrussLayout layout, int panels, double span, double rise)
    {
        var bars = new List<TrussBar>();
        var pitched = layout is TrussLayout.PitchedPratt or TrussLayout.PitchedHowe or TrussLayout.Fink;
        double Top(double s) => pitched ? rise * (1 - Math.Abs(2 * s / span - 1)) : rise;
        void Bar(TrussRole role, double s0, double h0, double s1, double h1) => bars.Add(new TrussBar(role, s0, h0, s1, h1));

        Bar(TrussRole.BottomChord, 0, 0, span, 0);
        if (pitched)
        {
            Bar(TrussRole.TopChord, 0, 0, span / 2, rise);
            Bar(TrussRole.TopChord, span / 2, rise, span, 0);
        }
        else Bar(TrussRole.TopChord, 0, rise, span, rise);

        var n = layout == TrussLayout.Fink ? 3 : panels;
        var p = span / n;
        switch (layout)
        {
            case TrussLayout.Fink:
            {
                var (third, quarter) = (span / 3, span / 4);
                Bar(TrussRole.Web, third, 0, quarter, Top(quarter));
                Bar(TrussRole.Web, third, 0, span / 2, rise);
                Bar(TrussRole.Web, 2 * third, 0, span / 2, rise);
                Bar(TrussRole.Web, 2 * third, 0, 3 * quarter, Top(3 * quarter));
                break;
            }
            case TrussLayout.Warren:
                Bar(TrussRole.Web, 0, 0, 0, rise);
                for (var i = 0; i < n; i++)
                {
                    if (i % 2 == 0) Bar(TrussRole.Web, i * p, 0, (i + 1) * p, rise);
                    else Bar(TrussRole.Web, i * p, rise, (i + 1) * p, 0);
                }

                Bar(TrussRole.Web, span, 0, span, rise);
                break;
            default:
            {
                var pratt = layout is TrussLayout.Pratt or TrussLayout.PitchedPratt;
                for (var i = pitched ? 1 : 0; i <= (pitched ? n - 1 : n); i++) Bar(TrussRole.Web, i * p, 0, i * p, Top(i * p));
                for (var i = 0; i < n; i++)
                {
                    if (pitched && (i == 0 || i == n - 1)) continue;
                    var (s0, s1) = (i * p, (i + 1) * p);
                    var left = (i + 0.5) * p <= span / 2 + 1e-6;
                    if (left == pratt) Bar(TrussRole.Web, s0, Top(s0), s1, 0);
                    else Bar(TrussRole.Web, s0, 0, s1, Top(s1));
                }

                break;
            }
        }

        return bars;
    }

    /// <summary>A truss's bars, laid out on its span as drawn.</summary>
    public static IReadOnlyList<TrussBar> Layout(BimDocument document, Truss truss)
    {
        var type = TypeOf(document, truss);
        return Layout(type.Layout, PanelsOf(type), truss.Length, Rise(type, truss.Length));
    }

    /// <summary>
    /// Its members in the building on the lines of its chords, its bearing chord's line from one point to another - the analytical model's
    /// ends of it, on what holds it - the rest up from it, or for a truss hung from its top chord, down.
    /// </summary>
    public static IReadOnlyList<TrussMember> Members(BimDocument document, Truss truss, Point3D from, Point3D to)
    {
        var type = TypeOf(document, truss);
        var span = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
        if (span < 100) return Array.Empty<TrussMember>();
        var rise = Rise(type, span);
        var hung = Hung(type, truss);
        return Layout(type.Layout, PanelsOf(type), span, rise)
            .Select(bar => new TrussMember(bar.Role, Place(from, to, span, rise, hung, bar.S0, bar.H0), Place(from, to, span, rise, hung, bar.S1, bar.H1), MemberType(document, type, bar.Role))).ToList();
    }

    /// <summary>A point of a truss's plane in the building: so far along its bearing chord's line from one end to the other, so high over its bottom chord's.</summary>
    private static Point3D Place(Point3D from, Point3D to, double span, double rise, bool hung, double s, double h)
    {
        var t = s / span;
        return new Point3D(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t, from.Z + (to.Z - from.Z) * t + (hung ? h - rise : h));
    }

    /// <summary>
    /// Its members as built, on their centre lines: its bearing chord's underside on its level and offset - or, hung, its top chord's top - the rest
    /// on the lines the layout puts them on; each web cut back to the faces of the chords it meets, half the chord's depth over the sine of the
    /// angle between them.
    /// </summary>
    public static IReadOnlyList<TrussMember> Built(BimDocument document, Truss truss)
    {
        var type = TypeOf(document, truss);
        var span = truss.Length;
        if (span < 100) return Array.Empty<TrussMember>();
        var (top, bottom) = (MemberType(document, type, TrussRole.TopChord), MemberType(document, type, TrussRole.BottomChord));
        var hung = Hung(type, truss);
        var line = Elevation(document, truss) + (hung ? -top.Depth / 2 : bottom.Depth / 2);
        var (from, to) = (Point3D.On(truss.Start, line), Point3D.On(truss.End, line));
        var rise = Rise(type, span);
        var pitch = type.IsPitched ? Math.Atan2(rise, span / 2) : 0;
        var members = new List<TrussMember>();
        foreach (var bar in Layout(type.Layout, PanelsOf(type), span, rise))
        {
            var (s0, h0, s1, h1) = (bar.S0, bar.H0, bar.S1, bar.H1);
            if (bar.Role == TrussRole.Web)
            {
                var length = Math.Sqrt((s1 - s0) * (s1 - s0) + (h1 - h0) * (h1 - h0));
                if (length < 1) continue;
                var (ws, wh) = ((s1 - s0) / length, (h1 - h0) / length);
                var angle = Math.Atan2(wh, ws);
                double Inside(double s, double h)
                {
                    var onBottom = Math.Abs(h) < 1;
                    var chordAngle = onBottom || !type.IsPitched ? 0 : s <= span / 2 ? pitch : -pitch;
                    var sine = Math.Abs(Math.Sin(angle - chordAngle));
                    return Math.Min(0.4 * length, (onBottom ? bottom : top).Depth / 2 / Math.Max(sine, 0.25));
                }

                var (cut0, cut1) = (Inside(s0, h0), Inside(s1, h1));
                (s0, h0, s1, h1) = (s0 + ws * cut0, h0 + wh * cut0, s1 - ws * cut1, h1 - wh * cut1);
            }

            members.Add(new TrussMember(bar.Role, Place(from, to, span, rise, hung, s0, h0), Place(from, to, span, rise, hung, s1, h1), MemberType(document, type, bar.Role)));
        }

        return members;
    }

    /// <summary>How tall it stands overall, mm: from its bottom chord's underside to the top of its top chord.</summary>
    public static double OverallHeight(BimDocument document, Truss truss)
    {
        var type = TypeOf(document, truss);
        var (top, bottom) = (MemberType(document, type, TrussRole.TopChord), MemberType(document, type, TrussRole.BottomChord));
        var rise = Rise(type, truss.Length);
        var slope = type.IsPitched ? Math.Atan2(rise, truss.Length / 2) : 0;
        return rise + bottom.Depth / 2 + top.Depth / 2 / Math.Cos(slope);
    }

    /// <summary>What it weighs, kg: each member as built at its type's weight a metre.</summary>
    public static double Mass(BimDocument document, Truss truss) =>
        Built(document, truss).Sum(member => member.Type.MassPerMetre * AnalyticalModel.Distance(member.From, member.To) / 1000);

    /// <summary>Where its panel points are along its span on plan, mm from its start: where its webs meet its chords.</summary>
    public static IReadOnlyList<double> PanelPoints(BimDocument document, Truss truss) =>
        Layout(document, truss).Where(bar => bar.Role == TrussRole.Web).SelectMany(bar => new[] { bar.S0, bar.S1 })
            .Select(s => Math.Round(s, 1)).Distinct().OrderBy(s => s).ToList();

    /// <summary>The band it covers on plan: its widest chord's width along its line.</summary>
    public static IReadOnlyList<Point2D> Footprint(BimDocument document, Truss truss)
    {
        var type = TypeOf(document, truss);
        var half = Math.Max(MemberType(document, type, TrussRole.TopChord).Width, MemberType(document, type, TrussRole.BottomChord).Width) / 2;
        var across = (truss.End - truss.Start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft() * half;
        return new[] { truss.Start - across, truss.End - across, truss.End + across, truss.Start + across };
    }

    /// <summary>It in 3D: each member as built, its section carried along it square to it, in its top chord's material.</summary>
    public static Mesh3D? Mesh(BimDocument document, Truss truss)
    {
        if (truss.Length < 100) return null;
        var mesh = Blank(document, truss, TypeOf(document, truss), TrussRole.TopChord);
        var across = Across(truss);
        foreach (var member in Built(document, truss)) Beams.Swept(mesh, member.Type, member.From, member.To, across);
        return mesh.IsEmpty ? null : mesh;
    }

    /// <summary>Each member on its own in 3D, with what it is - as a section sees each beyond the cut, and as IFC has it, part of the truss.</summary>
    public static IReadOnlyList<(TrussMember Member, Mesh3D Mesh)> MemberMeshes(BimDocument document, Truss truss)
    {
        var type = TypeOf(document, truss);
        var across = Across(truss);
        var meshes = new List<(TrussMember, Mesh3D)>();
        foreach (var member in Built(document, truss))
        {
            var mesh = Blank(document, truss, type, member.Role);
            Beams.Swept(mesh, member.Type, member.From, member.To, across);
            if (!mesh.IsEmpty) meshes.Add((member, mesh));
        }

        return meshes;
    }

    private static Vector2D Across(Truss truss) => (truss.End - truss.Start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();

    private static Mesh3D Blank(BimDocument document, Truss truss, TrussType type, TrussRole role)
    {
        var made = MemberType(document, type, role);
        var material = document.FindMaterial(made.MaterialId);
        return new Mesh3D(truss.Id, truss.LevelId, MeshKind.Beam, material?.SurfaceColour ?? BeamType.Colour(made.Material), material?.Name ?? EnumText.Humanise(made.Material));
    }
}
