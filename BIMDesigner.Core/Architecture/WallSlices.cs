using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// A stretch of wall between two cuts: the shape actually drawn or built.
///
/// A wall is not one solid. Its ends are cut to its neighbours, and its doors and windows
/// divide what is left, so the thing on the drawing is a series of these.
/// </summary>
public readonly record struct WallSlice(double From, double To, WallCut CutFrom, WallCut CutTo);

/// <summary>
/// Cuts a wall into the pieces that are actually drawn (specification sections 2.4 and 2.5).
///
/// This lives here rather than in a renderer because the plan, the 3D model and anything else
/// that draws a wall have to agree about where it starts and stops. Working it out twice is
/// how two views of one wall come to disagree.
/// </summary>
public static class WallSlices
{
    /// <summary>A line straight across the wall, a given distance along it.</summary>
    public static Line2D CrossCutAt(Wall wall, WallType type, double distance)
    {
        // Across the wall means square to it where it is: radial on a curved wall.
        return new Line2D(wall.PointAt(type.Structure, distance, 0), wall.ExteriorNormalAt(distance));
    }

    /// <summary>
    /// The side of an opening: square across the wall, with the type's wrapping at inserts so
    /// the finishes return into the reveal.
    /// </summary>
    public static WallCut JambAt(Wall wall, WallType type, double distance) =>
        WallCut.Along(CrossCutAt(wall, type, distance), wall, WallEndCondition.Jamb, type.WrapAtInserts);

    /// <summary>
    /// One stretch of wall, with the cut at each end: the join treatment where the stretch
    /// reaches the wall's own end, and a jamb anywhere else.
    ///
    /// Returns null when the stretch has been consumed by the joins at its ends. A wall that
    /// butts into another is shortened, and a short piece of wall beside a door can be
    /// shortened past nothing; drawing it anyway would turn the outline inside out, and an
    /// inside-out outline is what draws as crossing triangles.
    /// </summary>
    public static WallSlice? Between(
        BimDocument document, Wall wall, WallType type, double from, double to,
        WallCut startCut, WallCut endCut) =>
        Piece(wall, type, from, to, null, null, startCut, endCut);

    /// <summary>
    /// A stretch whose ends may be given: a crossing wall supplies its own faces as the cuts.
    /// An end not given is the wall's own end if it is there, and a jamb anywhere else.
    /// </summary>
    private static WallSlice? Piece(
        Wall wall, WallType type, double from, double to,
        WallCut? givenFrom, WallCut? givenTo, WallCut startCut, WallCut endCut)
    {
        if (to - from <= WallJoins.JoinTolerance) return null;

        var cutFrom = givenFrom ?? (from <= WallJoins.JoinTolerance ? startCut : JambAt(wall, type, from));
        var cutTo = givenTo ?? (to >= wall.Length - WallJoins.JoinTolerance ? endCut : JambAt(wall, type, to));

        // A return needs wall to turn in. A stretch cut short by a doorway or by a heavier wall
        // crossing it can be shorter than the layers that wrap, and the return would then fold
        // back through it, so such a stretch is cut straight across instead.
        cutFrom = Turns(type, cutFrom, to - from) ? cutFrom : cutFrom.Unwrapped();
        cutTo = Turns(type, cutTo, to - from) ? cutTo : cutTo.Unwrapped();

        return IsInsideOut(wall, type, cutFrom, cutTo) ? null : new WallSlice(from, to, cutFrom, cutTo);
    }

    /// <summary>Whether a stretch this long has room for the return this cut asks for.</summary>
    private static bool Turns(WallType type, WallCut cut, double length) =>
        cut.Wrapping == WallWrapping.None ||
        length >= 2 * (cut.Wrapping == WallWrapping.Interior
            ? type.Structure.InteriorWidth
            : type.Structure.ExteriorWidth);

    /// <summary>
    /// Every solid stretch of the wall, with its doors and windows taken out and any heavier
    /// wall crossing it cut through.
    /// </summary>
    public static IReadOnlyList<WallSlice> Solid(BimDocument document, Wall wall, WallType type) =>
        ModelCache.Of(document) is { } cache
            ? cache.Keep("solid slices", wall, type, WallJoins.TakingPartNow, () => SolidNow(document, wall, type))
            : SolidNow(document, wall, type);

