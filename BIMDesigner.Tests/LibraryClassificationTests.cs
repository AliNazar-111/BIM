using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.UI;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Round 179: the library's types coded to Uniclass 2015 as a project starts - Systems and Products codes as NBS publishes them - and its Elements/functions table whole.</summary>
[Collection("Wpf")]
public class LibraryClassificationTests
{
    [Fact]
    public void ANewProjectsTypesComeCodedToUniclass()
    {
        // Each kind of type to its system or product, as the Systems and Products tables (v1.25) give them.
        var document = BimDocument.CreateDefault();
        string Code(string name) => document.ElementTypes.First(type => type.Name == name).ClassificationCode;
        Assert.Equal("Ss_25_13_50", Code("Exterior - Brick on Block 330mm"));
        Assert.Equal("Ss_25_10_32_90", Code("Timber Frame - Brick Clad 315mm"));
        Assert.Equal("Ss_25_10_30_35", Code("Stud Wall - Acoustic 125mm"));
        Assert.Equal("Ss_20_60", Code("Retaining - Concrete 250mm"));
        Assert.Equal("Ss_30_12_33_90", Code("Floor - Timber 220mm"));
        Assert.Equal("Ss_30_12_85_70", Code("Floor - Screed on Slab 250mm"));
        Assert.Equal("Ss_30_40_95_55", Code("Roof - Slate on Timber Rafters 150mm"));
        Assert.Equal("Ss_30_40_92_85", Code("Roof - Water Reed Thatch 300mm on Insulated Rafters"));
        Assert.Equal("Pr_30_59_24_28", Code("Fire Door FD30S - 900 x 2100"));
        Assert.Equal("Pr_30_59_24", Code("Front Door - 1000 x 2100"));
        Assert.Equal("Pr_30_59_98", Code("Casement - 1200 x 1200"));
        Assert.Equal("Ss_20_20_75_35", Code("UB 203x133x25"));
        Assert.Equal("Ss_20_30_75_85", Code("Glulam GL24h 140 x 140"));
        Assert.Equal("Ss_20_05_15_91", Code("Strip Footing - 600 x 225"));
        Assert.Equal("Pr_65_52_63_17", Code("Copper - BS EN 1057"));
        Assert.Equal("Pr_65_52_07_88", Code("PVC-U Drain - BS EN 1401"));
        Assert.Equal("Pr_65_65_25_14", Code("Round - Galvanised Spiral"));
        Assert.Equal("Pr_40_20_93_97", document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Toilet).ClassificationCode);
        Assert.Equal("Pr_75_80_30_80", document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.SmokeAlarm).ClassificationCode);

        // Plain boxes by their names: a nappy changing unit, an examination couch, a medical couch (round 207).
        Assert.Equal("Pr_40_20_76_06", Code("Nappy Changing Unit - 1200 x 700, with Steps"));
        Assert.Equal("Pr_40_50_51_28", Code("Examination Couch - Three-Section 1950 x 700"));
        Assert.Equal("Pr_40_50_51", Code("Medical Couch - 1850 x 600"));
        Assert.Equal("Pr_80_77_27_42", Code("Server Rack - 42U 600 x 1000"));

        // A gas combi boiler is a combination gas-fired condensing boiler - not an oil-fired one for the "oil" in "boiler".
        Assert.Equal("Pr_60_60_08_15", Code("Boiler - Gas Combi"));
        Assert.All(document.TypesOf<ComponentType>().Where(type => type.Form == ComponentForm.Boiler && !type.Name.Contains("Oil")),
            type => Assert.NotEqual("Pr_60_60_08_56", type.ClassificationCode));

        // Each code given is in the project's table, with its title.
        foreach (var type in document.ElementTypes.Where(type => type.ClassificationCode.Length > 0))
            Assert.NotNull(document.Classification.Find(type.ClassificationCode));

        // All but what no table names - people, cars, parking bays, turning circles, dimension styles and the like - is coded.
        var uncoded = document.ElementTypes.Where(type => type.ClassificationCode.Length == 0).ToList();
        Assert.True(uncoded.Count < document.ElementTypes.Count / 10, string.Join(", ", uncoded.Select(type => type.Name)));
        Assert.Contains(uncoded, type => type is ComponentType { Form: ComponentForm.Person });
    }

    [Fact]
    public void TheStarterTableIsUniclassAsPublishedNotDeeperThanItGoes()
    {
        // The Elements/functions table whole - 107 codes, two levels below its groups at most; EF_25_30 is doors and windows.
        var table = ClassificationTable.Starter();
        Assert.Equal(107, table.Entries.Count(entry => entry.Code.StartsWith("EF_")));
        Assert.Equal("Doors and windows", table.Find("EF_25_30")!.Title);
        Assert.Null(table.Find("EF_25_10_25"));
        // As published, "floor" and all.
        Assert.Equal("Roofs, floor and paving elements", table.Find("EF_30")!.Title);
        Assert.Equal("Masonry wall systems", table.Find("Ss_25_13_50")!.Title);
        Assert.Equal("Fire doorsets", table.Find("Pr_30_59_24_28")!.Title);
    }

    [Fact]
    public void TheCodesGoOutToIfcAndCobie()
    {
        var document = IfcImportTests.House();
        using var model = IfcExport.Build(document);
        var references = model.Instances.OfType<IIfcClassificationReference>().ToList();
        Assert.Contains(references, reference => reference.Identification == "Ss_25_13_50" && reference.Name == "Masonry wall systems");
        Assert.Contains(references, reference => reference.Identification.ToString()!.StartsWith("Pr_30_59_24"));

        var sheets = CobieExport.Build(document, new CobieOptions { ContactEmail = "design@example.co.uk", CreatedOn = new DateTime(2026, 12, 2) });
        var type = sheets.Single(sheet => sheet.Name == "Type");
        var category = type.Columns.ToList().FindIndex(column => column.Heading.TrimStart('*', '>', '#', ' ') == "Category");
        var doorType = document.FindType<DoorType>(document.Elements.OfType<Door>().First().TypeId)!;
        Assert.Contains(type.Rows, row => row[0]?.ToString() == doorType.Name && row[category]?.ToString() == $"{doorType.ClassificationCode}: {document.Classification.Find(doorType.ClassificationCode)!.Title}");
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void AnOlderProjectsUncodedTypesAreCodedFromTheClassificationWindowAsOneStep()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var document = BimDocument.CreateDefault();
                foreach (var each in document.ElementTypes) each.ClassificationCode = string.Empty;
                document.Classification.Entries.RemoveAll(entry => !entry.Code.StartsWith("EF_"));
                var window = new MainWindow();
                typeof(MainWindow).GetMethods(Hidden).First(m => m.Name == "LoadDocument" && m.GetParameters().Length == 3).Invoke(window, new object?[] { document, null, false });
                var history = (UndoStack)typeof(MainWindow).GetField("_history", Hidden)!.GetValue(window)!;
                var edit = typeof(MainWindow).GetMethods(Hidden).First(m => m.Name == "EditClassification" && m.GetParameters().Length == 1);
                Assert.True((bool)edit.Invoke(window, new object?[] { (Func<ClassificationWindow, bool>)(editor =>
                {
                    var box = (CheckBox)typeof(ClassificationWindow).GetField("_codeTypes", Hidden)!.GetValue(editor)!;
                    Assert.True(box.IsEnabled);
                    box.IsChecked = true;
                    return true;
                }) })!);

                var wall = document.TypesOf<WallType>().First(each => each.Name == "Exterior - Brick on Block 330mm");
                Assert.Equal("Ss_25_13_50", wall.ClassificationCode);
                Assert.Equal("Masonry wall systems", document.Classification.Find("Ss_25_13_50")!.Title);
                Assert.Contains("Types Coded", history.UndoName);
                history.Undo();
                Assert.Equal(string.Empty, wall.ClassificationCode);
                Assert.Null(document.Classification.Find("Ss_25_13_50"));
                window.Close();
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception(failure.ToString());
    }
}
