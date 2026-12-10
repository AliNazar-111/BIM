using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// What a copy keeps: a type duplicated by its own window keeps its classification, warranty, life and
/// project parameters as one duplicated through the Type Properties does; a roof copied with its dormers
/// is cut by the copies, an area boundary copied with its wall follows the copy, a mass copied with its
/// walls still owns them - and none of them, copied alone, points back at the first. And an edit whose
/// hold goes wrong is taken back, not left done with nothing to undo it by.
/// </summary>
public class CopySafetyTests
{
    private static readonly Guid Parameter = Guid.NewGuid();

    private static void Mark(ElementType type)
    {
        type.ClassificationCode = "Zz_99_99";
        type.PartsWarranty = 7;
        type.LabourWarranty = 2;
        type.ExpectedLife = 33;
        type.ModelNumber = "M-1";
        type.ParameterValues[Parameter] = "kept";
    }

    private static void AssertMarked(ElementType copy)
    {
        Assert.Equal("Zz_99_99", copy.ClassificationCode);
        Assert.Equal(7, copy.PartsWarranty);
        Assert.Equal(2, copy.LabourWarranty);
        Assert.Equal(33, copy.ExpectedLife);
        Assert.Equal("M-1", copy.ModelNumber);
        Assert.Equal("kept", copy.ParameterValues[Parameter]);
    }

    [Fact]
    public void EveryTypesOwnDuplicateKeepsWhatEveryTypeCarries()
    {
        // The wall types window duplicated walls, stacked walls and curtain walls by their own
        // Duplicate, which copied the mark and cost but not the code, warranty, life or parameters.
        var document = BimDocument.CreateDefault();
        var types = document.ElementTypes.GroupBy(type => type.GetType()).Select(group => group.First()).ToList();
        types.Add(new StackedWallType("Stacked"));
        types.Add(new SweepProfileType("Profile"));
        types.Add(new CurtainWallType("Curtain"));

        var checkedKinds = new List<string>();
        foreach (var type in types)
        {
            if (type.GetType().GetMethod("Duplicate", new[] { typeof(string) }) is not { } duplicate) continue;
            Mark(type);
            var copy = (ElementType)duplicate.Invoke(type, new object[] { "Copy" })!;
            Assert.Equal("Copy", copy.Name);
            AssertMarked(copy);
            checkedKinds.Add(type.GetType().Name);
        }

        Assert.Contains(nameof(WallType), checkedKinds);
        Assert.Contains(nameof(StackedWallType), checkedKinds);
        Assert.Contains(nameof(CurtainWallType), checkedKinds);
        Assert.Contains(nameof(SweepProfileType), checkedKinds);
        Assert.Contains(nameof(FasciaType), checkedKinds);
        Assert.True(checkedKinds.Count >= 20, string.Join(", ", checkedKinds));
    }

    private static Roof Roof(BimDocument document, double x)
    {
        var roof = new Roof { LevelId = document.Levels[0].Id, TypeId = document.TypesOf<RoofType>().First().Id, HeightOffset = 2500 };
        roof.SetBoundary(new[] { new Point2D(x, 0), new Point2D(x + 4000, 0), new Point2D(x + 4000, 3000), new Point2D(x, 3000) });
        document.Add(roof);
        return roof;
    }

    [Fact]
    public void ARoofCopiedWithItsDormerIsCutByTheCopy()
    {
        var document = BimDocument.CreateDefault();
        var main = Roof(document, 0);
        var dormer = Roof(document, 1000);
        main.DormerOpenings.Add(dormer.Id);
        dormer.JoinedTo = main.Id;

        var both = ElementCopy.Duplicate(document, new Element[] { main, dormer });
        var mainCopy = both.OfType<Roof>().Single(roof => roof.DormerOpenings.Count > 0);
        var dormerCopy = both.OfType<Roof>().Single(roof => roof != mainCopy);
        Assert.Equal(new[] { dormerCopy.Id }, mainCopy.DormerOpenings);
        Assert.Equal(mainCopy.Id, dormerCopy.JoinedTo);

        // Copied alone, the dormer stands on the first roof: the copy has no hole for it.
        var alone = Assert.IsType<Roof>(Assert.Single(ElementCopy.Duplicate(document, new Element[] { main })));
        Assert.Empty(alone.DormerOpenings);

        // A dormer's roof copied on its own stays joined to the roof it was on, to be pasted onto it.
        Assert.Equal(main.Id, Assert.IsType<Roof>(Assert.Single(ElementCopy.Duplicate(document, new Element[] { dormer }))).JoinedTo);

        // The first is untouched.
        Assert.Equal(new[] { dormer.Id }, main.DormerOpenings);
        Assert.Equal(main.Id, dormer.JoinedTo);
    }

    [Fact]
    public void AnAreaBoundaryAndAMassKeepWhatWasCopiedWithThem()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        var line = new AreaBoundary { LevelId = document.Levels[0].Id, Start = wall.Start, End = wall.End, WallId = wall.Id };
        document.Add(line);
        var mass = new Mass { LevelId = document.Levels[0].Id, Height = 6000 };
        mass.SetBoundary(new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) });
        mass.Links.Add(new MassLink(wall.Id, MassLinkKind.Wall, 0, document.Levels[0].Id));
        document.Add(mass);

        var copies = ElementCopy.Duplicate(document, new Element[] { wall, line, mass });
        var wallCopy = copies.OfType<Wall>().Single();
        Assert.Equal(wallCopy.Id, copies.OfType<AreaBoundary>().Single().WallId);
        Assert.Equal(wallCopy.Id, Assert.Single(copies.OfType<Mass>().Single().Links).ElementId);

        var alone = ElementCopy.Duplicate(document, new Element[] { line, mass });
        Assert.Null(alone.OfType<AreaBoundary>().Single().WallId);
        Assert.Empty(alone.OfType<Mass>().Single().Links);
    }

    private sealed class Counter(int[] value) : IUndoableCommand
    {
        public string Name => "Count";
        public void Redo() => value[0]++;
        public void Undo() => value[0]--;
    }

    [Fact]
    public void AnEditWhoseHoldGoesWrongIsTakenBack()
    {
        // Borrowing from a central model out of reach threw after the edit was made: it stayed made,
        // with no step to undo it by.
        var value = new[] { 0 };
        var history = new UndoStack { Hold = _ => throw new IOException("The network path was not found.") };

        var failed = Assert.Throws<EditFailedException>(() => history.Execute(new Counter(value)));
        Assert.IsType<IOException>(failed.InnerException);
        Assert.Equal(0, value[0]);
        Assert.False(history.CanUndo);
        Assert.False(history.IsModified);

        // Held, it is done and recorded as ever.
        history.Hold = null;
        history.Execute(new Counter(value));
        Assert.Equal(1, value[0]);
        Assert.True(history.CanUndo);
    }
}
