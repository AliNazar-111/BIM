using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// Where a pipe or duct passes through a wall or a floor: what it passes, where, how big a hole it
/// needs - round or square, the service's size and the gap round it - whether the wall or floor
/// separates compartments and how long it resists fire, and the opening cut for it, if any.
/// </summary>
public sealed record Penetration(Element Service, Element Through, Point3D At, double Width, double Height, bool Round, bool Separating, int Minutes)
{
    /// <summary>The opening cut for it - a wall opening or a shaft opening - or none yet.</summary>
    public Element? Opening { get; init; }

    /// <summary>Whether the opening cut takes it - the service's own size within it; true where none is cut.</summary>
    public bool Fits { get; init; } = true;

    /// <summary>In a building other than a home, what it passes as a fire-separating element (Volume 2, round 125) - "compartment wall" - and whether a services shaft's enclosure; null otherwise.</summary>
    public string? Element { get; init; }

    /// <summary>Whether it passes the enclosure of a protected shaft for services: Volume 2 Table 10.1's first row.</summary>
    public bool ShaftEnclosure { get; init; }
}

/// <summary>
/// The builder's work for the services: where pipes and ducts pass through walls and floors, the
/// openings cut for them, and keeping fire separation where they pass through compartment walls and
/// floors. Cut Openings makes a wall opening or a shaft opening wherever one is missing, the service's
/// size and a gap all round it for its fire-stopping - and no larger, as Approved Document B asks.
/// </summary>
public static class Penetrations
{
    /// <summary>The gap left all round a pipe or duct in the opening cut for it, for its fire-stopping or sealing, mm.</summary>
    public const double Gap = 25;

    private static (Point3D Start, Point3D End, double Width, double Height, bool Round, Guid LevelId)? Run(BimDocument document, Element service) => service switch
    {
        Pipe pipe when pipe.Length >= 1 => pipe.Ends(document) is var (start, end) ? (start, end, pipe.Diameter, pipe.Diameter, true, pipe.LevelId) : null,
        Duct duct when duct.Length >= 1 => duct.Ends(document) is var (start, end) ? (start, end, duct.Width, duct.Height, duct.Size(document).Shape == DuctShape.Round, duct.LevelId) : null,
        ElectricalRun run when run.Length >= 1 => Electrical(document, run),
        _ => null
    };

    /// <summary>A conduit, a cable tray or a busway along its centre; one rising turned as it stands, so many across in plan by so many up it.</summary>
    private static (Point3D Start, Point3D End, double Width, double Height, bool Round, Guid LevelId) Electrical(BimDocument document, ElectricalRun run)
    {
        var (start, end) = CarrierRuns.CentreLine(document, run);
        var (width, height, round) = run.Section(document);
        if (run.Upright && !round && Math.Abs(CarrierRuns.Frame(document, run).Across.Y) > 0.7) (width, height) = (height, width);
        return (start, end, width, height, round, run.LevelId);
    }

    /// <summary>Where one pipe, duct, conduit, cable tray or busway passes through walls on its storey and floors anywhere.</summary>
    public static IEnumerable<Penetration> Of(BimDocument document, Element service)
    {
        if (Run(document, service) is not var (start, end, width, height, round, levelId)) yield break;
        var (planStart, planEnd) = (new Point2D(start.X, start.Y), new Point2D(end.X, end.Y));

        // Through walls, running along - straight or curved, a curved one perhaps twice.
        if (planStart.DistanceTo(planEnd) >= 1)
            foreach (var wall in document.Walls.Where(wall => wall.LevelId == levelId))
            foreach (var at in Crossings(wall, planStart, planEnd))
            {
                var t = planStart.DistanceTo(at) / planStart.DistanceTo(planEnd);
                var z = start.Z + (end.Z - start.Z) * t;
                if (z < wall.GetBaseElevation(document) || z > wall.GetTopElevation(document)) continue;
                var type = document.GetWallType(wall);

                // Square across the wall the hole is the service's width; at a slant, longer along the wall by its angle and the wall's thickness.
                var (run, face) = ((planEnd - planStart).NormalisedOrDefault(Vector2D.UnitX), wall.TangentAt(wall.LocationCurve.Locate(at).Along));
                var slant = Math.Max(0.2, Math.Abs(run.X * face.Y - run.Y * face.X));
                var along = (width + 2 * Gap) / slant + (type?.Width ?? 0) * Math.Sqrt(1 - slant * slant) / slant;
                var fire = FireSeparating.Of(document, wall);
                var hole = new Penetration(service, wall, new Point3D(at.X, at.Y, z), along, height + 2 * Gap, round && slant > 0.99,
                    type?.Separating == true || fire is not null || UnitSeparation.Separates(document, wall), Doors.FireMinutes(type?.FireRating ?? string.Empty)) { Element = fire?.What, ShaftEnclosure = fire?.Shaft == true };
                yield return Cut(document, hole);
            }

        // Through floors, rising or dropping.
        if (Math.Abs(end.Z - start.Z) >= 1)
            foreach (var floor in document.All<Floor>())
            {
                var middle = (floor.GetTopElevation(document) + floor.GetBottomElevation(document)) / 2;
                if (middle < Math.Min(start.Z, end.Z) || middle > Math.Max(start.Z, end.Z)) continue;
                var t = (middle - start.Z) / (end.Z - start.Z);
                var at = new Point2D(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);
                if (!floor.Contains(at)) continue;
                var type = document.FindType<SlabType>(floor.TypeId);
                var fire = FireSeparating.Of(document, floor);
                var hole = new Penetration(service, floor, new Point3D(at.X, at.Y, middle), width + 2 * Gap, height + 2 * Gap, round,
                    type?.Separating == true || fire is not null || UnitSeparation.Separates(document, floor), Doors.FireMinutes(type?.FireRating ?? string.Empty)) { Element = fire };
                yield return Cut(document, hole);
            }
    }

