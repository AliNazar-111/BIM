using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Infrastructure.Projects;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// The component library (round 242): a family kept in a file of its own and loaded into another
/// project, beside its families or in the place of one; the app's own families brought back after a
/// purge; families found by words, category and maker; and the library's folders and settings.
/// </summary>
public class ComponentLibraryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bim-library-" + Guid.NewGuid().ToString("N"));
    private readonly string _settingsWere = ComponentLibrary.SettingsFolder;
    private readonly string _defaultWas = ComponentLibrary.DefaultFolder;

    public ComponentLibraryTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        ComponentLibrary.SettingsFolder = _settingsWere;
        ComponentLibrary.DefaultFolder = _defaultWas;
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    /// <summary>A desk 1400 x 700, its height 740 + 360 from a formula; a top at Desk Height, a void through it; a maker's data; walnut.</summary>
    private static ComponentType Desk(BimDocument document)
    {
        var walnut = new Material("Walnut, Oiled") { SurfaceColour = new ColourRgb(0x5C, 0x3A, 0x21), Density = 640 };
        document.AddMaterial(walnut);
        var family = new FamilyDefinition
        {
            Name = "Library Desk", Width = 1400, Depth = 700, Height = 1100, MaterialId = walnut.Id,
            Parameters =
            {
                new FamilyParameter { Name = "Desk Height", Kind = FamilyParameterKind.Length, Value = 740, Instance = true },
                new FamilyParameter { Name = "Top Thickness", Kind = FamilyParameterKind.Length, Value = 30 }
            },
            SizeFormulas = { ["Height"] = "Desk Height + 360" },
            Solids =
            {
                new ComponentSolid { Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Formulas = { ["Bottom"] = "Desk Height - Top Thickness", ["Height"] = "Top Thickness" } },
                new ComponentSolid { Name = "Cable Hole", Shape = SolidShape.Cylinder, From = 0.3, To = 0.36, Back = 0.2, Front = 0.3, Bottom = 0.6, Top = 0.7, IsVoid = true }
            }
        };
        var type = family.NewType(document);
        type.Manufacturer = "Acme Furniture";
        type.ModelNumber = "LD-1400";
        type.Url = "https://example.com/ld-1400";
        type.Description = "A desk with a cable hole";
        type.Cost = 450m;
        type.ClassificationCode = "Pr_40_30_25_22";
        type.PartsWarranty = 5;
        type.LabourWarranty = 2;
        type.ExpectedLife = 15;
        document.AddType(type);
        return type;
    }

    private static Component Place(BimDocument document, ComponentType type, double x)
    {
        var component = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, 0) };
        document.Add(component);
        return component;
    }

    [Fact]
    public void AFamilyFileKeepsEverythingAboutItsFamilyAndLoadsIntoAnotherProject()
    {
        var home = BimDocument.CreateDefault();
        var desk = Desk(home);
        var path = Path.Combine(_folder, "Library Desk.bfam");
        FamilyFile.Save(desk, home, path);

        var read = FamilyFile.Read(path);
        var type = read.Type;
        Assert.NotEqual(desk.Id, type.Id);
        Assert.Equal(("Library Desk", BuiltInCategory.Furniture, ComponentForm.Custom), (type.Name, type.Kind, type.Form));
        // 740 + 360 = 1100 high, worked out again as it is read.
        Assert.Equal((1400.0, 700.0, 1100.0), (type.Width, type.Depth, type.Height));
        Assert.Equal("Desk Height + 360", type.SizeFormulas["Height"]);
        Assert.Equal(new[] { ("Desk Height", 740.0, true), ("Top Thickness", 30.0, false) },
            type.Parameters.Select(parameter => (parameter.Name, parameter.Value, parameter.Instance)));
        Assert.Equal(new[] { "Top", "Cable Hole" }, type.Solids.Select(solid => solid.Name));
        Assert.Equal("Desk Height - Top Thickness", type.Solids[0].Formulas["Bottom"]);
        Assert.True(type.Solids[1].IsVoid);
        Assert.Equal(SolidShape.Cylinder, type.Solids[1].Shape);
        Assert.Equal(("Acme Furniture", "LD-1400", "https://example.com/ld-1400", "A desk with a cable hole", 450m),
            (type.Manufacturer, type.ModelNumber, type.Url, type.Description, type.Cost));
        Assert.Equal(("Pr_40_30_25_22", 5.0, 2.0, 15.0), (type.ClassificationCode, type.PartsWarranty, type.LabourWarranty, type.ExpectedLife));
        Assert.Equal(("Walnut, Oiled", 640.0, new ColourRgb(0x5C, 0x3A, 0x21)), (read.Material!.Name, read.Material.Density, read.Material.SurfaceColour));
        Assert.True(FamilyFile.SameAs(read, FamilyFile.Of(desk, home)));

        // Into a project with no walnut: the family comes with a new id, and its walnut with it - both gone again on undo.
        var other = BimDocument.CreateDefault();
        var materials = other.Materials.Count();
        var load = FamilyFile.Load(other, read, replace: true);
        load.Redo();
        var loaded = FamilyFile.Twin(other, "Library Desk")!;
        Assert.NotEqual(desk.Id, loaded.Id);
        Assert.Equal(materials + 1, other.Materials.Count());
        Assert.Equal("Walnut, Oiled", other.FindMaterial(loaded.MaterialId)!.Name);
        Assert.Equal("Load Family Library Desk", load.Name);
        load.Undo();
        Assert.Null(FamilyFile.Twin(other, "Library Desk"));
        Assert.Equal(materials, other.Materials.Count());

        // A project with a walnut of that name already draws it in its own.
        var walnut = new Material("walnut, oiled");
        other.AddMaterial(walnut);
        FamilyFile.Load(other, read, replace: false).Redo();
        Assert.Equal(walnut.Id, FamilyFile.Twin(other, "Library Desk")!.MaterialId);
    }

    [Fact]
    public void LoadedInThePlaceOfAFamilyWhatWasPlacedFromItIsBuiltFromTheNewOne()
    {
        var project = BimDocument.CreateDefault();
        var desk = Desk(project);
        var placed = new[] { Place(project, desk, 0), Place(project, desk, 2000) };

        // The library's desk is wider, and a table now.
        var library = BimDocument.CreateDefault();
        var wider = Desk(library);
        wider.Width = 1600;
        wider.Kind = BuiltInCategory.Furniture;
        var file = FamilyFile.Of(wider, library);
        Assert.False(FamilyFile.SameAs(file, FamilyFile.Of(desk, project)));

        var replace = FamilyFile.Load(project, file, replace: true);
        Assert.Equal(2, replace.Placed);
        Assert.Equal("Reload Family Library Desk", replace.Name);
        replace.Redo();
        var now = project.FindType<ComponentType>(desk.Id)!;
        Assert.NotSame(desk, now);
        Assert.Equal(1600, now.Width);
        Assert.All(placed, component => Assert.Equal(desk.Id, component.TypeId));
        Assert.Single(project.TypesOf<ComponentType>(), type => type.Name == "Library Desk");
        replace.Undo();
        Assert.Same(desk, project.FindType<ComponentType>(desk.Id));
        Assert.Equal(1400, desk.Width);

        // Beside it: a name of its own, an id of its own, the placed desks left on the old one.
        var beside = FamilyFile.Load(project, file, replace: false);
        Assert.Equal(0, beside.Placed);
        beside.Redo();
        var copy = FamilyFile.Twin(project, "Library Desk 2")!;
        Assert.NotEqual(desk.Id, copy.Id);
        Assert.Equal(1600, copy.Width);
        Assert.Equal(1400, project.FindType<ComponentType>(desk.Id)!.Width);
    }

    [Fact]
    public void AFamilyOfTheAppsOwnPurgedFromAProjectIsInTheLibraryToBringBack()
    {
        var project = BimDocument.CreateDefault();
        var bath = project.TypesOf<ComponentType>().Single(type => type.Name == "Bath - 1700 x 700");
        project.RemoveType(bath);
        project.PurgedLibrary.Add(Purging.KeyOf(bath));

        var catalogue = ComponentLibrary.Catalogue(project, LibraryScan.Empty);
        var standard = Assert.Single(catalogue, item => item.Source == CatalogueSource.Standard);
        Assert.Equal("Bath - 1700 x 700", standard.Type.Name);
        Assert.Equal(project.TypesOf<ComponentType>().Count(type => ProjectTemplates.Fits(project, type)),
            catalogue.Count(item => item.Source == CatalogueSource.Project));

        var load = FamilyFile.Load(project, ComponentLibrary.ContentOf(standard, project, LibraryScan.Empty), replace: true);
        load.Redo();
        var back = FamilyFile.Twin(project, "Bath - 1700 x 700")!;
        Assert.Equal((1700.0, 700.0, 550.0, ComponentForm.Bath), (back.Width, back.Depth, back.Height, back.Form));
        Assert.NotSame(standard.Type, back);
        Assert.DoesNotContain(Purging.KeyOf(bath), project.PurgedLibrary);
        Assert.DoesNotContain(ComponentLibrary.Catalogue(project, LibraryScan.Empty), item => item.Source == CatalogueSource.Standard);
        load.Undo();
        Assert.Contains(Purging.KeyOf(bath), project.PurgedLibrary);
    }

    [Fact]
    public void FamiliesAreFoundByWordsCategoryAndMaker()
    {
        var project = BimDocument.CreateDefault();
        var items = ComponentLibrary.Catalogue(project, LibraryScan.Empty);
        var all = ComponentCatalogue.Search(items, new CatalogueQuery());
        Assert.Equal(items.Count, all.Count);
        Assert.Equal(all.Select(item => item.Type.Name).Order(StringComparer.OrdinalIgnoreCase), all.Select(item => item.Type.Name));

        // A word as typed, or with its punctuation read as spaces.
        string[] Names(CatalogueQuery query) => ComponentCatalogue.Search(items, query).Select(item => item.Type.Name).ToArray();
        Assert.Equal(new[] { "WC - Close Coupled", "WC - Close Coupled, 480 Seat" }, Names(new CatalogueQuery { Text = "close-coupled" }));
        Assert.Equal(Names(new CatalogueQuery { Text = "close-coupled" }), Names(new CatalogueQuery { Text = "  Close   coupled " }));

        // By a classification's title or its code, typed any case.
        var suites = project.TypesOf<ComponentType>().Where(type => type.ClassificationCode == "Pr_40_20_93_97" && ProjectTemplates.Fits(project, type)).Select(type => type.Name).Order(StringComparer.OrdinalIgnoreCase);
        Assert.Contains("WC - Close Coupled", suites);
        Assert.Equal(suites, Names(new CatalogueQuery { Text = "wc suites" }));
        var pans = Names(new CatalogueQuery { Text = "pr_40_20_93_94" });
        Assert.Contains("WC - Wall Hung", pans);
        Assert.All(pans, name => Assert.Equal("Pr_40_20_93_94", project.TypesOf<ComponentType>().Single(type => type.Name == name).ClassificationCode));
        Assert.Empty(Names(new CatalogueQuery { Text = "close coupled bath" }));

        // Each category counted as the rest of the query leaves it; picking one shows that many.
        var sanitary = new CatalogueQuery { Text = "wc" };
        var categories = ComponentCatalogue.Categories(items, sanitary);
        Assert.Equal(ComponentCatalogue.Search(items, sanitary).Count, categories.Sum(entry => entry.Count));
        foreach (var (category, count) in categories)
            Assert.Equal(count, ComponentCatalogue.Search(items, sanitary with { Category = category }).Count);

        // Two baths given a maker: it heads the makers, those with none after it.
        foreach (var name in new[] { "Bath - 1700 x 700", "Bath - 1800 x 800" })
            project.TypesOf<ComponentType>().Single(type => type.Name == name).Manufacturer = "Acme Baths";
        var makers = ComponentCatalogue.Makers(items, new CatalogueQuery());
        Assert.Equal(("Acme Baths", 2), makers[0]);
        Assert.Equal((ComponentCatalogue.NoMaker, items.Count - 2), makers[1]);
        Assert.Equal(new[] { "Bath - 1700 x 700", "Bath - 1800 x 800" }, Names(new CatalogueQuery { Maker = "acme baths" }));
        Assert.Equal("Acme Baths", Names(new CatalogueQuery { Sort = CatalogueSort.Maker })[..2].Select(name => project.TypesOf<ComponentType>().Single(type => type.Name == name).Manufacturer).Distinct().Single());
        Assert.Equal(new[] { "Bath - 1800 x 800" }, Names(new CatalogueQuery { Text = "acme 1800" }));

        // The favourites, and the recently placed in the order they were placed.
        var favourites = new HashSet<string> { "wc - wall hung", "bath - 1700 x 700" };
        Assert.Equal(new[] { "Bath - 1700 x 700", "WC - Wall Hung" }, Names(new CatalogueQuery { Show = CatalogueShow.Favourites, Favourites = favourites }));
        var recent = new List<string>();
        foreach (var name in new[] { "Bath - 1700 x 700", "WC - Wall Hung", "WC - Close Coupled", "Bath - 1700 x 700" })
            recent = ComponentCatalogue.Used(recent, ComponentCatalogue.KeyOf(project.TypesOf<ComponentType>().Single(type => type.Name == name)));
        Assert.Equal(new[] { "Bath - 1700 x 700", "WC - Close Coupled", "WC - Wall Hung" }, Names(new CatalogueQuery { Show = CatalogueShow.Recent, Recent = recent }));
        Assert.Equal(new[] { "Bath - 1700 x 700", "WC - Close Coupled", "WC - Wall Hung" }, Names(new CatalogueQuery { Sort = CatalogueSort.Recent, Recent = recent })[..3]);
        Assert.Equal(ComponentCatalogue.RecentKept, Enumerable.Range(0, 30).Aggregate(new List<string>(), (list, i) => ComponentCatalogue.Used(list, $"family {i}")).Count);
    }

    [Fact]
    public void TheLibraryReadsItsFoldersAndSaysWhatItCannotRead()
    {
        var home = BimDocument.CreateDefault();
        var desk = Desk(home);
        var saved = ComponentLibrary.PathFor(desk, _folder);
        Assert.Equal(Path.Combine(_folder, "Furniture", "Library Desk.bfam"), saved);
        FamilyFile.Save(desk, home, saved);

        File.WriteAllText(Path.Combine(_folder, "Broken.bfam"), "{ not json");
        File.WriteAllText(Path.Combine(_folder, "Other.bfam"), "{\"format\":\"Something else\",\"version\":1}");
        File.WriteAllText(Path.Combine(_folder, "Newer.bfam"), FamilyFile.ToJson(FamilyFile.Of(desk, home)).Replace("\"version\": 1", "\"version\": 99"));
        File.WriteAllText(Path.Combine(_folder, "Empty.bfam"), "{\"format\":\"BIMDesigner family\",\"version\":1}");
        File.WriteAllText(Path.Combine(_folder, "Not a family.txt"), "hello");

        var scan = ComponentLibrary.Scan(new[] { _folder, Path.Combine(_folder, "not there") });
        var file = Assert.Single(scan.Files);
        Assert.Equal(saved, file.Key);
        Assert.Equal(4, scan.Problems.Count);
        Assert.Contains(scan.Problems, problem => problem.Path.EndsWith("Broken.bfam") && problem.Said.StartsWith("Broken.bfam is not a family file"));
        Assert.Contains(scan.Problems, problem => problem.Path.EndsWith("Other.bfam") && problem.Said == "Other.bfam is not a family file.");
        Assert.Contains(scan.Problems, problem => problem.Path.EndsWith("Newer.bfam") && problem.Said.Contains("newer version of the app (family format 99"));
        Assert.Contains(scan.Problems, problem => problem.Path.EndsWith("Empty.bfam") && problem.Said == "Empty.bfam has no family in it.");

        // Listed beside the project's own, the same desk as the one it was saved from.
        var item = Assert.Single(ComponentLibrary.Catalogue(home, scan), entry => entry.Source == CatalogueSource.File);
        Assert.Equal(saved, item.Path);
        Assert.True(FamilyFile.SameAs(ComponentLibrary.ContentOf(item, home, scan), FamilyFile.Of(desk, home)));
        Assert.Equal("Walnut, Oiled", ComponentLibrary.MaterialOf(item, home, scan)!.Name);

        Assert.Equal("A-B- C-", ComponentLibrary.FileNameOf(" A/B: C? "));
        Assert.Equal("Family", ComponentLibrary.FileNameOf("..."));
    }

    [Fact]
    public void TheLibrarysSettingsAreKeptAndStartWithItsOwnFolder()
    {
        ComponentLibrary.SettingsFolder = Path.Combine(_folder, "settings");
        ComponentLibrary.DefaultFolder = Path.Combine(_folder, "My Library");

        var fresh = ComponentLibrary.ReadSettings();
        Assert.Equal(new[] { Path.Combine(_folder, "My Library") }, fresh.Folders);
        Assert.Empty(fresh.Favourites);

        fresh.Folders.Add("  D:\\Shared Families  ");
        fresh.Folders.Add("d:\\shared families");
        fresh.Favourites.Add("bath - 1700 x 700");
        fresh.Recent = Enumerable.Range(0, 25).Select(i => $"family {i}").ToList();
        ComponentLibrary.WriteSettings(fresh);

        var read = ComponentLibrary.ReadSettings();
        Assert.Equal(new[] { Path.Combine(_folder, "My Library"), "D:\\Shared Families" }, read.Folders);
        Assert.Equal(new[] { "bath - 1700 x 700" }, read.Favourites);
        Assert.Equal(ComponentCatalogue.RecentKept, read.Recent.Count);

        File.WriteAllText(Path.Combine(_folder, "settings", "Component Library.json"), "{ broken");
        Assert.Equal(new[] { Path.Combine(_folder, "My Library") }, ComponentLibrary.ReadSettings().Folders);
    }
}
