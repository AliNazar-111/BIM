using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Core.Views;

/// <summary>Whether a piece was sliced by the cut plane or is merely visible beyond it.</summary>
public enum SectionDepth
{
    Seen = 0,
    Cut = 1
}

/// <summary>What a piece of the section drawing is, so the renderer can weight it properly.</summary>
public enum SectionPart
{
    WallLayer,
    WallFace,
    SlabLayer,
    DoorLeaf,
    Glazing,
    Frame
}

/// <summary>
/// A rectangle in section coordinates: X runs along the cut line from its start, Y is the
/// true elevation above the project base point. Y is up, unlike a screen.
/// </summary>
public readonly record struct SectionRect(double Left, double Bottom, double Right, double Top)
{
    public double Width => Right - Left;

    public double Height => Top - Bottom;

    public bool IsEmpty => Width <= 1e-6 || Height <= 1e-6;
}

/// <summary>One drawn rectangle of the section, and enough about it to draw and identify it.</summary>
public sealed record SectionPiece(
    SectionRect Bounds,
    SectionPart Part,
    SectionDepth Depth,
    ColourRgb Fill,
    string Description,
    Guid ElementId)
{
    /// <summary>
    /// The true outline, in the same coordinates, when the piece is not an upright rectangle -
    /// a cut through a leaning wall. Null for the ordinary case.
    /// </summary>
    public IReadOnlyList<(double X, double Y)>? Shape { get; init; }

    /// <summary>
    /// How far beyond the cut this piece is, when it is not the same all over its element - a
    /// face of a roof, nearer or farther than the roof's others. Null to go by its element.
    /// </summary>
    public double? Distance { get; init; }

    /// <summary>
    /// Where the cut goes through the voids of what is fixed to its element - a cabinet's recess into a
    /// wall, a downlight's hole through a ceiling - in the same coordinates, each round what its void
    /// cuts away: nothing of the piece is drawn inside them. Null where none reaches it.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(double X, double Y)>>? Cuts { get; init; }
}

/// <summary>A level as a section draws it: its name, its height, and its height as labelled - from the project's 0 or above datum.</summary>
public sealed record SectionLevelLine(string Name, double Elevation, string Label = "");

/// <summary>A grid line the cut crosses: its name, and how far along the cut it stands.</summary>
public sealed record SectionGridLine(string Name, double Along);

/// <summary>
/// The result of cutting the model along a marker. It holds no reference back to the
/// document: it is produced fresh whenever the section is drawn, so it cannot go stale.
/// </summary>
public sealed class SectionDrawing
{
    public SectionDrawing(
        string name,
        double width,
        IReadOnlyList<SectionPiece> pieces,
        IReadOnlyList<SectionLevelLine> levels)
    {
        Name = name;
        Width = width;
        Pieces = pieces;
        Levels = levels;
    }

    public string Name { get; }

    /// <summary>Length of the cut line, which is the drawing's horizontal extent.</summary>
    public double Width { get; }

    /// <summary>Seen pieces first, cut pieces last, so drawing them in order layers correctly.</summary>
    public IReadOnlyList<SectionPiece> Pieces { get; }

    public IReadOnlyList<SectionLevelLine> Levels { get; }

    /// <summary>The grid lines the cut crosses, drawn upright through the section with their bubbles.</summary>
    public IReadOnlyList<SectionGridLine> Grids { get; init; } = Array.Empty<SectionGridLine>();

    public bool IsEmpty => Pieces.Count == 0;

    public double MinElevation => Extent(lowest: true);

    public double MaxElevation => Extent(lowest: false);

    private double Extent(bool lowest)
    {
        var values = Pieces
            .Select(piece => lowest ? piece.Bounds.Bottom : piece.Bounds.Top)
            .Concat(Levels.Select(level => level.Elevation));

        var found = values.ToList();
        if (found.Count == 0) return 0;

        return lowest ? found.Min() : found.Max();
    }
}

/// <summary>
/// Cuts the model along a section marker (specification section 6.1).
///
/// Every number it draws with is read from the model at the moment of drawing - level
/// elevations, wall base offsets and heights, slab thicknesses, opening sill and head
/// heights. Nothing about the section is stored, so a section cannot show the building as it
/// used to be, and there is no "regenerate" step that someone can forget.
/// </summary>
public static class SectionProjection
{
    private const double Epsilon = 1e-9;

    /// <summary>
    /// How close to parallel a wall may run to the cut line before slicing it stops making
    /// sense. Cutting lengthways along a wall would report its apparent thickness as metres
    /// of masonry; past this angle the wall is shown in elevation instead.
    /// </summary>
    private const double GlancingSine = 0.2;

    private static readonly ColourRgb DefaultCut = new(0x7A, 0x7A, 0x7A);
    private static readonly ColourRgb LeafColour = new(0xB0, 0x8E, 0x62);
    private static readonly ColourRgb GlazingColour = new(0x7F, 0xA8, 0xC0);

    /// <summary>
    /// Each piece cut through a wall, floor or ceiling given where the line cuts the voids of what is
    /// fixed to it (round 231) - a cabinet's recess, a downlight's hole - those that reach the piece.
    /// </summary>
    private static IEnumerable<SectionPiece> Cut(BimDocument document, SectionMarker marker, IEnumerable<SectionPiece> pieces)
    {
        var known = new Dictionary<Guid, IReadOnlyList<IReadOnlyList<(double X, double Y)>>>();
        IReadOnlyList<IReadOnlyList<(double X, double Y)>> CutsOf(Guid host)
        {
            if (known.TryGetValue(host, out var found)) return found;
            return known[host] = HostCuts.Of(document, host)
                .SelectMany(cut => HostCuts.Across(cut.Solid, marker))
                .Select(loop => (IReadOnlyList<(double X, double Y)>)loop.Select(point => (point.X, point.Y)).ToList())
                .ToList();
        }

        foreach (var piece in pieces)
        {
            if (piece.Depth != SectionDepth.Cut || piece.ElementId == Guid.Empty)
            {
                yield return piece;
                continue;
            }

            var reaching = CutsOf(piece.ElementId)
                .Where(loop => loop.Min(p => p.X) < piece.Bounds.Right && loop.Max(p => p.X) > piece.Bounds.Left &&
                               loop.Min(p => p.Y) < piece.Bounds.Top && loop.Max(p => p.Y) > piece.Bounds.Bottom)
                .ToList();
            yield return reaching.Count == 0 ? piece : piece with { Cuts = reaching };
        }
    }

