using System.Diagnostics;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Ifc4.ProductExtension;
using Xbim.Ifc4.QuantityResource;

namespace BIMDesigner.Tests;

/// <summary>
/// A big model measured and exported in seconds, not minutes: a storey's outline found once rather than traced again from every wall
/// inside it, and the building's footprint merged without trying each piece against every other - with the same areas as before.
/// </summary>
public class BigModelTests
{
    private static WallType Outside(BimDocument document) => document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");

    private static void Line(BimDocument document, WallType type, Point2D from, Point2D to) =>
        document.Add(new Wall { Start = from, End = to, TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });

    /// <summary>A grid of square cells, 4 m each way, every wall the 330 mm outside wall.</summary>
    private static BimDocument Grid(int cells)
    {
        var document = BimDocument.CreateDefault();
        var type = Outside(document);
        for (var row = 0; row <= cells; row++)
        for (var col = 0; col < cells; col++)
        {
            Line(document, type, new Point2D(col * 4000, row * 4000), new Point2D((col + 1) * 4000, row * 4000));
            Line(document, type, new Point2D(row * 4000, col * 4000), new Point2D(row * 4000, (col + 1) * 4000));
        }

        return document;
    }

    [Fact]
    public void AGridOf840WallsIsMeasuredInSecondsToTheSameAreas()
    {
        var document = Grid(20);
        var w = Outside(document).Width;
        var outside = (80000 + w) * (80000 + w);

        // It took over three minutes to find the storey's outline, and eight seconds to merge the footprint.
        var clock = Stopwatch.StartNew();
        var storey = BuildingStoreys.Figures(document, document.Levels[0]);
        var footprint = PropertyLines.Footprint(document);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 60);

        Assert.Equal(outside, storey.GrossArea, 0);
        Assert.Equal(outside, AreaPlans.Measure(document, document.Levels[0].Id, AreaScheme.GrossExternal).Area, 0);
        Assert.Equal(outside, footprint, 0);
    }

    [Fact]
    public void AGridOf840WallsIsExportedAsIfcInSecondsWithItsStoreysArea()
    {
        var document = Grid(20);
        var w = Outside(document).Width;

        // It took three and a half minutes, most of it measuring each storey twice over.
        var clock = Stopwatch.StartNew();
        using var model = IfcExport.Build(document);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 90);

        var ground = model.Instances.OfType<IfcBuildingStorey>().Single(storey => storey.Name == document.Levels[0].Name);
        var area = model.Instances.OfType<Xbim.Ifc4.Kernel.IfcRelDefinesByProperties>()
            .Where(relation => relation.RelatedObjects.Contains(ground))
            .Select(relation => relation.RelatingPropertyDefinition).OfType<IfcElementQuantity>()
            .Single(set => set.Name == "Qto_BuildingStoreyBaseQuantities")
            .Quantities.OfType<IfcQuantityArea>().Single(quantity => quantity.Name == "GrossFloorArea");
        Assert.Equal((80000 + w) * (80000 + w) / 1e6, (double)area.AreaValue.Value, 3);
    }

    [Fact]
    public void BuildingsFoundFromWallsInsideOthersAndFromOutsideAreAllMeasured()
    {
        // Partitions of the first building put in before any outside wall; a second building to the north of it, over the same
        // stretch, whose walls come next; then the first's outside walls. Each building found, and each once.
        var document = BimDocument.CreateDefault();
        var type = Outside(document);
        var partition = document.TypesOf<WallType>().First(each => each.Name.StartsWith("Interior - Partition"));
        foreach (var x in new[] { 3000.0, 6000.0 })
            document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, 8000), TypeId = partition.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        Point2D[] north = [new(2000, 14000), new(9000, 14000), new(9000, 20000), new(2000, 20000)];
        for (var i = 0; i < 4; i++) Line(document, type, north[i], north[(i + 1) % 4]);
        Point2D[] south = [new(0, 0), new(10000, 0), new(10000, 8000), new(0, 8000)];
        for (var i = 0; i < 4; i++) Line(document, type, south[i], south[(i + 1) % 4]);

        var w = type.Width;
        var gea = AreaPlans.Measure(document, document.Levels[0].Id, AreaScheme.GrossExternal);
        Assert.Equal(2, gea.Outlines.Count);
        Assert.Equal((10000 + w) * (8000 + w) + (7000 + w) * (6000 + w), gea.Area, 0);
        Assert.Equal(gea.Area, PropertyLines.Footprint(document), 0);
    }
}
