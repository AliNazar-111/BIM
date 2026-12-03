namespace BIMDesigner.Core.Architecture;

/// <summary>
/// What a type's Fire Rating says (round 183). A period - "30 min", "30 min (FD30S)", "1 hr", "REI 120" - for what is built to resist fire. For what is not -
/// an ordinary door or window, curtain walling, a stair's or a ramp's flight (which Approved Document B's Appendix A does not count an element of structure),
/// a roof covering on its rafters, a wall no tested assembly or published table rates - that it is not rated, in so many words. Blank says nothing at all:
/// a rating not known, which whoever reads the IFC cannot tell from none.
/// </summary>
public static class FireRatings
{
    /// <summary>What a type not built to resist fire says.</summary>
    public const string NotRated = "Not rated";

    private static readonly int[] Periods = { 30, 60, 90, 120, 180, 240 };

    /// <summary>Whether a rating says anything - a period, or that there is none.</summary>
    public static bool Said(string? rating) => !string.IsNullOrWhiteSpace(rating);

    /// <summary>Whether a rating says that there is none: said, with no period in it.</summary>
    public static bool IsNotRated(string? rating) => Said(rating) && Doors.FireMinutes(rating!) == 0;

    /// <summary>A period as the library writes it: "120 min".</summary>
    public static string Minutes(int minutes) => $"{minutes} min";

    /// <summary>
    /// The longest period BS EN 1992-1-2 Table 5.4 gives a loadbearing concrete wall so thick, mm, with its bars so far in - the axis distance to their centres, mm -
    /// loaded in fire to 0.7 of what it carries cold or to 0.35, exposed to fire on one side or both; none where it is short of the table's 30 minutes.
    /// </summary>
    public static int ConcreteWall(double thickness, double axis, bool heavilyLoaded, bool bothSides) =>
        Periods.Where(minutes => ConcreteFire.Wall(minutes, heavilyLoaded, bothSides) is var (least, wanted) && thickness >= least - 1e-6 && axis >= wanted - 1e-6)
            .DefaultIfEmpty(0).Max();
}
