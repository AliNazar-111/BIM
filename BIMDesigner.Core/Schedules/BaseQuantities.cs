using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Core.Schedules;

/// <summary>What a quantity measures, and so its unit here: millimetres, square or cubic millimetres, kilograms, or a count.</summary>
public enum QuantityKind
{
    Length,
    Area,
    Volume,
    Weight,
    Count
}

/// <summary>One base quantity: its name as the quantity set gives it, what it measures, and how much - mm, mm², mm³, kg or a number.</summary>
public sealed record Quantity(string Name, QuantityKind Kind, double Value);

/// <summary>A quantity set: its name - "Qto_WallBaseQuantities" - and the quantities measured for it.</summary>
public sealed record QuantitySet(string Name, IReadOnlyList<Quantity> Quantities)
{
    public double? this[string name] => Quantities.FirstOrDefault(quantity => quantity.Name == name)?.Value;
}

/// <summary>
/// Each element's base quantities, as IFC4 ADD2 TC1's quantity set templates define them - buildingSMART's own (IFCDOC 11.7, kept
/// as D:\BIM-harness\regs\qto-ifc4-add2.txt): Qto_WallBaseQuantities, Qto_CurtainWallQuantities, Qto_SlabBaseQuantities,
/// Qto_RoofBaseQuantities, Qto_CoveringBaseQuantities, Qto_DoorBaseQuantities, Qto_WindowBaseQuantities,
/// Qto_OpeningElementBaseQuantities, Qto_StairFlightBaseQuantities, Qto_RampFlightBaseQuantities, Qto_RailingBaseQuantities,
/// Qto_ChimneyBaseQuantities and Qto_SpaceBaseQuantities - measured from the model as it stands: gross before openings, net after,
/// weights from the materials' densities, where they are given.
/// </summary>
public static class BaseQuantities
{
    /// <summary>An element's base quantities, or none for what has none here.</summary>
    public static QuantitySet? Of(BimDocument document, Element element) => element switch
    {
        Wall wall when document.IsCurtainWall(wall) => CurtainWall(document, wall),
        Wall wall => Wall(document, wall),
        Roof roof => Roof(document, roof),
        Ceiling ceiling => Covering(document, ceiling),
        Slab slab => Slab(document, slab),
        Opening opening when opening.Category is BuiltInCategory.Doors or BuiltInCategory.Windows => Opening(document, opening),
        RoofWindow window => RoofWindow(document, window),
        Railing railing => Railing(Railings.Length(railing)),
        Chimney chimney => new QuantitySet("Qto_ChimneyBaseQuantities", new[] { Length("Length", Chimneys.Top(document, chimney) - ((document.FindLevel(chimney.LevelId)?.Elevation ?? 0) + chimney.BaseOffset)) }),
        Room room => Space(document, room),
        Column column => Column(document, column),
        Beam beam => Beam(document, beam),
        RaftFoundation raft => Raft(document, raft),
        Pile pile => Pile(document, pile),
        PadFooting or WallFooting or GroundBeam => Footing(document, element),
        Pipe pipe => Pipe(document, pipe),
        Duct duct => Duct(document, duct),
        CableTray tray => CableTray(document, tray),
        Conduit conduit => Conduit(document, conduit),
        Busway busway => Busway(document, busway),
        ServiceFitting fitting => Fitting(fitting),
        _ => null
    };

    // ---- walls ---------------------------------------------------------------------------------

    /// <summary>
    /// A wall: its length on its centreline, its thickness and height where they are constant, its footprint, its side - its elevation's
    /// area - gross and net of the doors, windows and openings in it, its volume likewise, and its weight.
    /// </summary>
    public static QuantitySet Wall(BimDocument document, Wall wall)
    {
        var stacked = document.FindType<StackedWallType>(wall.TypeId) is not null;
        var type = document.GetWallType(wall);
        var width = stacked ? (double?)null : type?.Width;
        var profiled = WallProfile.Of(document, wall) is not null;
        var gross = wall.GetArea(document);
        var holes = Holes(document, wall).Sum(hole => hole.Width * hole.Height);
        var net = Math.Max(0, gross - holes);
        var volume = wall.GetVolume(document);
        // Less what the voids of what is fixed to it cut away: a cabinet's recess, a duct's hole.
        var netVolume = Math.Max(0, (gross > 0 ? volume * net / gross : 0) - HostCuts.Taken(document, wall));
        var density = stacked || type is null ? 0 : Density(document, type.Structure);

        var quantities = new List<Quantity> { Length("Length", wall.Length) };
        if (width is { } thick)
        {
            quantities.Add(Length("Width", thick));
            quantities.Add(Area("GrossFootprintArea", wall.Length * thick));
            quantities.Add(Area("NetFootprintArea", wall.Length * thick));
        }
        if (!profiled) quantities.Add(Length("Height", wall.GetHeight(document)));
        quantities.Add(Area("GrossSideArea", gross));
        quantities.Add(Area("NetSideArea", net));
        quantities.Add(Volume("GrossVolume", volume));
        quantities.Add(Volume("NetVolume", netVolume));
        if (density > 0)
        {
            quantities.Add(Weight("GrossWeight", volume / 1e9 * density));
            quantities.Add(Weight("NetWeight", netVolume / 1e9 * density));
        }
        return new QuantitySet("Qto_WallBaseQuantities", quantities);
    }