    /// <summary>A penetration with the opening cut there, if any, and whether it takes the service.</summary>
    private static Penetration Cut(BimDocument document, Penetration hole) =>
        OpeningFor(document, hole) is { } opening ? hole with { Opening = opening, Fits = Takes(document, opening, hole) } : hole;

    /// <summary>Whether an opening takes a service through it: the service's own size - the hole less its gap - within it.</summary>
    private static bool Takes(BimDocument document, Element opening, Penetration hole)
    {
        var (width, height) = (hole.Width - 2 * Gap, hole.Height - 2 * Gap);
        switch (opening)
        {
            case WallOpening cut when hole.Through is Wall wall:
                var (along, up) = Along(document, wall, hole.At);
                return Math.Abs(cut.DistanceAlongWall - along) + width / 2 <= cut.Width / 2 + 1
                       && up - height / 2 >= cut.SillHeight - 1 && up + height / 2 <= cut.SillHeight + cut.Height + 1;
            case ShaftOpening shaft:
                var plan = new Point2D(hole.At.X, hole.At.Y);
                return Enumerable.Range(0, 8).Select(i => i * Math.PI / 4)
                    .All(angle => Polygon2D.Contains(shaft.Outline, new Point2D(plan.X + Math.Cos(angle) * width / 2 * 0.99, plan.Y + Math.Sin(angle) * height / 2 * 0.99)));
            default:
                return true;
        }
    }

    /// <summary>Where a run crosses a wall's location line in plan: once for a straight wall, up to twice for a curved one.</summary>
    private static IEnumerable<Point2D> Crossings(Wall wall, Point2D from, Point2D to) =>
        wall.IsCurved
            ? wall.LocationCurve.Crossings(WallCurve.Of(from, to, 0))
            : Cross(from, to, wall.Start, wall.End, out var at) ? new[] { at } : Array.Empty<Point2D>();

    /// <summary>Where two segments cross in plan.</summary>
    private static bool Cross(Point2D a, Point2D b, Point2D c, Point2D d, out Point2D at)
    {
        at = default;
        var (rx, ry, sx, sy) = (b.X - a.X, b.Y - a.Y, d.X - c.X, d.Y - c.Y);
        var denominator = rx * sy - ry * sx;
        if (Math.Abs(denominator) < 1e-9) return false;
        var t = ((c.X - a.X) * sy - (c.Y - a.Y) * sx) / denominator;
        var u = ((c.X - a.X) * ry - (c.Y - a.Y) * rx) / denominator;
        if (t < 0 || t > 1 || u < 0 || u > 1) return false;
        at = new Point2D(a.X + rx * t, a.Y + ry * t);
        return true;
    }

    /// <summary>The services that are asked for openings: pipes, ducts, and the conduits, cable trays and busways (round 245).</summary>
    private static IEnumerable<Element> Services(BimDocument document) =>
        document.All<Pipe>().Cast<Element>().Concat(document.All<Duct>()).Concat(document.All<CableTray>()).Concat(document.All<Conduit>()).Concat(document.All<Busway>());

    /// <summary>Every service's penetrations.</summary>
    public static IReadOnlyList<Penetration> All(BimDocument document) =>
        Services(document).SelectMany(service => Of(document, service)).ToList();

