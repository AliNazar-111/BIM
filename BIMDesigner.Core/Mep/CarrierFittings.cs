using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Mep;

/// <summary>What joins cable trays, conduits or busways where their ends meet, and what is put on them (round 245).</summary>
public enum CarrierFittingKind
{
    /// <summary>Two runs meeting at an angle.</summary>
    Bend,

    /// <summary>Three runs meeting.</summary>
    Tee,

    /// <summary>Four runs meeting.</summary>
    Cross,

    /// <summary>Five or more.</summary>
    Junction,

    /// <summary>Two runs straight on from each other, of different sizes; a busway's with the protection its smaller one needs.</summary>
    Reducer,

    /// <summary>A conduit's box: for its cables to be drawn in at, or where three or more conduits meet or the size changes.</summary>
    Box,

    /// <summary>A busway's tap-off unit, with the fuses or breaker of the board it feeds.</summary>
    TapOff,

    /// <summary>A busway's feed unit, at the end it is fed at.</summary>
    EndFeed
}

/// <summary>
/// A fitting of a cable tray, a conduit or a busway (round 245): found from how the runs meet rather than drawn, as a pipe's or a duct's is (<see cref="ServiceFitting"/>)
/// - the runs stop short where it takes them, it is worked out whenever it is asked for, and it is reckoned with the first of its runs, which is picked when it is
/// clicked.
/// </summary>
public sealed class CarrierFitting : Element
{
    /// <summary>Made only where runs are found to meet - never put in the project, nor copied: it comes with its runs.</summary>
    internal CarrierFitting()
    {
    }

    public override BuiltInCategory Category => Owner switch
    {
        Conduit => BuiltInCategory.ConduitFittings,
        Busway => BuiltInCategory.BuswayFittings,
        _ => BuiltInCategory.CableTrayFittings
    };

    public CarrierFittingKind Kind { get; init; }

    public required ElectricalRun Owner { get; init; }

    public bool OwnerAtStart { get; init; }

    /// <summary>Where its runs' lines meet: a conduit's centre, a tray's or a busway's underside.</summary>
    public Point3D At { get; init; }

    public IReadOnlyList<FittingLeg> Legs { get; init; } = Array.Empty<FittingLeg>();

    /// <summary>A bend's change of direction, degrees; 0 where it has none.</summary>
    public double Angle { get; init; }

    /// <summary>A bend's radius on its runs' line, mm; 0 for one mitred.</summary>
    public double Radius { get; init; }

    /// <summary>From port to port along its line - a junction's longest way through - mm; a unit's own length.</summary>
    public double Length { get; init; }

    /// <summary>What it is: "90° bend", "90° inside riser", "Draw-in box", "Tap-off unit".</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Its size by its ends': "300 x 50", "32 x 25"; a tap-off unit's rating.</summary>
    public string SizeName { get; init; } = string.Empty;

    /// <summary>The board a tap-off unit feeds.</summary>
    public Component? Board { get; init; }

    /// <summary>A box's side and its depth, mm.</summary>
    internal (double Side, double Depth) Box { get; init; }

    public override IEnumerable<ParameterValue> GetInstanceParameters(BimDocument document)
    {
        yield return ParameterValue.ReadOnly(FittingParameters.Fitting, () => Name);
        yield return ParameterValue.ReadOnly(PipeParameters.Size, () => SizeName);
        yield return ParameterValue.ReadOnly(PipeParameters.Level, () => document.FindLevel(LevelId)?.Name ?? "<none>");
        yield return ParameterValue.ReadOnly(FittingParameters.Angle, () => Math.Round(Angle, 1));
        yield return ParameterValue.ReadOnly(FittingParameters.Radius, () => Math.Round(Radius, 1));
        yield return ParameterValue.ReadOnly(PipeParameters.Length, () => Math.Round(Length, 1));
        yield return ParameterValue.ReadOnly(CarrierFittingParameters.Feeds, () => Busways.NameOf(document, Board) ?? string.Empty);
    }
}

