using System.IO;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using BIMDesigner.UI.Export;

namespace BIMDesigner.Tests;

/// <summary>
/// Line styles of the project's own: a pen weight, a colour and dashes on the paper, for detail
/// lines and the edges of filled regions - added, changed and deleted each as one step, kept with
/// the project, and drawn so in a DWG, each pattern a linetype of its name.
/// </summary>
[Collection("Wpf")]
public class LineStylesTests
{
    private static CustomLineStyle Style(string name, double weight, ColourRgb? colour, params double[] dashes)
    {
        var style = new CustomLineStyle { Name = name, Weight = weight, Colour = colour };
        style.Dashes.AddRange(dashes);
        return style;
    }

    private static ParameterValue? Parameter(Core.Elements.Element element, BimDocument document, string name) =>
        element.GetInstanceParameters(document).FirstOrDefault(parameter => parameter.Definition.Name == name);

    [Fact]
    public void DashesAreTypedAsADashThenAGapInTurnOnThePaper()
    {
        Assert.Equal(new[] { 6.0, 1, 1, 1 }, LineStyles.ParseDashes("6, 1, 1, 1", out var problem));
        Assert.Null(problem);
        Assert.Equal(new[] { 0.25, 1.0 }, LineStyles.ParseDashes(" 0.25 1 ", out _));
        Assert.Empty(LineStyles.ParseDashes("", out problem)!);
        Assert.Null(problem);

        // A dash without its gap, a dash too short to draw, a word, too many.
        Assert.Null(LineStyles.ParseDashes("6, 1, 1", out problem));
        Assert.Contains("even", problem);
        Assert.Null(LineStyles.ParseDashes("0.05, 1", out problem));
        Assert.Contains("0.05", problem);
        Assert.Null(LineStyles.ParseDashes("6, long", out problem));
        Assert.Contains("long", problem);
        Assert.Null(LineStyles.ParseDashes(string.Join(", ", Enumerable.Repeat("1", 14)), out problem));
        Assert.Contains("12", problem);

        Assert.Equal("6, 1, 0.25, 1", LineStyles.Format(new[] { 6.0, 1, 0.25, 1 }));
        Assert.True(LineStyles.AreDashes(new[] { 6.0, 1 }));
        Assert.False(LineStyles.AreDashes(new[] { 6.0, 1, 1 }));

        // The program's six as they always were: 0.13, 0.25 and 0.5 mm; hidden 2 on 1 off, centre 6-1-1-1, overhead 6-2.
        Assert.Equal((0.13, 0.25, 0.5), (LineStyles.Weight(DetailLineStyle.Thin), LineStyles.Weight(DetailLineStyle.Medium), LineStyles.Weight(DetailLineStyle.Wide)));
        Assert.Equal(new[] { 6.0, 1, 1, 1 }, LineStyles.Dashes(DetailLineStyle.Centre));
        Assert.Empty(LineStyles.Dashes(DetailLineStyle.Wide));
        // The pen sizes: each about 1.4 times the last.
        Assert.All(LineStyles.Weights.Zip(LineStyles.Weights.Skip(1)), pair => Assert.InRange(pair.Second / pair.First, 1.35, 1.45));
    }

