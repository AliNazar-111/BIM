using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Infrastructure.Interoperability;

/// <summary>
/// The 3D model as binary FBX 7.4, which 3ds Max, Maya, Blender, Unreal, Unity, Twinmotion and
/// Lumion read. In centimetres - FBX's own unit, so a program that does not read the file's unit
/// still has it the right size - with Y up and the front toward +Z, as Maya and most FBX files
/// have it: the model's north away from you. Each storey a null node, each element a mesh node in
/// it, placed at its corner, named for what it is, with its id, category, type, mark and storey as
/// its own properties; each look a Phong material, its colour as light (as Blender and Unreal read
/// it), see-through where the model is, and where its material has a pattern the pattern's picture
/// embedded in the file and laid on at its true size.
/// </summary>
public static class FbxExport
{
    private const int Version = 7400;

    // The file id and creation time the file's check is worked from, and the footer's ids: those
    // every FBX writer outside Autodesk's own writes, as the readers accept them.
    private static readonly byte[] HeadMagic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0\u001a\0");
    private static readonly byte[] FileId = { 0x28, 0xb3, 0x2a, 0xeb, 0xb6, 0x24, 0xcc, 0xc2, 0xbf, 0xc8, 0xb0, 0x2a, 0xa9, 0x2b, 0xfc, 0xf1 };
    private static readonly byte[] FootId = { 0xfa, 0xbc, 0xab, 0x09, 0xd0, 0xc8, 0xd4, 0x66, 0xb1, 0x76, 0xfb, 0x83, 0x1c, 0xf7, 0x26, 0x7e };
    private static readonly byte[] FootMagic = { 0xf8, 0x5a, 0x8c, 0x6a, 0xde, 0xf5, 0xd9, 0x7e, 0xec, 0xe9, 0x0c, 0xe3, 0x75, 0x8f, 0x29, 0x0b };
    private const string CreationTime = "1970-01-01 10:00:00:000";

    /// <summary>A record of the file: its name, its values in order, and the records inside it.</summary>
    public sealed class FbxNode
    {
        public FbxNode(string name, params object[] values) => (Name, Values) = (name, values.ToList());

        public string Name { get; }

        public List<object> Values { get; }

        public List<FbxNode> Children { get; } = new();

        public FbxNode Add(string name, params object[] values)
        {
            var child = new FbxNode(name, values);
            Children.Add(child);
            return child;
        }

        public FbxNode? Child(string name) => Children.FirstOrDefault(child => child.Name == name);
    }

    public static void Write(string path, ModelScene scene) => File.WriteAllBytes(path, Binary(scene));

    /// <summary>The scene as a binary FBX file.</summary>
    public static byte[] Binary(ModelScene scene) => Encode(Build(scene));