    /// <summary>A curtain wall: its length, height, and the area of its elevation - all of it panels and mullions, nothing cut out of it.</summary>
    public static QuantitySet CurtainWall(BimDocument document, Wall wall)
    {
        var side = wall.GetArea(document);
        return new QuantitySet("Qto_CurtainWallQuantities", new[]
        {
            Length("Length", wall.Length), Length("Height", wall.GetHeight(document)), Area("GrossSideArea", side), Area("NetSideArea", side)
        });
    }

    /// <summary>The doors, windows and openings in a wall, by their width and height.</summary>
    private static IEnumerable<(Opening Opening, double Width, double Height)> Holes(BimDocument document, Wall wall) =>
        WallOpenings.Of(document, wall)
            .Select(opening => (opening, type: document.FindType<OpeningType>(opening.TypeId)))
            .Where(entry => entry.type is not null)
            .Select(entry => (entry.opening, entry.opening.WidthOf(entry.type), entry.opening.HeightOf(entry.type)));

    // ---- slabs, roofs and ceilings -------------------------------------------------------------

    /// <summary>
    /// A floor or other slab: its thickness, its length and depth if it is a rectangle, its perimeter, its area gross and net of its
    /// holes and the shafts through it, its volumes and weights.
    /// </summary>
    public static QuantitySet Slab(BimDocument document, Slab slab)
    {
        var type = document.FindType<SlabType>(slab.TypeId);
        var thickness = type?.Thickness ?? 0;
        var gross = Polygon2D.Area(slab.Boundary);
        var net = Math.Min(gross, Shafts.NetArea(document, slab));
        var density = type is null ? 0 : Density(document, type.Structure);

        // A deck's ribs between its crests are not slab: what is solid of it, its sheet and the concrete in its ribs (round 238).
        var solid = type is null ? 0 : Solid(document, type.Structure);

        // Less what the voids of what is fixed to it cut away: the holes they cut right through off its area, all they cut off its volume.
        var netVolume = Math.Max(0, net * solid - HostCuts.Taken(document, slab));
        net = Math.Max(0, net - HostCuts.ThroughArea(document, slab));

        var quantities = new List<Quantity> { Length("Width", thickness) };
        if (Rectangle(slab.Boundary) is var (length, depth))
        {
            quantities.Add(Length("Length", length));
            quantities.Add(Length("Depth", depth));
        }
        quantities.Add(Length("Perimeter", slab.Perimeter));
        quantities.Add(Area("GrossArea", gross));
        quantities.Add(Area("NetArea", net));
        quantities.Add(Volume("GrossVolume", gross * thickness));
        quantities.Add(Volume("NetVolume", netVolume));
        if (density > 0)
        {
            quantities.Add(Weight("GrossWeight", gross * solid / 1e9 * density));
            quantities.Add(Weight("NetWeight", netVolume / 1e9 * density));
        }
        return new QuantitySet("Qto_SlabBaseQuantities", quantities);
    }

    /// <summary>A roof: its outer surface as it slopes, gross and net of the roof windows in it, and that surface on plan.</summary>
    public static QuantitySet Roof(BimDocument document, Roof roof)
    {
        var gross = roof.SlopingArea(document);
        var windows = document.All<RoofWindow>().Where(window => window.RoofId == roof.Id).Sum(window =>
        {
            var type = document.FindType<RoofWindowType>(window.TypeId);
            return (window.Width ?? type?.Width ?? 0) * (window.Height ?? type?.Height ?? 0);
        });
        return new QuantitySet("Qto_RoofBaseQuantities", new[]
        {
            Area("GrossArea", gross), Area("NetArea", Math.Max(0, gross - windows)), Area("ProjectedArea", Polygon2D.Area(roof.Boundary))
        });
    }

    /// <summary>A ceiling: its thickness, its area gross and net of the holes in it.</summary>
    public static QuantitySet Covering(BimDocument document, Ceiling ceiling) => new("Qto_CoveringBaseQuantities", new[]
    {
        Length("Width", document.FindType<SlabType>(ceiling.TypeId)?.Thickness ?? 0),
        Area("GrossArea", Polygon2D.Area(ceiling.Boundary)),
        Area("NetArea", Math.Max(0, ceiling.Area - HostCuts.ThroughArea(document, ceiling)))
    });

    /// <summary>A rectangle's two sides, the first of its edges and the next - none for any other shape.</summary>
    private static (double Length, double Depth)? Rectangle(IReadOnlyList<Point2D> corners)
    {
        if (corners.Count != 4) return null;
        for (var i = 0; i < 4; i++)
        {
            var (a, b, c) = (corners[i], corners[(i + 1) % 4], corners[(i + 2) % 4]);
            var (u, v) = (b - a, c - b);
            if (u.Length < 1 || v.Length < 1 || Math.Abs(u.X * v.X + u.Y * v.Y) > 1e-6 * u.Length * v.Length) return null;
        }
        return (corners[0].DistanceTo(corners[1]), corners[1].DistanceTo(corners[2]));
    }