/// <summary>
/// The fittings of cable trays, conduits and busways (round 245), worked out from where the runs' ends meet - within 10 mm - as pipes' and ducts' are.
/// <para>
/// Conduits: two at an angle are one bend, set at the least radius its size is bent at (<see cref="ConduitSizes"/>); a box where one is asked for at an end, where three
/// or more meet, or where the size changes. None where they end at a fitting's cable connection, which is their box.
/// </para>
/// <para>
/// Cable trays and trunking: a bend along the storey, or a riser's inside or outside one; a tee, a cross, a junction of more; a reducer between two sizes. A tray's or a
/// basket's are made at an inside radius of 50 mm, a ladder's at 300, the US's at 12 in; trunking's are mitred. Busways: elbows mitred, tees and crosses, a reducer with
/// the protection the smaller needs; a tap-off unit for each board fed, and a feed unit at the end the busway is fed at.
/// </para>
/// <para>
/// A bend's radius and a box's size are the model's where a rule does not set them - a UK conduit box 65 mm round up to 25 mm conduit, as terminal boxes are, four
/// times the conduit above; a US one 4 in square up to 1 in conduit and eight times the trade size above, as NEC 314.28(A)(1) has a straight pull - and so are a
/// tap-off unit's and a feed unit's 300 mm.
/// </para>
/// </summary>
public static class CarrierFittings
{
    /// <summary>The least change of direction made with a bend, degrees.</summary>
    public const double LeastTurn = 5;

    private const double Straight = 150, Spigot = 50, UnitLength = 300, UnitDepth = 150, UnitHeight = 200;

    /// <summary>Every fitting of the project's trays, conduits and busways, worked out once a drawing.</summary>
    public static IReadOnlyList<CarrierFitting> Of(BimDocument document) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("carrier fittings", document, null, null, () => Work(document)) : Work(document);

    private static IReadOnlyList<CarrierFitting> Work(BimDocument document)
    {
        using var cache = ModelCache.Begin(document);
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var fittings = new List<CarrierFitting>();
        foreach (var node in CarrierRuns.Meets<CableTray>(document))
            if (OfTrays(document, node, us) is { } fitting) fittings.Add(fitting);
        foreach (var node in CarrierRuns.Meets<Conduit>(document))
            if (OfConduits(document, node) is { } fitting) fittings.Add(fitting);
        foreach (var node in CarrierRuns.Meets<Busway>(document))
            if (OfBusways(document, node) is { } fitting) fittings.Add(fitting);
        foreach (var network in Busways.Of(document))
        {
            if (network.Source is not null)
            {
                var (run, atStart) = ((Busway)network.Fed.Run, network.Fed.AtStart);
                fittings.Add(new CarrierFitting
                {
                    Id = Own(run.Id, 0x62, Guid.Empty), Owner = run, OwnerAtStart = atStart, Kind = CarrierFittingKind.EndFeed, At = network.Fed.At, Length = UnitLength,
                    Name = "End feed unit", SizeName = run.Size(document).Name, TypeId = Guid.Empty, LevelId = run.LevelId, PhaseCreated = run.PhaseCreated,
                    PhaseDemolished = run.PhaseDemolished, Workset = run.Workset, DesignOptionId = run.DesignOptionId
                });
            }

            foreach (var tap in network.Taps)
                fittings.Add(new CarrierFitting
                {
                    Id = Own(tap.Run.Id, 0x63, tap.Board.Id), Owner = tap.Run, OwnerAtStart = true, Kind = CarrierFittingKind.TapOff, At = tap.At, Length = UnitLength, Board = tap.Board,
                    Name = "Tap-off unit", SizeName = $"{tap.Rating:0} A", TypeId = Guid.Empty, LevelId = tap.Run.LevelId, PhaseCreated = tap.Run.PhaseCreated,
                    PhaseDemolished = tap.Run.PhaseDemolished, Workset = tap.Run.Workset, DesignOptionId = tap.Run.DesignOptionId
                });
        }

        return fittings;
    }

