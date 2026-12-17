using System.Text;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.Core.Architecture;

/// <summary>Where a family the component library lists is (round 242).</summary>
public enum CatalogueSource
{
    /// <summary>In the project open.</summary>
    Project,

    /// <summary>One of the app's own families the project does not have: purged from it, say.</summary>
    Standard,

    /// <summary>A family file in one of the library's folders.</summary>
    File
}

/// <summary>Which families the library shows.</summary>
public enum CatalogueShow
{
    Everything,
    InProject,
    Standard,
    Files,
    Favourites,
    Recent
}

/// <summary>The order the library lists them in.</summary>
public enum CatalogueSort
{
    Name,
    Category,
    Maker,
    Recent
}

/// <summary>A family the library lists: what it is, where it is, and the file it is in if it is in one.</summary>
public sealed record CatalogueItem(ComponentType Type, CatalogueSource Source, string? Path = null)
{
    /// <summary>What it is known by in the favourites and the recently placed: its name, whichever project or file it is in.</summary>
    public string Key => ComponentCatalogue.KeyOf(Type);
}

/// <summary>What the library is asked for: words to find, a category, a maker, which families, and in what order.</summary>
public sealed record CatalogueQuery
{
    /// <summary>Words each family shown has somewhere in what is said of it: its name, category, maker, model, description or classification.</summary>
    public string Text { get; init; } = string.Empty;

    public BuiltInCategory? Category { get; init; }

    /// <summary>The maker asked for: <see cref="ComponentCatalogue.NoMaker"/> for those no maker is given for, none for any.</summary>
    public string? Maker { get; init; }

    public CatalogueShow Show { get; init; }

    public CatalogueSort Sort { get; init; }

    /// <summary>The favourites' keys.</summary>
    public IReadOnlySet<string> Favourites { get; init; } = new HashSet<string>();

    /// <summary>The keys of those placed from the library, most recent first.</summary>
    public IReadOnlyList<string> Recent { get; init; } = Array.Empty<string>();
}

/// <summary>
/// The component library's catalogue (round 242): the families of the project, the app's own the
/// project does not have, and the family files in the library's folders, found by words and
/// narrowed by category and maker, with how many each category and maker would show.
/// </summary>
public static class ComponentCatalogue
{
    /// <summary>What a family no maker is given for is listed under.</summary>
    public const string NoMaker = "Not given";

    /// <summary>The most kept as recently placed.</summary>
    public const int RecentKept = 20;

    public static string KeyOf(ElementType type) => type.Name.Trim().ToLowerInvariant();

    /// <summary>Its category as the library says it.</summary>
    public static string CategoryName(BuiltInCategory category) => EnumText.Humanise(category);

    /// <summary>Its maker as the library lists it.</summary>
    public static string MakerOf(ComponentType type) =>
        string.IsNullOrWhiteSpace(type.Manufacturer) ? NoMaker : type.Manufacturer.Trim();

    /// <summary>The families asked for, in the order asked for.</summary>
    public static IReadOnlyList<CatalogueItem> Search(IEnumerable<CatalogueItem> items, CatalogueQuery query) =>
        Sorted(items.Where(item => Shown(item, query) && InCategory(item, query) && ByMaker(item, query) && Matches(item.Type, query.Text)), query).ToList();