    // ---- doors, windows and the holes they stand in --------------------------------------------

    /// <summary>A door or window: the width and height of its lining, their perimeter and area.</summary>
    public static QuantitySet Opening(BimDocument document, Opening opening)
    {
        var type = document.FindType<OpeningType>(opening.TypeId);
        var (width, height) = (opening.WidthOf(type), opening.HeightOf(type));
        return new QuantitySet(opening.Category == BuiltInCategory.Doors ? "Qto_DoorBaseQuantities" : "Qto_WindowBaseQuantities", new[]
        {
            Length("Width", width), Length("Height", height), Length("Perimeter", 2 * (width + height)), Area("Area", width * height)
        });
    }

    /// <summary>A roof window: its frame's outer width and height up the slope, their perimeter and its area (2026-12-09 audit: it had none).</summary>
    public static QuantitySet RoofWindow(BimDocument document, RoofWindow window)
    {
        var type = document.FindType<RoofWindowType>(window.TypeId);
        var (width, height) = (window.Width ?? type?.Width ?? 0, window.Height ?? type?.Height ?? 0);
        return new QuantitySet("Qto_WindowBaseQuantities", new[]
        {
            Length("Width", width), Length("Height", height), Length("Perimeter", 2 * (width + height)), Area("Area", width * height)
        });
    }

    /// <summary>The hole a door or window stands in: its width and height, through the wall's thickness, its area on elevation and its volume.</summary>
    public static QuantitySet Void(BimDocument document, Opening opening)
    {
        var type = document.FindType<OpeningType>(opening.TypeId);
        var (width, height) = (opening.WidthOf(type), opening.HeightOf(type));
        var depth = document.Find<Wall>(opening.HostWallId) is { } wall ? document.GetWallType(wall)?.Width ?? 0 : 0;
        return new QuantitySet("Qto_OpeningElementBaseQuantities", new[]
        {
            Length("Width", width), Length("Height", height), Length("Depth", depth), Area("Area", width * height), Volume("Volume", width * height * depth)
        });
    }

    // ---- stairs and ramps ----------------------------------------------------------------------

    /// <summary>A stair's flight: its length along the walking line on plan - its treads by their going - and its volume, as built.</summary>
    public static QuantitySet StairFlight(int treads, double going, IEnumerable<Mesh3D> body)
    {
        var volume = Volume(body);
        return new QuantitySet("Qto_StairFlightBaseQuantities", new[] { Length("Length", treads * going), Volume("GrossVolume", volume), Volume("NetVolume", volume) });
    }

    /// <summary>
    /// One face of a pitched roof, as the slab it goes to IFC as (2026-12-09 audit: the faces had none): its build-up's thickness, its outline
    /// measured in its own plane - its perimeter and its area as it slopes, gross and net alike, the face being cut as built - its volume and weight.
    /// </summary>
    public static QuantitySet RoofFace(BimDocument document, SlabType type, IReadOnlyList<Point2D> inPlane)
    {
        var thickness = type.Structure.TotalWidth;
        var solid = Solid(document, type.Structure);
        var area = Polygon2D.Area(inPlane);
        var density = Density(document, type.Structure);
        var quantities = new List<Quantity>
        {
            Length("Width", thickness), Length("Perimeter", Polygon2D.Perimeter(inPlane)), Area("GrossArea", area), Area("NetArea", area),
            Volume("GrossVolume", area * thickness), Volume("NetVolume", area * solid)
        };
        if (density > 0) quantities.AddRange(new[] { Weight("GrossWeight", area * solid / 1e9 * density), Weight("NetWeight", area * solid / 1e9 * density) });
        return new QuantitySet("Qto_SlabBaseQuantities", quantities);
    }

    /// <summary>A stair's or ramp's landing, as the slab it goes to IFC as: its area on plan - its perimeter where it is one piece - and its volume as built.</summary>
    public static QuantitySet Landing(IReadOnlyList<IReadOnlyList<Point2D>> outlines, IEnumerable<Mesh3D> body)
    {
        var area = outlines.Sum(Polygon2D.Area);
        var volume = Volume(body);
        var quantities = new List<Quantity>();
        if (outlines.Count == 1) quantities.Add(Length("Perimeter", Polygon2D.Perimeter(outlines[0])));
        quantities.AddRange(new[] { Area("GrossArea", area), Area("NetArea", area), Volume("GrossVolume", volume), Volume("NetVolume", volume) });
        return new QuantitySet("Qto_SlabBaseQuantities", quantities);
    }

    /// <summary>
    /// What carries a stair's treads - its strings, or its spine - or runs along a ramp's sides as kerbs, as the one member it goes to IFC as: its
    /// surface and its volume as built. No one length: it is several lengths, each its own way.
    /// </summary>
    public static QuantitySet MemberBody(IReadOnlyList<Mesh3D> body)
    {
        var (surface, volume) = (Surface(body), Volume(body));
        return new QuantitySet("Qto_MemberBaseQuantities", new[]
        {
            Area("GrossSurfaceArea", surface), Area("NetSurfaceArea", surface), Volume("GrossVolume", volume), Volume("NetVolume", volume)
        });
    }

