using System.Text.Json.Nodes;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Cross laminated timber floors and walls (round 240): a floor or wall type's layer made of CLT panels, the panels checked by BS EN 1995-1-1 and
/// BS EN 1995-1-2 with the UK National Annex, a metre at a time by the γ method of Annex B. A house's storey 6 m east-west by 4.5 m north-south, four
/// 100 mm CLT walls on their footings carrying a floor of 160 mm panels under a 50 mm screed spanning north the 4.5 m; every figure worked by hand.
/// </summary>
public class CltTests
{
    private const string Screeded = "Floor - CLT 160mm with 50mm Screed";
    private const string Ceiled = "Floor - CLT 200mm with 65mm Screed and Plasterboard Ceiling";
    private const string Bare = "CLT Wall - 100mm";

    /// <summary>The storey: its four walls bearing, south, east, north and west, on their footings, and the floor over them spanning north.</summary>
    internal static (BimDocument Document, Floor Floor, List<Wall> Walls) Box(string type = Screeded)
    {
        var document = BimDocument.CreateDefault();
        var wallType = document.TypesOf<WallType>().Single(each => each.Name == Bare);
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4500), new Point2D(0, 4500) };
        var walls = Enumerable.Range(0, 4).Select(i => new Wall
        {
            Start = corners[i], End = corners[(i + 1) % 4], TypeId = wallType.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, StructuralUsage = StructuralUsage.Bearing
        }).ToList();
        foreach (var wall in walls) document.Add(wall);
        foreach (var wall in walls) document.Add(Footings.Fit(document, wall));
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().Single(each => each.Name == type).Id, LevelId = document.Levels[1].Id, SpanDirection = 90 };
        floor.SetBoundary(corners);
        document.Add(floor);
        return (document, floor, walls);
    }

    private static CltType Panel(BimDocument document, string mark) => document.TypesOf<CltType>().Single(panel => panel.TypeMark == mark);

    private static StrengthCheck Check(IEnumerable<StrengthCheck> checks, string name) => Assert.Single(checks, each => each.Name == name);

    private static CltCheck Checked(BimDocument document) => Assert.Single(CltDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));

    [Fact]
    public void ANewProjectHasThePanelsAndTheFloorsAndWallsMadeOfThem()
    {
        var document = BimDocument.CreateDefault();
        var panels = document.TypesOf<CltType>().OrderBy(panel => panel.Thickness).ToList();
        Assert.Equal(new[] { "30-40-30", "40-40-40", "40-20-20-20-40", "40-20-40-20-40", "40-40-40-40-40", "80-20-40-20-80" }, panels.Select(panel => panel.LayUp));
        Assert.Equal(new[] { 100.0, 120, 140, 160, 200, 240 }, panels.Select(panel => panel.Thickness));
        Assert.All(panels, panel => Assert.Equal(("C24", 2400.0, 1.0, 50.0), (panel.Grade, panel.Width, panel.RollingShear, panel.RollingModulus)));

        // The 240: its outer layers each two 40 mm boards glued the same way, one 80 mm layer - 160 mm of it along, 40 across.
        var deep = Panel(document, "CLT240");
        Assert.Equal(("CLT 240, 5 layers 80-20-40-20-80", 200.0, 40.0), (deep.Name, deep.Along, deep.Across));

        var floors = document.TypesOf<FloorType>().Where(type => Clts.In(document, type.Structure) is not null).ToList();
        Assert.Equal(new[] { "CL1", "CL2", "CL3" }, floors.Select(type => type.TypeMark).OrderBy(mark => mark));
        var walls = document.TypesOf<WallType>().Where(type => Clts.In(document, type.Structure) is not null).ToList();
        Assert.Equal(new[] { "CLW1", "CLW2" }, walls.Select(type => type.TypeMark).OrderBy(mark => mark));

        // The 160 under 50 mm of screed: 210 mm, its panel layer a structure layer of cross laminated timber as thick as the panels.
        var screeded = floors.Single(type => type.Name == Screeded);
        var laid = Clts.In(document, screeded.Structure)!.Value;
        Assert.Equal((1, "CLT 160, 5 layers 40-20-40-20-40", 160.0, LayerFunction.Structure), (laid.Index, laid.Panel.Name, laid.Layer.Thickness, laid.Layer.Function));
        Assert.Equal(210, screeded.Thickness, 6);
        var timber = document.FindMaterial(laid.Layer.MaterialId)!;
        Assert.Equal(("Cross Laminated Timber", 470.0, "D-s2, d0"), (timber.Name, timber.Density, timber.ReactionToFire));

        // Their fire resistance is not claimed on the types - a panel's period hangs on its load, its maker's assessment's to give; the analysis
        // checks each by BS EN 1995-1-2 for the building's period.
        Assert.All(floors, type => Assert.Equal(FireRatings.NotRated, type.FireRating));
        Assert.All(walls, type => Assert.Equal(FireRatings.NotRated, type.FireRating));

        // The 200 under 65 of screed with a 15 mm plasterboard ceiling: 280 mm. The lined wall 12.5 + 120 + 12.5 = 145.
        Assert.Equal(280, floors.Single(type => type.Name == Ceiled).Thickness, 6);
        Assert.Equal(145, walls.Single(type => type.TypeMark == "CLW2").Width, 6);

        // Its weight: the screed's 50 mm at 2000 kg/m³, 0.981 kN/m², and the panels' 160 at 470, 0.738: 1.719.
        Assert.Equal(1.7187, Loads.Weight(document, screeded.Structure), 4);
    }

    [Fact]
    public void TheOneSixtyPanelOverFourPointFiveMetresByAnnexB()
    {
        // Its three lengthwise layers of 40 the parts, the two cross layers of 20 between them the joints. Each outer part slips over the 20 against the
        // middle one, held: γ = 1 / (1 + π² x 11,000 x 40,000 x 20 / (50 x 1000 x 4500²)) = 1 / 1.08578 = 0.92100. The neutral axis at its middle, 80
        // down; the outer parts' middles 60 from it. (EI)ef = 11,000 x 1000 x (3 x 40³/12 + 2 x 0.921 x 40 x 60²) = 3.0937 x 10¹² N mm² a metre.
        var panel = Panel(BimDocument.CreateDefault(), "CLT160");
        var section = CltDesign.Section(panel.Layers, 4500, 11000, 50)!;
        Assert.Equal(new[] { 0.92100, 1, 0.92100 }, section.Parts.Select(part => Math.Round(part.Gamma, 5)));
        Assert.Equal(new[] { -60.0, 0, 60 }, section.Parts.Select(part => Math.Round(part.Offset, 6)));
        Assert.Equal((80.0, 120000.0), (Math.Round(section.Axis, 6), section.Area));
        Assert.Equal(3.09372e12, section.Stiffness, tolerance: 1e7);
        Assert.Equal(new[] { (40.0, 20.0), (100.0, 20.0) }, section.Joints);

        // Under 10 kNm a metre the outer lamellas' edge: (0.921 x 60 + 20) x 11,000 x 10⁷ / 3.0937 x 10¹² = 2.676 N/mm². Under 10 kN a metre the
        // rolling shear across a cross layer: 0.921 x 40 x 60 x 11,000 x 10⁴ / 3.0937 x 10¹² = 0.0786; along the middle layer at the axis, with its
        // own 20 below it, (0.921 x 40 x 60 + 20²/2) x 11,000 x 10⁴ / 3.0937 x 10¹² = 0.0857.
        Assert.Equal(2.676, section.EdgeStress(1e7), 3);
        Assert.Equal(0.0786, section.RollingShear(1e4), 4);
        Assert.Equal(0.0857, section.LengthwiseShear(1e4), 4);

        // Across it only the cross layers: 20 each, their middles 50 and 110 down, 30 either side of 80: 11,000 x 1000 x (2 x 20³/12 + 2 x 20 x 30²)
        // = 4.1067 x 10¹¹.
        Assert.Equal(4.10667e11, CltDesign.CrossStiffness(panel), tolerance: 1e6);

        // No lengthwise layer: nothing to work.
        Assert.Null(CltDesign.Section(new[] { (20.0, false) }, 4500, 11000, 50));
    }

    [Fact]
    public void TheFloorCarriesItsFourPointFiveMetres()
    {
        var (document, floor, _) = Box();
        var check = Checked(document);
        Assert.Equal(($"{Screeded}, First Floor", "CLT 160, 5 layers 40-20-40-20-40", 4500.0, 160.0, "C24 lamellas, 40-20-40-20-40"), (check.Name, check.Of, Math.Round(check.Span, 6), check.Depth, check.Grade));
        Assert.Equal(("CLT", "BS EN 1995-1-1, BS EN 1995-1-2 and the UK National Annex"), (check.Kind, check.By));
        Assert.Same(floor, check.Floor);

        // G 1.719 and a house's Q 1.5: 1.35 G alone at kmod 0.6, 2.320 / 0.6 = 3.87, asks less than 1.25 G + 1.5 Q = 4.398 at 0.8, 5.50. M = 4.398 x
        // 4.5²/8 = 11.134 kNm a metre: (0.921 x 60 + 20) x 11,000 x 11.134 x 10⁶ / 3.0937 x 10¹² = 2.979 N/mm² against 0.8 x 24 / 1.25 = 15.36.
        var bending = Check(check.Checks, "Bending");
        Assert.Equal((2.979, 15.36), (Math.Round(bending.Demand, 3), Math.Round(bending.Capacity, 6)));
        Assert.Contains("γ 0.92 its outer layers", bending.Note);
        Assert.Contains("kmod 0.8", bending.Under);

        // V = 4.398 x 2.25 = 9.896 kN a metre: rolling shear 0.0778 against 0.8 x 1.0 / 1.25 = 0.64; along the middle layer 0.0848 against 0.8 x 0.67
        // x 4.0 / 1.25 = 1.7152.
        var rolling = Check(check.Checks, "Rolling shear");
        Assert.Equal((0.0778, 0.64), (Math.Round(rolling.Demand, 4), Math.Round(rolling.Capacity, 6)));
        var middle = Check(check.Checks, "Shear along its middle layer");
        Assert.Equal((0.0848, 1.7152), (Math.Round(middle.Demand, 4), Math.Round(middle.Capacity, 6)));

        // Its sag: under G 5 x 1.719 x 4500⁴ / (384 x 3.0937 x 10¹²) = 2.966 mm, under Q 2.589; net final 2.966 x 1.8 + 2.589 x (1 + 0.3 x 0.8) =
        // 8.549 against 4500 / 250 = 18.
        var sag = Check(check.Checks, "Sag, net final");
        Assert.Equal((8.549, 18.0), (Math.Round(sag.Demand, 3), sag.Capacity));

        // Its vibration: m = 1719 / 9.81 = 175.2 kg/m²; f1 = π / (2 x 4.5²) x √(3.0937 x 10⁶ / 175.2) = 10.31 Hz, over 8. A kN spread over 4.5 / 1.1 x
        // (4.1067 x 10⁵ / 3.0937 x 10⁶)^¼ = 2.469 m sags it 1000 x 4500³ / (48 x 3.0937 x 10⁹ x 2469) = 0.2485 mm, against a = 16,500 / 4500^1.1 =
        // 1.581. n40 = ((40 / 10.31)² - 1) x (6 / 4.5)⁴ x 3.0937 x 10⁶ / 4.1067 x 10⁵)^¼ = 4.28; v = 4 x (0.4 + 0.6 x 4.28) / (175.2 x 6 x 4.5 +
        // 200) = 2.407 mm/Ns², against b^(f1 ζ - 1) = 96.76^(0.2062 - 1) = 26.53, b = 160 - 40 x 1.581.
        var frequency = Check(check.Checks, "Fundamental frequency");
        Assert.Equal((8.0, 10.31), (frequency.Demand, Math.Round(frequency.Capacity, 2)));
        var point = Check(check.Checks, "Deflection under 1 kN");
        Assert.Equal((0.2485, 1.581), (Math.Round(point.Demand, 4), Math.Round(point.Capacity, 3)));
        Assert.Contains("spread over 2.47 m", point.Note);
        var velocity = Check(check.Checks, "Unit impulse velocity");
        Assert.Equal((2.41, 26.53), (Math.Round(velocity.Demand, 2), Math.Round(velocity.Capacity, 2)));

        // A house of two storeys wants 30 minutes: 0.65 x 30 = 19.5 mm charred into its 40 mm soffit lamella, 26.5 with the 7 mm zero strength layer -
        // 40-20-40-20-13.5 left. G + ψ1 Q = 1.719 + 0.5 x 1.5 = 2.469 kN/m², M = 6.249 kNm a metre. Its last part 13.5 thick, γ = 1 / (1 + π² x
        // 11,000 x 13,500 x 20 / (50 x 1000 x 4500²)) = 0.9719, the axis 62.25 down: the edge stress 3.017 against 1.15 x 24 = 27.6; rolling 0.0601
        // against 1.15 x 1.0.
        Assert.Equal(30, FireDesign.PeriodOf(document).Minutes);
        var fire = Check(check.Checks, "In fire: bending");
        Assert.Equal((3.017, 27.6), (Math.Round(fire.Demand, 3), Math.Round(fire.Capacity, 6)));
        Assert.Equal("REI 30: 19.5 mm charred from its soffit, 26.5 with the zero strength layer, 40-20-40-20-13.5 left", fire.Note);
        Assert.Equal("2.47 kN/m², G + ψ1 Q, ψ1 0.5", fire.Under);
        var fireRolling = Check(check.Checks, "In fire: rolling shear");
        Assert.Equal((0.0601, 1.15), (Math.Round(fireRolling.Demand, 4), Math.Round(fireRolling.Capacity, 6)));

        // The worst, its frequency, 8 / 10.31 = 78%: enough. What is not checked said so.
        Assert.Equal("Fundamental frequency", check.Worst!.Name);
        Assert.Equal(0.776, check.Ratio, 3);
        Assert.True(check.Enough);
        Assert.Contains("its panels' joints and their screws, its bearings across the grain", check.Limits);
    }

    [Fact]
    public void TheFireBurnsThroughEachLamellaInTurn()
    {
        // Bare, 30-40-30 from the fire's face: 0.65 a minute reaches the first glue line at 30 / 0.65 = 46.15 minutes; the 30 falls and the 40 behind
        // chars at 1.3 for its first 25 mm. By an hour 30 + 13.85 x 1.3 = 48.0 mm, 55.0 with the zero strength layer.
        Assert.Equal((48.0, 55.0), Rounded(CltDesign.Burnt(new[] { 30.0, 40, 30 }, 60)));

        // By 90 minutes: the fast 25 mm done at 65.38, then 0.65 again until the next glue line at 70, reached at 88.46; then 1.3 for 1.54 minutes: 72.0.
        Assert.Equal((72.0, 79.0), Rounded(CltDesign.Burnt(new[] { 30.0, 40, 30 }, 90)));

        // Behind 15 mm of plasterboard: tch = 2.8 x 15 - 14 = 28 minutes. Until then nothing charred, the zero strength layer grown over the 28 minutes:
        // at 20, 20 / 28 x 7 = 5. After it, 1.3 a minute to min(56, 28 + 25 / 1.3) = 47.23, 25 mm; then 0.65 to the hour, 8.30 more: 33.3, 40.3.
        Assert.Equal((0.0, 5.0), Rounded(CltDesign.Burnt(new[] { 40.0, 40, 40, 40, 40 }, 20, 15)));
        Assert.Equal((33.3, 40.3), Rounded(CltDesign.Burnt(new[] { 40.0, 40, 40, 40, 40 }, 60, 15)));

        // What is left from its top once 70 mm has gone from its soffit: the 40 and the 20, and 10 off the middle layer.
        var panel = Panel(BimDocument.CreateDefault(), "CLT160");
        Assert.Equal(new[] { (40.0, true), (20.0, false), (30.0, true) }, CltDesign.Left(panel.Layers, 70));

        // Under the ceiling of the 200 floor, a house's 30 minutes: 2 minutes past tch at 1.3, 2.6 mm; 9.6 with the 7 mm layer.
        var (document, _, _) = Box(Ceiled);
        var fire = Check(Checked(document).Checks, "In fire: bending");
        Assert.Equal("REI 30: 2.6 mm charred from its soffit behind 15 mm of plasterboard counted, 9.6 with the zero strength layer, 40-40-40-40-30.4 left", fire.Note);
        return;

        static (double, double) Rounded((double Charred, double Effective) burnt) => (Math.Round(burnt.Charred, 2), Math.Round(burnt.Effective, 2));
    }

    [Fact]
    public void AWallStandsUnderItsLoadAndTheWind()
    {
        // A metre of the 100 mm wall 3 m high, 20 kN on it, 1 kN/m² of wind, kmod 0.9, standing on a CLT floor. Its parts the two 30s, the 40 between:
        // γ = 1 / (1 + π² x 11,000 x 30,000 x 40 / (50 x 1000 x 3000²)) = 0.7755, the other held; the axis 54.43 from its face, (EI)ef 7.5577 x 10¹¹.
        // i = √(7.5577 x 10¹¹ / (11,000 x 60,000)) = 33.84 mm; λrel = 3000 / 33.84 / π x √(21 / 7400) = 1.503; k = 0.5 x (1 + 0.1 x 1.203 + 1.503²) =
        // 1.6898, kc = 0.4061. 20,000 / 60,000 = 0.333 N/mm² against 0.4061 x 0.9 x 21 / 1.25 = 6.140.
        var panel = Panel(BimDocument.CreateDefault(), "CLT100");
        var checks = CltDesign.WallChecks(panel, 3000, 20, 1.0, 0.9, onClt: true).ToList();
        Assert.Equal(new[] { "Compression with buckling", "Buckling with bending", "Rolling shear under the wind", "Bearing on the floor's panels" }, checks.Select(check => check.Name));
        var compression = Check(checks, "Compression with buckling");
        Assert.Equal((0.3333, 6.140), (Math.Round(compression.Demand, 4), Math.Round(compression.Capacity, 3)));
        Assert.Contains("kc 0.41, λrel 1.50, 60 mm of it upright", compression.Note);

        // The wind's 1.0 x 3²/8 = 1.125 kNm: (0.7755 x 39.43 + 15) x 11,000 x 1.125 x 10⁶ / 7.5577 x 10¹¹ = 0.746 N/mm²; 0.333 / 6.140 + 0.746 / 17.28
        // = 0.0975. Its 1.5 kN of shear across the 40: 0.7755 x 30 x 39.43 x 11,000 x 1500 / 7.5577 x 10¹¹ = 0.0200 against 0.9 x 1.0 / 1.25 = 0.72.
        var both = Check(checks, "Buckling with bending");
        Assert.Equal((0.0975, 1.0), (Math.Round(both.Demand, 4), both.Capacity));
        Assert.Contains("σm 0.75 N/mm²", both.Note);
        var rolling = Check(checks, "Rolling shear under the wind");
        Assert.Equal((0.0200, 0.72), (Math.Round(rolling.Demand, 4), Math.Round(rolling.Capacity, 6)));

        // On the floor's top lamellas across their grain: 20 N/mm over 100 + 30 = 0.154 N/mm² against 0.9 x 2.5 / 1.25 = 1.8.
        var bearing = Check(checks, "Bearing on the floor's panels");
        Assert.Equal((0.1538, 1.8), (Math.Round(bearing.Demand, 4), Math.Round(bearing.Capacity, 6)));

        // No wind, on its footing: compression alone.
        Assert.Equal(new[] { "Compression with buckling" }, CltDesign.WallChecks(panel, 3000, 20, 0, 0.9).Select(check => check.Name));
    }

    [Fact]
    public void ItsWallsAreCheckedAsCltAndTheFloorIsTheirDiaphragm()
    {
        var (document, floor, walls) = Box();
        var model = AnalyticalModel.Of(document);

        // The floor a diaphragm over the walls, of the timber of its layers the lesser way - the 40 across - weighing nothing there.
        var diaphragm = Assert.Single(model.Diaphragms);
        Assert.Same(floor, diaphragm.Element);
        Assert.Equal((AnalyticalMaterialKind.Timber, 40.0, 0.0), (diaphragm.Material.Kind, diaphragm.Thickness, diaphragm.Material.Density));
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        Assert.Contains(analysis.Notes, note => note.StartsWith("1 CLT floor as a diaphragm", StringComparison.Ordinal));

        // Each wall checked as CLT, not as a stud wall: indoors, no wind on it; on its footing, nothing to bear on across the grain. The long walls
        // carry the floor's 4.398 x 4.5 / 2 = 9.90 kN a metre and their own weight, up to 1.35 x 0.461 x 3 = 1.87 more.
        var second = SecondOrderAnalysis.Run(document, analysis);
        var checks = MasonryDesign.Of(document, second).Where(check => check.Panel.Element is Wall).ToList();
        Assert.Equal(4, checks.Count);
        foreach (var check in checks)
        {
            Assert.Equal(("CLT 100, 3 layers 30-40-30, C24 lamellas", "BS EN 1995-1-1 and its UK National Annex", 3000.0), (check.Grade, check.By, check.EffectiveHeight));
            var compression = Assert.Single(check.Checks);
            Assert.Equal(("Compression with buckling", 5.4579), (compression.Name, Math.Round(compression.Capacity, 4)));
            Assert.Contains("bends up its lengthwise layers at their own stiffness", check.Limits);
        }

        foreach (var wall in new[] { walls[0], walls[2] })
            Assert.InRange(checks.Single(check => check.Panel.Element == wall).Checks[0].Demand * 60, 9.90, 11.77);

        // In the house's 30 minutes from its inner face: 26.5 mm gone, 30-40-3.5 left. Its parts 30 and 3.5, (EI)ef 1.3257 x 10¹¹, i = 18.97 mm;
        // λrel 2.682, kc 0.1339: 0.1339 x 1.15 x 21 = 3.234 N/mm².
        var fires = FireDesign.Of(document, second, Array.Empty<MemberCheck>()).Where(fire => fire.Kind == "Wall").ToList();
        Assert.Equal(4, fires.Count);
        foreach (var fire in fires)
        {
            var hot = Assert.Single(fire.Checks);
            Assert.Equal(("In fire: compression with buckling", 3.2336), (hot.Name, Math.Round(hot.Capacity, 4)));
            Assert.StartsWith("19.5 mm charred from its inner face, 26.5 with the zero strength layer, 30-40-3.5 left", hot.Note);
            Assert.True(hot.Ratio < 1);
        }
    }

    [Fact]
    public void AnOutsideWallBendsUnderTheWindBetweenItsFloors()
    {
        // The same walls made outside walls: the wind the loading puts on each reaches its checks, bending it between its foot and the floor - w h²/8
        // over its section by Annex B - with its compression (6.23), and the shear w h/2 rolling its cross layers.
        var (document, _, walls) = Box();
        document.GetWallType(walls[0])!.Function = WallFunction.Exterior;
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        var second = SecondOrderAnalysis.Run(document, StructuralAnalysis.Run(document, model, loading));
        var checks = MasonryDesign.Of(document, second).Where(check => check.Panel.Element is Wall).ToList();
        Assert.Equal(4, checks.Count);
        var panel = Panel(document, "CLT100");
        var section = CltDesign.Section(panel.Layers, 3000, panel.TimberGrade.E0Mean, panel.RollingModulus)!;
        foreach (var check in checks)
        {
            var combined = Check(check.Checks, "Buckling with bending");
            var combination = loading.Combinations.Single(each => each.Name == combined.Under);
            var wind = TimberWallDesign.WindOn(loading, check.Panel, combination);
            Assert.True(wind > 0.1, $"{combined.Under}: {wind}");
            Assert.Contains($"{wind:0.00} kN/m² of wind between its floors, σm {section.EdgeStress(wind * 3000.0 * 3000 / 8):0.00} N/mm²", combined.Note);
            Assert.True(combined.Demand > section.EdgeStress(wind * 3000.0 * 3000 / 8) / (TimberDesign.Kmod(combination) * 24 / 1.25) - 1e-9);
            Assert.True(combined.Demand > Check(check.Checks, "Compression with buckling").Ratio - 0.05);
            var rolling = Check(check.Checks, "Rolling shear under the wind");
            var most = loading.Combinations.Where(each => each.Factored).Max(each => TimberWallDesign.WindOn(loading, check.Panel, each));
            Assert.Equal(Math.Round(section.RollingShear(most * 3000 / 2), 6), Math.Round(rolling.Demand, 6));
            Assert.DoesNotContain(check.Checks, each => each.Name == "Bearing on the floor's panels");
        }
    }

    [Fact]
    public void AWallStandingOnTheFloorsEdgeBearsOnItsPanels()
    {
        // A storey more of the same walls, standing on the floor's edge over those below as a platform's do: their middles on its boundary.
        var (document, _, walls) = Box();
        var second = new Level { Name = "Second Floor", Elevation = 6000 };
        document.AddLevel(second);
        var upper = walls.Select(below => new Wall
        {
            Start = below.Start, End = below.End, TypeId = below.TypeId, LevelId = document.Levels[1].Id, TopLevelId = second.Id, StructuralUsage = StructuralUsage.Bearing
        }).ToList();
        foreach (var wall in upper) document.Add(wall);
        Assert.All(upper, wall => Assert.True(CltDesign.OnClt(document, wall)));
        Assert.All(walls, wall => Assert.False(CltDesign.OnClt(document, wall)));

        // Checked, the upper walls bear on the floor's top lamellas across their grain - over 100 + 30 mm - the lower ones on their footings do not.
        var model = AnalyticalModel.Of(document);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        var checks = MasonryDesign.Of(document, SecondOrderAnalysis.Run(document, analysis)).Where(check => check.Panel.Element is Wall).ToList();
        foreach (var wall in upper)
        {
            var bearing = Check(checks.Single(check => check.Panel.Element == wall).Checks, "Bearing on the floor's panels");
            Assert.Contains("130 mm of the floor, its thickness and 30 to one side, kc,90 1.0, fc,90,k 2.5", bearing.Note);
            Assert.True(bearing.Ratio < 1);
        }

        Assert.All(walls, wall => Assert.DoesNotContain(checks.Single(check => check.Panel.Element == wall).Checks, check => check.Name == "Bearing on the floor's panels"));
    }

    [Fact]
    public void ItsPanelsAreLaidAcrossTheSpanAndCutInSection()
    {
        var (document, floor, walls) = Box();
        var panel = Panel(document, "CLT160");

        // Spanning north, laid side by side from the east edge: 2400, 2400 and the last cut to 1200; their joints at 3600 and 1200 on plan.
        var panels = Clts.Panels(floor, panel);
        Assert.Equal(new[] { 1200.0, 2400, 2400 }, panels.Select(each => Math.Round(each.Width, 6)).OrderBy(width => width));
        Assert.Equal(new[] { 1200.0, 3600 }, Clts.Joints(floor, panel).Select(joint => Math.Round(joint.From.X, 6)).OrderBy(x => x));

        // Along a wall: a 6 m wall stands 2400, 2400 and 1200; a 4.5 m one 2400 and 2100.
        Assert.Equal(new[] { 2400.0, 2400, 1200 }, Clts.WallPanels(6000, Panel(document, "CLT100")));
        Assert.Equal(new[] { 2400.0, 2100 }, Clts.WallPanels(4500, Panel(document, "CLT100")));

        // Cut east-west, across its span: its five layers under the 50 mm screed, the lengthwise ones end on and a shade darker.
        var marker = new SectionMarker { Start = new Point2D(-1000, 2250), End = new Point2D(7000, 2250), LevelId = document.Levels[0].Id };
        document.Add(marker);
        var pieces = SectionProjection.Build(document, marker).Pieces.Where(piece => piece.Depth == SectionDepth.Cut && piece.Description == "Cross Laminated Timber").ToList();
        var cut = document.Materials.Single(material => material.Name == "Cross Laminated Timber").CutColour;
        var endOn = SectionProjection.EndGrain(cut);
        Assert.Equal(new ColourRgb(164, 142, 104), endOn);
        var top = document.Levels[1].Elevation;
        var bands = pieces.Where(piece => piece.ElementId == floor.Id).GroupBy(piece => (Math.Round(piece.Bounds.Top, 6), Math.Round(piece.Bounds.Bottom, 6))).OrderByDescending(band => band.Key.Item1).ToList();
        Assert.Equal(new[] { (top - 50, top - 90), (top - 90, top - 110), (top - 110, top - 150), (top - 150, top - 170), (top - 170, top - 210) }, bands.Select(band => band.Key));
        Assert.Equal(new[] { endOn, cut, endOn, cut, endOn }, bands.Select(band => band.Select(piece => piece.Fill).Distinct().Single()));

        // The east wall cut across: its 30, 40 and 30, the cross layer level along the wall and so end on.
        var wall = pieces.Where(piece => piece.ElementId == walls[1].Id).OrderBy(piece => piece.Bounds.Left).ToList();
        Assert.Equal(new[] { 30.0, 40, 30 }, wall.Select(piece => Math.Round(piece.Bounds.Width, 6)));
        Assert.Equal(new[] { cut, endOn, cut }, wall.Select(piece => piece.Fill));
    }

    [Fact]
    public void ItIsBilledAsDeckingAndWallPanels()
    {
        // The floor's panels as decking, 6 x 4.5 = 27 m², the screed on its own; not as sawn timber.
        var (document, floor, walls) = Box();
        var items = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).ToList();
        var onFloor = items.Where(item => item.From.Contains(floor.Id)).ToList();
        var decking = Assert.Single(onFloor, item => item.Rule == "16.4.2.1");
        Assert.Equal(("m2", 27.0), (decking.Unit, decking.Quantity));
        Assert.Equal("Decking; cross laminated timber floor panels, 160mm finished thickness, 5 layers 40-20-40-20-40mm of C24 lamellas, panels 2400mm wide; over 600mm wide; horizontal", decking.Description);
        Assert.Single(onFloor, item => item.Rule == "28.1.2.1");
        Assert.DoesNotContain(onFloor, item => item.Description.Contains("Cross Laminated Timber", StringComparison.Ordinal));

        // The walls' panels by number, each size its own item: the two 6 m walls 2400, 2400 and 1200 each, the 4.5 m ones 2400 and 2100.
        var panels = items.Where(item => item.Rule == "16.2.1.4").ToDictionary(item => item.Description, item => (item.Unit, item.Quantity));
        string Of(int width) => $"Engineered or prefabricated members; wall panels, {width} x 3000mm, 100mm cross laminated timber in 3 layers 30-40-30mm of C24 lamellas";
        Assert.Equal(new Dictionary<string, (string, double)> { [Of(2400)] = ("nr", 6), [Of(1200)] = ("nr", 2), [Of(2100)] = ("nr", 2) }, panels);
        Assert.DoesNotContain(items.Where(item => walls.Any(wall => item.From.Contains(wall.Id))), item => item.Rule != "16.2.1.4" && item.Description.Contains("timber", StringComparison.OrdinalIgnoreCase));

        // An east wall lined both faces: its plasterboard, 2 x 4.5 x 3 = 27 m², lines the panels, not masonry.
        walls[1].TypeId = document.TypesOf<WallType>().Single(each => each.Name == "CLT Wall - 120mm Lined Both Faces 145mm").Id;
        var lining = Assert.Single(BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items), item => item.Rule == "20.11.1");
        Assert.Equal(("Proprietary linings to walls; Gypsum Plasterboard, 12.5mm; over 300mm wide on face; nature of base: cross laminated timber panels", "m2", 27.0),
            (lining.Description, lining.Unit, Math.Round(lining.Quantity, 6)));
    }

    [Fact]
    public void ItsPanelsAreKeptInTheFileAndAnOlderFileIsGivenTheLibrary()
    {
        var (document, floor, walls) = Box();
        var panel = Panel(document, "CLT160");
        (panel.Width, panel.Grade, panel.RollingShear, panel.RollingModulus, panel.TypeMark) = (3000, "C16", 0.8, 60, "P-160");

        var json = ProjectFile.ToJson(document);
        var back = ProjectFile.FromJson(json);
        var opened = back.TypesOf<CltType>().Single(each => each.Id == panel.Id);
        Assert.Equal((panel.Name, "40-20-40-20-40", 3000.0, "C16", 0.8, 60.0, "P-160"), (opened.Name, opened.LayUp, opened.Width, opened.Grade, opened.RollingShear, opened.RollingModulus, opened.TypeMark));
        Assert.Equal(opened.Id, Clts.In(back, back.FindType<SlabType>(floor.TypeId)!.Structure)!.Value.Panel.Id);
        Assert.Equal(Panel(back, "CLT100").Id, Clts.In(back, back.All<Wall>().Single(each => each.Id == walls[0].Id))!.Value.Panel.Id);
        Assert.Equal(6, back.TypesOf<CltType>().Count());

        // A file from before CLT: none in it, nor the floors and walls of it - the library's are added as it opens.
        var older = JsonNode.Parse(ProjectFile.ToJson(BimDocument.CreateDefault()))!.AsObject();
        Assert.True(older.Remove("cltTypes"));
        foreach (var list in new[] { "slabTypes", "wallTypes" })
        {
            var types = older[list]!.AsArray();
            foreach (var each in types.Where(each => ((string)each!["name"]!).Contains("CLT", StringComparison.Ordinal)).ToList()) types.Remove(each);
        }

        var given = ProjectFile.FromJson(older.ToJsonString());
        Assert.Equal(6, given.TypesOf<CltType>().Count());
        Assert.Equal(3, given.TypesOf<FloorType>().Count(each => Clts.In(given, each.Structure) is not null));
        Assert.Equal(2, given.TypesOf<WallType>().Count(each => Clts.In(given, each.Structure) is not null));

        // A panel's layer the file says is of panels it no longer holds: an ordinary layer again.
        var lost = JsonNode.Parse(json)!.AsObject();
        lost["cltTypes"]!.AsArray().Clear();
        var without = ProjectFile.FromJson(lost.ToJsonString());
        Assert.Null(Clts.In(without, without.FindType<SlabType>(floor.TypeId)!.Structure));
    }

    [Fact]
    public void ItGoesOutToIfcWithItsPanels()
    {
        var (document, floor, walls) = Box();
        using var model = IfcExport.Build(document);
        string Value(IIfcProduct product, string name) =>
            model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(product)).Select(relation => relation.RelatingPropertyDefinition)
                .OfType<IIfcPropertySet>().Single(each => each.Name == "CltPanels").HasProperties.OfType<IIfcPropertySingleValue>().Single(each => each.Name == name).NominalValue!.Value.ToString()!;
        IIfcProduct Product(Guid id) => model.Instances.OfType<IIfcProduct>().Single(each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(id).ToString());

        var slab = Product(floor.Id);
        Assert.Equal(("CLT 160, 5 layers 40-20-40-20-40", "40-20-40-20-40", "C24"), (Value(slab, "PanelType"), Value(slab, "LayUp"), Value(slab, "LamellaStrengthClass")));
        Assert.Equal((5.0, 160.0, 2400.0, 3.0), (double.Parse(Value(slab, "Layers")), double.Parse(Value(slab, "PanelThickness")), double.Parse(Value(slab, "PanelWidth")), double.Parse(Value(slab, "PanelsLaid"))));
        Assert.Equal(Math.PI / 2, double.Parse(Value(slab, "SpanDirection")), 6);

        var wall = Product(walls[0].Id);
        Assert.Equal(("CLT 100, 3 layers 30-40-30", 3.0), (Value(wall, "PanelType"), double.Parse(Value(wall, "PanelsStanding"))));
        Assert.Contains(model.Instances.OfType<IIfcMaterialLayer>(), each => each.Description?.ToString() == "CLT 160, 5 layers 40-20-40-20-40, cross laminated timber of C24 lamellas, 40-20-40-20-40 mm");
    }

    [Fact]
    public void ANewLayUpThickensItsFloorsAndWallsAndAPanelInUseIsKept()
    {
        var (document, floor, walls) = Box();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        var panel = Panel(document, "CLT160");
        var layUp = panel.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Lay-up (mm)");

        // Four layers, a 5 mm layer, or words: refused.
        foreach (var refused in new[] { "40-20-40-20", "40-5-40-20-40", "forty" }) Assert.False(layUp.TrySet(refused));
        Assert.Equal("40-20-40-20-40", panel.LayUp);

        // 40-30-40-30-40 as a maker lays it: 180 mm, the floor 230; back on undo.
        var history = new UndoStack();
        Assert.True(layUp.TrySet("40, 30, 40, 30, 40"));
        history.Record(new ParameterChangeCommand(layUp, "40-20-40-20-40", "40-30-40-30-40"));
        Assert.Equal(("40-30-40-30-40", 180.0, 230.0), (panel.LayUp, Clts.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));
        history.Undo();
        Assert.Equal(("40-20-40-20-40", 160.0, 210.0), (panel.LayUp, Clts.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));

        // Made wider than 3.5 m, or its rolling shear past what a maker gives: refused.
        Assert.False(panel.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Panel Width").TrySet(4000.0));
        Assert.False(panel.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Rolling Shear Strength fr,k (N/mm²)").TrySet(3.0));

        // The floor type's CLT Panels chosen afresh: its layer the 200's, 200 thick; the wall type's the 120's.
        var choice = type.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "CLT Panels");
        Assert.True(choice.TrySet("CLT 200, 5 layers 40-40-40-40-40"));
        Assert.Equal(("CLT 200, 5 layers 40-40-40-40-40", 200.0), (Clts.In(document, type.Structure)!.Value.Panel.Name, Clts.In(document, type.Structure)!.Value.Layer.Thickness));
        choice.TrySet(panel.Name);
        var wallType = document.GetWallType(walls[0])!;
        Assert.True(wallType.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "CLT Panels").TrySet("CLT 120, 3 layers 40-40-40"));
        Assert.Equal((120.0, 120.0), (Clts.In(document, wallType.Structure)!.Value.Layer.Thickness, wallType.Width));

        // Made into the floor type its floor is of: not purged with the unused, though nothing is placed from it; duplicated with its lay-up.
        Assert.Equal(new ElementType[] { type }, Clts.UsedBy(document, panel));
        var unused = Purging.Find(document).Types;
        Assert.DoesNotContain(panel, unused);
        Assert.Contains(Panel(document, "CLT140"), unused);
        Assert.True(TypeDuplicates.CanDuplicate(panel));
        var copy = (CltType)TypeDuplicates.Duplicate(panel, "CLT 160 (2)")!;
        Assert.Equal((panel.LayUp, panel.Width, panel.Grade), (copy.LayUp, copy.Width, copy.Grade));
        copy.Lamellas[0] = 30;
        Assert.Equal(40, panel.Lamellas[0]);

        // A new floor of a CLT type spans its short way: north across the 6 by 4.5.
        var outline = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4500), new Point2D(0, 4500) };
        Assert.Equal(90.0, Decks.SpanFor(document, type.Id, outline, null));
    }

    [Fact]
    public void AUsProjectsPanelsAreLeftToTheirMaker()
    {
        var (document, _, _) = Box();
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Ada;
        var check = Checked(document);
        Assert.Empty(check.Checks);
        Assert.Equal("the NDS", check.By);
        Assert.Contains("ANSI/APA PRG 320", check.Limits);

        var model = AnalyticalModel.Of(document);
        var second = SecondOrderAnalysis.Run(document, StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model)));
        Assert.All(MasonryDesign.Of(document, second).Where(each => each.Panel.Element is Wall), wall =>
        {
            Assert.Empty(wall.Checks);
            Assert.StartsWith("Not checked: in a US project CLT walls are designed by the NDS", wall.Limits);
        });
    }
}
