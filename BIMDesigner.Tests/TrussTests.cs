using System.IO;
using System.Windows;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Trusses (round 237): laid out by their type, analysed as chords running on through their panel points and webs pinned at their ends, held sideways where
/// they say, loaded by the roofs over them, billed, saved and exported. A Pratt of 6 panels over 12 m, 1500 deep between its chords' lines, on two steel posts
/// fixed at their feet; every figure here worked by hand.
/// </summary>
public class TrussTests
{
    private static readonly double Tan15 = Math.Tan(15 * Math.PI / 180);

    private static BimDocument Posts(params Point2D[] at)
    {
        var document = BimDocument.CreateDefault();
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        foreach (var point in at)
        {
            var column = new Column { TypeId = post.Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Location = point, Structural = true };
            document.Add(column);
            var pad = Footings.Fit(document, column);
            pad.Fixity = SupportFixity.Fixed;
            document.Add(pad);
        }

        return document;
    }

    private static Truss Put(BimDocument document, string type, Point2D start, Point2D end)
    {
        var truss = new Truss { TypeId = document.TypesOf<TrussType>().Single(each => each.Name == type).Id, LevelId = document.Levels[1].Id, Start = start, End = end };
        document.Add(truss);
        return truss;
    }

    private static List<AnalyticalMember> Of(AnalyticalModel model, Truss truss, TrussRole role) =>
        model.Members.Where(member => member.Element == truss && member.TrussRole == role).ToList();

    private static bool Has(IEnumerable<TrussBar> bars, TrussRole role, double s0, double h0, double s1, double h1) =>
        bars.Any(bar => bar.Role == role && Math.Abs(bar.S0 - s0) < 0.01 && Math.Abs(bar.H0 - h0) < 0.01 && Math.Abs(bar.S1 - s1) < 0.01 && Math.Abs(bar.H1 - h1) < 0.01);

    [Fact]
    public void EachLayoutPutsItsWebsWhereItsDrawingDoes()
    {
        // A Pratt of 6 panels over 12 m, 1500 deep: two chords, a vertical at each of its 7 panel points and a diagonal in each panel - 15 bars. Its
        // diagonals slope down to the middle: the first from the top at its start to the bottom 2 m in, the last from the bottom 10 m in to the top at its end.
        var pratt = Trusses.Layout(TrussLayout.Pratt, 6, 12000, 1500);
        Assert.Equal(15, pratt.Count);
        Assert.Equal(7, pratt.Count(bar => bar.Role == TrussRole.Web && bar.S0 == bar.S1));
        Assert.True(Has(pratt, TrussRole.Web, 0, 1500, 2000, 0));
        Assert.True(Has(pratt, TrussRole.Web, 4000, 1500, 6000, 0));
        Assert.True(Has(pratt, TrussRole.Web, 10000, 0, 12000, 1500));

        // A Howe the other way: up to the middle.
        var howe = Trusses.Layout(TrussLayout.Howe, 6, 12000, 1500);
        Assert.True(Has(howe, TrussRole.Web, 0, 0, 2000, 1500));
        Assert.True(Has(howe, TrussRole.Web, 10000, 1500, 12000, 0));

        // A Warren of 8 panels, 1500 each: posts at its ends and a diagonal each way in turn, none between - 2 + 2 + 8 = 12.
        var warren = Trusses.Layout(TrussLayout.Warren, 8, 12000, 1200);
        Assert.Equal(12, warren.Count);
        Assert.True(Has(warren, TrussRole.Web, 0, 0, 1500, 1200));
        Assert.True(Has(warren, TrussRole.Web, 1500, 1200, 3000, 0));
        Assert.Equal(2, warren.Count(bar => bar.Role == TrussRole.Web && bar.S0 == bar.S1));

        // A pitched Pratt at 15° over 12 m: its rise 6000 tan 15° = 1607.7; its top chord in two to the apex; a vertical at each of its 5 inner panel
        // points, the middle one the rise tall; no diagonal in the panels at its heels - 1 + 2 + 5 + 4 = 12.
        var rise = 6000 * Tan15;
        Assert.Equal(1607.7, rise, 1);
        var pitched = Trusses.Layout(TrussLayout.PitchedPratt, 6, 12000, rise);
        Assert.Equal(12, pitched.Count);
        Assert.True(Has(pitched, TrussRole.TopChord, 0, 0, 6000, rise));
        Assert.True(Has(pitched, TrussRole.Web, 6000, 0, 6000, rise));
        Assert.True(Has(pitched, TrussRole.Web, 2000, 0, 2000, rise / 3));
        Assert.True(Has(pitched, TrussRole.Web, 2000, rise / 3, 4000, 0));

        // A Fink over 9 m at 35°: its rise 4500 tan 35° = 3150.9; its webs from the bottom chord's third points, 3 and 6 m in, to the slopes' middles -
        // 2250 along, half the rise up - and to the apex: a W, 7 bars.
        var finkRise = 4500 * Math.Tan(35 * Math.PI / 180);
        Assert.Equal(3150.9, finkRise, 1);
        var fink = Trusses.Layout(TrussLayout.Fink, 3, 9000, finkRise);
        Assert.Equal(7, fink.Count);
        Assert.True(Has(fink, TrussRole.Web, 3000, 0, 2250, finkRise / 2));
        Assert.True(Has(fink, TrussRole.Web, 3000, 0, 4500, finkRise));
        Assert.True(Has(fink, TrussRole.Web, 6000, 0, 6750, finkRise / 2));
    }

