using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Architecture;

/// <summary>
/// Outside the building: trees and shrubs near it, and parking bays.
///
/// A tree draws water from round it, and a clay soil it dries shrinks under a foundation: NHBC
/// Standards 4.2 put a tree's zone of influence at 1.25 times its mature height for a high water
/// demand species, 0.75 for a moderate one and 0.5 for a low one (Table 3) - foundations within it
/// go deeper (Tables 4 and 5) - and shrubs over 1.8 m at 0.75 times theirs (Table 6). A tree kept
/// on the site has its roots kept clear of the building: BS 5837's root protection area, 12 times
/// its stem's diameter round it, 15 m at most - in the US, the critical root zone, 1 ft for each
/// inch of trunk.
///
/// A parking bay: Approved Document M's 2.4 x 4.8, level or gently sloping - 1 in 20 at most -
/// capable of widening to 3.3 m (M4(2) 2.12); an accessible one 1.2 m wider and longer, to one
/// side and behind, and level - 1 in 60 (M4(3) 3.12); in the US an accessible space 96 in with a
/// 60 in aisle, 1 in 48 at most (ADA 502).
///
/// A block of flats' communal parking (round 165): its bays not a house's own, so not asked to widen to 3.3 m (2.12a is the private
/// curtilage's); under M4(2) the bay nearest the principal communal entrance with a clear access zone 900 wide to one side (2.12b) - an
/// accessible bay has its own; under M4(3) a wheelchair user's bay 1200 clear to both sides, its own zone on one and on the other a strip
/// clear of walls, other bays and what stands there, or another such bay's zone, shared (3.12b and its Note). A wheelchair user's bay with
/// 2200 clear over it - under a carport, an undercroft or a storey's floor (3.12d); and where a wheelchair user dwelling has parking, one bay
/// at least a wheelchair user's (3.12a, b), said on the first.
///
/// Not done: the dropped kerb (2.12b, 2.13d, 3.13d) and drop-off points (2.13, 3.13), there being no such elements; the bay "close to" the
/// communal entrance taken as the nearest, its distance not judged; each core's or lift core's own bay where a block has more than one; the
/// step-free way from a bay to the dwelling's entrance (2.12c); a carport's or garage's bay (2.12a) told from one in the open.
/// </summary>
public static class Outside
{
    /// <summary>How many times its mature height round a tree a clay soil is dried, by how much water it draws (NHBC Table 3).</summary>
    public static double ZoneFactor(TreeWaterDemand demand) => demand switch
    {
        TreeWaterDemand.Low => 0.5,
        TreeWaterDemand.Moderate => 0.75,
        _ => 1.25
    };

    /// <summary>A tree's root protection area's radius: 12 times its stem's diameter, 15 m at most; none where its stem is not known.</summary>
    public static double RootProtection(ComponentType type) => Math.Min(12 * type.StemDiameter, 15000);

    /// <summary>How far a point is from the nearest wall on a storey, its face; null where there is none.</summary>
    public static double? FromBuilding(BimDocument document, Guid levelId, Point2D at) =>
        document.Walls
            .Where(wall => wall.LevelId == levelId && document.GetWallType(wall) is { } type && type.Structure.TotalWidth > 0 && wall.Length > 1)
            .Select(wall => (double?)Math.Max(0, Line2D.DistanceFromSegment(at, wall.Start, wall.End) - document.GetWallType(wall)!.Structure.TotalWidth / 2))
            .Min();

    /// <summary>A circle round a point, as an outline in plan.</summary>
    private static IReadOnlyList<Point2D> Circle(Point2D centre, double radius) =>
        new ComponentModel.Frame(centre, Vector2D.UnitX, 0).Ellipse(-radius, radius, -radius, radius, 48);

