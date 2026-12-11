using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using Part = BIMDesigner.Core.Views.ComponentModel.Part;

namespace BIMDesigner.Tests;

/// <summary>
/// Sketches with sides bowed into arcs and holes through them. An arc is drawn a straight side to
/// each 1/32 of a turn, so each area below is the polygon's, worked out by hand: a half circle of
/// radius r is 16 triangles from its centre, 16 x r²/2 x sin(π/16).
/// </summary>
[Collection("Wpf")]
public class FamilySketchArcTests
{
    private static readonly double SixteenthTurn = Math.Sin(Math.PI / 16);
    private static readonly double Quarter = Math.Tan(Math.PI / 8);

    private static FamilyShape Shape(ComponentSolid solid, double width, double depth, double height) =>
        FamilyShapes.Of(new List<ComponentSolid> { solid }, new List<FamilyParameter>(), width, depth, height);

    [Fact]
    public void ASideBowedIntoAnArcIsDrawnAsOne()
    {
        var (a, b) = (new Point2D(0, 0), new Point2D(2, 0));

        // A bulge of 1 is a half circle, bowing right of the way the side runs: below it, through (1, -1).
        Assert.Equal(new Point2D(1, -1), SketchArcs.Middle(a, b, 1));
        Assert.Equal(1.0, SketchArcs.Through(a, b, new Point2D(1, -1)), 9);
        Assert.Equal(-0.5, SketchArcs.Through(a, b, new Point2D(0.3, 0.5)), 9);
        Assert.Equal((1.0, 1.0), (SketchArcs.Sagitta(a, b, 1), SketchArcs.FromSagitta(a, b, 1)));

        // A half circle is 16 sides: 15 corners along it, each 1 from its centre (1, 0), all below the side.
        var along = SketchArcs.Along(a, b, 1).ToList();
        Assert.Equal(15, along.Count);
        Assert.All(along, point => Assert.Equal(1.0, point.DistanceTo(new Point2D(1, 0)), 9));
        Assert.All(along, point => Assert.True(point.Y < 0));

        // Two corners, both sides half circles: a whole circle of 32 sides, going round anticlockwise.
        var circle = SketchArcs.Expand(new[] { new Point2D(-1, 0), new Point2D(1, 0) }, new[] { 1.0, 1.0 }, closed: true);
        Assert.Equal(32, circle.Count);
        Assert.Equal(32 * 0.5 * Math.Sin(2 * Math.PI / 32), Polygon2D.SignedArea(circle), 9);

        // Straight, or none given: the corners as they are.
        Assert.Equal(3, SketchArcs.Expand(new[] { a, b, new Point2D(1, 1) }, null, closed: true).Count);
    }