    [Fact]
    public void ATrussOnTwoPostsCarriesItsPanelLoadsAsForcesAlongItsMembers()
    {
        var document = Posts(new Point2D(0, 0), new Point2D(12000, 0));
        var truss = Put(document, "Pratt Truss - Steel 1500", new Point2D(0, 0), new Point2D(12000, 0));
        var model = AnalyticalModel.Of(document);

        // Its bottom chord on the posts' tops at 3000, its top chord 1500 over it, each one member through its 7 panel points; 13 webs pinned at their ends.
        var (top, bottom) = (Assert.Single(Of(model, truss, TrussRole.TopChord)), Assert.Single(Of(model, truss, TrussRole.BottomChord)));
        Assert.Equal((0.0, 0.0, 3000.0), (bottom.Start.At.X, bottom.Start.At.Y, bottom.Start.At.Z));
        Assert.Equal(4500, top.Start.At.Z, 6);
        Assert.Equal(7, top.Nodes.Count);
        Assert.Equal(7, bottom.Nodes.Count);
        var webs = Of(model, truss, TrussRole.Web);
        Assert.Equal(13, webs.Count);
        Assert.All(webs.Concat(new[] { top, bottom }), member => Assert.Equal((MemberRelease.Pinned, MemberRelease.Pinned), (member.StartRelease, member.EndRelease)));
        Assert.DoesNotContain(model.Problems, problem => problem.Elements.Contains(truss));

        // 10 kN down at each of its 5 inner top panel points. Each post 25 kN. Cut through the middle panels: M at 6 m = 25 x 6 - 10 x (4 + 2) = 90 kNm,
        // the top chord 90 / 1.5 = 60 kN in compression; M at 4 m = 25 x 4 - 10 x 2 = 80 kNm, the bottom chord 80 / 1.5 = 53.33 kN in tension there. The end
        // panel's shear 25 kN: its diagonal, at 1500 over 2500, 25 / 0.6 = 41.67 kN in tension, the post at the end 25 kN in compression; the middle
        // vertical takes only its own panel point's 10 kN. Those are a pin-jointed truss's; the chords here run on through the panel points, so they bend
        // with the truss and carry a little of its moment themselves - each under 1 kNm - and their forces and the webs' come out up to 2% under.
        var loading = StructuralLoading.Of(document, model);
        var panelLoads = new LoadCase("P1", "Panel loads", LoadNature.Dead);
        loading.Cases.Add(panelLoads);
        foreach (var node in top.Nodes.Where(node => node.At.X > 1 && node.At.X < 11999))
            loading.PointLoads.Add(new PointLoad(panelLoads, top, null, node.At, new Direction3D(0, 0, -10), "10 kN at a panel point"));
        var analysis = StructuralAnalysis.Run(document, model, loading);
        Assert.True(analysis.Problems.Count == 0, string.Join(" | ", analysis.Problems));
        double Axial(AnalyticalMember member) => analysis.MemberOf(member, panelLoads).Axial;
        AnalyticalMember Web(double x0, double z0, double x1, double z1) => webs.Single(web =>
            (Near(web.Start.At, x0, z0) && Near(web.End.At, x1, z1)) || (Near(web.Start.At, x1, z1) && Near(web.End.At, x0, z0)));
        static bool Near(Point3D at, double x, double z) => Math.Abs(at.X - x) < 1 && Math.Abs(at.Z - z) < 1;

        Assert.InRange(Axial(top), -60, -58.8);
        Assert.InRange(Axial(bottom), 52.27, 53.34);
        Assert.InRange(Axial(Web(0, 4500, 2000, 3000)), 40.83, 41.67);
        Assert.InRange(Axial(Web(12000, 4500, 10000, 3000)), 40.83, 41.67);
        Assert.InRange(Axial(Web(0, 3000, 0, 4500)), -25, -24.5);
        Assert.InRange(Axial(Web(6000, 3000, 6000, 4500)), -10, -9.8);

        // And at mid span the 90 kNm is all there: the top chord's force times 1.5 m, and the two chords' own moments.
        var (topMoment, bottomMoment) = (analysis.MemberOf(top, panelLoads).MomentY, analysis.MemberOf(bottom, panelLoads).MomentY);
        Assert.InRange(Math.Abs(topMoment) + Math.Abs(bottomMoment), 0.5, 2);
        Assert.Equal(90, -Axial(top) * 1.5 + Math.Abs(topMoment) + Math.Abs(bottomMoment), 1);
        Assert.Equal(50, analysis.TotalReaction(panelLoads).Z, 1);
        // Its top chord held sideways at all 7 of its panel points, its ends among them; loaded in its own plane, the links take nothing.
        Assert.Equal(0, analysis.HoldsOf(panelLoads).Y, 1);
        Assert.Contains(analysis.Notes, note => note.StartsWith("Trusses' chords held sideways at 7 nodes", StringComparison.Ordinal));
    }

