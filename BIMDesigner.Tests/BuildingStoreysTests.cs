using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Common;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Round 176: the site, the building and its storeys as IFC describes them - which levels are storeys, each storey's heights,
/// areas and volume, the building's and the site's - and levels labelled above datum.
/// </summary>
public class BuildingStoreysTests
{
    /// <summary>A box 10 m by 8 m to the middle of its outside walls, 3 m high, a door at the front, a room inside, a first floor over it, on a plot 20 m square edged red.</summary>
    private static (BimDocument Document, double Wall, double Floor) Box()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var exterior = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) };
        for (var i = 0; i < 4; i++)
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = exterior.Id, LevelId = ground.Id, UnconnectedHeight = 3000 });
        document.Add(new Door { HostWallId = document.Walls.First().Id, TypeId = document.TypesOf<DoorType>().First().Id, DistanceAlongWall = 5000, LevelId = ground.Id });
        document.Add(new Room { Location = new Point2D(5000, 4000), LevelId = ground.Id, Name = "Hall" });
        var floorType = document.TypesOf<FloorType>().First();
        var floor = new Floor { TypeId = floorType.Id, LevelId = first.Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        var plot = new PropertyLine { LevelId = ground.Id, Planning = PlanningEdge.ApplicationSite };
        plot.SetBoundary(new[] { new Point2D(-5000, -6000), new Point2D(15000, -6000), new Point2D(15000, 14000), new Point2D(-5000, 14000) });
        document.Add(plot);
        document.ProjectInformation.Client = "Riverside Homes Ltd";
        return (document, exterior.Structure.TotalWidth, floorType.Thickness);
    }

    private static IEnumerable<object> DefinitionsOf(IModel model, IIfcObject on) =>
        model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(on)).Select(relation => (object)relation.RelatingPropertyDefinition);

    private static IIfcElementQuantity Quantities(IModel model, IIfcObject on, string name) =>
        DefinitionsOf(model, on).OfType<IIfcElementQuantity>().Single(set => set.Name == name);

    private static object? Property(IModel model, IIfcObject on, string set, string name) =>
        DefinitionsOf(model, on).OfType<IIfcPropertySet>().Single(each => each.Name == set)
            .HasProperties.OfType<IIfcPropertySingleValue>().SingleOrDefault(each => each.Name == name)?.NominalValue?.Value;

    private static double Length(IIfcElementQuantity set, string name) => (double)set.Quantities.OfType<IIfcQuantityLength>().Single(q => q.Name == name).LengthValue;
    private static double Area(IIfcElementQuantity set, string name) => (double)set.Quantities.OfType<IIfcQuantityArea>().Single(q => q.Name == name).AreaValue;
    private static double Volume(IIfcElementQuantity set, string name) => (double)set.Quantities.OfType<IIfcQuantityVolume>().Single(q => q.Name == name).VolumeValue;

    [Fact]
    public void AStoreyIsMeasuredToTheStoreyOverItAndItsOutsideFaces()
    {
        // The ground storey: 3 m to the first floor; clear of the first floor's slab, 3000 less its thickness; its gross area to the
        // outside faces of its walls, (10 + t)(8 + t); its net area its room's, inside them, (10 - t)(8 - t); its volume the gross area by 3 m.
        var (document, t, slab) = Box();
        var ground = document.Levels[0];
        var figures = BuildingStoreys.Figures(document, ground);
        Assert.Equal(3000, figures.GrossHeight, 6);
        Assert.Equal(3000 - slab, figures.NetHeight!.Value, 6);
        Assert.Equal((10000 + t) * (8000 + t), figures.GrossArea, 0);
        Assert.Equal((10000 - t) * (8000 - t), figures.NetArea, 0);
        Assert.Equal(figures.GrossArea * 3000, figures.GrossVolume, 0);
        Assert.Equal((true, true), (figures.AboveGround, figures.Entrance));

        // The building: as high as its walls, 3 m; on a plot 20 m square, 400 m², covering its footprint of it.
        var building = BuildingStoreys.Building(document);
        Assert.Equal(3000, building.Height, 3);

        // Its footprint to the outside faces, its corners' squares and all - as its gross external area at the ground.
        Assert.Equal((10000 + t) * (8000 + t), building.Footprint, 0);
        var site = BuildingStoreys.Site(document, building)!;
        Assert.Equal((400e6, 80_000.0), (site.Area, site.Perimeter));
        Assert.Equal(building.Footprint / 400e6, site.Coverage, 9);
        Assert.Equal(building.GrossArea / 400e6, site.FloorAreaRatio, 9);
    }

    [Fact]
    public void Ifc4DescribesTheSiteTheBuildingAndEachStorey()
    {
        var (document, t, slab) = Box();
        using var model = IfcExport.Build(document);
        var storey = model.Instances.OfType<IIfcBuildingStorey>().Single(each => each.Name == "Ground Floor");
        var quantities = Quantities(model, storey, "Qto_BuildingStoreyBaseQuantities");
        Assert.Equal(3000, Length(quantities, "GrossHeight"), 1);
        Assert.Equal(3000 - slab, Length(quantities, "NetHeight"), 1);
        Assert.Equal(Math.Round((10000 + t) * (8000 + t) / 1e6, 3), Area(quantities, "GrossFloorArea"), 3);
        Assert.Equal(Math.Round((10000 - t) * (8000 - t) / 1e6, 3), Area(quantities, "NetFloorArea"), 3);
        Assert.Equal(true, Property(model, storey, "Pset_BuildingStoreyCommon", "EntranceLevel"));
        Assert.Equal(true, Property(model, storey, "Pset_BuildingStoreyCommon", "AboveGround"));

        var building = model.Instances.OfType<IIfcBuilding>().Single();
        Assert.Equal(3000, Length(Quantities(model, building, "Qto_BuildingBaseQuantities"), "Height"), 1);
        Assert.Equal(Math.Round(PropertyLines.Footprint(document) / 1e6, 3), Area(Quantities(model, building, "Qto_BuildingBaseQuantities"), "FootprintArea"), 3);

        // The site: the red line as its footprint, closed - five points - its area and perimeter, how much of it is covered.
        var site = model.Instances.OfType<IIfcSite>().Single();
        Assert.Equal(400, Area(Quantities(model, site, "Qto_SiteBaseQuantities"), "GrossArea"), 3);
        Assert.Equal(80_000, Length(Quantities(model, site, "Qto_SiteBaseQuantities"), "GrossPerimeter"), 1);
        Assert.Equal(400.0, Convert.ToDouble(Property(model, site, "Pset_SiteCommon", "TotalArea")), 3);
        var footprint = site.Representation!.Representations.Single(each => each.RepresentationIdentifier == "FootPrint");
        Assert.Equal(5, footprint.Items.OfType<IIfcGeometricCurveSet>().Single().Elements.OfType<IIfcPolyline>().Single().Points.Count);

        // The client, as the project's actor in the role of client.
        var client = model.Instances.OfType<IIfcRelAssignsToActor>().Single();
        Assert.Equal(("Riverside Homes Ltd", IfcRoleEnum.CLIENT), (((IIfcOrganization)client.RelatingActor.TheActor).Name.ToString(), client.ActingRole!.Role));
        Assert.Contains(client.RelatedObjects, each => each is IIfcProject);
    }

    [Fact]
    public void ALevelOnlyToReferToIsNoStoreyWhatStandsOnItIsTheStoreysUnderIt()
    {
        // A parapet's level 900 over the first floor, a low wall on it: the wall in the first floor's storey, still 3.9 m up.
        var (document, _, _) = Box();
        var parapet = new Level { Name = "Parapet", Elevation = 3900, BuildingStorey = false };
        document.AddLevel(parapet);
        var exterior = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior);
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(10000, 0), TypeId = exterior.Id, LevelId = parapet.Id, UnconnectedHeight = 500, Mark = "P1" });
        Assert.Same(document.Levels.Single(level => level.Name == "First Floor"), BuildingStoreys.Host(document, parapet));

        foreach (var build in new Func<BimDocument, Xbim.Ifc.IfcStore>[] { doc => IfcExport.Build(doc), doc => Ifc2x3Export.Build(doc) })
        {
            using var model = build(document);
            Assert.Equal(new[] { "First Floor", "Ground Floor" }, model.Instances.OfType<IIfcBuildingStorey>().Select(each => each.Name.ToString()).OrderBy(name => name));
            var wall = model.Instances.OfType<IIfcWall>().Single(each => each.Tag == "P1");
            var container = model.Instances.OfType<IIfcRelContainedInSpatialStructure>().Single(each => each.RelatedElements.Contains(wall)).RelatingStructure;
            Assert.Equal("First Floor", container.Name);

            var back = IfcImport.Read(model).Document;
            var read = back.Walls.Single(each => each.Mark == "P1");
            Assert.Equal(3900, back.FindLevel(read.LevelId)!.Elevation + read.BaseOffset, 3);
        }

        // COBie's floors are the storeys alone.
        var path = Path.Combine(Path.GetTempPath(), $"storeys-{Guid.NewGuid():N}.xlsx");
        try
        {
            CobieExport.Save(document, path);
            var floors = CobieClassificationTests.Read(path)["Floor"].Skip(1).Select(row => row[0]).ToList();
            Assert.Equal(new[] { "Ground Floor", "First Floor" }, floors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LevelsAreLabelledFromTheProjectsZeroOrAboveDatumAndItIsKept()
    {
        var (document, _, _) = Box();
        var project = document.ProjectInformation;
        Assert.Equal("+3.000", BuildingStoreys.Elevation(document, 3000));
        (project.LevelsAboveDatum, project.SiteAltitude) = (true, 12.5);
        Assert.Equal("+15.500 AOD", BuildingStoreys.Elevation(document, 3000));
        var spot = new SpotElevation { LevelId = document.Levels[0].Id, Location = new Point2D(-3000, -3000) };
        document.Add(spot);
        Assert.Equal("LVL +12.500 AOD", SpotElevations.Label(document, spot));

        document.Levels[1].BuildingStorey = false;
        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.True(kept.ProjectInformation.LevelsAboveDatum);
        Assert.Equal(new[] { true, false }, kept.Levels.OrderBy(level => level.Elevation).Select(level => level.BuildingStorey));
    }
}
