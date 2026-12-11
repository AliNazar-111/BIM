using BIMDesigner.Core.Annotation;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Rendering;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>Round 227: where each plan view cuts, set view by view, and reflected ceiling plans - what they show, their grids and their labels.</summary>
public class CeilingPlanTests
{
    private static readonly Point2D[] Room3000By2400 = { new(0, 0), new(3000, 0), new(3000, 2400), new(0, 2400) };

    private static Ceiling AddCeiling(BimDocument document, string type, IEnumerable<Point2D> outline, double heightOffset = 2400)
    {
        var ceiling = new Ceiling { TypeId = document.TypesOf<CeilingType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, HeightOffset = heightOffset };
        ceiling.SetBoundary(outline);
        document.Add(ceiling);
        return ceiling;
    }

    [Theory]
    // 2400 wide: a line on the middle leaves whole tiles at the edges - lines at 600, 1200 and 1800.
    [InlineData(0, 2400, 600, new[] { 600.0, 1200, 1800 })]
    // 3000 wide: a line on the middle leaves 300 at each edge, half a tile - so it stays there.
    [InlineData(0, 3000, 600, new[] { 300.0, 900, 1500, 2100, 2700 })]
    // 2700 wide: a line on the middle would leave 150 at each edge; a tile centred instead leaves 450.
    [InlineData(0, 2700, 600, new[] { 450.0, 1050, 1650, 2250 })]
    // From anywhere: the same, moved.
    [InlineData(1000, 3700, 600, new[] { 1450.0, 2050, 2650, 3250 })]
    // Narrower than a tile: none.
    [InlineData(0, 500, 600, new double[0])]
    public void AGridIsSetOutFromTheMiddleSoTheEdgeTilesAreAtLeastHalfATile(double from, double to, double module, double[] expected)
    {
        var lines = CeilingPlans.SetOut(from, to, module);
        Assert.Equal(expected.Length, lines.Count);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], lines[i], 6);
    }

    [Fact]
    public void ATiledCeilingIsGriddedAt600AndStoppedAtItsHoles()
    {
        var document = BimDocument.CreateDefault();

        // The library's mineral fibre tile: 576 square in a 24 tee - a 600 grid - not a 300 floor tile.
        var tile = document.Materials.Single(material => material.Name == "Mineral Fibre Ceiling Tile");
        Assert.Equal((SurfacePattern.Tiles, 576.0, 576.0, 24.0), (tile.Pattern, tile.UnitLength, tile.UnitHeight, tile.JointWidth));
        Assert.Equal(300, document.Materials.Single(material => material.Name == "Ceramic Tile, White Gloss").UnitLength);

        var ceiling = AddCeiling(document, "Ceiling - Acoustic Mineral Fibre Tile 15mm", Room3000By2400);
        Assert.Equal((600.0, 600.0), CeilingPlans.Module(document, ceiling));

        // Five lines across it at 300 to 2700, 2400 long; three along it at 600 to 1800, 3000 long.
        var lines = CeilingPlans.GridLines(document, ceiling);
        Assert.Equal(8, lines.Count);
        Assert.Equal(5 * 2400 + 3 * 3000, lines.Sum(line => line.From.DistanceTo(line.To)), 6);
        Assert.Equal(new[] { 300.0, 900, 1500, 2100, 2700 }, lines.Where(line => Math.Abs(line.From.X - line.To.X) < 1e-6).Select(line => Math.Round(line.From.X, 6)).OrderBy(x => x));

        // A 600 hole in the middle, 1200 to 1800 by 900 to 1500: the line at x 1500 and the line at y 1200 each broken across it.
        ceiling.SetHoles(new[] { new[] { new Point2D(1200, 900), new Point2D(1800, 900), new Point2D(1800, 1500), new Point2D(1200, 1500) } });
        lines = CeilingPlans.GridLines(document, ceiling);
        Assert.Equal(10, lines.Count);
        Assert.Equal(21000 - 600 - 600, lines.Sum(line => line.From.DistanceTo(line.To)), 6);

        // Plasterboard is not tiled: no grid.
        var plain = AddCeiling(document, "Ceiling - Plasterboard 25mm", Room3000By2400);
        Assert.Null(CeilingPlans.Module(document, plain));
        Assert.Empty(CeilingPlans.GridLines(document, plain));
    }

    [Fact]
    public void ACeilingIsLabelledWithItsMarkAndTheHeightOfItsUnderside()
    {
        var document = BimDocument.CreateDefault();

        // Hung from 2400, 15 thick: its underside 2385 over the floor.
        var ceiling = AddCeiling(document, "Ceiling - Acoustic Mineral Fibre Tile 15mm", Room3000By2400);
        Assert.Equal(2385, CeilingPlans.HeightOf(document, ceiling), 6);
        Assert.Equal("C4 2385 AFFL", CeilingPlans.Label(document, ceiling));

        document.FindType<CeilingType>(ceiling.TypeId)!.TypeMark = string.Empty;
        Assert.Equal("2385 AFFL", CeilingPlans.Label(document, ceiling));
    }

    [Fact]
    public void ACeilingPlanIsTheStoreysOwnViewTitledByItsLevel()
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var view = CeilingPlans.View(ground.Id);

        Assert.True(CeilingPlans.Is(view));
        Assert.False(CeilingPlans.Is(ViewReference.FloorPlan(ground.Id)));
        Assert.Null(AreaPlans.Of(view));
        Assert.Equal(BIMDesigner.Core.Mep.Discipline.Architectural, BIMDesigner.Core.Mep.ServicesPlans.Of(view));
        Assert.True(view.ExistsIn(document));
        Assert.Equal("Ground Floor Ceiling Plan", view.TitleIn(document));
        Assert.Equal(ViewRanges.CeilingPlanCut, ViewRanges.CutOf(document, view));
        Assert.Equal(ViewRanges.FloorPlanCut, ViewRanges.CutOf(document, ViewReference.FloorPlan(ground.Id)));
    }

    [Fact]
    public void ACeilingPlanShowsWhatIsSeenLookingUpFromItsCut()
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var exterior = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior);

        var ceiling = AddCeiling(document, "Ceiling - Acoustic Mineral Fibre Tile 15mm", Room3000By2400);
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First().Id, LevelId = ground };
        floor.SetBoundary(Room3000By2400);
        document.Add(floor);
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(3000, 0), TypeId = exterior.Id, LevelId = ground, UnconnectedHeight = 3000 };
        var dwarf = new Wall { Start = new Point2D(0, 1200), End = new Point2D(1500, 1200), TypeId = exterior.Id, LevelId = ground, UnconnectedHeight = 1000 };
        document.Add(wall);
        document.Add(dwarf);

        ComponentType Type(string name, BuiltInCategory category, ComponentForm form, double height)
        {
            var type = new ComponentType(name, category, form, 600, 600, height);
            document.AddType(type);
            return type;
        }

        Component Put(ComponentType type, double elevation = 0)
        {
            var component = new Component { TypeId = type.Id, LevelId = ground, Location = new Point2D(1500, 1200), Elevation = elevation };
            document.Add(component);
            return component;
        }

        var desk = Put(Type("Desk", BuiltInCategory.Furniture, ComponentForm.Desk, 750));
        var cupboard = Put(Type("Tall Cupboard", BuiltInCategory.Casework, ComponentForm.Box, 2400));
        var light = Put(Type("Ceiling Light", BuiltInCategory.LightingFixtures, ComponentForm.CeilingLight, 100), 2300);
        var sign = Put(Type("Exit Sign", BuiltInCategory.LightingFixtures, ComponentForm.ExitSign, 200), 2350);
        var tree = Put(Type("Tree", BuiltInCategory.Planting, ComponentForm.Box, 6000));
        var stair = new Stair { TypeId = document.TypesOf<StairType>().First().Id, LevelId = ground, TopLevelId = document.Levels[1].Id, Start = new Point2D(5000, 0), Angle = 90, Width = 1000 };
        document.Add(stair);
        var room = new Room { Location = new Point2D(1500, 1200), LevelId = ground, Name = "Office" };
        document.Add(room);
        var note = new TextNote { LevelId = ground, Position = new Point2D(100, 100), Text = "Tiles" };
        document.Add(note);

        var reflected = document.ViewSettings.FilterFor(document, CeilingPlans.View(ground));
        Assert.True(reflected(ceiling));
        Assert.True(reflected(wall));
        Assert.True(reflected(cupboard));
        Assert.True(reflected(light));
        Assert.True(reflected(sign));
        Assert.True(reflected(room));
        Assert.True(reflected(note));
        Assert.False(reflected(floor));
        Assert.False(reflected(dwarf));
        Assert.False(reflected(desk));
        Assert.False(reflected(tree));
        Assert.False(reflected(stair));

        // Cut higher, at 2450: the 2400 cupboard is under it now, and left out.
        new SetCutHeightCommand(document, CeilingPlans.View(ground), 2450).Redo();
        Assert.False(document.ViewSettings.FilterFor(document, CeilingPlans.View(ground))(cupboard));

        // The floor plan shows it all, as it did.
        var plan = document.ViewSettings.FilterFor(document, ViewReference.FloorPlan(ground));
        Assert.All(new Element[] { ceiling, floor, wall, dwarf, desk, cupboard, light, stair }, element => Assert.True(plan(element)));

        // A callout on the ceiling plan is cut where it is, and shows what it does.
        var callout = new Callout { Parent = CeilingPlans.View(ground), Name = "Bulkhead", Region = new BoundingBox2D(-500, -500, 1500, 1500) };
        document.Add(callout);
        var detail = Callouts.Reference(callout);
        Assert.Equal(2450, ViewRanges.CutOf(document, detail));
        Assert.False(document.ViewSettings.FilterFor(document, detail)(desk));
        Assert.True(document.ViewSettings.FilterFor(document, detail)(light));
    }

    [Theory]
    // A door, 0 to 2100: cut at 1200; under a ceiling plan's 2300, not - nor at 2100 exactly, its head.
    [InlineData(0, 2100, 1200, OpeningCut.Cut)]
    [InlineData(0, 2100, 2300, OpeningCut.Below)]
    [InlineData(0, 2100, 2100, OpeningCut.Below)]
    // A high window, 1500 to 1950: over a floor plan's cut, and at its sill within a millimetre.
    [InlineData(1500, 450, 1200, OpeningCut.Above)]
    [InlineData(1500, 450, 1500.5, OpeningCut.Above)]
    [InlineData(1500, 450, 1800, OpeningCut.Cut)]
    public void AnOpeningIsCutOnlyWhereThePlanGoesThroughIt(double sill, double height, double cut, OpeningCut expected) =>
        Assert.Equal(expected, ViewRanges.Classify(sill, height, cut));

    [Fact]
    public void AWallIsCutSolidOverADoorAndUnderAHighWindowTheCutMisses()
    {
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var type = document.TypesOf<WallType>().First(each => each.Function == WallFunction.Exterior);
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(10000, 0), TypeId = type.Id, LevelId = ground, UnconnectedHeight = 3000 };
        document.Add(wall);

        // A 900 x 2100 door at 3000, 2550 to 3450; a 1200 x 450 window at 7000, 6400 to 7600, its sill at 1500.
        var high = new WindowType("High Level - 1200 x 450", 1200, 450);
        document.AddType(high);
        document.Add(new Door { HostWallId = wall.Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == "Single - 900 x 2100").Id, DistanceAlongWall = 3000, LevelId = ground });
        document.Add(new Window { HostWallId = wall.Id, TypeId = high.Id, DistanceAlongWall = 7000, SillHeight = 1500, LevelId = ground });

        static (double, double)[] Rounded(IEnumerable<(double From, double To)> runs) => runs.Select(run => (Math.Round(run.From, 6), Math.Round(run.To, 6))).ToArray();

        // As built, open at both.
        Assert.Equal(new[] { (0.0, 2550.0), (3450.0, 6400.0), (7600.0, 10000.0) }, Rounded(WallOpenings.GetSolidRuns(document, wall)));

        // A floor plan's 1200 goes through the door, under the window: the wall is whole under it.
        Assert.Equal(new[] { (0.0, 2550.0), (3450.0, 10000.0) }, Rounded(WallOpenings.GetSolidRuns(document, wall, 1200)));
        Assert.Equal(2, WallSlices.InPlan(document, wall, type, 1200).Count);
        Assert.False(WallOpenings.CutsEveryOpening(document, wall, 1200));

        // Cut at 1800, through both.
        Assert.Equal(3, WallSlices.InPlan(document, wall, type, 1800).Count);
        Assert.True(WallOpenings.CutsEveryOpening(document, wall, 1800));

        // A ceiling plan's 2300, over both: the wall cut whole, end to end.
        var whole = Assert.Single(WallSlices.InPlan(document, wall, type, 2300));
        Assert.Equal((0.0, 10000.0), (Math.Round(whole.From, 6), Math.Round(whole.To, 6)));
    }

    [Fact]
    public void ACutHeightIsSetViewByViewUndoneRefusedOutsideTheStoreyAndKept()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var plan = ViewReference.FloorPlan(ground.Id);
        var ceilings = CeilingPlans.View(ground.Id);

        var raise = new SetCutHeightCommand(document, plan, 1500);
        raise.Redo();
        Assert.Equal(1500, ViewRanges.CutOf(document, plan));
        Assert.Equal(ground.Elevation + 1500, ViewRanges.CutElevationOf(document, plan));

        // The first floor's plan and the ground floor's ceiling plan are their own views: cut where they were.
        Assert.Equal(1200, ViewRanges.CutOf(document, ViewReference.FloorPlan(first.Id)));
        Assert.Equal(2300, ViewRanges.CutOf(document, ceilings));
        raise.Undo();
        Assert.Null(document.ViewSettings.CutHeightSet(plan));
        Assert.Equal(1200, ViewRanges.CutOf(document, plan));

        // Set to its default, nothing is kept.
        new SetCutHeightCommand(document, plan, 1200).Redo();
        Assert.Null(document.ViewSettings.CutHeightSet(plan));

        // At least 100 over the floor, and under the first floor 3000 over it; the top storey has no ceiling over it to stay under.
        Assert.Equal("A plan is cut at least 100 mm over its floor.", ViewRanges.Refusal(document, plan, 50));
        Assert.Equal("Ground Floor is cut under First Floor, less than 3000 mm over its floor.", ViewRanges.Refusal(document, plan, 3000));
        Assert.Null(ViewRanges.Refusal(document, plan, 2999));
        Assert.Null(ViewRanges.Refusal(document, ViewReference.FloorPlan(document.Levels.OrderBy(level => level.Elevation).Last().Id), 5000));
        Assert.Throws<ArgumentException>(() => new SetCutHeightCommand(document, plan, 3200));
        Assert.Equal("Only a plan is cut at a height.", ViewRanges.Refusal(document, ViewReference.Model3D, 1200));

        // Set on a callout, it is the plan's.
        var callout = new Callout { Parent = plan, Name = "Corner", Region = new BoundingBox2D(-500, -500, 1500, 1500) };
        document.Add(callout);
        new SetCutHeightCommand(document, Callouts.Reference(callout), 900).Redo();
        Assert.Equal(900, document.ViewSettings.CutHeightSet(plan));

        // Saved and opened again, each plan's cut is where it was set.
        new SetCutHeightCommand(document, ceilings, 2250).Redo();
        var opened = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.Equal(900, opened.ViewSettings.CutHeightSet(plan));
        Assert.Equal(2250, opened.ViewSettings.CutHeightSet(ceilings));
        Assert.Null(opened.ViewSettings.CutHeightSet(ViewReference.FloorPlan(first.Id)));
        Assert.Empty(opened.NewerFields);
    }

    [Fact]
    public void AFileFromBeforeHasItsCeilingTilesSetOutOnTheirGridOnce()
    {
        var document = BimDocument.CreateDefault();
        var tile = document.Materials.Single(material => material.Name == "Mineral Fibre Ceiling Tile");

        // As round 226 saved it: laid as 300 floor tiles.
        tile.Finish = SurfacePatterns.Standard(SurfacePattern.Tiles, tile.SurfaceColour, 0.04);
        var json = ProjectFile.ToJson(document);
        Assert.Contains($"\"libraryEdition\": {ProjectFile.CurrentLibraryEdition},", json);

        var older = ProjectFile.FromJson(json.Replace($"\"libraryEdition\": {ProjectFile.CurrentLibraryEdition},", "\"libraryEdition\": 1,"));
        var regridded = older.Materials.Single(material => material.Name == "Mineral Fibre Ceiling Tile");
        Assert.Equal((576.0, 576.0, 24.0, 0.04), (regridded.UnitLength, regridded.UnitHeight, regridded.JointWidth, regridded.Reflectance));

        // Saved since, laid as its user laid it: left so.
        Assert.Equal(300, ProjectFile.FromJson(json).Materials.Single(material => material.Name == "Mineral Fibre Ceiling Tile").UnitLength);
    }
}
