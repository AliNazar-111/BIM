using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Sheets;

namespace BIMDesigner.Core.Views;

/// <summary>
/// Reflected ceiling plans (specification section 6.1): a storey seen looking up from where it is
/// cut - 2300 over its floor, unless set - as if in a mirror laid on the floor, so the same way
/// round as its floor plan. It shows the ceilings, each with its tile grid set out and its height,
/// what hangs from them and is fixed over the cut - the lights, the detectors, the sprinklers, the
/// grilles - and the walls cut high, solid over the doors. Floors, stairs, furniture and the
/// services run over the ceiling are left out.
///
/// It is one of its level's plan views, kept under its own index so it has its own settings: its
/// scale, its filters, its cut.
/// </summary>
public static class CeilingPlans
{
    /// <summary>A ceiling plan's index among its level's plan views: clear of the services plans' 1 to 3 and the area plans' 11 to 15.</summary>
    public const int Index = 40;

    /// <summary>The grid is drawn only where its tiles are at least this big, mm: a ceiling of mosaic is not set out tile by tile.</summary>
    public const double LeastModule = 100;

    private const double Tolerance = 1;

    /// <summary>A level's reflected ceiling plan.</summary>
    public static ViewReference View(Guid levelId) => ViewReference.FloorPlan(levelId) with { Index = Index };

    /// <summary>Whether a view is a reflected ceiling plan.</summary>
    public static bool Is(ViewReference view) => view.Kind == ViewKind.FloorPlan && view.Index == Index;

    /// <summary>What a ceiling plan is called: "Ground Floor Ceiling Plan".</summary>
    public static string Title(Level level) => $"{level.Name} Ceiling Plan";

    /// <summary>
    /// Whether a ceiling plan cut at this elevation shows an element. Its ceilings, every one
    /// whatever the cut - a bulkhead dropped under it is still a ceiling to set out - and the walls,
    /// columns and chimneys reaching up past the cut; the lights, alarms, detectors, sprinklers and
    /// grilles hung from the ceilings, and whatever else is fixed over the cut or reaches up through
    /// it; the rooms, the openings, the beams, the cavity barriers in the void; and every note. Not
    /// the floors, roofs, stairs, ramps and railings, the site, the foundations, the services run
    /// over the ceiling, the roofs' edges, nor what stands on the floor under the cut.
    /// </summary>
    public static bool Shows(BimDocument document, Element element, double cutElevation)
    {
        if (Phasing.IsAnnotation(element.Category)) return true;

        switch (element)
        {
            case Ceiling:
                return true;
            case Slab:
                return false;
            case Wall wall:
                return wall.GetBaseElevation(document) + wall.GetHeight(document) > cutElevation + Tolerance;
            case Component component:
                return ComponentShown(document, component, cutElevation);
        }

        return element.Category is not (BuiltInCategory.Floors or BuiltInCategory.Roofs or BuiltInCategory.Stairs or BuiltInCategory.Ramps
            or BuiltInCategory.Railings or BuiltInCategory.Topography or BuiltInCategory.Pads or BuiltInCategory.StructuralFoundations
            or BuiltInCategory.Ducts or BuiltInCategory.Pipes or BuiltInCategory.CableTrays or BuiltInCategory.PipeFittings
            or BuiltInCategory.Conduits or BuiltInCategory.Busways or BuiltInCategory.ConduitFittings or BuiltInCategory.BuswayFittings or BuiltInCategory.CableTrayFittings
            or BuiltInCategory.DuctFittings or BuiltInCategory.PipeAccessories or BuiltInCategory.Fascias or BuiltInCategory.Gutters
            or BuiltInCategory.RoofSoffits or BuiltInCategory.RoofWindows or BuiltInCategory.RoofDrains or BuiltInCategory.Downpipes
            or BuiltInCategory.SlabEdges or BuiltInCategory.Eaves or BuiltInCategory.Masses);
    }

    /// <summary>
    /// A fitting the ceiling plan shows: one hung from a ceiling, a grille, or one fixed over the
    /// cut or reaching up past it - an exit sign over a door, a tall cupboard. Not the planting,
    /// cars and people outside, however tall.
    /// </summary>
    private static bool ComponentShown(BimDocument document, Component component, double cutElevation)
    {
        if (document.FindType<ComponentType>(component.TypeId) is not { } type) return false;
        if (type.Kind is BuiltInCategory.Planting or BuiltInCategory.Parking or BuiltInCategory.Entourage) return false;
        if (ComponentModel.HangsFromCeiling(type) || type.Kind == BuiltInCategory.AirTerminals) return true;
        return ComponentHosting.BaseElevation(document, component, type) + type.Height > cutElevation + Tolerance;
    }