    /// <summary>The records of the scene's file, top to bottom, as <see cref="Encode"/> writes them.</summary>
    public static IReadOnlyList<FbxNode> Build(ModelScene scene)
    {
        var top = new List<FbxNode>();

        var header = new FbxNode("FBXHeaderExtension");
        header.Add("FBXHeaderVersion", 1003);
        header.Add("FBXVersion", Version);
        header.Add("EncryptionType", 0);
        var stamp = header.Add("CreationTimeStamp");
        var now = DateTime.Now;
        stamp.Add("Version", 1000);
        foreach (var (name, value) in new[] { ("Year", now.Year), ("Month", now.Month), ("Day", now.Day), ("Hour", now.Hour), ("Minute", now.Minute), ("Second", now.Second), ("Millisecond", now.Millisecond) })
            stamp.Add(name, value);
        header.Add("Creator", "BIM Designer");
        var info = header.Add("SceneInfo", Named("GlobalInfo", "SceneInfo"), "UserData");
        info.Add("Type", "UserData");
        info.Add("Version", 100);
        var meta = info.Add("MetaData");
        meta.Add("Version", 100);
        meta.Add("Title", scene.Name);
        foreach (var name in new[] { "Subject", "Author", "Keywords", "Revision", "Comment" }) meta.Add(name, string.Empty);
        var infoProperties = info.Add("Properties70");
        P(infoProperties, "ApplicationVendor", "KString", "", "", "BIM Designer");
        P(infoProperties, "ApplicationName", "KString", "", "", "BIM Designer");
        top.Add(header);
        top.Add(new FbxNode("FileId", FileId));
        top.Add(new FbxNode("CreationTime", CreationTime));
        top.Add(new FbxNode("Creator", "BIM Designer"));

        // Y up, the front toward +Z, X across: Maya's way round, and most FBX files'. In centimetres.
        var settings = new FbxNode("GlobalSettings");
        settings.Add("Version", 1000);
        var global = settings.Add("Properties70");
        foreach (var (name, value) in new[] { ("UpAxis", 1), ("UpAxisSign", 1), ("FrontAxis", 2), ("FrontAxisSign", 1), ("CoordAxis", 0), ("CoordAxisSign", 1), ("OriginalUpAxis", 1), ("OriginalUpAxisSign", 1) })
            P(global, name, "int", "Integer", "", value);
        P(global, "UnitScaleFactor", "double", "Number", "", 1.0);
        P(global, "OriginalUnitScaleFactor", "double", "Number", "", 1.0);
        P(global, "AmbientColor", "ColorRGB", "Color", "", 0.0, 0.0, 0.0);
        P(global, "DefaultCamera", "KString", "", "", "Producer Perspective");
        P(global, "TimeMode", "enum", "", "", 0);
        P(global, "TimeSpanStart", "KTime", "Time", "", 0L);
        P(global, "TimeSpanStop", "KTime", "Time", "", 46186158000L);
        P(global, "CustomFrameRate", "double", "Number", "", -1.0);
        top.Add(settings);

        long nextId = 1_000_000;
        long Id() => nextId++;
        var documents = new FbxNode("Documents");
        documents.Add("Count", 1);
        var document = documents.Add("Document", Id(), "Scene", "Scene");
        var documentProperties = document.Add("Properties70");
        P(documentProperties, "SourceObject", "object", "", "");
        P(documentProperties, "ActiveAnimStackName", "KString", "", "", "");
        document.Add("RootNode", 0L);
        top.Add(documents);
        top.Add(new FbxNode("References"));

        var objects = new FbxNode("Objects");
        var connections = new FbxNode("Connections");
        void Connect(long child, long parent) => connections.Add("C", "OO", child, parent);

        // The looks used, each a material; a picture embedded for each with one.
        var used = scene.Nodes.SelectMany(node => node.Parts.Select(part => part.Look)).Distinct().OrderBy(look => look).ToList();
        var materialIds = new Dictionary<int, long>();
        int models = 0, attributes = 0, geometries = 0, textures = 0;
        foreach (var index in used)
        {
            var look = scene.Looks[index];
            var id = Id();
            materialIds[index] = id;
            var material = objects.Add("Material", id, Named(look.Name, "Material"), string.Empty);
            material.Add("Version", 102);
            material.Add("ShadingModel", "phong");
            material.Add("MultiLayer", 0);
            var properties = material.Add("Properties70");
            var (r, g, b) = look.Texture is null ? ModelScene.Linear(look.Colour) : (1.0, 1.0, 1.0);
            var specular = look.Glass ? 0.5 : Math.Clamp(look.Reflectance * 4, 0.02, 0.5);
            P(properties, "ShadingModel", "KString", "", "", "phong");
            P(properties, "DiffuseColor", "Color", "", "A", r, g, b);
            P(properties, "DiffuseFactor", "Number", "", "A", 1.0);
            P(properties, "TransparentColor", "Color", "", "A", 1.0, 1.0, 1.0);
            P(properties, "TransparencyFactor", "Number", "", "A", 1 - look.Opacity);
            P(properties, "SpecularColor", "Color", "", "A", specular, specular, specular);
            P(properties, "SpecularFactor", "Number", "", "A", 1.0);
            P(properties, "ShininessExponent", "Number", "", "A", look.Glass ? 96.0 : 20.0);
            P(properties, "Diffuse", "Vector3D", "Vector", "", r, g, b);
            P(properties, "Specular", "Vector3D", "Vector", "", specular, specular, specular);
            P(properties, "Shininess", "double", "Number", "", look.Glass ? 96.0 : 20.0);
            P(properties, "Opacity", "double", "Number", "", look.Opacity);

            if (look.Texture is not { } texture) continue;
            var file = $"{Safe(look.Name)}.png";
            var png = ModelScene.Png(texture);
            var (textureId, videoId) = (Id(), Id());
            var video = objects.Add("Video", videoId, Named(look.Name, "Video"), "Clip");
            video.Add("Type", "Clip");
            var videoProperties = video.Add("Properties70");
            P(videoProperties, "Path", "KString", "XRefUrl", "", file);
            video.Add("UseMipMap", 0);
            video.Add("Filename", file);
            video.Add("RelativeFilename", file);
            video.Add("Content", png);
            var map = objects.Add("Texture", textureId, Named(look.Name, "Texture"), string.Empty);
            map.Add("Type", "TextureVideoClip");
            map.Add("Version", 202);
            map.Add("TextureName", Named(look.Name, "Texture"));
            var mapProperties = map.Add("Properties70");
            P(mapProperties, "UseMaterial", "bool", "", "", 1);
            map.Add("Media", Named(look.Name, "Video"));
            map.Add("FileName", file);
            map.Add("RelativeFilename", file);
            map.Add("ModelUVTranslation", 0.0, 0.0);
            map.Add("ModelUVScaling", 1.0, 1.0);
            map.Add("Texture_Alpha_Source", "None");
            map.Add("Cropping", 0, 0, 0, 0);
            connections.Add("C", "OO", videoId, textureId);
            connections.Add("C", "OP", textureId, id, "DiffuseColor");
            textures++;
        }

        // The project's storeys, each a null node at the scene's root; each element a mesh node on its storey, at its corner.
        foreach (var storey in scene.Storeys)
        {
            var (storeyId, attributeId) = (Id(), Id());
            var attribute = objects.Add("NodeAttribute", attributeId, Named(string.Empty, "NodeAttribute"), "Null");
            attribute.Add("TypeFlags", "Null");
            var storeyModel = objects.Add("Model", storeyId, Named(storey.Name, "Model"), "Null");
            storeyModel.Add("Version", 232);
            var storeyProperties = storeyModel.Add("Properties70");
            P(storeyProperties, "Elevation", "double", "Number", "U", storey.Elevation / 10);
            storeyModel.Add("Shading", true);
            storeyModel.Add("Culling", "CullingOff");
            Connect(attributeId, storeyId);
            Connect(storeyId, 0);
            (models, attributes) = (models + 1, attributes + 1);

            foreach (var node in storey.Nodes)
            {
                var (modelId, geometryId) = (Id(), Id());
                var looks = node.Parts.Select(part => part.Look).Distinct().ToList();
                objects.Children.Add(Geometry(geometryId, node, looks, scene));
                var model = objects.Add("Model", modelId, Named(node.Name, "Model"), "Mesh");
                model.Add("Version", 232);
                var properties = model.Add("Properties70");
                var (x, y, z) = Turned(node.Corner);
                P(properties, "Lcl Translation", "Lcl Translation", "", "A", x / 10, y / 10, z / 10);
                P(properties, "DefaultAttributeIndex", "int", "Integer", "", 0);
                P(properties, "Id", "KString", "", "U", node.Id.ToString());
                P(properties, "Category", "KString", "", "U", node.Category);
                if (node.Type.Length > 0) P(properties, "Type", "KString", "", "U", node.Type);
                if (node.Mark.Length > 0) P(properties, "Mark", "KString", "", "U", node.Mark);
                P(properties, "Storey", "KString", "", "U", storey.Name);
                model.Add("Shading", true);
                model.Add("Culling", "CullingOff");
                Connect(geometryId, modelId);

                // The materials in the order the geometry numbers them.
                foreach (var look in looks) Connect(materialIds[look], modelId);
                Connect(modelId, storeyId);
                (models, geometries) = (models + 1, geometries + 1);
            }
        }

        var definitions = new FbxNode("Definitions");
        definitions.Add("Version", 100);
        var counts = new[] { ("GlobalSettings", 1), ("Model", models), ("NodeAttribute", attributes), ("Geometry", geometries), ("Material", used.Count), ("Texture", textures), ("Video", textures) }
            .Where(count => count.Item2 > 0).ToList();
        definitions.Add("Count", counts.Sum(count => count.Item2));
        foreach (var (type, count) in counts) definitions.Add("ObjectType", type).Add("Count", count);

        top.Add(definitions);
        top.Add(objects);
        top.Add(connections);
        var takes = new FbxNode("Takes");
        takes.Add("Current", string.Empty);
        top.Add(takes);
        return top;
    }