    [Fact]
    public void AnExtrusionWithAnArcHoldsWhatItsArcEncloses()
    {
        // A 1000 square plate 40 thick seen from above, its right side bowed out into a half circle of radius 500.
        var plate = new ComponentSolid
        {
            Name = "Plate", Shape = SolidShape.Extrusion, Plane = SketchPlane.Top,
            From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
            Profile = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) },
            ProfileBulges = { 0, 1, 0, 0 }
        };
        var shape = Shape(plate, 1000, 1000, 40);

        Assert.Empty(shape.Problems);
        var piece = Assert.Single(shape.Pieces);
        Assert.Equal(40 * (1000.0 * 1000 + 16 * 500.0 * 500 / 2 * SixteenthTurn), piece.Volume, 0);

        // It reaches 500 past the box's right side, where the arc runs.
        Assert.Equal(-500.0, piece.Box.From, 6);
        Assert.Equal(1000.0, piece.Box.To, 6);
        Assert.Equal(1000.0, FamilyShapes.Reach(plate, plate.Part(1000, 1000, 40)).To, 6);
    }

    [Fact]
    public void HolesGoThroughAnExtrusion()
    {
        // A 1000 square panel from the front, 40 thick: a 500 square opening in its middle and a round hole of radius 50 near its top.
        var panel = new ComponentSolid
        {
            Name = "Panel", Shape = SolidShape.Extrusion, Plane = SketchPlane.Front,
            From = -0.5, To = 0.5, Back = -0.02, Front = 0.02, Bottom = 0, Top = 1,
            Profile = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) },
            Holes =
            {
                new SketchLoop { Points = { new(0.25, 0.25), new(0.75, 0.25), new(0.75, 0.75), new(0.25, 0.75) } },
                new SketchLoop { Points = { new(0.55, 0.9), new(0.5, 0.95), new(0.45, 0.9), new(0.5, 0.85) }, Bulges = { Quarter, Quarter, Quarter, Quarter } }
            }
        };
        var shape = Shape(panel, 1000, 1000, 1000);

        Assert.Empty(shape.Problems);
        var piece = Assert.Single(shape.Pieces);

        // 1,000,000 less the 250,000 opening and the 32-sided hole's 2 x 16 x 50²/2 x sin(π/16), 40 thick.
        Assert.Equal(40 * (1000.0 * 1000 - 500.0 * 500 - 32 * 50.0 * 50 / 2 * SixteenthTurn), piece.Volume, 0);

        // Drawn on its plane from the front: through from back to front, 20 either side.
        Assert.Equal((-20.0, 20.0), (piece.Box.Back, piece.Box.Front));
    }

    [Fact]
    public void HolesThatCannotGoThroughAreSaidSoAndTheSolidIsNotDrawn()
    {
        ComponentSolid With(params SketchLoop[] holes)
        {
            var solid = new ComponentSolid
            {
                Name = "Plate", Shape = SolidShape.Extrusion, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                Profile = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }
            };
            solid.Holes.AddRange(holes);
            return solid;
        }

        static SketchLoop Square(double x, double y, double size) =>
            new() { Points = { new(x, y), new(x + size, y), new(x + size, y + size), new(x, y + size) } };

        var outside = Shape(With(Square(0.8, 0.4, 0.4)), 1000, 1000, 40);
        Assert.Empty(outside.Pieces);
        Assert.Contains("Plate: Hole 1 runs outside the outline: a hole must be inside it, clear of its edge.", outside.Problems);

        var overlapping = Shape(With(Square(0.2, 0.2, 0.4), Square(0.4, 0.4, 0.4)), 1000, 1000, 40);
        Assert.Contains("Plate: Holes 1 and 2 run into each other: each must be clear of the others.", overlapping.Problems);

        var inside = Shape(With(Square(0.2, 0.2, 0.2), Square(0.6, 0.6, 0.2)), 1000, 1000, 40);
        Assert.Empty(inside.Problems);
        Assert.Equal(40 * (1000.0 * 1000 - 2 * 200 * 200), Assert.Single(inside.Pieces).Volume, 0);
    }

    [Fact]
    public void ASweepAlongAnArcAndWithARoundSectionIsCurved()
    {
        // A 20 square rail swept along a half circle of radius 500, seen from above: its path's 16 straights each 1000 x sin(π/32) long.
        var rail = new ComponentSolid
        {
            Name = "Rail", Shape = SolidShape.Sweep, Plane = SketchPlane.Top,
            From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
            Profile = { new(-10, -10), new(10, -10), new(10, 10), new(-10, 10) },
            Path = { new(0, 0.5), new(1, 0.5) },
            PathBulges = { 1 }
        };
        var shape = Shape(rail, 1000, 1000, 100);
        Assert.Empty(shape.Problems);
        var piece = Assert.Single(shape.Pieces);

        // Mitred at each turn, a section square round its path holds its area times the path's length.
        Assert.Equal(400 * 16 * 1000 * Math.Sin(Math.PI / 32), piece.Volume, 0);

        // Bowed right of the way it runs - across, left to right - so toward the front: 500 forward of the box's middle, and the rail's
        // 10 more, mitred at the arc's middle corner, where it turns 1/32 of a turn: 10 / cos(π/32).
        Assert.Equal(500 + 10 / Math.Cos(Math.PI / 32), piece.Box.Front, 6);

        // A round section of four quarter arcs, radius 10: 32 sides, along a straight path 1000 long.
        var straight = new ComponentSolid
        {
            Name = "Bar", Shape = SolidShape.Sweep, Plane = SketchPlane.Top,
            From = -0.5, To = 0.5, Back = 0, Front = 0, Bottom = 0, Top = 1,
            Profile = { new(10, 0), new(0, 10), new(-10, 0), new(0, -10) },
            ProfileBulges = { Quarter, Quarter, Quarter, Quarter },
            Path = { new(0, 0.5), new(1, 0.5) }
        };
        var bar = Assert.Single(Shape(straight, 1000, 1000, 100).Pieces);
        Assert.Equal(1000 * 32 * 10.0 * 10 / 2 * Math.Sin(2 * Math.PI / 32), bar.Volume, 0);
    }

    [Fact]
    public void ArcsAndHolesAreSavedCopiedAndDrawnAfresh()
    {
        var document = BimDocument.CreateDefault();
        var family = new FamilyDefinition
        {
            Name = "Frame", Width = 1000, Depth = 40, Height = 1000,
            Solids =
            {
                new ComponentSolid
                {
                    Name = "Frame", Shape = SolidShape.Extrusion, Plane = SketchPlane.Front,
                    From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                    Profile = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }, ProfileBulges = { 0, 0, 0.25, 0 },
                    Holes = { new SketchLoop { Points = { new(0.2, 0.2), new(0.8, 0.2), new(0.8, 0.8), new(0.2, 0.8) }, Bulges = { 0, 0, 0.5, 0 } } }
                },
                new ComponentSolid
                {
                    Name = "Rail", Shape = SolidShape.Sweep, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 0.1,
                    Profile = { new(-5, -5), new(5, -5), new(5, 5), new(-5, 5) }, ProfileBulges = { 0, 1, 0, 1 },
                    Path = { new(0, 0.5), new(1, 0.5) }, PathBulges = { -0.3 }
                }
            }
        };
        var type = family.NewType(document);
        document.AddType(type);
        var before = FamilyShapes.Of(type).Pieces.Select(piece => piece.Volume).ToList();

        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document)).TypesOf<ComponentType>().Single(t => t.Id == type.Id);
        var (frame, rail) = (loaded.Solids[0], loaded.Solids[1]);
        Assert.Equal(new[] { 0, 0, 0.25, 0 }, frame.ProfileBulges);
        Assert.Equal(new[] { 0, 0, 0.5, 0 }, Assert.Single(frame.Holes).Bulges);
        Assert.Equal(new Point2D(0.8, 0.2), frame.Holes[0].Points[1]);
        Assert.Equal(new[] { 0, 1.0, 0, 1 }, rail.ProfileBulges);
        Assert.Equal(new[] { -0.3 }, rail.PathBulges);
        var after = FamilyShapes.Of(loaded).Pieces.Select(piece => piece.Volume).ToList();
        Assert.Equal(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++) Assert.Equal(before[i], after[i], 3);

        // A copy's are its own.
        var copy = frame.Copy();
        copy.Holes[0].Points[0] = new Point2D(0.3, 0.3);
        copy.ProfileBulges[2] = 0;
        Assert.Equal((new Point2D(0.2, 0.2), 0.25), (frame.Holes[0].Points[0], frame.ProfileBulges[2]));

        // The hole made straight: drawn afresh, holding more.
        type.Solids[0].Holes[0].Bulges[2] = 0;
        Assert.True(FamilyShapes.Of(type).Pieces[0].Volume > before[0]);
    }

    [Fact]
    public void TheSketchWindowBowsASideTakesTypedArcsAndPutsHolesThrough()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var solid = new ComponentSolid
                {
                    Name = "Plate", Shape = SolidShape.Extrusion, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                    Profile = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }
                };
                var sketch = new FamilySketchWindow(solid, solid.Part(1000, 1000, 40), 1000, 1000, 40);
                T Field<T>(string name) => (T)typeof(FamilySketchWindow).GetField(name, flags)!.GetValue(sketch)!;
                void Call(string name, object sender) => typeof(FamilySketchWindow).GetMethod(name, flags)!.Invoke(sketch, new[] { sender, new RoutedEventArgs() });
                string? Problem() => (string?)typeof(FamilySketchWindow).GetMethod("Problem", flags)!.Invoke(sketch, null);
                var board = Field<SketchBoard>("Board");

                // The right side, from (500, -500) up to (500, 500), bowed out through (800, 0): its middle 300 out of the outline.
                board.Bend(1, new Point2D(800, 0));
                Assert.Equal(0.6, board.Bulges[1], 9);
                Assert.Equal(new[] { 0.0, 0, 0 }, new[] { board.Bulges[0], board.Bulges[2], board.Bulges[3] });
                Assert.Equal("500, -500, 300", Field<TextBox>("NumbersBox").Text.Split(Environment.NewLine)[1]);

                // A hole, started as a rectangle in the middle third, made a circle: four quarter arcs of radius 166.7.
                Call("OnAddHole", sketch);
                Assert.Equal(new[] { "The outline", "Hole 1" }, Field<ComboBox>("LoopPicker").Items.Cast<string>());
                Call("OnShape", new Button { Tag = "Circle" });
                Assert.Equal(4, board.Points.Count);
                Assert.All(board.Bulges, bulge => Assert.Equal(Quarter, bulge, 9));
                Assert.Equal(1000.0 / 6, board.Points[0].X, 6);
                Assert.Null(Problem());

                // A second hole typed in over the first: refused. Typed clear of it, with its top bowed 50 into the hole: taken.
                Call("OnAddHole", sketch);
                Field<TextBox>("NumbersBox").Text = "-100, -100\n100, -100\n100, 100\n-100, 100";
                Call("OnApplyNumbers", sketch);
                Assert.Equal("Holes 1 and 2 run into each other: each must be clear of the others.", Problem());
                Field<TextBox>("NumbersBox").Text = "-400, -400\n-200, -400\n-200, -200, -50\n-400, -200";
                Call("OnApplyNumbers", sketch);
                Assert.Null(Problem());
                Assert.Equal(-0.5, board.Bulges[2], 9);

                // Finished: the box made what the outline reaches, its arc 300 past its side; the holes fractions of it.
                sketch.Finish();
                var drawn = sketch.Solid;
                Assert.Equal(-0.5, drawn.From, 9);
                Assert.Equal(0.8, drawn.To, 9);
                Assert.Equal(0.6, drawn.ProfileBulges[1], 9);
                Assert.Equal(2, drawn.Holes.Count);
                Assert.Equal(100.0 / 1300, drawn.Holes[1].Points[0].X, 9);
                Assert.Equal(0.1, drawn.Holes[1].Points[0].Y, 9);

                // Drawn: the plate less its two holes, its area by the polygon's corners.
                var shape = FamilyShapes.Of(new List<ComponentSolid> { drawn }, new List<FamilyParameter>(), 1000, 1000, 40);
                Assert.Empty(shape.Problems);
                var plan = FamilyShapes.Of(new List<ComponentSolid> { drawn }, new List<FamilyParameter>(), 1000, 1000, 40).Pieces.Single();
                var outline = SketchArcs.Expand(new[] { new Point2D(-500, -500), new Point2D(500, -500), new Point2D(500, 500), new Point2D(-500, 500) }, new[] { 0, 0.6, 0, 0 }, true);
                var circle = SketchArcs.Expand(new[] { new Point2D(1000.0 / 6, 0), new Point2D(0, 1000.0 / 6), new Point2D(-1000.0 / 6, 0), new Point2D(0, -1000.0 / 6) }, new[] { Quarter, Quarter, Quarter, Quarter }, true);
                var square = SketchArcs.Expand(new[] { new Point2D(-400, -400), new Point2D(-200, -400), new Point2D(-200, -200), new Point2D(-400, -200) }, new[] { 0, 0, -0.5, 0 }, true);
                Assert.Equal(40 * (Polygon2D.Area(outline) - Polygon2D.Area(circle) - Polygon2D.Area(square)), plan.Volume, 0);

                // Typed numbers: two, or three with an arc; anything else not.
                Assert.Equal(2, FamilySketchWindow.ParseCorners("1, 2; 3, 4, 5")!.Count);
                Assert.Equal(5.0, FamilySketchWindow.ParseCorners("1, 2; 3, 4, 5")![1].Sagitta);
                Assert.Null(FamilySketchWindow.ParseCorners("1, 2, 3, 4"));

                // A path's last corner starts no side: a bow typed on it is refused and the path kept; on its first, bowing up, taken.
                var rail = new ComponentSolid
                {
                    Name = "Rail", Shape = SolidShape.Sweep, Plane = SketchPlane.Front, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                    Profile = { new(-5, -5), new(5, -5), new(5, 5), new(-5, 5) }, Path = { new(0, 0.5), new(1, 0.5) }
                };
                var path = new FamilySketchWindow(rail, rail.Part(1000, 1000, 1000), 1000, 1000, 1000);
                var numbers = (TextBox)typeof(FamilySketchWindow).GetField("NumbersBox", flags)!.GetValue(path)!;
                var onPath = (SketchBoard)typeof(FamilySketchWindow).GetField("Board", flags)!.GetValue(path)!;
                void Apply() => typeof(FamilySketchWindow).GetMethod("OnApplyNumbers", flags)!.Invoke(path, new object[] { path, new RoutedEventArgs() });
                numbers.Text = "-60, 500\n60, 500, -60";
                Apply();
                Assert.StartsWith("A path's last corner starts no side", ((TextBlock)typeof(FamilySketchWindow).GetField("StatusText", flags)!.GetValue(path)!).Text);
                Assert.Equal(-500, onPath.Points[0].X, 6);
                numbers.Text = "-60, 500, -60\n60, 500";
                Apply();
                Assert.Equal(new[] { -60.0, 60 }, onPath.Points.Select(p => p.X));
                Assert.Equal(-1, onPath.Bulges[0], 9);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}