    /// <summary>
    /// A footing's wall or pier, stood from the footing up to the wall or column it carries (2026-12-09 audit: they had no quantities): how
    /// high, its footprint - its volume by its height, each piece of it upright - and its volume. A pier as a column, its height its length.
    /// </summary>
    public static QuantitySet Stem(IReadOnlyList<Mesh3D> stems, bool pier)
    {
        var (footprint, height, volume) = (0.0, 0.0, 0.0);
        foreach (var mesh in stems.Where(mesh => mesh.Positions.Count > 0))
        {
            var rise = mesh.Positions.Max(point => point.Z) - mesh.Positions.Min(point => point.Z);
            if (rise <= 0) continue;
            var held = Volume(new[] { mesh });
            (footprint, height, volume) = (footprint + held / rise, Math.Max(height, rise), volume + held);
        }
        return pier
            ? new QuantitySet("Qto_ColumnBaseQuantities", new[] { Length("Length", height), Area("CrossSectionArea", footprint), Volume("GrossVolume", volume), Volume("NetVolume", volume) })
            : new QuantitySet("Qto_WallBaseQuantities", new[]
            {
                Length("Height", height), Area("GrossFootprintArea", footprint), Area("NetFootprintArea", footprint), Volume("GrossVolume", volume), Volume("NetVolume", volume)
            });
    }

    /// <summary>A railing: how long it runs.</summary>
    public static QuantitySet Railing(double length) => new("Qto_RailingBaseQuantities", new[] { Length("Length", length) });

    /// <summary>
    /// A curtain wall's panels, as the plate they go to IFC as (2026-12-09 audit: they had none): their thickness, their area - each panel's
    /// face - and their volume, each face through its own depth: a laminated pane's thicker than a single one's. Measured from the faces, not
    /// as solids: a pane of glass is drawn as its two sheets, with nothing round its edges.
    /// </summary>
    public static QuantitySet Panels(Wall wall, double thickness, IReadOnlyList<Mesh3D> panels)
    {
        var (area, volume) = (0.0, 0.0);
        foreach (var panel in panels)
        {
            var (face, depth) = Face(wall, panel);
            area += face;
            volume += face * depth;
        }
        return new QuantitySet("Qto_PlateBaseQuantities", new[]
        {
            Length("Width", thickness), Area("GrossArea", area), Area("NetArea", area), Volume("GrossVolume", volume), Volume("NetVolume", volume)
        });
    }

