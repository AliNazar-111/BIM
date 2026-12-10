using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using Xbim.Ifc4.Interfaces;
using PartFinish = BIMDesigner.Core.Views.ComponentModel.PartFinish;

namespace BIMDesigner.Tests;

/// <summary>
/// Families of your own with parameters that drive their solids by formulas, solids drawn from
/// sketches - an outline drawn out, a section swept along a path - and voids cut out of the
/// solids they run into. Each volume below is worked out by hand from the shapes' sizes.
/// </summary>
[Collection("Wpf")]
public class FamilySketchTests
{
    private static readonly ComponentModel.Frame Square = new(new Point2D(0, 0), Vector2D.UnitX, 0);

    private static Component Place(BimDocument document, ComponentType type, double x = 0, double rotation = 0, bool flip = false)
    {
        var component = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, 0), Rotation = rotation, FlipHand = flip };
        document.Add(component);
        return component;
    }

    private static ComponentType Make(BimDocument document, FamilyDefinition family)
    {
        var type = family.NewType(document);
        document.AddType(type);
        return type;
    }

    /// <summary>What meshes hold, by the divergence theorem: positive only if every face faces out.</summary>
    private static double Volume(IEnumerable<Mesh3D> meshes)
    {
        var volume = 0.0;
        foreach (var mesh in meshes)
            for (var t = 0; t + 2 < mesh.Indices.Count; t += 3)
            {
                var (a, b, c) = (mesh.Positions[mesh.Indices[t]], mesh.Positions[mesh.Indices[t + 1]], mesh.Positions[mesh.Indices[t + 2]]);
                volume += a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X);
            }

        return volume / 6;
    }

    /// <summary>Whether a mesh of shared corners is closed: every side of every triangle shared by exactly one other, running the other way.</summary>
    private static bool Closed(IReadOnlyList<int> triangles)
    {
        var sides = new Dictionary<(int, int), int>();
        for (var t = 0; t + 2 < triangles.Count; t += 3)
            for (var k = 0; k < 3; k++)
            {
                var side = (triangles[t + k], triangles[t + (k + 1) % 3]);
                sides[side] = sides.GetValueOrDefault(side) + 1;
            }

        return sides.All(entry => entry.Value == 1 && sides.GetValueOrDefault((entry.Key.Item2, entry.Key.Item1)) == 1);
    }

    /// <summary>The area of the regular polygon of 32 sides the 3D view rounds a circle of this radius to.</summary>
    private static double Round32(double radius) => 0.5 * 32 * radius * radius * Math.Sin(2 * Math.PI / 32);

    // ---- voids ------------------------------------------------------------------

    [Fact]
    public void AVoidCutsASquareHoleThroughATopAndLeavesItClosed()
    {
        // A top 1000 x 1000 x 40, a void 200 x 200 standing through it and past it both ways.
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new() { Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
            new() { Name = "Hole", IsVoid = true, From = -0.1, To = 0.1, Back = -0.1, Front = 0.1, Bottom = -0.5, Top = 1.5 }
        }, new List<FamilyParameter>(), 1000, 1000, 40);

        Assert.Empty(shape.Parts);
        Assert.Empty(shape.Problems);
        var top = Assert.Single(shape.Pieces);
        Assert.Equal(1000.0 * 1000 * 40 - 200.0 * 200 * 40, top.Volume, 1);
        Assert.True(Closed(top.Triangles), "The top is left open where it was cut");

        // From above: the top's four sides and the hole's four, nothing else.
        Assert.Equal(8, top.Plan.Count);
        Assert.Equal(4 * 1000 + 4 * 200, top.Plan.Sum(line => line.From.DistanceTo(line.To)), 3);
    }

    [Fact]
    public void AVoidFlushWithBothFacesAndARoundOneCutJustWhatTheyHold()
    {
        // The square hole exactly the top's thickness; a round one, 32-sided as the 3D view draws it, through a corner.
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new() { Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
            new() { Name = "Square", IsVoid = true, From = -0.1, To = 0.1, Back = -0.1, Front = 0.1, Bottom = 0, Top = 1 },
            new() { Name = "Round", Shape = SolidShape.Cylinder, IsVoid = true, From = 0.25, To = 0.35, Back = 0.25, Front = 0.35, Bottom = -1, Top = 2 }
        }, new List<FamilyParameter>(), 1000, 1000, 40);

        var top = Assert.Single(shape.Pieces);
        Assert.Equal(40 * (1000.0 * 1000 - 200 * 200 - Round32(50)), top.Volume, 0);
        Assert.True(Closed(top.Triangles));
    }

    [Fact]
    public void AVoidCutsANotchOutOfOneLegAndLeavesTheOthersAsTheyWere()
    {
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new() { Name = "Leg 1", From = -0.5, To = -0.4, Back = -0.5, Front = -0.4, Bottom = 0, Top = 1 },
            new() { Name = "Leg 2", From = 0.4, To = 0.5, Back = 0.4, Front = 0.5, Bottom = 0, Top = 1 },
            // Half the first leg's width taken out of its top 100.
            new() { Name = "Notch", IsVoid = true, From = -0.6, To = -0.45, Back = -0.6, Front = -0.3, Bottom = 0.9, Top = 1.1 }
        }, new List<FamilyParameter>(), 1000, 1000, 1000);

        var part = Assert.Single(shape.Parts);
        Assert.Equal(400, part.From);
        var notched = Assert.Single(shape.Pieces);
        Assert.Equal(0, notched.Solid);
        Assert.Equal(100.0 * 100 * 1000 - 50.0 * 100 * 100, notched.Volume, 1);
    }

    [Fact]
    public void AVoidTakingAllOfASolidLeavesNothingAndOneMissingItLeavesItWhole()
    {
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new() { Name = "Block", From = -0.1, To = 0.1, Back = -0.1, Front = 0.1, Bottom = 0, Top = 0.2 },
            new() { Name = "Everything", IsVoid = true, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 }
        }, new List<FamilyParameter>(), 1000, 1000, 1000);
        Assert.Empty(shape.Parts);
        Assert.Empty(shape.Pieces);

        var apart = FamilyShapes.Of(new List<ComponentSolid>
        {
            new() { Name = "Block", From = -0.5, To = -0.3, Back = -0.1, Front = 0.1, Bottom = 0, Top = 0.2 },
            new() { Name = "Beside", IsVoid = true, From = 0.3, To = 0.5, Back = -0.1, Front = 0.1, Bottom = 0, Top = 0.2 }
        }, new List<FamilyParameter>(), 1000, 1000, 1000);
        Assert.Single(apart.Parts);
        Assert.Empty(apart.Pieces);
    }

    [Fact]
    public void ACutFamilyIsBuiltIn3DWithItsHoleFacingOutPlacedTurnedAndMirrored()
    {
        var document = BimDocument.CreateDefault();
        var type = Make(document, new FamilyDefinition
        {
            Name = "Holed Top", Width = 1000, Depth = 600, Height = 40,
            Solids =
            {
                new ComponentSolid { Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
                new ComponentSolid { Name = "Hole", IsVoid = true, From = 0.1, To = 0.3, Back = -0.2, Front = 0.2, Bottom = -1, Top = 2 }
            }
        });

        // 1000 x 600 x 40 less 200 x 240 x 40, the hole off to the right of its middle.
        const double expected = 1000.0 * 600 * 40 - 200.0 * 240 * 40;
        foreach (var flip in new[] { false, true })
        {
            var component = Place(document, type, 3000, rotation: 30, flip: flip);
            var built = ModelMeshBuilder.BuildComponent(document, component);
            Assert.Equal(expected, Volume(built), 0);
            Assert.Contains(built, mesh => mesh.Edges.Count > 0);
        }

        // In plan: its outline and the hole's, on the right of the middle - on the left when mirrored.
        var lines = ComponentModel.PlanOutlines(type, Square);
        Assert.Equal(8, lines.Count(line => line.Count == 2));
        Assert.Equal(2 * (1000 + 600 + 200 + 240), lines.Where(line => line.Count == 2).Sum(line => line[0].DistanceTo(line[1])), 3);
        Assert.Contains(lines, line => line.Count == 2 && line.All(point => Math.Abs(point.X - 100) < 1e-6));
        var mirrored = ComponentModel.PlanOutlines(type, Square with { Mirrored = true });
        Assert.Contains(mirrored, line => line.Count == 2 && line.All(point => Math.Abs(point.X + 100) < 1e-6));
    }

    // ---- sketches ----------------------------------------------------------------

    [Fact]
    public void AnOutlineDrawnFromAboveIsDrawnUpThroughItsBox()
    {
        // An L in a 400 x 400 box, 300 high: the full square less the 0.6 x 0.6 corner it leaves out.
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new()
            {
                Name = "Bracket", Shape = SolidShape.Extrusion, Plane = SketchPlane.Top,
                From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                Profile = { new(0, 0), new(1, 0), new(1, 0.4), new(0.4, 0.4), new(0.4, 1), new(0, 1) }
            }
        }, new List<FamilyParameter>(), 400, 400, 300);

        var bracket = Assert.Single(shape.Pieces);
        Assert.Equal(400.0 * 400 * (1 - 0.36) * 300, bracket.Volume, 1);
        Assert.True(Closed(bracket.Triangles));

        // Seen from above with the front at the bottom: one arm along the front, one up the left side, the corner left out at the back right.
        Assert.Equal((-200.0, 200.0, -200.0, 200.0, 0.0, 300.0), (bracket.Box.From, bracket.Box.To, bracket.Box.Back, bracket.Box.Front, bracket.Box.Bottom, bracket.Box.Top));
        Assert.Contains(bracket.Plan, line => Math.Abs(line.From.Y - 40) < 1e-6 && Math.Abs(line.To.Y - 40) < 1e-6);
        Assert.Equal(6, bracket.Plan.Count);
    }

    [Fact]
    public void AnOutlineDrawnFromTheFrontOrTheSideIsDrawnThroughTheOtherWay()
    {
        // A right triangle, its right angle at the bottom left as it is seen: half its box's face, the box's third way through.
        var triangle = new List<Point2D> { new(0, 0), new(1, 0), new(0, 1) };
        foreach (var plane in new[] { SketchPlane.Front, SketchPlane.Side })
        {
            var shape = FamilyShapes.Of(new List<ComponentSolid>
            {
                new()
                {
                    Name = "Gusset", Shape = SolidShape.Extrusion, Plane = plane,
                    From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1, Profile = triangle.ToList()
                }
            }, new List<FamilyParameter>(), 200, 100, 300);

            var gusset = Assert.Single(shape.Pieces);
            Assert.Equal(0.5 * 200 * 100 * 300, gusset.Volume, 1);

            // Seen from the front, left is across -; seen from the right, left is the front.
            var bottomOfUpright = gusset.Positions.Where(p => p.Z > 299.9).ToList();
            Assert.NotEmpty(bottomOfUpright);
            if (plane == SketchPlane.Front) Assert.All(bottomOfUpright, p => Assert.Equal(-100, p.X, 6));
            else Assert.All(bottomOfUpright, p => Assert.Equal(50, p.Y, 6));
        }
    }

    [Fact]
    public void ASectionSweptAlongAPathHoldsItsAreaTimesThePathsLength()
    {
        // A 20 x 20 section, square on the path, along an L of 1000 then 600 - mitred at the turn - and round a closed 1000 x 600 frame.
        var section = new List<Point2D> { new(-10, -10), new(10, -10), new(10, 10), new(-10, 10) };
        var open = FamilyShapes.Of(new List<ComponentSolid>
        {
            new()
            {
                Name = "Rail", Shape = SolidShape.Sweep, Plane = SketchPlane.Top,
                From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0.5, Top = 0.5,
                Profile = section.ToList(), Path = { new(0, 0), new(1, 0), new(1, 1) }
            }
        }, new List<FamilyParameter>(), 1000, 600, 900);

        var rail = Assert.Single(open.Pieces);
        Assert.Equal(400.0 * (1000 + 600), rail.Volume, 1);
        Assert.True(Closed(rail.Triangles));
        Assert.Equal((440.0, 460.0), (rail.Box.Bottom, rail.Box.Top));

        var frame = FamilyShapes.Of(new List<ComponentSolid>
        {
            new()
            {
                Name = "Frame", Shape = SolidShape.Sweep, Plane = SketchPlane.Front, ClosedPath = true,
                From = -0.5, To = 0.5, Back = 0, Front = 0, Bottom = 0, Top = 1,
                Profile = section.ToList(), Path = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }
            }
        }, new List<FamilyParameter>(), 1000, 100, 600);

        var ring = Assert.Single(frame.Pieces);
        Assert.Equal(400.0 * 2 * (1000 + 600), ring.Volume, 1);
        Assert.True(Closed(ring.Triangles));
    }

    [Fact]
    public void AnOutlineThatCrossesItselfIsNotDrawnAndSaysWhy()
    {
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new()
            {
                Name = "Bow", Shape = SolidShape.Extrusion, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1,
                Profile = { new(0, 0), new(1, 1), new(1, 0), new(0, 1) }
            }
        }, new List<FamilyParameter>(), 400, 400, 300);

        Assert.Empty(shape.Pieces);
        Assert.Contains(shape.Problems, problem => problem.Contains("Bow") && problem.Contains("cross itself"));
    }

    [Fact]
    public void AVoidDrawnFromASketchCutsItsShapeOutOfASweep()
    {
        // A 40 x 40 bar 1000 long; a triangular void drawn from above, 100 along the bar and flush with its front, cuts a V notch 30 into it.
        var shape = FamilyShapes.Of(new List<ComponentSolid>
        {
            new()
            {
                Name = "Bar", Shape = SolidShape.Sweep, Plane = SketchPlane.Top, From = -0.5, To = 0.5, Back = 0, Front = 0, Bottom = 0.5, Top = 0.5,
                Profile = { new(-20, -20), new(20, -20), new(20, 20), new(-20, 20) }, Path = { new(0, 0.5), new(1, 0.5) }
            },
            new()
            {
                Name = "V", Shape = SolidShape.Extrusion, Plane = SketchPlane.Top, IsVoid = true,
                From = -0.05, To = 0.05, Back = -0.02, Front = 0.02, Bottom = 0, Top = 1,
                Profile = { new(0, 0), new(1, 0), new(0.5, 0.75) }
            }
        }, new List<FamilyParameter>(), 1000, 1000, 500);

        var bar = Assert.Single(shape.Pieces);

        // The triangle is 100 wide at the bar's front and 30 into it - three quarters of its 40 deep box - through the bar's 40 height.
        Assert.Equal(40.0 * 40 * 1000 - 0.5 * 100 * 30 * 40, bar.Volume, 0);
        Assert.True(Closed(bar.Triangles));
    }

    // ---- parameters ------------------------------------------------------------------

    /// <summary>A stool: its seat at Seat Height, its leg up to it, a back shown only when it Has Back, the seat's thickness a formula.</summary>
    private static FamilyDefinition Stool() => new()
    {
        Name = "Stool", Width = 400, Depth = 400, Height = 900,
        Parameters =
        {
            new FamilyParameter { Name = "Seat Height", Kind = FamilyParameterKind.Length, Value = 450 },
            new FamilyParameter { Name = "Seat Thickness", Kind = FamilyParameterKind.Length, Formula = "round(Width / 20)" },
            new FamilyParameter { Name = "Has Back", Kind = FamilyParameterKind.YesNo, Value = 1 },
            new FamilyParameter { Name = "Legs", Kind = FamilyParameterKind.Number, Value = 1 }
        },
        Solids =
        {
            new ComponentSolid
            {
                Name = "Seat", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5,
                Formulas = { ["Bottom"] = "Seat Height - Seat Thickness", ["Height"] = "Seat Thickness" }
            },
            new ComponentSolid
            {
                Name = "Leg", Shape = SolidShape.Cylinder, From = -0.05, To = 0.05, Back = -0.05, Front = 0.05, Bottom = 0,
                Formulas = { ["Height"] = "[Seat Height] - [Seat Thickness]" }
            },
            new ComponentSolid
            {
                Name = "Back", From = -0.5, To = 0.5, Back = -0.5, Front = -0.45,
                Formulas = { ["Bottom"] = "Seat Height", ["Height"] = "Height - Seat Height", ["Shown"] = "Has Back" }
            }
        }
    };

    [Fact]
    public void ParametersDriveASolidsPlaceAndSizeByFormulas()
    {
        var document = BimDocument.CreateDefault();
        var stool = Make(document, Stool());

        var shape = FamilyShapes.Of(stool);
        Assert.Empty(shape.Problems);
        Assert.Equal(20, shape.Values["Seat Thickness"]);
        Assert.Equal(3, shape.Parts.Count);
        Assert.Equal((430.0, 450.0), (shape.Parts[0].Bottom, shape.Parts[0].Top));
        Assert.Equal((0.0, 430.0), (shape.Parts[1].Bottom, shape.Parts[1].Top));
        Assert.Equal((450.0, 900.0), (shape.Parts[2].Bottom, shape.Parts[2].Top));

        // A taller seat and no back: the leg is longer, the back gone; a wider stool, a thicker seat.
        stool.Parameters[0].Value = 650;
        stool.Parameters[2].Value = 0;
        stool.Width = 600;
        shape = FamilyShapes.Of(stool);
        Assert.Equal(2, shape.Parts.Count);
        Assert.Equal((620.0, 650.0), (shape.Parts[0].Bottom, shape.Parts[0].Top));
        Assert.Equal(620.0, shape.Parts[1].Top);
        Assert.Equal((-300.0, 300.0), (shape.Parts[0].From, shape.Parts[0].To));
    }

    [Fact]
    public void AFormulaThatComesRoundToItselfOrNamesWhatIsNotThereIsCaughtAndFallsBack()
    {
        var (values, problems) = FamilyParameters.Evaluate(new List<FamilyParameter>
        {
            new() { Name = "A", Value = 10, Formula = "B + 1" },
            new() { Name = "B", Value = 20, Formula = "A + 1" },
            new() { Name = "C", Value = 30, Formula = "Seat Height * 2" },
            new() { Name = "D", Value = 40, Formula = "Width / 0" }
        }, 1000, 500, 750);

        Assert.Contains(problems, problem => problem.StartsWith("B:") && problem.Contains("comes back round to itself"));
        Assert.Contains(problems, problem => problem.StartsWith("C:") && problem.Contains("not a parameter of this family"));
        Assert.Contains(problems, problem => problem.StartsWith("D:") && problem.Contains("nought"));
        Assert.Equal((20.0, 21.0, 30.0, 40.0), (values["B"], values["A"], values["C"], values["D"]));

        Assert.Null(FamilyParameters.Check("Width - Seat Height", new[] { "Seat Height" }));
        Assert.Contains("not a parameter of this family", FamilyParameters.Check("Width - Shelf", new[] { "Seat Height" }));

        // A name of several words is said whole, up to the sign after it; a function's name alone.
        Assert.Equal("'Shelf Height' is not a parameter of this family.", FamilyParameters.Check("Shelf Height - 400", new[] { "Seat Height" }));
        Assert.Equal("'Back Rail Top' is not a parameter of this family.", FamilyParameters.Check("2 * Back Rail Top", new[] { "Seat Height" }));
        Assert.Equal("'Shelf' is not a parameter of this family.", FamilyParameters.Check("Shelf(2)", new[] { "Seat Height" }));
    }

    [Fact]
    public void ATypesParametersAreItsOwnInTypePropertiesAndASchedule()
    {
        var document = BimDocument.CreateDefault();
        var stool = Make(document, Stool());
        var bar = stool.Duplicate("Bar Stool");
        document.AddType(bar);

        // The bar stool's seat made 750 high in its type properties: the stool's stays at 450.
        var seat = bar.AllTypeParameters(document).Single(parameter => parameter.Name == "Seat Height");
        Assert.False(seat.IsReadOnly);
        Assert.Equal(ParameterDataType.Length, seat.DataType);
        var change = new ParameterChangeCommand(seat, seat.Value, 750.0);
        change.Redo();
        Assert.Equal(750.0, FamilyShapes.Of(bar).Parts[0].Top);
        Assert.Equal(450.0, FamilyShapes.Of(stool).Parts[0].Top);
        change.Undo();
        Assert.Equal(450.0, FamilyShapes.Of(bar).Parts[0].Top);

        // One worked out by a formula is shown, not typed; yes or no is a tick.
        var thickness = bar.AllTypeParameters(document).Single(parameter => parameter.Name == "Seat Thickness");
        Assert.True(thickness.IsReadOnly);
        Assert.Equal(20.0, thickness.Value);
        Assert.Equal(ParameterDataType.YesNo, bar.AllTypeParameters(document).Single(parameter => parameter.Name == "Has Back").DataType);

        // A family the program draws has none of them.
        Assert.DoesNotContain(document.TypesOf<ComponentType>().First(type => type.Form != ComponentForm.Custom).AllTypeParameters(document), parameter => parameter.Name == "Seat Height");
    }

    [Fact]
    public void AChangeToATypeParameterStillUndoesAfterTheFamilyIsEditedAgain()
    {
        var document = BimDocument.CreateDefault();
        var stool = Make(document, Stool());

        var seat = stool.AllTypeParameters(document).Single(parameter => parameter.Name == "Seat Height");
        var change = new ParameterChangeCommand(seat, seat.Value, 600.0);
        change.Redo();

        // The family edited: its parameters copied in afresh.
        var edit = new EditFamilyCommand(document, stool, FamilyDefinition.Of(stool));
        edit.Redo();
        edit.Undo();

        change.Undo();
        Assert.Equal(450.0, stool.Parameters[0].Value);
    }

    // ---- kept, copied and exported -----------------------------------------------------------

    [Fact]
    public void SketchesVoidsFormulasAndParametersAreSavedAndUndoneWithTheFamily()
    {
        var document = BimDocument.CreateDefault();
        var family = Stool();
        family.Solids.Add(new ComponentSolid
        {
            Name = "Rail", Shape = SolidShape.Sweep, Plane = SketchPlane.Front, ClosedPath = true, Finish = PartFinish.Metal,
            Profile = { new(-5, -5), new(5, -5), new(0, 5) }, Path = { new(0, 0), new(1, 0), new(0.5, 1) }
        });
        family.Solids.Add(new ComponentSolid { Name = "Cut", IsVoid = true, Shape = SolidShape.Extrusion, Plane = SketchPlane.Side, Profile = { new(0, 0), new(1, 0), new(1, 1) } });
        var type = Make(document, family);

        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document)).TypesOf<ComponentType>().Single(t => t.Id == type.Id);
        Assert.Equal(4, loaded.Parameters.Count);
        Assert.Equal(("Seat Thickness", FamilyParameterKind.Length, "round(Width / 20)"), (loaded.Parameters[1].Name, loaded.Parameters[1].Kind, loaded.Parameters[1].Formula));
        Assert.Equal(FamilyParameterKind.YesNo, loaded.Parameters[2].Kind);
        Assert.Equal("Has Back", loaded.Solids[2].FormulaOf("Shown"));
        var rail = loaded.Solids[3];
        Assert.Equal((SolidShape.Sweep, SketchPlane.Front, true, false), (rail.Shape, rail.Plane, rail.ClosedPath, rail.IsVoid));
        Assert.Equal(new Point2D(0, 5), rail.Profile[2]);
        Assert.Equal(new Point2D(0.5, 1), rail.Path[2]);
        var cut = loaded.Solids[4];
        Assert.Equal((SolidShape.Extrusion, SketchPlane.Side, true), (cut.Shape, cut.Plane, cut.IsVoid));
        Assert.Equal(FamilyShapes.Of(type).Pieces.Sum(piece => piece.Volume), FamilyShapes.Of(loaded).Pieces.Sum(piece => piece.Volume), 3);

        // Edited as one step: a parameter taken away and a formula changed, both undone.
        var edited = FamilyDefinition.Of(type);
        edited.Parameters.RemoveAt(3);
        edited.Solids[0].Formulas["Height"] = "30";
        var command = new EditFamilyCommand(document, type, edited);
        command.Redo();
        Assert.Equal((3, "30"), (type.Parameters.Count, type.Solids[0].FormulaOf("Height")));
        command.Undo();
        Assert.Equal((4, "Seat Thickness"), (type.Parameters.Count, type.Solids[0].FormulaOf("Height")));

        // A copy's are its own.
        var copy = type.Duplicate("Copy");
        copy.Parameters[0].Value = 1;
        copy.Solids[3].Profile[0] = new Point2D(0, 0);
        copy.Solids[0].Formulas["Height"] = "1";
        Assert.Equal((450.0, new Point2D(-5, -5), "Seat Thickness"), (type.Parameters[0].Value, type.Solids[3].Profile[0], type.Solids[0].FormulaOf("Height")));
    }

    [Fact]
    public void ACutFamilyIsExportedAsWhatIsLeftOfIt()
    {
        var document = BimDocument.CreateDefault();
        var type = Make(document, new FamilyDefinition
        {
            Name = "Holed Top", Width = 1000, Depth = 600, Height = 40,
            Solids =
            {
                new ComponentSolid { Name = "Top", From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 },
                new ComponentSolid { Name = "Hole", IsVoid = true, From = 0.1, To = 0.3, Back = -0.2, Front = 0.2, Bottom = -1, Top = 2 }
            }
        });
        Place(document, type);

        using var model = IfcExport.Build(document);
        var furniture = Assert.Single(model.Instances.OfType<IIfcFurniture>());
        var faces = furniture.Representation!.Representations.SelectMany(representation => representation.Items).ToList();
        Assert.NotEmpty(faces);
    }

    [Fact]
    public void FittingTheBoxReachesASweepsSectionAndLeavesVoidsOut()
    {
        var family = new FamilyDefinition
        {
            Name = "Fit", Width = 1000, Depth = 1000, Height = 1000,
            Solids =
            {
                // A rail along the box's width, its 40 section reaching 20 either side of its path.
                new ComponentSolid
                {
                    Name = "Rail", Shape = SolidShape.Sweep, From = -0.2, To = 0.2, Back = 0, Front = 0, Bottom = 0.5, Top = 0.5,
                    Profile = { new(-20, -20), new(20, -20), new(20, 20), new(-20, 20) }, Path = { new(0, 0.5), new(1, 0.5) }
                },
                new ComponentSolid { Name = "Big Void", IsVoid = true, From = -0.5, To = 0.5, Back = -0.5, Front = 0.5, Bottom = 0, Top = 1 }
            }
        };

        Families.FitSize(family);
        Assert.Equal((400.0, 40.0, 520.0), (Math.Round(family.Width, 6), Math.Round(family.Depth, 6), Math.Round(family.Height, 6)));
    }

    [Fact]
    public void ASolidOfYourOwnIsKeptUntilWhatItIsMadeFromChanges()
    {
        var document = BimDocument.CreateDefault();
        var stool = Make(document, Stool());
        var first = FamilyShapes.Of(stool);
        Assert.Same(first, FamilyShapes.Of(stool));

        stool.Solids[0].Formulas["Height"] = "40";
        Assert.NotSame(first, FamilyShapes.Of(stool));
        Assert.Equal(40, FamilyShapes.Of(stool).Parts[0].Top - FamilyShapes.Of(stool).Parts[0].Bottom, 6);
    }

    // ---- the editor ----------------------------------------------------------------------

    [Fact]
    public void TheEditorSketchesCutsAndDrivesSolidsByItsParameters()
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
                var family = editor.Family;

                // A cylinder made a void through the 600 box it starts with: the box is cut, the void drawn as glass.
                Call("OnAddSolid", new Button { Tag = "Cylinder" });
                Field<CheckBox>("VoidBox").IsChecked = true;
                Call("OnVoidChanged", editor);
                Assert.True(family.Solids[1].IsVoid);
                var cut = FamilyShapes.Of(family.Solids, family.Parameters, family.Width, family.Depth, family.Height);
                Assert.Equal(600.0 * 600 * 600 - Round32(150) * 300, Assert.Single(cut.Pieces).Volume, 0);

                // An extrusion starts as an L, a sweep as a round rail along three sides of its box.
                Call("OnAddSolid", new Button { Tag = "Extrusion" });
                Call("OnAddSolid", new Button { Tag = "Sweep" });
                Assert.Equal(6, family.Solids[2].Profile.Count);
                Assert.Equal((12, 4, false), (family.Solids[3].Profile.Count, family.Solids[3].Path.Count, family.Solids[3].ClosedPath));

                // A parameter, and the extrusion's height half of it.
                Call("OnAddParameter", editor);
                Field<TextBox>("ParameterNameBox").Text = "Leg Height";
                Field<TextBox>("ParameterValueBox").Text = "400";
                Call("OnParameterCommitted", editor);
                Assert.Equal(("Leg Height", 400.0), (family.Parameters[0].Name, family.Parameters[0].Value));

                Field<ListBox>("SolidList").SelectedIndex = 2;
                Field<TextBox>("HeightFormula").Text = "Leg Height / 2";
                Call("OnSolidCommitted", editor);
                var values = FamilyParameters.Evaluate(family.Parameters, family.Width, family.Depth, family.Height).Values;
                var part = family.Solids[2].Part(family.Width, family.Depth, family.Height, values);
                Assert.Equal(200, part.Top - part.Bottom, 6);
                Assert.True(Field<TextBox>("SolidHeightBox").IsReadOnly);

                // Renamed, the formula follows it.
                Field<TextBox>("ParameterNameBox").Text = "Rail Height";
                Call("OnParameterCommitted", editor);
                Assert.Equal("Rail Height / 2", family.Solids[2].FormulaOf("Height"));

                // A formula naming what is not there is a problem, and OK would not take it.
                Field<TextBox>("HeightFormula").Text = "Shelf * 2";
                Call("OnSolidCommitted", editor);
                var problems = (IReadOnlyList<string>)typeof(FamilyEditorWindow).GetMethod("Problems", flags)!.Invoke(editor, null)!;
                Assert.Contains(problems, problem => problem.Contains("'Shelf' is not a parameter of this family"));

                // The extrusion sketched in numbers: a triangle 200 across and 200 back, from above - its box made what it reaches.
                var sketch = new FamilySketchWindow(family.Solids[2], family.Solids[2].Part(600, 600, 600), 600, 600, 600);
                typeof(FamilySketchWindow).GetField("NumbersBox", flags)!.GetValue(sketch).As<TextBox>().Text = "-100, -100\n100, -100\n0, 100";
                typeof(FamilySketchWindow).GetMethod("OnApplyNumbers", flags)!.Invoke(sketch, new object[] { sketch, new RoutedEventArgs() });
                sketch.Finish();
                var drawn = sketch.Solid;
                Assert.Equal(new[] { new Point2D(0, 0), new Point2D(1, 0), new Point2D(0.5, 1) }, drawn.Profile);
                var box = drawn.Part(600, 600, 600);
                Assert.Equal((-100.0, 100.0, -100.0, 100.0), (box.From, box.To, box.Back, box.Front));
                Assert.Null(FamilySketchWindow.ParseNumbers("1, 2\n3"));
                Assert.Equal(2, FamilySketchWindow.ParseNumbers("1 2; 3.5, -4")!.Count);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}

internal static class CastExtensions
{
    public static T As<T>(this object? value) => (T)value!;
}
