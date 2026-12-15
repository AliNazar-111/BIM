using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Rendering;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// The 3D model as a visualisation program takes it - Blender, Twinmotion, Lumion, Unreal, a web
/// viewer: each element a node on its storey, named, and carrying its id, category, type, mark and
/// storey; its triangles in looks - a colour, how far it is seen through, and where its material
/// has a pattern the pattern's picture repeating across each face at its true size, laid as the
/// realistic view lays it. In millimetres with Z up, as the model is; each element's points
/// measured from its own corner, so a building far from the project's zero keeps its precision.
/// glTF and FBX each turn it into their own units and axes.
/// </summary>
public sealed class ModelScene
{
    /// <summary>
    /// How a surface looks: its colour (the pattern's own where it has a picture), how much of what
    /// is behind it it hides, whether it is glass, how much it reflects, and the picture.
    /// </summary>
    public sealed record Look(string Name, ColourRgb Colour, double Opacity, bool Glass, double Reflectance, SurfaceTexture? Texture);

    /// <summary>
    /// Triangles of an element in one look: their points, mm from the element's corner, Z up; where
    /// the surface is curved, which way it faces at each point; and where the look has a picture,
    /// each triangle corner's place in it, in repeats of the picture along the face and up it -
    /// three to a triangle, in the order of <see cref="Triangles"/>.
    /// </summary>
    public sealed class Part
    {
        public required int Look { get; init; }

        public List<Point3D> Points { get; } = new();

        public List<Point3D>? Normals { get; init; }

        public List<int> Triangles { get; } = new();

        public List<(double U, double V)>? Places { get; init; }
    }

    /// <summary>An element: what it is, and its parts from its corner, which is where it is put.</summary>
    public sealed class Node
    {
        public required Guid Id { get; init; }

        public required string Name { get; init; }

        public required string Category { get; init; }

        public required string Type { get; init; }

        public required string Mark { get; init; }

        /// <summary>The storey it is on; none for the site.</summary>
        public required Guid StoreyId { get; init; }

        public required Point3D Corner { get; init; }

        public List<Part> Parts { get; } = new();
    }

    /// <summary>A storey and the elements on it, by its elevation; one called Site for what is on none.</summary>
    public sealed record Storey(Guid Id, string Name, double Elevation, IReadOnlyList<Node> Nodes);

    private ModelScene(string name, IReadOnlyList<Look> looks, IReadOnlyList<Storey> storeys) => (Name, Looks, Storeys) = (name, looks, storeys);

    /// <summary>The project's name, for the scene's root.</summary>
    public string Name { get; }

    public IReadOnlyList<Look> Looks { get; }

    public IReadOnlyList<Storey> Storeys { get; }

    public IEnumerable<Node> Nodes => Storeys.SelectMany(storey => storey.Nodes);

    public int TriangleCount => Nodes.Sum(node => node.Parts.Sum(part => part.Triangles.Count / 3));

    /// <summary>The looks with a picture.</summary>
    public int TexturedLooks => Looks.Count(look => look.Texture is not null);