    /// <summary>The opening already cut where a service passes: a wall opening in the wall round the point, or a shaft opening through the floor there.</summary>
    public static Element? OpeningFor(BimDocument document, Penetration hole)
    {
        if (hole.Through is Wall wall)
        {
            var (along, height) = Along(document, wall, hole.At);
            return document.All<WallOpening>().FirstOrDefault(opening => opening.HostWallId == wall.Id
                && Math.Abs(opening.DistanceAlongWall - along) <= opening.Width / 2 + 1 && height >= opening.SillHeight - 1 && height <= opening.SillHeight + opening.Height + 1);
        }

        var plan = new Point2D(hole.At.X, hole.At.Y);
        return document.All<ShaftOpening>().FirstOrDefault(shaft => shaft.BaseElevation(document) <= hole.At.Z + 1 && shaft.TopElevation(document) >= hole.At.Z - 1
                                                                     && Polygon2D.Contains(shaft.Outline, plan));
    }

    /// <summary>How far along a wall's location line from its start a point is - round the curve of a curved one - and how high over its base, mm.</summary>
    private static (double Along, double Height) Along(BimDocument document, Wall wall, Point3D at) =>
        (wall.LocationCurve.Locate(new Point2D(at.X, at.Y)).Along, at.Z - wall.GetBaseElevation(document));

    /// <summary>The openings Cut Openings makes: one for each penetration with none, sized to the service and the gap round it.</summary>
    public static IReadOnlyList<Element> Openings(BimDocument document)
    {
        var made = new List<Element>();
        foreach (var hole in All(document).Where(hole => hole.Opening is null))
        {
            var name = hole.Service switch
            {
                Pipe pipe => $"{pipe.Kind.Title()} pipe {pipe.Diameter:0}",
                Duct duct => $"{duct.Kind.Title()} duct {duct.Size(document).Name}",
                Conduit conduit => $"conduit {conduit.SizeSaid(document)}",
                CableTray tray => $"cable {(tray.Encloses(document) ? "trunking" : "tray")} {tray.SizeSaid(document)}",
                Busway busway => $"busway {busway.SizeSaid(document)}",
                _ => "service"
            };

            // One opening for services that pass at the same place, the larger kept.
            if (made.Any(opening => Covers(document, opening, hole))) continue;
            if (hole.Through is Wall wall)
            {
                var (along, height) = Along(document, wall, hole.At);
                made.Add(new WallOpening
                {
                    LevelId = wall.LevelId, HostWallId = wall.Id, DistanceAlongWall = along, Width = hole.Width, Height = hole.Height,
                    SillHeight = height - hole.Height / 2, ForServices = true, Comments = $"For {name}"
                });
            }
            else if (hole.Through is Floor floor)
            {
                var level = document.FindLevel(floor.LevelId)?.Elevation ?? 0;
                var bottom = floor.GetBottomElevation(document);
                made.Add(new ShaftOpening
                {
                    LevelId = floor.LevelId, Location = new Point2D(hole.At.X, hole.At.Y), Width = hole.Width, Depth = hole.Height,
                    Shape = hole.Round ? ShaftShape.Round : ShaftShape.Rectangle, BaseOffset = bottom - 10 - level,
                    UnconnectedHeight = floor.GetTopElevation(document) - bottom + 20, ForServices = true, Comments = $"For {name}"
                });
            }
        }

        return made;
    }

    private static bool Covers(BimDocument document, Element opening, Penetration hole) => opening switch
    {
        WallOpening cut when hole.Through is Wall wall && cut.HostWallId == wall.Id => Along(document, wall, hole.At) is var (along, height)
                                                                                      && Math.Abs(cut.DistanceAlongWall - along) <= cut.Width / 2 && height >= cut.SillHeight && height <= cut.SillHeight + cut.Height,
        ShaftOpening shaft when hole.Through is Floor => Polygon2D.Contains(shaft.Outline, new Point2D(hole.At.X, hole.At.Y)) && Math.Abs(shaft.BaseElevation(document) + shaft.UnconnectedHeight / 2 - hole.At.Z) < 200,
        _ => false
    };

    /// <summary>
    /// The largest nominal internal diameter of pipe that may pass through a compartment wall or floor
    /// with fire-stopping alone, mm - Approved Document B (Volume 1, Table 9.1): metal 160; PVC-U 160
    /// for a soil stack and 110 for a branch where drainage is boxed in as Diagram 9.1 has it, 40
    /// otherwise; any other material 40.
    /// </summary>
    public static double FireStoppedLimit(BimDocument document, Pipe pipe)
    {
        var material = (document.FindType<PipeType>(pipe.TypeId)?.Material ?? PipeMaterial.Copper).Like();
        return material switch
        {
            PipeMaterial.Copper or PipeMaterial.StainlessSteel or PipeMaterial.GalvanisedSteel => 160,
            PipeMaterial.PvcU when Drainage.IsDrainage(pipe.Kind) => pipe.Upright ? 160 : 110,
            _ => 40
        };
    }