    /// <summary>The fittings a run is on: those at its ends, and a busway's units.</summary>
    public static IReadOnlyList<CarrierFitting> At(BimDocument document, ElectricalRun run) =>
        Of(document).Where(fitting => fitting.Legs.Any(leg => leg.Run.Id == run.Id) || fitting.Legs.Count == 0 && fitting.Owner.Id == run.Id).ToList();

    /// <summary>How far each run stops short of its ends where fittings take them, mm, by the run.</summary>
    public static IReadOnlyDictionary<Guid, (double Start, double End)> Trims(IEnumerable<CarrierFitting> fittings)
    {
        var trims = new Dictionary<Guid, (double Start, double End)>();
        foreach (var leg in fittings.SelectMany(fitting => fitting.Legs))
        {
            var known = trims.GetValueOrDefault(leg.Run.Id);
            trims[leg.Run.Id] = leg.AtStart ? (leg.Trim, known.End) : (known.Start, leg.Trim);
        }

        return trims;
    }

    public static (double Start, double End) TrimOf(BimDocument document, ElectricalRun run) => Trims(At(document, run)).GetValueOrDefault(run.Id);

    /// <summary>A run's fittings as its Properties say them: "90° flat bend 300 x 50 at its start".</summary>
    public static string Describe(BimDocument document, ElectricalRun run)
    {
        var at = At(document, run);
        var ends = at.SelectMany(fitting => fitting.Legs.Where(leg => leg.Run.Id == run.Id).Select(leg => (leg.AtStart, Text: $"{Lower(fitting.Name)} {fitting.SizeName}")))
            .OrderBy(entry => entry.AtStart ? 0 : 1).Select(entry => $"{entry.Text} at its {(entry.AtStart ? "start" : "end")}").ToList();
        ends.AddRange(at.Where(fitting => fitting.Kind == CarrierFittingKind.EndFeed).Select(fitting => $"end feed unit at its {(fitting.OwnerAtStart ? "start" : "end")}"));
        ends.AddRange(at.Where(fitting => fitting.Kind == CarrierFittingKind.TapOff).Select(fitting => $"{fitting.SizeName} tap-off unit to {Busways.NameOf(document, fitting.Board)}"));
        return ends.Count == 0 ? "None" : string.Join("; ", ends);
    }

    private static string Lower(string text) => text.Length == 0 || char.IsDigit(text[0]) ? text : char.ToLowerInvariant(text[0]) + text[1..];

    private static Guid Own(Guid run, byte mark, Guid with)
    {
        var (bytes, other) = (run.ToByteArray(), with.ToByteArray());
        for (var i = 0; i < bytes.Length; i++) bytes[i] ^= other[i];
        bytes[15] ^= mark;
        bytes[14] ^= 0xF7;
        return new Guid(bytes);
    }

    // ---- shaping -------------------------------------------------------------------------------------------

    /// <summary>A node's runs as legs, one with both its ends there left out: it is too short to hold a fitting.</summary>
    private static List<FittingLeg> Legs(BimDocument document, IReadOnlyList<RunEnd> node) =>
        node.GroupBy(end => end.Run.Id).Where(group => group.Count() == 1).Select(group => group.First()).Select(end =>
        {
            var (width, height, round) = end.Run.Section(document);
            return new FittingLeg(end.Run, end.AtStart, end.Away, width, height, round, end.Run.SizeSaid(document)) { RunLength = end.Run.Length };
        }).ToList();

    private static Point3D Middle(IReadOnlyList<RunEnd> node) => new(node.Average(end => end.At.X), node.Average(end => end.At.Y), node.Average(end => end.At.Z));

