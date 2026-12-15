using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// The 3D model as glTF 2.0, the Khronos Group's open format for 3D scenes, which Blender, Unreal,
/// Twinmotion, three.js and the web viewers read: a .glb, one file with everything in it, or a
/// .gltf with its triangles and pictures in a .bin beside it. In metres, Y up and the front toward
/// +Z as glTF has it - the model's north away from you. Each storey a node, each element a node in
/// it named for what it is and carrying its id, category, type, mark and storey as extras, placed
/// at its corner; each look a material - its colour as light, faded where the model is seen
/// through, and where its material has a pattern the pattern's picture repeating at its true size.
/// </summary>
public static class GltfExport
{
    private const int ArrayBuffer = 34962, ElementArrayBuffer = 34963, Float = 5126, UnsignedShort = 5123, UnsignedInt = 5125;

    /// <summary>
    /// Writes the scene: a .glb on its own, or a .gltf and, where there is anything in it, its .bin
    /// beside it of the same name.
    /// </summary>
    public static void Write(string path, ModelScene scene)
    {
        if (Path.GetExtension(path).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            var binName = Path.GetFileNameWithoutExtension(path) + ".bin";
            var (json, bin) = Build(scene, Uri.EscapeDataString(binName));
            if (bin.Length > 0) File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, binName), bin);
            File.WriteAllBytes(path, json);
            return;
        }

        File.WriteAllBytes(path, Binary(scene));
    }

    /// <summary>The scene as a .glb: its JSON and its triangles and pictures in one file.</summary>
    public static byte[] Binary(ModelScene scene)
    {
        var (json, bin) = Build(scene, null);
        var jsonLength = Pad(json.Length);
        var binLength = Pad(bin.Length);
        var total = 12 + 8 + jsonLength + (bin.Length > 0 ? 8 + binLength : 0);
        var file = new byte[total];
        var span = file.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, 0x46546C67);  // "glTF"
        BinaryPrimitives.WriteUInt32LittleEndian(span[4..], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..], (uint)total);
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..], (uint)jsonLength);
        BinaryPrimitives.WriteUInt32LittleEndian(span[16..], 0x4E4F534A);  // "JSON"
        json.CopyTo(span[20..]);
        span.Slice(20 + json.Length, jsonLength - json.Length).Fill((byte)' ');
        if (bin.Length > 0)
        {
            var at = 20 + jsonLength;
            BinaryPrimitives.WriteUInt32LittleEndian(span[at..], (uint)binLength);
            BinaryPrimitives.WriteUInt32LittleEndian(span[(at + 4)..], 0x004E4942);  // "BIN"
            bin.CopyTo(span[(at + 8)..]);
        }

        return file;
    }

    private static int Pad(int length) => (length + 3) & ~3;

    /// <summary>
    /// The scene's JSON and its binary buffer: the buffer named by <paramref name="binUri"/> for a
    /// .gltf, or the .glb's own where it is null.
    /// </summary>
    public static (byte[] Json, byte[] Bin) Build(ModelScene scene, string? binUri)
    {
        var bin = new MemoryStream();
        var bufferViews = new JsonArray();
        var accessors = new JsonArray();

        int View(byte[] data, int? target)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            var view = new JsonObject { ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = data.Length };
            if (target is { } t) view["target"] = t;
            bin.Write(data);
            bufferViews.Add(view);
            return bufferViews.Count - 1;
        }

        int Accessor(byte[] data, int target, int componentType, int count, string type, JsonArray? min = null, JsonArray? max = null)
        {
            var accessor = new JsonObject { ["bufferView"] = View(data, target), ["componentType"] = componentType, ["count"] = count, ["type"] = type };
            if (min is not null) accessor["min"] = min;
            if (max is not null) accessor["max"] = max;
            accessors.Add(accessor);
            return accessors.Count - 1;
        }

        // The looks used, each a material; the pictures among them, each an image and a texture repeating it.
        var used = scene.Nodes.SelectMany(node => node.Parts.Select(part => part.Look)).Distinct().OrderBy(look => look).ToList();
        var materialOf = new Dictionary<int, int>();
        var materials = new JsonArray();
        var images = new JsonArray();
        var textures = new JsonArray();
        foreach (var index in used)
        {
            var look = scene.Looks[index];
            var (r, g, b) = look.Texture is null ? ModelScene.Linear(look.Colour) : (1.0, 1.0, 1.0);
            var pbr = new JsonObject
            {
                ["baseColorFactor"] = new JsonArray(r, g, b, look.Opacity),
                ["metallicFactor"] = 0.0,
                ["roughnessFactor"] = look.Glass ? 0.05 : look.Reflectance > 0.03 ? 0.35 : 0.85
            };
            if (look.Texture is { } texture)
            {
                images.Add(new JsonObject
                {
                    ["name"] = look.Name,
                    ["bufferView"] = View(ModelScene.Png(texture), null),
                    ["mimeType"] = "image/png"
                });
                textures.Add(new JsonObject { ["sampler"] = 0, ["source"] = images.Count - 1 });
                pbr["baseColorTexture"] = new JsonObject { ["index"] = textures.Count - 1 };
            }

            var material = new JsonObject { ["name"] = look.Name, ["pbrMetallicRoughness"] = pbr, ["doubleSided"] = true };
            if (look.Opacity < 1) material["alphaMode"] = "BLEND";
            materials.Add(material);
            materialOf[index] = materials.Count - 1;
        }

        // Each element a mesh of its parts and a node placed at its corner; each storey a node of them; the project the root.
        var meshes = new JsonArray();
        var nodes = new JsonArray();
        var root = new JsonObject { ["name"] = scene.Name, ["children"] = new JsonArray() };
        nodes.Add(root);
        foreach (var storey in scene.Storeys)
        {
            var storeyNode = new JsonObject { ["name"] = storey.Name, ["children"] = new JsonArray(), ["extras"] = new JsonObject { ["elevation"] = storey.Elevation / 1000 } };
            nodes.Add(storeyNode);
            root["children"]!.AsArray().Add(nodes.Count - 1);
            foreach (var node in storey.Nodes)
            {
                var primitives = new JsonArray();
                foreach (var part in node.Parts)
                    primitives.Add(Primitive(part, scene.Looks[part.Look].Texture, materialOf[part.Look], Accessor));
                meshes.Add(new JsonObject { ["name"] = node.Name, ["primitives"] = primitives });

                var extras = new JsonObject { ["id"] = node.Id.ToString(), ["category"] = node.Category };
                if (node.Type.Length > 0) extras["type"] = node.Type;
                if (node.Mark.Length > 0) extras["mark"] = node.Mark;
                extras["storey"] = storey.Name;
                var (x, y, z) = Turned(node.Corner);
                nodes.Add(new JsonObject
                {
                    ["name"] = node.Name,
                    ["mesh"] = meshes.Count - 1,
                    ["translation"] = new JsonArray(x / 1000, y / 1000, z / 1000),
                    ["extras"] = extras
                });
                storeyNode["children"]!.AsArray().Add(nodes.Count - 1);
            }
        }

        var gltf = new JsonObject
        {
            ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "BIM Designer" },
            ["scene"] = 0,
            ["scenes"] = new JsonArray(new JsonObject { ["name"] = scene.Name, ["nodes"] = new JsonArray(0) }),
            ["nodes"] = nodes
        };
        if (meshes.Count > 0) gltf["meshes"] = meshes;
        if (materials.Count > 0) gltf["materials"] = materials;
        if (textures.Count > 0)
        {
            gltf["textures"] = textures;
            gltf["images"] = images;
            gltf["samplers"] = new JsonArray(new JsonObject { ["magFilter"] = 9729, ["minFilter"] = 9987, ["wrapS"] = 10497, ["wrapT"] = 10497 });
        }

        if (accessors.Count > 0) gltf["accessors"] = accessors;
        if (bufferViews.Count > 0)
        {
            gltf["bufferViews"] = bufferViews;
            var buffer = new JsonObject { ["byteLength"] = bin.Length };
            if (binUri is not null) buffer["uri"] = binUri;
            gltf["buffers"] = new JsonArray(buffer);
        }

        var json = Encoding.UTF8.GetBytes(gltf.ToJsonString(new JsonSerializerOptions { WriteIndented = binUri is not null }));
        return (json, bin.ToArray());
    }

    /// <summary>
    /// A part as a primitive: its points in metres, turned to glTF's Y up; which way a curved one
    /// faces at each; and where its look has a picture, each triangle its own three corners with
    /// their places in the picture.
    /// </summary>
    private static JsonObject Primitive(ModelScene.Part part, Core.Rendering.SurfaceTexture? texture, int material,
        Func<byte[], int, int, int, string, JsonArray?, JsonArray?, int> accessor)
    {
        var attributes = new JsonObject();
        var primitive = new JsonObject { ["attributes"] = attributes, ["material"] = material };
        var corners = part.Places is not null && texture is not null;

        // The points, three to a triangle where each has its own place in the picture.
        var count = corners ? part.Triangles.Count : part.Points.Count;
        Point3D PointAt(int i) => part.Points[corners ? part.Triangles[i] : i];
        Point3D? NormalAt(int i) => part.Normals?[corners ? part.Triangles[i] : i];

        var positions = new byte[count * 12];
        var (min, max) = (new[] { float.MaxValue, float.MaxValue, float.MaxValue }, new[] { float.MinValue, float.MinValue, float.MinValue });
        for (var i = 0; i < count; i++)
        {
            var (x, y, z) = Turned(PointAt(i));
            var values = new[] { (float)(x / 1000), (float)(y / 1000), (float)(z / 1000) };
            for (var k = 0; k < 3; k++)
            {
                BinaryPrimitives.WriteSingleLittleEndian(positions.AsSpan(i * 12 + k * 4), values[k]);
                (min[k], max[k]) = (Math.Min(min[k], values[k]), Math.Max(max[k], values[k]));
            }
        }

        attributes["POSITION"] = accessor(positions, ArrayBuffer, Float, count, "VEC3",
            new JsonArray(min.Select(v => JsonValue.Create((double)v)).ToArray<JsonNode?>()), new JsonArray(max.Select(v => JsonValue.Create((double)v)).ToArray<JsonNode?>()));

        if (part.Normals is not null)
        {
            var normals = new byte[count * 12];
            for (var i = 0; i < count; i++)
            {
                var n = NormalAt(i)!.Value;
                var (x, y, z) = Turned(n);
                var length = Math.Sqrt(x * x + y * y + z * z);
                (x, y, z) = length > 1e-12 ? (x / length, y / length, z / length) : (0, 1, 0);
                BinaryPrimitives.WriteSingleLittleEndian(normals.AsSpan(i * 12), (float)x);
                BinaryPrimitives.WriteSingleLittleEndian(normals.AsSpan(i * 12 + 4), (float)y);
                BinaryPrimitives.WriteSingleLittleEndian(normals.AsSpan(i * 12 + 8), (float)z);
            }

            attributes["NORMAL"] = accessor(normals, ArrayBuffer, Float, count, "VEC3", null, null);
        }

        if (corners)
        {
            // Along the face in repeats of the picture, and up it - glTF's pictures run down from their top row, as these do.
            var places = new byte[count * 8];
            for (var i = 0; i < count; i++)
            {
                var (u, v) = part.Places![i];
                BinaryPrimitives.WriteSingleLittleEndian(places.AsSpan(i * 8), (float)(u / texture!.Length));
                BinaryPrimitives.WriteSingleLittleEndian(places.AsSpan(i * 8 + 4), (float)(-v / texture.Rise));
            }

            attributes["TEXCOORD_0"] = accessor(places, ArrayBuffer, Float, count, "VEC2", null, null);
            return primitive;
        }

        // Shared points: the triangles by index, two bytes each where there are few enough points.
        var small = part.Points.Count <= ushort.MaxValue;
        var indices = new byte[part.Triangles.Count * (small ? 2 : 4)];
        for (var i = 0; i < part.Triangles.Count; i++)
        {
            if (small) BinaryPrimitives.WriteUInt16LittleEndian(indices.AsSpan(i * 2), (ushort)part.Triangles[i]);
            else BinaryPrimitives.WriteUInt32LittleEndian(indices.AsSpan(i * 4), (uint)part.Triangles[i]);
        }

        primitive["indices"] = accessor(indices, ElementArrayBuffer, small ? UnsignedShort : UnsignedInt, part.Triangles.Count, "SCALAR", null, null);
        return primitive;
    }

    /// <summary>A point of the model, Z up with north away, as glTF has it: Y up, the front toward +Z.</summary>
    private static (double X, double Y, double Z) Turned(Point3D p) => (p.X, p.Z, -p.Y);
}
