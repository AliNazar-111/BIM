using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;

namespace BIMDesigner.Tests;

/// <summary>
/// Footings under the floors laid over them (round 253): a ground floor's slab and what it is laid on go over a footing, not through it -
/// so a footing under a floor is fitted with its top no higher than the floor's underside, its steps up a slope stop short of it, and one
/// set higher by hand is said to stand up into it.
/// </summary>
public class FootingsUnderFloorsTests
{
    /// <summary>
    /// A house 10 x 8 m on the walls' middle lines, of 200 block walls carrying, one across it at x = 5,000; ground of no clay shrinkage, so
    /// a footing's underside is asked 450 under the ground; a 600 x 225 strip type and a 1,000 square pad 300 thick. And a 250 ground floor -
    /// "Floor - Screed on Slab 250mm", its underside 250 below the level - over the walls' middle lines, or inset from them by so much.
    /// </summary>
    private static (BimDocument Document, List<Wall> Walls, FootingType Strip, FootingType Pad) House(double? inset = 0)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.ClayShrinkage = ClayShrinkage.None;
        var ground = document.Levels[0];
        var block = document.Materials.First(material => material.Name == "Concrete Block");
        var type = new WallType("Block 200", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, block.Id, 200))) { Function = WallFunction.Exterior };
        document.AddType(type);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = ground.Id, UnconnectedHeight = 2500, StructuralUsage = StructuralUsage.Bearing }).ToList();
        walls.Add(new Wall { Start = new Point2D(5000, 0), End = new Point2D(5000, 8000), TypeId = type.Id, LevelId = ground.Id, UnconnectedHeight = 2500, StructuralUsage = StructuralUsage.Bearing });
        foreach (var wall in walls) document.Add(wall);
        var strip = new FootingType("Strip 600", FootingKind.Strip) { Width = 600, Thickness = 225 };
        var pad = new FootingType("Pad 1000", FootingKind.Pad) { Width = 1000, Length = 1000, Thickness = 300 };
        document.AddType(strip);
        document.AddType(pad);
        if (inset is { } by)
        {
            var floor = new Floor { TypeId = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm").Id, LevelId = ground.Id };
            floor.SetBoundary(new[] { new Point2D(by, by), new Point2D(10000 - by, by), new Point2D(10000 - by, 8000 - by), new Point2D(by, 8000 - by) });
            document.Add(floor);
        }

        return (document, walls, strip, pad);
    }

    private static IReadOnlyList<(string Said, string Rule)> Problems(BimDocument document, Element footing) =>
        StructureRules.Problems(document, footing, document.ProjectInformation.ClearanceStandard);

    [Fact]
    public void AFootingUnderAFloorGoesDownSoTheFloorsSlabGoesOverIt()
    {
        // With no floor, the wall across goes 450 down, as the rules ask. Under the floor, its underside 250 down, a 225 footing's top is to
        // be under that: its underside 475 down at the least, 500 in 50s.
        var (bare, bareWalls, bareStrip, _) = House(inset: null);
        Assert.Equal(450, Footings.Fit(bare, bareWalls[4], bareStrip).Depth);

        var (document, walls, strip, _) = House();
        var across = Footings.Fit(document, walls[4], strip);
        document.Add(across);
        Assert.Equal(500, across.Depth);
        Assert.Equal(-475, Footings.HighestUnderside(document, across, strip)!.Value, 6);
        Assert.Equal(0, Footings.AboveFloorUnder(document, across));
        Assert.Empty(Problems(document, across));

        // Set 450 by hand, its top stands 25 up into the floor's build-up - said, and that it is to go deeper.
        across.Depth = 450;
        Assert.Equal(25, Footings.AboveFloorUnder(document, across), 6);
        var problem = Assert.Single(Problems(document, across));
        Assert.Equal("its top stands 25 up above the underside of the floor over it.", problem.Said);
        Assert.Contains("it is to go deeper", problem.Rule);

        // An outside wall's footing, the floor over the half of it inside, goes down as far.
        Assert.Equal(500, Footings.Fit(document, walls[0], strip).Depth);
    }

    [Fact]
    public void AFloorReachingOnlyToAFootingsEdgeIsNotOverIt()
    {
        // The floor stopping at the outside walls' inside faces, 100 in: the 600 footings stand 200 in past them, so the floor is over them.
        var (faces, facesWalls, facesStrip, _) = House(inset: 100);
        Assert.Equal(500, Footings.Fit(faces, facesWalls[0], facesStrip).Depth);

        // Stopping at the footings' inside edges, 300 in: over none of them, so the outside walls' go 450 down - the wall across, under it, 500.
        var (edge, edgeWalls, edgeStrip, _) = House(inset: 300);
        Assert.Equal(450, Footings.Fit(edge, edgeWalls[0], edgeStrip).Depth);
        Assert.Null(Footings.HighestUnderside(edge, Footings.Fit(edge, edgeWalls[0], edgeStrip), edgeStrip));
        Assert.Equal(500, Footings.Fit(edge, edgeWalls[4], edgeStrip).Depth);
    }

    [Fact]
    public void AStripFootingsStepsUpASlopeStopShortOfTheFloorOverIt()
    {
        // The ground rising 1 in 10 along the south wall, 400 under the level at x = 0, up to it at x = 4,000 and on above it. Its footing
        // fitted from the lowest ground, 430 down at its end 300 past the corner - 900 under the level - and stepped up in 75s as the ground rises.
        static (BimDocument, WallFooting) Sloped(double? inset)
        {
            var (document, walls, strip, _) = House(inset);
            var surface = new Toposurface { LevelId = document.Levels[0].Id };
            var points = new List<Point3D>();
            for (var x = -8000.0; x <= 18000; x += 2000)
            for (var y = -8000.0; y <= 16000; y += 2000)
                points.Add(new Point3D(x, y, x * 0.1 - 400));
            surface.SetPoints(points);
            document.Add(surface);
            var footing = Footings.Fit(document, walls[0], strip);
            document.Add(footing);
            return (document, footing);
        }

        // With no floor, it climbs to 450 under the level - where the ground stands above it, the ground inside is taken at the level: 6 steps.
        var (bare, bareFooting) = Sloped(null);
        Assert.Equal(900, bareFooting.Depth);
        Assert.Equal(-450, Footings.Runs(bare, bareFooting).Max(run => run.Bottom), 6);

        // Under the floor, it stops a step short: 525 down, its top 300 down, under the floor's 250 - and nothing said of it.
        var (document, footing) = Sloped(0);
        Assert.Equal(900, footing.Depth);
        var runs = Footings.Runs(document, footing);
        Assert.Equal(-525, runs.Max(run => run.Bottom), 6);
        Assert.True(runs.Count >= 3);
        Assert.Equal(0, Footings.AboveFloorUnder(document, footing));
        Assert.DoesNotContain(Problems(document, footing), problem => problem.Said.Contains("floor over it"));
    }

    [Fact]
    public void APadUnderAFloorGoesDownSoTheFloorsSlabGoesOverItToo()
    {
        // A pad on its own in the middle of the floor, 300 thick: under the floor's 250, its underside 550 down at the least.
        var (document, _, _, padType) = House();
        var pad = new PadFooting { LevelId = document.Levels[0].Id, Location = new Point2D(2500, 4000), TypeId = padType.Id };
        Assert.Equal(550, Footings.DepthFor(document, pad, padType));
        pad.Depth = 550;
        document.Add(pad);
        Assert.DoesNotContain(Problems(document, pad), problem => problem.Said.Contains("floor over it"));

        pad.Depth = 450;
        Assert.Contains(Problems(document, pad), problem => problem.Said == "its top stands 100 up above the underside of the floor over it.");

        // Out in the garden, under no floor, 450 is enough.
        var garden = new PadFooting { LevelId = document.Levels[0].Id, Location = new Point2D(15000, 4000), TypeId = padType.Id };
        Assert.Equal(450, Footings.DepthFor(document, garden, padType));
    }
}
