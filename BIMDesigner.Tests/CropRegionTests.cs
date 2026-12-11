using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI.Controls;

namespace BIMDesigner.Tests;

/// <summary>Round 228: crop regions on plans, and scope boxes that plans are cropped to.</summary>
public class CropRegionTests
{
    private static void OnUi(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw failure;
    }

    /// <summary>The default project - Ground Floor at 0, First Floor at 3000 - with a 10 m by 6 m box of interior walls on the ground floor.</summary>
    private static (BimDocument Document, Guid Ground, Guid First, double Half) Building()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0].Id, document.Levels[1].Id);
        var type = document.TypesOf<WallType>().First(t => t.Name.StartsWith("Interior"));
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 6000), new Point2D(0, 6000) };
        for (var i = 0; i < 4; i++)
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = ground, UnconnectedHeight = 3000 });
        return (document, ground, first, type.Width / 2);
    }

    private static ScopeBox DrawBox(BimDocument document, UndoStack history, Guid level, Point2D a, Point2D b)
    {
        var (box, command) = ScopeBoxes.Draw(document, level, a, b);
        history.Execute(command);
        return box;
    }

    [Fact]
    public void CropViewTurnedOnCropsRoundAllThePlanShowsAndThenToTheBoxDragged()
    {
        var (document, ground, _, half) = Building();
        var plan = ViewReference.FloorPlan(ground);
        var history = new UndoStack();

        // Uncropped: round the walls' faces, 800 beyond.
        var whole = new BoundingBox2D(-half - 800, -half - 800, 10000 + half + 800, 6000 + half + 800);
        Assert.Null(ViewCrops.RegionOf(document, plan));
        Assert.Equal(whole, ViewExtent.Of(document, plan));

        // Crop View on: cropped to just that, its box shown.
        history.Execute(ViewCrops.Crop(document, plan, true));
        Assert.Equal(new ViewCrop(whole, Active: true, Shown: true), document.ViewSettings.CropOf(plan));
        Assert.Equal(whole, ViewCrops.RegionOf(document, plan));

        // Its right side dragged in to 6000, its top corner to (5000, 4000): the plan is as big as the box.
        history.Execute(ViewCrops.Resize(document, plan, ViewCrops.Dragged(whole, "side:1", new Point2D(6000, 3000))));
        var cropped = new BoundingBox2D(whole.MinX, whole.MinY, 6000, whole.MaxY);
        Assert.Equal(cropped, ViewExtent.Of(document, plan));
        history.Execute(ViewCrops.Resize(document, plan, ViewCrops.Dragged(cropped, "corner:2", new Point2D(5000, 4000))));
        Assert.Equal(new BoundingBox2D(whole.MinX, whole.MinY, 5000, 4000), ViewExtent.Of(document, plan));

        // Placed on a sheet at 1:100 the viewport is the box at that scale: 50 + 9.07 mm by 40 + 9.07 mm.
        var viewport = new Viewport { View = plan, Centre = new Point2D(400, 300), Scale = new ViewScale(100) };
        var paper = viewport.PaperBounds(document);
        Assert.Equal((5000 - whole.MinX) / 100, paper.Width, 6);
        Assert.Equal((4000 - whole.MinY) / 100, paper.Height, 6);

        // Each step undone on its own: back to the first drag, then uncropped.
        history.Undo();
        Assert.Equal(cropped, ViewExtent.Of(document, plan));
        history.Undo();
        history.Undo();
        Assert.Null(document.ViewSettings.CropOf(plan));
        Assert.Equal(whole, ViewExtent.Of(document, plan));
    }

    [Fact]
    public void CropViewTurnedOffKeepsItsBoxToComeBackTo()
    {
        var (document, ground, _, _) = Building();
        var plan = ViewReference.FloorPlan(ground);
        var box = new BoundingBox2D(1000, 1000, 5000, 4000);
        new SetViewCropCommand(document, plan, new ViewCrop(box)).Redo();

        ViewCrops.Crop(document, plan, false).Redo();
        Assert.Null(ViewCrops.RegionOf(document, plan));
        Assert.Equal(box, ViewCrops.FrameOf(document, plan));
        Assert.Equal(ViewExtent.Whole(document, plan), ViewExtent.Of(document, plan));

        ViewCrops.Crop(document, plan, true).Redo();
        Assert.Equal(box, ViewCrops.RegionOf(document, plan));

        // Its box hidden: still cropped, the box not drawn.
        ViewCrops.Show(document, plan, false).Redo();
        Assert.Equal(box, ViewCrops.RegionOf(document, plan));
        Assert.False(ViewCrops.Shown(document, plan));
    }

    [Fact]
    public void EachPlanOfAStoreyHasACropOfItsOwn()
    {
        var (document, ground, _, _) = Building();
        new SetViewCropCommand(document, ViewReference.FloorPlan(ground), new ViewCrop(new BoundingBox2D(0, 0, 4000, 3000))).Redo();

        Assert.NotNull(ViewCrops.RegionOf(document, ViewReference.FloorPlan(ground)));
        Assert.Null(ViewCrops.RegionOf(document, CeilingPlans.View(ground)));
        Assert.Null(ViewCrops.RegionOf(document, ViewReference.FloorPlan(document.Levels[1].Id)));
    }

    [Fact]
    public void ACropIsAtLeastAMetreEachWayAndOnlyOnAPlan()
    {
        var (document, ground, _, _) = Building();
        var plan = ViewReference.FloorPlan(ground);

        var refused = Assert.Throws<ArgumentException>(() => new SetViewCropCommand(document, plan, new ViewCrop(new BoundingBox2D(0, 0, 900, 5000))));
        Assert.StartsWith("A crop is at least 1000 mm each way.", refused.Message);
        Assert.Equal("Only a plan is cropped: a callout is cropped to its own box.", ViewCrops.Refusal(ViewReference.Callout(Guid.NewGuid()), new BoundingBox2D(0, 0, 5000, 5000)));
        Assert.Null(ViewCrops.Refusal(plan, new BoundingBox2D(0, 0, 1000, 1000)));

        // Dragged past the side across from it, a corner stops a metre short of it.
        var box = new BoundingBox2D(0, 0, 5000, 5000);
        Assert.Equal(new BoundingBox2D(0, 0, 1000, 1000), ViewCrops.Dragged(box, "corner:2", new Point2D(300, -200)));
        Assert.Equal(new BoundingBox2D(4000, 0, 5000, 5000), ViewCrops.Dragged(box, "side:3", new Point2D(7000, 2500)));
        Assert.Equal(new BoundingBox2D(0, -2000, 5000, 5000), ViewCrops.Dragged(box, "side:0", new Point2D(9999, -2000)));

        // An empty storey has nothing to crop round.
        var empty = Assert.Throws<ArgumentException>(() => ViewCrops.Crop(document, ViewReference.FloorPlan(document.Levels[1].Id), true));
        Assert.Contains("nothing on", empty.Message);
    }

    [Fact]
    public void AScopeBoxReachesUpThroughTheStoreysOverTheOneItIsDrawnOn()
    {
        var (document, ground, first, _) = Building();
        var history = new UndoStack();

        // On the ground floor: up past the first floor by a storey, 3000 + 3000.
        var low = DrawBox(document, history, ground, new Point2D(6000, 5000), new Point2D(1000, 1000));
        Assert.Equal(("Scope Box 1", new BoundingBox2D(1000, 1000, 6000, 5000), 6000.0), (low.Name, low.Region, low.Height));
        Assert.True(ScopeBoxes.Spans(document, low, ground));
        Assert.True(ScopeBoxes.Spans(document, low, first));
        Assert.Equal("Ground Floor to First Floor", ScopeBoxes.LevelsSpanned(document, low));

        // On the first floor: a storey, never less - not down to the ground floor.
        var high = DrawBox(document, history, first, new Point2D(0, 0), new Point2D(2000, 2000));
        Assert.Equal(("Scope Box 2", 3000.0), (high.Name, high.Height));
        Assert.False(ScopeBoxes.Spans(document, high, ground));
        Assert.Equal(new[] { low, high }, ScopeBoxes.On(document, first));
        Assert.Equal(new[] { low }, ScopeBoxes.On(document, ground));

        // Cut short to 2000 it no longer reaches the first floor.
        low.Height = 2000;
        Assert.False(ScopeBoxes.Spans(document, low, first));

        Assert.Throws<ArgumentException>(() => ScopeBoxes.Draw(document, ground, new Point2D(0, 0), new Point2D(900, 5000)));

        // Kept out of what phasing and clashes look at.
        Assert.True(Phasing.IsAnnotation(BuiltInCategory.ScopeBoxes));
        Assert.False(ClashDetective.Solidly(BuiltInCategory.ScopeBoxes));
    }

    [Fact]
    public void APlanSetToAScopeBoxIsCroppedToItWhereverItIsMovedOrStretched()
    {
        var (document, ground, first, _) = Building();
        var history = new UndoStack();
        var box = DrawBox(document, history, ground, new Point2D(1000, 1000), new Point2D(6000, 5000));
        var (groundPlan, firstPlan) = (ViewReference.FloorPlan(ground), ViewReference.FloorPlan(first));

        // Both storeys' plans set to it: cropped to it, Crop View on.
        history.Execute(new SetViewScopeBoxCommand(document, groundPlan, box.Id));
        history.Execute(new SetViewScopeBoxCommand(document, firstPlan, box.Id));
        Assert.Equal(box.Region, ViewCrops.RegionOf(document, groundPlan));
        Assert.Equal(box.Region, ViewCrops.RegionOf(document, firstPlan));
        Assert.Equal(2, ScopeBoxes.ViewsSetTo(document, box).Count());
        Assert.False(ViewCrops.OwnFrame(document, groundPlan));

        // Moved 2 m east: both crops with it.
        history.Execute(new MoveElementsCommand(new[] { box }, new Vector2D(2000, 0), document: document));
        var moved = new BoundingBox2D(3000, 1000, 8000, 5000);
        Assert.Equal(moved, ViewCrops.RegionOf(document, groundPlan));
        Assert.Equal(moved, ViewCrops.RegionOf(document, firstPlan));

        // Its top right corner dragged out to (9000, 7000): both again.
        var corner = ElementHandles.Of(document, box).Single(handle => handle.Key == "corner:2");
        var (said, _) = ElementHandles.Drag(document, box, corner, new Point2D(9000, 7000), corner.Height);
        Assert.Equal("Scope Box 1: 6.00 m by 6.00 m, and the 2 plans cropped to it.", said);
        Assert.Equal(new BoundingBox2D(3000, 1000, 9000, 7000), ViewCrops.RegionOf(document, firstPlan));

        // The first floor's set to none: it keeps its crop where the box is, its own to drag now.
        history.Execute(new SetViewScopeBoxCommand(document, firstPlan, null));
        Assert.Null(document.ViewSettings.ScopeBoxOf(firstPlan));
        Assert.Equal(new BoundingBox2D(3000, 1000, 9000, 7000), ViewCrops.RegionOf(document, firstPlan));
        Assert.True(ViewCrops.OwnFrame(document, firstPlan));
        history.Undo();
        Assert.Equal(box.Id, document.ViewSettings.ScopeBoxOf(firstPlan));
    }

    [Fact]
    public void AScopeBoxIsRefusedOnAStoreyItDoesNotReach()
    {
        var (document, ground, first, _) = Building();
        var history = new UndoStack();
        var box = DrawBox(document, history, first, new Point2D(0, 0), new Point2D(4000, 4000));

        var refused = Assert.Throws<ArgumentException>(() => new SetViewScopeBoxCommand(document, ViewReference.FloorPlan(ground), box.Id));
        Assert.StartsWith("Scope Box 1 does not reach Ground Floor: make it taller, or draw one there.", refused.Message);
    }

    [Fact]
    public void AScopeBoxDeletedLeavesItsPlansCroppedWhereItWasAndUndoPutsThemBack()
    {
        var (document, ground, _, _) = Building();
        var history = new UndoStack();
        var box = DrawBox(document, history, ground, new Point2D(1000, 1000), new Point2D(6000, 5000));
        var plan = ViewReference.FloorPlan(ground);
        history.Execute(new SetViewScopeBoxCommand(document, plan, box.Id));
        history.Execute(new MoveElementsCommand(new[] { box }, new Vector2D(0, -1000), document: document));

        history.Execute(new DeleteElementsCommand(document, new[] { box }));
        Assert.DoesNotContain(box, document.Elements);
        Assert.Null(document.ViewSettings.ScopeBoxOf(plan));
        Assert.Equal(new BoundingBox2D(1000, 0, 6000, 4000), ViewCrops.RegionOf(document, plan));

        history.Undo();
        Assert.Contains(box, document.Elements);
        Assert.Equal(box.Id, document.ViewSettings.ScopeBoxOf(plan));
        Assert.Equal(box.Region, ViewCrops.RegionOf(document, plan));
    }

    [Fact]
    public void AScopeBoxMirroredOrTurnedStaysSquareToThePlanAndCopiesWhole()
    {
        var (document, ground, _, _) = Building();
        var box = DrawBox(document, new UndoStack(), ground, new Point2D(1000, 0), new Point2D(4000, 2000));

        // Turned a quarter about the origin: (1000..4000, 0..2000) to (-2000..0, 1000..4000).
        ElementTransforms.Rotate(box, new Point2D(0, 0), 90);
        Assert.Equal(-2000, box.Region.MinX, 6);
        Assert.Equal(0, box.Region.MaxX, 6);
        Assert.Equal(1000, box.Region.MinY, 6);
        Assert.Equal(4000, box.Region.MaxY, 6);

        // Mirrored in the Y axis: back to the east of it.
        ElementTransforms.Mirror(box, new Line2D(new Point2D(0, 0), new Vector2D(0, 1)));
        Assert.Equal(0, box.Region.MinX, 6);
        Assert.Equal(2000, box.Region.MaxX, 6);

        box.Height = 4500;
        var copy = Assert.IsType<ScopeBox>(ElementCopy.Clone(box));
        Assert.Equal((box.Name, box.Region, box.Height, box.LevelId), (copy.Name, copy.Region, copy.Height, copy.LevelId));
        Assert.NotEqual(box.Id, copy.Id);
    }

    [Fact]
    public void CropsAndScopeBoxesAreKeptInTheProjectFile()
    {
        var (document, ground, first, _) = Building();
        var history = new UndoStack();
        var box = DrawBox(document, history, ground, new Point2D(1000, 1000), new Point2D(6000, 5000));
        box.Height = 7500;
        box.Comments = "East wing";
        history.Execute(new SetViewScopeBoxCommand(document, ViewReference.FloorPlan(first), box.Id));
        history.Execute(new SetViewCropCommand(document, CeilingPlans.View(ground), new ViewCrop(new BoundingBox2D(0, 0, 3000, 2000), Active: false, Shown: false)));

        var opened = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var kept = Assert.Single(opened.All<ScopeBox>());
        Assert.Equal((box.Id, box.LevelId, "Scope Box 1", box.Region, 7500.0, "East wing"), (kept.Id, kept.LevelId, kept.Name, kept.Region, kept.Height, kept.Comments));
        Assert.Equal(box.Id, opened.ViewSettings.ScopeBoxOf(ViewReference.FloorPlan(first)));
        Assert.Equal(box.Region, ViewCrops.RegionOf(opened, ViewReference.FloorPlan(first)));
        Assert.Equal(new ViewCrop(new BoundingBox2D(0, 0, 3000, 2000), Active: false, Shown: false), opened.ViewSettings.CropOf(CeilingPlans.View(ground)));
        Assert.Null(opened.ViewSettings.CropOf(ViewReference.FloorPlan(ground)));
    }

    [Fact]
    public void APlanCroppedPicksNothingOutsideItsBoxButItsScopeBoxes()
    {
        OnUi(() =>
        {
            var (document, ground, _, _) = Building();
            var history = new UndoStack();
            var plan = new PlanView { Document = document, ActiveLevelId = ground, History = history };
            var view = ViewReference.FloorPlan(ground);

            // The west wall picked at (0, 3000) before the crop; not once the plan is cropped to 2000..8000.
            Assert.IsType<Wall>(plan.ElementAt(new Point2D(0, 3000)));
            history.Execute(new SetViewCropCommand(document, view, new ViewCrop(new BoundingBox2D(2000, -1000, 8000, 7000))));
            Assert.Equal(new BoundingBox2D(2000, -1000, 8000, 7000), plan.CropRegion);
            Assert.Null(plan.ElementAt(new Point2D(0, 3000)));
            Assert.IsType<Wall>(plan.ElementAt(new Point2D(5000, 0)));

            // A band round the whole storey takes the walls the crop shows - not the west wall, nor the east.
            plan.SelectInBand(new Point2D(-2000, -2000), new Point2D(12000, 8000));
            Assert.Equal(2, plan.SelectedElements.Count);
            Assert.All(plan.SelectedElements, element => Assert.Equal(0, ((Wall)element).Start.Y == ((Wall)element).End.Y ? 0 : 1));
            plan.Select(null);

            // A scope box drawn with the tool, two clicks; its edge picked outside the crop.
            plan.SetTool(PlanTool.ScopeBox);
            Assert.True(plan.ClickScopeBox(new Point2D(-3000, -3000)));
            Assert.False(plan.ClickScopeBox(new Point2D(-2500, 4000)));
            Assert.True(plan.ClickScopeBox(new Point2D(1000, 9000)));
            var box = Assert.Single(document.All<ScopeBox>());
            Assert.Equal(new BoundingBox2D(-3000, -3000, 1000, 9000), box.Region);
            Assert.Same(box, plan.ElementAt(new Point2D(-3000, 3000)));
        });
    }

    [Fact]
    public void ThePlansCropBoxIsPickedByItsEdgeAndDraggedByItsHandles()
    {
        OnUi(() =>
        {
            var (document, ground, _, _) = Building();
            var history = new UndoStack();
            var plan = new PlanView { Document = document, ActiveLevelId = ground, History = history };
            var view = ViewReference.FloorPlan(ground);
            history.Execute(new SetViewCropCommand(document, view, new ViewCrop(new BoundingBox2D(-2000, -2000, 12000, 8000))));

            // Its edge picked; a click off it is not.
            Assert.False(plan.ClickCropEdge(new Point2D(5000, 3000)));
            Assert.True(plan.ClickCropEdge(new Point2D(5000, 8020)));
            Assert.True(plan.CropPicked);

            // Its left side dragged in to 3000: one step, undone whole.
            Assert.True(plan.DragCrop("side:3", new Point2D(3000, 3000)));
            Assert.Equal(new BoundingBox2D(3000, -2000, 12000, 8000), ViewCrops.RegionOf(document, view));
            Assert.Equal("Crop Region", history.UndoName);
            history.Undo();
            Assert.Equal(new BoundingBox2D(-2000, -2000, 12000, 8000), ViewCrops.RegionOf(document, view));

            // Picking something else lets it go.
            plan.Select(document.Walls.First());
            Assert.False(plan.CropPicked);

            // Set to a scope box, the crop is the box's, not its own to drag.
            var box = DrawBox(document, history, ground, new Point2D(0, 0), new Point2D(5000, 5000));
            history.Execute(new SetViewScopeBoxCommand(document, view, box.Id));
            Assert.False(plan.DragCrop("side:3", new Point2D(3000, 3000)));
            Assert.Equal(box.Region, plan.CropRegion);
        });
    }
}
