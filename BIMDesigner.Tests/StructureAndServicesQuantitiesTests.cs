using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Common;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Round 178: base quantities of the structure - columns, beams, footings, piles, bars - and of the services' pipes and ducts.</summary>
public class StructureAndServicesQuantitiesTests
{
    private static (BimDocument Document, Column Column, Beam Beam) Frame()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var columnType = new ColumnType("Concrete 300", ColumnShape.Rectangular, 300, 300) { Structural = true, StructuralMaterial = BeamMaterial.Concrete };
        document.AddType(columnType);
        var beamType = new BeamType("Timber 75 x 225") { Material = BeamMaterial.Timber, Width = 75, Depth = 225 };
        document.AddType(beamType);
        var column = new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(0, 0), Structural = true };
        document.Add(column);
        var beam = new Beam { TypeId = beamType.Id, LevelId = first.Id, Start = new Point2D(0, 0), End = new Point2D(4000, 0) };
        document.Add(beam);
        return (document, column, beam);
    }

    [Fact]
    public void AColumnAndABeamAreMeasuredByTheirSections()
    {
        // The column: 300 x 300, 3 m - 0.09 m² section, 1.2 m round it: 3.6 m² of sides, 3.78 m² with its ends; 0.27 m³ of concrete at 2400 kg/m³, 648 kg.
        var (document, column, beam) = Frame();
        var set = BaseQuantities.Of(document, column)!;
        Assert.Equal("Qto_ColumnBaseQuantities", set.Name);
        Assert.Equal((3000.0, 90_000.0), (set["Length"]!.Value, set["CrossSectionArea"]!.Value));
        Assert.Equal((3.6e6, 3.78e6), (set["OuterSurfaceArea"]!.Value, set["GrossSurfaceArea"]!.Value));
        Assert.Equal(0.27e9, set["GrossVolume"]!.Value, 0);
        Assert.Equal(648, set["GrossWeight"]!.Value, 6);

        // The beam: 75 x 225 timber, 4 m - 16 875 mm² section, 600 mm round it: 2.4 m² of sides; 0.0675 m³ at 420 kg/m³, 28.35 kg.
        var joist = BaseQuantities.Of(document, beam)!;
        Assert.Equal("Qto_BeamBaseQuantities", joist.Name);
        Assert.Equal((4000.0, 16_875.0, 2.4e6), (joist["Length"]!.Value, joist["CrossSectionArea"]!.Value, joist["OuterSurfaceArea"]!.Value));
        Assert.Equal(28.35, joist["GrossWeight"]!.Value, 6);
    }

    [Fact]
    public void AFootingAPileAndABarAreMeasuredAsIfc4AsksThem()
    {
        var (document, column, _) = Frame();
        var pad = Footings.Fit(document, column);
        document.Add(pad);
        var type = document.FindType<FootingType>(pad.TypeId)!;
        var set = BaseQuantities.Of(document, pad)!;

        // A pad L x W x H: its section across its length W x H, its sides 2(W + H) by L, its volume L x W x H.
        Assert.Equal("Qto_FootingBaseQuantities", set.Name);
        Assert.Equal((type.Length, type.Width, type.Thickness), (set["Length"]!.Value, set["Width"]!.Value, set["Height"]!.Value));
        Assert.Equal(type.Width * type.Thickness, set["CrossSectionArea"]!.Value, 6);
        Assert.Equal(2 * (type.Width + type.Thickness) * type.Length, set["OuterSurfaceArea"]!.Value, 6);
        Assert.Equal(type.Length * type.Width * type.Thickness, set["GrossVolume"]!.Value, 0);
        Assert.Equal(type.Length * type.Width * type.Thickness, set["NetVolume"]!.Value, tolerance: type.Length * type.Width * type.Thickness * 0.15);

        // A bored pile 300 across, 3 m: 70 686 mm² section, pi x 0.3 x 3 = 2.827 m² round it, 0.2121 m³.
        var pile = new Pile { Location = new Point2D(5000, 5000), Diameter = 300, Length = 3000, LevelId = document.Levels[0].Id };
        var bored = BaseQuantities.Of(document, pile)!;
        Assert.Equal("Qto_PileBaseQuantities", bored.Name);
        Assert.Equal(70_685.83, bored["CrossSectionArea"]!.Value, 2);
        Assert.Equal(2_827_433.39, bored["OuterSurfaceArea"]!.Value, 2);
        Assert.Equal(212_057_504.1, bored["GrossVolume"]!.Value, 1);

        // A 12 mm bar a metre long: 113.1 mm² of steel at 7850 kg/m³ - 0.888 kg, the published mass of an H12 a metre.
        var bar = BaseQuantities.Bar(12, 1000);
        Assert.Equal((1.0, 1000.0), (bar["Count"]!.Value, bar["Length"]!.Value));
        Assert.Equal(0.888, bar["Weight"]!.Value, 3);
    }

    [Fact]
    public void APipeAndADuctAreMeasuredByTheirSections()
    {
        // 22 mm copper, 22 x 1.0 in the size table (BS EN 1057): its ring pi(22² - 20²)/4 = 65.97 mm² at 8960 kg/m³ - 0.591 kg a metre (0.587 as
        // published at 8.9 g/cm³) - and full, its bore of water besides, 0.314 kg.
        var document = BimDocument.CreateDefault();
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        var pipe = new Pipe { Start = new Point2D(0, 0), End = new Point2D(1000, 0), LevelId = document.Levels[0].Id, Diameter = 22, TypeId = copper.Id, Kind = SystemKind.ColdWater };
        var inside = PipeSizes.Nearest(PipeMaterial.Copper, 22).Inside;
        var set = BaseQuantities.Of(document, pipe)!;
        Assert.Equal("Qto_PipeSegmentBaseQuantities", set.Name);
        Assert.Equal(Math.PI * 22 * 22 / 4, set["GrossCrossSectionArea"]!.Value, 6);
        Assert.Equal(Math.PI * (22 * 22 - inside * inside) / 4, set["NetCrossSectionArea"]!.Value, 6);
        Assert.Equal(20.0, inside);
        Assert.Equal(Math.PI * (22 * 22 - 20 * 20) / 4 / 1e6 * 8960, set["GrossWeight"]!.Value, 9);
        Assert.InRange(set["GrossWeight"]!.Value, 0.58, 0.60);
        Assert.Equal(set["GrossWeight"]!.Value + Math.PI * inside * inside / 4 / 1e6 * 1000, set["NetWeight"]!.Value, 6);

        // A duct 5 m long: its section and its sides, its perimeter by its length.
        var duct = new Duct { Start = new Point2D(0, 3000), End = new Point2D(5000, 3000), LevelId = document.Levels[0].Id, StartOffset = 2600, EndOffset = 2600, TypeId = document.TypesOf<DuctType>().First().Id, Kind = SystemKind.SupplyAir };
        var size = duct.Size(document);
        var air = BaseQuantities.Of(document, duct)!;
        var round = size.Shape == DuctShape.Round ? Math.PI * size.Width : 2 * (size.Width + size.Height);
        Assert.Equal(("Qto_DuctSegmentBaseQuantities", 5000.0, size.Area, round * 5000), (air.Name, air["Length"]!.Value, air["GrossCrossSectionArea"]!.Value, air["OuterSurfaceArea"]!.Value));
    }

    [Fact]
    public void AMeshesSurfaceIsItsTrianglesAreas()
    {
        // A lone wall 5 m by 3 m by t: both faces, both ends, top and bottom.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(each => each.Function == WallFunction.Exterior);
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(5000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        var t = type.Width;
        var outer = ModelMeshBuilder.BuildWall(document, wall).Where(mesh => !mesh.IsEmpty).ToList();
        Assert.InRange(BaseQuantities.Surface(outer), 2 * (5000 * 3000 + 5000 * t + 3000 * t) - 1, double.MaxValue);
    }

    private static IIfcElementQuantity Qto(IModel model, IIfcObject on, string name) =>
        model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(on))
            .Select(relation => (object)relation.RelatingPropertyDefinition).OfType<IIfcElementQuantity>().Single(set => set.Name == name);

    [Fact]
    public void TheyGoOutToIfc4AsQuantitiesNotProperties()
    {
        var (document, column, _) = Frame();
        var pad = Footings.Fit(document, column);
        pad.Reinforced = true;
        document.Add(pad);
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        document.Add(new Pipe { Start = new Point2D(0, 2000), End = new Point2D(3000, 2000), LevelId = document.Levels[0].Id, StartOffset = 2000, EndOffset = 2000, Diameter = 22, TypeId = copper.Id, Kind = SystemKind.ColdWater });
        document.Add(new Duct { Start = new Point2D(0, 3000), End = new Point2D(3000, 3000), LevelId = document.Levels[0].Id, StartOffset = 2600, EndOffset = 2600, TypeId = document.TypesOf<DuctType>().First().Id, Kind = SystemKind.SupplyAir });

        using var model = IfcExport.Build(document);
        Assert.Equal(3000, (double)Qto(model, model.Instances.OfType<IIfcColumn>().Single(each => each.Name != "Pier"), "Qto_ColumnBaseQuantities").Quantities.OfType<IIfcQuantityLength>().Single().LengthValue, 1);
        Assert.NotNull(Qto(model, model.Instances.OfType<IIfcBeam>().Single(), "Qto_BeamBaseQuantities"));
        Assert.NotNull(Qto(model, model.Instances.OfType<IIfcFooting>().Single(), "Qto_FootingBaseQuantities"));
        Assert.NotNull(Qto(model, model.Instances.OfType<IIfcPipeSegment>().Single(), "Qto_PipeSegmentBaseQuantities"));
        Assert.NotNull(Qto(model, model.Instances.OfType<IIfcDuctSegment>().Single(), "Qto_DuctSegmentBaseQuantities"));
        Assert.DoesNotContain(model.Instances.OfType<IIfcPropertySet>(), set => set.Name.ToString().StartsWith("Qto_"));
        foreach (var bar in model.Instances.OfType<IIfcReinforcingBar>())
            Assert.Equal(1, (double)Qto(model, bar, "Qto_ReinforcingElementBaseQuantities").Quantities.OfType<IIfcQuantityCount>().Single().CountValue);
    }
}