    /// <summary>
    /// Every solid stretch of the wall a plan cutting it this high over its base goes through: the
    /// wall as built where the cut goes through all its doors and windows, else whole over a door
    /// the cut is above and under a window it is below.
    /// </summary>
    public static IReadOnlyList<WallSlice> SolidAt(BimDocument document, Wall wall, WallType type, double cut)
    {
        if (WallOpenings.CutsEveryOpening(document, wall, cut)) return Solid(document, wall, type);
        return ModelCache.Of(document) is { } cache
            ? cache.Keep($"solid slices at {cut:0.###}", wall, type, WallJoins.TakingPartNow, () => SolidNow(document, wall, type, cut))
            : SolidNow(document, wall, type, cut);
    }

    private static IReadOnlyList<WallSlice> SolidNow(BimDocument document, Wall wall, WallType type, double? cut = null)
    {
        var (startCut, endCut) = WallJoins.GetEndCuts(document, wall, type);

        // A heavier wall crossing it cuts through, and so does an architectural column engaged
        // in it: both are construction the wall stops against, and the wall's layers wrap at
        // the sides of either.
        var crossings = WallJoins.Crossings(document, wall, type)
            .Concat(ColumnJoins.Crossings(document, wall, type))
            .OrderBy(crossing => crossing.From)
            .ToList();

        var slices = new List<WallSlice>();

        void Add(double from, double to, WallCut? cutFrom, WallCut? cutTo)
        {
            if (Piece(wall, type, from, to, cutFrom, cutTo, startCut, endCut) is { } slice) slices.Add(slice);
        }

        foreach (var (from, to) in WallOpenings.GetSolidRuns(document, wall, cut))
        {
            var cursor = from;
            WallCut? cursorCut = null;

            foreach (var crossing in crossings.Where(c => c.To > from && c.From < to))
            {
                if (crossing.From > cursor) Add(cursor, crossing.From, cursorCut, crossing.Before);

                if (crossing.To > cursor)
                {
                    cursor = crossing.To;
                    cursorCut = crossing.After;
                }
            }

            if (cursor < to) Add(cursor, to, cursorCut, null);
        }

        return slices;
    }

    /// <summary>
    /// The solid stretches a plan cuts through at this height above the wall's base: every
    /// solid stretch - whole across a door or window the cut misses (round 227) - less wherever
    /// an edited profile does not reach the cut. Where it stops
    /// short the wall simply ends there, square across and unwrapped - it is not an opening.
    /// </summary>
    public static IReadOnlyList<WallSlice> InPlan(BimDocument document, Wall wall, WallType type, double cutHeight)
    {
        var solid = SolidAt(document, wall, type, cutHeight);
        if (WallProfile.Of(document, wall) is not { } profile) return solid;

        var runs = WallProfile.RunsAt(profile, cutHeight, wall.Length);
        var slices = new List<WallSlice>();

        foreach (var slice in solid)
        foreach (var (runFrom, runTo) in runs)
        {
            var from = Math.Max(slice.From, runFrom);
            var to = Math.Min(slice.To, runTo);
            if (to - from <= WallJoins.JoinTolerance) continue;

            var cutFrom = from > slice.From + WallJoins.JoinTolerance
                ? WallCut.Along(CrossCutAt(wall, type, from), wall, WallEndCondition.Free)
                : slice.CutFrom;
            var cutTo = to < slice.To - WallJoins.JoinTolerance
                ? WallCut.Along(CrossCutAt(wall, type, to), wall, WallEndCondition.Free)
                : slice.CutTo;

            if (!IsInsideOut(wall, type, cutFrom, cutTo)) slices.Add(new WallSlice(from, to, cutFrom, cutTo));
        }

        return slices;
    }

    /// <summary>
    /// Whether the two cuts have crossed, so that the stretch between them has no length left
    /// - or has turned over and would be drawn back to front.
    ///
    /// Measured on the wall's own two faces: an angled cut can leave the centreline looking
    /// fine while one face has already passed the other.
    /// </summary>
    private static bool IsInsideOut(Wall wall, WallType type, WallCut cutFrom, WallCut cutTo)
    {
        var half = type.Width / 2;
        var start = WallJoins.EndPoints(wall, type, half, -half, cutFrom, atStart: true);
        var end = WallJoins.EndPoints(wall, type, half, -half, cutTo, atStart: false);

        double Along(Point2D point) => wall.Locate(type.Structure, point).Along;

        // The two ends of each face, which must still run the right way along the wall.
        return Along(end[0]) - Along(start[0]) <= 0 || Along(end[^1]) - Along(start[^1]) <= 0;
    }
}
