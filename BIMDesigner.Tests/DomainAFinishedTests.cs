using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Common;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Round 180: the last of where the building is and what it is - a grid in US survey feet, grid north worked out at the site, the year it
/// was built and whether it is listed, its eaves - and the IFC written valid by IFC4 ADD2 TC1 and IFC2x3 as IfcOpenShell's validator reads them.
/// </summary>
public class DomainAFinishedTests
{
    [Fact]
    public void AGridInUsSurveyFeetGoesOutInItsOwnUnit()
    {
        // The model's origin at E 300 000 m on a State Plane grid in US survey feet: 300 000 x 3937 / 1200 = 984 250 ftUS; a millimetre of the
        // model 0.001 / (1200 / 3937) = 0.0032808333 ftUS; the site 12 m up, 39.37 ftUS.
        var document = IfcImportTests.House();
        var project = document.ProjectInformation;
        (project.MapCrs, project.MapUnit, project.MapEasting, project.MapNorthing, project.SiteAltitude) = ("EPSG:2263", MapUnit.UsSurveyFoot, 300_000, 60_000, 12);
        var (eastings, northings, _, _) = Georeference.MapConversion(project)!.Value;
        Assert.Equal(984_250, eastings, 6);
        Assert.Equal(196_850, northings, 6);
        Assert.Equal(0.0032808333, Georeference.Scale(project), 9);

        using (var model = IfcExport.Build(document))
        {
            var conversion = model.Instances.OfType<IIfcMapConversion>().Single();
            var unit = Assert.IsAssignableFrom<IIfcConversionBasedUnit>(((IIfcProjectedCRS)conversion.TargetCRS).MapUnit);
            Assert.Equal("US SURVEY FOOT", unit.Name.ToString());
            Assert.Equal(1200.0 / 3937, Convert.ToDouble(unit.ConversionFactor.ValueComponent.Value), 12);
            Assert.Equal(39.37, (double)conversion.OrthogonalHeight, 9);
        }

        var path = Path.Combine(Path.GetTempPath(), $"feet-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, path);
            var back = IfcImport.Open(path).Document.ProjectInformation;
            Assert.Equal((MapUnit.UsSurveyFoot, 300_000.0, 60_000.0, 12.0), (back.MapUnit, Math.Round(back.MapEasting!.Value, 4), Math.Round(back.MapNorthing!.Value, 4), back.SiteAltitude));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void GridNorthIsWorkedOutAtTheSite()
    {
        // London on British National Grid: grid north 1.4656° east of true north - true north 30°, grid north 31.4656°.
        var project = new ProjectInformation { MapCrs = "EPSG:27700", TrueNorth = 30 };
        (project.Render.Latitude, project.Render.Longitude) = (51.5074, -0.1278);
        Assert.Equal(31.4656, Georeference.GridNorthAtSite(project)!.Value, 3);
        Assert.Null(Georeference.GridNorthAtSite(new ProjectInformation { MapCrs = "EPSG:3857" }));
    }

    [Fact]
    public void TheBuildingsYearListingAndEavesGoOutAndAreKept()
    {
        var document = IfcImportTests.House();
        (document.ProjectInformation.YearOfConstruction, document.ProjectInformation.Listed) = (1890, true);

        // Its roof pitched both ways at 30°, its eaves on the first floor's level at 3 m: the lowest of the roof there, within its thickness.
        var roof = document.All<Roof>().Single();
        roof.SetEdges(new[] { new RoofEdge { DefinesSlope = true, SlopeDegrees = 30 }, new RoofEdge(), new RoofEdge { DefinesSlope = true, SlopeDegrees = 30 }, new RoofEdge() });
        var eaves = BuildingStoreys.Building(document).EaveHeight;
        Assert.NotNull(eaves);
        Assert.InRange(eaves!.Value, 2500, 3000);

        var path = Path.Combine(Path.GetTempPath(), $"year-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, path);
            var back = IfcImport.Open(path).Document.ProjectInformation;
            Assert.Equal((1890, true), (back.YearOfConstruction, back.Listed));
        }
        finally { File.Delete(path); }

        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document)).ProjectInformation;
        Assert.Equal((1890, true), (kept.YearOfConstruction, kept.Listed));
    }