    [Fact]
    public void AStyleOfTheProjectsOwnIsAddedChangedAndDeletedEachAsOneStepAndItsLinesFollow()
    {
        var document = BimDocument.CreateDefault();
        var history = new UndoStack();
        var red = new ColourRgb(0xC0, 0, 0);
        var cut = Style("Cut Edge", 0.7, red);
        history.Execute(LineStyles.Add(document, cut));
        var thin = Style("thin", 0.18, null, 3, 1.5);
        history.Execute(LineStyles.Add(document, thin));

        // A name the program's styles have is numbered on, whatever its case.
        Assert.Equal("thin 2", thin.Name);
        Assert.Equal(Detailing.LineStyles.Concat(new[] { "Cut Edge", "thin 2" }), LineStyles.Names(document));

        var level = document.Levels[0].Id;
        var line = new DetailLine { LevelId = level, Start = new Point2D(0, 0), End = new Point2D(3000, 0), Style = DetailLineStyle.Thin };
        var region = new FilledRegion { LevelId = level, Pattern = FillPattern.Diagonal };
        region.SetBoundary(new[] { new Point2D(0, 0), new Point2D(2000, 0), new Point2D(2000, 1000), new Point2D(0, 1000) });
        document.Add(line);
        document.Add(region);

        // Picked in Properties by name: the project's keeps the program's style under it; the program's clears it.
        var style = Parameter(line, document, "Line Style")!;
        Assert.Contains("Cut Edge", style.AllowedValues!);
        style.TrySet("Cut Edge");
        Assert.Equal((DetailLineStyle.Thin, (Guid?)cut.Id), (line.Style, line.CustomStyleId));
        Assert.Equal("Cut Edge", Parameter(line, document, "Line Style")!.Value);
        Assert.Equal((0.7, (ColourRgb?)red, 0), (LineStyles.Look(document, line.Style, line.CustomStyleId).Weight, LineStyles.Look(document, line.Style, line.CustomStyleId).Colour, LineStyles.Look(document, line.Style, line.CustomStyleId).Dashes.Count));
        Parameter(line, document, "Line Style")!.TrySet("Hidden (dashed)");
        Assert.Equal((DetailLineStyle.Hidden, (Guid?)null), (line.Style, line.CustomStyleId));
        Parameter(line, document, "Line Style")!.TrySet("Cut Edge");

        // A region's edge in a style, asked only while it has an edge.
        Parameter(region, document, "Outline Style")!.TrySet("thin 2");
        Assert.Equal(thin.Id, region.OutlineCustomStyleId);
        region.Outlined = false;
        Assert.Null(Parameter(region, document, "Outline Style"));
        region.Outlined = true;

        // Changed, as one step: every line drawn in it is drawn so; undone, as it was.
        history.Execute(LineStyles.Change(document, cut, "Centre Red", 0.35, red, new[] { 6.0, 1, 1, 1 }));
        var look = LineStyles.Look(document, line.Style, line.CustomStyleId);
        Assert.Equal(("Centre Red", 0.35, "6, 1, 1, 1"), (cut.Name, look.Weight, LineStyles.Format(look.Dashes)));
        history.Undo();
        Assert.Equal(("Cut Edge", 0.7, 0), (cut.Name, cut.Weight, cut.Dashes.Count));
        // Renamed to a name taken, it is numbered on.
        history.Execute(LineStyles.Change(document, cut, "Wide", 0.7, red, Array.Empty<double>()));
        Assert.Equal("Wide 2", cut.Name);
        history.Undo();

        // The program's nearest: a solid 0.7 is wide, 0.18 thin, 0.35 medium, a dashed one hidden.
        Assert.Equal(DetailLineStyle.Wide, LineStyles.Nearest(cut));
        Assert.Equal(DetailLineStyle.Thin, LineStyles.Nearest(Style("a", 0.18, null)));
        Assert.Equal(DetailLineStyle.Medium, LineStyles.Nearest(Style("b", 0.35, null)));
        Assert.Equal(DetailLineStyle.Hidden, LineStyles.Nearest(thin));
        Assert.Equal(1, LineStyles.Uses(document, cut));

        // Deleted, as one step: its lines go to the program's nearest; undone, back in it.
        history.Execute(LineStyles.Remove(document, cut));
        history.Execute(LineStyles.Remove(document, thin));
        Assert.Empty(document.LineStyles);
        Assert.Equal((DetailLineStyle.Wide, (Guid?)null), (line.Style, line.CustomStyleId));
        Assert.Equal((DetailLineStyle.Hidden, (Guid?)null), (region.OutlineStyle, region.OutlineCustomStyleId));
        history.Undo();
        history.Undo();
        Assert.Equal(new[] { cut, thin }, document.LineStyles);
        // Back in its own style, over the program's it was last given - hidden, picked in between.
        Assert.Equal((DetailLineStyle.Hidden, (Guid?)cut.Id), (line.Style, line.CustomStyleId));
        Assert.Equal((DetailLineStyle.Medium, (Guid?)thin.Id), (region.OutlineStyle, region.OutlineCustomStyleId));

        // Copied, a line keeps its style.
        var copy = (DetailLine)ElementCopy.Clone(line)!;
        Assert.Equal(cut.Id, copy.CustomStyleId);
        var regionCopy = (FilledRegion)ElementCopy.Clone(region)!;
        Assert.Equal(thin.Id, regionCopy.OutlineCustomStyleId);
    }