    [Fact]
    public void ItsChordsBuckleBetweenWhatHoldsThem()
    {
        var document = Posts(new Point2D(0, 0), new Point2D(12000, 0));
        var truss = Put(document, "Pratt Truss - Steel 1500", new Point2D(0, 0), new Point2D(12000, 0));
        var model = AnalyticalModel.Of(document);
        var (top, bottom) = (Of(model, truss, TrussRole.TopChord).Single(), Of(model, truss, TrussRole.BottomChord).Single());

        // In its own plane each chord buckles a panel long, 2 m, its webs holding it; its top chord, held by the purlins at each panel point, out of it the same;
        // its bottom chord, held only at its ends, out of its plane over the whole 12 m.
        Assert.Equal((2000.0, 2000.0), (MemberStrength.LengthsOf(model, top).Strong, MemberStrength.LengthsOf(model, top).Weak));
        Assert.Equal((2000.0, 12000.0), (MemberStrength.LengthsOf(model, bottom).Strong, MemberStrength.LengthsOf(model, bottom).Weak));

        // Its top chord held at its ends only: 12 m out of its plane; its bottom chord tied at its panel points: 2 m.
        truss.TopChordHeld = TrussRestraint.Ends;
        truss.BottomChordHeld = TrussRestraint.PanelPoints;
        model = AnalyticalModel.Of(document);
        (top, bottom) = (Of(model, truss, TrussRole.TopChord).Single(), Of(model, truss, TrussRole.BottomChord).Single());
        Assert.Equal(12000, MemberStrength.LengthsOf(model, top).Weak, 6);
        Assert.Equal(2000, MemberStrength.LengthsOf(model, bottom).Weak, 6);

        // Still nothing free to move: the top chord's two ends held, the bottom chord's inner panel points tied.
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        Assert.True(analysis.Problems.Count == 0, string.Join(" | ", analysis.Problems));
        Assert.Contains(analysis.Notes, note => note.StartsWith("Trusses' chords held sideways at 7 nodes", StringComparison.Ordinal));
    }

