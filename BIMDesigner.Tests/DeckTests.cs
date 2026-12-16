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
/// Profiled steel decks (round 238): a floor type's Structural Deck layer, the concrete over it filling its ribs, and the slab checked as BS EN
/// 1994-1-1 has it. A storey of steel frame 6 by 4 m, a UB 254x146x31 round its head and one across its middle, the 130 mm composite slab on the
/// 60 x 0.9 trapezoidal deck spanning the 2 m between them; every figure here worked by hand.
/// </summary>
public class DeckTests
{
    private const string Composite = "Floor - Composite Slab 130mm on 60mm Trapezoidal Deck";

    /// <summary>The frame, its beams at the head of its posts so far apart across, the floor over it all, of the given type.</summary>
    internal static (BimDocument Document, Floor Floor) Frame(double depth = 4000, string type = Composite, params double[] middles)
    {
        var document = BimDocument.CreateDefault();
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, depth), new Point2D(0, depth) };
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
        foreach (var y in middles.Length == 0 ? new[] { depth / 2 } : middles)
            document.Add(new Beam { TypeId = ub.Id, LevelId = document.Levels[1].Id, Start = new Point2D(0, y), End = new Point2D(6000, y) });
        var floor = new Floor { TypeId = document.TypesOf<FloorType>().Single(each => each.Name == type).Id, LevelId = document.Levels[1].Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        return (document, floor);
    }

    /// <summary>
    /// A frame 9 by 6 m of two bays, posts at its corners and half way along its long sides, a beam round its head and across each post line, secondaries at
    /// 2 and 4 m; braced up its four faces, the middle frame across not braced. With the composite slab over it all, or none.
    /// </summary>
    internal static BimDocument Bays(bool floored)
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var posts = new[] { new Point2D(0, 0), new Point2D(4500, 0), new Point2D(9000, 0), new Point2D(9000, 6000), new Point2D(4500, 6000), new Point2D(0, 6000) };
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        foreach (var at in posts)
        {
            var column = new Column { TypeId = post.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = at, Structural = true };
            document.Add(column);
            document.Add(Footings.Fit(document, column));
        }

        var primary = document.TypesOf<BeamType>().Single(each => each.Name == "UB 305x165x40");
        var secondary = document.TypesOf<BeamType>().Single(each => each.Name == "UB 254x146x31");
        foreach (var (a, b) in new[] { (0, 1), (1, 2), (5, 4), (4, 3), (0, 5), (1, 4), (2, 3) })
            document.Add(new Beam { TypeId = primary.Id, LevelId = first.Id, Start = posts[a], End = posts[b] });
        foreach (var y in new[] { 2000.0, 4000.0 })
        foreach (var (x0, x1) in new[] { (0.0, 4500.0), (4500.0, 9000.0) })
            document.Add(new Beam { TypeId = secondary.Id, LevelId = first.Id, Start = new Point2D(x0, y), End = new Point2D(x1, y) });
        var chs = document.TypesOf<BeamType>().Single(each => each.Name == "CHS 139.7x8.0");
        foreach (var (a, b) in new[] { (0, 1), (5, 4), (0, 5), (2, 3) })
            document.Add(new Beam { TypeId = chs.Id, LevelId = ground.Id, EndLevelId = first.Id, Start = posts[a], End = posts[b], Usage = BeamUsage.Brace, Justification = BeamJustification.Centre });
        if (floored)
        {
            var floor = new Floor { TypeId = document.TypesOf<FloorType>().Single(each => each.Name == Composite).Id, LevelId = first.Id };
            floor.SetBoundary(new[] { posts[0], posts[2], posts[3], posts[5] });
            document.Add(floor);
        }

        return document;
    }

    private static DeckType Deck(BimDocument document, string name) => document.TypesOf<DeckType>().Single(deck => deck.Name == name);

    private static StrengthCheck Check(DeckCheck check, string name) => Assert.Single(check.Checks, each => each.Name == name);

    [Fact]
    public void ANewProjectHasTheDecksAndTheFloorsBuiltOnThem()
    {
        var document = BimDocument.CreateDefault();
        Assert.Equal(new[] { "DK1", "DK2", "DK3", "DK4", "DK5", "DK6" }, document.TypesOf<DeckType>().Select(deck => deck.TypeMark).OrderBy(mark => mark));
        var floors = document.TypesOf<FloorType>().Where(type => Decks.In(document, type.Structure) is not null).ToList();
        Assert.Equal(new[] { "CF1", "CF2", "CF3", "CF4", "CF5" }, floors.Select(type => type.TypeMark).OrderBy(mark => mark));

        // Each a concrete layer over a deck layer bound to it, the deck layer as thick as its deck is deep: 70 + 60 = 130 mm, 70 + 80, 79 + 51.
        foreach (var (name, deck, topping) in new[] { (Composite, "Trapezoidal Deck 60 x 0.9", 70.0), ("Floor - Composite Slab 150mm on 80mm Trapezoidal Deck", "Trapezoidal Deck 80 x 1.0", 70.0), ("Floor - Composite Slab 130mm on 51mm Re-entrant Deck", "Re-entrant Deck 51 x 0.9", 79.0) })
        {
            var type = floors.Single(each => each.Name == name);
            var found = Decks.In(document, type.Structure)!.Value;
            Assert.Equal((1, deck, DeckUsage.BoundLayerAbove), (found.Index, found.Deck.Name, found.Layer.DeckUsage));
            Assert.Equal(found.Deck.Depth, found.Layer.Thickness);
            Assert.Same(type.Structure.Layers[0], Decks.FillOf(type.Structure, found.Index));
            Assert.Equal(topping + found.Deck.Depth, type.Thickness, 6);
            Assert.Equal("Structural Deck [1]", LayerFunctions.Label(found.Layer));
        }

        // The US decks in inches: 2 in deep at 12 in, 20 gauge - 0.0358 in bare, its zinc on it.
        var us = Deck(document, "Composite Deck 2 in, 20 ga");
        Assert.Equal((50.8, 304.8), (Math.Round(us.Depth, 6), Math.Round(us.Pitch, 6)));
        Assert.Equal(0.0358 * 25.4 + 0.04, us.Thickness, 9);
    }

    [Fact]
    public void TheSixtyMillimetreDeckHasTheSectionItsShapeGives()
    {
        var deck = Deck(BimDocument.CreateDefault(), "Trapezoidal Deck 60 x 0.9");

        // 60 deep at 300, ribs 180 wide at the top and 120 at the bottom: a crest of 120, webs √(60² + 30²) = 67.082, 374.164 of sheet a rib.
        Assert.Equal((120.0, 67.0820, 374.164), (deck.Crest, Math.Round(deck.Web, 4), Math.Round(deck.Developed, 3)));
        Assert.False(deck.ReEntrant);

        // Its core 0.9 - 0.04 of zinc = 0.86: Ap = 0.86 x 374.164 x 1000 / 300 = 1072.60 mm²/m; 0.9 x 374.164 / 300 x 7.85 = 8.812 kg/m²;
        // the ribs hold 150 x 60 / 300 = 30 mm of concrete; b0 = the mean rib, 150.
        Assert.Equal(1072.60, deck.SteelArea, 2);
        Assert.Equal(8.812, deck.Mass, 3);
        Assert.Equal((30.0, 150.0), (deck.Fill, deck.RibWidth));

        // Its crest and trough as wide, its centroid half way up: 30.0. The crest in compression, BS EN 1993-1-5 4.4: ε = √(235/350) = 0.8194,
        // λp = (120/0.86) / (28.4 x 0.8194 x 2) = 2.998, ρ = (2.998 - 0.22) / 2.998² = 0.3091 - 37.09 of its 120 working.
        Assert.Equal(30.0, deck.Centroid, 6);
        Assert.Equal(0.3091, deck.CrestShare, 4);

        // Of that section, e = (37.09 x 60 + 67.082 x 60) / 291.25 = 21.46 over its underside; I = 37.09 x 0.86 x 38.54² + 120 x 0.86 x 21.46²
        // + 2 x 67.082 x 0.86 x (60²/12 + 8.54²) = 137,934 mm⁴ a rib, 459,780 mm⁴/m; W = I / 38.54 = 11,930 mm³/m; Mc,Rd = W fy = 4.18 kNm/m.
        var (e, inertia, modulus) = deck.Effective;
        Assert.Equal(21.46, e, 2);
        Assert.Equal(459780, inertia, tolerance: 10);
        Assert.Equal(11930, modulus, tolerance: 10);
        Assert.Equal(4.18, deck.MomentResistance, 2);

        // The maker's figures, where given, are taken instead.
        deck.GivenMoment = 6.5;
        deck.GivenInertia = 75;
        Assert.Equal((6.5, 75e4), (deck.MomentResistance, deck.Inertia));
    }

    [Fact]
    public void ADeckOfSizesThatCannotBeMadeIsRefused()
    {
        var deck = Deck(BimDocument.CreateDefault(), "Trapezoidal Deck 60 x 0.9");
        var depth = deck.GetTypeParameters().Single(parameter => parameter.Definition.Name == "Deck Depth");
        var top = deck.GetTypeParameters().Single(parameter => parameter.Definition.Name == "Rib Width at Top");
        Assert.False(depth.TrySet(20.0));
        Assert.False(top.TrySet(300.0));
        Assert.Equal((60.0, 180.0), (deck.Depth, deck.RibTop));
        Assert.NotNull(DeckType.Unmade(60, 300, 180, 120, 4));
        Assert.Null(DeckType.Unmade(60, 300, 180, 120, 0.9));
    }

    [Fact]
    public void ACompositeSlabWeighsItsConcreteRibsAndSheet()
    {
        // 70 mm over the ribs and 30 in them, 0.1 m of concrete at 2400 kg/m³, and 0.9 x 374.164 / 300 = 1.1225 mm of sheet at 7850: (240 + 8.812)
        // x 9.81 / 1000 = 2.4408 kN/m² - not 130 mm of solid concrete, 3.06.
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        Assert.Equal(2.4408, Loads.Weight(document, type.Structure), 4);

        // Its base quantities: 24 m² of it, its volume the 0.1 m of concrete a square metre and the 1.1225 mm of sheet, 2.427 m³; it weighs
        // 2.4 x 2400 + 24 x 8.812 = 5971 kg.
        var set = BaseQuantities.Of(document, floor)!;
        Assert.Equal(24e6 * (100 + 0.9 * 374.164 / 300), set["NetVolume"]!.Value, tolerance: 1000);
        Assert.Equal(2.4 * 2400 + 24 * 8.812, set["GrossWeight"]!.Value, 0);

        // Its material takeoff: the concrete over the ribs and in them, and the sheet - a deck's own steel.
        var lines = MaterialTakeoff.Lines(document).Where(line => line.TypeName == type.Name).ToList();
        Assert.Equal(24e6 * 100, lines.Where(line => line.Material == "Concrete, Cast In Situ").Sum(line => line.Volume), tolerance: 1000);
        Assert.Equal(24e6 * 0.9 * 374.164 / 300, lines.Single(line => line.Material == "Steel, Galvanised").Volume, tolerance: 1000);

        // Not a plate: it spans one way onto the beams.
        Assert.False(AnalyticalModel.IsPlate(document, floor));
    }

    [Fact]
    public void TheSlabSpansTheTwoMetresBetweenTheBeamsHeldByTheEdgeBeams()
    {
        var (document, floor) = Frame();
        var loading = StructuralLoading.Of(document, AnalyticalModel.Of(document));
        var span = Assert.Single(loading.Spans);
        Assert.Same(floor, span.Floor);

        // Across its short way, onto the beams 2 m apart; held by the edge beams on its edges, so it runs past none of them.
        Assert.Equal(2000, span.Span, 0);
        Assert.Equal(0, span.Overhang);
        Assert.Equal(2.4408, span.Dead, 4);
        Assert.Equal(1.5, span.Imposed);
    }

    [Fact]
    public void TheSlabIsADiaphragmHoldingTheUnbracedFrameToTheBracedOnes()
    {
        // Over the frame of two bays, the slab's 70 mm of concrete over the ribs a diaphragm at the beams' tops, weighing nothing: its corners on the
        // posts, the ends of the beams on its edges in its outline - the middle frame's two and the secondaries' four - and the middle frame's two
        // meetings with the secondaries inside it.
        var document = Bays(true);
        var model = AnalyticalModel.Of(document);
        var diaphragm = Assert.Single(model.Diaphragms);
        Assert.Equal((AnalyticalMaterialKind.Concrete, 70.0, 0.0, 33000.0), (diaphragm.Material.Kind, diaphragm.Thickness, diaphragm.Material.Density, diaphragm.Material.Modulus));
        Assert.Equal(document.Levels[1].Elevation, diaphragm.Origin.Z);
        Assert.Equal(10, diaphragm.Outline.Count);
        Assert.Equal(new[] { (4500.0, 2000.0), (4500.0, 4000.0) }, diaphragm.Inside.Select(node => (node.At.X, node.At.Y)).OrderBy(at => at.Y));
        Assert.Empty(model.Problems);

        // Held by it, the middle frame leans on the braced ends: αcr past a thousand. Without it, nothing holds the middle frame across but its own
        // posts on their pinned bases and the beams along the faces: αcr under 10.
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        Assert.Contains(analysis.Notes, note => note.StartsWith("1 composite slab on profiled steel decking as a diaphragm", StringComparison.Ordinal));
        Assert.All(analysis.Loading.Cases, loadCase => Assert.Equal(analysis.TotalLoad(loadCase).Z, -analysis.TotalReaction(loadCase).Z, 3));
        Assert.True(SecondOrderAnalysis.Run(document, analysis).Results.Min(result => result.Alpha) > 1000);
        var bare = Bays(false);
        var open = AnalyticalModel.Of(bare);
        Assert.Empty(open.Diaphragms);
        Assert.True(SecondOrderAnalysis.Run(bare, StructuralAnalysis.Run(bare, open, StructuralLoading.Of(bare, open))).Results.Min(result => result.Alpha) < 10);
    }

    [Fact]
    public void TheSixtyDeckUnderOneThirtyOfConcreteCarriesTwoMetres()
    {
        var (document, _) = Frame();
        var check = Assert.Single(DeckDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));
        Assert.Equal(("Trapezoidal Deck 60 x 0.9", 2000.0, 130.0, 70.0, "C30/37, S350 sheet"), (check.Deck.Name, check.Span, check.Depth, check.Topping, check.Grade));
        Assert.Equal($"{Composite}, First Floor", check.Name);

        // As it is cast: wet concrete 23.54 + 1 = 24.54 kN/m³ x 0.1 m and the sheet 0.0864 = 2.541 kN/m². It sags 5 x 2.541 x 2000⁴ / (384 x 210000 x
        // 459,780) = 5.48 mm, under a tenth of 130 - no ponding - and span/180 = 11.1. The people on it 1.5 kN/m² over all of its 2 m: 0.75 kNm/m;
        // M = 1.35 x 2.541 x 2²/8 + 1.5 x 0.75 = 2.840 kNm/m against 4.18.
        var cast = Check(check, "Sheet bending as it is cast");
        Assert.Equal((2.840, 4.18), (Math.Round(cast.Demand, 3), Math.Round(cast.Capacity, 2)));
        var sag = Check(check, "Sheet sag as it is cast");
        Assert.Equal((5.48, 11.11), (Math.Round(sag.Demand, 2), Math.Round(sag.Capacity, 2)));
        Assert.DoesNotContain("9.3.2(2)", check.Limits);

        // Set: G 2.441, Q 1.5 - the worse of 1.35 x 2.441 + 1.5 x 0.7 x 1.5 = 4.870 and 1.25 x 2.441 + 1.5 x 1.5 = 5.301 kN/m². M = 5.301 x 2²/8 = 2.651,
        // V = 5.301. Np = 1072.6 x 350 = 375.4 kN; x = 375,411 / (0.85 x 30/1.5 x 1000) = 22.08 mm, in the 70 over the ribs; dp = 130 - 30 = 100;
        // Mpl = 375.4 x (100 - 11.04) = 33.40 kNm/m.
        var bending = Check(check, "Composite bending");
        Assert.Equal((2.651, 33.40), (Math.Round(bending.Demand, 3), Math.Round(bending.Capacity, 2)));
        Assert.Contains("x 22.1 mm", bending.Note);

        // Vertical shear over b0 = 150 x 1000/300 = 500 mm a metre: ρ = 1072.6 / (500 x 100) past 0.02, k = 1 + √(200/100) past 2; vRd,c =
        // 0.12 x 2 x (100 x 0.02 x 30)^⅓ = 0.9396 N/mm², x 500 x 100 = 46.98 kN/m.
        var shear = Check(check, "Vertical shear");
        Assert.Equal((5.301, 46.98), (Math.Round(shear.Demand, 3), Math.Round(shear.Capacity, 2)));

        // No m and k given: longitudinal shear said not checked.
        Assert.DoesNotContain(check.Checks, each => each.Name == "Longitudinal shear");
        Assert.Contains("longitudinal shear is not checked", check.Limits, StringComparison.OrdinalIgnoreCase);

        // Its sag once set: Ecm = 22000 x 3.8^0.3 = 32,837, n = 2 x 210000 / Ecm = 12.79. Uncracked, the 70 mm over the ribs, the ribs and the sheet
        // about their centroid 59.46 down: 12.185 x 10⁶ mm⁴/m; cracked, x = 40.43, 6.263 x 10⁶; their mean 922 cm⁴/m. What is put on it once set
        // - nothing but ψ2 0.3 x 1.5 = 0.45 kN/m² - sags it 5 x 0.45 x 2000⁴ / (384 x 210000 x 9.224 x 10⁶) = 0.048 mm, against span/500 = 4; with
        // the sheet's own, 5.53 against span/250 = 8.
        Assert.Equal(12.185e6, DeckDesign.Uncracked(check.Deck, 70, 100, 420000 / (22000 * Math.Pow(3.8, 0.3))), tolerance: 1000);
        Assert.Equal(6.263e6, DeckDesign.Cracked(check.Deck, 100, 420000 / (22000 * Math.Pow(3.8, 0.3))), tolerance: 1000);
        var after = Check(check, "Sag after it is cast");
        Assert.Equal((0.048, 4.0), (Math.Round(after.Demand, 3), after.Capacity));
        var total = Check(check, "Sag, all told");
        Assert.Equal((5.53, 8.0), (Math.Round(total.Demand, 2), total.Capacity));
        Assert.Contains("I 922 cm⁴/m", total.Note);

        // Its least depths, 40 over the ribs and 80 all told.
        Assert.Equal((40.0, 70.0), (Check(check, "Concrete over the ribs").Demand, Check(check, "Concrete over the ribs").Capacity));
        Assert.Equal((80.0, 130.0), (Check(check, "Overall depth").Demand, Check(check, "Overall depth").Capacity));

        // The worst, its sag all told, 5.53 / 8 = 69% - the sheet bent as it is cast close behind, 2.840 / 4.18 = 68%: enough.
        Assert.Equal("Sag, all told", check.Worst!.Name);
        Assert.Equal(0.691, check.Ratio, 3);
        Assert.True(check.Enough);
    }

    [Fact]
    public void ThreeMetresUnproppedPondsTheConcreteAndIsTooFarForTheSheet()
    {
        // 6 by 6 m, a beam at 3 m, spanning north - drawn so - the 3 m to it.
        var (document, floor) = Frame(6000, Composite, 3000);
        floor.SpanDirection = 90;
        var check = Assert.Single(DeckDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));
        Assert.Equal(3000, check.Span, 0);

        // The sheet sags 5.482 x 1.5⁴ = 27.75 mm under 2.541 kN/m², past a tenth of 130: 0.7 x 27.75 = 19.4 mm more concrete, 0.4769 kN/m², over the
        // span; 3.018 kN/m² sags it 32.96 mm against 3000/180 = 16.7. M = 1.35 x 3.018 x 3²/8 + 1.5 x 1.5 x 3²/8 = 4.583 + 2.531 = 7.114 against 4.18.
        var sag = Check(check, "Sheet sag as it is cast");
        Assert.Equal((32.96, 16.67), (Math.Round(sag.Demand, 2), Math.Round(sag.Capacity, 2)));
        Assert.Equal(7.114, Check(check, "Sheet bending as it is cast").Demand, 3);
        Assert.Contains("past a tenth of the slab's depth", check.Limits);
        Assert.False(check.Enough);
    }

    [Fact]
    public void TheMakersMAndKCheckItsLongitudinalShear()
    {
        var (document, _) = Frame();
        var deck = Deck(document, "Trapezoidal Deck 60 x 0.9");
        deck.ShearM = 150;
        deck.ShearK = 0.1;

        // Ls = 2000/4 = 500: V = 1000 x 100 / 1.25 x (150 x 1072.6 / (1000 x 500) + 0.1) = 80,000 x 0.4218 = 33.74 kN/m, against 5.301.
        var check = Assert.Single(DeckDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));
        var shear = Check(check, "Longitudinal shear");
        Assert.Equal((5.301, 33.74), (Math.Round(shear.Demand, 3), Math.Round(shear.Capacity, 2)));
        Assert.DoesNotContain("longitudinal shear is not checked", check.Limits, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AStandaloneDeckAndAUsProjectAreNotWorkedOut()
    {
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        Decks.In(document, type.Structure)!.Value.Layer.DeckUsage = DeckUsage.StandaloneDeck;

        // Standing alone its ribs are not filled: it weighs its 70 of concrete and its sheet, and is not a composite slab to check.
        Assert.Null(Decks.FillOf(type.Structure, 1));
        Assert.Equal((70 * 2.4 + 8.812) * 9.81 / 1000, Loads.Weight(document, type.Structure), 4);
        var alone = Assert.Single(DeckDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));
        Assert.Empty(alone.Checks);
        Assert.Contains("stands alone", alone.Limits);

        // In a US project, the maker's load tables.
        Decks.In(document, type.Structure)!.Value.Layer.DeckUsage = DeckUsage.BoundLayerAbove;
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Ada;
        var us = Assert.Single(DeckDesign.Of(document, StructuralLoading.Of(document, AnalyticalModel.Of(document))));
        Assert.Empty(us.Checks);
        Assert.Equal("ANSI/SDI C-2017", us.By);
    }

    [Fact]
    public void ItIsBilledAsDeckingAndTheConcreteOnIt()
    {
        var (document, floor) = Frame();
        var items = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).Where(item => item.From.Contains(floor.Id)).ToList();

        // The deck, 24 m², its underside 3 m less 130 over the ground floor - under 5 m: 15.8.1; its edge trims, the 20 m round it.
        var deck = Assert.Single(items, item => item.Rule.StartsWith("15.8.", StringComparison.Ordinal));
        Assert.Equal(("15.8.1", "m2", 24.0), (deck.Rule, deck.Unit, deck.Quantity));
        Assert.Contains("Trapezoidal Deck 60 x 0.9, 0.9mm galvanised steel, 60mm deep ribs at 300mm; height not exceeding 5m", deck.Description);
        var trims = Assert.Single(items, item => item.Rule == "15.9.1.1");
        Assert.Equal(("m", 20.0), (trims.Unit, trims.Quantity));

        // The concrete net, the ribs' with it: 24 x 0.1 = 2.4 m³ - billed to the whole cubic metre, 2 - 130 mm overall. No formwork to its edges
        // or soffit: the deck is its formwork.
        var concrete = Assert.Single(items, item => item.Rule == "11.2.1.2");
        Assert.Equal(("m3", 2.0), (concrete.Unit, concrete.Quantity));
        Assert.Contains("laid on profiled metal decking, 130mm overall", concrete.Description);
        Assert.DoesNotContain(items, item => item.Rule.StartsWith("11.15", StringComparison.Ordinal) || item.Rule.StartsWith("11.16", StringComparison.Ordinal));
    }

    [Fact]
    public void ItsDeckIsKeptInTheFileAndAnOlderFileIsGivenTheLibrary()
    {
        var (document, floor) = Frame();
        var deck = Deck(document, "Trapezoidal Deck 60 x 0.9");
        deck.ShearM = 150;
        deck.ShearK = 0.1;
        deck.GivenMoment = 6.5;
        deck.TypeMark = "D-60";
        var type = document.FindType<SlabType>(floor.TypeId)!;
        Decks.In(document, type.Structure)!.Value.Layer.DeckUsage = DeckUsage.StandaloneDeck;

        var json = ProjectFile.ToJson(document);
        var back = ProjectFile.FromJson(json);
        var opened = Deck(back, "Trapezoidal Deck 60 x 0.9");
        Assert.Equal((deck.Id, 60.0, 300.0, 180.0, 120.0, 0.9, 350.0), (opened.Id, opened.Depth, opened.Pitch, opened.RibTop, opened.RibBottom, opened.Thickness, opened.YieldStrength));
        Assert.Equal((150.0, 0.1, 6.5, 0.0, "D-60"), (opened.ShearM, opened.ShearK, opened.GivenMoment, opened.GivenInertia, opened.TypeMark));
        Assert.Equal(deck.MaterialId, opened.MaterialId);
        var layer = Decks.In(back, back.FindType<SlabType>(floor.TypeId)!.Structure)!.Value;
        Assert.Equal((opened.Id, DeckUsage.StandaloneDeck), (layer.Deck.Id, layer.Layer.DeckUsage));
        Assert.Equal(6, back.TypesOf<DeckType>().Count());

        // A file from before decks: none in it, nor floors on them - the library's are added as it opens.
        var older = JsonNode.Parse(json)!.AsObject();
        Assert.True(older.Remove("deckTypes"));
        var slabs = older["slabTypes"]!.AsArray();
        foreach (var each in slabs.Where(each => ((string)each!["name"]!).StartsWith("Floor - Composite Slab", StringComparison.Ordinal)).ToList()) slabs.Remove(each);
        older["slabs"]!.AsArray().Clear();
        var given = ProjectFile.FromJson(older.ToJsonString());
        Assert.Equal(6, given.TypesOf<DeckType>().Count());
        Assert.Equal(5, given.TypesOf<FloorType>().Count(each => Decks.In(given, each.Structure) is not null));
    }

    [Fact]
    public void ItGoesOutToIfcWithItsDeck()
    {
        var (document, floor) = Frame();
        using var model = IfcExport.Build(document);
        var slab = Assert.Single(model.Instances.OfType<IIfcSlab>(), each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(floor.Id).ToString());
        var set = model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(slab))
            .Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Single(each => each.Name == "Deck");
        string Value(string name) => set.HasProperties.OfType<IIfcPropertySingleValue>().Single(each => each.Name == name).NominalValue!.Value.ToString()!;
        Assert.Equal(("Trapezoidal Deck 60 x 0.9", "Bound Layer Above", "Trapezoidal"), (Value("DeckType"), Value("DeckUsage"), Value("RibShape")));
        Assert.Equal((60.0, 300.0, 180.0, 120.0, 0.9), (double.Parse(Value("DeckDepth")), double.Parse(Value("RibSpacing")), double.Parse(Value("RibWidthAtTop")), double.Parse(Value("RibWidthAtBottom")), double.Parse(Value("SheetThickness"))));

        // Spanning north, π/2 in the project's radians.
        Assert.Equal(Math.PI / 2, double.Parse(Value("SpanDirection")), 6);

        // Its layers: the concrete, and the deck named as Revit names it.
        var layers = model.Instances.OfType<IIfcMaterialLayer>().Where(each => each.Name == "Structural Deck [1]").ToList();
        Assert.NotEmpty(layers);
        Assert.Contains(layers, each => each.Description.ToString()!.StartsWith("Trapezoidal Deck 60 x 0.9, its ribs filled", StringComparison.Ordinal));
    }

    [Fact]
    public void ACutAcrossItsRibsShowsEachRibAndTheSheetOverIt()
    {
        var (document, floor) = Frame();

        // Its ribs run north, the way it spans; across them, west from the east edge, the first 150 in and one each 300 on: 20 of them.
        var ribs = Decks.Ribs(floor, Deck(document, "Trapezoidal Deck 60 x 0.9"));
        Assert.Equal(20, ribs.Count);
        Assert.Equal((-5850.0, -150.0), (ribs[0].Across, ribs[^1].Across));
        Assert.All(ribs, rib => Assert.Equal((0.0, 4000.0), Assert.Single(rib.Stretches)));

        // Cut east-west at 1 m: each rib's concrete, a trapezium (180 + 120)/2 x 60 = 9000 mm², and the sheet over it, each in its own shape.
        var marker = new SectionMarker { Start = new Point2D(-1000, 1000), End = new Point2D(7000, 1000), LevelId = document.Levels[0].Id };
        document.Add(marker);
        var pieces = SectionProjection.Build(document, marker).Pieces.Where(piece => piece.ElementId == floor.Id && piece.Depth == SectionDepth.Cut && piece.Shape is not null).ToList();
        double Area(SectionPiece piece) => Math.Abs(Polygon2D.SignedArea(piece.Shape!.Select(point => new Point2D(point.X, point.Y)).ToList()));
        var concrete = pieces.Where(piece => piece.Description == "Concrete, Cast In Situ").ToList();
        var sheet = pieces.Where(piece => piece.Description == "Steel, Galvanised").ToList();
        Assert.Equal(20, concrete.Count);
        Assert.All(concrete, piece => Assert.Equal(9000, Area(piece), 3));
        Assert.Equal(20, sheet.Count);

        // The first rib's middle 1000 + 150 along the cut, its bottom 70 + 60 under the floor's top.
        var top = document.Levels[1].Elevation;
        var first = concrete.MinBy(piece => piece.Bounds.Left)!;
        Assert.Equal((1150 - 90.0, 1150 + 90.0, top - 130, top - 70), (first.Bounds.Left, first.Bounds.Right, first.Bounds.Bottom, first.Bounds.Top));

        // Along the ribs, at the middle of one: the concrete down to the trough.
        var along = new SectionMarker { Start = new Point2D(150, -1000), End = new Point2D(150, 5000), LevelId = document.Levels[0].Id };
        document.Add(along);
        var down = SectionProjection.Build(document, along).Pieces.Where(piece => piece.ElementId == floor.Id && piece.Description == "Concrete, Cast In Situ" && piece.Shape is not null).ToList();
        Assert.Contains(down, piece => Math.Abs(piece.Bounds.Bottom - (top - 130)) < 1e-6);
    }

    [Fact]
    public void InThreeDimensionsItsSheetAndRibsAreDrawn()
    {
        var (document, floor) = Frame();
        var meshes = ModelMeshBuilder.Build(document).Where(mesh => mesh.ElementId == floor.Id).ToList();
        var sheet = Assert.Single(meshes, mesh => mesh.Description == "Steel, Galvanised");
        var (low, high) = ModelMeshBuilder.Bounds(new[] { sheet })!.Value;

        // The sheet from 70 under the floor's top down to its trough, 130, and its thickness, 0.9; across the whole of the floor.
        var top = document.Levels[1].Elevation;
        Assert.Equal((top - 130.9, top - 70), (Math.Round(low.Z, 6), Math.Round(high.Z, 6)));
        Assert.Equal((0.0, 0.0, 6000.0, 4000.0), (Math.Round(low.X, 6), Math.Round(low.Y, 6), Math.Round(high.X, 6), Math.Round(high.Y, 6)));

        // The concrete in its ribs, 3 mm in from the sheet so the two do not flicker: (174 + 114)/2 x 57 = 8208 mm² over 4 m, 20 of them. Over
        // them the 70 mm of the layer, open underneath where it meets them.
        var concrete = meshes.Where(mesh => mesh.Description == "Concrete, Cast In Situ").ToList();
        Assert.Equal(2, concrete.Count);
        var ribs = concrete.Single(mesh => ModelMeshBuilder.Bounds(new[] { mesh })!.Value.Min.Z < top - 100);
        Assert.Equal(20 * 8208 * 4000.0, BaseQuantities.Volume(new[] { ribs }), tolerance: 1000);
    }

    [Fact]
    public void ANewDeckFloorSpansItsShortWayAndADeckInUseIsKept()
    {
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        var plain = document.TypesOf<FloorType>().First(each => Decks.In(document, each.Structure) is null);
        var outline = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) };
        Assert.Equal(90.0, Decks.SpanFor(document, type.Id, outline, null));
        Assert.Equal(0.0, Decks.SpanFor(document, type.Id, outline.Select(p => new Point2D(p.Y, p.X)).ToList(), null));
        Assert.Equal(45.0, Decks.SpanFor(document, type.Id, outline, 45));
        Assert.Null(Decks.SpanFor(document, plain.Id, outline, null));

        // Used by the floor type its floor is built from: not purged with the unused, though nothing is placed from it.
        var deck = Deck(document, "Trapezoidal Deck 60 x 0.9");
        Assert.Equal(new ElementType[] { type }, Decks.UsedBy(document, deck));
        var unused = Purging.Find(document).Types;
        Assert.DoesNotContain(deck, unused);
        Assert.Contains(Deck(document, "Trapezoidal Deck 60 x 1.2"), unused);

        // Duplicated, as Type Properties does: a deck of its own, its sizes with it.
        Assert.True(TypeDuplicates.CanDuplicate(deck));
        var copy = (DeckType)deck.Duplicate("Trapezoidal Deck 60 x 0.9 (2)");
        Assert.Equal((deck.Depth, deck.Pitch, deck.Thickness, deck.MaterialId), (copy.Depth, copy.Pitch, copy.Thickness, copy.MaterialId));
        Assert.NotEqual(deck.Id, copy.Id);
    }

    [Fact]
    public void ADeeperDeckDeepensTheFloorsBuiltOnItAndUndoPutsThemBack()
    {
        var (document, floor) = Frame();
        var type = document.FindType<SlabType>(floor.TypeId)!;
        var deck = Deck(document, "Trapezoidal Deck 60 x 0.9");
        var depth = deck.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Deck Depth");
        var history = new UndoStack();

        Assert.True(depth.TrySet(80.0));
        history.Record(new ParameterChangeCommand(depth, 60.0, 80.0));
        Assert.Equal((80.0, 150.0), (Decks.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));

        history.Undo();
        Assert.Equal((60.0, 60.0, 130.0), (deck.Depth, Decks.In(document, type.Structure)!.Value.Layer.Thickness, type.Thickness));

        // The floor type's Structural Deck chosen afresh: the layer takes the new deck and its depth.
        var choice = type.GetTypeParameters(document).Single(parameter => parameter.Definition.Name == "Structural Deck");
        Assert.True(choice.TrySet("Trapezoidal Deck 80 x 1.0"));
        Assert.Equal(("Trapezoidal Deck 80 x 1.0", 80.0), (Decks.In(document, type.Structure)!.Value.Deck.Name, Decks.In(document, type.Structure)!.Value.Layer.Thickness));
    }
}
