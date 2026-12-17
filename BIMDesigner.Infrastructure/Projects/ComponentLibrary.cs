using System.Text.Json;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Materials;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Infrastructure.Projects;

/// <summary>The component library as its user has set it: the folders it looks in, the favourites, and those placed from it lately.</summary>
public sealed class LibrarySettings
{
    public List<string> Folders { get; set; } = new();
    public List<string> Favourites { get; set; } = new();
    public List<string> Recent { get; set; } = new();
}

/// <summary>A family file the library could not read, and why.</summary>
public sealed record LibraryProblem(string Path, string Said);

/// <summary>The family files found in the library's folders, and those that could not be read.</summary>
public sealed class LibraryScan
{
    public static readonly LibraryScan Empty = new(new Dictionary<string, FamilyFileContent>(), Array.Empty<LibraryProblem>());

    public LibraryScan(IReadOnlyDictionary<string, FamilyFileContent> files, IReadOnlyList<LibraryProblem> problems)
    {
        Files = files;
        Problems = problems;
    }

    /// <summary>Each file read, by its path.</summary>
    public IReadOnlyDictionary<string, FamilyFileContent> Files { get; }

    public IReadOnlyList<LibraryProblem> Problems { get; }
}

/// <summary>
/// The component library (round 242): the project's families, the app's own the project does not
/// have, and family files kept in folders of the user's - found, looked at, loaded into a project
/// and placed, and a project's families saved into it.
/// </summary>
public static class ComponentLibrary
{
    /// <summary>Where the library's settings are kept.</summary>
    public static string SettingsFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BIMDesigner");

    /// <summary>The folder a new library starts with, and families are saved into when it has none.</summary>
    public static string DefaultFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "BIMDesigner", "Component Library");

    private static string SettingsFile => Path.Combine(SettingsFolder, "Component Library.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static readonly Lazy<BimDocument> Standard = new(BimDocument.CreateDefault);

    /// <summary>The app's own families, as a new project has them.</summary>
    public static BimDocument StandardLibrary => Standard.Value;

    /// <summary>The settings as kept; a library never set up, or settings that cannot be read, start with the folder it starts with.</summary>
    public static LibrarySettings ReadSettings()
    {
        try
        {
            if (File.Exists(SettingsFile) && JsonSerializer.Deserialize<LibrarySettings>(File.ReadAllText(SettingsFile), Options) is { } settings)
            {
                settings.Folders = Clean(settings.Folders);
                settings.Favourites = Clean(settings.Favourites);
                settings.Recent = Clean(settings.Recent).Take(ComponentCatalogue.RecentKept).ToList();
                return settings;
            }
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            Diagnostics.AppLog.Warning("The component library's settings could not be read; it starts again.", failure);
        }

        return new LibrarySettings { Folders = { DefaultFolder } };
    }

    public static void WriteSettings(LibrarySettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsFolder);
            File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings, Options));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            Diagnostics.AppLog.Warning("The component library's settings could not be kept.", failure);
        }
    }

    /// <summary>Every family file in the folders and the folders in them; a folder not there is passed over, a file that cannot be read listed with why.</summary>
    public static LibraryScan Scan(IEnumerable<string> folders)
    {
        var files = new Dictionary<string, FamilyFileContent>(StringComparer.OrdinalIgnoreCase);
        var problems = new List<LibraryProblem>();
        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            IEnumerable<string> found;
            try
            {
                if (!Directory.Exists(folder)) continue;
                found = Directory.EnumerateFiles(folder, "*" + FamilyFile.Extension, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).ToList();
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException)
            {
                problems.Add(new LibraryProblem(folder, failure.Message));
                continue;
            }

            foreach (var path in found.Order(StringComparer.OrdinalIgnoreCase))
            {
                if (files.ContainsKey(path)) continue;
                try
                {
                    files[path] = FamilyFile.Read(path);
                }
                catch (FamilyFileException failure)
                {
                    problems.Add(new LibraryProblem(path, failure.Message));
                }
            }
        }

        return new LibraryScan(files, problems);
    }

    /// <summary>
    /// Everything the library lists for a project: its families, the app's own it does not have
    /// (those for its country - a US project's, an English one's), and the family files found.
    /// </summary>
    public static IReadOnlyList<CatalogueItem> Catalogue(BimDocument document, LibraryScan scan)
    {
        var own = document.TypesOf<ComponentType>().Where(type => ProjectTemplates.Fits(document, type)).ToList();
        var names = own.Select(type => type.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var items = own.Select(type => new CatalogueItem(type, CatalogueSource.Project)).ToList();
        items.AddRange(StandardLibrary.TypesOf<ComponentType>()
            .Where(type => ProjectTemplates.Fits(document, type) && !names.Contains(type.Name.Trim()))
            .Select(type => new CatalogueItem(type, CatalogueSource.Standard)));
        items.AddRange(scan.Files.Select(file => new CatalogueItem(file.Value.Type, CatalogueSource.File, file.Key)));
        return items;
    }

    /// <summary>What a family file of an item would hold: the file's own, or the project's or the app's family as it is.</summary>
    public static FamilyFileContent ContentOf(CatalogueItem item, BimDocument document, LibraryScan scan) => item.Source switch
    {
        CatalogueSource.File when item.Path is { } path && scan.Files.TryGetValue(path, out var content) => content,
        CatalogueSource.Standard => FamilyFile.Of(item.Type, StandardLibrary),
        _ => FamilyFile.Of(item.Type, document)
    };

    /// <summary>The material an item is drawn in, wherever it is kept.</summary>
    public static Material? MaterialOf(CatalogueItem item, BimDocument document, LibraryScan scan) => item.Source switch
    {
        CatalogueSource.File when item.Path is { } path && scan.Files.TryGetValue(path, out var content) => content.Material,
        CatalogueSource.Standard => StandardLibrary.FindMaterial(item.Type.MaterialId),
        _ => document.FindMaterial(item.Type.MaterialId)
    };

    /// <summary>The IFC class a component of the family goes out as.</summary>
    public static string IfcClassOf(ComponentType type) => Interoperability.IfcExport.ClassName(type);

    /// <summary>Where a family is saved in a library folder: a folder of its category, a file of its name.</summary>
    public static string PathFor(ComponentType type, string folder) =>
        Path.Combine(folder, FileNameOf(ComponentCatalogue.CategoryName(type.Kind)), FileNameOf(type.Name) + FamilyFile.Extension);

    /// <summary>A name made a file's: what a file name cannot hold made a dash.</summary>
    public static string FileNameOf(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var made = new string(name.Trim().Select(c => bad.Contains(c) ? '-' : c).ToArray()).Trim('.', ' ');
        return made.Length == 0 ? "Family" : made;
    }

    private static List<string> Clean(List<string>? entries) =>
        (entries ?? new List<string>()).Where(entry => !string.IsNullOrWhiteSpace(entry)).Select(entry => entry.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
}