    [Fact]
    public void ATrussOnNothingIsSaidToBe()
    {
        var document = Posts(new Point2D(0, 0));
        var truss = Put(document, "Pratt Truss - Steel 1500", new Point2D(0, 0), new Point2D(12000, 0));
        var model = AnalyticalModel.Of(document);
        var problem = Assert.Single(model.Problems, each => each.Elements.Contains(truss));
        Assert.StartsWith("Its end bears on nothing in the analytical model", problem.Said);
    }

    [Fact]
    public void APitchedRoofOverTrussesLoadsTheirTopChordsByTheEaveEachTakes()
    {
        // Four posts 12 by 6 m, a beam along each long side; pitched Pratt trusses at 15° across the 6 m, 4 m apart, on the beams and the posts; a gable roof
        // over them at 15°, 150 over their top chords. Each slope's eave is 12 m: the end trusses take 2 m of it, the inner ones 4 m - half way to the next.
        var document = Posts(new Point2D(0, 0), new Point2D(12000, 0), new Point2D(12000, 6000), new Point2D(0, 6000));
        var ub = document.TypesOf<BeamType>().Single(type => type.Name == "UB 254x146x31");
        foreach (var (a, b) in new[] { (new Point2D(0, 0), new Point2D(12000, 0)), (new Point2D(12000, 6000), new Point2D(0, 6000)) })
            document.Add(new Beam { TypeId = ub.Id, LevelId = document.Levels[1].Id, Start = a, End = b });
        var trusses = new[] { 0.0, 4000, 8000, 12000 }.Select(x => Put(document, "Pitched Pratt Truss - Steel 15°", new Point2D(x, 0), new Point2D(x, 6000))).ToArray();
        var roofType = document.TypesOf<RoofType>().First(type => type.Name == "Roof - Slate on Timber Rafters 150mm");
        var roof = new Roof { TypeId = roofType.Id, LevelId = document.Levels[1].Id, HeightOffset = 150 };
        roof.SetBoundary(new[] { new Point2D(0, 0), new Point2D(12000, 0), new Point2D(12000, 6000), new Point2D(0, 6000) });
        roof.SetEdges(Enumerable.Range(0, 4).Select(i => new RoofEdge { DefinesSlope = i % 2 == 0, SlopeDegrees = 15, OnLeftOfWall = false }));
        document.Add(roof);

        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);
        Assert.Contains(loading.Notes, note => note.StartsWith("Trusses:", StringComparison.Ordinal));

        // The roof's imposed load, 0.6 kN/m² on plan for a roof under 30° no one goes on: 0.6 x 72 = 43.2 kN, all of it on the trusses' top chords -
        // 0.6 x 2 x 6 = 7.2 kN on each end one, 14.4 on each inner one - none on the beams.
        var imposed = loading.Cases.Single(each => each.Nature == LoadNature.RoofImposed);
        double On(Truss truss, LoadCase loadCase) =>
            -loading.PointLoads.Where(load => load.Case == loadCase && load.Member?.Element == truss).Sum(load => load.Force.Z)
            - loading.LineLoads.Where(load => load.Case == loadCase && load.Member?.Element == truss).Sum(load => load.Force.Z * load.Length / 1000);
        Assert.Equal(7.2, On(trusses[0], imposed), 2);
        Assert.Equal(14.4, On(trusses[1], imposed), 2);
        Assert.Equal(14.4, On(trusses[2], imposed), 2);
        Assert.Equal(7.2, On(trusses[3], imposed), 2);
        Assert.Equal(43.2, loading.Total(imposed), 2);
        Assert.DoesNotContain(loading.LineLoads, load => load.Case == imposed && load.Member is { Kind: AnalyticalMemberKind.Beam, TrussRole: null });