    /// <summary>What is wrong with where a tree, a shrub or a parking bay is, as the project's standard asks.</summary>
    public static IReadOnlyList<PlacementProblem> Problems(BimDocument document, Component piece, ClearanceStandard standard)
    {
        if (document.FindType<ComponentType>(piece.TypeId) is not { } type) return Array.Empty<PlacementProblem>();

        var us = standard.IsUs();
        var problems = new List<PlacementProblem>();
        switch (type.Form)
        {
            case ComponentForm.Tree or ComponentForm.Conifer or ComponentForm.Shrub when FromBuilding(document, piece.LevelId, piece.Location) is { } apart:
            {
                var shrub = type.Form == ComponentForm.Shrub;
                if (!us && (!shrub || type.Height > 1800 + 0.5))
                {
                    var zone = (shrub ? 0.75 : ZoneFactor(type.WaterDemand)) * type.Height;
                    var demand = type.WaterDemand == TreeWaterDemand.Unknown ? "high (as one of no named species is taken)" : EnumText.Humanise(type.WaterDemand).ToLowerInvariant();
                    if (apart < zone - 0.5)
                        problems.Add(new PlacementProblem(piece, $"it is {Units.Metres(apart, "0.0")} from the building, inside the {Units.Metres(zone, "0.0")} round it its roots may dry a clay soil.",
                            shrub
                                ? "NHBC Standards 4.2 (Table 6) keep a shrub over 1.8 m tall 0.75 times its mature height from foundations not taken deeper."
                                : $"NHBC Standards 4.2 put a {demand} water demand tree's zone of influence at {ZoneFactor(type.WaterDemand)} times its mature height (Table 3): foundations inside it on a shrinkable clay go deeper (Tables 4 and 5), an engineer's design past 2.5 m.",
                            Circle(piece.Location, zone)));
                }

                // A tree kept on the site: its roots kept clear of the building.
                if (!shrub && piece.PhaseCreated == DesignPhase.Existing && type.StemDiameter > 0 && RootProtection(type) is var root && apart < root - 0.5)
                    problems.Add(new PlacementProblem(piece, $"it is {Units.Metres(apart, "0.0")} from the building, inside its {Units.Metres(root, "0.0")} root protection area.",
                        us
                            ? "Keep building out of a kept tree's critical root zone: 1 ft for each inch of its trunk's diameter - 12 times it."
                            : "BS 5837 keeps building out of a kept tree's root protection area: a circle 12 times its stem's diameter, 15 m at most.",
                        Circle(piece.Location, root)));
                break;
            }

            case ComponentForm.ParkingBay or ComponentForm.AccessibleParkingBay:
            {
                var accessible = type.Form == ComponentForm.AccessibleParkingBay;
                var footprint = ComponentModel.Footprint(type, ComponentModel.FrameOf(piece, 0));

                // A building other than a dwelling's: Approved Document M Volume 2 (1.18, round 123).
                if (!us && !Domestic.Rules(document))
                {
                    problems.AddRange(Volume2Bay(document, piece, type, accessible, footprint));
                    break;
                }

                // A visitable dwelling's: M4(1) asks nothing of a parking bay - the approach from it only (1.2, round 148).
                if (standard == ClearanceStandard.ApprovedDocumentM1) break;

                // Its size.
                var (wide, deep, sizeRule) = (accessible, us) switch
                {
                    (true, true) => (3962.0, 0.0, $"ADA 502.2 asks for an accessible space 96 in{Units.MetricAside("2438")} wide with a 60 in{Units.MetricAside("1524")} aisle beside it."),
                    (true, false) => (3600.0, 6000.0, "Approved Document M (M4(3) 3.12) asks for a 2.4 x 4.8 m bay with 1.2 m to one side and behind it - 3.6 x 6.0 m."),
                    (false, false) => (2400.0, 4800.0, "Approved Document M's standard parking bay is 2.4 x 4.8 m."),
                    _ => (0.0, 0.0, string.Empty)
                };
                if (type.Width < wide - 0.5 || type.Depth < deep - 0.5)
                    problems.Add(new PlacementProblem(piece, $"at {(Units.Imperial ? Units.FeetAndInches(type.Width) : $"{type.Width / 1000:0.00}")} x {Units.Metres(type.Depth, "0.00")} it is too small.", sizeRule, footprint));

                // How steep the ground under it is, along it and across it.
                var frame = ComponentModel.FrameOf(piece, 0);
                double? Ground(double across, double forward) => Terrains.GroundAt(document, frame.Plan(across, forward));
                var (halfW, halfD) = (type.Width / 2, type.Depth / 2);
                if (Ground(0, -halfD) is { } back && Ground(0, halfD) is { } front && Ground(-halfW, 0) is { } left && Ground(halfW, 0) is { } right)
                {
                    var steepest = Math.Max(Math.Abs(front - back) / type.Depth, Math.Abs(right - left) / type.Width);
                    var (most, slopeRule) = (accessible, us) switch
                    {
                        (true, true) => (1 / 48.0, "ADA 502.4 asks for an accessible space no steeper than 1 in 48 any way."),
                        (true, false) => (1 / 60.0, "Approved Document M (M4(3) 3.12) asks for an accessible bay to be level - 1 in 60 at most."),
                        (false, false) => (1 / 20.0, "Approved Document M (M4(2) 2.12d) asks for a bay level or gently sloping - 1 in 20 at most."),
                        _ => (double.MaxValue, string.Empty)
                    };
                    if (steepest > most + 1e-6)
                        problems.Add(new PlacementProblem(piece, $"the ground under it falls 1 in {1 / steepest:0}.", slopeRule, footprint));
                }

                // A block of flats' communal bays (2.12b, 3.12b, round 165); a wheelchair user's bay's headroom (3.12d); one bay a wheelchair user's.
                var block = !us && Entrances.Block(document);
                if (block) problems.AddRange(Communal(document, piece, type, accessible, standard, footprint));
                if (!us && accessible && standard == ClearanceStandard.ApprovedDocumentM3 && Headroom(document, piece) is { } head && head < 2200 - 0.5)
                    problems.Add(new PlacementProblem(piece, $"{head:0} is clear over it.",
                        "Approved Document M (M4(3) 3.12d) asks a wheelchair user's parking space 2200 clear headroom - under a carport, an undercroft or the floor of a storey over it.", footprint));
                if (!us && !accessible && standard == ClearanceStandard.ApprovedDocumentM3 && Domestic.Rules(document)
                    && Bays(document) is var bays && bays.All(bay => document.FindType<ComponentType>(bay.TypeId)?.Form == ComponentForm.ParkingBay)
                    && ReferenceEquals(bays.OrderBy(bay => bay.Id).First(), piece))
                    problems.Add(new PlacementProblem(piece, $"none of the {bays.Count} parking bay{(bays.Count == 1 ? string.Empty : "s")} is a wheelchair user's.",
                        "Approved Document M (M4(3) 3.12a, b) asks a wheelchair user dwelling's parking space to be a standard bay with 1200 clear to one side and behind it in its own curtilage, to both sides in a communal parking area - the Parking Bay - Accessible 3600 x 6000.", footprint));

                // An ordinary bay in the UK, capable of widening to 3.3 m: a 900 strip beside it free of walls - a house's own, not a block's (2.12a).
                if (!accessible && !us && !block && type.Width < 3300 - 0.5)
                {
                    var walls = document.Walls
                        .Where(wall => wall.LevelId == piece.LevelId && document.GetWallType(wall) is { } t && t.Structure.TotalWidth > 0)
                        .Select(wall => CurtainGeometry.Band(wall, document.GetWallType(wall)!, 0, wall.Length, document.GetWallType(wall)!.Structure.TotalWidth / 2, -document.GetWallType(wall)!.Structure.TotalWidth / 2))
                        .ToList();
                    var widen = 3300 - type.Width;
                    bool Free(IReadOnlyList<Point2D> strip) => walls.All(wall => PolygonBoolean.Combine(strip, wall, BooleanOperation.Intersection).Sum(region => region.Area) <= 100 * 100);
                    if (!Free(frame.Outline(-halfW - widen, -halfW, -halfD, halfD)) && !Free(frame.Outline(halfW, halfW + widen, -halfD, halfD)))
                        problems.Add(new PlacementProblem(piece, "a wall either side of it stops it being widened to 3.3 m.",
                            "Approved Document M (M4(2) 2.12a) asks for a bay capable of widening to 3.3 m.", footprint));
                }

                break;
            }
        }

        return problems;
    }

