using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Round 175: where the project is on the earth - true north, the site's latitude, longitude and height, its address, the map
/// grid and its survey point on it - written to IFC4 and IFC2x3 and read back, and used by linked models and world files.
/// </summary>
public class GeoreferenceTests
{
    private static BimDocument Placed()
    {
        var document = IfcImportTests.House();
        var project = document.ProjectInformation;
        project.Address = "10 Downing Street, London, SW1A 2AA";
        project.MapCrs = "EPSG:27700";
        project.SiteAltitude = 12;
        project.TrueNorth = 30;
        (project.Render.Latitude, project.Render.Longitude) = (51.5074, -0.1278);
        return document;
    }

    [Fact]
    public void TrueNorthGoesOutAsItLiesOnThePlanTwoDimensional()
    {
        // 30° clockwise from up the plan: (sin 30°, cos 30°) = (0.5, 0.866025) - IFC4's North2D rule asks two ratios.
        var document = Placed();
        foreach (var build in new Func<BimDocument, Xbim.Ifc.IfcStore>[] { doc => IfcExport.Build(doc), doc => Ifc2x3Export.Build(doc) })
        {
            using var model = build(document);
            var context = model.Instances.OfType<IIfcGeometricRepresentationContext>().First(each => each is not IIfcGeometricRepresentationSubContext);
            var ratios = context.TrueNorth!.DirectionRatios.Select(ratio => Convert.ToDouble(ratio.Value)).ToList();
            Assert.Equal(2, ratios.Count);
            Assert.Equal(0.5, ratios[0], 9);
            Assert.Equal(Math.Sqrt(3) / 2, ratios[1], 9);
        }
    }

    [Fact]
    public void TheSiteIsGivenItsLatitudeLongitudeHeightAndAddress()
    {
        // 51.5074° = 51° 30' 26.64": [51, 30, 26, 640000]; -0.1278° = -0° 7' 40.08": [0, -7, -40, -80000], all of one sign.
        Assert.Equal(new long[] { 51, 30, 26, 640000 }, Georeference.Compound(51.5074));
        Assert.Equal(new long[] { 0, -7, -40, -80000 }, Georeference.Compound(-0.1278));
        Assert.Equal(-0.1278, Georeference.FromCompound(Georeference.Compound(-0.1278)), 9);

        using var model = IfcExport.Build(Placed());
        var site = model.Instances.OfType<IIfcSite>().Single();
        Assert.Equal(51.5074, Georeference.FromCompound(((IEnumerable<long>)site.RefLatitude!.Value.Value).ToList()), 9);
        Assert.Equal(-0.1278, Georeference.FromCompound(((IEnumerable<long>)site.RefLongitude!.Value.Value).ToList()), 9);
        Assert.Equal(12_000, (double)site.RefElevation!.Value, 6);
        Assert.Equal(12_000, (double)model.Instances.OfType<IIfcBuilding>().Single().ElevationOfRefHeight!.Value, 6);

        // The address as IfcPostalAddress: its line, its town, its postcode off the end, and the country.
        var address = site.SiteAddress!;
        Assert.Equal(new[] { "10 Downing Street" }, address.AddressLines.Select(line => line.ToString()));
        Assert.Equal(("London", "SW1A 2AA", "United Kingdom"), (address.Town?.ToString(), address.PostalCode?.ToString(), address.Country?.ToString()));
        Assert.Same(address, model.Instances.OfType<IIfcBuilding>().Single().BuildingAddress);
    }

    [Fact]
    public void AnAddressIsReadIntoItsPartsInEitherCountry()
    {
        var uk = Georeference.Postal("Flat 2\n14 High Street, Bath, ba1 1aa", us: false);
        Assert.Equal(new[] { "Flat 2", "14 High Street" }, uk.Lines);
        Assert.Equal(("Bath", (string?)null, "BA1 1AA"), (uk.Town, uk.Region, uk.PostalCode));

        var us = Georeference.Postal("123 Main St, Springfield, IL 62701", us: true);
        Assert.Equal(new[] { "123 Main St" }, us.Lines);
        Assert.Equal(("Springfield", "IL", "62701", "United States"), (us.Town, us.Region, us.PostalCode, us.Country));
        Assert.Equal("123 Main St, Springfield, IL 62701", Georeference.Address(us.Lines, us.Town, us.Region, us.PostalCode));
    }

