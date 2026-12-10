using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Common;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Round 226, the 2026-12-09 audit's IFC gaps: a pitched roof's faces measured up their slopes, the parts of stairs, ramps and curtain walls
/// made of what they are, coded as their wholes and measured, roof windows measured as windows, and what went out made of nothing - chimneys,
/// gutters, fascias, downpipes, the IFC2x3 file's all but fittings - given what it is made of, in both files.
/// </summary>
[Collection("Wpf")]
public class IfcGapTests
{
    private static IEnumerable<string> CodesOf(IIfcObjectDefinition item) =>
        item.HasAssociations.OfType<IIfcRelAssociatesClassification>().Select(relation => relation.RelatingClassification).OfType<IIfcClassificationReference>()
            .Select(reference => reference.Identification?.ToString() ?? string.Empty);

    private static IIfcMaterialSelect? MadeOf(IIfcObjectDefinition item) =>
        item.HasAssociations.OfType<IIfcRelAssociatesMaterial>().Select(relation => relation.RelatingMaterial).SingleOrDefault();

    private static string? NameOf(IIfcObjectDefinition item) => (MadeOf(item) as IIfcMaterial)?.Name.ToString();

    private static IIfcElementQuantity Qto(IModel model, IIfcObject on, string name) =>
        model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(on))
            .Select(relation => (object)relation.RelatingPropertyDefinition).OfType<IIfcElementQuantity>().Single(set => set.Name == name);

    private static double Q(IIfcElementQuantity set, string name) => set.Quantities.Single(quantity => quantity.Name == name) switch
    {
        IIfcQuantityLength length => length.LengthValue,
        IIfcQuantityArea area => area.AreaValue,
        IIfcQuantityVolume volume => volume.VolumeValue,
        var other => throw new InvalidOperationException(other.GetType().Name)
    };

    private static IReadOnlyList<IIfcObjectDefinition> PartsOf(IModel model, IIfcObjectDefinition whole) =>
        model.Instances.OfType<IIfcRelAggregates>().Where(relation => relation.RelatingObject == whole).SelectMany(relation => relation.RelatedObjects).ToList();

    [Fact]
    public void APitchedRoofsFacesAreMeasuredUpTheirSlopesAndCodedAsTheRoof()
    {
        // 10 m by 8 m, pitched 30° front and back: each face 10 m along and 4 m / cos 30° = 4.6188 m up its slope.
        var (document, roof, _) = DormerToolTests.House(10000, 8000, 30);
        var type = document.FindType<RoofType>(roof.TypeId)!;
        var up = 4000 / Math.Cos(Math.PI / 6);

        using (var model = IfcExport.Build(document))
        {
            var ifcRoof = model.Instances.OfType<IIfcRoof>().Single();
            var faces = PartsOf(model, ifcRoof).OfType<IIfcSlab>().ToList();
            Assert.Equal(2, faces.Count);
            Assert.All(faces, face =>
            {
                var set = Qto(model, face, "Qto_SlabBaseQuantities");
                Assert.Equal(10 * up / 1000, Q(set, "GrossArea"), 3);
                Assert.Equal(2 * (10000 + up), Q(set, "Perimeter"), 0);
                Assert.Equal(type.Structure.TotalWidth, Q(set, "Width"), 1);
                Assert.Contains(type.ClassificationCode, CodesOf(face));
            });

            // The roof as a whole made of its build-up, as its faces are each in their planes.
            var layers = Assert.IsAssignableFrom<IIfcMaterialLayerSet>(MadeOf(ifcRoof));
            Assert.Equal(type.Structure.Layers.Count, layers.MaterialLayers.Count());
        }

        using (var model = Ifc2x3Export.Build(document))
        {
            var layers = Assert.IsAssignableFrom<IIfcMaterialLayerSet>(MadeOf(model.Instances.OfType<IIfcRoof>().Single()));
            Assert.Equal(type.Structure.Layers.Count, layers.MaterialLayers.Count());
        }
    }

    [Fact]
    public void AStairsFlightsStringsAndRailsAreMadeOfItCodedAsItAndMeasured()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<StairType>().First(candidate => candidate.Construction == StairConstruction.Timber);
        var stair = new Stair { TypeId = type.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Start = new Point2D(2000, 2000), Angle = 90, Width = 1000 };
        document.Add(stair);
        var layout = Stairs.Layout(document, stair);
        Assert.Equal((225.0, 200.0, 14), (layout.Going, layout.Rise, layout.Steps.Count(step => step.Kind == StairStepKind.Tread)));

        using var model = IfcExport.Build(document);
        var whole = model.Instances.OfType<IIfcStair>().Single();
        var parts = PartsOf(model, whole);
        Assert.Contains(parts, part => part is IIfcStairFlight);
        Assert.Contains(parts, part => part is IIfcMember);
        Assert.All(parts, part =>
        {
            Assert.Equal(NameOf(whole), NameOf(part));
            Assert.Contains(type.ClassificationCode, CodesOf(part));
        });

        // Open both sides, its balustrades run its pitch line, nosing to nosing: 14 treads of 225 going and 200 rise each side.
        var balustrades = parts.OfType<IIfcRailing>().Single();
        Assert.Equal(2 * 14 * Math.Sqrt(225 * 225 + 200 * 200), Q(Qto(model, balustrades, "Qto_RailingBaseQuantities"), "Length"), 0);
        Assert.True(Q(Qto(model, parts.OfType<IIfcMember>().Single(), "Qto_MemberBaseQuantities"), "GrossVolume") > 0);
    }

    [Fact]
    public void ARailsLengthRunsUpItsSlopeAndAlongItsLevels()
    {
        // 3 m on plan rising 4 m - 5 m - then a metre level.
        var railing = new StairRailing(new[] { new StairSidePoint(new Point2D(0, 0), 900), new StairSidePoint(new Point2D(3000, 0), 4900), new StairSidePoint(new Point2D(3000, 1000), 4900) }, false, true);
        Assert.Equal(6000, StairModel.Length(railing), 6);
    }

    [Fact]
    public void ARampsLandingsAreMeasuredAndAllItsPartsMadeOfItAndCoded()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<RampType>().First();
        var ramp = new Ramp { TypeId = type.Id, LevelId = document.Levels[0].Id, Start = new Point2D(-6000, -3000), Angle = 0 };
        document.Add(ramp);
        var landings = Ramps.Layout(document, ramp).Pieces.Where(piece => piece.Kind == RampPieceKind.Landing).ToList();
        Assert.NotEmpty(landings);
        var width = Ramps.Layout(document, ramp).Width;

        using var model = IfcExport.Build(document);
        var whole = model.Instances.OfType<IIfcRamp>().Single();
        Assert.NotNull(NameOf(whole));
        var parts = PartsOf(model, whole);
        Assert.All(parts, part => Assert.Contains(type.ClassificationCode, CodesOf(part)));
        Assert.All(parts.Where(part => part is not IIfcRailing), part => Assert.Equal(NameOf(whole), NameOf(part)));

        // Each landing as wide as the ramp and as long, 1.2 m square: its area and its perimeter.
        var slabs = parts.OfType<IIfcSlab>().ToList();
        Assert.Equal(landings.Count, slabs.Count);
        Assert.All(slabs, slab =>
        {
            var set = Qto(model, slab, "Qto_SlabBaseQuantities");
            Assert.Equal(width * width / 1e6, Q(set, "GrossArea"), 4);
            Assert.Equal(4 * width, Q(set, "Perimeter"), 1);
        });
        Assert.True(Q(Qto(model, parts.OfType<IIfcMember>().Single(), "Qto_MemberBaseQuantities"), "GrossVolume") > 0);
    }

    [Fact]
    public void ACurtainWallsPanelsAreMeasuredByTheirFacesAndItIsMadeOfItsFramingAndGlass()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<CurtainWallType>().First(candidate => candidate.Name.Contains("Storefront 1500"));
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);

        using (var model = IfcExport.Build(document))
        {
            // Four bays by two, between five mullions and three transoms 50 wide: (6000 - 250) by (3000 - 150) of glass, through its thickness.
            var glass = (6000 - 5 * 50) * (3000 - 3 * 50) / 1e6;
            var panels = model.Instances.OfType<IIfcPlate>().Single();
            var set = Qto(model, panels, "Qto_PlateBaseQuantities");
            Assert.Equal(glass, Q(set, "GrossArea"), 4);
            Assert.Equal(glass * type.PanelThickness / 1000, Q(set, "GrossVolume"), 6);

            var curtain = model.Instances.OfType<IIfcCurtainWall>().Single();
            var made = Assert.IsAssignableFrom<IIfcMaterialConstituentSet>(MadeOf(curtain));
            Assert.Equal(new[] { "Framing", "Glazing" }, made.MaterialConstituents.Select(constituent => constituent.Name.ToString()).OrderBy(name => name));
            var framing = made.MaterialConstituents.Single(constituent => constituent.Name == "Framing").Material.Name.ToString();
            Assert.All(model.Instances.OfType<IIfcMember>(), mullion => Assert.Equal(framing, NameOf(mullion)));
            Assert.Equal(made.MaterialConstituents.Single(constituent => constituent.Name == "Glazing").Material.Name.ToString(), NameOf(panels));
        }

        using (var model = Ifc2x3Export.Build(document))
        {
            var list = Assert.IsAssignableFrom<IIfcMaterialList>(MadeOf(model.Instances.OfType<IIfcWall>().Single()));
            Assert.Equal(2, list.Materials.Count());
        }
    }

    [Fact]
    public void ACurvedCurtainWallsPanelsAreMeasuredRoundTheirCurve()
    {
        // Bowed: its panels follow the arc, each facet its own way - measured all round, as the straight one is, its glass by its cells.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<CurtainWallType>().First(candidate => candidate.Name.Contains("Storefront 1500"));
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), Bulge = 0.5, TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        Assert.True(wall.IsCurved);
        var cells = CurtainLayout.Of(document, wall)!.Cells.Sum(cell => (cell.ClearTo - cell.ClearFrom) * (cell.ClearTop - cell.ClearBottom)) / 1e6;

        using var model = IfcExport.Build(document);
        var area = Q(Qto(model, model.Instances.OfType<IIfcPlate>().Single(), "Qto_PlateBaseQuantities"), "GrossArea");
        Assert.True(Math.Abs(cells - area) < 0.01 * cells, $"{area:0.0000} m² measured, {cells:0.0000} m² of cells");
        Assert.True(area > (6000 - 5 * 50) * (3000 - 3 * 50) / 1e6 * 1.05, "round the bow, more than across it");
    }

    [Fact]
    public void ARoofWindowIsMeasuredAsTheWindowItIsInBothFiles()
    {
        var (document, roof, _) = DormerToolTests.House(10000, 8000, 40);
        var type = document.TypesOf<RoofWindowType>().First(candidate => candidate.Name.Contains("780 x 980"));
        var window = new RoofWindow { RoofId = roof.Id, LevelId = roof.LevelId, TypeId = type.Id, Location = new Point2D(3500, 2400) };
        document.Add(window);
        var frame = document.FindMaterial(type.FrameMaterialId)!.Name;

        using (var model = IfcExport.Build(document))
        {
            var ifcWindow = model.Instances.OfType<IIfcWindow>().Single();
            var set = Qto(model, ifcWindow, "Qto_WindowBaseQuantities");
            Assert.Equal((780.0, 980.0, 3520.0, 0.7644), (Q(set, "Width"), Q(set, "Height"), Q(set, "Perimeter"), Q(set, "Area")));
            Assert.Equal(frame, NameOf(ifcWindow));
        }

        using (var model = Ifc2x3Export.Build(document))
        {
            var ifcWindow = model.Instances.OfType<IIfcWindow>().Single();
            Assert.Equal(0.7644, Q(Qto(model, ifcWindow, "BaseQuantities"), "Area"), 4);
            Assert.Equal(frame, NameOf(ifcWindow));
        }
    }

    /// <summary>A house with a chimney, a gutter and a fascia along its eaves, a downpipe off the gutter, a strip footing under a wall and copper pipework.</summary>
    private static (BimDocument Document, Chimney Chimney, Gutter Gutter, Fascia Fascia, Downpipe Downpipe, WallFooting Footing) Dressed()
    {
        var (document, roof, _) = DormerToolTests.House(10000, 8000, 40);
        var chimney = new Chimney { LevelId = document.Levels[0].Id, Location = new Point2D(2000, 2900) };
        document.Add(chimney);
        var gutter = new Gutter { RoofId = roof.Id, LevelId = roof.LevelId, TypeId = document.TypesOf<GutterType>().First(type => type.Name.Contains("Half Round")).Id };
        gutter.EdgeIds.AddRange(RoofEdgeSweeps.GutterEdges(document, roof));
        document.Add(gutter);
        var fascia = new Fascia { RoofId = roof.Id, LevelId = roof.LevelId, TypeId = document.TypesOf<FasciaType>().First(type => type.Name.Contains("White")).Id };
        fascia.EdgeIds.AddRange(RoofEdgeSweeps.FasciaEdges(document, roof));
        document.Add(fascia);
        var downpipe = new Downpipe { GutterId = gutter.Id, LevelId = gutter.LevelId, Location = new Point2D(5000, -400) };
        document.Add(downpipe);
        var footing = new WallFooting { WallId = document.Walls.First().Id, TypeId = document.TypesOf<FootingType>().First(type => type.Kind == FootingKind.Strip).Id, LevelId = document.Levels[0].Id };
        document.Add(footing);
        var copper = document.TypesOf<Core.Mep.PipeType>().First(type => type.Material == Core.Mep.PipeMaterial.Copper);
        document.Add(new Core.Mep.Pipe { TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(500, 1000), End = new Point2D(3000, 1000), StartOffset = 2400, EndOffset = 2400, Diameter = 22 });
        document.Add(new Core.Mep.Pipe { TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(3000, 1000), End = new Point2D(3000, 3000), StartOffset = 2400, EndOffset = 2400, Diameter = 22 });
        return (document, chimney, gutter, fascia, downpipe, footing);
    }

    [Fact]
    public void WhatWentOutMadeOfNothingIsMadeOfWhatItIsInBothFiles()
    {
        var (document, chimney, gutter, fascia, downpipe, footing) = Dressed();
        var plastic = document.FindMaterial(document.FindType<GutterType>(gutter.TypeId)!.MaterialId)!.Name;
        var board = document.FindMaterial(document.FindType<FasciaType>(fascia.TypeId)!.MaterialId)!.Name;

        foreach (var build in new Func<BimDocument, Xbim.Ifc.IfcStore>[] { doc => IfcExport.Build(doc), doc => Ifc2x3Export.Build(doc) })
        {
            using var model = build(document);
            IIfcProduct Of(Guid each) =>
                model.Instances.OfType<IIfcProduct>().Single(product => product.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(each).ToString());

            // A masonry chimney in the project's brick - placed with no type, coded as the masonry chimney it is built as; the gutter and its
            // downpipe in its PVC-U, the fascia in its painted timber.
            Assert.Contains("Brick", NameOf(Of(chimney.Id)));
            Assert.Equal(Guid.Empty, chimney.TypeId);
            Assert.Equal("Ss_37_17_13_50", Assert.Single(CodesOf(Of(chimney.Id))));
            Assert.Equal(plastic, NameOf(Of(gutter.Id)));
            Assert.Equal(plastic, NameOf(Of(downpipe.Id)));
            Assert.Equal(board, NameOf(Of(fascia.Id)));
            Assert.NotNull(MadeOf(Of(footing.Id)));
            var pipework = model.Instances.OfType<IIfcProduct>().Where(product => product.Name?.ToString().Contains("bend", StringComparison.OrdinalIgnoreCase) == true || product is IIfcFlowSegment).ToList();
            Assert.Equal(3, pipework.Count);
            Assert.All(pipework, pipe => Assert.Equal("Copper", NameOf(pipe)));

            // The downpipe coded as the PVC-U rainwater pipes it is, titled as the library has it.
            var reference = Of(downpipe.Id).HasAssociations.OfType<IIfcRelAssociatesClassification>().Select(relation => relation.RelatingClassification).OfType<IIfcClassificationReference>().Single();
            Assert.Equal("Pr_65_52_03_88", reference.Identification?.ToString());
            Assert.Equal("Unplasticized polyvinyl chloride (PVC-U) rainwater pipes and fittings", reference.Name?.ToString());
        }

        // The IFC4 file's footing wall: from the footing's top - a metre down, less its thickness - up to the wall, over the wall's outline
        // where it goes down; coded as its footing.
        using (var model = IfcExport.Build(document))
        {
            var type = document.FindType<FootingType>(footing.TypeId)!;
            var stem = model.Instances.OfType<IIfcWall>().Single(wall => wall.Name == "Foundation Wall");
            var set = Qto(model, stem, "Qto_WallBaseQuantities");
            Assert.Equal(1000 - type.Thickness, Q(set, "Height"), 1);
            Assert.Equal(Polygon2D.Area(Footings.StemOutline(document, footing)!) / 1e6, Q(set, "GrossFootprintArea"), 4);
            Assert.Equal(Q(set, "GrossFootprintArea") * Q(set, "Height") / 1000, Q(set, "GrossVolume"), 5);
            Assert.Contains(type.ClassificationCode, CodesOf(stem));
        }

        // The IFC2x3 file's footing as the footing it is, measured as one; its fitting coded as its run's fittings are.
        using (var model = Ifc2x3Export.Build(document))
        {
            var ifcFooting = model.Instances.OfType<Xbim.Ifc2x3.StructuralElementsDomain.IfcFooting>().Single();
            Assert.Equal(Xbim.Ifc2x3.StructuralElementsDomain.IfcFootingTypeEnum.STRIP_FOOTING, ifcFooting.PredefinedType);
            Assert.True(Q(Qto(model, ifcFooting, "BaseQuantities"), "GrossVolume") > 0);

            var runCode = document.TypesOf<Core.Mep.PipeType>().First(type => type.Material == Core.Mep.PipeMaterial.Copper).ClassificationCode;
            var fitting = model.Instances.OfType<Xbim.Ifc2x3.SharedBldgServiceElements.IfcFlowFitting>().Single();
            Assert.Equal(LibraryClassification.FittingCode(runCode), Assert.Single(CodesOf(fitting)));
        }
    }

    [Fact]
    public void AWallsSweepsAreMadeOfWhatTheyAreMeasuredAndCodedInBothFiles()
    {
        var document = BimDocument.CreateDefault();
        var skirting = document.TypesOf<WallSweepType>().First(type => type.Name.StartsWith("Skirting"));
        Assert.Equal("Pr_35_90_43", skirting.ClassificationCode);
        var wall = new Wall
        {
            Start = new Point2D(0, 0), End = new Point2D(5000, 0), TypeId = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Interior).Id,
            LevelId = document.Levels[0].Id, UnconnectedHeight = 3000
        };
        document.Add(wall);
        var placed = new PlacedSweep { TypeId = skirting.Id, LevelId = wall.LevelId, Side = WallSide.Interior };
        placed.HostWallIds.Add(wall.Id);
        document.Add(placed);
        var material = document.FindMaterial(skirting.MaterialId)!.Name;

        using (var model = IfcExport.Build(document))
        {
            // Five metres of skirting 20 deep and 100 high, its top moulded - 20 by 75 and a slope from 20 to 8 over the last 25, 1850 mm² -
            // 0.00925 m³. Before both its ends faced the same way it was a third of that (2026-12-10).
            var sweeps = model.Instances.OfType<IIfcBuildingElementProxy>().Single(proxy => proxy.Name.ToString().StartsWith("Wall sweeps"));
            Assert.Equal(material, NameOf(sweeps));
            Assert.Contains("Pr_35_90_43", CodesOf(sweeps));
            var volume = Q(Qto(model, sweeps, "Qto_BuildingElementProxyQuantities"), "NetVolume");
            Assert.Equal((20 * 75 + (20 + 8) / 2.0 * 25) * 5000 / 1e9, volume, 9);
        }

        using (var model = Ifc2x3Export.Build(document))
        {
            var proxy = model.Instances.OfType<IIfcProduct>().Single(product => product.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(placed.Id).ToString());
            Assert.Equal(material, NameOf(proxy));
            Assert.Contains("Pr_35_90_43", CodesOf(proxy));
        }
    }

    /// <summary>A mesh's volume by the divergence theorem, signed: more than nothing where it is closed and faces out.</summary>
    private static double Signed(Mesh3D mesh)
    {
        var sum = 0.0;
        for (var i = 0; i + 2 < mesh.Indices.Count; i += 3)
        {
            var (a, b, c) = (mesh.Positions[mesh.Indices[i]], mesh.Positions[mesh.Indices[i + 1]], mesh.Positions[mesh.Indices[i + 2]]);
            sum += (a.X * (b.Y * c.Z - b.Z * c.Y) - a.Y * (b.X * c.Z - b.Z * c.X) + a.Z * (b.X * c.Y - b.Y * c.X)) / 6;
        }
        return sum;
    }

    [Fact]
    public void EverySolidIsClosedAndFacesOutAndTheFilesSayWhichAreNot()
    {
        // The house dressed - a fascia turning from its eaves up its verges, a half-round gutter, a downpipe, a chimney's open fire and its
        // logs - with a cornice returned round the ends and a flipped string course on its walls' type, one more wall of it standing free, a
        // skirting either side of a partition, a flat duct and an upright one.
        var (document, _, _, fascia, downpipe, _) = Dressed();
        var level = document.Levels[0].Id;
        var outside = document.GetWallType(document.Walls.First())!;
        var plaster = document.TypesOf<WallSweepType>().First(type => type.Name.StartsWith("Skirting")).MaterialId;
        outside.Sweeps.Add(new WallSweep(SweepKind.Sweep, SweepProfile.Cornice, WallSide.Exterior, 60, 80, 0, true, plaster, Returns: true));
        outside.Sweeps.Add(new WallSweep(SweepKind.Sweep, SweepProfile.Skirting, WallSide.Exterior, 20, 100, 900, false, plaster, Flip: true, Returns: true));
        document.Add(new Wall { Start = new Point2D(12000, 0), End = new Point2D(15000, 3000), TypeId = outside.Id, LevelId = level, UnconnectedHeight = 2000 });
        var partition = new Wall
        {
            Start = new Point2D(1000, 4000), End = new Point2D(6000, 4000), TypeId = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Interior).Id,
            LevelId = level, UnconnectedHeight = 3000
        };
        document.Add(partition);
        var skirting = document.TypesOf<WallSweepType>().First(type => type.Name.StartsWith("Skirting"));
        var skirtings = new[] { WallSide.Interior, WallSide.Exterior }.Select(side =>
        {
            var placed = new PlacedSweep { TypeId = skirting.Id, LevelId = level, Side = side };
            placed.HostWallIds.Add(partition.Id);
            document.Add(placed);
            return placed;
        }).ToList();
        var ducts = new[] { (new Point2D(1000, 6000), new Point2D(4800, 6000), 2400.0, 2400.0), (new Point2D(8000, 6000), new Point2D(8000, 6000), 400.0, 2400.0) }
            .Select(run => new Core.Mep.Duct
            {
                TypeId = document.TypesOf<Core.Mep.DuctType>().First(type => type.Shape == Core.Mep.DuctShape.Rectangular).Id, LevelId = level,
                Start = run.Item1, End = run.Item2, StartOffset = run.Item3, EndOffset = run.Item4, Width = 300, Height = 150, Kind = Core.Mep.SystemKind.SupplyAir
            }).ToList();
        foreach (var duct in ducts) document.Add(duct);

        // Everything but glass - a pane drawn as its two faces - and a roof's layers, each open where the next lies on it, is a closed solid
        // facing out. Before, a sweep's two ends faced the same way, as did a gutter's, a fascia's, a downpipe's and a log's, a fascia was
        // slit where it turned up a verge, and a level duct faced in.
        var meshes = ModelMeshBuilder.Build(document).Where(mesh => !mesh.IsEmpty).ToList();
        foreach (var mesh in meshes.Where(mesh => mesh.Kind is not (MeshKind.Glazing or MeshKind.Roof)))
        {
            Assert.True(mesh.IsClosed(), $"{mesh.Kind} {mesh.Description} is open");
            Assert.True(Signed(mesh) > 0, $"{mesh.Kind} {mesh.Description} faces in");
        }
        Assert.Contains(meshes, mesh => mesh.Kind == MeshKind.Roof && !mesh.IsClosed());
        Assert.True(meshes.Count(mesh => mesh.Kind == MeshKind.Sweep && document.FindElement(mesh.ElementId) is Wall) >= 2 * 5);

        // By hand: each skirting 1850 mm² over the partition's 5 m; each duct its size over its length - 3.8 m level, 2 m upright.
        foreach (var placed in skirtings)
            Assert.Equal(1850 * 5000.0, BaseQuantities.Volume(meshes.Where(mesh => mesh.ElementId == placed.Id)), 3);
        foreach (var duct in ducts)
        {
            var size = duct.Size(document);
            Assert.Equal(size.Width * size.Height * duct.Length, BaseQuantities.Volume(meshes.Where(mesh => mesh.ElementId == duct.Id)), 3);
        }
        Assert.Equal(new[] { 3800.0, 2000.0 }, ducts.Select(duct => duct.Length));

        // IFC4 says which face sets are closed, and IFC2x3 makes a closed one a solid and an open one a surface - the roof's layers.
        IEnumerable<IIfcRepresentationItem> Body(IModel model, Guid id) => model.Instances.OfType<IIfcProduct>()
            .Single(product => product.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(id).ToString())
            .Representation.Representations.SelectMany(representation => representation.Items);
        using (var model = IfcExport.Build(document))
        {
            foreach (var id in new[] { fascia.Id, downpipe.Id })
                Assert.All(Body(model, id).OfType<IIfcTriangulatedFaceSet>(), faces => Assert.True(faces.Closed?.Value is true));
        }
        using (var model = Ifc2x3Export.Build(document))
        {
            var roof = model.Instances.OfType<Xbim.Ifc2x3.SharedBldgElements.IfcRoof>().Single().Representation.Representations.Single(r => r.RepresentationIdentifier == "Body");
            Assert.Equal("SurfaceModel", roof.RepresentationType.ToString());
            Assert.Contains(roof.Items, item => item is Xbim.Ifc2x3.GeometricModelResource.IfcShellBasedSurfaceModel);
            var pipe = model.Instances.OfType<IIfcProduct>().Single(product => product.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(downpipe.Id).ToString())
                .Representation.Representations.Single();
            Assert.Equal("Brep", pipe.RepresentationType.ToString());
            Assert.All(pipe.Items, item => Assert.IsType<Xbim.Ifc2x3.GeometricModelResource.IfcFacetedBrep>(item));
        }
    }

    [Fact]
    public void TheLibraryCodesWhatItLeftUncoded()
    {
        var document = BimDocument.CreateDefault();
        string? Code(ComponentForm form) => LibraryClassification.CodeFor(document.TypesOf<ComponentType>().First(type => type.Form == form), document);
        Assert.Equal("Pr_40_30_65_65", Code(ComponentForm.Checkout));
        Assert.Equal("Pr_75_50_20", Code(ComponentForm.Thermostat));
        Assert.Equal("Ss_50_70_05_95", Code(ComponentForm.FoulOutfall));

        // A fascia and a soffit by the material they are made of where their names say nothing of it: painted timber, wood trim boards.
        Assert.Equal("Pr_35_90_28_97", LibraryClassification.CodeFor(document.TypesOf<FasciaType>().First(type => type.Name.Contains("White")), document));
        Assert.Equal("Pr_35_90_28_97", LibraryClassification.CodeFor(document.TypesOf<SoffitType>().First(type => type.Name == "Soffit - 12 mm Board"), document));

        // Sweeps by profile and material: the library's plaster skirting an interior trim, its cornice a plaster cornice, its dado rail - a
        // moulding of plaster - nothing; a reveal is cut, not put up. A fascia whose name and material say nothing of what it is: an external trim.
        string? Sweep(string start) => LibraryClassification.CodeFor(document.TypesOf<WallSweepType>().First(type => type.Name.StartsWith(start)), document);
        Assert.Equal("Pr_35_90_43", Sweep("Skirting"));
        Assert.Equal("Pr_35_90_43_62", Sweep("Cornice"));
        Assert.Null(Sweep("Dado Rail"));
        Assert.Null(Sweep("Reveal"));
        Assert.Equal("Pr_35_90_28", LibraryClassification.CodeFor(document.TypesOf<FasciaType>().First(type => type.Name.Contains("Anthracite")), document));

        // A wall named for nothing, all of concrete: a concrete wall.
        var concrete = document.Materials.First(material => material.Name.Contains("Concrete"));
        var plain = new WallType("Generic - 200mm", new Core.Materials.CompoundStructure(new Core.Materials.MaterialLayer(Core.Materials.LayerFunction.Structure, concrete.Id, 200)));
        Assert.Equal("Ss_25_11_16_70", LibraryClassification.CodeFor(plain, document));
        Assert.Null(LibraryClassification.CodeFor(plain));

        // A downpipe by its gutter's material: cast iron by its name, aluminium by its material's, PVC-U where nothing says.
        Assert.Equal("Pr_65_52_03_11", LibraryClassification.DownpipeCode(new GutterType("Gutter - Cast Iron Ogee 115")));
        Assert.Equal("Pr_65_52_03_88", LibraryClassification.DownpipeCode(new GutterType("Gutter - Box 100 x 75")));
        Assert.Equal("Pr_65_52_03_04", LibraryClassification.DownpipeCode(new GutterType("Gutter - 115")
        {
            MaterialId = document.Materials.First(material => material.Name.StartsWith("Aluminium", StringComparison.OrdinalIgnoreCase)).Id
        }, document));
    }

    [Fact]
    public void AFileFromBeforeThisEditionIsBroughtUpOnceAndLeftAsItsUserLeavesItAfter()
    {
        var document = BimDocument.CreateDefault();
        var checkout = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Checkout);
        checkout.ClassificationCode = string.Empty;
        var json = ProjectFile.ToJson(document);
        Assert.Contains($"\"libraryEdition\": {ProjectFile.CurrentLibraryEdition}", json);

        // Saved before the library coded checkouts: coded as it opens.
        var older = json.Replace($"\"libraryEdition\": {ProjectFile.CurrentLibraryEdition},", string.Empty);
        Assert.Equal("Pr_40_30_65_65", ProjectFile.FromJson(older).FindType<ComponentType>(checkout.Id)!.ClassificationCode);

        // Saved since, its code taken off: left off.
        Assert.Equal(string.Empty, ProjectFile.FromJson(json).FindType<ComponentType>(checkout.Id)!.ClassificationCode);
        Assert.Empty(ProjectFile.FromJson(json).NewerFields);
    }
}
