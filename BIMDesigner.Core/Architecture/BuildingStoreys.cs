using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>A storey measured: its height to the storey over it and clear of that storey's floor, its gross and net floor areas and volume, whether it is above the ground, and whether the building is entered at it.</summary>
public sealed record StoreyFigures(Level Level, double GrossHeight, double? NetHeight, double GrossArea, double NetArea, double GrossVolume, bool? AboveGround, bool Entrance);

/// <summary>The building measured: its storeys, its height over the ground, its footprint, and its gross and net floor areas and volume, all its storeys'.</summary>
public sealed record BuildingFigures(int Storeys, double Height, double Footprint, double GrossArea, double NetArea, double GrossVolume, double? EaveHeight = null);

/// <summary>The site measured by its boundary: its area and perimeter, the area inside its setback, how much of it the building covers, and its floor area ratio.</summary>
public sealed record SiteFigures(PropertyLine Boundary, double Area, double Perimeter, double? Buildable, double Coverage, double FloorAreaRatio);

/// <summary>
/// The building's spatial structure as IFC has it - IfcSite, IfcBuilding, IfcBuildingStorey - and what each is measured as:
/// IFC4's Pset_BuildingStoreyCommon and Qto_BuildingStoreyBaseQuantities, Pset_BuildingCommon and Qto_BuildingBaseQuantities,
/// Pset_SiteCommon and Qto_SiteBaseQuantities. A level is a building storey unless it is marked as only a reference - the top of
/// a parapet, a ridge, a steel's top - whose elements belong to the storey it is in, the nearest storey at or under it.
/// A storey's gross area is its Gross External Area by the RICS Code of Measuring Practice (the area plans'), its net area its
/// rooms'; heights are to the next storey up.
/// </summary>
public static class BuildingStoreys
{
    /// <summary>The levels that are building storeys, lowest first.</summary>
    public static IReadOnlyList<Level> Storeys(BimDocument document) =>
        document.Levels.Where(level => level.BuildingStorey).OrderBy(level => level.Elevation).ToList();

    /// <summary>
    /// The storey a level's elements belong to: itself, if it is one; else the nearest storey under it - or, with none under it,
    /// the lowest over it; itself where no level is a storey.
    /// </summary>
    public static Level Host(BimDocument document, Level level)
    {
        if (level.BuildingStorey) return level;
        var storeys = Storeys(document);
        return storeys.LastOrDefault(storey => storey.Elevation <= level.Elevation + 1e-6) ?? storeys.FirstOrDefault() ?? level;
    }

    /// <summary>The storey over one, the next building storey up - none for the top one.</summary>
    public static Level? Above(BimDocument document, Level level) =>
        Storeys(document).FirstOrDefault(storey => storey.Elevation > level.Elevation + 1e-6);

    /// <summary>A storey's figures.</summary>
    public static StoreyFigures Figures(BimDocument document, Level storey)
    {
        var above = Above(document, storey);
        var levels = document.Levels.Where(level => Host(document, level) == storey).Select(level => level.Id).ToHashSet();

        // Its height: to the storey over it; the top one to the tops of its walls, or the usual storey height.
        var gross = above is not null
            ? above.Elevation - storey.Elevation
            : document.Walls.Where(wall => levels.Contains(wall.LevelId)).Select(wall => wall.GetTopElevation(document) - storey.Elevation)
                .Where(height => height > 0).DefaultIfEmpty(Levels.DefaultStoreyHeight).Max();

        // Clear of the floor over it: to the underside of the deepest floor whose top is the storey over.
        double? net = null;
        if (above is not null)
        {
            var bottoms = document.All<Floor>().Where(floor => floor.Boundary.Count >= 3 && Math.Abs(floor.GetTopElevation(document) - above.Elevation) < 1)
                .Select(floor => floor.GetBottomElevation(document)).ToList();
            if (bottoms.Count > 0) net = Math.Max(0, bottoms.Min() - storey.Elevation);
        }

        var grossArea = levels.Sum(level => AreaPlans.Measure(document, level, AreaScheme.GrossExternal).Area);
        var netArea = document.All<Room>().Where(room => levels.Contains(room.LevelId))
            .Select(room => room.GetBoundary(document)).Where(boundary => boundary.IsEnclosed).Sum(boundary => boundary.Area);

        // Above the ground: its floor at or over the ground floor's; under it, its whole height under the ground; else partly.
        var ground = Escape.Ground(document);
        bool? aboveGround = storey.Elevation >= ground - 1 ? true : storey.Elevation + gross <= ground + 1 ? false : null;

        // Entered at: a door in an outside wall, on a storey within a basement's depth of the ground.
        var entrance = Math.Abs(storey.Elevation - ground) <= Escape.Basement + 0.5
            && document.All<Door>().Any(door => levels.Contains(door.LevelId)
                && document.FindElement(door.HostWallId) is Wall wall && document.GetWallType(wall) is { Function: WallFunction.Exterior });

        return new StoreyFigures(storey, gross, net, grossArea, netArea, grossArea * gross, aboveGround, entrance);
    }