    private static CarrierFitting Made(CarrierFittingKind kind, Point3D at, IReadOnlyList<FittingLeg> legs, string name, double length, double angle = 0, double radius = 0, (double, double) box = default)
    {
        var owner = (ElectricalRun)legs[0].Run;

        // The largest first, whichever way round its runs are, so that two alike are one item of the bill.
        var sizes = legs.OrderByDescending(leg => leg.Run is Busway busway ? busway.Rating : leg.Area).Select(leg => leg.Size).ToList();
        return new CarrierFitting
        {
            Id = ServiceFittings.IdOf(owner.Id, legs[0].AtStart), Owner = owner, OwnerAtStart = legs[0].AtStart, Kind = kind, At = at, Legs = legs, Angle = angle, Radius = radius, Length = length,
            Name = name, SizeName = sizes.Distinct().Count() == 1 ? sizes[0] : string.Join(owner is CableTray ? " / " : " x ", sizes), Box = box,
            TypeId = Guid.Empty, LevelId = owner.LevelId, PhaseCreated = owner.PhaseCreated, PhaseDemolished = owner.PhaseDemolished, Workset = owner.Workset, DesignOptionId = owner.DesignOptionId
        };
    }

    private static CarrierFitting? OfConduits(BimDocument document, IReadOnlyList<RunEnd> node)
    {
        var legs = Legs(document, node);
        if (legs.Count == 0) return null;
        var at = Middle(node);
        var boxed = ConduitRuns.Boxed(node);
        if (!boxed && legs.Count < 2 || !boxed && ConduitRuns.AtFitting(document, at)) return null;
        var changes = legs.Any(leg => Math.Abs(leg.Width - legs[0].Width) > 0.5);
        if (boxed || legs.Count > 2 || changes)
        {
            var largest = legs.Max(leg => leg.Width);
            var inches = document.FindType<ConduitType>(legs[0].Run.TypeId)?.Inches == true;
            var nominal = legs.Max(leg => ((Conduit)leg.Run).Size(document).Nominal);
            var side = inches ? nominal <= 1 ? 4 * Units.MillimetresPerInch : 8 * nominal * Units.MillimetresPerInch : largest <= 25.5 ? 65 : 4 * largest;
            var depth = legs.Any(leg => Math.Abs(leg.Away.Z) > 0.5) ? side : Math.Max(largest + 12, inches ? 54 : 32);
            var ways = legs.Select(leg => leg with { Trim = Math.Min(side / 2, 0.45 * leg.RunLength) }).ToList();
            return Made(CarrierFittingKind.Box, at, ways, legs.Count > 2 ? $"{legs.Count}-way box" : "Draw-in box", side, box: (side, depth));
        }

        var turn = 180 - ServiceFittings.Degrees(legs[0].Away, legs[1].Away);
        if (turn <= LeastTurn) return null;
        var bent = Bent(legs, legs.Max(leg => ((Conduit)leg.Run).Size(document).BendRadius), turn);
        return Made(CarrierFittingKind.Bend, at, bent.Legs, $"{turn:0}° bend", bent.Length, turn, bent.Radius);
    }

    /// <summary>Two legs bent round from one to the other at a radius - less where the shorter is too short for it.</summary>
    private static (IReadOnlyList<FittingLeg> Legs, double Radius, double Length) Bent(IReadOnlyList<FittingLeg> legs, double radius, double turn)
    {
        var span = Math.Min(turn, 170) * Math.PI / 180;
        var reach = Math.Min(radius * Math.Tan(span / 2), 0.45 * legs.Min(leg => leg.RunLength));
        radius = reach / Math.Tan(span / 2);
        return (legs.Select(leg => leg with { Trim = reach }).ToList(), radius, radius * span);
    }