    [Fact]
    public void TheMapConversionPutsTheModelOnTheGridTurnedByGridNorth()
    {
        // A model brought from British National Grid at E 530000 N 180000 (its survey offset, mm), grid north 30° clockwise from up the
        // plan. The file keeps its origin at the survey offset, so its map conversion is E0 = S - R(30°)S, by hand:
        // R(30°)S = (530000 cos 30 - 180000 sin 30, 530000 sin 30 + 180000 cos 30) = (368993.464, 420884.573) m;
        // E0 = 530000 - 368993.464 = 161006.536 m, N0 = 180000 - 420884.573 = -240884.573 m.
        var document = Placed();
        var project = document.ProjectInformation;
        project.SurveyOffset = new Vector2D(530_000_000, 180_000_000);
        var (eastings, northings, abscissa, ordinate) = Georeference.MapConversion(project)!.Value;
        Assert.Equal(161_006.536, eastings, 3);
        Assert.Equal(-240_884.573, northings, 3);
        Assert.Equal(Math.Sqrt(3) / 2, abscissa, 12);
        Assert.Equal(0.5, ordinate, 12);

        // A point 10 m along the plan's x axis lies on a bearing of 60°: 8.660 m east and 5.000 m north of the survey point -
        // by the map conversion of its file coordinates as by the plan to grid sum.
        var (x, y) = (10_000 + 530_000_000.0, 180_000_000.0);
        var (east, north) = (eastings + 0.001 * (abscissa * x - ordinate * y), northings + 0.001 * (ordinate * x + abscissa * y));
        Assert.Equal(530_008.660, east, 3);
        Assert.Equal(180_005.000, north, 3);
        var grid = Georeference.ToGrid(project, new Point2D(10_000, 0));
        Assert.Equal((530_008_660.254, 180_005_000.0), (Math.Round(grid.X, 3), Math.Round(grid.Y, 3)));
        var back = Georeference.FromGrid(project, grid);
        Assert.Equal((10_000.0, 0.0), (Math.Round(back.X, 6), Math.Round(back.Y, 6)));

        // In the IFC4: to British National Grid, OSGB36 and Ordnance Datum Newlyn, metres, the model's 0 at 12 m above it.
        using var model = IfcExport.Build(document);
        var conversion = model.Instances.OfType<IIfcMapConversion>().Single();
        var target = Assert.IsAssignableFrom<IIfcProjectedCRS>(conversion.TargetCRS);
        Assert.Equal(("EPSG:27700", "OSGB36", "ODN"), (target.Name.ToString(), target.GeodeticDatum?.ToString(), target.VerticalDatum?.ToString()));
        Assert.Equal(161_006.536, (double)conversion.Eastings, 3);
        Assert.Equal(-240_884.573, (double)conversion.Northings, 3);
        Assert.Equal(12, (double)conversion.OrthogonalHeight, 6);
        Assert.Equal(0.001, (double)conversion.Scale!.Value, 9);

        // With no map grid named, no map conversion: nothing claimed of where it is.
        project.MapCrs = string.Empty;
        using var bare = IfcExport.Build(document);
        Assert.Empty(bare.Instances.OfType<IIfcMapConversion>());
    }

    [Fact]
    public void ItAllComesBackFromIfc4AndIfc2x3()
    {
        // Set out locally - no survey offset - its survey point typed in, grid north 1.47° more than true north's 30°.
        var document = Placed();
        var project = document.ProjectInformation;
        (project.MapEasting, project.MapNorthing, project.GridNorth) = (530_123.456, 180_654.321, 31.47);

        foreach (var save in new Action<BimDocument, string>[] { (doc, path) => IfcExport.Save(doc, path), (doc, path) => Ifc2x3Export.Save(doc, path) })
        {
            var path = Path.Combine(Path.GetTempPath(), $"georeferenced-{Guid.NewGuid():N}.ifc");
            try
            {
                save(document, path);
                var result = IfcImport.Open(path);
                var back = result.Document.ProjectInformation;
                Assert.Equal(30, back.TrueNorth, 6);
                Assert.Equal(31.47, back.GridNorth!.Value, 6);
                Assert.Equal("EPSG:27700", back.MapCrs);
                Assert.Equal(530_123.456, back.MapEasting!.Value, 3);
                Assert.Equal(180_654.321, back.MapNorthing!.Value, 3);
                Assert.Equal(12, back.SiteAltitude, 6);
                Assert.Equal((51.5074, -0.1278), (back.Render.Latitude, back.Render.Longitude));
                Assert.Equal("10 Downing Street, London, SW1A 2AA", back.Address);
                Assert.Contains(result.Notes, note => note.StartsWith("It is georeferenced: Georeferenced: EPSG:27700"));
            }
            finally { File.Delete(path); }
        }
    }

    [Fact]
    public void AModelFromTheGridComesBackWithItsSurveyPointWhereItWas()
    {
        // Set out on the grid itself: its walls kilometres from the file's origin, brought back to it by the shift found -
        // and the map conversion's origin, with that shift, the survey point it went out with.
        var document = Placed();
        var project = document.ProjectInformation;
        project.SurveyOffset = new Vector2D(530_000_000, 180_000_000);
        using var model = IfcExport.Build(document);
        var back = IfcImport.Read(model).Document.ProjectInformation;
        Assert.Equal(new Vector2D(530_000_000, 180_000_000), back.SurveyOffset);
        Assert.Equal(530_000, back.MapEasting!.Value, 3);
        Assert.Equal(180_000, back.MapNorthing!.Value, 3);
        Assert.Null(back.GridNorth);
    }