    /// <summary>
    /// The scene of the meshes given - what the 3D view shows, or the whole model: each element's
    /// meshes one node, each look of them one part; triangles with no area left out, and with them
    /// any point no triangle uses. With <paramref name="textures"/> off every look is its colour.
    /// </summary>
    public static ModelScene Of(BimDocument document, IReadOnlyList<Mesh3D> meshes, bool textures = true)
    {
        var materials = SurfacePatterns.ByName(document);
        var looks = new List<Look>();
        var lookOf = new Dictionary<(SurfaceFinish Finish, double Opacity, bool Glass), int>();
        int LookFor(Mesh3D mesh)
        {
            var glass = mesh.Kind == MeshKind.Glazing;
            var finish = SurfacePatterns.Of(mesh, materials);
            if (!textures || glass) finish = finish with { Pattern = SurfacePattern.None };
            var key = (finish, Math.Round(mesh.Opacity, 2), glass);
            if (lookOf.TryGetValue(key, out var index)) return index;
            var texture = SurfaceTextures.Of(finish);
            var name = glass ? "Glass" : string.IsNullOrWhiteSpace(mesh.Description) ? $"#{finish.Colour.R:X2}{finish.Colour.G:X2}{finish.Colour.B:X2}" : mesh.Description;
            looks.Add(new Look(Unique(name, looks), texture?.Average ?? finish.Colour, key.Item2, glass, finish.Reflectance, texture));
            return lookOf[key] = looks.Count - 1;
        }

        // Each element's meshes together; a piece with no element of its own - a curtain wall's panel - with what owns it.
        var order = new List<Node>();
        foreach (var group in meshes.Where(mesh => !mesh.IsEmpty && mesh.Kind != MeshKind.Picture)
                     .GroupBy(mesh => document.FindElement(mesh.ElementId) is not null ? mesh.ElementId : mesh.OwnerId))
        {
            var list = group.ToList();
            if (Bounds(list) is not { } bounds) continue;
            var corner = new Point3D(Math.Floor(bounds.Min.X), Math.Floor(bounds.Min.Y), Math.Floor(bounds.Min.Z));
            var element = document.FindElement(group.Key);
            var node = new Node
            {
                Id = group.Key,
                Name = element is null ? list[0].Description : $"{EnumText.Humanise(element.Category)} - {Comparisons.NameOf(document, element)}",
                Category = element is null ? EnumText.Humanise(list[0].Kind) : EnumText.Humanise(element.Category),
                Type = element is null ? string.Empty : document.FindType<ElementType>(element.TypeId)?.Name ?? string.Empty,
                Mark = element?.Mark ?? string.Empty,
                StoreyId = document.FindLevel(element?.LevelId ?? list[0].LevelId)?.Id ?? Guid.Empty,
                Corner = corner
            };

            foreach (var mesh in list)
            {
                var look = LookFor(mesh);
                AddParts(node, mesh, look, looks[look].Texture is not null);
            }

            if (node.Parts.Count > 0) order.Add(node);
        }

        // On their storeys, lowest first; what is on none last, as the site.
        var storeys = new List<Storey>();
        foreach (var level in document.Levels.OrderBy(level => level.Elevation))
        {
            var on = order.Where(node => node.StoreyId == level.Id).ToList();
            if (on.Count > 0) storeys.Add(new Storey(level.Id, level.Name, level.Elevation, on));
        }

        var rest = order.Where(node => node.StoreyId == Guid.Empty).ToList();
        if (rest.Count > 0) storeys.Add(new Storey(Guid.Empty, "Site", 0, rest));

        var project = document.ProjectInformation.Name;
        return new ModelScene(string.IsNullOrWhiteSpace(project) ? "Project" : project.Trim(), looks, storeys);
    }

    /// <summary>A mesh's triangles added to its element's node, in its look: from the node's corner, with only the points they use.</summary>
    private static void AddParts(Node node, Mesh3D mesh, int look, bool textured)
    {
        var (positions, indices) = (mesh.Positions, mesh.Indices);
        var normals = mesh.Normals is { } given && given.Count == positions.Count ? given : null;
        var part = node.Parts.FirstOrDefault(each => each.Look == look && (each.Normals is null) == (normals is null) && (each.Places is null) == !textured);
        if (part is null)
        {
            part = new Part { Look = look, Normals = normals is null ? null : new List<Point3D>(), Places = textured ? new List<(double, double)>() : null };
            node.Parts.Add(part);
        }

        var used = new Dictionary<int, int>();
        int Use(int index)
        {
            if (used.TryGetValue(index, out var at)) return at;
            var p = positions[index];
            part.Points.Add(new Point3D(p.X - node.Corner.X, p.Y - node.Corner.Y, p.Z - node.Corner.Z));
            part.Normals?.Add(normals![index]);
            return used[index] = part.Points.Count - 1;
        }

        for (var i = 0; i + 2 < indices.Count; i += 3)
        {
            var (a, b, c) = (positions[indices[i]], positions[indices[i + 1]], positions[indices[i + 2]]);
            var (ux, uy, uz) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
            var (vx, vy, vz) = (c.X - a.X, c.Y - a.Y, c.Z - a.Z);
            var (nx, ny, nz) = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx);
            var length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (length < 1e-6 || !double.IsFinite(length)) continue;
            part.Triangles.Add(Use(indices[i]));
            part.Triangles.Add(Use(indices[i + 1]));
            part.Triangles.Add(Use(indices[i + 2]));
            if (part.Places is null) continue;

            // Where each corner lies in the pattern, by the way the triangle faces - as the realistic view and a rendering lay it.
            foreach (var p in new[] { a, b, c })
            {
                var (u, v) = TextureMapping.Of(p.X, p.Y, p.Z, nx / length, ny / length, nz / length);
                part.Places.Add((u, v));
            }
        }