    public static SectionDrawing Build(BimDocument document, SectionMarker marker, Func<Element, bool>? shows = null)
    {
        shows ??= _ => true;
        using var heights = new Chimneys.Heights();
        using var joins = Architecture.WallJoins.TakingPart(shows);
        using var cache = ModelCache.Begin(document);

        var pieces = new List<SectionPiece>();

        // One element cut at a time: one that cannot be cut is left out - and said so - with
        // whatever it had got as far as, rather than the whole section with it.
        void Guarded(Element element, Action cut)
        {
            var before = pieces.Count;
            if (!DrawFailures.Guard(element, cut)) pieces.RemoveRange(before, pieces.Count - before);
        }

        if (marker.Length > Epsilon)
        {
            foreach (var wall in document.Walls.Where(wall => shows(wall))) Guarded(wall, () => AddWall(document, marker, wall, pieces));
            foreach (var slab in document.All<Slab>()) Guarded(slab, () => AddSlab(document, marker, slab, pieces, shows));
            foreach (var mass in document.All<Mass>().Where(mass => shows(mass) && mass.Boundary.Count >= 3))
                AddCut(marker, new[] { Masses.Mesh(document, mass) }, pieces);

            // A wall shaped in plan is cut through where the line crosses its outline.
            foreach (var shaped in document.All<PolygonWall>().Where(shaped => shows(shaped)))
            {
                var material = document.FindMaterial(shaped.MaterialId);
                var (bottom, top) = (shaped.GetBaseElevation(document), shaped.GetTopElevation(document));
                foreach (var (from, to) in CrossPolygon(marker, shaped.Outline))
                    pieces.Add(new SectionPiece(new SectionRect(from, bottom, to, top), SectionPart.WallLayer, SectionDepth.Cut,
                        material?.CutColour ?? DefaultCut, material?.Name ?? "Wall", shaped.Id));
            }

            foreach (var column in document.All<Column>().Where(column => shows(column)))
                Guarded(column, () => AddColumn(document, marker, column, pieces));

            // A column the cut misses, seen beyond it: what of it is not buried in a wall there (round 234).
            foreach (var column in document.All<Column>().Where(column => shows(column) && Ahead(marker, column.Location, column.Location, 1000)))
                Guarded(column, () =>
                {
                    if (document.FindType<ColumnType>(column.TypeId) is not { Width: > 0, Depth: > 0 } type) return;
                    var middle = (column.GetBaseElevation(document) + column.GetTopElevation(document)) / 2;
                    if (ColumnJoins.CutByWalls(document, column, type, column.SectionAt(type), middle).IsEmpty) return;
                    AddSeen(marker, ModelMeshBuilder.BuildColumn(document, column), pieces, whole: true);
                });

            // What is built only as a solid - a chimney with its breasts, flues, damper, cap and
            // pots; a piece of furniture; a downpipe; a roof drain's pipe - is cut as it is built.
            // Only those near enough the line to be cut are built: building a solid costs more than cutting it.
            foreach (var chimney in document.All<Chimney>().Where(chimney => shows(chimney) && Near(marker, chimney.Location, Math.Max(chimney.Width, chimney.Depth) + 2500)))
                AddCut(marker, Chimneys.Meshes(document, chimney), pieces);

            // Stairs, their flights and landings, strings and handrails, cut where the line crosses them.
            foreach (var stair in document.All<Stair>().Where(stair => shows(stair) && Near(marker, stair.Start, 9000)))
                AddCut(marker, StairModel.Meshes(document, stair), pieces);
            foreach (var ramp in document.All<Ramp>().Where(ramp => shows(ramp) && Ramps.Layout(document, ramp).Footprint.Any(point => Near(marker, point, 3000))))
                AddCut(marker, RampModel.Meshes(document, ramp), pieces);
            foreach (var railing in document.All<Railing>().Where(railing => shows(railing) && railing.Path.Any(point => Near(marker, point, Railings.Length(railing) + 500))))
                AddCut(marker, RailingModel.Meshes(document, railing), pieces);
            foreach (var ground in document.All<Toposurface>().Where(ground => shows(ground)))
                AddCut(marker, Terrains.Meshes(document, ground), pieces);
            // A beam or brace where the cut goes through it, and what of it is beyond the cut - a brace up a bay beyond seen as the line up it
            // that an elevation shows (round 234).
            foreach (var beam in document.All<Beam>().Where(beam => shows(beam)))
            {
                var (cut, seen) = (Near(marker, beam.Start, beam.Length + 500), Ahead(marker, beam.Start, beam.End, 1000));
                if ((cut || seen) && Beams.Mesh(document, beam) is { } beamMesh)
                {
                    if (cut) AddCut(marker, new[] { beamMesh }, pieces);
                    if (seen) AddSeen(marker, new[] { beamMesh }, pieces, whole: false);
                }
            }
            // A truss's members, each cut or seen as a member on its own (round 237).
            foreach (var truss in document.All<Truss>().Where(truss => shows(truss)))
            {
                var (cut, seen) = (Near(marker, truss.Start, truss.Length + 500), Ahead(marker, truss.Start, truss.End, 1000));
                if (!cut && !seen) continue;
                var members = Trusses.MemberMeshes(document, truss).Select(each => each.Mesh).ToList();
                if (cut) AddCut(marker, members, pieces);
                if (seen) AddSeen(marker, members, pieces, whole: false);
            }

            foreach (var system in document.All<BeamSystem>().Where(system => shows(system) && system.Boundary.Any(point => Near(marker, point, 20000))))
                AddCut(marker, BeamSystems.Meshes(document, system), pieces);

            // The timber frames of floors and roofs: their joists, rafters and what ties them, cut as they are built (round 251).
            foreach (var framing in document.All<SlabFraming>().Where(framing => shows(framing)))
                Guarded(framing, () =>
                {
                    if (SlabFramings.Host(document, framing) is { } framed && SlabFramings.Mesh(document, framing) is { } frame && Crosses(marker, framed)) AddCut(marker, new[] { frame }, pieces);
                });
            // The pipes and ducts stopping at their fittings, and the fittings (round 187).
            var serviceFittings = Mep.ServiceFittings.Of(document);
            var serviceTrims = Mep.ServiceFittings.Trims(serviceFittings);
            foreach (var run in document.All<Mep.Pipe>().Where(run => shows(run) && Near(marker, run.Start, run.Length + 500)))
                if (Mep.PipeModel.Mesh(document, run, serviceTrims.GetValueOrDefault(run.Id)) is { } runMesh) AddCut(marker, new[] { runMesh }, pieces);
            foreach (var duct in document.All<Mep.Duct>().Where(duct => shows(duct) && Near(marker, duct.Start, duct.Length + 500)))
                if (Mep.DuctModel.Mesh(document, duct, serviceTrims.GetValueOrDefault(duct.Id)) is { } ductMesh) AddCut(marker, new[] { ductMesh }, pieces);
            foreach (var fitting in serviceFittings.Where(fitting => shows(fitting.Owner) && Near(marker, new Point2D(fitting.At.X, fitting.At.Y), 1500)))
                if (Mep.ServiceFittings.Mesh(fitting) is { } fittingMesh) AddCut(marker, new[] { fittingMesh }, pieces);

            // The cable trays, conduits and busways likewise, with theirs (round 245).
            var joints = Mep.CarrierFittings.Of(document);
            var cuts = Mep.CarrierFittings.Trims(joints);
            foreach (var run in document.Elements.OfType<Mep.ElectricalRun>().Where(run => shows(run) && Near(marker, run.Start, run.Length + 500)))
            {
                var trim = cuts.GetValueOrDefault(run.Id);
                if ((run switch
                    {
                        Mep.CableTray tray => Mep.CableTrayModel.Mesh(document, tray, trim),
                        Mep.Conduit conduit => Mep.ConduitModel.Mesh(document, conduit, trim),
                        Mep.Busway busway => Mep.BuswayModel.Mesh(document, busway, trim),
                        _ => null
                    }) is { } carried) AddCut(marker, new[] { carried }, pieces);
            }

            foreach (var joint in joints.Where(joint => shows(joint.Owner) && Near(marker, new Point2D(joint.At.X, joint.At.Y), 1500)))
                if (Mep.CarrierFittings.Mesh(document, joint) is { } jointMesh) AddCut(marker, new[] { jointMesh }, pieces);
            foreach (var component in document.All<Component>().Where(component => shows(component)))
                if (document.FindType<ComponentType>(component.TypeId) is { } componentType && Near(marker, component.Location, Math.Max(componentType.Width, componentType.Depth)))
                    Guarded(component, () => AddCut(marker, ModelMeshBuilder.BuildComponent(document, component), pieces));
            foreach (var pipe in document.All<Downpipe>().Where(pipe => shows(pipe)))
                if (Downpipes.Path(document, pipe) is { } path && path.Points.Any(point => Near(marker, point.Plan, 300)) && Downpipes.Mesh(document, pipe) is { } mesh)
                    AddCut(marker, new[] { mesh }, pieces);
            foreach (var drain in document.All<RoofDrain>().Where(drain => shows(drain)))
                if (RoofDrainage.Mesh(document, drain) is { } mesh) AddCut(marker, new[] { mesh }, pieces);
            foreach (var slabEdge in document.All<SlabEdge>().Where(slabEdge => shows(slabEdge)))
                if (SlabEdgeRuns.Mesh(document, slabEdge) is { } mesh) AddCut(marker, new[] { mesh }, pieces);

            // The linked models, cut where the line crosses them - each piece its link's, faded where the link is halftone.
            var linked = Coordination.ModelLinks.WithLinks(document, Array.Empty<Mesh3D>(), shows)
                .Where(mesh => mesh.Bounds() is var (low, high) && Near(marker, new Point2D((low.X + high.X) / 2, (low.Y + high.Y) / 2), Math.Max(high.X - low.X, high.Y - low.Y) + 500)).ToList();
            if (linked.Count > 0) AddCut(marker, linked, pieces);

            // Footings, rafts, ground beams and piles, the walls and piers on them, cut where the line crosses them - and the bars in them.
            foreach (var footing in document.Elements.Where(Footings.IsFoundation).Where(e => shows(e)))
            {
                AddCut(marker, footing switch
                {
                    RaftFoundation raft => Rafts.Meshes(document, raft),
                    GroundBeam or Pile => Piles.Meshes(document, footing),
                    _ => Footings.Meshes(document, footing)
                }, pieces);
                AddCut(marker, Reinforcement.Rods(document, footing), pieces);
            }

            // The bars in the concrete beams, columns and slabs the line crosses, cut as a footing's are - a bar bent into a U cut along it
            // showing its legs (round 241).
            foreach (var member in document.Elements.Where(e => shows(e)))
            {
                var crossed = member switch
                {
                    Beam beam => !string.IsNullOrWhiteSpace(beam.TopBars + beam.BottomBars + beam.Links) && Near(marker, beam.Start, beam.Length + 500),
                    Column column => !string.IsNullOrWhiteSpace(column.Bars + column.Links) && Near(marker, column.Location, 1000),
                    Floor floor => !string.IsNullOrWhiteSpace(floor.TopBars + floor.BottomBars),
                    _ => false
                };
                if (crossed) AddCut(marker, Reinforcement.Rods(document, member), pieces);
            }

            // Roof windows the cut goes through: the frame each side, the pane between.
            foreach (var window in document.All<RoofWindow>().Where(window => shows(window)))
                AddRoofWindow(document, marker, window, pieces);

            // Fascias and gutters, where the cut goes through them: the profile as it slices it.
            foreach (var sweep in document.All<RoofEdgeSweep>().Where(sweep => shows(sweep)))
            {
                // An eave is cut as it is built: its rafters, soffit, frieze and moulding each in its own material.
                if (sweep is Eave eave)
                {
                    AddCut(marker, Eaves.Meshes(document, eave, eave.LevelId), pieces);
                    continue;
                }

                var material = document.FindMaterial(sweep switch
                {
                    Fascia => document.FindType<FasciaType>(sweep.TypeId)?.MaterialId ?? Guid.Empty,
                    Gutter => document.FindType<GutterType>(sweep.TypeId)?.MaterialId ?? Guid.Empty,
                    Soffit => document.FindType<SoffitType>(sweep.TypeId)?.MaterialId ?? Guid.Empty,
                    _ => Guid.Empty
                });

                foreach (var shape in RoofEdgeSweeps.Cut(document, sweep, marker.DepthOf, marker.DistanceAlong))
                {
                    if (shape.Count < 3) continue;
                    pieces.Add(new SectionPiece(
                        new SectionRect(shape.Min(c => c.X), shape.Min(c => c.Y), shape.Max(c => c.X), shape.Max(c => c.Y)),
                        SectionPart.SlabLayer,
                        SectionDepth.Cut,
                        material?.CutColour ?? DefaultCut,
                        material?.Name ?? sweep.Category.ToString(),
                        sweep.Id)
                    {
                        Shape = shape
                    });
                }
            }
        }

        var levels = document.Levels
            .OrderBy(level => level.Elevation)
            .Select(level => new SectionLevelLine(level.Name, level.Elevation, Architecture.BuildingStoreys.Elevation(document, level.Elevation)))
            .ToList();

        // The grid lines the cut crosses, where it crosses them.
        var grids = new List<SectionGridLine>();
        foreach (var grid in document.All<Grid>().Where(grid => shows(grid)))
        {
            var run = grid.End - grid.Start;
            var denominator = marker.Direction.Cross(run);
            if (Math.Abs(denominator) < Epsilon) continue;

            var offset = grid.Start - marker.Start;
            var alongGrid = offset.Cross(marker.Direction) / denominator;
            var alongCut = offset.Cross(run) / denominator;
            if (alongGrid is >= 0 and <= 1 && alongCut >= 0 && alongCut <= marker.Length)
                grids.Add(new SectionGridLine(grid.Name, alongCut));
        }

        // Everything beyond the cut plane is drawn before the cut itself, so the cut always
        // reads as the front of the drawing - and what is beyond, farthest first, so a nearer
        // wall hides what is behind it rather than a window in a far wall showing through it.
        // The sort is stable, so a door or window still comes after the wall it is in.
        var elements = document.Elements.GroupBy(element => element.Id).ToDictionary(group => group.Key, group => group.First());
        var distances = new Dictionary<Guid, double>();

        double Nearest(IEnumerable<Point2D> points) =>
            points.Select(point => Math.Max(0, marker.DepthOf(point))).DefaultIfEmpty(0).Min();

        double Distance(Guid id)
        {
            if (distances.TryGetValue(id, out var known)) return known;

            var distance = elements.GetValueOrDefault(id) switch
            {
                Wall wall => Nearest(new[] { wall.Start, wall.End, wall.LocationCurve.PointAt(wall.Length / 2) }),
                Opening opening => Distance(opening.HostWallId),
                Slab slab => Nearest(slab.Boundary),
                Column column => Nearest(new[] { column.Location }),
                _ => 0
            };

            distances[id] = distance;
            return distance;
        }

        var ordered = Cut(document, marker, pieces)
            .Where(piece => !piece.Bounds.IsEmpty)
            .OrderBy(piece => (int)piece.Depth)
            .ThenByDescending(piece => piece.Depth == SectionDepth.Seen ? piece.Distance ?? Distance(piece.ElementId) : 0)
            .ToList();

        return new SectionDrawing(marker.Name, marker.Length, ordered, levels) { Grids = grids.OrderBy(grid => grid.Along).ToList() };
    }