    /// <summary>
    /// An element's triangles as one geometry: its points in centimetres from its corner, turned
    /// to Y up; which way each triangle corner faces; each triangle's material, numbered in the
    /// order of <paramref name="looks"/>; and each corner's place in its look's picture, where it has one.
    /// </summary>
    private static FbxNode Geometry(long id, ModelScene.Node node, IReadOnlyList<int> looks, ModelScene scene)
    {
        var points = new List<double>();
        var polygons = new List<int>();
        var normals = new List<double>();
        var materials = new List<int>();
        var places = new List<double>();
        var anyPicture = node.Parts.Any(part => part.Places is not null);
        foreach (var part in node.Parts)
        {
            var start = points.Count / 3;
            foreach (var p in part.Points)
            {
                var (x, y, z) = Turned(p);
                points.AddRange(new[] { x / 10, y / 10, z / 10 });
            }

            var texture = scene.Looks[part.Look].Texture;
            var material = looks.ToList().IndexOf(part.Look);
            for (var i = 0; i + 2 < part.Triangles.Count; i += 3)
            {
                var (a, b, c) = (part.Triangles[i], part.Triangles[i + 1], part.Triangles[i + 2]);
                polygons.Add(start + a);
                polygons.Add(start + b);
                polygons.Add(-(start + c) - 1);
                materials.Add(material);

                var flat = FlatNormal(part.Points[a], part.Points[b], part.Points[c]);
                for (var k = 0; k < 3; k++)
                {
                    var corner = part.Triangles[i + k];
                    var n = part.Normals is { } given ? Unit(given[corner]) ?? flat : flat;
                    var (nx, ny, nz) = Turned(n);
                    normals.AddRange(new[] { nx, ny, nz });
                    if (!anyPicture) continue;

                    // FBX's pictures run up from their bottom row: up the face is up the picture.
                    if (part.Places is { } placed && texture is not null)
                    {
                        var (u, v) = placed[i + k];
                        places.AddRange(new[] { u / texture.Length, v / texture.Rise });
                    }
                    else places.AddRange(new[] { 0.0, 0.0 });
                }
            }
        }

        var geometry = new FbxNode("Geometry", id, Named(node.Name, "Geometry"), "Mesh");
        geometry.Add("Properties70");
        geometry.Add("GeometryVersion", 124);
        geometry.Add("Vertices", points.ToArray());
        geometry.Add("PolygonVertexIndex", polygons.ToArray());

        var normalLayer = geometry.Add("LayerElementNormal", 0);
        normalLayer.Add("Version", 101);
        normalLayer.Add("Name", string.Empty);
        normalLayer.Add("MappingInformationType", "ByPolygonVertex");
        normalLayer.Add("ReferenceInformationType", "Direct");
        normalLayer.Add("Normals", normals.ToArray());

        if (anyPicture)
        {
            var uvLayer = geometry.Add("LayerElementUV", 0);
            uvLayer.Add("Version", 101);
            uvLayer.Add("Name", "UVMap");
            uvLayer.Add("MappingInformationType", "ByPolygonVertex");
            uvLayer.Add("ReferenceInformationType", "IndexToDirect");
            uvLayer.Add("UV", places.ToArray());
            uvLayer.Add("UVIndex", Enumerable.Range(0, places.Count / 2).ToArray());
        }

        var materialLayer = geometry.Add("LayerElementMaterial", 0);
        materialLayer.Add("Version", 101);
        materialLayer.Add("Name", string.Empty);
        materialLayer.Add("MappingInformationType", looks.Count == 1 ? "AllSame" : "ByPolygon");
        materialLayer.Add("ReferenceInformationType", "IndexToDirect");
        materialLayer.Add("Materials", looks.Count == 1 ? new[] { 0 } : materials.ToArray());

        var layer = geometry.Add("Layer", 0);
        layer.Add("Version", 100);
        foreach (var type in anyPicture ? new[] { "LayerElementNormal", "LayerElementMaterial", "LayerElementUV" } : new[] { "LayerElementNormal", "LayerElementMaterial" })
        {
            var element = layer.Add("LayerElement");
            element.Add("Type", type);
            element.Add("TypedIndex", 0);
        }

        return geometry;
    }

