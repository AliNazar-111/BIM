using System.Text.Json;
using System.Text.Json.Nodes;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Infrastructure.Serialization;

/// <summary>Thrown when a file is not a family file, or is of a newer format than this build knows.</summary>
public sealed class FamilyFileException : Exception
{
    public FamilyFileException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>What a family file holds, as it is kept on disk (round 242).</summary>
internal sealed class FamilyFileDto
{
    public string Format { get; set; } = FamilyFile.FormatName;
    public int Version { get; set; } = FamilyFile.CurrentVersion;
    public DateTime SavedUtc { get; set; }
    public ComponentTypeDto? Family { get; set; }
    public TypeIdentityDto? Identity { get; set; }
    public MaterialDto? Material { get; set; }
}

/// <summary>
/// A family file as read: the family it holds, to be looked at - an id of its own, in no project -
/// and the material it is made of, as they were saved.
/// </summary>
public sealed class FamilyFileContent
{
    private string? _fingerprint;

    internal FamilyFileContent(FamilyFileDto dto)
    {
        Dto = dto;
        Type = FamilyFile.TypeOf(dto, Guid.NewGuid());
        Material = dto.Material is { } material ? ProjectFile.ReadMaterial(material) : null;
        if (Material is not null) Type.MaterialId = Material.Id;
    }

    internal FamilyFileDto Dto { get; }

    public ComponentType Type { get; }

    public Material? Material { get; }

    public DateTime SavedUtc => Dto.SavedUtc;

    /// <summary>What it is, all but where it is kept: the same for two families alike in everything but their ids.</summary>
    public string Fingerprint => _fingerprint ??= FamilyFile.FingerprintOf(Dto);
}

/// <summary>
/// A component family in a file of its own (<c>.bfam</c>, JSON, round 242): what it is drawn with,
/// its parameters and formulas, its data, its maker and classification, and its material - to be
/// kept in a library and loaded into any project, as the project file keeps each of them.
/// </summary>
public static class FamilyFile
{
    public const string Extension = ".bfam";

    public const string FileFilter = "BIMDesigner family (*.bfam)|*.bfam|All files (*.*)|*.*";

    internal const string FormatName = "BIMDesigner family";

    /// <summary>Raised by one when the format changes in a way older builds cannot read.</summary>
    public const int CurrentVersion = 1;

    /// <summary>What a family file of a project's family holds, its material the project's of it.</summary>
    public static FamilyFileContent Of(ComponentType type, BimDocument document) => new(DtoOf(type, document));

    public static string ToJson(FamilyFileContent content) => JsonSerializer.Serialize(content.Dto, ProjectFile.FileOptions);

    /// <summary>Writes a project's family to a file, through a temporary one so a failure cannot spoil what was there.</summary>
    public static void Save(ComponentType type, BimDocument document, string path)
    {
        var dto = DtoOf(type, document);
        dto.SavedUtc = DateTime.UtcNow;
        var json = JsonSerializer.Serialize(dto, ProjectFile.FileOptions);
        if (System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)) is { } folder) Directory.CreateDirectory(folder);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);
    }

    public static FamilyFileContent Read(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            throw new FamilyFileException($"{System.IO.Path.GetFileName(path)} could not be read: {failure.Message}", failure);
        }

        return Parse(json, System.IO.Path.GetFileName(path));
    }

    /// <summary>A family file's text read: refused if it is not one, is of a newer format, or has no family in it.</summary>
    public static FamilyFileContent Parse(string json, string called = "The file")
    {
        FamilyFileDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<FamilyFileDto>(json, ProjectFile.StrictOptions);
        }
        catch (JsonException)
        {
            try
            {
                dto = JsonSerializer.Deserialize<FamilyFileDto>(json, ProjectFile.FileOptions);
            }
            catch (JsonException failure)
            {
                var at = failure.LineNumber is { } line ? $" (its text goes wrong at line {line + 1}, character {(failure.BytePositionInLine ?? 0) + 1})" : string.Empty;
                throw new FamilyFileException($"{called} is not a family file{at}.", failure);
            }
        }

        if (dto is null || !string.Equals(dto.Format, FormatName, StringComparison.Ordinal))
            throw new FamilyFileException($"{called} is not a family file.");
        if (dto.Version > CurrentVersion)
            throw new FamilyFileException($"{called} was saved by a newer version of the app (family format {dto.Version}; this one reads up to {CurrentVersion}).");
        if (dto.Family is null || string.IsNullOrWhiteSpace(dto.Family.Name))
            throw new FamilyFileException($"{called} has no family in it.");

        return new FamilyFileContent(dto);
    }

    /// <summary>The project's family of a name, if it has one.</summary>
    public static ComponentType? Twin(BimDocument document, string name) =>
        document.TypesOf<ComponentType>().FirstOrDefault(type => string.Equals(type.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The step that loads a family into a project: in the place of the project's family of its
    /// name when replacing - the same id, so what was placed from that one is built from this - or
    /// beside it, under a name of its own. Its material is the project's of that name where the
    /// project has one, and comes with it where it has none.
    /// </summary>
    public static LoadFamilyCommand Load(BimDocument document, FamilyFileContent content, bool replace)
    {
        var twin = replace ? Twin(document, content.Type.Name) : null;
        var family = TypeOf(content.Dto, twin?.Id ?? Guid.NewGuid());
        if (twin is null) family.Name = TypeNames.Unique(document, family.Name.Trim());

        Material? added = null;
        if (content.Material is { } material)
        {
            if (document.FindMaterial(material.Id) is { } same) family.MaterialId = same.Id;
            else if (document.Materials.FirstOrDefault(own => string.Equals(own.Name, material.Name, StringComparison.OrdinalIgnoreCase)) is { } named) family.MaterialId = named.Id;
            else
            {
                added = ProjectFile.ReadMaterial(content.Dto.Material!);
                family.MaterialId = added.Id;
            }
        }
        else if (document.FindMaterial(family.MaterialId) is null) family.MaterialId = Guid.Empty;

        return new LoadFamilyCommand(document, family, twin, added);
    }

    /// <summary>Whether two hold the same family, wherever each is kept.</summary>
    public static bool SameAs(FamilyFileContent one, FamilyFileContent other) => one.Fingerprint == other.Fingerprint;

    /// <summary>The family a file holds, as a type of the id given.</summary>
    internal static ComponentType TypeOf(FamilyFileDto dto, Guid id)
    {
        var family = dto.Family!;
        var saved = family.Id;
        family.Id = id;
        try
        {
            var type = ProjectFile.ReadComponentType(family);
            if (dto.Identity is { } identity) ProjectFile.ReadIdentity(identity, type);
            return type;
        }
        finally
        {
            family.Id = saved;
        }
    }

    /// <summary>The file's text with its ids and the time it was saved left out, and its material by name: what it is, not where.</summary>
    internal static string FingerprintOf(FamilyFileDto dto)
    {
        var node = JsonSerializer.SerializeToNode(dto, ProjectFile.FileOptions)!.AsObject();
        node.Remove("savedUtc");
        if (node["family"] is JsonObject family)
        {
            family.Remove("id");
            family.Remove("materialId");
        }

        if (node["identity"] is JsonObject identity) identity.Remove("id");
        node["material"] = dto.Material?.Name;
        return node.ToJsonString();
    }

    private static FamilyFileDto DtoOf(ComponentType type, BimDocument document) => new()
    {
        Family = ProjectFile.WriteComponentType(type),
        Identity = ProjectFile.WriteIdentity(type),
        Material = document.FindMaterial(type.MaterialId) is { } material ? ProjectFile.WriteMaterial(material) : null
    };
}