    [Fact]
    public void LineStylesAndWhatIsDrawnInThemAreKeptWithTheProjectAndWhatCannotBeDrawnIsLeftOut()
    {
        var document = BimDocument.CreateDefault();
        var cut = Style("Cut Edge", 0.7, new ColourRgb(0xC0, 0, 0), 6, 1, 1, 1);
        document.LineStyles.Add(cut);
        document.LineStyles.Add(Style("Plain", 0.35, null));
        var level = document.Levels[0].Id;
        var line = new DetailLine { LevelId = level, Start = new Point2D(0, 0), End = new Point2D(3000, 0), Style = DetailLineStyle.Wide, CustomStyleId = cut.Id };
        var plain = new DetailLine { LevelId = level, Start = new Point2D(0, 500), End = new Point2D(3000, 500), Style = DetailLineStyle.Centre };
        var region = new FilledRegion { LevelId = level, OutlineStyle = DetailLineStyle.Thin, OutlineCustomStyleId = cut.Id };
        region.SetBoundary(new[] { new Point2D(0, 0), new Point2D(2000, 0), new Point2D(2000, 1000), new Point2D(0, 1000) });
        var before = new FilledRegion { LevelId = level };
        before.SetBoundary(new[] { new Point2D(0, 2000), new Point2D(2000, 2000), new Point2D(2000, 3000), new Point2D(0, 3000) });
        foreach (var each in new Core.Elements.Element[] { line, plain, region, before }) document.Add(each);

        var json = ProjectFile.ToJson(document);
        var reopened = ProjectFile.FromJson(json);
        var kept = reopened.LineStyles.Single(style => style.Id == cut.Id);
        Assert.Equal(("Cut Edge", 0.7, (ColourRgb?)new ColourRgb(0xC0, 0, 0), "6, 1, 1, 1"), (kept.Name, kept.Weight, kept.Colour, LineStyles.Format(kept.Dashes)));
        Assert.Null(reopened.LineStyles.Single(style => style.Name == "Plain").Colour);
        Assert.Equal((DetailLineStyle.Wide, (Guid?)cut.Id), (reopened.Find<DetailLine>(line.Id)!.Style, reopened.Find<DetailLine>(line.Id)!.CustomStyleId));
        Assert.Equal((DetailLineStyle.Centre, (Guid?)null), (reopened.Find<DetailLine>(plain.Id)!.Style, reopened.Find<DetailLine>(plain.Id)!.CustomStyleId));
        Assert.Equal((DetailLineStyle.Thin, (Guid?)cut.Id), (reopened.Find<FilledRegion>(region.Id)!.OutlineStyle, reopened.Find<FilledRegion>(region.Id)!.OutlineCustomStyleId));
        // A region from before edges had styles: medium, as it was drawn.
        Assert.Equal((DetailLineStyle.Medium, (Guid?)null), (reopened.Find<FilledRegion>(before.Id)!.OutlineStyle, reopened.Find<FilledRegion>(before.Id)!.OutlineCustomStyleId));

        // A file spoilt: a weight no pen has, dashes with no gap to the last, a line in a style not there.
        var root = JsonNode.Parse(json)!.AsObject();
        var saved = root["lineStyles"]!.AsArray().First(node => (string?)node!["name"] == "Cut Edge")!;
        saved["weight"] = 99;
        saved["dashes"] = new JsonArray(6, 1, 1);
        saved["colour"] = "not a colour";
        root["detailLines"]!.AsArray().First(node => (Guid?)node!["id"] == plain.Id)!["customStyle"] = Guid.NewGuid();
        var spoilt = ProjectFile.FromJson(root.ToJsonString());
        var mended = spoilt.LineStyles.Single(style => style.Id == cut.Id);
        Assert.Equal((0.25, (ColourRgb?)null, 0), (mended.Weight, mended.Colour, mended.Dashes.Count));
        Assert.Null(spoilt.Find<DetailLine>(plain.Id)!.CustomStyleId);
        Assert.Equal(cut.Id, spoilt.Find<DetailLine>(line.Id)!.CustomStyleId);
    }

    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                action();
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }

    [Theory]
    [InlineData(".dwg")]
    [InlineData(".dxf")]
    public void ADwgDrawsEachLineAtItsStylesWeightAndColourInALinetypeOfItsPatternOnThePaper(string extension)
    {
        OnUiThread(() =>
        {
            var document = BimDocument.CreateDefault();
            var level = document.Levels[0];
            var red = Style("Cut Edge Red", 0.7, new ColourRgb(0xC0, 0, 0), 6, 1, 1, 1);
            document.LineStyles.Add(red);
            var scale = document.ViewSettings.ScaleOf(Core.Sheets.ViewReference.FloorPlan(level.Id));
            document.Add(new DetailLine { LevelId = level.Id, Start = new Point2D(0, 0), End = new Point2D(8000, 0), CustomStyleId = red.Id });
            document.Add(new DetailLine { LevelId = level.Id, Start = new Point2D(0, 2000), End = new Point2D(8000, 2000), Style = DetailLineStyle.Centre });
            document.Add(new DetailLine { LevelId = level.Id, Start = new Point2D(0, 4000), End = new Point2D(8000, 4000), Style = DetailLineStyle.Hidden });
            document.Add(new DetailLine { LevelId = level.Id, Start = new Point2D(0, 6000), End = new Point2D(8000, 6000), Style = DetailLineStyle.Wide });

            var path = Path.Combine(Path.GetTempPath(), $"styles-{Guid.NewGuid():N}{extension}");
            CadDocument drawing;
            try
            {
                CadExport.Save(CadExport.Plan(document, level), path);
                drawing = extension == ".dxf" ? DxfReader.Read(path) : DwgReader.Read(path);
            }
            finally { File.Delete(path); }

            LwPolyline At(double y) => drawing.Entities.OfType<LwPolyline>().Single(polyline => polyline.Layer.Name == "A-DETL"
                && polyline.Vertices.All(vertex => Math.Abs(vertex.Location.Y - y) < 1) && polyline.Vertices.Max(vertex => vertex.Location.X) > 7000);

            // The style of the project's own: 0.70 mm, red, in a linetype of its name - 6, 1, 1, 1 on the paper, drawn at the plan's scale.
            var cut = At(0);
            Assert.Equal(LineWeightType.W70, cut.LineWeight);
            var colour = cut.Color.IsByLayer ? cut.Layer.Color : cut.Color;
            Assert.Equal((0xC0, 0, 0), (colour.R, colour.G, colour.B));
            Assert.Equal("CUT_EDGE_RED", cut.LineType.Name);
            Assert.Equal(new[] { 6.0, -1, 1, -1 }, cut.LineType.Segments.Select(segment => Math.Round(segment.Length, 2)));
            Assert.Equal(scale, cut.LineTypeScale, 6);

            // The program's: a centre line chained as CAD's CENTER, a hidden one HIDDEN, a wide one whole.
            var centre = At(2000);
            Assert.Equal("CENTER", centre.LineType.Name);
            Assert.Equal(new[] { 6.0, -1, 1, -1 }, centre.LineType.Segments.Select(segment => Math.Round(segment.Length, 2)));
            Assert.Equal(LineWeightType.W25, centre.LineWeight);
            var hidden = At(4000);
            Assert.Equal("HIDDEN", hidden.LineType.Name);
            Assert.Equal(new[] { 2.0, -1 }, hidden.LineType.Segments.Select(segment => Math.Round(segment.Length, 2)));
            var wide = At(6000);
            Assert.Equal(LineWeightType.W50, wide.LineWeight);
            Assert.DoesNotContain(drawing.LineTypes, type => type.Name.StartsWith("CENTER", StringComparison.Ordinal) && type.Name != "CENTER");
        });
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden)!.GetValue(owner)!;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetProperty(name, Hidden)!.GetValue(owner)!;

    private static object? Call(object owner, string name, params object?[] arguments) =>
        owner.GetType().GetMethods(Hidden).First(method => method.Name == name && method.GetParameters().Length == arguments.Length).Invoke(owner, arguments);

    [Fact]
    public void TheWindowMakesChangesAndDeletesAStyleAndTheDetailLineToolDrawsInIt()
    {
        OnUiThread(() =>
        {
            var main = new MainWindow();
            {
                Call(main, "LoadDocument", BimDocument.CreateDefault(), null, false);
                var (document, history, plan) = (Get<BimDocument>(main, "Document"), Get<UndoStack>(main, "History"), Field<PlanView>(main, "Plan"));
                var window = (System.Windows.Window)Call(main, "OpenLineStyles")!;
                void Form(string name, string weight, string colour, string dashes) => Call(window, "Form", name, weight, colour, dashes);

                // Nothing that is not a style: a weight no pen has, a dash with no gap, a colour not a colour.
                Form("Cut", "9", "", "");
                Assert.Null(Call(window, "AddStyle"));
                Form("Cut", "0.5", "", "6, 1, 1");
                Assert.Null(Call(window, "AddStyle"));
                Form("Cut", "0.5", "red", "");
                Assert.Null(Call(window, "AddStyle"));
                Assert.Empty(document.LineStyles);

                Form("Cut", "0.5", "#C00000", "");
                var cut = (CustomLineStyle)Call(window, "AddStyle")!;
                Assert.Equal(("Cut", 0.5, (ColourRgb?)new ColourRgb(0xC0, 0, 0)), (cut.Name, cut.Weight, cut.Colour));

                // The Detail Line tool offers it on the option bar and draws in it.
                plan.ActiveLevelId = document.Levels[0].Id;
                Field<System.Windows.Controls.RadioButton>(main, "DetailLineTool").IsChecked = true;
                var picker = Field<System.Windows.Controls.ComboBox>(main, "DetailStylePicker");
                Assert.Contains("Cut", picker.Items.Cast<string>());
                picker.SelectedItem = "Cut";
                Assert.Equal(cut.Id, plan.ActiveCustomLineStyleId);
                Assert.True(plan.ClickDetailLine(new Point2D(0, 0)));
                Assert.True(plan.ClickDetailLine(new Point2D(4000, 0)));
                var line = document.All<DetailLine>().Single();
                Assert.Equal(cut.Id, line.CustomStyleId);

                // Changed through the window, as one step: undone, as it was.
                Call(window, "Pick", cut);
                Form("Cut Chain", "0.35", "#C00000", "6, 1, 1, 1");
                Assert.True((bool)Call(window, "ChangePicked")!);
                Assert.Equal(("Cut Chain", 0.35, 4), (cut.Name, cut.Weight, cut.Dashes.Count));
                history.Undo();
                Assert.Equal(("Cut", 0.5, 0), (cut.Name, cut.Weight, cut.Dashes.Count));
                history.Redo();

                // Deleted: the line goes to the program's hidden, the tool back to the program's style it drew in.
                Call(window, "Pick", cut);
                Assert.True((bool)Call(window, "DeletePicked")!);
                Assert.Empty(document.LineStyles);
                Assert.Equal((DetailLineStyle.Hidden, (Guid?)null), (line.Style, line.CustomStyleId));
                Assert.Null(plan.ActiveCustomLineStyleId);
                Assert.DoesNotContain("Cut Chain", picker.Items.Cast<string>());
                window.Close();
            }
        });
    }
}
