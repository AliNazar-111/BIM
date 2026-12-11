using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Sheets;

namespace BIMDesigner.Core.Views;

/// <summary>How a plan meets an opening in a wall it cuts: through it, over its head, or under its sill.</summary>
public enum OpeningCut
{
    /// <summary>The cut goes through it: the wall is open there, and the door or window drawn in the gap.</summary>
    Cut,

    /// <summary>The cut is over its head - a door's, under a ceiling plan's cut: the wall is cut solid over it.</summary>
    Below,

    /// <summary>The cut is under its sill - a high window's: the wall is cut solid under it, and it is seen overhead.</summary>
    Above
}

/// <summary>
/// Where each plan view cuts its storey (specification section 6.1, the view range): a floor plan
/// at 1200 over its floor, a reflected ceiling plan at 2300 - over the doors' heads and under the
/// ceilings - unless the view is set to cut somewhere else. What the cut goes through is drawn cut;
/// what is under it is seen from above; what is over it is overhead - or, in a ceiling plan, is
/// what is seen looking up.
///
/// The cut belongs to the view: raising it on the ground floor plan, to cut through a row of high
/// windows, does not move it on the first floor's, nor on a sheet's other plans. A callout is cut
/// where the plan it is drawn on is.
/// </summary>
public static class ViewRanges
{
    /// <summary>Where a floor plan cuts, over its floor, unless set: the height drawings have long been cut at.</summary>
    public const double FloorPlanCut = 1200;

    /// <summary>Where a reflected ceiling plan cuts, over its floor, unless set: over a 2100 door head, under a 2400 ceiling.</summary>
    public const double CeilingPlanCut = 2300;

    /// <summary>The lowest a plan can be cut, over its floor.</summary>
    public const double Lowest = 100;

    /// <summary>How close to a sill or a head a cut is taken as at it, mm.</summary>
    private const double Tolerance = 1;

    /// <summary>The plan a view is cut as: a callout's is the plan it is drawn on.</summary>
    public static ViewReference PlanOf(BimDocument document, ViewReference view) =>
        view.Kind == ViewKind.Callout && document.FindElement(view.TargetId) is Callout callout ? callout.Parent : view;

    /// <summary>Whether a view is a plan - a floor, services, area or ceiling plan, or a callout on one - and so has a cut height.</summary>
    public static bool HasCut(BimDocument document, ViewReference view) => PlanOf(document, view).Kind == ViewKind.FloorPlan;

    /// <summary>Where a plan cuts when nobody has set it: a ceiling plan's 2300, any other's 1200.</summary>
    public static double DefaultOf(ViewReference plan) => CeilingPlans.Is(plan) ? CeilingPlanCut : FloorPlanCut;

    /// <summary>How high over its floor a view cuts: as set on its plan, else its plan's default.</summary>
    public static double CutOf(BimDocument document, ViewReference view)
    {
        var plan = PlanOf(document, view);
        return document.ViewSettings.CutHeightSet(plan) ?? DefaultOf(plan);
    }

    /// <summary>Where a view cuts, as an elevation: its level's elevation and its cut over it.</summary>
    public static double CutElevationOf(BimDocument document, ViewReference view)
    {
        var plan = PlanOf(document, view);
        return (document.FindLevel(plan.TargetId)?.Elevation ?? 0) + CutOf(document, view);
    }

    /// <summary>
    /// Why a plan cannot be cut this high over its floor, or null where it can: it is cut at least
    /// 100 over its floor, and under the storey above - a cut through the floor above is that
    /// storey's plan, not this one's.
    /// </summary>
    public static string? Refusal(BimDocument document, ViewReference view, double height)
    {
        var plan = PlanOf(document, view);
        if (plan.Kind != ViewKind.FloorPlan || document.FindLevel(plan.TargetId) is not { } level) return "Only a plan is cut at a height.";
        if (!double.IsFinite(height) || height < Lowest) return $"A plan is cut at least {Lowest:0} mm over its floor.";
        if (Levels.Above(document, level.Id) is { } above && height >= above.Elevation - level.Elevation)
            return $"{level.Name} is cut under {above.Name}, less than {above.Elevation - level.Elevation:0} mm over its floor.";
        return null;
    }

    /// <summary>How a cut this high over a wall's base meets an opening with this sill and height over the same base.</summary>
    public static OpeningCut Classify(double sill, double height, double cut) =>
        cut <= sill + Tolerance ? OpeningCut.Above
        : cut >= sill + height - Tolerance ? OpeningCut.Below
        : OpeningCut.Cut;
}
