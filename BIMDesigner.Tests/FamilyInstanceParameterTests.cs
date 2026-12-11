using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;

namespace BIMDesigner.Tests;

/// <summary>
/// A family's instance parameters - each component put down with its own value, a shelf at its
/// own height in each bookcase - and a family's Width, Depth and Height worked out from its
/// parameters. Every height below is added up by hand from the family's numbers.
/// </summary>
[Collection("Wpf")]
public class FamilyInstanceParameterTests
{
    /// <summary>
    /// A bookcase 800 wide, 300 deep and 1800 high: a shelf at Shelf Height, each component's own
    /// (900 to start with); a top shelf 400 over it, worked out for each; both Shelf Thickness thick,
    /// the type's 20.
    /// </summary>
    private static FamilyDefinition Bookcase() => new()
    {
        Name = "Bookcase", Width = 800, Depth = 300, Height = 1800,
        Parameters =
        {
            new FamilyParameter { Name = "Shelf Height", Kind = FamilyParameterKind.Length, Value = 900, Instance = true },
            new FamilyParameter { Name = "Shelf Thickness", Kind = FamilyParameterKind.Length, Value = 20 },
            new FamilyParameter { Name = "Top Shelf", Kind = FamilyParameterKind.Length, Formula = "Shelf Height + 400", Instance = true }
        },
        Solids =
        {
            new ComponentSolid
            {
                Name = "Shelf", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5,
                Formulas = { ["Bottom"] = "Shelf Height", ["Height"] = "Shelf Thickness" }
            },
            new ComponentSolid
            {
                Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5,
                Formulas = { ["Bottom"] = "Top Shelf", ["Height"] = "Shelf Thickness" }
            }
        }
    };

    private static ComponentType Make(BimDocument document, FamilyDefinition family)
    {
        var type = family.NewType(document);
        document.AddType(type);
        return type;
    }