    /// <summary>The parking bays in the model, standard and accessible.</summary>
    private static List<Component> Bays(BimDocument document) =>
        document.All<Component>().Where(each => document.FindType<ComponentType>(each.TypeId)?.Form is ComponentForm.ParkingBay or ComponentForm.AccessibleParkingBay).ToList();

    /// <summary>
    /// A block of flats' communal bay (round 165): under M4(2), the bay nearest the principal communal entrance clear 900 wide to one side
    /// (2.12b); under M4(3), a wheelchair user's bay 1200 clear on the side its own zone is not, or sharing the zone of another beside it (3.12b).
    /// </summary>
    private static IEnumerable<PlacementProblem> Communal(BimDocument document, Component piece, ComponentType type, bool accessible, ClearanceStandard standard, IReadOnlyList<Point2D> footprint)
    {
        var frame = ComponentModel.FrameOf(piece, 0);
        var (halfW, halfD) = (type.Width / 2, type.Depth / 2);
        if (standard == ClearanceStandard.ApprovedDocumentM && !accessible && Entrances.CommunalEntrance(document) is { } entrance
            && document.Find<Wall>(entrance.HostWallId) is { } wall && document.GetWallType(wall) is { } wallType)
        {
            var door = wall.PointAt(wallType.Structure, entrance.DistanceAlongWall, 0);
            var nearest = Bays(document).Where(bay => bay.LevelId == piece.LevelId).OrderBy(bay => bay.Location.DistanceTo(door)).FirstOrDefault();
            if (nearest == piece && !Free(document, piece, frame.Outline(-halfW - 900, -halfW, -halfD, halfD)) && !Free(document, piece, frame.Outline(halfW, halfW + 900, -halfD, halfD)))
                yield return new PlacementProblem(piece, "it is the bay nearest the communal entrance, and neither side of it is clear 900 wide - a wall, another bay or something standing there.",
                    "Approved Document M (M4(2) 2.12b) asks communal parking to a block of flats for a standard bay close to the communal entrance with a clear access zone 900 wide to one side - an accessible bay has its own - and a dropped kerb.", footprint);
        }

        if (standard == ClearanceStandard.ApprovedDocumentM3 && accessible)
        {
            var (side, rear) = ComponentModel.AccessibleBayOf(type);
            var strip = frame.Outline(-halfW - 1200, -halfW, -halfD + rear, halfD);
            if (!Free(document, piece, strip))
                yield return new PlacementProblem(piece, $"its own zone is on one side; on the other there is not 1200 clear{(side < 1200 - 0.5 ? $", and its own is {side:0}" : string.Empty)}.",
                    "Approved Document M (M4(3) 3.12b) asks a wheelchair user's bay in a communal parking area for a clear access zone 1200 wide to both sides - one may be shared with the bay beside it.", strip);
            else if (side < 1200 - 0.5)
                yield return new PlacementProblem(piece, $"its own zone beside it is {side:0} wide.",
                    "Approved Document M (M4(3) 3.12b) asks a wheelchair user's bay in a communal parking area for a clear access zone 1200 wide to both sides.", footprint);
        }
    }

