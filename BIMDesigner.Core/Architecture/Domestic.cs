using BIMDesigner.Core.Documents;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Which rules reach a room: the ones for homes - Approved Document B Volume 1 and BS 5839-6's smoke alarms, Approved Document F Volume 1's
/// extract and purge, Approved Document J's carbon monoxide alarms (2.34, 3.43: a combustion appliance "installed in a dwelling"), M4(2) and
/// M4(3), Approved Document L Volume 1's limiting U-values - or, in a building other than a dwelling, those of the second volumes.
///
/// A house or a block of flats is judged as homes throughout, as before; in a building of any other use, a room named into a dwelling - a flat
/// over a shop - is judged as a home, and every other room by the rules for buildings other than dwellings. In the US the IRC's dwelling rules
/// reach everything.
/// </summary>
public static class Domestic
{
    /// <summary>
    /// Whether SAP and the Future Homes Standard have homes in the building to rate: a house, a block of flats, or the flats named in a building of another
    /// use (round 249). A care home's or a student hall's units are not dwellings but rooms for residential purposes, Approved Document L Volume 2's.
    /// </summary>
    public static bool HasHomes(BimDocument document) => Rules(document) || Energy.Overheating.Residences(document) is null && Dwellings.Named(document).Count > 0;

    /// <summary>
    /// Why the ratings and guides for new homes - SAP and the Future Homes Standard, Part O's overheating, the Home User Guide - are not for a project: a
    /// building other than a house or flats, rated by SBEM under Approved Document L Volume 2, which is not done here; null for homes (2026-12-04 audit:
    /// an office or a shop was rated by SAP).
    /// </summary>
    public static string? NotHomes(BimDocument document)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs() || FireDesign.UseOf(document) is BuildingUse.House or BuildingUse.Flats) return null;
        var what = Article(document.ProjectInformation.BuildingType);
        if (HasHomes(document))
            return $"The Home User Guide is for a home, and this is {what}, which Approved Document L Volume 2 has rated by SBEM - not done here. "
                   + "SAP, the Future Homes Standard and Part O do reach its flats: each is rated and checked by itself (Energy Rating).";

        // Part O reaches a care home's or a student hall's residential units (Table 0.1).
        if (Energy.Overheating.Residences(document) is { } residences && Energy.Overheating.Units(document).Count > 0)
            return $"SAP, the Future Homes Standard and the Home User Guide are for new homes; this is {what}, which Approved Document L Volume 2 has rated by SBEM - not done here. "
                   + $"Part O does reach it, a {residences} building by Approved Document O's Table 0.1: each residential unit and shared communal room is checked by itself.";
        return $"SAP, the Future Homes Standard, Part O's overheating check and the Home User Guide are for new homes; this is {what}, "
               + "which Approved Document L Volume 2 has rated by SBEM - not done here.";
    }

    /// <summary>What a building is, as a sentence says it: "an office", "a shop", "a building other than a dwelling".</summary>
    private static string Article(string type)
    {
        var said = type.Trim().ToLowerInvariant();
        return said.Length == 0 ? "a building other than a dwelling" : $"{("aeiou".Contains(said[0]) ? "an" : "a")} {said}";
    }

    /// <summary>Whether the rules for homes reach a room - or, given none, the building as a whole.</summary>
    public static bool Rules(BimDocument document, Room? room = null) =>
        document.ProjectInformation.ClearanceStandard.IsUs()
        || FireDesign.UseOf(document) is BuildingUse.House or BuildingUse.Flats
        || room is not null && Dwellings.Of(room).Length > 0;

    /// <summary>
    /// Whether a room is a home's, in the US as in England: a house's or a block of flats', or one named into a dwelling in a building of another use.
    /// The IRC's rules reach every US room (Rules), but its smoke alarms are a home's: an office has a fire alarm system (round 250).
    /// </summary>
    public static bool Home(BimDocument document, Room? room) =>
        FireDesign.UseOf(document) is BuildingUse.House or BuildingUse.Flats || room is not null && Dwellings.Of(room).Length > 0;

    /// <summary>Whether the rules for homes reach a fitting: those of the room it stands in.</summary>
    public static bool Rules(BimDocument document, Component piece) =>
        Rules(document, RoomsOf.Containing(document, piece.LevelId, piece.Location));

    /// <summary>Whether the rules for homes reach something between rooms - a wall, a door, a window: a home's where either side is a home.</summary>
    public static bool Rules(BimDocument document, Room? one, Room? other) =>
        Rules(document) || one is not null && Rules(document, one) || other is not null && Rules(document, other);

    /// <summary>Whether the rules for homes reach a door or a window: those of the rooms either side of its wall where it is.</summary>
    public static bool Rules(BimDocument document, Opening opening)
    {
        if (Rules(document)) return true;
        if (document.Find<Wall>(opening.HostWallId) is not { } wall || document.GetWallType(wall) is not { } type) return false;
        var reach = type.Structure.TotalWidth / 2 + 150;
        return new[] { reach, -reach }.Any(side =>
            RoomsOf.Containing(document, wall.LevelId, wall.PointAt(type.Structure, opening.DistanceAlongWall, side)) is { } room && Rules(document, room));
    }
}