    /// <summary>
    /// The building's figures: the storeys with floor area to them, its height from the ground floor to its highest part - walls,
    /// roofs, chimneys - its footprint, and its storeys' areas and volume summed.
    /// </summary>
    public static BuildingFigures Building(BimDocument document)
    {
        var storeys = Storeys(document).Select(storey => Figures(document, storey)).ToList();
        var top = ModelMeshBuilder.Build(document, element => element is Wall or Slab or Chimney or Column or PolygonWall)
            .Select(mesh => mesh.Bounds()).Where(bounds => bounds is not null).Select(bounds => bounds!.Value.Max.Z).DefaultIfEmpty(Escape.Ground(document)).Max();
        // Its eaves: the lowest of its pitched roofs, over the ground.
        var eaves = ModelMeshBuilder.Build(document, element => element is Roof roof && roof.Form != RoofForm.Flat)
            .Select(mesh => mesh.Bounds()).Where(bounds => bounds is not null).Select(bounds => (double?)bounds!.Value.Min.Z).Min();
        return new BuildingFigures(storeys.Count(storey => storey.GrossArea > 0), Math.Max(0, top - Escape.Ground(document)), PropertyLines.Footprint(document),
            storeys.Sum(storey => storey.GrossArea), storeys.Sum(storey => storey.NetArea), storeys.Sum(storey => storey.GrossVolume),
            eaves is { } low ? Math.Max(0, low - Escape.Ground(document)) : null);
    }

    /// <summary>
    /// The site: the land inside the property line edged red for the planning application, or the one the building stands in, or
    /// the only one drawn - none without a property line round it.
    /// </summary>
    public static SiteFigures? Site(BimDocument document, BuildingFigures? building = null)
    {
        var lines = document.All<PropertyLine>().Where(line => line.Boundary.Count >= 3).ToList();
        var line = lines.FirstOrDefault(each => each.Planning == PlanningEdge.ApplicationSite)
                   ?? lines.FirstOrDefault(each => PropertyLines.Holds(document, each))
                   ?? (lines.Count == 1 ? lines[0] : null);
        if (line is null) return null;

        var area = Polygon2D.Area(line.Boundary);
        var setback = PropertyLines.SetbackLine(line);
        var gross = (building ?? Building(document)).GrossArea;
        return new SiteFigures(line, area, Polygon2D.Perimeter(line.Boundary), setback.Count >= 3 ? Polygon2D.Area(setback) : null,
            PropertyLines.Coverage(document, line), area > 0 && !PropertyLines.Elsewhere(document, line) ? gross / area : 0);
    }

    /// <summary>
    /// A height as a level is labelled: signed metres from the project's 0 - "+3.000" - or, with levels shown above datum, from
    /// the sea: the site's altitude added, "+15.500 AOD" (above Ordnance Datum) in England, "AMSL" (above mean sea level) in the US.
    /// </summary>
    public static string Elevation(BimDocument document, double millimetres)
    {
        var project = document.ProjectInformation;
        if (!project.LevelsAboveDatum) return Units.Elevation(millimetres);
        return $"{Units.Elevation(millimetres + project.SiteAltitude * 1000)} {(project.ClearanceStandard.IsUs() ? "AMSL" : "AOD")}";
    }
}