    /// <summary>Which way a bend turns from a rectangular run: +1 towards its top - an inside riser's - -1 towards its underside, 0 along the storey.</summary>
    private static int Turning(BimDocument document, IReadOnlyList<FittingLeg> legs)
    {
        // From the run along the storey, whose top is up.
        var (from, to) = ((ElectricalRun)legs[0].Run).Upright ? (legs[1], legs[0]) : (legs[0], legs[1]);
        var lean = ServiceFittings.Dot(to.Away, CarrierRuns.Frame(document, (ElectricalRun)from.Run).Up);
        return lean > 0.08 ? 1 : lean < -0.08 ? -1 : 0;
    }

    private static CarrierFitting? OfTrays(BimDocument document, IReadOnlyList<RunEnd> node, bool us)
    {
        var legs = Legs(document, node);
        if (legs.Count < 2) return null;
        var kind = document.FindType<CableTrayType>(legs[0].Run.TypeId)?.Kind ?? CarrierKind.Perforated;
        var inside = kind == CarrierKind.Trunking ? 0 : us ? 12 * Units.MillimetresPerInch : kind == CarrierKind.Ladder ? 300 : 50;
        return OfRectangular(document, Middle(node), legs, inside, "flat bend");
    }

    private static CarrierFitting? OfBusways(BimDocument document, IReadOnlyList<RunEnd> node)
    {
        var legs = Legs(document, node);
        return legs.Count < 2 ? null : OfRectangular(document, Middle(node), legs, 0, "elbow");
    }

    /// <summary>The fitting of trays or busways: curved at an inside radius, or mitred with none.</summary>
    private static CarrierFitting? OfRectangular(BimDocument document, Point3D at, List<FittingLeg> legs, double inside, string level)
    {
        var busway = legs[0].Run is Busway;
        if (legs.Count == 2)
        {
            var turn = 180 - ServiceFittings.Degrees(legs[0].Away, legs[1].Away);
            if (turn <= LeastTurn)
            {
                if (Math.Abs(legs[0].Width - legs[1].Width) < 0.5 && Math.Abs(legs[0].Height - legs[1].Height) < 0.5 && legs[0].Size == legs[1].Size) return null;

                // The larger end first.
                if (legs[1].Area > legs[0].Area || busway && ((Busway)legs[1].Run).Rating > ((Busway)legs[0].Run).Rating) legs.Reverse();
                var reach = busway ? UnitLength / 2 : Math.Max(100, Math.Abs(legs[0].Width - legs[1].Width));
                var ways = legs.Select(leg => leg with { Trim = Math.Min(reach, 0.45 * leg.RunLength) }).ToList();
                return Made(CarrierFittingKind.Reducer, at, ways, busway ? "Reducer, with its protection" : "Reducer", ways.Sum(leg => leg.Trim));
            }

            // How far the section reaches from its line on the side it turns towards.
            var side = Turning(document, legs);
            var depth = side switch { 1 => legs.Max(leg => leg.Height), -1 => 0, _ => legs.Max(leg => leg.Width) / 2 };
            var name = side switch { 1 => $"{turn:0}° inside riser", -1 => $"{turn:0}° outside riser", _ => $"{turn:0}° {level}" };
            if (inside > 0)
            {
                var bent = Bent(legs, inside + depth, turn);
                return Made(CarrierFittingKind.Bend, at, bent.Legs, name, bent.Length, turn, bent.Radius);
            }

            var length = depth * Math.Tan(Math.Min(turn, 150) * Math.PI / 360) + (busway ? 2 * Spigot : Spigot);
            var mitred = legs.Select(leg => leg with { Trim = Math.Min(length, 0.45 * leg.RunLength) }).ToList();
            return Made(CarrierFittingKind.Bend, at, mitred, name, mitred.Sum(leg => leg.Trim), turn);
        }

        // Each end far enough out to clear those beside it, and for the corner between them to be rounded.
        var reaching = new List<FittingLeg>();
        for (var i = 0; i < legs.Count; i++)
        {
            var need = 0.0;
            for (var k = 0; k < legs.Count; k++)
            {
                if (k == i) continue;
                var between = ServiceFittings.Degrees(legs[i].Away, legs[k].Away);
                if (between >= Straight) continue;
                var phi = Math.Clamp(between, 20, Straight) * Math.PI / 180;
                var flat = Math.Abs(legs[i].Away.Z) < 0.1 && Math.Abs(legs[k].Away.Z) < 0.1;
                var (own, other) = flat ? (legs[i].Width / 2, legs[k].Width / 2) : (legs[i].Height, legs[k].Height);
                need = Math.Max(need, (other + own * Math.Cos(phi)) / Math.Sin(phi) + inside / Math.Tan(phi / 2));
            }

            reaching.Add(legs[i] with { Trim = Math.Min(need + (inside > 0 ? 0 : busway ? 2 * Spigot : Spigot), 0.45 * legs[i].RunLength) });
        }

        var through = reaching.SelectMany((a, i) => reaching.Skip(i + 1).Select(b => a.Trim + b.Trim)).Max();
        var which = legs.Count switch { 3 => CarrierFittingKind.Tee, 4 => CarrierFittingKind.Cross, _ => CarrierFittingKind.Junction };
        return Made(which, at, reaching, which switch { CarrierFittingKind.Tee => "Tee", CarrierFittingKind.Cross => "Cross", _ => $"{legs.Count}-way junction" }, through, radius: inside);
    }

