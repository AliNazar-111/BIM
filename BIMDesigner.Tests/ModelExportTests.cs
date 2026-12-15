using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Rendering;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;

namespace BIMDesigner.Tests;

/// <summary>
/// The 3D model for a visualisation program, as glTF and FBX: each element a node on its storey
/// with its id, category and type; its triangles turned to Y up in metres or centimetres with
/// nothing of them lost - each wall's volume the same as the model's - and its materials in their
/// colours, see-through where the model is, and in their patterns' pictures.
/// </summary>
[Collection("Wpf")]
public class ModelExportTests
{
    private static (BimDocument Document, IReadOnlyList<Mesh3D> Meshes, ModelScene Scene) House()
    {
        var document = IfcImportTests.House();
        document.ProjectInformation.Name = "Test House";
        var meshes = ModelMeshBuilder.Build(document);
        return (document, meshes, ModelScene.Of(document, meshes));
    }

    /// <summary>A closed solid's volume by the divergence theorem: each triangle's tetrahedron to the origin.</summary>
    private static double Volume(IEnumerable<(Point3D A, Point3D B, Point3D C)> triangles) =>
        triangles.Sum(t => (t.A.X * (t.B.Y * t.C.Z - t.B.Z * t.C.Y) - t.A.Y * (t.B.X * t.C.Z - t.B.Z * t.C.X) + t.A.Z * (t.B.X * t.C.Y - t.B.Y * t.C.X)) / 6);

    private static double VolumeOf(IEnumerable<Mesh3D> meshes) => meshes.Sum(mesh => new TriangleSolid(mesh.Positions, mesh.Indices).Volume);

    // ---- glTF ------------------------------------------------------------------------------

