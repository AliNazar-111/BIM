using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Common;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Round 177: each element's base quantities by IFC4 ADD2 TC1's quantity set templates, measured from the model and written to IFC.</summary>
public class BaseQuantitiesTests
{
    /// <summary>A room 10 m by 8 m to the middle of its outside walls, 3 m high: a door and a window in its front wall, a floor with a 1 m by 2 m hole, a ceiling, a duopitch roof over it.</summary>
    private static (BimDocument Document, Wall Front, Door Door, Window Window, Floor Floor, Roof Roof, Room Room) Box()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var exterior = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) };
        for (var i = 0; i < 4; i++)
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = exterior.Id, LevelId = ground.Id, UnconnectedHeight = 3000 });
        var front = document.Walls.First();
        front.Mark = "FRONT";
        var door = new Door { HostWallId = front.Id, TypeId = document.TypesOf<DoorType>().First().Id, DistanceAlongWall = 3000, LevelId = ground.Id };
        var window = new Window { HostWallId = front.Id, TypeId = document.TypesOf<WindowType>().First().Id, DistanceAlongWall = 7000, SillHeight = 900, LevelId = ground.Id };
        document.Add(door);
        document.Add(window);

        var floor = new Floor { TypeId = document.TypesOf<FloorType>().First().Id, LevelId = ground.Id };
        floor.SetBoundary(corners);
        floor.SetHoles(new[] { new[] { new Point2D(2000, 2000), new Point2D(3000, 2000), new Point2D(3000, 4000), new Point2D(2000, 4000) } });
        document.Add(floor);

        var roof = new Roof { TypeId = document.TypesOf<RoofType>().First().Id, LevelId = first.Id };
        roof.SetBoundary(corners);
        roof.SetEdges(new[] { new RoofEdge { DefinesSlope = true, SlopeDegrees = 30 }, new RoofEdge(), new RoofEdge { DefinesSlope = true, SlopeDegrees = 30 }, new RoofEdge() });
        document.Add(roof);

        var room = new Room { Location = new Point2D(6000, 6000), LevelId = ground.Id, Name = "Hall", UpperLimitOffset = 2700 };
        document.Add(room);
        return (document, front, door, window, floor, roof, room);
    }

    private static (double W, double H) Size(BimDocument document, Opening opening)
    {
        var type = document.FindType<OpeningType>(opening.TypeId);
        return (opening.WidthOf(type), opening.HeightOf(type));
    }

    [Fact]
    public void AWallIsMeasuredGrossAndNetOfWhatIsInIt()
    {
        // 10 m by 3 m on elevation, 30 m², less the door and the window; its volume through its thickness, the net share of it
        // as its net side is of its gross; its footprint its length by its thickness; its weight its layers' densities through it.
        var (document, front, door, window, _, _, _) = Box();
        var type = document.GetWallType(front)!;
        var t = type.Width;
        var (dw, dh) = Size(document, door);
        var (ww, wh) = Size(document, window);
        var set = BaseQuantities.Of(document, front)!;
        Assert.Equal("Qto_WallBaseQuantities", set.Name);
        Assert.Equal((10000.0, t, 3000.0), (set["Length"]!.Value, set["Width"]!.Value, set["Height"]!.Value));
        Assert.Equal(10000 * t, set["GrossFootprintArea"]!.Value, 3);
        Assert.Equal(30e6, set["GrossSideArea"]!.Value, 3);
        Assert.Equal(30e6 - dw * dh - ww * wh, set["NetSideArea"]!.Value, 3);
        Assert.Equal(30e6 * t, set["GrossVolume"]!.Value, 0);
        Assert.Equal((30e6 - dw * dh - ww * wh) * t, set["NetVolume"]!.Value, 0);

        var density = type.Structure.Layers.Sum(layer => layer.Thickness * (document.FindMaterial(layer.MaterialId)?.Density ?? 0)) / t;
        Assert.True(density > 0);
        Assert.Equal(30e6 * t / 1e9 * density, set["GrossWeight"]!.Value, 6);
    }

    [Fact]
    public void ASlabARoofAndADoorAreMeasuredByTheirOwnSets()
    {
        var (document, front, door, _, floor, roof, _) = Box();

        // The floor: 10 m by 8 m, 80 m², 78 m² net of its 1 m by 2 m hole; 36 m round; its volumes through its thickness.
        var slab = BaseQuantities.Of(document, floor)!;
        var t = document.FindType<SlabType>(floor.TypeId)!.Thickness;
        Assert.Equal("Qto_SlabBaseQuantities", slab.Name);
        Assert.Equal((t, 10000.0, 8000.0, 36000.0), (slab["Width"]!.Value, slab["Length"]!.Value, slab["Depth"]!.Value, slab["Perimeter"]!.Value));
        Assert.Equal((80e6, 78e6), (slab["GrossArea"]!.Value, slab["NetArea"]!.Value));
        Assert.Equal((80e6 * t, 78e6 * t), (slab["GrossVolume"]!.Value, slab["NetVolume"]!.Value));

        // The roof: two slopes at 30° over 80 m², each face its plan by 1 / cos 30°: 80 / 0.866025 = 92.376 m² outside; 80 m² on plan.
        var top = BaseQuantities.Of(document, roof)!;
        Assert.Equal("Qto_RoofBaseQuantities", top.Name);
        Assert.Equal(80e6 / Math.Cos(Math.PI / 6), top["GrossArea"]!.Value, tolerance: 100);
        Assert.Equal(80e6, top["ProjectedArea"]!.Value, 0);

        // The door: its lining's width and height, their perimeter 2(w + h) and area w x h; the hole it stands in through the wall.
        var (w, h) = Size(document, door);
        var lining = BaseQuantities.Of(document, door)!;
        Assert.Equal(("Qto_DoorBaseQuantities", w, h, 2 * (w + h), w * h), (lining.Name, lining["Width"]!.Value, lining["Height"]!.Value, lining["Perimeter"]!.Value, lining["Area"]!.Value));
        var hole = BaseQuantities.Void(document, door);
        var depth = document.GetWallType(front)!.Width;
        Assert.Equal((depth, w * h * depth), (hole["Depth"]!.Value, hole["Volume"]!.Value));
    }

    [Fact]
    public void ARoomIsMeasuredInsideItsWallsItsDoorsOutOfItsPerimeter()
    {
        // Inside walls t thick: (10 - t) by (8 - t), 2.7 m high; its perimeter at the floor less the door's width; its walls' area that
        // perimeter by 2.7 m less the door and window; its volume its floor by its height.
        var (document, front, door, window, _, _, room) = Box();
        var t = document.GetWallType(front)!.Width;
        var (dw, dh) = Size(document, door);
        var (ww, wh) = Size(document, window);
        var space = BaseQuantities.Of(document, room)!;
        var perimeter = 2 * ((10000 - t) + (8000 - t));
        Assert.Equal("Qto_SpaceBaseQuantities", space.Name);
        Assert.Equal(2700, space["Height"]!.Value, 6);
        Assert.Equal(perimeter, space["GrossPerimeter"]!.Value, 3);
        Assert.Equal(perimeter - dw, space["NetPerimeter"]!.Value, 3);
        Assert.Equal((10000 - t) * (8000 - t), space["GrossFloorArea"]!.Value, 0);
        Assert.Equal(perimeter * 2700, space["GrossWallArea"]!.Value, 0);
        Assert.Equal(perimeter * 2700 - dw * Math.Min(dh, 2700) - ww * Math.Min(wh, 2700), space["NetWallArea"]!.Value, 0);
        Assert.Equal((10000 - t) * (8000 - t) * 2700, space["GrossVolume"]!.Value, 0);
    }

    [Fact]
    public void AMeshHoldsWhatItsTrianglesEncloseByTheDivergenceTheorem()
    {
        // A wall standing alone, 5 m by 3 m by its thickness: its 3D body holds 5000 x 3000 x t.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(each => each.Function == WallFunction.Exterior);
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(5000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        Assert.Equal(5000 * 3000 * type.Width, BaseQuantities.Volume(ModelMeshBuilder.BuildWall(document, wall)), tolerance: 1000);
    }

    private static IIfcElementQuantity Qto(IModel model, IIfcObject on, string name) =>
        model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(on))
            .Select(relation => (object)relation.RelatingPropertyDefinition).OfType<IIfcElementQuantity>().Single(set => set.Name == name);

    [Fact]
    public void Ifc4AndIfc2x3CarryThemInTheirUnits()
    {
        var (document, front, door, _, _, _, _) = Box();
        var (w, h) = Size(document, door);
        var wallQuantities = BaseQuantities.Of(document, front)!;
        using (var model = IfcExport.Build(document))
        {
            var wall = model.Instances.OfType<IIfcWall>().Single(each => each.Tag == "FRONT");
            var set = Qto(model, wall, "Qto_WallBaseQuantities");
            Assert.Equal(Math.Round(wallQuantities["NetSideArea"]!.Value / 1e6, 3), (double)set.Quantities.OfType<IIfcQuantityArea>().Single(q => q.Name == "NetSideArea").AreaValue, 3);
            Assert.Equal(10000, (double)set.Quantities.OfType<IIfcQuantityLength>().Single(q => q.Name == "Length").LengthValue, 1);
            Assert.Contains(set.Quantities, q => q is IIfcQuantityWeight { Name: var name } && name == "GrossWeight");

            var ifcDoor = model.Instances.OfType<IIfcDoor>().Single();
            Assert.Equal(w * h / 1e6, (double)Qto(model, ifcDoor, "Qto_DoorBaseQuantities").Quantities.OfType<IIfcQuantityArea>().Single().AreaValue, 4);
            var opening = model.Instances.OfType<IIfcRelFillsElement>().Single(fill => fill.RelatedBuildingElement == ifcDoor).RelatingOpeningElement;
            Assert.Equal(w, (double)Qto(model, opening, "Qto_OpeningElementBaseQuantities").Quantities.OfType<IIfcQuantityLength>().Single(q => q.Name == "Width").LengthValue, 1);

            Assert.NotNull(Qto(model, model.Instances.OfType<IIfcSlab>().Single(each => each.PredefinedType == IfcSlabTypeEnum.FLOOR), "Qto_SlabBaseQuantities"));
            Assert.NotNull(Qto(model, model.Instances.OfType<IIfcRoof>().Single(), "Qto_RoofBaseQuantities"));
            Assert.NotNull(Qto(model, model.Instances.OfType<IIfcSpace>().Single(), "Qto_SpaceBaseQuantities"));
        }

        using (var model = Ifc2x3Export.Build(document))
        {
            var wall = model.Instances.OfType<IIfcWall>().Single(each => each.Name != null && model.Instances.OfType<IIfcRelVoidsElement>().Any(v => v.RelatingBuildingElement == each));
            var set = Qto(model, wall, "BaseQuantities");
            Assert.Equal(Math.Round(wallQuantities["GrossSideArea"]!.Value / 1e6, 4), (double)set.Quantities.OfType<IIfcQuantityArea>().Single(q => q.Name == "GrossSideArea").AreaValue, 4);
        }
    }
}