    /// <summary>
    /// The tiles a ceiling is laid in, as the module of its grid each way - the tile and the tee it
    /// sits in - along and across its longest edge; null where it is not tiled: plasterboard, a soffit.
    /// Read from the tiled layer nearest its underside.
    /// </summary>
    public static (double Along, double Across)? Module(BimDocument document, Ceiling ceiling)
    {
        if (document.FindType<SlabType>(ceiling.TypeId) is not { } type) return null;

        foreach (var layer in type.Structure.Layers.Reverse())
        {
            if (document.FindMaterial(layer.MaterialId) is not { Pattern: SurfacePattern.Tiles } material) continue;
            var along = material.UnitLength + material.JointWidth;
            var across = material.UnitHeight + material.JointWidth;
            if (along >= LeastModule && across >= LeastModule) return (along, across);
        }

        return null;
    }

    /// <summary>
    /// A tiled ceiling's grid, as the lines to draw: run along and across its longest edge, set out
    /// from its middle each way so the tiles cut at its edges are at least half a tile, and stopped
    /// at its outline and its holes. None for a ceiling that is not tiled.
    /// </summary>
    public static IReadOnlyList<(Point2D From, Point2D To)> GridLines(BimDocument document, Ceiling ceiling)
    {
        var outline = ceiling.Boundary;
        if (outline.Count < 3 || Module(document, ceiling) is not { } module) return Array.Empty<(Point2D, Point2D)>();

        // Square to the longest edge: the way a ceiling is set out from the wall it is seen along.
        var longest = Enumerable.Range(0, outline.Count)
            .Select(i => outline[(i + 1) % outline.Count] - outline[i])
            .OrderByDescending(edge => edge.Length).First();
        var along = longest.NormalisedOrDefault(Vector2D.UnitX);
        var across = along.PerpendicularLeft();

        var origin = outline[0];
        var us = outline.Select(point => (point - origin).Dot(along)).ToList();
        var vs = outline.Select(point => (point - origin).Dot(across)).ToList();
        var (uFrom, uTo, vFrom, vTo) = (us.Min(), us.Max(), vs.Min(), vs.Max());

        var lines = new List<(Point2D From, Point2D To)>();
        void Add(Point2D from, Point2D to)
        {
            IEnumerable<(Point2D From, Point2D To)> pieces = Polygon2D.Clip(from, to, outline, inside: true);
            foreach (var hole in ceiling.Holes)
                pieces = pieces.SelectMany(piece => Polygon2D.Clip(piece.From, piece.To, hole, inside: false)).ToList();
            lines.AddRange(pieces.Where(piece => piece.From.DistanceTo(piece.To) > Tolerance));
        }

        // The lines across the ceiling, spaced along it; then those along it, spaced across it.
        foreach (var u in SetOut(uFrom, uTo, module.Along))
            Add(origin + along * u + across * (vFrom - 1), origin + along * u + across * (vTo + 1));
        foreach (var v in SetOut(vFrom, vTo, module.Across))
            Add(origin + across * v + along * (uFrom - 1), origin + across * v + along * (uTo + 1));

        return lines;
    }

    /// <summary>
    /// Where a grid's lines fall across a width: a line on the middle, or a tile centred on it,
    /// whichever leaves the tiles cut at the two edges the bigger - at least half a tile, and the
    /// same at both. None on the edges themselves.
    /// </summary>
    public static IReadOnlyList<double> SetOut(double from, double to, double module)
    {
        var width = to - from;
        if (module <= 0 || width <= module) return Array.Empty<double>();

        var middle = (from + to) / 2;
        var edge = width / 2 % module;
        var start = edge < Tolerance || edge >= module / 2 - Tolerance ? middle : middle + module / 2;

        var first = start - Math.Floor((start - from) / module) * module;
        var lines = new List<double>();
        for (var at = first; at < to - Tolerance; at += module)
            if (at > from + Tolerance) lines.Add(at);
        return lines;
    }

    /// <summary>How high a ceiling's underside is over its own level, mm: what it is labelled.</summary>
    public static double HeightOf(BimDocument document, Ceiling ceiling) =>
        ceiling.GetBottomElevation(document) - (document.FindLevel(ceiling.LevelId)?.Elevation ?? 0);

    /// <summary>What a ceiling is labelled in a ceiling plan: its type mark, if it has one, and its height over the floor - "C4 2385 AFFL".</summary>
    public static string Label(BimDocument document, Ceiling ceiling)
    {
        var height = $"{Math.Round(HeightOf(document, ceiling)):0} AFFL";
        return document.FindType<SlabType>(ceiling.TypeId) is { TypeMark: { Length: > 0 } mark } ? $"{mark} {height}" : height;
    }
}
