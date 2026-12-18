using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// Upright pipes, ducts, conduits, trays and busways on the plans of the storeys they stand in, not only the one they are drawn from: a soil stack up through a block of flats is
/// on every floor's plan, for that floor's branches to join.
/// </summary>
public static class Risers
{
    /// <summary>The height over its floor a storey's plan is cut at: what comes down from the storey over it no lower than this is in its ceiling, not on its plan.</summary>
    private const double Cut = 1200;

    /// <summary>A level nearer another than this is a part of its storey - a slab's structural level, a landing - not one of its own.</summary>
    private const double Apart = 1000;

    /// <summary>
    /// Whether an upright run is on a level's plan: on its own level's; on that of each storey over it that any of it stands in; and on that of each under it that it comes down to
    /// the height the plan is cut at. One running along is on its own level's alone.
    /// </summary>
    public static bool ShownOn(BimDocument document, Element element, Guid levelId)
    {
        if (element.LevelId == levelId) return true;
        var (upright, ends) = element switch
        {
            Pipe pipe => (pipe.Upright, pipe.Upright ? pipe.Ends(document) : default),
            Duct duct => (duct.Upright, duct.Upright ? duct.Ends(document) : default),
            ElectricalRun run => (run.Upright, run.Upright ? run.Ends(document) : default),
            _ => (false, default)
        };
        if (!upright || document.FindLevel(levelId) is not { } level) return false;

        var (foot, top) = (Math.Min(ends.Start.Z, ends.End.Z), Math.Max(ends.Start.Z, ends.End.Z));
        var own = document.FindLevel(element.LevelId)?.Elevation ?? 0;
        if (Math.Abs(own - level.Elevation) < Apart || top <= level.Elevation + 1) return false;
        return own > level.Elevation ? foot <= level.Elevation + Cut : foot < Ceiling(document, level.Elevation) - 1;
    }

    /// <summary>Whether a height is within the storey standing on a level: from its floor to the next storey's.</summary>
    public static bool Within(BimDocument document, double height, double floor) => height >= floor - 1 && height < Ceiling(document, floor) - 1;

    private static double Ceiling(BimDocument document, double floor) =>
        document.Levels.Select(level => level.Elevation).Where(elevation => elevation >= floor + Apart).DefaultIfEmpty(double.PositiveInfinity).Min();
}
