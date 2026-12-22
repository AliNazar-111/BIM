using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// What a floor's or roof's frame answers to (round 251). In the US, the IRC: joists and rafters no longer than its span tables (R502.3.1,
/// R802.4.1, R802.5.1), headers and trimmers doubled round an opening over 4 ft (R502.10), a ridge, hips and valleys as deep as the rafters'
/// cut ends (R802.3, R802.4.3) and made beams under 3 in 12 (R802.4.4), and rafters tied across the building low down, or their ridge carried
/// (R802.3, R802.5.2). In the UK, spans worked out by BS EN 1995-1-1 for the loads of BS EN 1991, and the same sense of the rest.
/// </summary>
public static partial class SlabFramings
{
    /// <summary>As far as the IRC's tables go, mm: 26 ft.</summary>
    private const double UsLongest = 26 * 304.8;

    private const double FourFeet = 1219.2, ThreeFeet = 914.4;

    /// <summary>What a build-up weighs a square metre of its face besides its own joists or rafters, kN/m².</summary>
    internal static double Dead(BimDocument document, SlabType type)
    {
        var framed = LayerOf(document, type)?.Layer;
        return type.Structure.Layers.Where(layer => !ReferenceEquals(layer, framed) || IsFilled(document, layer))
            .Sum(layer => layer.Thickness / 1000 * (document.FindMaterial(layer.MaterialId)?.Density ?? 0)) * 9.81 / 1000;
    }

    /// <summary>How far a ceiling joist goes, clear.</summary>
    public static AllowedSpan CeilingGoes(JoistSection section, double spacing, bool us) => us
        ? Capped(JoistSpans.Us(section, spacing, 10 * Loads.Psf, 5 * Loads.Psf, 1, 240))
        : JoistSpans.UkCeiling(section, spacing, 0.25);

    private static AllowedSpan Capped(AllowedSpan goes) => goes.Span > UsLongest ? new AllowedSpan(UsLongest, "the tables end at 26 ft") : goes;

    /// <summary>How far a floor's joists of a size go, clear, and what they are taken to carry.</summary>
    public static (Func<JoistSection, double, AllowedSpan> Goes, string Under) FloorGoes(BimDocument document, SlabFraming framing, Slab slab)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var dead = document.FindType<SlabType>(slab.TypeId) is { } type ? Dead(document, type) : 0.5;
        var (imposed, said) = StructuralLoading.FloorImposed(document, slab);
        if (us)
        {
            // The tables start at 10 psf.
            dead = Math.Max(dead, 10 * Loads.Psf);
            return ((section, spacing) => Capped(JoistSpans.Us(section, spacing, imposed, dead, 1, 360)), $"{imposed / Loads.Psf:0} psf live and {dead / Loads.Psf:0} dead");
        }