    /// <summary>
    /// A curtain wall panel's face - half of what faces across the wall, its front and its back, flat or following the wall's curve - and how
    /// deep it is through the wall, its face to its back. Its edges left out, whatever it is thick.
    /// </summary>
    public static (double Area, double Depth) Face(Wall wall, Mesh3D panel)
    {
        var (points, indices) = (panel.Positions, panel.Indices);
        var (sum, least, most) = (0.0, double.MaxValue, double.MinValue);
        for (var i = 0; i + 2 < indices.Count; i += 3)
        {
            var (a, b, c) = (points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
            var (ux, uy, uz) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            var (vx, vy, vz) = (c.X - a.X, c.Y - a.Y, c.Z - a.Z);
            var (x, y, z) = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
            var twice = Math.Sqrt(x * x + y * y + z * z);
            if (twice <= 1e-9) continue;

            var (along, left) = wall.LocationCurve.Locate(new Point2D((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3));
            var across = wall.TangentAt(along).PerpendicularLeft();
            if (Math.Abs((x * across.X + y * across.Y) / twice) < 0.99) continue;
            sum += twice / 2;
            (least, most) = (Math.Min(least, left), Math.Max(most, left));
        }
        return sum <= 0 ? (0, 0) : (sum / 2, most - least);
    }

    /// <summary>A ramp's flight: its length along the walking line on plan, its thickness, its sloping surface and its volume.</summary>
    public static QuantitySet RampFlight(double going, double rise, double width, double thickness, Mesh3D body)
    {
        var area = Math.Sqrt(going * going + rise * rise) * width;
        var volume = Volume(new[] { body });
        return new QuantitySet("Qto_RampFlightBaseQuantities", new[]
        {
            Length("Length", going), Length("Width", thickness), Area("GrossArea", area), Area("NetArea", area), Volume("GrossVolume", volume), Volume("NetVolume", volume)
        });
    }

    /// <summary>What closed meshes hold, mm³: by the divergence theorem, each triangle's signed volume to the origin summed.</summary>
    public static double Volume(IEnumerable<Mesh3D> meshes)
    {
        var sum = 0.0;
        foreach (var mesh in meshes)
        {
            var (points, indices) = (mesh.Positions, mesh.Indices);
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var (a, b, c) = (points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
                sum += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6;
            }
        }
        return Math.Abs(sum);
    }

    // ---- rooms ---------------------------------------------------------------------------------

    /// <summary>
    /// A room's space: its height, its perimeter at the floor - net of the sides with no wall and the doors in its walls - its floor,
    /// walls and ceiling, gross and net of the doors and windows in its walls, its volume, and how high a ceiling hung in it is.
    /// </summary>
    public static QuantitySet? Space(BimDocument document, Room room)
    {
        var boundary = room.GetBoundary(document);
        if (!boundary.IsEnclosed || boundary.Polygon.Count < 3) return null;
        var height = room.UpperLimitOffset - room.BaseOffset;
        if (height <= 0) height = Datums.Levels.DefaultStoreyHeight;

        var polygon = boundary.Polygon;
        var walled = 0.0;
        var doors = 0.0;
        var openings = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (from, to) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var side = from.DistanceTo(to);
            var wall = i < boundary.Sides.Count ? boundary.Sides[i] : null;
            if (boundary.Sides.Count > 0 && wall is null) continue;
            walled += side;
            foreach (var hosted in wall is null ? boundary.BoundingWalls.SelectMany(each => Holes(document, each)) : Holes(document, wall))
            {
                if (document.Find<Wall>(hosted.Opening.HostWallId) is not { } host) continue;
                var centre = host.LocationCurve.PointAt(Math.Clamp(hosted.Opening.DistanceAlongWall, 0, host.Length));
                var reach = (document.GetWallType(host)?.Width ?? 0) / 2 + 50;
                if (Line2D.DistanceFromSegment(centre, from, to) > reach) continue;
                var across = Math.Min(hosted.Width, side);
                if (hosted.Opening.Category == BuiltInCategory.Doors) doors += across;
                openings += across * Math.Min(hosted.Height, height);
            }
        }

        var floor = boundary.Area;
        var quantities = new List<Quantity> { Length("Height", height) };
        var ceiling = document.All<Ceiling>().FirstOrDefault(each => each.LevelId == room.LevelId && each.Contains(room.Location));
        if (ceiling is not null && ceiling.HeightOffset - room.BaseOffset > 0) quantities.Add(Length("FinishCeilingHeight", ceiling.HeightOffset - room.BaseOffset));
        quantities.Add(Length("GrossPerimeter", boundary.Perimeter));
        quantities.Add(Length("NetPerimeter", Math.Max(0, walled - doors)));
        quantities.Add(Area("GrossFloorArea", floor));
        quantities.Add(Area("NetFloorArea", floor));
        quantities.Add(Area("GrossWallArea", walled * height));
        quantities.Add(Area("NetWallArea", Math.Max(0, walled * height - openings)));
        quantities.Add(Area("GrossCeilingArea", floor));
        quantities.Add(Area("NetCeilingArea", floor));
        quantities.Add(Volume("GrossVolume", floor * height));
        quantities.Add(Volume("NetVolume", floor * height));
        return new QuantitySet("Qto_SpaceBaseQuantities", quantities);
    }

    // ---- the structure (round 178) --------------------------------------------------------------

    /// <summary>
    /// A column: its height, its section's area, the faces it is extruded to - its section's perimeter, and a hollow one's bore, by its
    /// height - with its two ends, its volume, and its weight by what it is made of.
    /// </summary>
    public static QuantitySet Column(BimDocument document, Column column)
    {
        var type = document.FindType<ColumnType>(column.TypeId);
        var length = Math.Max(0, column.GetHeight(document));
        var profile = type?.Profile;
        var area = type?.SectionArea ?? 0;
        var perimeter = profile is null ? 0 : Polygon2D.Perimeter(profile.Outer) + profile.Holes.Sum(Polygon2D.Perimeter);
        var density = type is null ? 0 : BeamType.Density(type.StructuralMaterial);
        return Prismatic("Qto_ColumnBaseQuantities", length, area, perimeter, density);
    }

    /// <summary>A beam: its length along it, rise and all, its section - an I's flanges and web, a hollow section's ring - and what it weighs a metre by its length. A brace's as the member it goes to IFC as.</summary>
    public static QuantitySet Beam(BimDocument document, Beam beam)
    {
        var type = Beams.TypeOf(document, beam);
        var length = Beams.TrueLength(document, beam);
        var perimeter = type.Section switch
        {
            BeamSection.IBeam => 4 * type.Width + 2 * type.Depth - 2 * type.WebThickness,
            BeamSection.HollowRound => Math.PI * type.Width,
            _ => 2 * (type.Width + type.Depth)
        };
        return Prismatic(beam.Usage == BeamUsage.Brace ? "Qto_MemberBaseQuantities" : "Qto_BeamBaseQuantities", length, type.SectionArea, perimeter, BeamType.Density(type.Material));
    }

    /// <summary>A member - a mullion or transom - of a length, its section and surfaces from its body as drawn.</summary>
    public static QuantitySet Member(double length, IReadOnlyList<Mesh3D> body, double density = 0)
    {
        var volume = Volume(body);
        var area = length > 0 ? volume / length : 0;
        var surface = Surface(body);
        var quantities = new List<Quantity>
        {
            Length("Length", length), Area("CrossSectionArea", area), Area("OuterSurfaceArea", Math.Max(0, surface - 2 * area)),
            Area("GrossSurfaceArea", surface), Area("NetSurfaceArea", surface), Volume("GrossVolume", volume), Volume("NetVolume", volume)
        };
        if (density > 0) quantities.AddRange(new[] { Weight("GrossWeight", volume / 1e9 * density), Weight("NetWeight", volume / 1e9 * density) });
        return new QuantitySet("Qto_MemberBaseQuantities", quantities);
    }

    /// <summary>A prismatic member's set: its length, section, surfaces - the section's perimeter by the length, the two ends with it - volume and weight.</summary>
    private static QuantitySet Prismatic(string set, double length, double area, double perimeter, double density)
    {
        var outer = perimeter * length;
        var volume = area * length;
        var quantities = new List<Quantity>
        {
            Length("Length", length), Area("CrossSectionArea", area), Area("OuterSurfaceArea", outer), Area("GrossSurfaceArea", outer + 2 * area),
            Area("NetSurfaceArea", outer + 2 * area), Volume("GrossVolume", volume), Volume("NetVolume", volume)
        };
        if (density > 0) quantities.AddRange(new[] { Weight("GrossWeight", volume / 1e9 * density), Weight("NetWeight", volume / 1e9 * density) });
        return new QuantitySet(set, quantities);
    }

    /// <summary>
    /// A strip or pad footing, or a ground beam: its length - a strip's and a ground beam's along the wall it carries - its width and
    /// height, its section across its length, its surfaces, its volume as a block and as built (a pad's key, a strip's steps), its weight.
    /// </summary>
    public static QuantitySet Footing(BimDocument document, Element footing)
    {
        var type = document.FindType<FootingType>(footing.TypeId);
        var wall = footing is IHostedElement hosted ? document.Find<Wall>(hosted.HostId) : null;
        var (length, width, height) = footing switch
        {
            PadFooting => (type?.Length ?? 0, type?.Width ?? 0, type?.Thickness ?? 0),
            GroundBeam beam => (wall?.Length ?? 0, beam.Width, beam.Depth),
            _ => (wall?.Length ?? 0, type?.Width ?? 0, type?.Thickness ?? 0)
        };
        var section = width * height;
        var outer = 2 * (width + height) * length;
        var built = Volume(FoundationBody(document, footing));
        var density = type is null ? 0 : document.FindMaterial(type.MaterialId)?.Density ?? 0;
        var quantities = new List<Quantity>
        {
            Length("Length", length), Length("Width", width), Length("Height", height), Area("CrossSectionArea", section),
            Area("OuterSurfaceArea", outer), Area("GrossSurfaceArea", outer + 2 * section),
            Volume("GrossVolume", section * length), Volume("NetVolume", built > 0 ? built : section * length)
        };
        if (density > 0)
            quantities.AddRange(new[] { Weight("GrossWeight", section * length / 1e9 * density), Weight("NetWeight", (built > 0 ? built : section * length) / 1e9 * density) });
        return new QuantitySet("Qto_FootingBaseQuantities", quantities);
    }

    /// <summary>A bored pile: its length and its round section, its surfaces and volume.</summary>
    public static QuantitySet Pile(BimDocument document, Pile pile)
    {
        var area = Math.PI * pile.Diameter * pile.Diameter / 4;
        var outer = Math.PI * pile.Diameter * pile.Length;
        var density = document.FindType<FootingType>(pile.TypeId) is { } type ? document.FindMaterial(type.MaterialId)?.Density ?? 0 : 0;
        var quantities = new List<Quantity>
        {
            Length("Length", pile.Length), Area("CrossSectionArea", area), Area("OuterSurfaceArea", outer), Area("GrossSurfaceArea", outer + 2 * area),
            Volume("GrossVolume", area * pile.Length), Volume("NetVolume", area * pile.Length)
        };
        if (density > 0) quantities.AddRange(new[] { Weight("GrossWeight", area * pile.Length / 1e9 * density), Weight("NetWeight", area * pile.Length / 1e9 * density) });
        return new QuantitySet("Qto_PileBaseQuantities", quantities);
    }

    /// <summary>A raft, which goes out as a base slab: its thickness, perimeter, area, and its volume as a plate and as built, thickened at its edges and under its walls.</summary>
    public static QuantitySet Raft(BimDocument document, RaftFoundation raft)
    {
        var area = Polygon2D.Area(raft.Outline);
        var built = Volume(FoundationBody(document, raft));
        var quantities = new List<Quantity> { Length("Width", raft.Thickness) };
        if (Rectangle(raft.Outline) is var (length, depth))
        {
            quantities.Add(Length("Length", length));
            quantities.Add(Length("Depth", depth));
        }
        quantities.AddRange(new[]
        {
            Length("Perimeter", Polygon2D.Perimeter(raft.Outline)), Area("GrossArea", area), Area("NetArea", area),
            Volume("GrossVolume", area * raft.Thickness), Volume("NetVolume", built > 0 ? built : area * raft.Thickness)
        });
        return new QuantitySet("Qto_SlabBaseQuantities", quantities);
    }

    /// <summary>A foundation's concrete as the IFC draws it: its body, the wall or pier standing on it and a void former under it left out.</summary>
    public static IReadOnlyList<Mesh3D> FoundationBody(BimDocument document, Element footing)
    {
        var meshes = footing switch
        {
            RaftFoundation raft => Rafts.Meshes(document, raft),
            GroundBeam or Architecture.Pile => Piles.Meshes(document, footing),
            _ => Footings.Meshes(document, footing)
        };
        return meshes.Where(mesh => mesh.Description != Piles.VoidFormer && (footing is Architecture.Pile || mesh.Kind != MeshKind.Wall)).ToList();
    }

    /// <summary>A reinforcing bar: one of it, its length, and its weight - its round section by its length in steel at 7850 kg/m³.</summary>
    public static QuantitySet Bar(double diameter, double length) => new("Qto_ReinforcingElementBaseQuantities", new[]
    {
        new Quantity("Count", QuantityKind.Count, 1), Length("Length", length), Weight("Weight", Math.PI * diameter * diameter / 4 / 1e6 * length / 1000 * BeamType.Density(BeamMaterial.Steel))
    });

    /// <summary>
    /// A steel joint's plate (round 182), Qto_PlateBaseQuantities: its thickness as its width, as the template has it for a prismatic plate; its edges; its face whole and less
    /// its bolts' holes; those through its thickness; and their weight in steel at 7850 kg/m³.
    /// </summary>
    public static QuantitySet Plate(SteelJoint joint)
    {
        var gross = joint.Width * joint.Depth;
        var net = gross - joint.Bolts * Math.PI * joint.Hole * joint.Hole / 4;
        var density = BeamType.Density(BeamMaterial.Steel);
        return new QuantitySet("Qto_PlateBaseQuantities", new[]
        {
            Length("Width", joint.Thickness), Length("Perimeter", 2 * (joint.Width + joint.Depth)), Area("GrossArea", gross), Area("NetArea", net),
            Volume("GrossVolume", gross * joint.Thickness), Volume("NetVolume", net * joint.Thickness),
            Weight("GrossWeight", gross * joint.Thickness / 1e9 * density), Weight("NetWeight", net * joint.Thickness / 1e9 * density)
        });
    }

    // ---- services (round 178) ------------------------------------------------------------------

    /// <summary>
    /// A pipe: its length, its section whole and its wall's ring - its outside and its bore by the size it is made in - its outside surface,
    /// its weight empty by its material, and full: a water pipe with its bore full of water, a drain or a gas pipe as it is.
    /// </summary>
    public static QuantitySet Pipe(BimDocument document, Pipe pipe)
    {
        var material = document.FindType<PipeType>(pipe.TypeId)?.Material;
        var outside = pipe.Diameter;
        var inside = material is { } made ? Math.Min(outside, PipeSizes.Nearest(made, outside).Inside) : outside;
        var ring = Math.PI * (outside * outside - inside * inside) / 4;
        var bore = Math.PI * inside * inside / 4;
        var quantities = new List<Quantity>
        {
            Length("Length", pipe.Length), Area("GrossCrossSectionArea", Math.PI * outside * outside / 4), Area("NetCrossSectionArea", ring),
            Area("OuterSurfaceArea", Math.PI * outside * pipe.Length)
        };
        if (material is { } kind && PipeDensity(kind) is var density && density > 0)
        {
            var empty = ring * pipe.Length / 1e9 * density;
            var water = kind.Like() is PipeMaterial.PvcU || kind == PipeMaterial.SteelSchedule40 ? 0 : bore * pipe.Length / 1e9 * 1000;
            quantities.Add(Weight("GrossWeight", empty));
            quantities.Add(Weight("NetWeight", empty + water));
        }
        return new QuantitySet("Qto_PipeSegmentBaseQuantities", quantities);
    }

    /// <summary>What a pipe's material weighs, kg/m³: copper 8960, stainless steel 7930, steel 7850, PE-X 940, PVC-U 1400 - nominal figures.</summary>
    public static double PipeDensity(PipeMaterial material) => material.Like() switch
    {
        PipeMaterial.Copper => 8960,
        PipeMaterial.StainlessSteel => 7930,
        PipeMaterial.GalvanisedSteel => 7850,
        PipeMaterial.PeX => 940,
        PipeMaterial.PvcU => 1400,
        _ => 0
    };

    /// <summary>
    /// A cable tray, ladder, basket or trunking (round 186), Qto_CableCarrierSegmentBaseQuantities: its length, the section it gives cables, the surface of its bottom and
    /// sides - trunking's of its four - and its weight by its type's sheet.
    /// </summary>
    public static QuantitySet CableTray(BimDocument document, CableTray tray)
    {
        var size = tray.Size(document);
        var type = document.FindType<CableTrayType>(tray.TypeId);
        var girth = type?.Kind == CarrierKind.Trunking ? 2 * (size.Width + size.Height) : size.Width + 2 * size.Height;
        var quantities = new List<Quantity> { Length("Length", tray.Length), Area("CrossSectionArea", size.Area), Area("OuterSurfaceArea", girth * tray.Length) };
        if (type is not null) quantities.Add(Weight("GrossWeight", type.MassPerMetre(size) * tray.Length / 1000));
        return new QuantitySet("Qto_CableCarrierSegmentBaseQuantities", quantities);
    }

    /// <summary>A conduit (round 245), likewise: its length, its bore's section, its outside surface and its weight by its wall.</summary>
    public static QuantitySet Conduit(BimDocument document, Conduit conduit)
    {
        var size = conduit.Size(document);
        var quantities = new List<Quantity> { Length("Length", conduit.Length), Area("CrossSectionArea", size.Bore), Area("OuterSurfaceArea", Math.PI * size.Outside * conduit.Length) };
        if (document.FindType<ConduitType>(conduit.TypeId) is { } type) quantities.Add(Weight("GrossWeight", type.MassPerMetre(size) * conduit.Length / 1000));
        return new QuantitySet("Qto_CableCarrierSegmentBaseQuantities", quantities);
    }

    /// <summary>A busway (round 245), Qto_CableSegmentBaseQuantities: its length, its section, its outside surface and its weight as its maker gives it.</summary>
    public static QuantitySet Busway(BimDocument document, Busway busway)
    {
        var size = busway.Size(document);
        return new QuantitySet("Qto_CableSegmentBaseQuantities", new[]
        {
            Length("Length", busway.Length), Area("CrossSectionArea", size.Width * size.Height), Area("OuterSurfaceArea", 2 * (size.Width + size.Height) * busway.Length),
            Weight("GrossWeight", size.Mass * busway.Length / 1000)
        });
    }

    /// <summary>
    /// A pipe or duct fitting (round 187), Qto_PipeFittingBaseQuantities or Qto_DuctFittingBaseQuantities: its length from port to port on its centre line - a
    /// junction's longest way through; its section at its largest end with its bore, and a pipe fitting's without; its outside, its ends left out.
    /// </summary>
    public static QuantitySet Fitting(ServiceFitting fitting)
    {
        var quantities = new List<Quantity> { Length("Length", fitting.Length), Area("GrossCrossSectionArea", fitting.GrossArea) };
        if (fitting.NetArea is { } net) quantities.Add(Area("NetCrossSectionArea", net));
        quantities.Add(Area("OuterSurfaceArea", fitting.OuterSurface));
        return new QuantitySet(fitting.Ducted ? "Qto_DuctFittingBaseQuantities" : "Qto_PipeFittingBaseQuantities", quantities);
    }

    /// <summary>A duct: its length, the section it takes up, and its outside surface - its perimeter, round or rectangular, by its length.</summary>
    public static QuantitySet Duct(BimDocument document, Duct duct)
    {
        var size = duct.Size(document);
        var perimeter = size.Shape == DuctShape.Round ? Math.PI * size.Width : 2 * (size.Width + size.Height);
        return new QuantitySet("Qto_DuctSegmentBaseQuantities", new[]
        {
            Length("Length", duct.Length), Area("GrossCrossSectionArea", size.Area), Area("OuterSurfaceArea", perimeter * duct.Length)
        });
    }

    /// <summary>Anything else that goes out as a proxy: the surface and volume of its body as drawn.</summary>
    public static QuantitySet Proxy(IReadOnlyList<Mesh3D> body) => new("Qto_BuildingElementProxyQuantities", new[]
    {
        Area("NetSurfaceArea", Surface(body)), Volume("NetVolume", Volume(body))
    });

    /// <summary>The surface of meshes, mm²: their triangles' areas summed.</summary>
    public static double Surface(IEnumerable<Mesh3D> meshes)
    {
        var sum = 0.0;
        foreach (var mesh in meshes)
        {
            var (points, indices) = (mesh.Positions, mesh.Indices);
            for (var i = 0; i + 2 < indices.Count; i += 3)
            {
                var (a, b, c) = (points[indices[i]], points[indices[i + 1]], points[indices[i + 2]]);
                var (ux, uy, uz) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
                var (vx, vy, vz) = (c.X - a.X, c.Y - a.Y, c.Z - a.Z);
                var (x, y, z) = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
                sum += Math.Sqrt(x * x + y * y + z * z) / 2;
            }
        }
        return sum;
    }

    // ---- what they are made of -----------------------------------------------------------------

    /// <summary>
    /// A build-up's density through what is solid of it, kg/m³: its layers' densities by their thicknesses - a deck layer its sheet and the concrete in
    /// its ribs (round 238) - none where none is given.
    /// </summary>
    public static double Density(BimDocument document, CompoundStructure structure)
    {
        var amounts = Decks.Amounts(document, structure);
        var thickness = amounts.Sum(amount => amount.Thickness);
        if (thickness <= 0) return 0;
        return amounts.Sum(amount => amount.Thickness * (document.FindMaterial(amount.MaterialId)?.Density ?? 0)) / thickness;
    }

    /// <summary>How deep a build-up is of solid material, mm: its thickness, but a deck layer only its sheet and the concrete in its ribs.</summary>
    public static double Solid(BimDocument document, CompoundStructure structure) => Decks.Amounts(document, structure).Sum(amount => amount.Thickness);

    private static Quantity Length(string name, double value) => new(name, QuantityKind.Length, value);
    private static Quantity Area(string name, double value) => new(name, QuantityKind.Area, value);
    private static Quantity Volume(string name, double value) => new(name, QuantityKind.Volume, value);
    private static Quantity Weight(string name, double value) => new(name, QuantityKind.Weight, value);
}