    /// <summary>Whether a straight run between two points in plan may be seen beyond the cut: some of it in front of the viewer, within the section's depth and across its width, give or take a reach.</summary>
    private static bool Ahead(SectionMarker marker, Point2D from, Point2D to, double reach)
    {
        var (a, b) = (marker.DepthOf(from), marker.DepthOf(to));
        var (c, d) = (marker.DistanceAlong(from), marker.DistanceAlong(to));
        return Math.Max(a, b) > -reach && Math.Min(a, b) < marker.ViewDepth + reach && Math.Max(c, d) > -reach && Math.Min(c, d) < marker.Length + reach;
    }

    /// <summary>
    /// A straight member seen beyond the cut - a beam, a brace, a column: its solid kept to what is in front of the viewer and within the section's depth,
    /// and drawn as the outline of that seen square on, each corner where it falls along the section and how high. Whole: only where all of it is in front -
    /// a column the cut goes through is drawn as it is cut, and nothing of it is seen past that.
    /// </summary>
    private static void AddSeen(SectionMarker marker, IEnumerable<Mesh3D> meshes, List<SectionPiece> pieces, bool whole)
    {
        foreach (var mesh in meshes)
        {
            double Depth(Point3D point) => marker.DepthOf(new Point2D(point.X, point.Y));
            var (positions, indices) = (mesh.Positions, mesh.Indices);
            if (positions.Count == 0 || (whole && positions.Any(point => Depth(point) <= Epsilon))) continue;

            // Each corner in front and within the depth, and where an edge passes through the cut plane or the far clip.
            var kept = new List<Point3D>();
            for (var i = 0; i + 2 < indices.Count; i += 3)
            for (var k = 0; k < 3; k++)
            {
                var (a, b) = (positions[indices[i + k]], positions[indices[i + (k + 1) % 3]]);
                var (da, db) = (Depth(a), Depth(b));
                if (da >= 0 && da <= marker.ViewDepth) kept.Add(a);
                foreach (var plane in new[] { 0, marker.ViewDepth })
                    if ((da - plane) * (db - plane) < 0)
                    {
                        var t = (plane - da) / (db - da);
                        kept.Add(new Point3D(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t));
                    }
            }

            if (kept.Count < 3) continue;
            var hull = ComponentMeshes.ConvexHull(kept.Select(point => new Point2D(marker.DistanceAlong(new Point2D(point.X, point.Y)), point.Z)).Distinct().ToList());
            var shape = ClipTo(hull, point => point.X, 0, marker.Length);
            if (shape.Count < 3 || Math.Abs(Polygon2D.SignedArea(shape)) < 100) continue;

            pieces.Add(new SectionPiece(
                new SectionRect(shape.Min(point => point.X), shape.Min(point => point.Y), shape.Max(point => point.X), shape.Max(point => point.Y)),
                SectionPart.Frame,
                SectionDepth.Seen,
                mesh.Colour,
                mesh.Description,
                mesh.ElementId)
            {
                Shape = shape.Select(point => (point.X, point.Y)).ToList(),
                Distance = kept.Min(Depth)
            });
        }
    }

    /// <summary>Whether a point is within a reach of the cut line, either side of it and past neither end by more.</summary>
    private static bool Near(SectionMarker marker, Point2D at, double reach) =>
        Math.Abs(marker.DepthOf(at)) <= reach && marker.DistanceAlong(at) >= -reach && marker.DistanceAlong(at) <= marker.Length + reach;

    /// <summary>A solid cut where the section passes through it, as it is built in 3D: each piece of the cut in its own colour.</summary>
    private static void AddCut(SectionMarker marker, IEnumerable<Mesh3D> meshes, List<SectionPiece> pieces)
    {
        foreach (var mesh in meshes)
        foreach (var shape in MeshSections.Cut(mesh, marker))
            pieces.Add(new SectionPiece(
                new SectionRect(shape.Min(point => point.X), shape.Min(point => point.Y), shape.Max(point => point.X), shape.Max(point => point.Y)),
                mesh.Kind == MeshKind.Glazing ? SectionPart.Glazing : SectionPart.WallLayer,
                SectionDepth.Cut,
                mesh.Colour,
                mesh.Description,
                mesh.ElementId)
            {
                Shape = shape
            });
    }

    // ---- walls -----------------------------------------------------------------

    /// <summary>
    /// A roof window where the section cuts it: its frame from the roof's underside to the top of
    /// the upstand where the cut crosses it, each side, and the pane lying between.
    /// </summary>
    private static void AddRoofWindow(BimDocument document, SectionMarker marker, RoofWindow window, List<SectionPiece> pieces)
    {
        if (RoofWindows.Frame(document, window) is not { } frame) return;
        if (Crossing(marker, frame.Corners) is not var (enter, leave)) return;

        var frameMaterial = document.FindMaterial(frame.Type.FrameMaterialId);
        var glassMaterial = document.FindMaterial(frame.Type.GlassMaterialId);
        var stretch = frame.Plane.VerticalStretch;

        SectionPiece Piece(Point2D from, Point2D to, Func<Point2D, double> low, Func<Point2D, double> high, SectionPart part, Material? material, ColourRgb fallback)
        {
            var shape = new[]
            {
                (marker.DistanceAlong(from), low(from)), (marker.DistanceAlong(to), low(to)),
                (marker.DistanceAlong(to), high(to)), (marker.DistanceAlong(from), high(from))
            };
            return new SectionPiece(
                new SectionRect(shape.Min(p => p.Item1), shape.Min(p => p.Item2), shape.Max(p => p.Item1), shape.Max(p => p.Item2)),
                part, SectionDepth.Cut, material?.CutColour ?? fallback, material?.Name ?? "Roof Window", window.Id)
            {
                Shape = shape
            };
        }

        // Through the glass as well as the frame, or through the frame only, past a corner of it.
        if (Crossing(marker, frame.Glass) is var (glassIn, glassOut))
        {
            pieces.Add(Piece(enter, glassIn, frame.Bottom, frame.FrameTop, SectionPart.Frame, frameMaterial, DefaultCut));
            pieces.Add(Piece(glassOut, leave, frame.Bottom, frame.FrameTop, SectionPart.Frame, frameMaterial, DefaultCut));
            pieces.Add(Piece(glassIn, glassOut, p => frame.FrameTop(p) - 30 * stretch, p => frame.FrameTop(p) - 20 * stretch,
                SectionPart.Glazing, glassMaterial, GlazingColour));
        }
        else
        {
            pieces.Add(Piece(enter, leave, frame.Bottom, frame.FrameTop, SectionPart.Frame, frameMaterial, DefaultCut));
        }
    }

    /// <summary>Where the section line goes into an outline in plan and where it comes out, in order along it; null where it misses.</summary>
    private static (Point2D Enter, Point2D Leave)? Crossing(SectionMarker marker, IReadOnlyList<Point2D> outline)
    {
        var points = new List<Point2D>();
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            var (da, db) = (marker.DepthOf(a), marker.DepthOf(b));
            if (da * db >= 0 || Math.Abs(da - db) < 1e-9) continue;

            points.Add(a + (b - a) * (da / (da - db)));
        }