    [Fact]
    public void GridNorthIsEastOfTrueNorthInLondonOnBritishNationalGrid()
    {
        // tan γ = tan(λ - λ0) sin φ, λ0 = 2° W: tan(1.8722°) x sin(51.5074°) = 0.032684 x 0.78288 = 0.025588, γ = 1.4656°.
        var project = Placed().ProjectInformation;
        Assert.Equal(1.4656, Georeference.Convergence(project)!.Value, 3);
        Assert.Equal(9, Georeference.CentralMeridian("EPSG:32632"));
        Assert.Null(Georeference.Convergence(new ProjectInformation { MapCrs = "EPSG:3857" }));

        // Its line in Properties says what is missing, then what it is.
        Assert.StartsWith("Not fully georeferenced (no survey point easting and northing)", Georeference.Status(project));
        (project.MapEasting, project.MapNorthing) = (530_000, 180_000);
        var said = Georeference.Status(project);
        Assert.StartsWith("Georeferenced: EPSG:27700; origin at E 530,000.000 m, N 180,000.000 m, 12 m above datum; grid north 30° clockwise from up the plan (true north's)", said);
        Assert.Contains("grid north is 1.47° east of true north", said);
    }

    [Fact]
    public void LinkedModelsAndWorldFilesAreSetOutOnTheGridTurnedByGridNorth()
    {
        // The host's plan up the grid; the linked model's turned, its grid north a quarter clockwise from up its plan, its survey
        // point 10 m east of the host's. Its point 1 m along its x axis: 1 m north of its survey point on the grid - at (10, 1) m on the host's plan.
        var host = BimDocument.CreateDefault();
        var linked = BimDocument.CreateDefault();
        host.ProjectInformation.SurveyOffset = new Vector2D(530_000_000, 180_000_000);
        linked.ProjectInformation.SurveyOffset = new Vector2D(530_010_000, 180_000_000);
        linked.ProjectInformation.TrueNorth = 90;
        var link = new ModelLink { Positioning = LinkPositioning.BySurveyPoint };
        var at = ModelLinks.Placement(host, link, linked)(new Point3D(1000, 0, 0));
        Assert.Equal((10_000.0, 1_000.0), (Math.Round(at.X, 6), Math.Round(at.Y, 6)));
        Assert.Equal(90, ModelLinks.Turn(host, link, linked));

        // A picture half a metre a pixel, its bottom left corner at E 530000 N 180000, on a plan whose grid north is to the right:
        // with the survey point 10 m west and 5 m south of it, the corner 10 m east - down the plan - and 5 m north - to the right:
        // at (5, -10) m; the map's north up the picture turned a quarter clockwise, 270° anticlockwise.
        var world = WorldFile.Parse("0.5\n0\n0\n-0.5\n530000.25\n180049.75\n")!;
        var (corner, rotation, scale) = ImageUnderlays.Place(world, 200, 100, new Vector2D(529_990_000, 179_995_000), 90).Placed!.Value;
        Assert.Equal((5_000.0, -10_000.0, 270.0, 500.0), (Math.Round(corner.X, 6), Math.Round(corner.Y, 6), Math.Round(rotation, 6), scale));
        var picture = new ImageUnderlay { PixelWidth = 200, PixelHeight = 100, Location = corner, Rotation = rotation, Scale = scale };
        var again = ImageUnderlays.For(picture, new Vector2D(529_990_000, 179_995_000), 90);
        Assert.All(new[] { again.A - 0.5, again.D, again.B, again.E + 0.5, again.C - 530000.25, again.F - 180049.75 }, off => Assert.InRange(off, -1e-6, 1e-6));
    }

    [Fact]
    public void WhereItIsIsKeptInTheProjectFileAndEnglandIsOnBritishNationalGrid()
    {
        var document = Placed();
        (document.ProjectInformation.MapEasting, document.ProjectInformation.MapNorthing, document.ProjectInformation.GridNorth) = (530_123.456, 180_654.321, 31.47);
        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document)).ProjectInformation;
        Assert.Equal(("EPSG:27700", 530_123.456, 180_654.321, 31.47), (kept.MapCrs, kept.MapEasting!.Value, kept.MapNorthing!.Value, kept.GridNorth!.Value));
        Assert.Equal((51.5074, -0.1278), (kept.Render.Latitude, kept.Render.Longitude));

        Assert.Equal("EPSG:27700", ProjectTemplates.Create(new NewProjectSpec { Template = ProjectTemplate.EnglandHouse }).ProjectInformation.MapCrs);
        Assert.Equal(string.Empty, ProjectTemplates.Create(new NewProjectSpec { Template = ProjectTemplate.UsHouse }).ProjectInformation.MapCrs);
        Assert.Equal("EPSG:27700", Georeference.Named("epsg 27700"));
        Assert.Equal(-0.1278, Georeference.ParseAngle("0.1278° W", 180));
    }
}