    // ---- 3D --------------------------------------------------------------------------------------------------

    /// <summary>
    /// A fitting in 3D: a conduit's bend swept round, its box a square one; a tray's bend its own section swept round, its tee's or cross's bottom one plate with its
    /// sides round its corners; a busway's elbow mitred; a tap-off unit on the side of the busway its board is.
    /// </summary>
    public static Mesh3D? Mesh(BimDocument document, CarrierFitting fitting)
    {
        var owner = fitting.Owner;
        var colour = owner switch
        {
            Conduit conduit => ConduitModel.Colour(document.FindType<ConduitType>(conduit.TypeId)?.Material ?? ConduitMaterial.GalvanisedSteel),
            Busway busway => BuswayModel.Colour(document.FindType<BuswayType>(busway.TypeId)?.Material ?? BusbarMaterial.Aluminium),
            _ => CableTrayModel.Colour(document.FindType<CableTrayType>(owner.TypeId)?.Material ?? CarrierMaterial.GalvanisedSteel)
        };
        var mesh = new Mesh3D(owner.Id, owner.LevelId, MeshKind.CableTray, colour, $"{fitting.Name} {fitting.SizeName}");
        switch (fitting.Kind)
        {
            case CarrierFittingKind.TapOff or CarrierFittingKind.EndFeed:
                Unit(document, fitting, mesh);
                break;
            case CarrierFittingKind.Box:
            {
                var lead = fitting.Legs.OrderBy(leg => Math.Abs(leg.Away.Z) > 0.5 ? 1 : 0).First().Away;
                var (side, depth) = fitting.Box;
                ServiceFittings.Prism(mesh, ServiceFittings.Along(fitting.At, lead, -side / 2), ServiceFittings.Along(fitting.At, lead, side / 2), side, depth);
                break;
            }
            case CarrierFittingKind.Bend when owner is Conduit:
                mesh.AddTube(ServiceFittings.Arc(fitting.At, fitting.Legs[0], fitting.Legs[1], fitting.Radius, fitting.Angle), fitting.Legs.Max(leg => leg.Width) / 2, 12);
                break;
            case CarrierFittingKind.Bend:
            {
                // Round from the run along the storey, so that its section is carried round from its top being up.
                var (from, to) = ((ElectricalRun)fitting.Legs[0].Run).Upright ? (fitting.Legs[1], fitting.Legs[0]) : (fitting.Legs[0], fitting.Legs[1]);
                var path = fitting.Radius > 0 ? ServiceFittings.Arc(fitting.At, from, to, fitting.Radius, fitting.Angle) : new[] { from.Port(fitting.At), fitting.At, to.Port(fitting.At) };
                var (_, across, up) = CarrierRuns.Frame(document, (ElectricalRun)from.Run);
                CarrierRuns.Sweep(mesh, path, across, up, Section(document, owner, fitting.Legs.Max(leg => leg.Width), fitting.Legs.Max(leg => leg.Height)), (ServiceFittings.Negate(from.Away), to.Away));
                break;
            }
            default:
                if (owner is CableTray && fitting.Legs.All(leg => Math.Abs(leg.Away.Z) < 0.05)) Plate(document, fitting, mesh);
                else
                    foreach (var leg in fitting.Legs)
                    {
                        // Out from the middle, each end its own section.
                        var (_, across, up) = CarrierRuns.Frame(document, (ElectricalRun)leg.Run);
                        CarrierRuns.Sweep(mesh, new[] { fitting.At, leg.Port(fitting.At) }, across, up, Section(document, (ElectricalRun)leg.Run, leg.Width, leg.Height));
                    }

                break;
        }

        return mesh.IsEmpty ? null : mesh;
    }