    /// <summary>A .glb's JSON and its binary chunk, its header checked.</summary>
    private static (JsonElement Json, byte[] Bin) Glb(byte[] file)
    {
        Assert.Equal(0x46546C67u, BinaryPrimitives.ReadUInt32LittleEndian(file));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4)));
        Assert.Equal((uint)file.Length, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(8)));
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(12));
        Assert.Equal(0x4E4F534Au, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(16)));
        Assert.Equal(0, jsonLength % 4);
        var json = JsonDocument.Parse(file.AsMemory(20, jsonLength)).RootElement.Clone();
        var at = 20 + jsonLength;
        var binLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at));
        Assert.Equal(0x004E4942u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 4)));
        return (json, file.AsSpan(at + 8, binLength).ToArray());
    }

    /// <summary>An accessor's floats or whole numbers, as many to an item as its type has.</summary>
    private static double[] Read(JsonElement gltf, byte[] bin, int accessor)
    {
        var a = gltf.GetProperty("accessors")[accessor];
        var view = gltf.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
        var offset = view.GetProperty("byteOffset").GetInt32();
        var width = a.GetProperty("type").GetString() switch { "VEC3" => 3, "VEC2" => 2, _ => 1 };
        var count = a.GetProperty("count").GetInt32() * width;
        return a.GetProperty("componentType").GetInt32() switch
        {
            5126 => Enumerable.Range(0, count).Select(i => (double)BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan(offset + i * 4))).ToArray(),
            5123 => Enumerable.Range(0, count).Select(i => (double)BinaryPrimitives.ReadUInt16LittleEndian(bin.AsSpan(offset + i * 2))).ToArray(),
            _ => Enumerable.Range(0, count).Select(i => (double)BinaryPrimitives.ReadUInt32LittleEndian(bin.AsSpan(offset + i * 4))).ToArray()
        };
    }

    /// <summary>A mesh's triangles in metres from its node, as glTF has them: by index, or three points each.</summary>
    private static IEnumerable<(Point3D A, Point3D B, Point3D C)> Triangles(JsonElement gltf, byte[] bin, int mesh)
    {
        foreach (var primitive in gltf.GetProperty("meshes")[mesh].GetProperty("primitives").EnumerateArray())
        {
            var p = Read(gltf, bin, primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32());
            Point3D At(int i) => new(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
            var indices = primitive.TryGetProperty("indices", out var index) ? Read(gltf, bin, index.GetInt32()).Select(i => (int)i).ToArray() : Enumerable.Range(0, p.Length / 3).ToArray();
            for (var i = 0; i + 2 < indices.Length; i += 3) yield return (At(indices[i]), At(indices[i + 1]), At(indices[i + 2]));
        }
    }

    [Fact]
    public void TheHouseGoesOutAsAGlbStoreyByStoreyEachElementANodeWithWhatItIs()
    {
        var (document, meshes, scene) = House();
        var (gltf, bin) = Glb(GltfExport.Binary(scene));

        Assert.Equal("2.0", gltf.GetProperty("asset").GetProperty("version").GetString());
        var nodes = gltf.GetProperty("nodes");
        var root = nodes[gltf.GetProperty("scenes")[0].GetProperty("nodes")[0].GetInt32()];
        Assert.Equal("Test House", root.GetProperty("name").GetString());

        // The storeys under the root, lowest first; each element under its storey.
        var storeys = root.GetProperty("children").EnumerateArray().Select(i => nodes[i.GetInt32()]).ToList();
        Assert.Equal(new[] { "Ground Floor", "First Floor" }, storeys.Select(s => s.GetProperty("name").GetString()));
        var elements = storeys.SelectMany(s => s.GetProperty("children").EnumerateArray().Select(i => nodes[i.GetInt32()])).ToList();
        Assert.Equal(scene.Nodes.Count(), elements.Count);
        var roof = Assert.Single(storeys[1].GetProperty("children").EnumerateArray().Select(i => nodes[i.GetInt32()]));
        Assert.Equal(document.All<Roof>().Single().Id.ToString(), roof.GetProperty("extras").GetProperty("id").GetString());

        // A wall: named for its type and mark, its id, category, type, mark and storey with it, placed at its corner turned to Y up in metres.
        var w2 = document.Walls.Single(wall => wall.Mark == "W2");
        var node = elements.Single(e => e.GetProperty("extras").GetProperty("id").GetString() == w2.Id.ToString());
        var extras = node.GetProperty("extras");
        Assert.Equal("Walls", extras.GetProperty("category").GetString());
        Assert.Equal(document.GetWallType(w2)!.Name, extras.GetProperty("type").GetString());
        Assert.Equal("W2", extras.GetProperty("mark").GetString());
        Assert.Equal("Ground Floor", extras.GetProperty("storey").GetString());
        Assert.Equal($"Walls - {document.GetWallType(w2)!.Name} (W2)", node.GetProperty("name").GetString());
        var corner = scene.Nodes.Single(n => n.Id == w2.Id).Corner;
        var translation = node.GetProperty("translation").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        Assert.Equal(new[] { corner.X / 1000, corner.Z / 1000, -corner.Y / 1000 }, translation);

        // Its triangles as the model's: turning to Y up keeps them facing out, so its volume in cubic metres is the model's.
        var volume = Volume(Triangles(gltf, bin, node.GetProperty("mesh").GetInt32()));
        Assert.Equal(VolumeOf(meshes.Where(mesh => mesh.ElementId == w2.Id)) / 1e9, volume, 6);
        Assert.True(volume > 0);

        // Every triangle there; each accessor's least and most the very floats it holds.
        var triangles = gltf.GetProperty("meshes").EnumerateArray().Select((_, i) => Triangles(gltf, bin, i).Count()).Sum();
        Assert.Equal(scene.TriangleCount, triangles);
        foreach (var accessor in gltf.GetProperty("accessors").EnumerateArray().Select((a, i) => (a, i)).Where(a => a.a.TryGetProperty("min", out _)))
        {
            var values = Read(gltf, bin, accessor.i);
            for (var k = 0; k < 3; k++)
            {
                Assert.Equal(accessor.a.GetProperty("min")[k].GetDouble(), Enumerable.Range(0, values.Length / 3).Min(i => values[i * 3 + k]));
                Assert.Equal(accessor.a.GetProperty("max")[k].GetDouble(), Enumerable.Range(0, values.Length / 3).Max(i => values[i * 3 + k]));
            }
        }
    }

    [Fact]
    public void ItsMaterialsAreTheirColoursAsLightGlassSeenThroughAndPatternsTheirPictures()
    {
        var (_, _, scene) = House();
        var (gltf, bin) = Glb(GltfExport.Binary(scene));
        var materials = gltf.GetProperty("materials").EnumerateArray().ToList();

        // Glass: its colour as light, 35% there, blended, both sides drawn.
        var glass = materials.Single(m => m.GetProperty("name").GetString() == "Glass");
        var colour = glass.GetProperty("pbrMetallicRoughness").GetProperty("baseColorFactor").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        var look = scene.Looks.Single(l => l.Glass);
        var (r, g, b) = ModelScene.Linear(look.Colour);
        Assert.Equal(new[] { r, g, b, 0.35 }, colour);
        Assert.Equal("BLEND", glass.GetProperty("alphaMode").GetString());
        Assert.True(glass.GetProperty("doubleSided").GetBoolean());

        // A grey of 128 is 21.6% of the light: the screen's gamma undone.
        Assert.Equal(0.2158605, ModelScene.Linear(new ColourRgb(128, 128, 128)).R, 7);

        // Brick: white, in its picture - a PNG in the file, a power of two each way, repeating.
        var brick = materials.Single(m => m.GetProperty("name").GetString() == "Brick, Common");
        var pbr = brick.GetProperty("pbrMetallicRoughness");
        Assert.Equal(new[] { 1.0, 1.0, 1.0, 1.0 }, pbr.GetProperty("baseColorFactor").EnumerateArray().Select(v => v.GetDouble()));
        Assert.False(brick.TryGetProperty("alphaMode", out _));
        var texture = gltf.GetProperty("textures")[pbr.GetProperty("baseColorTexture").GetProperty("index").GetInt32()];
        var image = gltf.GetProperty("images")[texture.GetProperty("source").GetInt32()];
        Assert.Equal("image/png", image.GetProperty("mimeType").GetString());
        var view = gltf.GetProperty("bufferViews")[image.GetProperty("bufferView").GetInt32()];
        var png = bin.AsSpan(view.GetProperty("byteOffset").GetInt32(), view.GetProperty("byteLength").GetInt32()).ToArray();
        var decoded = new PngBitmapDecoder(new MemoryStream(png), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        Assert.Equal(1024, decoded.PixelWidth);
        Assert.Equal(512, decoded.PixelHeight);
        var sampler = gltf.GetProperty("samplers")[texture.GetProperty("sampler").GetInt32()];
        Assert.Equal(10497, sampler.GetProperty("wrapS").GetInt32());
        Assert.Equal(10497, sampler.GetProperty("wrapT").GetInt32());

        // Each corner of a brick face at its place in the bricks: along the face and up it in repeats of the picture, 900 by 450 of brickwork.
        var brickLook = scene.Looks.ToList().FindIndex(l => l.Name == "Brick, Common");
        var part = scene.Nodes.SelectMany(n => n.Parts).First(p => p.Look == brickLook);
        var meshIndex = scene.Nodes.ToList().FindIndex(n => n.Parts.Contains(part));
        var primitive = gltf.GetProperty("meshes")[meshIndex].GetProperty("primitives").EnumerateArray().First(p => p.GetProperty("material").GetInt32() == materials.IndexOf(brick));
        var places = Read(gltf, bin, primitive.GetProperty("attributes").GetProperty("TEXCOORD_0").GetInt32());
        Assert.Equal(part.Triangles.Count * 2, places.Length);
        Assert.Equal(part.Places![0].U / 900, places[0], 4);
        Assert.Equal(-part.Places[0].V / 450, places[1], 4);
    }

    [Fact]
    public void AGltfHasItsBinBesideItAndTheSameScene()
    {
        var (_, _, scene) = House();
        var folder = Path.Combine(Path.GetTempPath(), $"model-export-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "Test House.gltf");
            GltfExport.Write(path, scene);
            var gltf = JsonDocument.Parse(File.ReadAllBytes(path)).RootElement;
            var buffer = gltf.GetProperty("buffers")[0];
            Assert.Equal("Test%20House.bin", buffer.GetProperty("uri").GetString());
            var bin = File.ReadAllBytes(Path.Combine(folder, "Test House.bin"));
            Assert.Equal(bin.Length, buffer.GetProperty("byteLength").GetInt32());

            // The same as the .glb but for where its bytes are kept.
            var (glb, glbBin) = Glb(GltfExport.Binary(scene));
            Assert.Equal(glbBin, bin);
            Assert.Equal(glb.GetProperty("nodes").GetArrayLength(), gltf.GetProperty("nodes").GetArrayLength());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    // ---- FBX -------------------------------------------------------------------------------

    private static FbxExport.FbxNode Only(IEnumerable<FbxExport.FbxNode> nodes, string name) => Assert.Single(nodes, node => node.Name == name);

    private static object Property(FbxExport.FbxNode owner, string name) =>
        Assert.Single(owner.Child("Properties70")!.Children, p => (string)p.Values[0] == name).Values[4];

    [Fact]
    public void TheHouseGoesOutAsABinaryFbxInCentimetresYUp()
    {
        var (document, meshes, scene) = House();
        var file = FbxExport.Binary(scene);

        // Its header, and the footer every FBX file ends with.
        Assert.Equal("Kaydara FBX Binary  ", Encoding.ASCII.GetString(file, 0, 20));
        Assert.Equal(7400u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(23)));
        Assert.Equal(new byte[] { 0xf8, 0x5a, 0x8c, 0x6a, 0xde, 0xf5, 0xd9, 0x7e, 0xec, 0xe9, 0x0c, 0xe3, 0x75, 0x8f, 0x29, 0x0b }, file[^16..]);
        Assert.Equal(7400u, BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(file.Length - 16 - 120 - 4)));

        // Read back record by record, each ending where it says.
        var top = FbxExport.Read(file);
        Assert.Equal(new[] { "FBXHeaderExtension", "FileId", "CreationTime", "Creator", "GlobalSettings", "Documents", "References", "Definitions", "Objects", "Connections", "Takes" },
            top.Select(node => node.Name));
        var settings = Only(top, "GlobalSettings");
        Assert.Equal(1, Property(settings, "UpAxis"));
        Assert.Equal(2, Property(settings, "FrontAxis"));
        Assert.Equal(0, Property(settings, "CoordAxis"));
        Assert.Equal(1.0, Property(settings, "UnitScaleFactor"));

        // A model for each element and each storey; a geometry for each element.
        var objects = Only(top, "Objects").Children;
        var models = objects.Where(o => o.Name == "Model").ToList();
        Assert.Equal(scene.Nodes.Count() + scene.Storeys.Count, models.Count);
        Assert.Equal(scene.Nodes.Count(), objects.Count(o => o.Name == "Geometry"));
        var counts = Only(top, "Definitions").Children.Where(d => d.Name == "ObjectType").ToDictionary(d => (string)d.Values[0], d => (int)d.Child("Count")!.Values[0]);
        Assert.Equal(models.Count, counts["Model"]);

        // A wall: named, with its id as its own property, at its corner turned to Y up in centimetres.
        var w2 = document.Walls.Single(wall => wall.Mark == "W2");
        var model = models.Single(m => m.Child("Properties70")!.Children.Any(p => (string)p.Values[0] == "Id" && (string)p.Values[4] == w2.Id.ToString()));
        Assert.Equal($"Walls - {document.GetWallType(w2)!.Name} (W2)\0\u0001Model", model.Values[1]);
        Assert.Equal("Mesh", model.Values[2]);
        var corner = scene.Nodes.Single(n => n.Id == w2.Id).Corner;
        var translation = model.Child("Properties70")!.Children.Single(p => (string)p.Values[0] == "Lcl Translation").Values.Skip(4).Cast<double>().ToArray();
        Assert.Equal(new[] { corner.X / 10, corner.Z / 10, -corner.Y / 10 }, translation);

        // Its geometry joined to it, and it to its storey, and the storey to the scene's root.
        var links = Only(top, "Connections").Children.Select(c => (Kind: (string)c.Values[0], Child: (long)c.Values[1], Parent: (long)c.Values[2])).ToList();
        var modelId = (long)model.Values[0];
        var geometry = objects.Single(o => o.Name == "Geometry" && links.Contains(("OO", (long)o.Values[0], modelId)));
        var storey = models.Single(m => links.Contains(("OO", modelId, (long)m.Values[0])));
        Assert.Equal("Ground Floor\0\u0001Model", storey.Values[1]);
        Assert.Contains(("OO", (long)storey.Values[0], 0L), links);

        // Its triangles: each closed by its last corner's index made negative; its volume in cubic centimetres the model's.
        var points = (double[])geometry.Child("Vertices")!.Values[0];
        var polygons = (int[])geometry.Child("PolygonVertexIndex")!.Values[0];
        Point3D At(int i) => new(points[i * 3], points[i * 3 + 1], points[i * 3 + 2]);
        var triangles = Enumerable.Range(0, polygons.Length / 3).Select(t => (At(polygons[t * 3]), At(polygons[t * 3 + 1]), At(-polygons[t * 3 + 2] - 1))).ToList();
        Assert.All(Enumerable.Range(0, polygons.Length / 3), t => Assert.True(polygons[t * 3 + 2] < 0 && polygons[t * 3] >= 0 && polygons[t * 3 + 1] >= 0));
        Assert.Equal(VolumeOf(meshes.Where(mesh => mesh.ElementId == w2.Id)) / 1000, Volume(triangles), 3);

        // A normal at each corner of each triangle, each a unit long.
        var normals = (double[])geometry.Child("LayerElementNormal")!.Child("Normals")!.Values[0];
        Assert.Equal(polygons.Length * 3, normals.Length);
        Assert.All(Enumerable.Range(0, polygons.Length), i => Assert.Equal(1, Math.Sqrt(normals[i * 3] * normals[i * 3] + normals[i * 3 + 1] * normals[i * 3 + 1] + normals[i * 3 + 2] * normals[i * 3 + 2]), 6));

        // Its materials joined in the order its triangles number them, each triangle one of them.
        var materialIds = objects.Where(o => o.Name == "Material").Select(o => (long)o.Values[0]).ToHashSet();
        var its = links.Where(l => l.Parent == modelId && materialIds.Contains(l.Child)).ToList();
        var numbered = (int[])geometry.Child("LayerElementMaterial")!.Child("Materials")!.Values[0];
        Assert.Equal(Enumerable.Range(0, its.Count), numbered.Distinct().OrderBy(n => n));
        Assert.Equal(scene.Nodes.Single(n => n.Id == w2.Id).Parts.Select(p => p.Look).Distinct().Count(), its.Count);

        // Every triangle there.
        Assert.Equal(scene.TriangleCount, objects.Where(o => o.Name == "Geometry").Sum(o => ((int[])o.Child("PolygonVertexIndex")!.Values[0]).Length / 3));
    }

    [Fact]
    public void FbxMaterialsCarryTheirColoursAndTheirPicturesInsideTheFile()
    {
        var (_, _, scene) = House();
        var top = FbxExport.Read(FbxExport.Binary(scene));
        var objects = Only(top, "Objects").Children;
        var links = Only(top, "Connections").Children.ToList();

        // Glass: its colour as light, 65% see-through.
        var glass = objects.Single(o => o.Name == "Material" && (string)o.Values[1] == "Glass\0\u0001Material");
        var look = scene.Looks.Single(l => l.Glass);
        var (r, g, b) = ModelScene.Linear(look.Colour);
        var properties = glass.Child("Properties70")!.Children;
        Assert.Equal(new object[] { r, g, b }, properties.Single(p => (string)p.Values[0] == "DiffuseColor").Values.Skip(4));
        Assert.Equal(0.65, (double)properties.Single(p => (string)p.Values[0] == "TransparencyFactor").Values[4], 9);
        Assert.Equal(0.35, (double)properties.Single(p => (string)p.Values[0] == "Opacity").Values[4], 9);

        // Brick: its picture a texture on its diffuse colour, the texture's video with the PNG inside it.
        var brick = objects.Single(o => o.Name == "Material" && (string)o.Values[1] == "Brick, Common\0\u0001Material");
        var texture = links.Single(c => (string)c.Values[0] == "OP" && (long)c.Values[2] == (long)brick.Values[0]);
        Assert.Equal("DiffuseColor", texture.Values[3]);
        var video = links.Single(c => (string)c.Values[0] == "OO" && (long)c.Values[2] == (long)texture.Values[1]);
        var clip = objects.Single(o => o.Name == "Video" && (long)o.Values[0] == (long)video.Values[1]);
        var png = (byte[])clip.Child("Content")!.Values[0];
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        var decoded = new PngBitmapDecoder(new MemoryStream(png), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        Assert.Equal((1024, 512), (decoded.PixelWidth, decoded.PixelHeight));
        Assert.Equal(objects.Count(o => o.Name == "Texture"), scene.TexturedLooks);
    }

    // ---- what goes in ---------------------------------------------------------------------------

    [Fact]
    public void OnlyWhatIsGivenGoesOutWithNoTriangleOfNoAreaAndNoPointUnused()
    {
        var (document, meshes, _) = House();

        // What the 3D view shows: the roofs hidden, none goes out.
        var shown = ModelScene.Of(document, meshes.Where(mesh => mesh.Kind != MeshKind.Roof).ToList());
        Assert.DoesNotContain(shown.Nodes, node => node.Category == "Roofs");
        Assert.Single(shown.Storeys);

        // A triangle with no area left out, and the point only it used.
        var wall = document.Walls.First();
        var mesh = new Mesh3D(wall.Id, wall.LevelId, MeshKind.Wall, new ColourRgb(200, 200, 200), "Paint");
        mesh.AddTriangle(new Point3D(0, 0, 0), new Point3D(1000, 0, 0), new Point3D(0, 0, 1000));
        mesh.AddTriangle(new Point3D(0, 0, 0), new Point3D(500, 0, 0), new Point3D(1000, 0, 0));
        var scene = ModelScene.Of(document, new[] { mesh });
        var part = Assert.Single(Assert.Single(scene.Nodes).Parts);
        Assert.Equal(3, part.Triangles.Count);
        Assert.Equal(3, part.Points.Count);
        Assert.Equal(1, scene.TriangleCount);
    }

    [Fact]
    public void APatternsPictureGoesOutAPowerOfTwoEachWayAndAPngReadsBackAsItWasWritten()
    {
        // Six by four pixels, each its own colour, read back the same.
        var pixels = Enumerable.Range(0, 6 * 4 * 3).Select(i => (byte)(i * 7 % 256)).ToArray();
        var decoded = new PngBitmapDecoder(new MemoryStream(PngFile.Encode(6, 4, pixels)), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        Assert.Equal((6, 4), (decoded.PixelWidth, decoded.PixelHeight));
        var back = new byte[6 * 4 * 3];
        new FormatConvertedBitmap(decoded, PixelFormats.Rgb24, null, 0).CopyPixels(back, 6 * 3, 0);
        Assert.Equal(pixels, back);

        // Block's picture, 1024 by 683, goes out 1024 by 512; plaster's 600 square, 512 square.
        foreach (var (pattern, width, height) in new[] { (SurfacePattern.Block, 1024, 512), (SurfacePattern.Render, 512, 512) })
        {
            var texture = SurfaceTextures.Of(SurfacePatterns.Standard(pattern, new ColourRgb(200, 190, 180)))!;
            var png = new PngBitmapDecoder(new MemoryStream(ModelScene.Png(texture)), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            Assert.Equal((width, height), (png.PixelWidth, png.PixelHeight));
        }
    }
}