        if (part.Triangles.Count == 0) node.Parts.Remove(part);
    }

    private static (Point3D Min, Point3D Max)? Bounds(IEnumerable<Mesh3D> meshes)
    {
        var (min, max) = (new Point3D(double.MaxValue, double.MaxValue, double.MaxValue), new Point3D(double.MinValue, double.MinValue, double.MinValue));
        var any = false;
        foreach (var p in meshes.SelectMany(mesh => mesh.Positions))
        {
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y) || !double.IsFinite(p.Z)) continue;
            min = new Point3D(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
            max = new Point3D(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
            any = true;
        }

        return any ? (min, max) : null;
    }

    /// <summary>A name not yet taken among the looks: a second of the same name numbered.</summary>
    private static string Unique(string name, IReadOnlyList<Look> looks)
    {
        if (looks.All(look => look.Name != name)) return name;
        for (var n = 2; ; n++)
            if (looks.All(look => look.Name != $"{name} {n}")) return $"{name} {n}";
    }

    /// <summary>
    /// A pattern's picture as a PNG, at the nearest power of two each way - which an older web
    /// viewer needs to repeat a picture - smoothly resampled, wrapping round its edges so it still
    /// repeats without a seam. Its place on a face is in repeats of it, so its size in pixels
    /// changes nothing of where it lies.
    /// </summary>
    public static byte[] Png(SurfaceTexture texture)
    {
        static int Nearest(int size)
        {
            var below = 1;
            while (below * 2 <= size) below *= 2;
            return Math.Min(2048, size - below <= below * 2 - size ? below : below * 2);
        }

        var (width, height) = (Nearest(texture.Width), Nearest(texture.Height));
        if (width == texture.Width && height == texture.Height) return PngFile.Encode(width, height, texture.Pixels);

        var pixels = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            var fy = (y + 0.5) * texture.Height / height - 0.5;
            var y0 = (int)Math.Floor(fy);
            var ty = fy - y0;
            for (var x = 0; x < width; x++)
            {
                var fx = (x + 0.5) * texture.Width / width - 0.5;
                var x0 = (int)Math.Floor(fx);
                var tx = fx - x0;
                for (var k = 0; k < 3; k++)
                {
                    double At(int px, int py) => texture.Pixels[(Wrap(py, texture.Height) * texture.Width + Wrap(px, texture.Width)) * 3 + k];
                    var top = At(x0, y0) * (1 - tx) + At(x0 + 1, y0) * tx;
                    var bottom = At(x0, y0 + 1) * (1 - tx) + At(x0 + 1, y0 + 1) * tx;
                    pixels[(y * width + x) * 3 + k] = (byte)Math.Clamp(Math.Round(top * (1 - ty) + bottom * ty), 0, 255);
                }
            }
        }

        return PngFile.Encode(width, height, pixels);

        static int Wrap(int value, int size) => ((value % size) + size) % size;
    }

    /// <summary>A colour as light: the share of each of red, green and blue it gives back, its screen gamma undone - as glTF and the renderers take colours.</summary>
    public static (double R, double G, double B) Linear(ColourRgb colour) => (ToLinear(colour.R), ToLinear(colour.G), ToLinear(colour.B));

    private static double ToLinear(byte value)
    {
        var c = value / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