        // Spread evenly up each slope's 3 m on plan: along the top chord, rescaled to its length up the slope - 14.4 / 2 slopes / 3 m on plan x cos 15° kN
        // a metre of chord on an inner one.
        var line = loading.LineLoads.First(load => load.Case == imposed && load.Member?.Element == trusses[1]);
        Assert.Equal(-14.4 / 2 / 3 * Math.Cos(15 * Math.PI / 180), line.Force.Z, 3);

        // Analysed: nothing free to move, and what the posts push back with is what is on the roof and the frame.
        var analysis = StructuralAnalysis.Run(document, model, loading);
        Assert.True(analysis.Problems.Count == 0, string.Join(" | ", analysis.Problems));
        Assert.Equal(43.2, analysis.TotalReaction(imposed).Z, 1);
    }

    [Fact]
    public void ATrussIsSavedMovedMirroredAndCopied()
    {
        var document = Posts(new Point2D(0, 0), new Point2D(12000, 0));
        var truss = Put(document, "Howe Truss - Steel 1500", new Point2D(0, 0), new Point2D(12000, 0));
        truss.Offset = 250;
        truss.Bearing = TrussBearing.Top;
        truss.TopChordHeld = TrussRestraint.Ends;
        truss.BottomChordHeld = TrussRestraint.PanelPoints;
        var howe = Trusses.TypeOf(document, truss);
        howe.Panels = 8;
        howe.Height = 1800;

        var back = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var opened = back.Find<Truss>(truss.Id)!;
        Assert.Equal((truss.Start, truss.End, 250.0, TrussBearing.Top, TrussRestraint.Ends, TrussRestraint.PanelPoints),
            (opened.Start, opened.End, opened.Offset, opened.Bearing, opened.TopChordHeld, opened.BottomChordHeld));
        var type = Trusses.TypeOf(back, opened);
        Assert.Equal((TrussLayout.Howe, 8, 1800.0), (type.Layout, type.Panels, type.Height));
        Assert.Equal("SHS 150x150x8.0", Trusses.MemberType(back, type, TrussRole.TopChord).Name);
        Assert.Equal("CHS 114.3x6.3", Trusses.MemberType(back, type, TrussRole.Web).Name);
        Assert.Equal(6, back.TypesOf<TrussType>().Count());

        // Moved, mirrored and copied: its ends go with it; the copy keeps how it bears and is held.
        ElementTransforms.Move(truss, new Vector2D(1000, 500));
        Assert.Equal((new Point2D(1000, 500), new Point2D(13000, 500)), (truss.Start, truss.End));
        ElementTransforms.Mirror(truss, new Line2D(new Point2D(0, 0), new Vector2D(1, 0)));
        Assert.Equal(-500, truss.Start.Y, 6);
        var copy = (Truss)ElementCopy.Clone(truss)!;
        Assert.Equal((truss.Start, truss.End, truss.Offset, truss.Bearing, truss.TopChordHeld, truss.BottomChordHeld),
            (copy.Start, copy.End, copy.Offset, copy.Bearing, copy.TopChordHeld, copy.BottomChordHeld));
    }

    [Fact]
    public void ATrussGoesOutToIfcAndSafAndIsBilled()
    {
        var document = Posts(new Point2D(0, 0), new Point2D(12000, 0));
        var truss = Put(document, "Pratt Truss - Steel 1500", new Point2D(0, 0), new Point2D(12000, 0));

        // IFC4: an assembly, a TRUSS, of 15 members - its two chords CHORDs, its 13 webs MEMBERs - each a body of its own.
        using (var model = IfcExport.Build(document))
        {
            var assembly = Assert.Single(model.Instances.OfType<IIfcElementAssembly>(), each => each.PredefinedType == IfcElementAssemblyTypeEnum.TRUSS);
            var parts = model.Instances.OfType<IIfcRelAggregates>().Where(relation => relation.RelatingObject == assembly).SelectMany(relation => relation.RelatedObjects).OfType<IIfcMember>().ToList();
            Assert.Equal(15, parts.Count);
            Assert.Equal(2, parts.Count(part => part.PredefinedType == IfcMemberTypeEnum.CHORD));
            Assert.Equal(13, parts.Count(part => part.PredefinedType == IfcMemberTypeEnum.MEMBER));
            Assert.All(parts, part => Assert.NotNull(part.Representation));
            Assert.Equal(15, parts.Select(part => part.GlobalId.ToString()).Distinct().Count());
        }

        // IFC2x3: one assembly, a TRUSS.
        using (var model = Ifc2x3Export.Build(document))
            Assert.Single(model.Instances.OfType<Xbim.Ifc2x3.ProductExtension.IfcElementAssembly>(), each => each.PredefinedType == Xbim.Ifc2x3.ProductExtension.IfcElementAssemblyTypeEnum.TRUSS);

        // SAF: its chords truss chords, its webs truss diagonals.
        var rows = SafExport.Build(document).Single(sheet => sheet.Name == "StructuralCurveMember").Rows;
        Assert.Equal(2, rows.Count(row => (string?)row[1] == "Truss chord"));
        Assert.Equal(13, rows.Count(row => (string?)row[1] == "Truss diagonal"));

        // NRM2 15.1, framed members, trusses: its chords 12 m long at 35.7 kg/m - over 9 m, 25-50 kg/m, 15.1.3.2.7 - its webs 1-9 m long at
        // 10.3 kg/m, 15.1.2.1.7; the two come to what it weighs. Its erection, 15.2, is billed with the posts'.
        var items = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).Where(item => item.From.Contains(truss.Id)).ToList();
        Assert.Contains(items, item => item.Rule == "15.1.3.2.7" && item.Description.EndsWith("trusses", StringComparison.Ordinal));
        Assert.Contains(items, item => item.Rule == "15.1.2.1.7");
        Assert.Equal(Trusses.Mass(document, truss) / 1000, items.Where(item => item.Rule.StartsWith("15.1.", StringComparison.Ordinal)).Sum(item => item.Quantity), 1);
        Assert.Contains(items, item => item.Rule == "15.2");

        // A timber trussed rafter, by number: 16.2.1.1, a roof truss.
        var fink = Put(document, "Fink Trussed Rafter - Timber 35°", new Point2D(0, 3000), new Point2D(9000, 3000));
        var rafter = Assert.Single(BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items), item => item.From.Contains(fink.Id));
        Assert.Equal(("16.2.1.1", "nr", 1.0), (rafter.Rule, rafter.Unit, rafter.Quantity));
        Assert.Contains("roof trusses, Fink Trussed Rafter - Timber 35°, 9000mm span", rafter.Description);
    }

    [Fact]
    public void TheTrussToolPutsOneInFromEndToEnd()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var document = Posts(new Point2D(0, 0), new Point2D(12000, 0));
                var plan = new PlanView { Document = document, ActiveLevelId = document.Levels[1].Id };
                plan.SetTool(PlanTool.Truss);
                plan.ActiveTrussOffset = 100;

                Assert.True(plan.ClickTruss(new Point2D(0, 0)));
                Assert.False(plan.ClickTruss(new Point2D(200, 0)));
                Assert.True(plan.ClickTruss(new Point2D(12000, 0)));
                var truss = Assert.Single(document.Elements.OfType<Truss>());
                Assert.Equal((new Point2D(0, 0), new Point2D(12000, 0), 100.0), (truss.Start, truss.End, truss.Offset));
                Assert.Equal(document.Levels[1].Id, truss.LevelId);
                Assert.Equal("Pratt Truss - Steel 1500", Trusses.TypeOf(document, truss).Name);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}