        if (points.Count < 2) return null;
        var ordered = points.OrderBy(marker.DistanceAlong).ToList();
        return (ordered[0], ordered[^1]);
    }

    /// <summary>
    /// A wall, tier by tier: each construction it is made of is cut as if it were the whole
    /// wall, then trimmed to the heights that construction actually occupies. An ordinary wall
    /// has one tier running its full height.
    /// </summary>
    private static void AddWall(
        BimDocument document, SectionMarker marker, Wall wall, List<SectionPiece> pieces)
    {
        if (CurtainLayout.Of(document, wall) is { } curtain)
        {
            AddCurtainWall(document, marker, wall, curtain, pieces);
            return;
        }

        // An edited profile is one construction that sets its own heights: nothing to trim to.
        if (WallProfile.Of(document, wall) is not null && document.GetWallType(wall) is { } profiled)
        {
            AddWallAs(document, marker, wall, profiled, pieces);
            return;
        }

        foreach (var (type, bottom, top) in document.GetWallTiers(wall))
        {
            var tier = new List<SectionPiece>();
            AddWallAs(document, marker, wall, type, tier);

            foreach (var piece in tier)
            {
                var bounds = piece.Bounds with
                {
                    Bottom = Math.Max(piece.Bounds.Bottom, bottom),
                    Top = Math.Min(piece.Bounds.Top, top)
                };

                if (bounds.IsEmpty) continue;

                foreach (var recessed in Recessed(document, marker, wall, type, piece with { Bounds = bounds }, bottom, top))
                    pieces.Add(WallLean.Leans(wall, type) ? Leaned(document, marker, wall, type, recessed) : recessed);
            }

            AddSweepProfiles(document, marker, wall, type, bottom, top, type.Sweeps.Select(s => (s, wall.Id)), pieces);
        }

        // Sweeps placed on the wall on their own, once, over its whole height.
        if (document.GetWallType(wall) is { } host)
        {
            var wallBottom = wall.GetBaseElevation(document);
            AddSweepProfiles(document, marker, wall, host, wallBottom, wallBottom + wall.GetHeight(document),
                WallSweeps.Placed(document, wall), pieces);
        }
    }

    /// <summary>
    /// A cut layer with the type's reveals taken out of it: the piece above and below each
    /// reveal whole, and within the reveal only what is left behind the groove.
    /// </summary>
    private static IEnumerable<SectionPiece> Recessed(
        BimDocument document, SectionMarker marker, Wall wall, WallType type, SectionPiece piece, double bottom, double top)
    {
        // The horizontal reveals across this piece, and any upright one the cut passes through.
        var cutAlong = wall.Locate(type.Structure, marker.Start + marker.Direction * ((piece.Bounds.Left + piece.Bounds.Right) / 2)).Along;
        var reveals = WallSweeps.Reveals(document, wall, type, bottom, top)
            .Where(r => r.Top > piece.Bounds.Bottom && r.Bottom < piece.Bounds.Top)
            .Concat(WallSweeps.VerticalReveals(document, wall)
                .Where(v => cutAlong > v.From && cutAlong < v.To)
                .Select(v => (Bottom: double.NegativeInfinity, Top: double.PositiveInfinity, v.Side, v.Depth)))
            .ToList();

        if (piece.Part != SectionPart.WallLayer || piece.Depth != SectionDepth.Cut || reveals.Count == 0)
        {
            yield return piece;
            yield break;
        }

        var structure = type.Structure;
        var half = type.Width / 2;
        var bounds = piece.Bounds;

        double Across(double x) => wall.Locate(structure, marker.Start + marker.Direction * x).Across;
        var (leftAcross, rightAcross) = (Across(bounds.Left), Across(bounds.Right));

        // The heights at which the piece changes, and in each band what width is left of it.
        var heights = reveals.SelectMany(r => new[] { r.Bottom, r.Top })
            .Where(z => z > bounds.Bottom && z < bounds.Top)
            .Append(bounds.Bottom).Append(bounds.Top)
            .Distinct().OrderBy(z => z).ToList();

        for (var i = 0; i + 1 < heights.Count; i++)
        {
            var middle = (heights[i] + heights[i + 1]) / 2;
            var outer = Math.Max(leftAcross, rightAcross);
            var inner = Math.Min(leftAcross, rightAcross);

            if (WallSweeps.Recess(outer, inner, half, reveals, middle) is not var (keptOuter, keptInner)) continue;

            // Back from across to along the cut line, which runs straight through the wall.
            double X(double across) => Math.Abs(rightAcross - leftAcross) < 1e-9
                ? bounds.Left
                : bounds.Left + (across - leftAcross) / (rightAcross - leftAcross) * (bounds.Right - bounds.Left);

            var (a, b) = (X(keptOuter), X(keptInner));
            yield return piece with
            {
                Bounds = new SectionRect(Math.Min(a, b), heights[i], Math.Max(a, b), heights[i + 1])
            };
        }
    }

    /// <summary>
    /// Where the cut crosses a wall with sweeps, each sweep's profile as the section sees it -
    /// the actual cornice or skirting shape, standing out from the face - and, where it passes
    /// through an upright sweep, that sweep cut full height.
    /// </summary>
    private static void AddSweepProfiles(
        BimDocument document, SectionMarker marker, Wall wall, WallType type, double bottom, double top,
        IEnumerable<(WallSweep Sweep, Guid ElementId)> all, List<SectionPiece> pieces)
    {
        var sweeps = all.Where(s => s.Sweep.Kind == SweepKind.Sweep).ToList();
        if (sweeps.Count == 0) return;

        var structure = type.Structure;
        var cutLine = WallCurve.Of(marker.Start, marker.End, 0);

        foreach (var crossing in wall.LocationCurve.Crossings(cutLine))
        {
            var along = wall.LocationCurve.Locate(crossing).Along;

            foreach (var (sweep, elementId) in sweeps)
            {
                var material = document.FindMaterial(sweep.MaterialId);
                var shape = sweep.Shape(document);
                IReadOnlyList<(double X, double Y)> outline;

                if (sweep.Vertical)
                {
                    // Cut across an upright sweep: its section is as far out as the profile
                    // reaches at this point along it, the wall's full height.
                    var up = (along - sweep.Along) / sweep.Height + 0.5;
                    if (up <= 0 || up >= 1) continue;

                    var reach = Reach(shape, up);
                    var near = marker.DistanceAlong(wall.PointAt(structure, along, WallSweeps.Across(type, sweep, sweep.Offset)));
                    var far = marker.DistanceAlong(wall.PointAt(structure, along, WallSweeps.Across(type, sweep, sweep.OutAt(reach))));
                    outline = new[] { (near, bottom), (far, bottom), (far, top), (near, top) };
                }
                else
                {
                    var (sweepBottom, sweepTop) = sweep.Span(bottom, top);
                    if (!WallSweeps.Runs(document, wall, type, sweep, sweepBottom, sweepTop)
                            .Any(run => along >= run.From && along <= run.To))
                        continue;

                    outline = shape
                        .Select(p => (
                            X: marker.DistanceAlong(wall.PointAt(structure, along, WallSweeps.Across(type, sweep, sweep.OutAt(p.Out)))),
                            Y: sweepBottom + p.Up * sweep.Height))
                        .ToList();
                }

                pieces.Add(new SectionPiece(
                    new SectionRect(outline.Min(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.X), outline.Max(p => p.Y)),
                    SectionPart.WallLayer,
                    SectionDepth.Cut,
                    material?.CutColour ?? DefaultCut,
                    material?.Name ?? "Sweep",
                    elementId)
                {
                    Shape = outline
                });
            }
        }
    }

    /// <summary>How far out a profile reaches at a height through it, both as fractions of its size.</summary>
    private static double Reach(IReadOnlyList<(double Out, double Up)> shape, double up)
    {
        var reach = 0.0;
        for (var i = 0; i < shape.Count; i++)
        {
            var a = shape[i];
            var b = shape[(i + 1) % shape.Count];
            if ((a.Up - up) * (b.Up - up) > 0 || Math.Abs(b.Up - a.Up) < 1e-12) continue;
            reach = Math.Max(reach, a.Out + (b.Out - a.Out) * (up - a.Up) / (b.Up - a.Up));
        }

        return reach;
    }

    /// <summary>
    /// A piece of a slanted or tapered wall as the section sees it: each side moved along the
    /// cut line by how far the wall has leaned at the bottom and at the top of the piece.
    /// </summary>
    private static SectionPiece Leaned(BimDocument document, SectionMarker marker, Wall wall, WallType type, SectionPiece piece)
    {
        var baseElevation = wall.GetBaseElevation(document);
        var bounds = piece.Bounds;

        double Along(double x, double elevation)
        {
            var point = marker.Start + marker.Direction * x;
            var moved = WallLean.Move(wall, type, point, elevation - baseElevation);
            return x + (moved - point).Dot(marker.Direction);
        }

        // From the bottom left, up the right side and back down the left, with a corner at any
        // bend on the way: the same four corners as ever for a wall that does not bend.
        var heights = new List<double> { bounds.Bottom };
        heights.AddRange(WallLean.Bends(wall, double.PositiveInfinity)
            .Select(bend => baseElevation + bend)
            .Where(elevation => elevation > bounds.Bottom + 1e-6 && elevation < bounds.Top - 1e-6));
        heights.Add(bounds.Top);

        var shape = new List<(double, double)> { (Along(bounds.Left, bounds.Bottom), bounds.Bottom) };
        shape.AddRange(heights.Select(h => (Along(bounds.Right, h), h)));
        shape.AddRange(Enumerable.Reverse(heights).SkipLast(1).Select(h => (Along(bounds.Left, h), h)));

        return piece with { Shape = shape };
    }

    private static void AddWallAs(
        BimDocument document, SectionMarker marker, Wall wall, WallType type, List<SectionPiece> pieces)
    {
        var structure = type.Structure;
        var width = structure.TotalWidth;
        if (width <= 0 || wall.Length <= Epsilon) return;

        var baseElevation = wall.GetBaseElevation(document);
        var profile = WallProfile.Of(document, wall);
        var topElevation = baseElevation + (profile is null ? wall.GetHeight(document) : WallProfile.Top(profile));
        if (topElevation <= baseElevation) return;

        if (wall.IsCurved)
        {
            AddCurvedWall(document, marker, wall, type, baseElevation, topElevation, pieces);
            return;
        }

        var (bodyStart, bodyEnd) = wall.GetBodyCentreline(structure);
        var normal = wall.ExteriorNormal;
        var half = width / 2;

        var glancing = Math.Abs(marker.Direction.Cross(wall.Direction)) < GlancingSine;

        if (glancing ||
            !ClipToBand(marker, bodyStart, bodyEnd, normal, -half, half, out var from, out var to))
        {
            AddSeenWall(document, marker, wall, type, structure, baseElevation, topElevation, pieces);
            return;
        }

        // Where along the wall the cut passes, which is what decides whether it went through
        // a doorway or through solid wall.
        var crossing = marker.Start + marker.Direction * ((from + to) / 2);
        var distanceAlong = (crossing - wall.Start).Dot(wall.Direction);

        var openings = OpeningsAt(document, wall, distanceAlong);
        var solid = profile is null
            ? SolidHeights(document, openings, baseElevation, topElevation)
            : ProfileHeights(document, openings, baseElevation, profile, distanceAlong);

        // A curtain wall embedded here takes its own height out of this wall.
        foreach (var hole in WallHoles.Of(document, wall).Where(h => distanceAlong > h.From && distanceAlong < h.To))
        {
            var (sill, head) = (baseElevation + hole.Sill, baseElevation + hole.Head);
            solid = solid
                .SelectMany(s => s.Top <= sill || s.Bottom >= head
                    ? new[] { s }
                    : new[] { (s.Bottom, Math.Min(s.Top, sill)), (Math.Max(s.Bottom, head), s.Top) })
                .Where(s => s.Item2 - s.Item1 > Epsilon)
                .ToList();
        }

        // A framed wall's core is its frame: cut through its studs, plates and noggings instead.
        var framing = WallFramings.Of(document, wall);

        // A CLT layer cut square across: each layer of lamellas, the cross layers end on (round 240).
        var panelled = Clts.In(document, structure);

        var layerIndex = -1;
        foreach (var (layer, start, end) in structure.GetLayerOffsets())
        {
            layerIndex++;

            // A membrane is a line with no volume: nothing to build or cut.
            if (layer.Thickness <= 0) continue;
            if (framing is not null && (structure.CoreStartIndex < 0 || layerIndex >= structure.CoreStartIndex && layerIndex <= structure.CoreEndIndex)) continue;

            if (panelled is { } clt && ReferenceEquals(layer, clt.Layer))
            {
                var material = document.FindMaterial(layer.MaterialId);
                var (colour, name) = (material?.CutColour ?? DefaultCut, material?.Name ?? "Cross Laminated Timber");
                var scale = clt.Panel.Thickness > 0 ? layer.Thickness / clt.Panel.Thickness : 1;
                var into = start;
                foreach (var (thickness, along) in clt.Panel.Layers)
                {
                    var deep = thickness * scale;
                    if (ClipToBand(marker, bodyStart, bodyEnd, normal, half - (into + deep), half - into, out var lamellaFrom, out var lamellaTo))
                        foreach (var (bottom, top) in solid)
                            pieces.Add(new SectionPiece(new SectionRect(lamellaFrom, bottom, lamellaTo, top), SectionPart.WallLayer, SectionDepth.Cut, along ? colour : EndGrain(colour), name, wall.Id));
                    into += deep;
                }

                continue;
            }

            // Layers are measured from the exterior face inward; the band's signed offsets
            // from the centreline therefore run the other way.
            if (!ClipToBand(marker, bodyStart, bodyEnd, normal, half - end, half - start,
                    out var layerFrom, out var layerTo))
            {
                continue;
            }

            // A band of another material in the layer is cut as itself.
            foreach (var (bottom, top) in solid)
            foreach (var (runBottom, runTop, materialId) in WallBands.Runs(type, layerIndex, bottom, top, baseElevation))
            {
                var material = document.FindMaterial(materialId);
                pieces.Add(new SectionPiece(
                    new SectionRect(layerFrom, runBottom, layerTo, runTop),
                    SectionPart.WallLayer,
                    SectionDepth.Cut,
                    material?.CutColour ?? DefaultCut,
                    material?.Name ?? layer.Function.ToString(),
                    wall.Id));
            }
        }

        if (framing is not null && WallFramings.Mesh(document, framing) is { } frame) AddCut(marker, new[] { frame }, pieces);

        foreach (var (opening, openingType) in openings)
        {
            var (placedSill, placedHeight) = opening.Placed(document, openingType, wall);
            var sill = Math.Max(baseElevation, baseElevation + placedSill);
            var head = Math.Min(topElevation, baseElevation + placedSill + placedHeight);
            if (head <= sill) continue;

            AddOpeningPieces(
                new SectionRect(from, sill, to, head), opening, openingType, SectionDepth.Cut, pieces);
        }
    }

    /// <summary>
    /// A curved wall cut by the section. A straight cut can pass through an arc once, twice or
    /// not at all, and never square to it, so rather than work out where a line meets a
    /// curve, the cut is taken across the wall's drawn outline and each of its layers - the
    /// same outlines the plan draws, joins and all.
    /// </summary>
    private static void AddCurvedWall(
        BimDocument document, SectionMarker marker, Wall wall, WallType type,
        double baseElevation, double topElevation, List<SectionPiece> pieces)
    {
        var structure = type.Structure;
        var half = structure.TotalWidth / 2;

        var (startCut, endCut) = WallJoins.GetEndCuts(document, wall, type);
        var whole = WallJoins.GetBandOutline(wall, type, half, -half, startCut, endCut);
        var crossings = CrossPolygon(marker, whole).ToList();

        if (crossings.Count == 0)
        {
            AddSeenWall(document, marker, wall, type, structure, baseElevation, topElevation, pieces);
            return;
        }

        var layers = structure.GetLayerOffsets()
            .Select((entry, index) => (entry, index))
            .Where(item => item.entry.Layer.Thickness > 0)
            .Select(item => (item.entry.Layer, Index: item.index, Spans: CrossPolygon(marker,
                WallJoins.GetBandOutline(wall, type, half - item.entry.Start, half - item.entry.End, startCut, endCut)).ToList()))
            .ToList();

        foreach (var (from, to) in crossings)
        {
            var middle = marker.Start + marker.Direction * ((from + to) / 2);
            var openings = OpeningsAt(document, wall, wall.Locate(structure, middle).Along);
            var solid = SolidHeights(document, openings, baseElevation, topElevation);

            foreach (var (layer, index, spans) in layers)
            {
                foreach (var (layerFrom, layerTo) in spans)
                {
                    var left = Math.Max(from, layerFrom);
                    var right = Math.Min(to, layerTo);
                    if (right - left <= Epsilon) continue;

                    foreach (var (solidBottom, solidTop) in solid)
                    foreach (var (bottom, top, materialId) in WallBands.Runs(type, index, solidBottom, solidTop, baseElevation))
                    {
                        var material = document.FindMaterial(materialId);
                        pieces.Add(new SectionPiece(
                            new SectionRect(left, bottom, right, top),
                            SectionPart.WallLayer,
                            SectionDepth.Cut,
                            material?.CutColour ?? DefaultCut,
                            material?.Name ?? layer.Function.ToString(),
                            wall.Id));
                    }
                }
            }

            foreach (var (opening, openingType) in openings)
            {
                var (placedSill, placedHeight) = opening.Placed(document, openingType, wall);
                var sill = Math.Max(baseElevation, baseElevation + placedSill);
                var head = Math.Min(topElevation, baseElevation + placedSill + placedHeight);
                if (head <= sill) continue;

                AddOpeningPieces(new SectionRect(from, sill, to, head), opening, openingType, SectionDepth.Cut, pieces);
            }
        }
    }

    /// <summary>
    /// A wall the cut did not slice, drawn as the elevation it presents to the viewer - but
    /// only if it is actually in front of the cut plane and within the view depth.
    /// </summary>
    private static void AddSeenWall(
        BimDocument document,
        SectionMarker marker,
        Wall wall,
        WallType type,
        CompoundStructure structure,
        double baseElevation,
        double topElevation,
        List<SectionPiece> pieces)
    {
        // The footprint of the wall: four corners, or the whole outline of a curved one.
        var half = structure.TotalWidth / 2;
        var corners = WallJoins.GetBandOutline(document, wall, type, half, -half);
        var depths = corners.Select(marker.DepthOf).ToList();

        if (depths.Max() <= Epsilon) return;                 // behind the viewer
        if (depths.Min() >= marker.ViewDepth) return;         // past the far clip

        var alongs = corners.Select(marker.DistanceAlong).ToList();
        var left = Math.Max(0, alongs.Min());
        var right = Math.Min(marker.Length, alongs.Max());
        if (right - left <= Epsilon) return;

        // An edited profile is seen as its outline: each corner where it falls along the section.
        if (WallProfile.Of(document, wall) is { } profile)
        {
            var shape = profile
                .Select(p => (X: marker.DistanceAlong(wall.LocationCurve.PointAt(Math.Clamp(p.X, 0, wall.Length))), Y: baseElevation + p.Y))
                .ToList();

            pieces.Add(new SectionPiece(
                new SectionRect(shape.Min(p => p.X), shape.Min(p => p.Y), shape.Max(p => p.X), shape.Max(p => p.Y)),
                SectionPart.WallFace,
                SectionDepth.Seen,
                type.CoarseScaleFillColour,
                type.Name,
                wall.Id) { Shape = shape });
        }
        else
        {
            pieces.Add(new SectionPiece(
                new SectionRect(left, baseElevation, right, topElevation),
                SectionPart.WallFace,
                SectionDepth.Seen,
                type.CoarseScaleFillColour,
                type.Name,
                wall.Id));
        }

        foreach (var opening in WallOpenings.Of(document, wall))
        {
            var openingType = document.FindType<OpeningType>(opening.TypeId);
            if (openingType is null) continue;

            var (spanFrom, spanTo) = opening.GetSpan(openingType);
            var a = marker.DistanceAlong(wall.LocationCurve.PointAt(spanFrom));
            var b = marker.DistanceAlong(wall.LocationCurve.PointAt(spanTo));

            var openingLeft = Math.Max(left, Math.Min(a, b));
            var openingRight = Math.Min(right, Math.Max(a, b));
            if (openingRight - openingLeft <= Epsilon) continue;

            var (placedSill, placedHeight) = opening.Placed(document, openingType, wall);

            var sill = Math.Max(baseElevation, baseElevation + placedSill);
            var head = Math.Min(topElevation, baseElevation + placedSill + placedHeight);
            if (head <= sill) continue;

            AddOpeningPieces(
                new SectionRect(openingLeft, sill, openingRight, head),
                opening, openingType, SectionDepth.Seen, pieces);
        }
    }

    private static void AddOpeningPieces(
        SectionRect bounds,
        Opening opening,
        OpeningType openingType,
        SectionDepth depth,
        List<SectionPiece> pieces)
    {
        if (opening is Window)
        {
            pieces.Add(new SectionPiece(
                bounds, SectionPart.Glazing, depth, GlazingColour, openingType.Name, opening.Id));
        }
        else
        {
            pieces.Add(new SectionPiece(
                bounds, SectionPart.DoorLeaf, depth, LeafColour, openingType.Name, opening.Id));
        }
    }

    /// <summary>Openings whose span covers this distance along the wall.</summary>
    private static List<(Opening Opening, OpeningType Type)> OpeningsAt(
        BimDocument document, Wall wall, double distanceAlong)
    {
        var found = new List<(Opening, OpeningType)>();

        foreach (var opening in WallOpenings.Of(document, wall))
        {
            var type = document.FindType<OpeningType>(opening.TypeId);
            if (type is null) continue;

            var (from, to) = opening.GetSpan(type);
            if (distanceAlong > from && distanceAlong < to) found.Add((opening, type));
        }

        return found;
    }

    /// <summary>
    /// The heights at which the wall is still solid once its openings have been taken out of
    /// it - the same idea as the solid runs along a wall in plan, turned on its side.
    /// </summary>
    /// <summary>
    /// A curtain wall in section. Where the cut crosses it: through a mullion, the mullion full
    /// height; otherwise the panels of that bay and the transoms between them. Beyond the cut,
    /// its grid seen face-on: every panel and mullion.
    /// </summary>
    private static void AddCurtainWall(
        BimDocument document, SectionMarker marker, Wall wall, CurtainLayout layout, List<SectionPiece> pieces)
    {
        var type = layout.Type;
        var body = type.Body;
        var structure = body.Structure;
        var bottom = wall.GetBaseElevation(document);
        var panelHalf = type.PanelThickness / 2;

        var glass = document.FindMaterial(type.GlassMaterialId);
        var solid = document.FindMaterial(type.SolidMaterialId);
        Material? Metal(CurtainMullion mullion) => document.FindMaterial(mullion.Type?.MaterialId ?? type.MullionMaterialId);

        // A mullion's faces across the wall: its box out to its cover cap, about its offset.
        (double Outer, double Inner) Across(CurtainMullion mullion) => mullion.Type is { } made
            ? (made.Offset + (made.Shape == MullionShape.Circular ? made.FaceWidth : made.Thickness) / 2 + (made.Shape == MullionShape.Circular || made.IsCorner ? 0 : made.CapDepth),
               made.Offset - (made.Shape == MullionShape.Circular ? made.FaceWidth : made.Thickness) / 2)
            : (type.MullionThickness / 2, -type.MullionThickness / 2);

        SectionPiece Piece(double left, double right, double low, double high, SectionPart part, SectionDepth depth, Material? material, ColourRgb fallback) =>
            new(new SectionRect(Math.Min(left, right), bottom + low, Math.Max(left, right), bottom + high), part, depth,
                (depth == SectionDepth.Cut ? material?.CutColour : material?.SurfaceColour) ?? fallback,
                material?.Name ?? type.Name, wall.Id);

        // Where the section line crosses the wall, as distances along it.
        var line = WallCurve.Of(marker.Start, marker.End, 0);
        var crossings = line.Crossings(wall.LocationCurve)
            .Select(p => wall.Locate(structure, p).Along)
            .Where(s => s >= -Epsilon && s <= layout.Length + Epsilon)
            .ToList();

        if (crossings.Count > 0)
        {
            foreach (var s in crossings)
            {
                double X(double across) => marker.DistanceAlong(wall.PointAt(structure, s, across));

                var through = layout.Mullions.FirstOrDefault(m => m.IsVertical && s >= m.From && s <= m.To);
                if (through is not null)
                {
                    var (outer, inner) = Across(through);
                    pieces.Add(Piece(X(outer), X(inner), through.BottomAt(s), through.TopAt(s),
                        SectionPart.Frame, SectionDepth.Cut, Metal(through), DefaultCut));
                    continue;
                }

                foreach (var found in layout.Cells.Where(c => s >= c.From && s <= c.To))
                {
                    // Under a sloping top, only as high as the rake comes here.
                    var cell = found with { ClearTop = Math.Min(found.ClearTop, layout.TopAt(s) - layout.TopInset) };
                    if (cell.ClearTop - cell.ClearBottom <= Epsilon) continue;

                    var piece = cell.Kind switch
                    {
                        // Whatever the glass is: clear glass keeps its material, the rest read as themselves,
                        // and laminated glass is drawn thicker because it is two panes bonded together.
                        CurtainPanelKind.Glazed => Piece(
                            X(CurtainGlassLook.ThicknessOf(cell.Glass, panelHalf)), X(-CurtainGlassLook.ThicknessOf(cell.Glass, panelHalf)),
                            cell.ClearBottom, cell.ClearTop, SectionPart.Glazing, SectionDepth.Cut,
                            cell.Glass == CurtainGlass.Clear ? glass : null, CurtainGlassLook.ColourOf(cell.Glass, GlazingColour)),
                        CurtainPanelKind.Solid => Piece(X(panelHalf), X(-panelHalf), cell.ClearBottom, cell.ClearTop, SectionPart.WallLayer, SectionDepth.Cut, solid, DefaultCut),
                        CurtainPanelKind.Door => Piece(X(panelHalf), X(-panelHalf), cell.ClearBottom, cell.ClearTop, SectionPart.DoorLeaf, SectionDepth.Cut, null, LeafColour),
                        _ => null
                    };
                    if (piece is not null) pieces.Add(piece);
                }

                foreach (var transom in layout.Mullions.Where(m => !m.IsVertical && s >= m.From && s <= m.To))
                    if (transom.TopAt(s) - transom.BottomAt(s) > Epsilon)
                    {
                        var (outer, inner) = Across(transom);
                        pieces.Add(Piece(X(outer), X(inner), transom.BottomAt(s), transom.TopAt(s), SectionPart.Frame, SectionDepth.Cut, Metal(transom), DefaultCut));
                    }
            }

            return;
        }

        // Not cut: seen, if it is in front of the section and within its depth.
        var outline = CurtainGeometry.Band(wall, body, 0, layout.Length, body.Width / 2, -body.Width / 2);
        var depths = outline.Select(marker.DepthOf).ToList();
        if (depths.Max() <= Epsilon || depths.Min() >= marker.ViewDepth) return;

        double Seen(double along) => marker.DistanceAlong(wall.PointAt(structure, along, 0));

        // Seen square-on, a face may slope along its top or bottom: under the rake of a glazed gable.
        SectionPiece Face(double from, double to, double lowFrom, double lowTo, double highFrom, double highTo,
            SectionPart part, Material? material, ColourRgb fallback)
        {
            var (a, b) = (Seen(from), Seen(to));
            return Piece(a, b, Math.Min(lowFrom, lowTo), Math.Max(highFrom, highTo), part, SectionDepth.Seen, material, fallback) with
            {
                Shape = new[] { (a, bottom + lowFrom), (b, bottom + lowTo), (b, bottom + highTo), (a, bottom + highFrom) }
            };
        }

        foreach (var cell in layout.Cells.Where(c => c.Kind != CurtainPanelKind.Empty && c.ClearTo > c.ClearFrom && c.ClearTop > c.ClearBottom))
        foreach (var (from, to, low, topFrom, topTo) in layout.ClearPieces(cell))
        {
            pieces.Add(cell.Kind switch
            {
                CurtainPanelKind.Solid => Face(from, to, low, low, topFrom, topTo, SectionPart.WallFace, solid, DefaultCut),
                CurtainPanelKind.Door => Face(from, to, low, low, topFrom, topTo, SectionPart.DoorLeaf, null, LeafColour),
                _ => Face(from, to, low, low, topFrom, topTo, SectionPart.Glazing,
                    cell.Glass == CurtainGlass.Clear ? glass : null, CurtainGlassLook.ColourOf(cell.Glass, GlazingColour))
            });
        }

        foreach (var mullion in layout.Mullions)
            pieces.Add(Face(mullion.From, mullion.To, mullion.Bottom, mullion.BottomAt(mullion.To), mullion.Top, mullion.TopAt(mullion.To),
                SectionPart.Frame, Metal(mullion), DefaultCut));
    }

    /// <summary>
    /// The heights a wall with an edited profile is solid at, this far along it: the spans of
    /// its outline there, less any door or window.
    /// </summary>
    private static List<(double Bottom, double Top)> ProfileHeights(
        BimDocument document,
        List<(Opening Opening, OpeningType Type)> openings,
        double baseElevation,
        IReadOnlyList<Point2D> profile,
        double along)
    {
        var spans = WallProfile.HeightsAt(profile, along).Select(s => (Bottom: baseElevation + s.Bottom, Top: baseElevation + s.Top)).ToList();

        foreach (var (opening, openingType) in openings)
        {
            var (placedSill, placedHeight) = opening.Placed(document, openingType, outline: profile);
            var sill = baseElevation + placedSill;
            var head = sill + placedHeight;

            spans = spans
                .SelectMany(s => s.Top <= sill || s.Bottom >= head
                    ? new[] { s }
                    : new[] { (s.Bottom, Math.Min(s.Top, sill)), (Math.Max(s.Bottom, head), s.Top) })
                .Where(s => s.Item2 - s.Item1 > Epsilon)
                .ToList();
        }

        return spans;
    }

    private static List<(double Bottom, double Top)> SolidHeights(
        BimDocument document,
        List<(Opening Opening, OpeningType Type)> openings,
        double baseElevation,
        double topElevation)
    {
        var runs = new List<(double Bottom, double Top)>();
        if (openings.Count == 0) return new List<(double, double)> { (baseElevation, topElevation) };

        var holes = openings
            .Select(entry =>
            {
                var (placedSill, placedHeight) = entry.Opening.Placed(document, entry.Type);
                var sill = Math.Max(baseElevation, baseElevation + placedSill);
                var head = Math.Min(topElevation, baseElevation + placedSill + placedHeight);
                return (Sill: sill, Head: head);
            })
            .Where(hole => hole.Head > hole.Sill)
            .OrderBy(hole => hole.Sill)
            .ToList();

        var cursor = baseElevation;

        foreach (var (sill, head) in holes)
        {
            if (sill > cursor) runs.Add((cursor, sill));
            cursor = Math.Max(cursor, head);
        }

        if (cursor < topElevation) runs.Add((cursor, topElevation));
        return runs;
    }

    // ---- slabs -----------------------------------------------------------------

    private static void AddSlab(
        BimDocument document, SectionMarker marker, Slab slab, List<SectionPiece> pieces, Func<Element, bool> shows)
    {
        var type = document.FindType<SlabType>(slab.TypeId);
        if (type is null || slab.Boundary.Count < 3) return;

        var structure = type.Structure;
        if (structure.TotalWidth <= 0) return;

        // A pitched roof is cut as the sloping thing it is.
        // A roof stands on its base and may slope, so it is cut by its own rule.
        if (slab is Roof roof)
        {
            AddRoof(document, marker, roof, structure, pieces, FramedLayer(document, roof, type, shows));
            return;
        }

        // The level is the slab's upper surface and its layers build downward from there,
        // which is the order a floor build-up is specified in.
        var top = (document.FindLevel(slab.LevelId)?.Elevation ?? 0) + slab.HeightOffset;

        // Less the shafts through it, and cut back from the curtain walls in front of it: where
        // the cut crosses a shaft or the slot at its edge, there is no floor.
        var spans = SlabEdges.IsCut(document, slab)
            ? SlabEdges.Regions(document, slab).SelectMany(region => CrossShape(marker, Shafts.Loops(region))).ToList()
            : CrossPolygon(marker, slab.Boundary).ToList();

        // The fire stop in that slot, packed the depth of the floor.
        var fireStop = document.Materials.FirstOrDefault(material => material.Name == ModelMeshBuilder.FireStopMaterial);
        foreach (var stop in SlabEdges.FireStops(document, slab))
        foreach (var (from, to) in CrossPolygon(marker, stop))
            pieces.Add(new SectionPiece(
                new SectionRect(from, top - structure.TotalWidth, to, top),
                SectionPart.SlabLayer,
                SectionDepth.Cut,
                fireStop?.CutColour ?? ColourRgb.FromHex("C9B874"),
                ModelMeshBuilder.FireStopMaterial,
                slab.Id));

        // A profiled deck under a floor: its ribs and sheet as the cut finds them (round 238).
        var decked = slab is Floor ? Decks.In(document, structure) : null;
        var filled = decked is { } found ? Decks.FillOf(structure, found.Index) : null;

        // Hollowcore units: each unit and its cores as the cut finds them (round 239).
        var laid = slab is Floor ? Hollowcores.In(document, structure) : null;

        // CLT panels: each layer of lamellas (round 240).
        var panelled = slab is Floor ? Clts.In(document, structure) : null;

        // A framed floor's joists are cut themselves: nothing of their layer is, but what is laid between them (round 251).
        var framed = FramedLayer(document, slab, type, shows);

        foreach (var (from, to) in spans)
        {
            foreach (var (layer, start, end) in structure.GetLayerOffsets())
            {
                if (layer.Thickness <= 0 || ReferenceEquals(layer, framed)) continue;

                if (panelled is { } clt && ReferenceEquals(layer, clt.Layer))
                {
                    var (along, _) = Decks.Ways(slab);
                    var across = Math.Abs(marker.Direction.Dot(along)) < Math.Sqrt(0.5);
                    CutLamellas(document, clt.Panel, layer, top - start, from, to, across, SectionPart.SlabLayer, slab.Id, pieces);
                    continue;
                }

                if (laid is { } units && ReferenceEquals(layer, units.Layer))
                {
                    CutPlanks(document, marker, slab, units.Unit, layer, top - start, from, to, pieces);
                    continue;
                }

                if (decked is { } deckLayer && ReferenceEquals(layer, deckLayer.Layer))
                {
                    CutDeck(document, marker, slab, deckLayer.Deck, layer, filled, top - start, from, to, pieces);
                    continue;
                }

                var material = document.FindMaterial(layer.MaterialId);

                pieces.Add(new SectionPiece(
                    new SectionRect(from, top - end, to, top - start),
                    SectionPart.SlabLayer,
                    SectionDepth.Cut,
                    material?.CutColour ?? DefaultCut,
                    material?.Name ?? layer.Function.ToString(),
                    slab.Id));
            }
        }
    }

    /// <summary>
    /// Where a cut goes through a CLT layer, from so far to so far along it, its top so high: each layer of lamellas its own band, those the cut meets end on -
    /// the layers along the panel where it cuts across them, the cross layers where it runs along them - a shade darker (round 240).
    /// </summary>
    private static void CutLamellas(BimDocument document, CltType panel, MaterialLayer layer, double top, double from, double to, bool acrossThem, SectionPart part, Guid id, List<SectionPiece> pieces)
    {
        var material = document.FindMaterial(layer.MaterialId);
        var (colour, name) = (material?.CutColour ?? DefaultCut, material?.Name ?? "Cross Laminated Timber");
        var scale = panel.Thickness > 0 ? layer.Thickness / panel.Thickness : 1;
        var at = top;
        foreach (var (thickness, along) in panel.Layers)
        {
            var deep = thickness * scale;
            pieces.Add(new SectionPiece(new SectionRect(from, at - deep, to, at), part, SectionDepth.Cut, along == acrossThem ? EndGrain(colour) : colour, name, id));
            at -= deep;
        }
    }

    /// <summary>
    /// The layer of a floor or roof its timber frame is cut in place of: the space between its joists, or the timber standing for them. Null
    /// for one not framed, or with insulation between them, which is cut behind them.
    /// </summary>
    private static MaterialLayer? FramedLayer(BimDocument document, Slab slab, SlabType type, Func<Element, bool> shows) =>
        slab is Floor or Roof && SlabFramings.Of(document, slab) is { } framing && shows(framing) && SlabFramings.LayerOf(document, type) is { } framed
        && !SlabFramings.IsFilled(document, framed.Layer) && SlabFramings.Layout(document, framing).Count > 0 ? framed.Layer : null;

    /// <summary>Whether a section's line comes over a floor or a roof.</summary>
    private static bool Crosses(SectionMarker marker, Slab slab) =>
        slab.Boundary.Count >= 3 && CrossPolygon(marker, slab.Boundary).Any();

    /// <summary>Timber cut end on: a shade darker than along its grain.</summary>
    public static ColourRgb EndGrain(ColourRgb colour) => new((byte)(colour.R * 0.82), (byte)(colour.G * 0.82), (byte)(colour.B * 0.82));

    /// <summary>
    /// Where a cut goes through a floor's hollowcore units, from so far to so far along it: across them, each unit's concrete with its cores round
    /// holes through it, drawn out as the cut slants across them, a joint between each and the next; along them, the unit the cut runs in, cut over
    /// and under a core where it runs through one (round 239).
    /// </summary>
    private static void CutPlanks(BimDocument document, SectionMarker marker, Slab slab, HollowcoreType unit, MaterialLayer layer, double top,
        double from, double to, List<SectionPiece> pieces)
    {
        const double joint = 5;
        var material = document.FindMaterial(layer.MaterialId);
        var (colour, name) = (material?.CutColour ?? DefaultCut, material?.Name ?? "Hollowcore");
        var (along, across) = Decks.Ways(slab);
        var (dirU, dirV) = (marker.Direction.Dot(along), marker.Direction.Dot(across));
        var (u0, v0) = (marker.Start.X * along.X + marker.Start.Y * along.Y, marker.Start.X * across.X + marker.Start.Y * across.Y);
        var (bottom, middle, r) = (top - unit.Depth, top - unit.Depth / 2, unit.CoreDiameter / 2);
        var planks = Hollowcores.Planks(slab, unit);

        void Add(double a, double b, double low, double high, IReadOnlyList<IReadOnlyList<(double X, double Y)>>? cores = null)
        {
            var (left, right) = (Math.Max(from, Math.Min(a, b)), Math.Min(to, Math.Max(a, b)));
            if (right - left < 1 || high - low < 1) return;
            pieces.Add(new SectionPiece(new SectionRect(left, low, right, high), SectionPart.SlabLayer, SectionDepth.Cut, colour, name, slab.Id) { Cuts = cores });
        }

        if (Math.Abs(dirV) >= 0.05)
        {
            // Across the units: each one the cut crosses where it lies, its cores where they are across it.
            double At(double v) => (v - v0) / dirV;
            foreach (var plank in planks)
            {
                var u = u0 + dirU * At(plank.Across + plank.Width / 2);
                if (!plank.Stretches.Any(stretch => u >= stretch.From - 1 && u <= stretch.To + 1)) continue;
                var cores = unit.CoreCentres.Where(x => x - r >= joint + 10 && x + r <= plank.Width - joint - 10)
                    .Select(x => (IReadOnlyList<(double X, double Y)>)Hollowcores.Circle(0, 0, r).Select(point => (At(plank.Across + x + point.X), middle + point.Y)).ToList()).ToList();
                Add(At(plank.Across + joint), At(plank.Across + plank.Width - joint), bottom, top, cores);
            }

            return;
        }

        // Along the units: the one the cut runs in, how far across it, over the stretches it lies.
        if (Math.Abs(dirU) < 1e-9 || planks.FirstOrDefault(plank => v0 >= plank.Across && v0 <= plank.Across + plank.Width) is not { Stretches: not null } within) return;
        var off = unit.CoreCentres.Select(x => Math.Abs(v0 - within.Across - x)).DefaultIfEmpty(double.MaxValue).Min();
        var half = off < r ? Math.Sqrt(r * r - off * off) : 0;
        foreach (var (start, end) in within.Stretches)
        {
            var (a, b) = ((start - u0) / dirU, (end - u0) / dirU);
            if (half <= 0) Add(a, b, bottom, top);
            else
            {
                Add(a, b, bottom, middle - half);
                Add(a, b, middle + half, top);
            }
        }
    }

    /// <summary>
    /// Where a cut goes through a floor's profiled deck, from so far to so far along it: across the ribs, each rib's concrete and the sheet over
    /// each rib spacing in their own shapes, drawn out as the cut slants across them; along the ribs, the depth of concrete and the sheet at the
    /// place across them the cut runs (round 238).
    /// </summary>
    private static void CutDeck(BimDocument document, SectionMarker marker, Slab slab, DeckType deck, MaterialLayer layer, MaterialLayer? filled, double top,
        double from, double to, List<SectionPiece> pieces)
    {
        var steel = document.FindMaterial(deck.MaterialId == Guid.Empty ? layer.MaterialId : deck.MaterialId);
        var fill = filled is null ? null : document.FindMaterial(filled.MaterialId);
        var (steelColour, fillColour) = (steel?.CutColour ?? ColourRgb.FromHex("858B90"), fill?.CutColour ?? DefaultCut);
        var (along, across) = Decks.Ways(slab);
        var (dirU, dirV) = (marker.Direction.Dot(along), marker.Direction.Dot(across));
        var (u0, v0) = (marker.Start.X * along.X + marker.Start.Y * along.Y, marker.Start.X * across.X + marker.Start.Y * across.Y);
        var ribs = Decks.Ribs(slab, deck);

        void Add(IReadOnlyList<(double X, double Y)> shape, ColourRgb colour, string name)
        {
            var clipped = ClipBetween(shape, from, to);
            if (clipped.Count < 3) return;
            pieces.Add(new SectionPiece(new SectionRect(clipped.Min(p => p.X), clipped.Min(p => p.Y), clipped.Max(p => p.X), clipped.Max(p => p.Y)),
                SectionPart.SlabLayer, SectionDepth.Cut, colour, name, slab.Id) { Shape = clipped });
        }

        if (Math.Abs(dirV) >= 0.05)
        {
            // Across the ribs: where the cut crosses each rib's middle, if the rib is there, its concrete and the sheet over its spacing.
            foreach (var rib in ribs)
            {
                var at = (rib.Across - v0) / dirV;
                if (at < from - deck.Pitch / Math.Abs(dirV) || at > to + deck.Pitch / Math.Abs(dirV)) continue;
                var u = u0 + dirU * at;
                if (!rib.Stretches.Any(stretch => u >= stretch.From - 1 && u <= stretch.To + 1)) continue;
                (double X, double Y) Placed((double Across, double Down) point) => ((rib.Across + point.Across - v0) / dirV, top + point.Down);
                if (filled is not null) Add(Decks.RibSection(deck).Select(Placed).ToList(), fillColour, fill?.Name ?? "Concrete");
                Add(Decks.SheetBand(deck, 1).Select(Placed).ToList(), steelColour, steel?.Name ?? "Structural Deck");
            }

            return;
        }

        // Along the ribs: the nearest rib's middle, how deep the concrete goes where the cut runs and the sheet under it there, over the stretches of it the cut runs along.
        if (ribs.Count == 0 || Math.Abs(dirU) < 1e-9) return;
        var nearest = ribs.MinBy(rib => Math.Abs(rib.Across - v0))!;
        var off = Math.Abs(v0 - nearest.Across);
        var down = off <= Math.Min(deck.RibBottom, deck.RibTop) / 2 ? -deck.Depth
            : off < deck.RibTop / 2 && !deck.ReEntrant ? -deck.Depth * (deck.RibTop / 2 - off) / ((deck.RibTop - deck.RibBottom) / 2)
            : 0;
        foreach (var (start, end) in nearest.Stretches)
        {
            var (a, b) = ((start - u0) / dirU, (end - u0) / dirU);
            var (left, right) = (Math.Max(from, Math.Min(a, b)), Math.Min(to, Math.Max(a, b)));
            if (right - left < 1) continue;
            if (filled is not null && down < 0)
                Add(new[] { (left, top + down), (right, top + down), (right, top), (left, top) }, fillColour, fill?.Name ?? "Concrete");
            var t = Math.Max(1, deck.Thickness);
            Add(new[] { (left, top + down - t), (right, top + down - t), (right, top + down), (left, top + down) }, steelColour, steel?.Name ?? "Structural Deck");
        }
    }

    /// <summary>A shape cut to what lies between two places along the section, from so far to so far: its parts outside left off.</summary>
    private static List<(double X, double Y)> ClipBetween(IReadOnlyList<(double X, double Y)> shape, double from, double to)
    {
        List<(double X, double Y)> Clip(IReadOnlyList<(double X, double Y)> points, double at, bool keepAbove)
        {
            var kept = new List<(double X, double Y)>();
            for (var i = 0; i < points.Count; i++)
            {
                var (p, q) = (points[i], points[(i + 1) % points.Count]);
                bool In((double X, double Y) point) => keepAbove ? point.X >= at : point.X <= at;
                if (In(p)) kept.Add(p);
                if (In(p) != In(q))
                {
                    var t = (at - p.X) / (q.X - p.X);
                    kept.Add((at, p.Y + (q.Y - p.Y) * t));
                }
            }

            return kept;
        }

        return Clip(Clip(shape, from, true), to, false);
    }

    /// <summary>
    /// A pitched roof where a section cuts it.
    ///
    /// Each face is cut on its own. Within one face the roof is a plane and the cut is a
    /// straight line, so the piece is a parallelogram sloping at the pitch - exact, rather
    /// than a staircase of little rectangles pretending to be a slope. Where the cut crosses
    /// a ridge it crosses from one face to the next, and the two pieces meet there.
    /// </summary>
    private static void AddRoof(
        BimDocument document, SectionMarker marker, Roof roof, CompoundStructure structure,
        List<SectionPiece> pieces, MaterialLayer? framed)
    {
        var origin = marker.Start;
        var ray = marker.Direction;

        // The same pieces the 3D model is built from, eave cuts included, so the cut through
        // the roof and the roof itself agree.
        foreach (var layer in RoofSolid.Pieces(document, roof).Where(piece => !ReferenceEquals(piece.Layer, framed)).GroupBy(piece => piece.Layer))
        {
            var material = document.FindMaterial(layer.Key.MaterialId);

            // Each stretch of this layer the cut crosses: where it starts and ends along the
            // cut, and its underside and top at each end.
            var spans = layer
                .SelectMany(piece => CrossPolygon(marker, piece.Outline).Select(span =>
                {
                    var start = origin + ray * span.From;
                    var end = origin + ray * span.To;
                    return (span.From, span.To,
                        Bottom: (From: piece.Bottom.HeightAt(start), To: piece.Bottom.HeightAt(end)),
                        Top: (From: piece.Top.HeightAt(start), To: piece.Top.HeightAt(end)));
                }))
                .OrderBy(span => span.From)
                .ToList();

            // Stretches that follow on from each other are one piece of the layer, drawn as
            // one outline: the joins between them are where the eave cut changes, not edges
            // of anything, and a section that drew them would show seams that are not there.
            var run = new List<(double From, double To, (double From, double To) Bottom, (double From, double To) Top)>();

            void Flush()
            {
                if (run.Count == 0) return;

                var shape = run.Select(span => (span.From, span.Bottom.From))
                    .Append((run[^1].To, run[^1].Bottom.To))
                    .Concat(run.AsEnumerable().Reverse().Select(span => (span.To, span.Top.To)))
                    .Append((run[0].From, run[0].Top.From))
                    .ToList();

                pieces.Add(new SectionPiece(
                    new SectionRect(run[0].From, shape.Min(corner => corner.Item2), run[^1].To, shape.Max(corner => corner.Item2)),
                    SectionPart.SlabLayer,
                    SectionDepth.Cut,
                    material?.CutColour ?? DefaultCut,
                    material?.Name ?? layer.Key.Function.ToString(),
                    roof.Id)
                {
                    Shape = shape
                });

                run.Clear();
            }

            foreach (var span in spans)
            {
                if (run.Count > 0 &&
                    (Math.Abs(span.From - run[^1].To) > 1e-3 ||
                     Math.Abs(span.Top.From - run[^1].Top.To) > 1e-3 ||
                     Math.Abs(span.Bottom.From - run[^1].Bottom.To) > 1e-3))
                {
                    Flush();
                }

                run.Add(span);
            }

            Flush();
        }

        AddRoofSeen(document, marker, roof, pieces, framed);
    }

    /// <summary>
    /// What is seen of a roof beyond the cut: each face in front of the viewer, within the
    /// section's depth, drawn where it lies - the far slope and the hipped ends rising over the
    /// rooms, as the inside of the roof is seen from below, its underside toward the viewer. A
    /// face seen edge on, as the slopes of a gable cut across its ridge are, shows nothing.
    /// </summary>
    private static void AddRoofSeen(BimDocument document, SectionMarker marker, Roof roof, List<SectionPiece> pieces, MaterialLayer? framed)
    {
        // The underside's layer: the lowest of them.
        var underside = RoofSolid.Pieces(document, roof).Where(piece => !ReferenceEquals(piece.Layer, framed))
            .GroupBy(piece => piece.Layer)
            .OrderBy(layer => layer.Min(piece => piece.Bottom.HeightAt(piece.Outline[0])))
            .FirstOrDefault();
        if (underside is null) return;

        var material = document.FindMaterial(underside.Key.MaterialId);

        foreach (var piece in underside)
        {
            // Only what is in front of the viewer and not past the far clip, and within the
            // width of the section.
            var seen = ClipTo(piece.Outline, point => marker.DepthOf(point), 0, marker.ViewDepth);
            seen = ClipTo(seen, marker.DistanceAlong, 0, marker.Length);
            if (seen.Count < 3) continue;

            var shape = seen.Select(point => (X: marker.DistanceAlong(point), Y: piece.Bottom.HeightAt(point))).ToList();
            if (Math.Abs(Polygon2D.SignedArea(shape.Select(corner => new Point2D(corner.X, corner.Y)).ToList())) < 1000) continue;

            pieces.Add(new SectionPiece(
                new SectionRect(shape.Min(c => c.X), shape.Min(c => c.Y), shape.Max(c => c.X), shape.Max(c => c.Y)),
                SectionPart.SlabLayer,
                SectionDepth.Seen,
                material?.SurfaceColour ?? DefaultCut,
                material?.Name ?? underside.Key.Function.ToString(),
                roof.Id)
            {
                Shape = shape,
                // Ordered by where it is lowest - its eave, where it meets the walls it stands on - so
                // a wall in front of that edge hides what of the roof is behind it.
                Distance = marker.DepthOf(seen.MinBy(point => piece.Bottom.HeightAt(point)))
            });
        }
    }

    /// <summary>The part of a plan outline where a measure of its points lies between two values.</summary>
    private static List<Point2D> ClipTo(IReadOnlyList<Point2D> outline, Func<Point2D, double> measure, double low, double high)
    {
        var kept = outline.ToList();
        foreach (var (limit, below) in new[] { (low, false), (high, true) })
        {
            if (kept.Count == 0) break;

            double Inside(Point2D point) => below ? limit - measure(point) : measure(point) - limit;
            var next = new List<Point2D>();
            for (var i = 0; i < kept.Count; i++)
            {
                var (a, b) = (kept[i], kept[(i + 1) % kept.Count]);
                var (da, db) = (Inside(a), Inside(b));
                if (da >= 0) next.Add(a);
                if ((da >= 0) != (db >= 0)) next.Add(a + (b - a) * (da / (da - db)));
            }

            kept = next;
        }

        return kept;
    }

    /// <summary>
    /// An architectural column where a section cuts through it: its section run between what it
    /// stands on and what it reaches, in the material it is built of.
    ///
    /// A column joined to a wall is cut as that wall is - it takes the wall's material and its
    /// fill - so the section reads as one piece of construction, which is the same rule the
    /// plan follows. It is what makes a pier in a wall look like a thicker piece of that wall
    /// rather than a column that happens to be standing in it.
    /// </summary>
    private static void AddColumn(
        BimDocument document, SectionMarker marker, Column column, List<SectionPiece> pieces)
    {
        if (document.FindType<ColumnType>(column.TypeId) is not { } type) return;
        if (type.Width <= 0 || type.Depth <= 0) return;

        var bottom = column.GetBaseElevation(document);
        var top = column.GetTopElevation(document);
        if (top - bottom <= Epsilon) return;

        var material = document.FindMaterial(ColumnJoins.CutMaterial(document, column, type));

        // Less whatever wall it is buried in: what is inside the masonry is not there to cut.
        var section = ColumnJoins.CutByWalls(
            document, column, type, column.SectionAt(type), (bottom + top) / 2);

        if (section.IsEmpty) return;

        foreach (var (from, to) in CrossPolygon(marker, section.Outer))
        {
            pieces.Add(new SectionPiece(
                new SectionRect(from, bottom, to, top),
                SectionPart.WallLayer,
                SectionDepth.Cut,
                material?.CutColour ?? DefaultCut,
                material?.Name ?? type.Name,
                column.Id));
        }
    }

    // ---- clipping --------------------------------------------------------------

    /// <summary>
    /// Finds the stretch of the cut line that lies inside a band: the strip swept between two
    /// signed offsets either side of the segment <paramref name="a"/> to <paramref name="b"/>.
    /// One wall layer is such a band, and so is a whole wall.
    ///
    /// Returned distances are measured along the cut line from its start, already clamped to
    /// its ends, so they are the drawing's own X coordinates.
    /// </summary>
    private static bool ClipToBand(
        SectionMarker marker,
        Point2D a,
        Point2D b,
        Vector2D normal,
        double offsetLow,
        double offsetHigh,
        out double from,
        out double to)
    {
        from = 0;
        to = marker.Length;

        var direction = (b - a).NormalisedOrDefault(Vector2D.UnitX);
        var origin = marker.Start;
        var ray = marker.Direction;

        var inside =
            Clip(a, -direction, origin, ray, ref from, ref to) &&
            Clip(b, direction, origin, ray, ref from, ref to) &&
            Clip(a + normal * offsetHigh, normal, origin, ray, ref from, ref to) &&
            Clip(a + normal * offsetLow, -normal, origin, ray, ref from, ref to);

        return inside && to - from > Epsilon;
    }

    /// <summary>
    /// Trims the run [<paramref name="from"/>, <paramref name="to"/>] to the inside of one
    /// half-plane - the side of the line through <paramref name="origin"/> that
    /// <paramref name="outward"/> points away from.
    /// </summary>
    private static bool Clip(
        Point2D origin,
        Vector2D outward,
        Point2D rayOrigin,
        Vector2D rayDirection,
        ref double from,
        ref double to)
    {
        var distance = (rayOrigin - origin).Dot(outward);
        var rate = rayDirection.Dot(outward);

        // Running along the boundary: the whole ray is on one side of it or the other.
        if (Math.Abs(rate) < Epsilon) return distance <= 0;

        var crossing = -distance / rate;

        if (rate > 0) to = Math.Min(to, crossing);
        else from = Math.Max(from, crossing);

        return from <= to;
    }

    /// <summary>
    /// The stretches of the cut line that fall inside a closed outline. Concave outlines give
    /// more than one, which is why this returns spans rather than a single range.
    /// </summary>
    private static IEnumerable<(double From, double To)> CrossPolygon(
        SectionMarker marker, IReadOnlyList<Point2D> polygon) =>
        CrossShape(marker, new[] { polygon });

    /// <summary>
    /// The stretches of the cut line inside a shape of several loops - an outline and the holes
    /// in it: inside the outline and out of every hole.
    /// </summary>
    private static IEnumerable<(double From, double To)> CrossShape(
        SectionMarker marker, IReadOnlyList<IReadOnlyList<Point2D>> loops)
    {
        var length = marker.Length;
        var origin = marker.Start;
        var ray = marker.Direction;

        var breaks = new List<double> { 0, length };

        foreach (var polygon in loops)
        for (var i = 0; i < polygon.Count; i++)
        {
            var a = polygon[i];
            var edge = polygon[(i + 1) % polygon.Count] - a;

            var denominator = ray.Cross(edge);
            if (Math.Abs(denominator) < Epsilon) continue;

            var offset = a - origin;
            var alongEdge = offset.Cross(ray) / denominator;
            if (alongEdge is < 0 or > 1) continue;

            var alongRay = offset.Cross(edge) / denominator;
            if (alongRay > 0 && alongRay < length) breaks.Add(alongRay);
        }

        breaks.Sort();

        for (var i = 0; i + 1 < breaks.Count; i++)
        {
            var from = breaks[i];
            var to = breaks[i + 1];
            if (to - from <= Epsilon) continue;

            // Testing the middle of each stretch is what makes this work for a concave
            // outline: counting crossings alone cannot say which stretches are the inside.
            if (PolygonBoolean.Inside(loops, origin + ray * ((from + to) / 2))) yield return (from, to);
        }
    }
}