    private static Point3D FlatNormal(Point3D a, Point3D b, Point3D c)
    {
        var (ux, uy, uz) = (b.X - a.X, b.Y - a.Y, b.Z - a.Z);
        var (vx, vy, vz) = (c.X - a.X, c.Y - a.Y, c.Z - a.Z);
        return Unit(new Point3D(uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx)) ?? new Point3D(0, 0, 1);
    }

    private static Point3D? Unit(Point3D n)
    {
        var length = Math.Sqrt(n.X * n.X + n.Y * n.Y + n.Z * n.Z);
        return length > 1e-12 && double.IsFinite(length) ? new Point3D(n.X / length, n.Y / length, n.Z / length) : null;
    }

    /// <summary>A point of the model, Z up with north away, turned to Y up with the front toward +Z.</summary>
    private static (double X, double Y, double Z) Turned(Point3D p) => (p.X, p.Z, -p.Y);

    /// <summary>An object's name as the binary format has it: its own name, then its class, between them a nought and a one.</summary>
    private static string Named(string name, string kind) => $"{name}\0\u0001{kind}";

    /// <summary>A name safe for a file.</summary>
    private static string Safe(string name)
    {
        var safe = new string(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is ' ' or ',' ? '_' : c).ToArray());
        return safe.Length == 0 ? "texture" : safe;
    }

    /// <summary>A property in a Properties70 record: its name, type, label, flags, then its values.</summary>
    private static void P(FbxNode properties, string name, string type, string label, string flags, params object[] values) =>
        properties.Children.Add(new FbxNode("P", new object[] { name, type, label, flags }.Concat(values).ToArray()));

    // ---- the binary encoding -------------------------------------------------------------

    /// <summary>
    /// The records as a binary FBX 7.4 file: its header, each record with where it ends, how many
    /// values it has and their length, its name, its values each with its type's letter, then the
    /// records inside it and a record of noughts closing them; and the footer.
    /// </summary>
    public static byte[] Encode(IReadOnlyList<FbxNode> top)
    {
        using var stream = new MemoryStream();
        stream.Write(HeadMagic);
        WriteUInt32(stream, Version);
        WriteChildren(stream, top, closeEmpty: false);

        stream.Write(FootId);
        stream.Write(new byte[4]);
        var pad = (int)(((stream.Position + 15) & ~15L) - stream.Position);
        stream.Write(new byte[pad == 0 ? 16 : pad]);
        WriteUInt32(stream, Version);
        stream.Write(new byte[120]);
        stream.Write(FootMagic);
        return stream.ToArray();
    }

    private const int SentinelLength = 13;

    private static void WriteChildren(Stream stream, IReadOnlyList<FbxNode> children, bool closeEmpty)
    {
        if (children.Count == 0)
        {
            if (closeEmpty) stream.Write(new byte[SentinelLength]);
            return;
        }

        for (var i = 0; i < children.Count; i++) WriteNode(stream, children[i], i == children.Count - 1);
        stream.Write(new byte[SentinelLength]);
    }

    private static void WriteNode(Stream stream, FbxNode node, bool last)
    {
        var start = stream.Position;
        stream.Write(new byte[12]);
        var name = Encoding.ASCII.GetBytes(node.Name);
        stream.WriteByte((byte)name.Length);
        stream.Write(name);
        var valuesStart = stream.Position;
        foreach (var value in node.Values) WriteValue(stream, value);
        var valuesLength = stream.Position - valuesStart;

        // A record with nothing in it and no values is closed all the same, unless it is the last of its list.
        WriteChildren(stream, node.Children, closeEmpty: node.Values.Count == 0 && !last);

        var end = stream.Position;
        stream.Position = start;
        WriteUInt32(stream, (uint)end);
        WriteUInt32(stream, (uint)node.Values.Count);
        WriteUInt32(stream, (uint)valuesLength);
        stream.Position = end;
    }

    private static void WriteValue(Stream stream, object value)
    {
        Span<byte> eight = stackalloc byte[8];
        switch (value)
        {
            case bool flag:
                stream.WriteByte((byte)'C');
                stream.WriteByte(flag ? (byte)1 : (byte)0);
                break;
            case short small:
                stream.WriteByte((byte)'Y');
                BinaryPrimitives.WriteInt16LittleEndian(eight, small);
                stream.Write(eight[..2]);
                break;
            case int whole:
                stream.WriteByte((byte)'I');
                BinaryPrimitives.WriteInt32LittleEndian(eight, whole);
                stream.Write(eight[..4]);
                break;
            case long big:
                stream.WriteByte((byte)'L');
                BinaryPrimitives.WriteInt64LittleEndian(eight, big);
                stream.Write(eight);
                break;
            case float single:
                stream.WriteByte((byte)'F');
                BinaryPrimitives.WriteSingleLittleEndian(eight, single);
                stream.Write(eight[..4]);
                break;
            case double number:
                stream.WriteByte((byte)'D');
                BinaryPrimitives.WriteDoubleLittleEndian(eight, number);
                stream.Write(eight);
                break;
            case string text:
                stream.WriteByte((byte)'S');
                var bytes = Encoding.UTF8.GetBytes(text);
                WriteUInt32(stream, (uint)bytes.Length);
                stream.Write(bytes);
                break;
            case byte[] raw:
                stream.WriteByte((byte)'R');
                WriteUInt32(stream, (uint)raw.Length);
                stream.Write(raw);
                break;
            case int[] wholes:
                var ints = new byte[wholes.Length * 4];
                for (var i = 0; i < wholes.Length; i++) BinaryPrimitives.WriteInt32LittleEndian(ints.AsSpan(i * 4), wholes[i]);
                WriteArray(stream, 'i', wholes.Length, ints);
                break;
            case double[] numbers:
                var doubles = new byte[numbers.Length * 8];
                for (var i = 0; i < numbers.Length; i++) BinaryPrimitives.WriteDoubleLittleEndian(doubles.AsSpan(i * 8), numbers[i]);
                WriteArray(stream, 'd', numbers.Length, doubles);
                break;
            case long[] bigs:
                var longs = new byte[bigs.Length * 8];
                for (var i = 0; i < bigs.Length; i++) BinaryPrimitives.WriteInt64LittleEndian(longs.AsSpan(i * 8), bigs[i]);
                WriteArray(stream, 'l', bigs.Length, longs);
                break;
            default:
                throw new ArgumentException($"An FBX value cannot be a {value.GetType().Name}.");
        }
    }

    /// <summary>An array: its count, whether it is deflated - when over 128 bytes, as Autodesk's own converter does - and its bytes.</summary>
    private static void WriteArray(Stream stream, char type, int count, byte[] data)
    {
        stream.WriteByte((byte)type);
        WriteUInt32(stream, (uint)count);
        if (data.Length <= 128)
        {
            WriteUInt32(stream, 0);
            WriteUInt32(stream, (uint)data.Length);
            stream.Write(data);
            return;
        }

        using var deflated = new MemoryStream();
        using (var zlib = new ZLibStream(deflated, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(data, 0, data.Length);
        WriteUInt32(stream, 1);
        WriteUInt32(stream, (uint)deflated.Length);
        deflated.Position = 0;
        deflated.CopyTo(stream);
    }

    private static void WriteUInt32(Stream stream, uint value)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(four, value);
        stream.Write(four);
    }

    // ---- reading back, for checking -------------------------------------------------------

    /// <summary>
    /// A binary FBX file's records read back: refused where a record does not end where it says,
    /// so a file written wrongly is caught before a program is given it.
    /// </summary>
    public static IReadOnlyList<FbxNode> Read(byte[] file)
    {
        if (file.Length < 27 || !file.AsSpan(0, HeadMagic.Length).SequenceEqual(HeadMagic)) throw new InvalidDataException("Not a binary FBX file.");
        var version = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(23));
        if (version >= 7500) throw new InvalidDataException($"FBX {version} is read with 64-bit offsets, which this does not read.");
        var at = 27;
        var top = new List<FbxNode>();
        while (ReadNode(file, ref at) is { } node) top.Add(node);
        return top;
    }

    private static FbxNode? ReadNode(byte[] file, ref int at)
    {
        var end = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at));
        var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 4));
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 8));
        var nameLength = file[at + 12];
        if (end == 0 && count == 0 && length == 0 && nameLength == 0)
        {
            at += SentinelLength;
            return null;
        }

        var name = Encoding.ASCII.GetString(file, at + 13, nameLength);
        at += 13 + nameLength;
        var valuesEnd = at + length;
        var node = new FbxNode(name);
        for (var i = 0; i < count; i++) node.Values.Add(ReadValue(file, ref at));
        if (at != valuesEnd) throw new InvalidDataException($"{name}'s values run to {at}, not {valuesEnd} as it says.");
        while (at < end && ReadNode(file, ref at) is { } child) node.Children.Add(child);
        if (at != end) throw new InvalidDataException($"{name} ends at {at}, not {end} as it says.");
        return node;
    }

    private static object ReadValue(byte[] file, ref int at)
    {
        var type = (char)file[at++];
        var span = file.AsSpan(at);
        switch (type)
        {
            case 'C': at += 1; return span[0] != 0;
            case 'Y': at += 2; return BinaryPrimitives.ReadInt16LittleEndian(span);
            case 'I': at += 4; return BinaryPrimitives.ReadInt32LittleEndian(span);
            case 'F': at += 4; return BinaryPrimitives.ReadSingleLittleEndian(span);
            case 'L': at += 8; return BinaryPrimitives.ReadInt64LittleEndian(span);
            case 'D': at += 8; return BinaryPrimitives.ReadDoubleLittleEndian(span);
            case 'S' or 'R':
                var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(span);
                at += 4 + length;
                return type == 'S' ? Encoding.UTF8.GetString(file, at - length, length) : file.AsSpan(at - length, length).ToArray();
            case 'i' or 'd' or 'l' or 'f' or 'b':
                var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(span);
                var encoding = BinaryPrimitives.ReadUInt32LittleEndian(span[4..]);
                var bytes = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[8..]);
                var data = span.Slice(12, bytes).ToArray();
                at += 12 + bytes;
                if (encoding == 1)
                {
                    using var inflated = new MemoryStream();
                    using (var zlib = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress)) zlib.CopyTo(inflated);
                    data = inflated.ToArray();
                }

                return type switch
                {
                    'i' => Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(i * 4))).ToArray(),
                    'd' => Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadDoubleLittleEndian(data.AsSpan(i * 8))).ToArray(),
                    'l' => Enumerable.Range(0, count).Select(i => BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(i * 8))).ToArray(),
                    'f' => Enumerable.Range(0, count).Select(i => (double)BinaryPrimitives.ReadSingleLittleEndian(data.AsSpan(i * 4))).ToArray(),
                    _ => data.Take(count).Select(b => b != 0).ToArray()
                };
            default:
                throw new InvalidDataException($"A value of type '{type}' at {at - 1} is not one FBX has.");
        }
    }
}
