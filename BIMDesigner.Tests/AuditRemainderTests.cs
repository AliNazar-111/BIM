using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>The rest of the audit of 2026-12-04 (round 191): what things are made of in the IFC4, the services as IFC2x3 has them, a footing in its storey, England's ways kept to England.</summary>
public class AuditRemainderTests
{
    private static string? MaterialOf(IIfcObjectDefinition product) =>
        product.HasAssociations.OfType<IIfcRelAssociatesMaterial>().Select(relation => relation.RelatingMaterial).OfType<IIfcMaterial>().FirstOrDefault()?.Name.ToString();

    private static (BimDocument Document, Wall Wall) Small()
    {
        var document = BimDocument.CreateDefault();
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = document.TypesOf<WallType>().First(t => t.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal)).Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        return (document, wall);
    }

    private static void Copper(BimDocument document)
    {
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        document.Add(new Pipe { TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(500, 1000), End = new Point2D(3000, 1000), StartOffset = 2400, EndOffset = 2400, Diameter = 22 });
        document.Add(new Pipe { TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(3000, 1000), End = new Point2D(3000, 3000), StartOffset = 2400, EndOffset = 2400, Diameter = 22 });
    }

    [Fact]
    public void BeamsDoorsAndPipeworkSayWhatTheyAreMadeOfInTheIfc4()
    {
        var (document, wall) = Small();
        var steel = document.TypesOf<BeamType>().First(type => type.Material == BeamMaterial.Steel && type.MaterialId == Guid.Empty);
        document.Add(new Beam { TypeId = steel.Id, LevelId = document.Levels[1].Id, Start = new Point2D(0, 2000), End = new Point2D(6000, 2000) });
        var doorType = document.TypesOf<DoorType>().First(type => type.FrameMaterial == "Timber");
        document.Add(new Door { TypeId = doorType.Id, LevelId = document.Levels[0].Id, HostWallId = wall.Id, DistanceAlongWall = 2000 });
        Copper(document);

        using var model = IfcExport.Build(document);
        Assert.Equal("Structural Steel", MaterialOf(model.Instances.OfType<IIfcBeam>().Single()));
        Assert.Equal("Timber", MaterialOf(model.Instances.OfType<IIfcDoor>().Single()));
        Assert.All(model.Instances.OfType<IIfcPipeSegment>(), segment => Assert.Equal("Copper", MaterialOf(segment)));
        Assert.Equal("Copper", MaterialOf(model.Instances.OfType<IIfcPipeFitting>().Single()));

        // One association a material, holding everything made of it.
        Assert.Single(model.Instances.OfType<IIfcRelAssociatesMaterial>(), relation => (relation.RelatingMaterial as IIfcMaterial)?.Name.ToString() == "Copper");
    }

    [Fact]
    public void TheServicesGoToIfc2x3AsFlowSegmentsAndFittingsOfTheirTypes()
    {
        var (document, _) = Small();
        Copper(document);
        using var model = Ifc2x3Export.Build(document);
        var segments = model.Instances.OfType<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowSegment>().ToList();
        Assert.Equal(2, segments.Count);
        var fitting = Assert.Single(model.Instances.OfType<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowFitting>());
        Assert.StartsWith("90° bend", fitting.Name.ToString());
        Assert.DoesNotContain(model.Instances.OfType<Xbim.Ifc2x3.ProductExtension.IfcBuildingElementProxy>(), proxy => proxy.Name.ToString().Contains("Copper", StringComparison.Ordinal));

        var typing = model.Instances.OfType<Xbim.Ifc2x3.Kernel.IfcRelDefinesByType>().ToList();
        var pipeType = Assert.Single(model.Instances.OfType<Xbim.Ifc2x3.HVACDomain.IfcPipeSegmentType>());
        Assert.Equal(Xbim.Ifc2x3.HVACDomain.IfcPipeSegmentTypeEnum.RIGIDSEGMENT, pipeType.PredefinedType);
        Assert.Equal(2, typing.Single(relation => relation.RelatingType == pipeType).RelatedObjects.Count());
        var fittingType = Assert.Single(model.Instances.OfType<Xbim.Ifc2x3.HVACDomain.IfcPipeFittingType>());
        Assert.Equal(Xbim.Ifc2x3.HVACDomain.IfcPipeFittingTypeEnum.BEND, fittingType.PredefinedType);
        Assert.Contains(fitting, typing.Single(relation => relation.RelatingType == fittingType).RelatedObjects);

        // Their quantities with them.
        Assert.Contains(fitting.IsDefinedByProperties.Select(relation => relation.RelatingPropertyDefinition).OfType<Xbim.Ifc2x3.ProductExtension.IfcElementQuantity>(),
            set => set.Quantities.Any(quantity => quantity.Name == "Length"));
    }

    [Fact]
    public void AFootingIsInTheStoreyItIsPlacedIn()
    {
        // A pad under a column on the ground floor, itself put on the lowest level: in the ground floor's storey, where it is placed.
        var document = BimDocument.CreateDefault();
        var below = new BIMDesigner.Core.Datums.Level { Name = "Foundations", Elevation = -1200 };
        document.AddLevel(below);
        var (ground, first) = (document.Levels.First(level => level.Elevation == 0), document.Levels.First(level => level.Elevation > 0));
        var columnType = document.TypesOf<ColumnType>().First(type => type.Structural && type.Shape == ColumnShape.IBeam);
        var column = new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = new Point2D(0, 0), Structural = true };
        document.Add(column);
        var pad = Footings.Fit(document, column);
        pad.LevelId = below.Id;
        document.Add(pad);
        Assert.Equal(ground.Id, Footings.LevelOf(document, pad));

        using var model = IfcExport.Build(document);
        var footing = model.Instances.OfType<IIfcFooting>().Single(each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(pad.Id).ToString());
        var storey = model.Instances.OfType<IIfcRelContainedInSpatialStructure>().Single(relation => relation.RelatedElements.Contains(footing)).RelatingStructure;
        Assert.Equal(ground.Name, storey.Name.ToString());
    }

    [Fact]
    public void AUsProjectIsOfferedNoneOfEnglandsTypesAndSpokenToInItsOwnWords()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        foreach (var name in new[] { "Fire Alarm Panel - BS EN 54-2", "Passenger Lift - 8 Person, Car 1100 x 1400", "EV Charge Point - 7.4 kW Wall", "Separating Wall - Dense Blockwork 215mm" })
            Assert.False(ProjectTemplates.Fits(document, document.ElementTypes.First(type => type.Name == name)), name);

        Assert.Equal("a panelboard", SystemKind.Power.Fed(us: true));
        Assert.Equal("a consumer unit", SystemKind.Power.Fed(us: false));
        var circuit = new MepSystem { Kind = SystemKind.Power, Name = "C1" };
        document.Add(circuit);
        Assert.Contains(MepSystems.Problems(document), problem => problem.Element == circuit && problem.Text.Contains("a panelboard does", StringComparison.Ordinal));
        Assert.Contains(ModelReadiness.Of(document).Checks, check => check.Why.Contains(document.Classification.System, StringComparison.Ordinal));
    }

    [Fact]
    public void AnEnglishHomesDiningTableIsNotHeldToTheNkba()
    {
        var document = BimDocument.CreateDefault();
        var table = document.TypesOf<ComponentType>().First(type => type.Name == "Table - Dining 1200 x 800");
        var placed = new Component { TypeId = table.Id, TypeKind = table.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(2000, 2000) };
        document.Add(placed);
        Assert.DoesNotContain(Clearances.Of(document, placed, document.ProjectInformation.ClearanceStandard), entry => entry.Zone.Rule.Contains("NKBA", StringComparison.Ordinal));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.Contains(Clearances.Of(document, placed, document.ProjectInformation.ClearanceStandard), entry => entry.Zone.Rule.Contains("NKBA", StringComparison.Ordinal));
    }
}