    private static Component Place(BimDocument document, ComponentType type, double x = 0)
    {
        var component = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, 0) };
        document.Add(component);
        return component;
    }

    private static ParameterValue Property(BimDocument document, Element element, string name) =>
        element.GetInstanceParameters(document).Single(parameter => parameter.Name == name);

    private static ParameterValue TypeProperty(BimDocument document, ComponentType type, string name) =>
        type.AllTypeParameters(document).Single(parameter => parameter.Name == name);

    /// <summary>The highest point of what a component is drawn with in 3D, mm.</summary>
    private static double TopOf(BimDocument document, Component component) =>
        ModelMeshBuilder.BuildComponent(document, component).SelectMany(mesh => mesh.Positions).Max(position => position.Z);

    [Fact]
    public void EachComponentHasItsOwnValueOfAnInstanceParameterAndIsDrawnWithIt()
    {
        var document = BimDocument.CreateDefault();
        var bookcase = Make(document, Bookcase());
        var a = Place(document, bookcase);
        var b = Place(document, bookcase, 2000);

        // A's shelf put at 1200 in its Properties; B's stays at the 900 the family starts it at.
        var shelf = Property(document, a, "Shelf Height");
        Assert.False(shelf.IsReadOnly);
        Assert.Equal(ParameterDataType.Length, shelf.DataType);
        Assert.Equal(900.0, shelf.Value);
        var change = new ParameterChangeCommand(shelf, shelf.Value, 1200.0);
        change.Redo();

        // A's shelf 1200 to 1220, its top shelf 1600 to 1620; B's 900 to 920 and 1300 to 1320.
        var (mine, theirs) = (ComponentModel.Parts(bookcase, a), ComponentModel.Parts(bookcase, b));
        Assert.Equal((1200.0, 1220.0, 1600.0, 1620.0), (mine[0].Bottom, mine[0].Top, mine[1].Bottom, mine[1].Top));
        Assert.Equal((900.0, 920.0, 1300.0, 1320.0), (theirs[0].Bottom, theirs[0].Top, theirs[1].Bottom, theirs[1].Top));

        // The top shelf is worked out for each, shown and not typed.
        var top = Property(document, a, "Top Shelf");
        Assert.True(top.IsReadOnly);
        Assert.Equal(1600.0, top.Value);
        Assert.Equal(1300.0, Property(document, b, "Top Shelf").Value);

        // In 3D likewise: A's top shelf 300 higher than B's - 1620 and 1320 over the same level.
        Assert.Equal(300.0, TopOf(document, a) - TopOf(document, b), 6);

        // Each component's, not the type's: not in Type Properties, but in each one's schedule row.
        Assert.DoesNotContain(bookcase.AllTypeParameters(document), parameter => parameter.Name is "Shelf Height" or "Top Shelf");
        Assert.Equal(20.0, TypeProperty(document, bookcase, "Shelf Thickness").Value);
        Assert.Equal(1200.0, Schedule.ParametersOf(document, a)["Shelf Height"].Value);
        Assert.Equal(900.0, Schedule.ParametersOf(document, b)["Shelf Height"].Value);

        // A family the program draws has none of them.
        var chair = document.TypesOf<ComponentType>().First(type => type.Form != ComponentForm.Custom);
        Assert.DoesNotContain(Place(document, chair).GetInstanceParameters(document), parameter => parameter.Name == "Shelf Height");

        change.Undo();
        Assert.Equal(900.0, ComponentModel.Parts(bookcase, a)[0].Bottom);
    }

    [Fact]
    public void TheTypesValuesAreKeptForEachComponentAndOneThatWouldFollowAnInstanceOneIsSaidSo()
    {
        var parameters = new List<FamilyParameter>
        {
            new() { Name = "Shelf Height", Value = 900, Instance = true },
            new() { Name = "Rail", Formula = "Shelf Height + 10" },
            new() { Name = "Gap", Value = 400 },
            new() { Name = "Top Shelf", Formula = "Shelf Height + Gap", Instance = true },
            new() { Name = "Has Door", Kind = FamilyParameterKind.YesNo, Value = 1, Instance = true }
        };
        var own = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["shelf height"] = 1200, ["Has Door"] = 0 };

        // Its own shelf at 1200 and the top shelf 400 over it, 1600; the rail the type's, from the 900 a new one starts with: 910.
        var (values, problems) = FamilyParameters.Evaluate(parameters, 800, 300, 1800, null, own);
        Assert.Equal((1200.0, 1600.0, 910.0, 0.0), (values["Shelf Height"], values["Top Shelf"], values["Rail"], values["Has Door"]));
        Assert.Equal("Rail: it is the type's, so it cannot follow Shelf Height, which each component has its own of - it is worked out from the value a new one starts with.",
            Assert.Single(problems));

        // The type's own: 900, 1300 and 910.
        var typed = FamilyParameters.Evaluate(parameters, 800, 300, 1800).Values;
        Assert.Equal((900.0, 1300.0, 910.0, 1.0), (typed["Shelf Height"], typed["Top Shelf"], typed["Rail"], typed["Has Door"]));

        // Whole names only.
        Assert.True(FamilyParameters.Reads("[Shelf Height] * 2", "shelf height"));
        Assert.False(FamilyParameters.Reads("Top Shelf Heights + 1", "Shelf Height"));
    }

    [Fact]
    public void AFamilysSizeWorkedOutFromItsParametersFollowsThemInTypeProperties()
    {
        var document = BimDocument.CreateDefault();
        var stool = Make(document, new FamilyDefinition
        {
            Name = "Stool", Width = 400, Depth = 400, Height = 600,
            Parameters = { new FamilyParameter { Name = "Seat Height", Kind = FamilyParameterKind.Length, Value = 450 } },
            SizeFormulas = { ["Height"] = "Seat Height + 450", ["Depth"] = "Width / 2" },
            Solids = { new ComponentSolid { Name = "Body", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 } }
        });

        // Made, it is 450 + 450 = 900 high and half its 400 width deep, 200.
        Assert.Equal((400.0, 200.0, 900.0), (stool.Width, stool.Depth, stool.Height));
        Assert.True(TypeProperty(document, stool, "Height").IsReadOnly);
        Assert.True(TypeProperty(document, stool, "Depth").IsReadOnly);
        var width = TypeProperty(document, stool, "Width");
        Assert.False(width.IsReadOnly);

        // Its seat made 600 in Type Properties: 1050 high, and drawn so. Its width typed 600: 300 deep.
        var seat = TypeProperty(document, stool, "Seat Height");
        var raise = new ParameterChangeCommand(seat, seat.Value, 600.0);
        raise.Redo();
        Assert.Equal(1050.0, stool.Height);
        Assert.Equal(1050.0, ComponentModel.Parts(stool).Single().Top);
        var widen = new ParameterChangeCommand(width, width.Value, 600.0);
        widen.Redo();
        Assert.Equal((600.0, 300.0, 1050.0), (stool.Width, stool.Depth, stool.Height));

        widen.Undo();
        raise.Undo();
        Assert.Equal((400.0, 200.0, 900.0), (stool.Width, stool.Depth, stool.Height));
    }

    [Fact]
    public void ASizeFormulaThatCannotBeWorkedOutKeepsTheSizeAndSaysWhy()
    {
        var parameters = new List<FamilyParameter>
        {
            new() { Name = "Seat Height", Value = 450 },
            new() { Name = "Shelf", Value = 300, Instance = true }
        };

        // Less than nothing: 450 - 500 = -50 high is refused, the 600 kept.
        var (values, problems) = FamilyParameters.Evaluate(parameters, 400, 500, 600,
            new Dictionary<string, string> { ["Height"] = "Seat Height - 500" });
        Assert.Equal(600.0, values["Height"]);
        Assert.Equal("Height: It comes to -50, and a family's height must be more than nothing.", Assert.Single(problems));

        // Round: the depth cannot be worked out and keeps its 500 - and the width, the depth's, is 500 with it.
        (values, problems) = FamilyParameters.Evaluate(parameters, 400, 500, 600,
            new Dictionary<string, string> { ["Width"] = "Depth", ["Depth"] = "Width" });
        Assert.Equal((500.0, 500.0), (values["Width"], values["Depth"]));
        Assert.Contains(problems, problem => problem.Contains("comes back round to itself"));

        // From a component's own: the type's width cannot follow it, and is twice the 300 a new one starts with.
        (values, problems) = FamilyParameters.Evaluate(parameters, 400, 500, 600,
            new Dictionary<string, string> { ["Width"] = "Shelf * 2" }, new Dictionary<string, double> { ["Shelf"] = 700 });
        Assert.Equal((600.0, 700.0), (values["Width"], values["Shelf"]));
        Assert.Contains(problems, problem => problem.StartsWith("Width: it is the type's, so it cannot follow Shelf"));
        Assert.Equal((600.0, 500.0, 600.0), FamilyParameters.Size(parameters, 400, 500, 600, new Dictionary<string, string> { ["Width"] = "Shelf * 2" }));
    }

    [Fact]
    public void OwnValuesSizeFormulasAndTheInstanceTickAreSavedCopiedAndFollowARename()
    {
        var document = BimDocument.CreateDefault();
        var family = Bookcase();
        family.SizeFormulas["Height"] = "Shelf Thickness * 90";
        var bookcase = Make(document, family);
        var a = Place(document, bookcase);
        a.FamilyValues["Shelf Height"] = 1200;

        // Saved and opened again: the tick, the formula, and A's own 1200 - and A drawn with it.
        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var type = loaded.TypesOf<ComponentType>().Single(t => t.Id == bookcase.Id);
        Assert.Equal((true, false, true), (type.Parameters[0].Instance, type.Parameters[1].Instance, type.Parameters[2].Instance));
        Assert.Equal(("Shelf Thickness * 90", 1800.0), (type.SizeFormulas["height"], type.Height));
        var opened = loaded.Find<Component>(a.Id)!;
        Assert.Equal(1200.0, opened.FamilyValues["shelf height"]);
        Assert.Equal(1200.0, ComponentModel.Parts(type, opened)[0].Bottom);

        // A copy has its own values: changed, A's are not.
        var copy = (Component)ElementCopy.Duplicate(document, new[] { a }).Single();
        Assert.Equal(1200.0, copy.FamilyValues["Shelf Height"]);
        copy.FamilyValues["Shelf Height"] = 500;
        Assert.Equal(1200.0, a.FamilyValues["Shelf Height"]);

        // Its type duplicated: the tick and the formula go with it.
        var tall = bookcase.Duplicate("Tall Bookcase");
        Assert.True(tall.Parameters[0].Instance);
        Assert.Equal("Shelf Thickness * 90", tall.SizeFormulas["Height"]);

        // Renamed in the family editor: A keeps its 1200 under the new name, and its top shelf 1600; undone, under the old.
        var edited = FamilyDefinition.Of(bookcase);
        edited.Parameters[0].Name = "Shelf Level";
        edited.Parameters[2].Formula = "Shelf Level + 400";
        edited.Solids[0].Formulas["Bottom"] = "Shelf Level";
        edited.Renamed.Add(("Shelf Height", "Shelf Level"));
        var edit = new EditFamilyCommand(document, bookcase, edited);
        edit.Redo();
        Assert.Equal(1200.0, a.FamilyValues["Shelf Level"]);
        Assert.False(a.FamilyValues.ContainsKey("Shelf Height"));
        Assert.Equal(1600.0, Property(document, a, "Top Shelf").Value);
        edit.Undo();
        Assert.Equal(1200.0, a.FamilyValues["Shelf Height"]);
        Assert.Equal(1200.0, Property(document, a, "Shelf Height").Value);
    }

    [Fact]
    public void TheEditorTicksAParameterInstanceAndWorksTheSizeOutFromAFormula()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var document = BimDocument.CreateDefault();
                var editor = new FamilyEditorWindow(document, null);
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                T Field<T>(string name) => (T)typeof(FamilyEditorWindow).GetField(name, flags)!.GetValue(editor)!;
                void Call(string name, object sender) => typeof(FamilyEditorWindow).GetMethod(name, flags)!.Invoke(editor, new[] { sender, new RoutedEventArgs() });
                IReadOnlyList<string> Problems() => (IReadOnlyList<string>)typeof(FamilyEditorWindow).GetMethod("Problems", flags)!.Invoke(editor, null)!;
                var family = editor.Family;
                Field<TextBox>("NameBox").Text = "Stool";

                // A seat height of 450, and the height worked out from it: 450 + 450 = 900, the box then shown and not typed.
                Call("OnAddParameter", editor);
                Field<TextBox>("ParameterNameBox").Text = "Seat Height";
                Field<TextBox>("ParameterValueBox").Text = "450";
                Call("OnParameterCommitted", editor);
                var height = Field<TextBox>("HeightFormulaBox");
                height.Text = "Seat Height + 450";
                Call("OnSizeFormulaCommitted", height);
                Assert.Equal(900.0, family.Height);
                Assert.True(Field<TextBox>("HeightBox").IsReadOnly);
                Assert.False(Field<TextBox>("WidthBox").IsReadOnly);

                // The seat made 600: 1050 high.
                Field<TextBox>("ParameterValueBox").Text = "600";
                Call("OnParameterCommitted", editor);
                Assert.Equal(1050.0, family.Height);

                // Renamed, the height's formula follows it, and the rename is kept for the components' own values.
                Field<TextBox>("ParameterNameBox").Text = "Seat Level";
                Call("OnParameterCommitted", editor);
                Assert.Equal("Seat Level + 450", family.SizeFormulas["Height"]);
                Assert.Contains(("Seat Height", "Seat Level"), family.Renamed);

                // A shelf ticked as each component's own: listed so - and a width worked out from it is a problem.
                Call("OnAddParameter", editor);
                Field<TextBox>("ParameterNameBox").Text = "Shelf";
                Field<TextBox>("ParameterValueBox").Text = "300";
                Call("OnParameterCommitted", editor);
                Field<CheckBox>("ParameterInstanceBox").IsChecked = true;
                Call("OnParameterInstanceChanged", editor);
                Assert.True(family.Parameters[1].Instance);
                Assert.Contains("each component's own", (string)Field<ListBox>("ParameterList").Items[1]);
                var width = Field<TextBox>("WidthFormulaBox");
                width.Text = "Shelf * 2";
                Call("OnSizeFormulaCommitted", width);
                Assert.Contains(Problems(), problem => problem.StartsWith("Width: it is the type's, so it cannot follow Shelf"));

                // The width's formula taken away: typed again, and kept at what it came to.
                width.Text = string.Empty;
                Call("OnSizeFormulaCommitted", width);
                Assert.False(family.SizeFormulas.ContainsKey("Width"));
                Assert.False(Field<TextBox>("WidthBox").IsReadOnly);
                Assert.Equal(600.0, family.Width);

                // A height formula naming what is not there.
                height.Text = "Arm Height + 100";
                Call("OnSizeFormulaCommitted", height);
                Assert.Contains(Problems(), problem => problem.Contains("'Arm Height' is not a parameter of this family"));
                Assert.Equal(1050.0, family.Height);

                // The name typed at the start is still there, every box shown afresh since.
                Assert.Equal(("Stool", "Stool"), (family.Name, Field<TextBox>("NameBox").Text));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}