    private static IReadOnlyList<(double A0, double A1, double U0, double U1)> Section(BimDocument document, ElectricalRun run, double width, double height) =>
        run is CableTray tray && document.FindType<CableTrayType>(tray.TypeId) is { } type
            ? CableTrayModel.Section(type.Kind, width, height, type.SheetThickness, tray.Divided)
            : new[] { (-width / 2, width / 2, 0.0, height) };

    /// <summary>A tap-off unit on the side of the busway its board is, or a feed unit on from its end.</summary>
    private static void Unit(BimDocument document, CarrierFitting fitting, Mesh3D mesh)
    {
        var (along, across, up) = CarrierRuns.Frame(document, fitting.Owner);
        var (width, height, _) = fitting.Owner.Section(document);
        if (fitting.Kind == CarrierFittingKind.EndFeed)
        {
            var on = fitting.OwnerAtStart ? ServiceFittings.Negate(along) : along;
            CarrierRuns.Sweep(mesh, new[] { fitting.At, ServiceFittings.Along(fitting.At, on, UnitLength) }, across, up, new[] { (-width / 2 - 40, width / 2 + 40, -30.0, height + 30) });
            return;
        }

        var board = fitting.Board is null ? fitting.At : Busways.TopOf(document, fitting.Board);
        var side = ServiceFittings.Dot(ServiceFittings.Minus(board, fitting.At), across) >= 0 ? 1 : -1;
        var (near, far) = (side * width / 2, side * (width / 2 + UnitDepth));
        CarrierRuns.Sweep(mesh, new[] { ServiceFittings.Along(fitting.At, along, -UnitLength / 2), ServiceFittings.Along(fitting.At, along, UnitLength / 2) }, across, up,
            new[] { (Math.Min(near, far), Math.Max(near, far), -UnitHeight / 2, UnitHeight / 2) });
    }