    /// <summary>Each category with how many families it would show, the rest of the query as it is.</summary>
    public static IReadOnlyList<(BuiltInCategory Category, int Count)> Categories(IEnumerable<CatalogueItem> items, CatalogueQuery query) =>
        items.Where(item => Shown(item, query) && ByMaker(item, query) && Matches(item.Type, query.Text))
            .GroupBy(item => item.Type.Kind)
            .Select(group => (group.Key, group.Count()))
            .OrderBy(entry => CategoryName(entry.Key), StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Each maker with how many families it would show, those given first and those not given last.</summary>
    public static IReadOnlyList<(string Maker, int Count)> Makers(IEnumerable<CatalogueItem> items, CatalogueQuery query) =>
        items.Where(item => Shown(item, query) && InCategory(item, query) && Matches(item.Type, query.Text))
            .GroupBy(item => MakerOf(item.Type), StringComparer.OrdinalIgnoreCase)
            .Select(group => (group.Key, group.Count()))
            .OrderBy(entry => entry.Key == NoMaker)
            .ThenBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>
    /// Whether every word is somewhere in what is said of it. A word is found as typed, or with its
    /// punctuation read as spaces: "close-coupled" finds "Close Coupled", "pr_40_20" a code.
    /// </summary>
    public static bool Matches(ComponentType type, string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (words.Length == 0) return true;

        var said = Said(type);
        var plain = Plain(said);
        return words.All(word => said.Contains(word, StringComparison.OrdinalIgnoreCase) || Plain(word) is { Length: > 0 } bare && plain.Contains(bare, StringComparison.Ordinal));
    }

    /// <summary>A family placed from the library, put at the top of the recently placed.</summary>
    public static List<string> Used(IEnumerable<string> recent, string key)
    {
        var list = recent.Where(entry => !string.Equals(entry, key, StringComparison.OrdinalIgnoreCase)).ToList();
        list.Insert(0, key);
        return list.Take(RecentKept).ToList();
    }

    /// <summary>Everything said of a family the words are looked for in.</summary>
    private static string Said(ComponentType type)
    {
        var code = type.ClassificationCode ?? string.Empty;
        return string.Join(" | ",
            type.Name, CategoryName(type.Kind), EnumText.Humanise(type.Form), type.Manufacturer, type.ModelNumber, type.Description,
            type.Keynote, type.TypeMark, type.MadeOf, code, LibraryClassification.Titles.GetValueOrDefault(code) ?? string.Empty);
    }

    /// <summary>Lower case, letters and digits kept, anything else one space.</summary>
    private static string Plain(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c)) builder.Append(char.ToLowerInvariant(c));
            else if (builder.Length > 0 && builder[^1] != ' ') builder.Append(' ');
        }

        return builder.ToString().TrimEnd();
    }

    private static bool Shown(CatalogueItem item, CatalogueQuery query) => query.Show switch
    {
        CatalogueShow.InProject => item.Source == CatalogueSource.Project,
        CatalogueShow.Standard => item.Source == CatalogueSource.Standard,
        CatalogueShow.Files => item.Source == CatalogueSource.File,
        CatalogueShow.Favourites => query.Favourites.Contains(item.Key),
        CatalogueShow.Recent => query.Recent.Contains(item.Key, StringComparer.OrdinalIgnoreCase),
        _ => true
    };

    private static bool InCategory(CatalogueItem item, CatalogueQuery query) => query.Category is not { } category || item.Type.Kind == category;

    private static bool ByMaker(CatalogueItem item, CatalogueQuery query) =>
        query.Maker is not { } maker || string.Equals(MakerOf(item.Type), maker, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<CatalogueItem> Sorted(IEnumerable<CatalogueItem> items, CatalogueQuery query)
    {
        var byName = StringComparer.OrdinalIgnoreCase;
        IOrderedEnumerable<CatalogueItem> sorted;
        if (query.Sort == CatalogueSort.Recent || query.Show == CatalogueShow.Recent)
        {
            var place = query.Recent.Select((key, index) => (key, index)).GroupBy(entry => entry.key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First().index, StringComparer.OrdinalIgnoreCase);
            sorted = items.OrderBy(item => place.GetValueOrDefault(item.Key, int.MaxValue)).ThenBy(item => item.Type.Name, byName);
        }
        else
        {
            sorted = query.Sort switch
            {
                CatalogueSort.Category => items.OrderBy(item => CategoryName(item.Type.Kind), byName).ThenBy(item => item.Type.Name, byName),
                CatalogueSort.Maker => items.OrderBy(item => MakerOf(item.Type) == NoMaker).ThenBy(item => MakerOf(item.Type), byName).ThenBy(item => item.Type.Name, byName),
                _ => items.OrderBy(item => item.Type.Name, byName)
            };
        }

        return sorted.ThenBy(item => item.Source).ThenBy(item => item.Path, byName);
    }
}

/// <summary>
/// A family brought into a project from the library, as one step (round 242): beside the
/// project's own families, or in the place of its family of the same name - the components placed
/// from that one then built from this. Its material comes with it where the project has none of
/// that name, and a family of the app's own brought back after a purge is no longer counted purged.
/// </summary>
public sealed class LoadFamilyCommand : IUndoableCommand
{
    private readonly BimDocument _document;
    private readonly ComponentType _family;
    private readonly ComponentType? _replaced;
    private readonly Material? _material;
    private readonly IReadOnlyList<Component> _placed;
    private bool _wasPurged;

    /// <param name="family">The family as it comes in: its own id, or, replacing one, that one's.</param>
    /// <param name="replacing">The project's family it takes the place of, if any.</param>
    /// <param name="material">A material it brings, the project having none of its name.</param>
    public LoadFamilyCommand(BimDocument document, ComponentType family, ComponentType? replacing, Material? material)
    {
        if (replacing is not null && replacing.Id != family.Id)
            throw new ArgumentException("A family taking another's place takes its id, so what was placed from that one is built from it.", nameof(family));
        if (replacing is null && document.FindType<ElementType>(family.Id) is not null)
            throw new ArgumentException("A family loaded beside the project's own needs an id of its own.", nameof(family));

        _document = document;
        _family = family;
        _replaced = replacing;
        _material = material;
        _placed = replacing is null ? Array.Empty<Component>() : document.All<Component>().Where(component => component.TypeId == replacing.Id).ToList();
    }

    /// <summary>The family as it is in the project once loaded.</summary>
    public ComponentType Family => _family;

    public string Name => _replaced is null ? $"Load Family {_family.Name}" : $"Reload Family {_family.Name}";

    /// <summary>How many components placed in the project are built from it once it is in.</summary>
    public int Placed => _placed.Count;

    public void Redo()
    {
        if (_material is not null) _document.AddMaterial(_material);
        _document.AddType(_family);
        _wasPurged = _document.PurgedLibrary.Remove(Purging.KeyOf(_family));
        foreach (var component in _placed) component.TypeKind = _family.Kind;
    }

    public void Undo()
    {
        if (_replaced is not null) _document.AddType(_replaced);
        else _document.RemoveType(_family);
        if (_material is not null) _document.RemoveMaterial(_material);
        if (_wasPurged) _document.PurgedLibrary.Add(Purging.KeyOf(_family));
        foreach (var component in _placed) component.TypeKind = _replaced!.Kind;
    }
}
