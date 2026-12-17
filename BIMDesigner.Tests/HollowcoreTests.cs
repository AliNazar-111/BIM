using System.Text.Json.Nodes;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Precast prestressed hollowcore floors (round 239): a floor type's layer laid of hollowcore units, a structural topping or a screed over them, and
/// the units checked by BS EN 1992-1-1 as BS EN 1168 has them made. A storey of steel frame 6 m east-west by 7.2 m north-south, a UB 254x146x31
/// round its head, the units spanning north the 7.2 m between the beams on its north and south sides; every figure here worked by hand.
/// </summary>
public class HollowcoreTests
{
    private const string Topped = "Floor - Hollowcore 200mm with 75mm Structural Topping";
    private const string Screeded = "Floor - Hollowcore 150mm with 50mm Screed";

    /// <summary>The frame, its four beams at the head of its posts, the floor over it all of the given type, spanning north.</summary>
    internal static (BimDocument Document, Floor Floor) Frame(string type = Topped)
    {
        var document = BimDocument.CreateDefault();
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 7200), new Point2D(0, 7200) };
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        foreach (var at in corners)
        {
            var column = new Column { TypeId = post.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Location = at, Structural = true };
            document.Add(column);
            document.Add(Footings.Fit(document, column));
        }

        var ub = document.TypesOf<BeamType>().Single(each => each.Name == "UB 254x146x31");
        for (var i = 0; i < 4; i++) document.Add(new Beam { TypeId = ub.Id, LevelId = document.Levels[1].Id, Start = corners[i], End = corners[(i + 1) % 4] });
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().Single(each => each.Name == type).Id, LevelId = document.Levels[1].Id, SpanDirection = 90 };
        floor.SetBoundary(corners);
        document.Add(floor);
        return (document, floor);
    }

    private static HollowcoreType Unit(BimDocument document, string name) => document.TypesOf<HollowcoreType>().Single(unit => unit.Name == name);

    private static StrengthCheck Check(HollowcoreCheck check, string name) => Assert.Single(check.Checks, each => each.Name == name);

    private static HollowcoreCheck Checked(BimDocument document) => Assert.Single(HollowcoreDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));

    [Fact]
    public void ANewProjectHasTheUnitsAndTheFloorsLaidOfThem()
    {
        var document = BimDocument.CreateDefault();
        Assert.Equal(new[] { "HC150", "HC200", "HC250", "HC300", "HC8" }, document.TypesOf<HollowcoreType>().Select(unit => unit.TypeMark).OrderBy(mark => mark));
        var floors = document.TypesOf<FloorType>().Where(type => Hollowcores.In(document, type.Structure) is not null).ToList();
        Assert.Equal(new[] { "PC1", "PC2", "PC3", "PC4", "PC5" }, floors.Select(type => type.TypeMark).OrderBy(mark => mark));

        // The 200 under 75 mm of concrete cast on it, a structural topping: 275 mm all told, the unit layer a structure layer as deep as the units.
        var topped = floors.Single(each => each.Name == Topped);
        var laid = Hollowcores.In(document, topped.Structure)!.Value;
        Assert.Equal((1, "Hollowcore 200 x 1200", 200.0), (laid.Index, laid.Unit.Name, laid.Layer.Thickness));
        Assert.Equal((LayerFunction.Structure, "Concrete, Precast Prestressed"), (laid.Layer.Function, document.FindMaterial(laid.Layer.MaterialId)!.Name));
        Assert.Same(topped.Structure.Layers[0], Hollowcores.ToppingOf(document, topped.Structure, laid.Index));
        Assert.Equal(275, topped.Thickness, 6);

        // The 150 under a 50 mm screed: a finish, not a topping.
        var screeded = floors.Single(each => each.Name == Screeded);
        var under = Hollowcores.In(document, screeded.Structure)!.Value;
        Assert.Null(Hollowcores.ToppingOf(document, screeded.Structure, under.Index));
        Assert.Equal("Sand and Cement Screed", document.FindMaterial(screeded.Structure.Layers[0].MaterialId)!.Name);
    }

    [Fact]
    public void TheTwoHundredUnitHasTheSectionItsCoresLeave()
    {
        var unit = Unit(BimDocument.CreateDefault(), "Hollowcore 200 x 1200");

        // 1200 x 200 less six cores of 140: A = 240,000 - 6 x π x 140²/4 = 147,637 mm², 123.03 mm of concrete a square metre, 2.897 kN/m² at 2400 kg/m³.
        Assert.Equal(147637.2, unit.Area, 1);
        Assert.Equal(123.031, unit.SolidThickness, 3);
        Assert.Equal(2.8966, unit.WeightOf(2400), 4);

        // I = 1200 x 200³/12 - 6 x π x 140⁴/64 = 800 x 10⁶ - 113.14 x 10⁶ = 686.86 x 10⁶ mm⁴; W = I / 100. S over the centroid = 1200 x 200²/8 -
        // 6 x 140³/12 = 6,000,000 - 1,372,000 = 4,628,000 mm³; the webs 1200 - 6 x 140 = 360 mm; the strands 100 - 40 = 60 under the centroid.
        Assert.Equal(686.8555e6, unit.Inertia, tolerance: 100);
        Assert.Equal(6.868555e6, unit.Modulus, tolerance: 1);
        Assert.Equal((4628000.0, 360.0, 60.0), (unit.FirstMoment, unit.WebWidth, unit.Eccentricity));

        // Seven strands of 12.5 mm, 93 mm² each: Ap 651 mm². The cores' middles 100 in from its edge and 200 apart.
        Assert.Equal((93.0, 651.0), (unit.StrandArea, unit.SteelArea));
        Assert.Equal(new[] { 100.0, 300, 500, 700, 900, 1100 }, unit.CoreCentres);

        // Sizes it could not be made to are refused.
        var cores = unit.GetTypeParameters().Single(parameter => parameter.Definition.Name == "Core Diameter");
        Assert.False(cores.TrySet(160.0));
        Assert.Equal(140, unit.CoreDiameter);
        Assert.NotNull(HollowcoreType.Unmade(200, 1200, 8, 140, 40, 7));
        Assert.Null(HollowcoreType.Unmade(200, 1200, 6, 140, 40, 7));
        var prestress = unit.GetTypeParameters().Single(parameter => parameter.Definition.Name == "Prestress after Transfer (N/mm²)");
        Assert.False(prestress.TrySet(1500.0));
        Assert.True(prestress.TrySet(1400.0));
    }

    [Fact]
    public void AHollowcoreFloorWeighsItsUnitsConcreteAndItsTopping()
    {
        // 75 mm of topping, 1.766 kN/m², and the units' 123.03 mm of concrete, 2.897: 4.662 kN/m² - not 275 mm of solid concrete, 6.47.
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        Assert.Equal(4.6624, Loads.Weight(document, type.Structure), 4);

        // Its base quantities: 43.2 m² of it, (75 + 123.03) mm of concrete a square metre, 8.555 m³.
        var set = BaseQuantities.Of(document, floor)!;
        Assert.Equal(43.2e6 * (75 + 123.031), set["NetVolume"]!.Value, tolerance: 1e5);

        // Its material takeoff: the units' concrete net of their cores, 5.315 m³, and the topping's, 3.24.
        var lines = MaterialTakeoff.Lines(document).Where(line => line.TypeName == type.Name).ToList();
        Assert.Equal(43.2e6 * 123.031, lines.Single(line => line.Material == "Concrete, Precast Prestressed").Volume, tolerance: 1e5);
        Assert.Equal(43.2e6 * 75, lines.Single(line => line.Material == "Concrete, Cast In Situ").Volume, tolerance: 1e3);

        // Not a plate: it spans north the 7.2 m onto the beams on its north and south sides.
        Assert.False(AnalyticalModel.IsPlate(document, floor));
        var span = Assert.Single(StructuralLoading.Of(document, AnalyticalModel.Of(document)).Spans);
        Assert.Equal((7200.0, 0.0, 1.5), (Math.Round(span.Span, 6), span.Overhang, span.Imposed));
        Assert.Equal(4.6624, span.Dead, 4);
    }

    [Fact]
    public void TheTwoHundredUnitsUnderTheirToppingCarrySevenPointTwoMetres()
    {
        var (document, _) = Frame();
        var check = Checked(document);
        Assert.Equal(("Hollowcore 200 x 1200", 7200.0, 275.0, 75.0, "C45/55 units, 7 x 12.5 mm strands"), (check.Unit.Name, Math.Round(check.Span, 6), check.Depth, check.Topping, check.Grade));
        Assert.Equal(("Hollowcore, topped", $"{Topped}, First Floor"), (check.Kind, check.Name));

        // As the strands are cut: P0 = 1250 x 651 = 813.75 kN a unit. P0/A = 5.512, P0 e/W = 813,750 x 60 / 6,868,555 = 7.108 N/mm²: the top in
        // tension 1.597 against fctm(t) = 0.30 x 30^⅔ = 2.896; the soffit in compression 12.620 against 0.6 x 30 = 18.
        var top = Check(check, "Top tension as the strands are cut");
        Assert.Equal((1.597, 2.896), (Math.Round(top.Demand, 3), Math.Round(top.Capacity, 3)));
        var soffit = Check(check, "Soffit compression as the strands are cut");
        Assert.Equal((12.620, 18.0), (Math.Round(soffit.Demand, 3), soffit.Capacity));

        // In service, G 4.662 and Q 1.5: frequent 4.662 + 0.5 x 1.5 = 5.412 kN/m², M = 5.412 x 7.2²/8 = 35.07 kNm/m. P = 0.85 x 813.75 = 691.69 kN;
        // the soffit stays within fctm = 0.30 x 45^⅔ = 3.795 up to W (P/A + P e/W + fctm) = 6,868,555 x (4.685 + 6.042 + 3.795) = 99.75 kNm a unit,
        // 83.13 kNm/m. Quasi-permanent 5.112 kN/m², 33.13 kNm/m, its top within 0.45 x 45 = 20.25 up to W (20.25 - 4.685 + 6.042) / 1.2 = 123.67.
        var uncracked = Check(check, "Soffit uncracked");
        Assert.Equal((35.07, 83.13), (Math.Round(uncracked.Demand, 2), Math.Round(uncracked.Capacity, 2)));
        var compression = Check(check, "Top compression");
        Assert.Equal((33.13, 123.67), (Math.Round(compression.Demand, 2), Math.Round(compression.Capacity, 2)));

        // Bending: the worse of 1.35 x 4.662 + 1.5 x 0.7 x 1.5 = 7.869 and 1.25 x 4.662 + 1.5 x 1.5 = 8.078 kN/m²; M = 8.078 x 7.2²/8 = 52.35 kNm/m.
        // The strands strained 1062.5/195,000 by their prestress and more as the concrete crushes - past fp0.1k/1.15 = 1391.3: 905.7 kN a unit. Over
        // the 1200 at 0.85 x 45/1.5 = 25.5 N/mm², 29.60 mm deep - inside the 30 over the cores - so x = 37.00; MRd = 905.7 x (160 - 14.80) = 131.51
        // kNm a unit, 109.59 kNm/m.
        var bending = Check(check, "Bending");
        Assert.Equal((52.35, 109.59), (Math.Round(bending.Demand, 2), Math.Round(bending.Capacity, 2)));
        Assert.Contains("x 37.0 mm, strands at 1391 N/mm²", bending.Note);

        // Shear in the webs, uncracked: lpt = 1.25 x 0.19 x 12.5 x 1250 / (3.2 x 0.7 x 2.896/1.5) = 857.9 mm, lpt2 1029.5; lx = 75 + 100 = 175, αl 0.170;
        // σcp = 0.9 x 691,688 / 147,637 = 4.217, fctd = 0.7 x 3.795/1.5 = 1.771; VRd,c = 686.86 x 10⁶ x 360 / 4,628,000 x √(1.771² + 0.170 x 4.217 x
        // 1.771) = 53,429 x 2.099 = 112.16 kN a unit, 93.46 kN/m, against V = 8.078 x 7.2/2 = 29.08.
        var shear = Check(check, "Shear");
        Assert.Equal((29.08, 93.46), (Math.Round(shear.Demand, 2), Math.Round(shear.Capacity, 2)));
        Assert.Contains("αl 0.17 - lx 175 of lpt2 1030 mm", shear.Note);

        // Its sag at Ecm / 3 = 36,283 / 3 = 12,094: the quasi-permanent 5.112 kN/m² x 1.2 m brings it 5 x 6.135 x 7200⁴ / (384 x 12,094 x 686.86 x 10⁶)
        // = 25.84 mm down, the strands' 691.69 kN 60 under its centroid 691,688 x 60 x 7200² / (8 x 12,094 x 686.86 x 10⁶) = 32.37 up: it stays 6.5
        // cambered, 0 against span/250. After it is finished only ψ2 x 1.5 = 0.45 kN/m², 2.27 mm against span/500 = 14.4.
        var total = Check(check, "Sag, all told");
        Assert.Equal((0.0, 28.8), (total.Demand, total.Capacity));
        Assert.Contains("25.8 mm down, 32.4 up", total.Note);
        Assert.Contains("stays 6.5 mm cambered up", check.Limits);
        var after = Check(check, "Sag after it is finished");
        Assert.Equal((2.27, 14.4), (Math.Round(after.Demand, 2), after.Capacity));

        // A house of two storeys wants 30 minutes of its structure: an axis distance of 10 mm, 15 more for strands - 25 against the strands' 40.
        Assert.Equal(30, FireDesign.PeriodOf(document).Minutes);
        var fire = Check(check, "Strands' axis distance in a fire");
        Assert.Equal((25.0, 40.0), (fire.Demand, fire.Capacity));

        // The topping taken as weight, not working with the units; what is the maker's said so.
        Assert.Contains("75 mm structural topping is taken as weight on the units", check.Limits);
        Assert.Contains("BS EN 1168 4.3.3", check.Limits);

        // The worst, the soffit's compression as the strands are cut, 12.62 / 18 = 70%: enough.
        Assert.Equal("Soffit compression as the strands are cut", check.Worst!.Name);
        Assert.Equal(0.701, check.Ratio, 3);
        Assert.True(check.Enough);
    }

    [Fact]
    public void OneFiftyUnitsUnderAScreedSagTooFarOverSevenPointTwoMetres()
    {
        var (document, _) = Frame(Screeded);
        var check = Checked(document);
        Assert.Equal(("Hollowcore", 0.0, 150.0), (check.Kind, check.Topping, check.Depth));

        // G: the 104.19 mm of the units' concrete, 2.453 kN/m², and the screed's 50 at 2000, 0.981: 3.434. Bending, 1.25 x 3.434 + 2.25 = 6.542 x
        // 7.2²/8 = 42.39 kNm/m; 7 strands of 9.3, 364 mm² at 1391.3 = 506.4 kN over the 1200 at 25.5, 16.55 deep, x 20.69; MRd = 506.4 x (115 - 8.28)
        // = 54.05 kNm a unit, 45.04 a metre.
        var bending = Check(check, "Bending");
        Assert.Equal((42.39, 45.04), (Math.Round(bending.Demand, 2), Math.Round(bending.Capacity, 2)));

        // After it is finished the screed is on it too: 0.981 + 0.45 = 1.431 kN/m² sags it 5 x 1.717 x 7200⁴ / (384 x 12,094 x 303.14 x 10⁶) = 16.39
        // mm, past span/500 = 14.4.
        var after = Check(check, "Sag after it is finished");
        Assert.Equal((16.39, 14.4), (Math.Round(after.Demand, 2), after.Capacity));
        Assert.Equal("Sag after it is finished", check.Worst!.Name);
        Assert.False(check.Enough);
        Assert.DoesNotContain("structural topping", check.Limits);
    }

    [Fact]
    public void TheBlockReachesIntoTheCoresOfTheTwoFiftyUnit()
    {
        // 9 strands of 12.5, 837 mm² at 1391.3 = 1164.5 kN: over the whole 1200 it would want 38.05 mm at 25.5, past the 35 over the cores. Down to
        // 35 the 1200 holds 42,000 mm²; under it each core's chord narrows the unit - the block 38.55 deep, x = 48.19.
        var unit = Unit(BimDocument.CreateDefault(), "Hollowcore 250 x 1200");
        var (moment, axis, stress) = HollowcoreDesign.Bending(unit);
        Assert.Equal(48.19, axis, 2);
        Assert.Equal(1391.30, stress, 2);
        var (area, _) = HollowcoreDesign.Compressed(unit, 0.8 * axis);
        Assert.Equal(837 * 1600 / 1.15 / 25.5, area, tolerance: 1);
        Assert.Equal(185.31 * 1.2, moment / 1e6, 1);
    }

    [Fact]
    public void ItsToppingOrItsUnitsAreADiaphragmOverTheBeams()
    {
        var (document, floor) = Frame();
        var model = AnalyticalModel.Of(document);
        var diaphragm = Assert.Single(model.Diaphragms);
        Assert.Equal((AnalyticalMaterialKind.Concrete, 75.0, 0.0), (diaphragm.Material.Kind, diaphragm.Thickness, diaphragm.Material.Density));
        Assert.Same(floor, diaphragm.Element);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        Assert.Contains(analysis.Notes, note => note.StartsWith("1 hollowcore floor as a diaphragm", StringComparison.Ordinal));
        Assert.DoesNotContain(analysis.Notes, note => note.Contains("composite slab", StringComparison.Ordinal));

        // Under a screed, the units themselves, their joints grouted: their 104.19 mm of concrete.
        var (screeded, _) = Frame(Screeded);
        Assert.Equal(104.19, Assert.Single(AnalyticalModel.Of(screeded).Diaphragms).Thickness, 2);
    }

    [Fact]
    public void FiveUnitsAreLaidAcrossItAndDrawnWithTheirCores()
    {
        var (document, floor) = Frame();
        var unit = Unit(document, "Hollowcore 200 x 1200");

        // Spanning north, laid side by side from the east edge west: five of 1200 across the 6 m, each the 7.2 m long; the joints between them on plan.
        var planks = Hollowcores.Planks(floor, unit);
        Assert.Equal(5, planks.Count);
        Assert.All(planks, plank => Assert.Equal((1200.0, 0.0, 7200.0), (plank.Width, Math.Round(Assert.Single(plank.Stretches).From, 6), Math.Round(plank.Stretches[0].To, 6))));
        Assert.Equal(new[] { 1200.0, 2400, 3600, 4800 }, Hollowcores.Joints(floor, unit).Select(joint => Math.Round(joint.From.X, 6)).OrderBy(x => x));

        // In 3D: the units' concrete 5 mm in from their edges, round their cores - each a 24-sided figure of 70 round, 12 x 70² x sin 15° = 15,218.6
        // mm²: 5 x 7200 x (1190 x 200 - 6 x 15,218.6) = 5.2808 m³. Over them the topping.
        var meshes = ModelMeshBuilder.Build(document).Where(mesh => mesh.ElementId == floor.Id).ToList();
        var units = Assert.Single(meshes, mesh => mesh.Description == "Concrete, Precast Prestressed");
        Assert.Equal(5 * 7200 * (1190 * 200 - 6 * 12 * 4900 * Math.Sin(Math.PI / 12)), BaseQuantities.Volume(new[] { units }), tolerance: 1e4);
        var (low, high) = ModelMeshBuilder.Bounds(new[] { units })!.Value;
        var top = document.Levels[1].Elevation;
        Assert.Equal((top - 275, top - 75), (Math.Round(low.Z, 6), Math.Round(high.Z, 6)));
        Assert.Equal((5.0, 0.0, 5995.0, 7200.0), (Math.Round(low.X, 6), Math.Round(low.Y, 6), Math.Round(high.X, 6), Math.Round(high.Y, 6)));
    }

    [Fact]
    public void ACutAcrossTheUnitsShowsTheirCores()
    {
        var (document, floor) = Frame();

        // Cut east-west at 3 m: five units, each 1190 wide round its six cores, 200 deep under the topping's 75.
        var marker = new SectionMarker { Start = new Point2D(-1000, 3000), End = new Point2D(7000, 3000), LevelId = document.Levels[0].Id };
        document.Add(marker);
        var units = SectionProjection.Build(document, marker).Pieces.Where(piece => piece.ElementId == floor.Id && piece.Depth == SectionDepth.Cut && piece.Description == "Concrete, Precast Prestressed").ToList();
        Assert.Equal(5, units.Count);
        var top = document.Levels[1].Elevation;
        Assert.All(units, piece => Assert.Equal((1190.0, top - 275, top - 75, 6), (Math.Round(piece.Bounds.Width, 6), piece.Bounds.Bottom, piece.Bounds.Top, piece.Cuts!.Count)));

        // The westmost unit's first core 100 in from its edge at 0 - 1000 + 100 along the cut - at mid-depth, 70 round.
        var west = units.MinBy(piece => piece.Bounds.Left)!;
        var core = west.Cuts!.MinBy(loop => loop.Min(point => point.X))!;
        Assert.Equal((1100 - 70.0, 1100 + 70.0, top - 175 - 70, top - 175 + 70), (Math.Round(core.Min(p => p.X), 6), Math.Round(core.Max(p => p.X), 6), Math.Round(core.Min(p => p.Y), 6), Math.Round(core.Max(p => p.Y), 6)));

        // Along a unit through a core's middle, 100 in from the floor's west edge: the concrete over the core and under it, 30 each.
        var along = new SectionMarker { Start = new Point2D(100, -1000), End = new Point2D(100, 8000), LevelId = document.Levels[0].Id };
        document.Add(along);
        var flanges = SectionProjection.Build(document, along).Pieces.Where(piece => piece.ElementId == floor.Id && piece.Depth == SectionDepth.Cut && piece.Description == "Concrete, Precast Prestressed").ToList();
        Assert.Equal(new[] { (top - 275, top - 245), (top - 105, top - 75) }, flanges.Select(piece => (piece.Bounds.Bottom, piece.Bounds.Top)).OrderBy(each => each.Bottom));
    }

    [Fact]
    public void ItIsBilledAsCompositeWorkOrPrecastUnits()
    {
        // Under its topping, composite concrete work: 43.2 m² at their combined 275 mm; the topping not billed again as in-situ concrete.
        var (document, floor) = Frame();
        var items = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).Where(item => item.From.Contains(floor.Id)).ToList();
        var composite = Assert.Single(items, item => item.Rule == "12.1.3.1.1");
        Assert.Equal(("m2", 43.0), (composite.Unit, composite.Quantity));
        Assert.Contains("200mm units and 75mm topping, 275mm combined thickness; horizontal; reinforcement: 7 nr 12.5mm pre-tensioned strands a unit", composite.Description);
        Assert.DoesNotContain(items, item => item.Rule.StartsWith("11.", StringComparison.Ordinal) || item.Rule.StartsWith("13.", StringComparison.Ordinal));

        // Under a screed, precast concrete goods, 13.1.3.1.2, their span stated; and the screed.
        var (screeded, other) = Frame(Screeded);
        var billed = BillOfQuantities.Of(screeded).Sections.SelectMany(section => section.Items).Where(item => item.From.Contains(other.Id)).ToList();
        var precast = Assert.Single(billed, item => item.Rule == "13.1.3.1.2");
        Assert.Equal("m2", precast.Unit);
        Assert.Contains("prestressed hollowcore floor units, 150mm thick, 1200mm wide; reinforcement: 7 nr 9.3mm pre-tensioned strands a unit; span 7.20m", precast.Description);
        Assert.Single(billed, item => item.Rule == "28.1.2.1");
    }

    [Fact]
    public void ItsUnitsAreKeptInTheFileAndAnOlderFileIsGivenTheLibrary()
    {
        var (document, floor) = Frame();
        var unit = Unit(document, "Hollowcore 200 x 1200");
        (unit.Strands, unit.StrandDiameter, unit.Prestress, unit.Losses, unit.Bearing, unit.TypeMark) = (8, 12.9, 1300, 18, 100, "U-200");

        var json = ProjectFile.ToJson(document);
        var back = ProjectFile.FromJson(json);
        var opened = Unit(back, "Hollowcore 200 x 1200");
        Assert.Equal((unit.Id, 200.0, 1200.0, 6, 140.0, 8, 12.9, 40.0), (opened.Id, opened.Depth, opened.Width, opened.Cores, opened.CoreDiameter, opened.Strands, opened.StrandDiameter, opened.StrandHeight));
        Assert.Equal((45.0, 30.0, 1300.0, 18.0, 100.0, "U-200"), (opened.Strength, opened.TransferStrength, opened.Prestress, opened.Losses, opened.Bearing, opened.TypeMark));
        Assert.Equal(opened.Id, Hollowcores.In(back, back.FindType<SlabType>(floor.TypeId)!.Structure)!.Value.Unit.Id);
        Assert.Equal(5, back.TypesOf<HollowcoreType>().Count());

        // A file from before hollowcore: none in it, nor floors of it - the library's are added as it opens.
        var older = JsonNode.Parse(json)!.AsObject();
        Assert.True(older.Remove("hollowcoreTypes"));
        var slabs = older["slabTypes"]!.AsArray();
        foreach (var each in slabs.Where(each => ((string)each!["name"]!).StartsWith("Floor - Hollowcore", StringComparison.Ordinal)).ToList()) slabs.Remove(each);
        older["slabs"]!.AsArray().Clear();
        var given = ProjectFile.FromJson(older.ToJsonString());
        Assert.Equal(5, given.TypesOf<HollowcoreType>().Count());
        Assert.Equal(5, given.TypesOf<FloorType>().Count(each => Hollowcores.In(given, each.Structure) is not null));
    }

    [Fact]
    public void ItGoesOutToIfcWithItsUnits()
    {
        var (document, floor) = Frame();
        using var model = IfcExport.Build(document);
        var slab = Assert.Single(model.Instances.OfType<IIfcSlab>(), each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(floor.Id).ToString());
        var set = model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(slab))
            .Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Single(each => each.Name == "HollowcoreUnits");
        string Value(string name) => set.HasProperties.OfType<IIfcPropertySingleValue>().Single(each => each.Name == name).NominalValue!.Value.ToString()!;
        Assert.Equal(("Hollowcore 200 x 1200", "C45/55", "True"), (Value("UnitType"), Value("ConcreteGrade"), Value("StructuralTopping")));
        Assert.Equal((200.0, 1200.0, 6.0, 140.0, 7.0, 12.5, 40.0, 5.0), (double.Parse(Value("UnitDepth")), double.Parse(Value("UnitWidth")), double.Parse(Value("Cores")),
            double.Parse(Value("CoreDiameter")), double.Parse(Value("Strands")), double.Parse(Value("StrandDiameter")), double.Parse(Value("StrandAxisDistance")), double.Parse(Value("UnitsLaid"))));
        Assert.Equal(Math.PI / 2, double.Parse(Value("SpanDirection")), 6);
        Assert.Contains(model.Instances.OfType<IIfcMaterialLayer>(), each => each.Description?.ToString()?.StartsWith("Hollowcore 200 x 1200 precast prestressed hollowcore units, 6 cores of 140 mm", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ADeeperUnitDeepensItsFloorsAndAUnitInUseIsKept()
    {
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        var unit = Unit(document, "Hollowcore 200 x 1200");
        var depth = unit.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Unit Depth");
        var history = new UndoStack();
        Assert.True(depth.TrySet(250.0));
        history.Record(new ParameterChangeCommand(depth, 200.0, 250.0));
        Assert.Equal((250.0, 325.0), (Hollowcores.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));
        history.Undo();
        Assert.Equal((200.0, 200.0, 275.0), (unit.Depth, Hollowcores.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));

        // The floor type's Hollowcore Units chosen afresh: the layer takes the new units and their depth.
        var choice = type.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Hollowcore Units");
        Assert.True(choice.TrySet("Hollowcore 300 x 1200"));
        Assert.Equal(("Hollowcore 300 x 1200", 300.0), (Hollowcores.In(document, type.Structure)!.Value.Unit.Name, Hollowcores.In(document, type.Structure)!.Value.Layer.Thickness));
        choice.TrySet("Hollowcore 200 x 1200");

        // Laid in the floor type its floor is of: not purged with the unused, though nothing is placed from it; duplicated with its sizes.
        Assert.Equal(new SlabType[] { type }, Hollowcores.UsedBy(document, unit));
        var unused = Purging.Find(document).Types;
        Assert.DoesNotContain(unit, unused);
        Assert.Contains(Unit(document, "Hollowcore 250 x 1200"), unused);
        Assert.True(TypeDuplicates.CanDuplicate(unit));
        var copy = (HollowcoreType)TypeDuplicates.Duplicate(unit, "Hollowcore 200 x 1200 (2)")!;
        Assert.Equal((unit.Depth, unit.Cores, unit.Strands, unit.Prestress), (copy.Depth, copy.Cores, copy.Strands, copy.Prestress));

        // A new floor of a hollowcore type spans its short way.
        var outline = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 7200), new Point2D(0, 7200) };
        Assert.Equal(0.0, Decks.SpanFor(document, type.Id, outline, null));
    }

    [Fact]
    public void AUsProjectsUnitsAreLeftToTheirMaker()
    {
        var (document, _) = Frame();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Ada;
        var check = Checked(document);
        Assert.Empty(check.Checks);
        Assert.Equal("ACI 318-19", check.By);
        Assert.Contains("PCI Design Handbook", check.Limits);
    }
}