    /// <summary>
    /// Whether a strip beside a bay is clear: of walls, of other bays - another accessible bay's own zone may be shared - and of anything else
    /// standing there; a painted marking does not count.
    /// </summary>
    private static bool Free(BimDocument document, Component piece, IReadOnlyList<Point2D> strip)
    {
        bool Into(IReadOnlyList<Point2D> shape) => shape.Count >= 3 && PolygonBoolean.Combine(strip, shape, BooleanOperation.Intersection).Sum(region => region.Area) > 100 * 100;
        foreach (var wall in document.Walls.Where(wall => wall.LevelId == piece.LevelId && document.GetWallType(wall) is { } t && t.Structure.TotalWidth > 0))
        {
            var width = document.GetWallType(wall)!.Structure.TotalWidth;
            if (Into(CurtainGeometry.Band(wall, document.GetWallType(wall)!, 0, wall.Length, width / 2, -width / 2))) return false;
        }

        foreach (var other in document.All<Component>().Where(other => other != piece && other.LevelId == piece.LevelId))
        {
            if (document.FindType<ComponentType>(other.TypeId) is not { } otherType) continue;
            var frame = ComponentModel.FrameOf(other, 0);
            var (halfW, halfD) = (otherType.Width / 2, otherType.Depth / 2);
            switch (otherType.Form)
            {
                case ComponentForm.ParkingBay:
                    if (Into(ComponentModel.Footprint(otherType, frame))) return false;
                    break;
                case ComponentForm.AccessibleParkingBay:
                    var (side, rear) = ComponentModel.AccessibleBayOf(otherType);
                    if (Into(frame.Outline(-halfW, halfW - side, -halfD + rear, halfD))) return false;
                    break;
                default:
                    if (otherType.Height > 50 && Into(ComponentModel.Footprint(otherType, frame))) return false;
                    break;
            }
        }

        return true;
    }