        dead = Math.Max(dead, 0.25);
        return ((section, spacing) => JoistSpans.UkFloor(section, spacing, imposed, dead, framing.Strutting), $"{imposed:0.0#} kN/m² imposed ({said}) and {dead:0.00} dead");
    }

    /// <summary>How far a roof's rafters, or a flat one's joists, go on plan at a pitch, and what they are taken to carry.</summary>
    public static (Func<JoistSection, double, AllowedSpan> Goes, string Under) RoofGoes(BimDocument document, SlabType type, double pitch)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var cos = Math.Cos(pitch * Math.PI / 180);
        var dead = Dead(document, type);
        var framed = LayerOf(document, type);
        var ceiling = framed is { } layer && type.Structure.TotalWidth - layer.End > 1;
        if (us)
        {
            // Its weight on plan; the greater of 20 psf put on it, lasting a week, and the snow on the ground, two months - as the tables have them.
            dead = Math.Max(dead / cos, 10 * Loads.Psf);
            var snow = document.ProjectInformation.GroundSnowLoad;
            var limit = ceiling ? 240 : 180;
            return ((section, spacing) =>
            {
                var live = JoistSpans.Us(section, spacing, 20 * Loads.Psf, dead, 1.25, limit);
                var snowed = snow > 0 ? JoistSpans.Us(section, spacing, snow * Loads.Psf, dead, 1.15, limit) : live;
                return Capped(snowed.Span < live.Span ? snowed : live);
            }, $"{Math.Max(20, snow):0} psf {(snow > 20 ? "of snow" : "live")} and {dead / Loads.Psf:0} dead");
        }

        var imposed = Math.Max(StructuralLoading.RoofSnow(document, pitch), StructuralLoading.RoofImposed(document, pitch));
        var said = StructuralLoading.RoofSnow(document, pitch) >= StructuralLoading.RoofImposed(document, pitch) ? "of snow" : "for its upkeep";
        dead = Math.Max(dead, 0.25);
        return ((section, spacing) => JoistSpans.UkRafter(section, spacing, pitch, imposed, dead, ceiling) is var goes ? goes with { Span = goes.Span * cos } : default,
            $"{imposed:0.00} kN/m² {said} and {dead:0.00} dead");
    }

    /// <summary>A size, or a spacing, that would go far enough: the shallowest at the same centres, or the same or a deeper one closer.</summary>
    private static string Better(JoistSection section, double spacing, double span, double room, bool us, Func<JoistSection, double, AllowedSpan> goes)
    {
        string Said(JoistSection size, double at) => $"{size.Name} at {Units.Bare(at)} goes {Units.Bare(goes(size, at).Span)}{(size.Depth > room + 2.5 ? ", in a deeper build-up" : string.Empty)}";
        var sizes = JoistSection.Family(section).Where(size => size.Depth >= section.Depth).ToList();
        if (sizes.FirstOrDefault(size => goes(size, spacing).Span >= span) is { } deeper) return Said(deeper, spacing);
        foreach (var closer in (us ? new[] { 406.4, 304.8 } : new[] { 400.0, 300.0 }).Where(at => at < spacing - 1))
            if (sizes.FirstOrDefault(size => goes(size, closer).Span >= span) is { } size) return Said(size, closer);
        return "no size here goes that far: put a wall or a beam under them";
    }

    /// <summary>What is wrong with a frame, by the standard the project is built to, each a sentence of its own.</summary>
    public static IReadOnlyList<string> Problems(BimDocument document, SlabFraming framing) =>
        ModelCache.Of(document) is { } cache ? cache.Keep("slab framing problems", framing, null, null, () => Checked(document, framing)) : Checked(document, framing);

    private static IReadOnlyList<string> Checked(BimDocument document, SlabFraming framing)
    {
        var problems = new List<string>();
        if (Host(document, framing) is not { } slab || document.FindType<SlabType>(slab.TypeId) is not { } type || LayerOf(document, type) is not { } layer)
        {
            problems.Add("Its floor or roof has no layer for it to stand in now: remove it, or give the build-up a structural layer of timber or air.");
            return problems;
        }

        var members = Layout(document, framing);
        if (members.Count == 0)
        {
            problems.Add("Nothing of it could be laid out.");
            return problems;
        }

        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var section = framing.SectionSize;
        var roof = slab as Roof;
        var pitched = roof is not null && IsPitched(document, roof);
        var what = pitched ? "rafters" : "joists";
        var room = layer.End - layer.Start;
        if (section.Depth > room + 2.5)
            problems.Add($"Its {what}, {Units.Bare(section.Depth)} deep, are deeper than the {Units.Bare(room)} its build-up leaves for them: they come down {Units.Bare(section.Depth - room)} through what is under it.");

        // How far they go.
        var carriers = CarriersOf(document, slab);
        FrameSpans Of(FrameMember member)
        {
            var (underside, depth) = Stands(document, slab, member);
            return Spans(carriers, member, underside, depth);
        }

        var spans = members.Where(member => member.Role is FrameRole.Joist or FrameRole.Rafter or FrameRole.Trimmer or FrameRole.CeilingJoist)
            .Select(member => (Member: member, Spans: Of(member))).ToList();
        foreach (var pitch in spans.Where(entry => entry.Member.Role is FrameRole.Joist or FrameRole.Rafter).GroupBy(entry => Math.Round(entry.Member.Stretch, 4)))
        {
            var worst = pitch.MaxBy(entry => entry.Spans.Longest);
            if (worst.Spans.Longest <= 0 || worst.Spans.PastStart >= worst.Member.PlanLength) continue;
            var sloping = pitch.Key > 1.0002;
            var floor = roof is null || !sloping && FloorSurfaces.IsStoodOn(document, slab);
            var (goes, under) = floor ? FloorGoes(document, framing, slab) : RoofGoes(document, type, Math.Acos(Math.Clamp(1 / pitch.Key, -1, 1)) * 180 / Math.PI);
            var allowed = goes(section, framing.Spacing);
            if (worst.Spans.Longest <= allowed.Span + 1) continue;
            var rule = !us ? "BS EN 1995-1-1" : floor ? "IRC R502.3.1" : "IRC R802.4.1";
            problems.Add($"Its {(sloping ? "rafters" : "joists")} span {Units.Bare(worst.Spans.Longest)} clear{(sloping ? " on plan" : string.Empty)}, further than the {Units.Bare(allowed.Span)} {section.Name} at {Units.Bare(framing.Spacing)} goes under {under} ({rule}, {allowed.By}): {Better(section, framing.Spacing, worst.Spans.Longest, room, us, goes)}.");
        }

        if (spans.Where(entry => entry.Member.Role == FrameRole.CeilingJoist).ToList() is { Count: > 0 } ceilings)
        {
            var longest = ceilings.Max(entry => entry.Spans.Longest);
            var allowed = CeilingGoes(framing.TieSize, framing.Spacing, us);
            if (longest > allowed.Span + 1)
                problems.Add($"Its ceiling joists span {Units.Bare(longest)} clear, further than the {Units.Bare(allowed.Span)} {framing.TieSize.Name} at {Units.Bare(framing.Spacing)} goes under a ceiling and a loft nobody lives in ({(us ? "IRC R802.5.1" : "BS EN 1995-1-1")}, {allowed.By}): {Better(framing.TieSize, framing.Spacing, longest, double.MaxValue, us, (size, at) => CeilingGoes(size, at, us))}.");
        }

        // Ends with nothing under them. A rafter's foot runs on past its wall to the eave.
        var loose = spans.Where(entry => entry.Member.Role != FrameRole.CeilingJoist && (entry.Spans.PastEnd > 300 || entry.Member.Role != FrameRole.Rafter && !(pitched && entry.Member.Role == FrameRole.Trimmer) && entry.Spans.PastStart > 300)).ToList();
        if (loose.Count > 0)
        {
            var furthest = loose.Max(entry => Math.Max(entry.Spans.PastEnd, entry.Member.Role == FrameRole.Rafter ? 0 : entry.Spans.PastStart));
            var nothing = loose.Count(entry => entry.Spans.PastStart >= entry.Member.PlanLength);
            problems.Add(nothing == loose.Count
                ? $"{Counted(loose.Count, pitched ? "rafter" : "joist")} {(loose.Count == 1 ? "has" : "have")} nothing under {(loose.Count == 1 ? "it" : "them")}: no bearing or outside wall, and no beam, reaches up to {(loose.Count == 1 ? "it" : "them")}."
                : $"{Counted(loose.Count, pitched ? "rafter" : "joist")} {(loose.Count == 1 ? "has an end" : "have ends")} nothing holds, running on as far as {Units.Bare(furthest)} past the last bearing wall or beam: put one there, or have {(loose.Count == 1 ? "it" : "them")} designed as cantilevers.");
        }

        // Ceiling joists that stop short of a wall: where a roof's wings meet, those laid one way end under the other's rafters.
        if (spans.Where(entry => entry.Member.Role == FrameRole.CeilingJoist && Math.Max(entry.Spans.PastStart, entry.Spans.PastEnd) > 300).ToList() is { Count: > 0 } short_)
            problems.Add($"{Counted(short_.Count, "ceiling joist")} {(short_.Count == 1 ? "has an end" : "have ends")} nothing holds, running on as far as {Units.Bare(short_.Max(entry => Math.Max(entry.Spans.PastStart, entry.Spans.PastEnd)))} past the last wall: carry {(short_.Count == 1 ? "it" : "them")} on a binder or a wall there, built up to them.");

        // Walls that do not come up to the rafters.
        if (pitched && new SlabFramer(document, framing, roof!, layer.Start).Short(roof!).DefaultIfEmpty(0).Max() is var gap and > 75)
            problems.Add($"The walls under its eaves stop up to {Units.Bare(gap)} short of its rafters{(framing.WallPlates && carriers.Any(carrier => carrier.Masonry) ? " and the plate under them" : string.Empty)}: attach their tops to the roof, with Attach Top.");

        // Longer than it is sold.
        var stock = us ? SlabFramer.UsStock : SlabFramer.UkStock;
        if (members.Where(member => member.Length > stock + 1).ToList() is { Count: > 0 } tooLong)
            problems.Add($"{Counted(tooLong.Count, "timber")} {(tooLong.Count == 1 ? "is" : "are")} longer than the {Units.Bare(stock)} timber is sold in, up to {Units.Bare(tooLong.Max(member => member.Length))}, with no wall or beam under {(tooLong.Count == 1 ? "it" : "them")} to join {(tooLong.Count == 1 ? "it" : "them")} over: {string.Join(", ", tooLong.Select(member => Name(member.Role, us, pitched).ToLowerInvariant()).Distinct())}.");

        // Its ridge, hips and valleys against the rafters' cut ends.
        foreach (var kind in members.Where(member => member.Role is FrameRole.RidgeBoard or FrameRole.HipRafter or FrameRole.ValleyRafter).GroupBy(member => member.Role))
        {
            var steepest = members.Where(member => member.Role == FrameRole.Rafter).Select(member => member.Stretch).DefaultIfEmpty(1).Max();
            var cut = section.Depth * steepest;
            var shallowest = kind.Min(member => member.Section.Depth * (member.Role == FrameRole.RidgeBoard ? 1 : member.Stretch));
            if (shallowest < cut - 1)
                problems.Add($"Its {Name(kind.Key, us).ToLowerInvariant()} would have to be {Units.Bare(cut)} deep where the rafters' cut ends meet it{(us ? kind.Key == FrameRole.RidgeBoard ? " (IRC R802.3)" : " (IRC R802.4.3)" : string.Empty)}, deeper than sawn timber comes: the deepest here is {Units.Bare(shallowest)}. Take an engineered timber there.");
        }

        if (pitched) Thrust(document, framing, roof!, members, carriers, us, problems);
        Openings(document, slab, members, carriers, us, pitched, problems);
        return problems;
    }

    private static string Counted(int count, string what) => $"{count} {what}{(count == 1 ? string.Empty : "s")}";

    /// <summary>Whether the rafters' feet are held from spreading, or their ridge is carried; and a low slope's ridge carried whatever ties them.</summary>
    private static void Thrust(BimDocument document, SlabFraming framing, Roof roof, IReadOnlyList<FrameMember> members, IReadOnlyList<Carrier> carriers, bool us, List<string> problems)
    {
        var surface = roof.Surface(document);
        var ridges = surface.BreakLines.Where(line => Math.Abs(surface.HeightAt(line.From) - surface.HeightAt(line.To)) < 1 && surface.HeightAt(line.From) > roof.BaseElevation(document) + 100
                                                      && surface.HeightAt(line.From) > surface.RidgeElevation - 5000).ToList();
        var rafters = members.Where(member => member.Role == FrameRole.Rafter).ToList();
        if (ridges.Count == 0 || rafters.Count == 0) return;

        // Carried along most of its length by a wall or a beam under it.
        bool Carried((Point2D From, Point2D To) ridge) =>
            Held(carriers, ridge.From, ridge.To, surface.HeightAt, roof.Thickness(document) * 1.5).Sum(held => held.To - held.From) > 0.8 * ridge.From.DistanceTo(ridge.To);
        var free = ridges.Where(ridge => !Carried(ridge)).ToList();
        if (free.Count == 0) return;

        var low = rafters.Where(rafter => rafter.Stretch < Math.Sqrt(1 + 0.25 * 0.25) - 1e-6 && rafter.Stretch > 1.0002).ToList();
        if (low.Count > 0)
        {
            var pitch = Math.Acos(1 / low.Min(rafter => rafter.Stretch)) * 180 / Math.PI;
            problems.Add($"At {pitch:0.#}° its rafters lean on the ridge rather than against each other: under {(us ? "3 in 12 the ridge, hips and valleys are beams (IRC R802.4.4)" : "14° the ridge has to be a beam")}, held at each end. Put a beam or a wall under the ridge.");
            return;
        }

        if (framing.Ties is RafterTies.CeilingJoists or RafterTies.CeilingJoistsAndCollarTies && members.Any(member => member.Role == FrameRole.CeilingJoist)) return;

        // A framed floor at their feet ties them, if its joists run their way.
        if (FloorAt(document, roof) is { } floor)
        {
            var way = rafters.MaxBy(rafter => rafter.PlanLength)!;
            var across = (way.To - way.From).NormalisedOrDefault(Vector2D.UnitX);
            var joists = Of(document, floor) is { } framed ? Layout(document, framed).Where(member => member.Role == FrameRole.Joist).ToList() : new List<FrameMember>();
            if (joists.Any(joist => Math.Abs((joist.To - joist.From).NormalisedOrDefault(across).Dot(across)) > 0.99)) return;
            problems.Add(joists.Count > 0
                ? $"Nothing ties its rafters' feet: the floor's joists run across them, not with them. Turn the joists, lay ceiling joists{(us ? "" : " or ties")}, or carry the ridge on a beam or a wall{(us ? " (IRC R802.3, R802.5.2)" : string.Empty)}."
                : $"Nothing shown ties its rafters' feet: frame the floor there with its joists running with them, or carry the ridge on a beam or a wall{(us ? " (IRC R802.3, R802.5.2)" : string.Empty)}.");
            return;
        }

        problems.Add($"Nothing ties its rafters' feet, and they push the walls out{(framing.Ties == RafterTies.CollarTies ? " - collars up near the ridge do not hold them" : string.Empty)}: lay ceiling joists from wall to wall beside them, or carry the ridge on a beam or a wall{(us ? " (IRC R802.3, R802.5.2)" : string.Empty)}.");
    }

    /// <summary>The timbers round its openings: doubled where one is wide.</summary>
    private static void Openings(BimDocument document, Slab slab, IReadOnlyList<FrameMember> members, IReadOnlyList<Carrier> carriers, bool us, bool pitched, List<string> problems)
    {
        var headers = members.Where(member => member.Role == FrameRole.Header).ToList();
        if (headers.Count == 0) return;

        // The timbers side by side at one end of an opening.
        int Plies(FrameMember header) => headers.Count(other =>
        {
            var way = (header.To - header.From).NormalisedOrDefault(Vector2D.UnitX);
            var off = other.From.MidpointTo(other.To) - header.From.MidpointTo(header.To);
            return Math.Abs(off.Dot(way)) < 5 && Math.Abs(off.Cross(way)) < 3.5 * header.Section.Thickness;
        });

        var single = headers.Where(header => Plies(header) < 2).ToList();
        if (us)
        {
            if (single.Where(header => header.Length > FourFeet + 1).ToList() is { Count: > 0 } wide)
                problems.Add($"A header {Units.Bare(wide.Max(header => header.Length))} long carries the cut {(pitched ? "rafters" : "joists")} on one timber: over {Units.Bare(FourFeet)} it and the trimmers beside it are doubled{(pitched ? string.Empty : " (IRC R502.10)")}.");
            else if (!pitched && single.Count > 0)
            {
                // Single trimmers only where the header is within 3 ft of their bearing.
                var far = single.Any(header => members.Where(member => member.Role is FrameRole.Trimmer or FrameRole.Joist && (member.From.DistanceTo(header.From) + member.To.DistanceTo(header.From) < member.PlanLength + 100)).Any(trimmer =>
                {
                    var way = (trimmer.To - trimmer.From).NormalisedOrDefault(Vector2D.UnitX);
                    var at = (header.From - trimmer.From).Dot(way);
                    var (underside, depth) = Stands(document, slab, trimmer);
                    var held = Held(carriers, trimmer.From, trimmer.To, underside, depth);
                    return held.Count > 0 && held.Min(stretch => at < stretch.From ? stretch.From - at : at > stretch.To ? at - stretch.To : 0) > ThreeFeet + 1;
                }));
                if (far) problems.Add($"A single trimmer carries a header more than {Units.Bare(ThreeFeet)} from where it bears: double it (IRC R502.10).");
            }
        }
        else if (single.Count > 0)
            problems.Add($"Single timbers carry the cut {(pitched ? "rafters" : "joists")} at an opening {Units.Bare(single.Max(header => header.Length))} wide: double the {(pitched ? "trimming rafters" : "trimming joists")} beside it and the trimmers across it, or have them worked out.");

        if (headers.Max(header => header.Length) is var widest && widest > 3 * FourFeet)
            problems.Add($"It is cut for an opening {Units.Bare(widest)} wide: what carries the cut {(pitched ? "rafters" : "joists")} across it is an engineer's to size.");
    }

    public static string Verdict(BimDocument document, SlabFraming framing) =>
        Problems(document, framing) is { Count: > 0 } problems ? string.Join(" ", problems) : "Meets the rules checked: spans, bearings, ties and openings";
}