    [Fact]
    public void GridsGoOutWithBothRowsAndALoneGridlineAsAnAnnotation()
    {
        // Two gridlines the one way: the first the U row, the second the V - both rows, as IFC asks of a grid.
        var document = BimDocument.CreateDefault();
        document.Add(new Grid { Name = "A", Start = new Point2D(0, 0), End = new Point2D(0, 9000), LevelId = document.Levels[0].Id });
        document.Add(new Grid { Name = "B", Start = new Point2D(6000, 0), End = new Point2D(6000, 9000), LevelId = document.Levels[0].Id });
        using (var model = IfcExport.Build(document))
        {
            var grid = model.Instances.OfType<IIfcGrid>().Single();
            Assert.Equal((1, 1), (grid.UAxes.Count, grid.VAxes.Count));
            Assert.Equal(2, IfcImport.Read(model).Document.All<Grid>().Count());
        }

        // One gridline alone: no grid - an annotation of it, ObjectType GRID - and back as a gridline where it was.
        document.Remove(document.All<Grid>().Single(grid => grid.Name == "B"));
        using (var model = IfcExport.Build(document))
        {
            Assert.Empty(model.Instances.OfType<IIfcGrid>());
            var note = model.Instances.OfType<IIfcAnnotation>().Single(each => each.ObjectType == "GRID");
            Assert.Equal("A", note.Name.ToString());
            var back = Assert.Single(IfcImport.Read(model).Document.All<Grid>());
            Assert.Equal(("A", 0.0, 9000.0), (back.Name, Math.Round(back.Start.DistanceTo(new Point2D(0, 0)), 3), Math.Round(back.End.Y, 3)));
        }
    }

    [Fact]
    public void TheAnalysisModelHasNoNodeNoMemberJoinsAndNoShapeOfNothing()
    {
        // A porch whose posts stand on nodes a member left out of the analysis would have joined: those nodes left out with it, and their shapes.
        var porch = typeof(ColonialTests).GetMethod("Porch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.Invoke(null, null)!;
        var document = porch as BimDocument ?? (BimDocument)porch.GetType().GetField("Item1")!.GetValue(porch)!;
        using var model = IfcExport.Build(document, new IfcExportOptions { Analytical = true });
        Assert.All(model.Instances.OfType<IIfcStructuralPointConnection>(), node => Assert.NotEmpty(node.ConnectsStructuralMembers));
        Assert.All(model.Instances.OfType<IIfcProductDefinitionShape>(), shape => Assert.NotEmpty(shape.ShapeOfProduct));
    }

    [Fact]
    public void TheIfcIsValidAsTheSchemasHaveIt()
    {
        var document = IfcImportTests.House();
        var first = document.Levels.OrderBy(level => level.Elevation).Skip(1).First();
        var parapet = new BIMDesigner.Core.Datums.Level { Name = "Parapet", Elevation = first.Elevation + 900, BuildingStorey = false };
        document.AddLevel(parapet);
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(8000, 0), TypeId = document.TypesOf<WallType>().First(t => t.Function == WallFunction.Exterior).Id, LevelId = parapet.Id, UnconnectedHeight = 450 });

        // No property with nothing in it - a label, text, identifier or date of nothing; one IfcRelDefinesByType to a type, holding all of it.
        using (var model = IfcExport.Build(document))
        {
            Assert.DoesNotContain(model.Instances.OfType<IIfcPropertySingleValue>(), property => property.NominalValue is IExpressValueType { Value: null or "" });
            Assert.All(model.Instances.OfType<IIfcTypeObject>(), type => Assert.True(type.Types.Count() <= 1, type.Name));
        }

        // IFC4 ADD2 TC1's IfcCartesianPointList3D: its points alone, no IFC4.3 TagList after them.
        var path = Path.Combine(Path.GetTempPath(), $"valid-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, path);
            Assert.DoesNotMatch(@"=IFCCARTESIANPOINTLIST3D\([^;]*\),\$\);", File.ReadAllText(path));
        }
        finally { File.Delete(path); }

        // IFC2x3: each placement places one product - the site and the building their own, the folded parapet's placement gone.
        using (var model = Ifc2x3Export.Build(document))
        {
            Assert.All(model.Instances.OfType<IIfcLocalPlacement>(), placement => Assert.Single(placement.PlacesObject));
            Assert.DoesNotContain(model.Instances.OfType<IIfcBuildingStorey>(), storey => storey.Name == "Parapet");
        }
    }
}