    /// <summary>A pipe's nominal internal diameter, mm: its size's bore.</summary>
    private static double Bore(BimDocument document, Pipe pipe) =>
        document.FindType<PipeType>(pipe.TypeId) is { } type ? PipeSizes.Nearest(type.Material, pipe.Diameter).Inside : pipe.Diameter;

    /// <summary>
    /// What is wanting where services pass through walls and floors: no opening cut for them; and a pipe
    /// through a compartment wall or floor not kept fire-separating as Approved Document B has it - in
    /// the UK a proprietary seal, fire-stopping round a pipe no larger than Table 9.1 allows, or a sleeve
    /// of PVC-U, lead, aluminium or fibre-cement pipe up to 160 mm in metal pipe 1 m either side; in the
    /// US a listed firestop system (IRC R302.4.1.2).
    ///
    /// A conduit, a cable tray or trunking or a busway through one is sealed round it, and inside it, to the fire resistance of what
    /// it passes (BS 7671 527.2.1, 527.2.2), but for the inside of conduit or trunking of 710 mm² or less (527.2.3); in the US
    /// firestopped by an approved method (NEC 300.21).
    /// </summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        foreach (var hole in All(document))
        {
            if (hole.Opening is null)
                yield return new MepProblem(hole.Service, $"it passes through {Describe(document, hole.Through)} with no opening cut for it - Cut Openings makes one, its size and {Units.Millimetres(Gap, "0")} round it for fire-stopping");
            else if (!hole.Fits)
                yield return new MepProblem(hole.Service, $"the opening where it passes through {Describe(document, hole.Through)} is too small for it - make it {Units.Bare(hole.Width)} x {Units.Millimetres(hole.Height, "0")}, its size and {Units.Millimetres(Gap, "0")} round it");
            if (hole.Separating && hole.Service is ElectricalRun { FireStopped: false } run
                && !(hole.Element is not null && FireSeparating.InShaft(document, run.LevelId, new Point2D(hole.At.X, hole.At.Y))))
                yield return new MepProblem(run, Unsealed(document, run, hole, us));
            if (!hole.Separating || hole.Service is not Pipe pipe) continue;

            // A building other than a home: Volume 2's 10.2 to 10.5 and Table 10.1 (round 125).
            if (hole.Element is { } element)
            {
                foreach (var problem in Volume2(document, pipe, hole, element)) yield return problem;
                continue;
            }

            var what = hole.Through is Floor ? "compartment floor" : "compartment wall";
            if (us)
            {
                if (pipe.Seal == PipeSeal.None)
                    yield return new MepProblem(pipe, $"it passes through the {(hole.Through is Floor ? "floor" : "wall")} between dwelling units unsealed - the IRC (R302.4.1) protects a penetration as tested in the rated assembly, or with a listed firestop system (ASTM E814 or UL 1479) whose F rating is the assembly's at least");
                continue;
            }

            var material = (document.FindType<PipeType>(pipe.TypeId)?.Material ?? PipeMaterial.Copper).Like();
            switch (pipe.Seal)
            {
                case PipeSeal.None:
                    yield return new MepProblem(pipe, $"it passes through a {what} with nothing keeping it fire-separating - Approved Document B (Volume 1, section 9) asks a proprietary seal, fire-stopping round a pipe no larger than Table 9.1 allows, or a sleeve");
                    break;
                case PipeSeal.FireStopped when Bore(document, pipe) > FireStoppedLimit(document, pipe) + 0.5:
                    yield return new MepProblem(pipe, $"a pipe of {Units.Millimetres(Bore(document, pipe), "0")} bore fire-stopped through a {what} - Approved Document B (Table 9.1) fire-stops a pipe of {PipeType.Title(material)} up to {Units.Millimetres(FireStoppedLimit(document, pipe), "0")} alone; a proprietary seal or a sleeve for it");
                    break;
                case PipeSeal.Sleeved when material != PipeMaterial.PvcU || pipe.Diameter > 160 + 0.5:
                    yield return new MepProblem(pipe, $"a pipe of {PipeType.Title(material)} sleeved through a {what} - Approved Document B (Volume 1, section 9) sleeves PVC-U, lead, aluminium or fibre-cement pipe up to 160 mm, in metal pipe 1 m either side");
                    break;
            }
        }
    }

    /// <summary>The largest inside section of a conduit or trunking that is not sealed inside where it passes what keeps fire back, mm² (BS 7671 527.2.3).</summary>
    public const double UnsealedInside = 710;

    /// <summary>What is asked of a conduit, a cable tray or a busway through a separating wall or floor it is not fire-stopped in.</summary>
    private static string Unsealed(BimDocument document, ElectricalRun run, Penetration hole, bool us)
    {
        var what = hole.Element is { } element ? FireSeparating.Article(element) : hole.Through is Floor ? "a compartment floor" : "a compartment wall";
        if (us) return $"it passes through {what.Replace("compartment", "fire-resistance-rated")} and is not fire-stopped - NEC 300.21 has the openings round raceways, cables and busways firestopped by an approved method to keep its rating";
        var inside = run switch
        {
            Conduit conduit => conduit.Size(document).Bore,
            CableTray tray when tray.Encloses(document) => tray.Size(document).Area,
            Busway => double.MaxValue,
            _ => 0
        };
        return $"it passes through {what} and is not fire-stopped - BS 7671 527.2.1 seals the opening round it to the fire resistance of what it passes"
               + (inside > UnsealedInside ? ", and 527.2.2 the inside of it as well" : inside > 0 ? "; its inside, 710 mm² or less, need not be (527.2.3)" : string.Empty);
    }

    /// <summary>
    /// Volume 2 Table 10.1's largest nominal internal diameter fire-stopped alone through a fire-separating element of a building other than a
    /// home, mm: high melting point metal 160; lead, aluminium, uPVC or fibre-cement 110 through the enclosure of a protected shaft that is
    /// not a stair's or a lift's, 40 elsewhere; any other material 40.
    /// </summary>
    public static double Volume2Limit(BimDocument document, Pipe pipe, bool shaftEnclosure)
    {
        var material = (document.FindType<PipeType>(pipe.TypeId)?.Material ?? PipeMaterial.Copper).Like();
        return material switch
        {
            PipeMaterial.Copper or PipeMaterial.StainlessSteel or PipeMaterial.GalvanisedSteel => 160,
            PipeMaterial.PvcU when shaftEnclosure => 110,
            _ => 40
        };
    }

    /// <summary>A pipe through a fire-separating element of a building other than a home (Volume 2, 10.2 to 10.5): none asked within a protected shaft.</summary>
    private static IEnumerable<MepProblem> Volume2(BimDocument document, Pipe pipe, Penetration hole, string element)
    {
        if (FireSeparating.InShaft(document, pipe.LevelId, new Point2D(hole.At.X, hole.At.Y))) yield break;
        var what = FireSeparating.Article(element);
        var material = (document.FindType<PipeType>(pipe.TypeId)?.Material ?? PipeMaterial.Copper).Like();
        var limit = Volume2Limit(document, pipe, hole.ShaftEnclosure);
        switch (pipe.Seal)
        {
            case PipeSeal.None:
                yield return new MepProblem(pipe, $"it passes through {what} with nothing keeping it fire-separating - Approved Document B Volume 2 (10.1 to 10.5) asks a proprietary seal (A), fire-stopping round a pipe no larger than Table 10.1 allows (B), or a sleeve (C)");
                break;
            case PipeSeal.FireStopped when Bore(document, pipe) > limit + 0.5:
                yield return new MepProblem(pipe, $"a pipe of {Units.Millimetres(Bore(document, pipe), "0")} bore fire-stopped through {what} - Approved Document B Volume 2 (10.4, Table 10.1) fire-stops a pipe of {PipeType.Title(material)} up to {Units.Millimetres(limit, "0")} alone{(material == PipeMaterial.PvcU && !hole.ShaftEnclosure ? ", 110 only through a protected shaft's enclosure" : string.Empty)}; a proprietary seal or a sleeve for it");
                break;
            case PipeSeal.Sleeved when material != PipeMaterial.PvcU || pipe.Diameter > 160 + 0.5:
                yield return new MepProblem(pipe, $"a pipe of {PipeType.Title(material)} sleeved through {what} - Approved Document B Volume 2 (10.5, Diagram 10.1) sleeves lead, aluminium, uPVC or fibre-cement pipe up to 160 mm, in high melting point metal 1 m either side");
                break;
        }
    }

    private static string Describe(BimDocument document, Element element) => element switch
    {
        Wall wall => $"the wall {document.GetWallType(wall)?.Name ?? string.Empty}".TrimEnd(),
        Floor floor => $"the floor {document.FindType<SlabType>(floor.TypeId)?.Name ?? string.Empty}".TrimEnd(),
        _ => "a wall"
    };
}