    /// <summary>The clear height over a bay - to the underside of the lowest roof or floor over its middle above the ground there - mm; none where nothing is over it.</summary>
    private static double? Headroom(BimDocument document, Component piece)
    {
        var ground = Terrains.GroundAt(document, piece.Location) ?? document.FindLevel(piece.LevelId)?.Elevation ?? 0;
        double? lowest = null;
        foreach (var slab in document.All<Slab>().Where(slab => slab is Roof or Floor && slab.Boundary.Count >= 3))
        {
            if (!slab.Contains(piece.Location) && !Polygon2D.Contains(slab.Boundary, piece.Location)) continue;
            var under = slab.GetBottomElevation(document) - ground;
            if (under > 100 && (lowest is null || under < lowest)) lowest = under;
        }

        return lowest;
    }

    /// <summary>
    /// A parking bay of a building other than a dwelling (Approved Document M Volume 2, 1.18, round 123): one bay at least designated for
    /// disabled people where there is parking - said on the first bay, by its mark; such a bay 2.4 x 4.8 m with its 1.2 m accessibility zone
    /// beside it and 1.2 m safety zone behind, 3.6 x 6.0 m, on level ground, 1:60 at most. An ordinary bay's size is BS 8300's, not read here.
    /// </summary>
    private static IEnumerable<PlacementProblem> Volume2Bay(BimDocument document, Component piece, ComponentType type, bool accessible, IReadOnlyList<Point2D> footprint)
    {
        if (!accessible)
        {
            var bays = document.All<Component>().Where(each => document.FindType<ComponentType>(each.TypeId)?.Form is ComponentForm.ParkingBay or ComponentForm.AccessibleParkingBay).ToList();
            if (bays.All(each => document.FindType<ComponentType>(each.TypeId)?.Form == ComponentForm.ParkingBay)
                && ReferenceEquals(bays.OrderBy(each => each.Id).First(), piece))
                yield return new PlacementProblem(piece, $"none of the {bays.Count} parking bay{(bays.Count == 1 ? "" : "s")} is designated for disabled people.",
                    "Approved Document M Volume 2 (1.18a) asks at least one parking bay designated for disabled people, on firm and level ground as close as feasible to the principal entrance.", footprint);
            yield break;
        }

        if (type.Width < 3600 - 0.5 || type.Depth < 6000 - 0.5)
            yield return new PlacementProblem(piece, $"at {type.Width / 1000:0.00} x {Units.Metres(type.Depth, "0.00")} it is too small.",
                "Approved Document M Volume 2 (1.18b, Diagram 2) asks a bay designated for disabled people 2.4 x 4.8 m with a 1.2 m accessibility zone beside it and a 1.2 m safety zone on the vehicle side - 3.6 x 6.0 m.", footprint);

        var frame = ComponentModel.FrameOf(piece, 0);
        double? Ground(double across, double forward) => Terrains.GroundAt(document, frame.Plan(across, forward));
        var (halfW, halfD) = (type.Width / 2, type.Depth / 2);
        if (Ground(0, -halfD) is { } back && Ground(0, halfD) is { } front && Ground(-halfW, 0) is { } left && Ground(halfW, 0) is { } right)
        {
            var steepest = Math.Max(Math.Abs(front - back) / type.Depth, Math.Abs(right - left) / type.Width);
            if (steepest > 1 / 60.0 + 1e-6)
                yield return new PlacementProblem(piece, $"the ground under it falls 1 in {1 / steepest:0}.",
                    "Approved Document M Volume 2 (1.18a) asks a bay designated for disabled people on firm and level ground - 1 in 60 at most.", footprint);
        }
    }

    /// <summary>Every tree's, shrub's and bay's problems on a storey, as warnings among the clearances.</summary>
    public static IReadOnlyList<BlockedClearance> Blocked(BimDocument document, Guid levelId, ClearanceStandard standard) =>
        document.All<Component>()
            .Where(piece => piece.LevelId == levelId)
            .SelectMany(piece => Problems(document, piece, standard)
                .Select(problem => new BlockedClearance(new ClearanceZone(piece, "its place", problem.Outline, problem.Rule), string.Empty,
                    document.FindType<ComponentType>(piece.TypeId)?.Name ?? "A piece", problem.Said)))
            .ToList();
}