    /// <summary>The outline of trays meeting along a storey, anticlockwise: across each one's end, and round the corner from it to the next; and which of its sides are ends.</summary>
    public static (IReadOnlyList<Point2D> Outline, IReadOnlyList<bool> Open) Outline(CarrierFitting fitting)
    {
        var centre = new Point2D(fitting.At.X, fitting.At.Y);
        var legs = fitting.Legs.OrderBy(leg => Math.Atan2(leg.Away.Y, leg.Away.X)).ToList();
        var outline = new List<Point2D>();
        var open = new List<bool>();
        void Add(Point2D point, bool end)
        {
            // The side from this point on is a run's end, or not.
            outline.Add(point);
            open.Add(end);
        }

        for (var i = 0; i < legs.Count; i++)
        {
            var (a, b) = (legs[i], legs[(i + 1) % legs.Count]);
            var (u, v) = (new Vector2D(a.Away.X, a.Away.Y), new Vector2D(b.Away.X, b.Away.Y));
            var (n, m) = (new Vector2D(-u.Y, u.X), new Vector2D(-v.Y, v.X));
            var (h, k) = (a.Width / 2, b.Width / 2);
            Add(centre + u * a.Trim - n * h, true);
            Add(centre + u * a.Trim + n * h, false);

            var phi = Math.Atan2(u.X * v.Y - u.Y * v.X, u.X * v.X + u.Y * v.Y);
            if (phi <= 1e-9) phi += 2 * Math.PI;
            if (Math.Abs(phi - Math.PI) < (180 - Straight) * Math.PI / 180) continue;
            var (da, db) = ((k + h * Math.Cos(phi)) / Math.Sin(phi), (h + k * Math.Cos(phi)) / Math.Sin(phi));
            if (phi < Math.PI && (da > a.Trim || db > b.Trim)) continue;
            var corner = centre + n * h + u * da;
            var reach = phi < Math.PI ? Math.Min(fitting.Radius / Math.Tan(phi / 2), Math.Min(a.Trim - da, b.Trim - db)) : 0;
            if (reach < 1)
            {
                Add(corner, false);
                continue;
            }

            // Rounded: from where it leaves the one side to where it meets the other.
            var radius = reach * Math.Tan(phi / 2);
            var (from, to) = (corner + u * reach, corner + v * reach);
            var middle = from + n * radius;
            var (va, vb) = (from - middle, to - middle);
            var span = Math.PI - phi;
            for (var step = 0; step <= 6; step++)
            {
                var s = step / 6.0;
                Add(middle + va * (Math.Sin((1 - s) * span) / Math.Sin(span)) + vb * (Math.Sin(s * span) / Math.Sin(span)), false);
            }
        }

        return (outline, open);
    }

    /// <summary>Trays meeting along a storey, or going from one size to another, as one piece: its bottom a plate - a ladder's its rungs - and its sides round its corners.</summary>
    private static void Plate(BimDocument document, CarrierFitting fitting, Mesh3D mesh)
    {
        var type = document.FindType<CableTrayType>(fitting.Owner.TypeId);
        var kind = type?.Kind ?? CarrierKind.Perforated;
        var (bottom, height, t) = (fitting.At.Z, fitting.Legs.Max(leg => leg.Height), Math.Max(type?.SheetThickness ?? 1.25, 2));
        var (outline, open) = Outline(fitting);
        if (kind != CarrierKind.Ladder) mesh.AddExtrusion(outline, bottom, bottom + t);
        else
            foreach (var leg in fitting.Legs)
            {
                var outward = new Vector2D(leg.Away.X, leg.Away.Y);
                var across = new Vector2D(-outward.Y, outward.X) * (leg.Width / 2 - t);
                for (var s = leg.Trim - 60; s > 0; s -= 300)
                {
                    var at = new Point2D(fitting.At.X, fitting.At.Y) + outward * s;
                    mesh.AddExtrusion(new[] { at - across - outward * 15, at + across - outward * 15, at + across + outward * 15, at - across + outward * 15 }, bottom, bottom + 15);
                }
            }

        if (kind == CarrierKind.Trunking) mesh.AddExtrusion(outline, bottom + height - t, bottom + height);
        var (low, high) = (kind == CarrierKind.Ladder ? bottom : bottom + t, kind == CarrierKind.Trunking ? bottom + height - t : bottom + height);
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            if (open[i] || a.DistanceTo(b) < 0.5) continue;
            var way = (b - a).NormalisedOrDefault(Vector2D.UnitX);
            var inward = new Vector2D(-way.Y, way.X) * t;
            mesh.AddExtrusion(new[] { a, b, b + inward, a + inward }, low, high);
        }

        // As the trays it joins are drawn: without lines of its own.
        mesh.DropEdges();
    }
}

public static class CarrierFittingParameters
{
    public static readonly ParameterDefinition Feeds = new("Feeds", ParameterDataType.Text, ParameterBinding.Instance, ParameterGroup.Construction);
}
