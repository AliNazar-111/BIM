using System.Windows;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI;
using BIMDesigner.UI.Controls;
using Xbim.Ifc4.Interfaces;
using Xbim.Ifc4.SharedBldgElements;

namespace BIMDesigner.Tests;

/// <summary>
/// Braces (round 234): hollow sections up a frame's bays from one level to the next, pinned to the columns and beams they meet, carrying its sideways
/// loads in the analysis and checked for buckling as a tube is; how slender each is said against the rule; drawn in plan and 3D, saved and exported as
/// IfcMember BRACE. Every figure here worked by hand.
/// </summary>
[Collection("Wpf")]
public class BraceTests
{
    private static readonly Point2D A = new(0, 0), B = new(6000, 0), C = new(6000, 4000), D = new(0, 4000);

    /// <summary>A 6 by 4 m steel frame a storey high: SHS 150 posts on pinned pads, UB 254 beams round its top pinned to them - nothing to stand it up sideways but what braces it.</summary>
    private static (BimDocument Document, Column[] Columns, Beam[] Beams) Frame(ClearanceStandard? standard = null)
    {
        var document = BimDocument.CreateDefault();
        if (standard is { } code) document.ProjectInformation.ClearanceStandard = code;
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var post = new ColumnType("SHS 150x150x8", ColumnShape.HollowRectangular, 150, 150) { Structural = true, StructuralMaterial = BeamMaterial.Steel, WallThickness = 8 };
        document.AddType(post);
        var ub = document.TypesOf<BeamType>().Single(type => type.Name == "UB 254x146x31");
        var corners = new[] { A, B, C, D };
        var columns = corners.Select(corner => new Column { TypeId = post.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = corner, Structural = true }).ToArray();
        foreach (var column in columns) document.Add(column);
        var beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = ub.Id, LevelId = first.Id, Start = corners[i], End = corners[(i + 1) % 4] }).ToArray();
        foreach (var beam in beams) document.Add(beam);
        foreach (var column in columns) document.Add(Footings.Fit(document, column));
        return (document, columns, beams);
    }

    /// <summary>A brace from its foot on the ground floor to its top at the first, as the Brace tool puts one in.</summary>
    private static Beam Brace(BimDocument document, Point2D foot, Point2D head, string type = "CHS 88.9x5.0", double footOffset = 0)
    {
        var brace = new Beam
        {
            LevelId = document.Levels[0].Id, EndLevelId = document.Levels[1].Id, TypeId = document.TypesOf<BeamType>().Single(each => each.Name == type).Id,
            Start = foot, End = head, StartOffset = footOffset, Usage = BeamUsage.Brace, Justification = BeamJustification.Centre
        };
        document.Add(brace);
        return brace;
    }

    private static AnalyticalMember MemberOf(AnalyticalModel model, Element element) => model.Members.Single(member => member.Element == element);

    [Fact]
    public void AHollowSectionComesToItsTableFigures()
    {
        var library = BeamType.Library();

        // CHS 88.9 x 5.0: A = π/4 (88.9² - 78.9²) = 1317.9 mm², 10.35 kg/m; i = √(88.9² + 78.9²) / 4 = 29.72 mm - BS EN 10210-2's 13.2 cm², 10.3 kg/m and 2.97 cm.
        var chs = library.Single(type => type.Name == "CHS 88.9x5.0");
        Assert.Equal(BeamSection.HollowRound, chs.Section);
        Assert.Equal(1317.9, chs.SectionArea, 1);
        Assert.Equal(10.35, chs.MassPerMetre, 2);
        Assert.Equal(29.72, chs.LeastRadiusOfGyration, 2);

        // SHS 100 x 100 x 6.3, its corners square: A = 100² - 87.4² = 2361.2 mm²; I = (100⁴ - 87.4⁴) / 12 = 3,470,779 mm⁴, i = 38.34 mm - the table's 3.84 cm.
        var shs = library.Single(type => type.Name == "SHS 100x100x6.3");
        Assert.Equal(2361.2, shs.SectionArea, 1);
        Assert.Equal(38.34, shs.LeastRadiusOfGyration, 2);

        // The analysis takes them as a pipe and a tube, the same area.
        var steel = AnalyticalModel.MaterialOf(BimDocument.CreateDefault(), BeamMaterial.Steel, null);
        var pipe = AnalyticalModel.SectionOf(chs, steel);
        Assert.Equal("Pipe", pipe.Shape);
        Assert.Equal(chs.SectionArea, pipe.Area, 6);
        Assert.Equal(1163739, pipe.Iy, 0);
        var tube = AnalyticalModel.SectionOf(shs, steel);
        Assert.Equal("Tube", tube.Shape);
        Assert.Equal(shs.SectionArea, tube.Area, 6);

        // Its wall is a type parameter of a hollow section, and only of one.
        Assert.Contains(chs.GetTypeParameters(), parameter => parameter.Definition == BeamTypeParameters.WallThickness);
        Assert.DoesNotContain(library.Single(type => type.Name == "UB 254x146x31").GetTypeParameters(), parameter => parameter.Definition == BeamTypeParameters.WallThickness);
    }

    [Fact]
    public void ABraceRunsUpToTheLevelOverItAndFollowsIt()
    {
        var (document, _, _) = Frame();
        var brace = Brace(document, A, B);

        // Up the 6 by 3 m bay: √(6000² + 3000²) = 6708.2 mm along it, 10.35 kg/m x 6.708 m = 69.4 kg.
        Assert.Equal(0, Beams.Line(document, brace, 0), 6);
        Assert.Equal(3000, Beams.Line(document, brace, 1), 6);
        Assert.Equal(6708.2, Beams.TrueLength(document, brace), 1);
        var said = brace.GetInstanceParameters(document).ToDictionary(parameter => parameter.Definition.Name, parameter => parameter.Value);
        Assert.Equal(6708.2, (double)said["Length"]!, 1);
        Assert.Equal(69.4, (double)said["Mass"]!, 1);
        Assert.Equal("First Floor", said["End Level"]);

        // Its slenderness 6708.2 / 29.72 = 226: past the 180 a brace in compression is kept to in the UK.
        Assert.Equal(226, (double)said["Slenderness"]!);
        Assert.Contains(Beams.Problems(document, brace), problem => problem.StartsWith("It is 226 slender") && problem.Contains("more than the 180"));

        // The first floor raised to 3.5 m takes its top with it: √(6000² + 3500²) = 6946.2.
        document.Levels[1].Elevation = 3500;
        Assert.Equal(3500, Beams.Line(document, brace, 1), 6);
        Assert.Equal(6946.2, Beams.TrueLength(document, brace), 1);
        document.Levels[1].Elevation = 3000;

        // A CHS 139.7 x 8.0, i = √(139.7² + 123.7²) / 4 = 46.65 mm: 6708.2 / 46.65 = 144, within it - and its ends on the posts, it is clear.
        brace.TypeId = document.TypesOf<BeamType>().Single(type => type.Name == "CHS 139.7x8.0").Id;
        Assert.Equal(144, Math.Round(Beams.Slenderness(document, brace)));
        Assert.Equal("Clear", Beams.Verdict(document, brace));

        // In the US the rule is 200 (AISC 360-16, E2's user note): the CHS 88.9 at 226 is past that too.
        var (us, _, _) = Frame(ClearanceStandard.Irc);
        var slender = Brace(us, A, B);
        Assert.Contains(Beams.Problems(us, slender), problem => problem.Contains("more than the 200"));
    }

    [Fact]
    public void ABraceIsPinnedToTheFootOfOnePostAndTheTopOfTheNext()
    {
        var (document, columns, _) = Frame();
        // Its foot set 400 above the floor: still at the post's foot, its work point - and the post not shortened by it.
        var brace = Brace(document, A, B, footOffset: 400);
        var model = AnalyticalModel.Of(document);
        var member = MemberOf(model, brace);

        Assert.Equal(AnalyticalMemberKind.Brace, member.Kind);
        Assert.StartsWith("X", member.Name);
        Assert.Equal("Pipe", member.Section.Shape);
        Assert.Equal((MemberRelease.Pinned, MemberRelease.Pinned), (member.StartRelease, member.EndRelease));
        Assert.Same(MemberOf(model, columns[0]).Start, member.Start);
        Assert.Same(MemberOf(model, columns[1]).End, member.End);
        Assert.Equal(0, MemberOf(model, columns[0]).Start.At.Z, 6);
        Assert.Equal(6708.2, member.Length, 1);
        Assert.DoesNotContain(model.Problems, problem => problem.Elements.Contains(brace));
        Assert.Contains("a brace", AnalyticalModel.Said(document, brace));
        Assert.Contains("pinned at its start and pinned at its end", AnalyticalModel.Said(document, brace));

        // One up into the middle of the bay, under nothing, is joined to nothing there - and said to meet nothing.
        var loose = Brace(document, A, new Point2D(3000, 2000));
        Assert.Contains(AnalyticalModel.Of(document).Problems, problem => problem.Elements.Contains(loose) && problem.Said.StartsWith("Its end is joined to nothing"));
        Assert.Contains(Beams.Problems(document, loose), problem => problem.StartsWith("Its end meets nothing"));
    }

    [Fact]
    public void TwoBracesUpToTheMiddleOfABeamMeetItThereAsAChevron()
    {
        var (document, _, beams) = Frame();
        var middle = new Point2D(3000, 0);
        var left = Brace(document, A, middle);
        var right = Brace(document, B, middle);
        var model = AnalyticalModel.Of(document);

        // Both tops at one node on the beam's line, at its top, 3000 - the beam taken in two there.
        Assert.Same(MemberOf(model, left).End, MemberOf(model, right).End);
        var node = MemberOf(model, left).End;
        Assert.Equal((3000.0, 0.0, 3000.0), (Math.Round(node.At.X), Math.Round(node.At.Y), Math.Round(node.At.Z)));
        Assert.Equal(3, MemberOf(model, beams[0]).Nodes.Count);
        Assert.Contains(node, MemberOf(model, beams[0]).Nodes);
        Assert.Same(beams[0], Beams.BracedTo(document, left, atStart: false));
    }

    [Fact]
    public void ABracedFrameTakesItsSidewaysLoadDownItsBrace()
    {
        var (document, columns, beams) = Frame();
        var braces = new[] { Brace(document, A, B), Brace(document, B, C), Brace(document, C, D), Brace(document, D, A) };
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // A push of 1 kN/m along the beam over A-B: 6 kN, all of it into the brace in that bay - the beams pinned, the posts pinned top and foot.
        // The brace at 6000 across and 3000 up: N = 6 x 6708.2 / 6000 = 6.708 kN in tension, the post it comes down to carrying its 3 kN upward.
        var push = new LoadCase("P1", "A push along X", LoadNature.Dead);
        loading.Cases.Add(push);
        var along = MemberOf(model, beams[0]);
        loading.LineLoads.Add(new LineLoad(push, along, null, null, null, 0, along.Length, new Direction3D(1, 0, 0), "the push"));
        var analysis = StructuralAnalysis.Run(document, model, loading);
        Assert.True(analysis.Problems.Count == 0, string.Join(" | ", analysis.Problems));
        double Axial(Element element) => analysis.MemberOf(MemberOf(model, element), push).Axial;

        Assert.Equal(6.708, Axial(braces[0]), 2);
        Assert.Equal(0, Axial(braces[2]), 2);
        Assert.Equal(-3.0, Axial(columns[1]), 2);
        Assert.Equal(0, Axial(columns[0]), 2);

        // No brace has a deflection limit: it is not a beam carrying a floor.
        Assert.DoesNotContain(analysis.DeflectionChecks(document), result => result.Member.Kind == AnalyticalMemberKind.Brace);
    }

    [Fact]
    public void ABraceIsCheckedForBucklingAsATubeIs()
    {
        var (document, _, beams) = Frame();
        var brace = Brace(document, A, B);
        foreach (var (foot, head) in new[] { (B, C), (C, D), (D, A) }) Brace(document, foot, head);
        var model = AnalyticalModel.Of(document);
        var loading = StructuralLoading.Of(document, model);

        // Pushed the other way, the brace is in compression: 6.708 kN.
        var push = new LoadCase("P1", "A push along -X", LoadNature.Dead);
        loading.Cases.Add(push);
        var along = MemberOf(model, beams[0]);
        loading.LineLoads.Add(new LineLoad(push, along, null, null, null, 0, along.Length, new Direction3D(-1, 0, 0), "the push"));
        loading.Combinations.Add(new LoadCombination("P", "The push alone", LimitState.Ultimate, new[] { (push, 1.0) }));
        var analysis = StructuralAnalysis.Run(document, model, loading);
        Assert.Equal(-6.708, analysis.MemberOf(MemberOf(model, brace), push).Axial, 2);

        // BS EN 1993-1-1 6.3.1, S355 at 5 mm, curve a for a hot-finished hollow section: Ncr = π² 210000 x 1,163,739 / 6708.2² = 53.6 kN,
        // λ̄ = √(467.9 / 53.6) = 2.954, Φ = 0.5 (1 + 0.21 (2.954 - 0.2) + 2.954²) = 5.154, χ = 1 / (Φ + √(Φ² - λ̄²)) = 0.1067: Nb,Rd = 49.9 kN.
        var check = MemberStrength.Of(document, analysis).Single(each => each.Member.Element == brace);
        var buckling = check.Checks.Single(each => each.Name == "Buckling");
        Assert.Equal(49.9, buckling.Capacity, 1);
        Assert.Contains("χy 0.11, χz 0.11", buckling.Note);
        Assert.InRange(buckling.Demand, 6.6, 7.5);

        // Its section's whole strength, Npl,Rd = 1317.9 x 355 = 467.9 kN.
        Assert.Equal(467.9, check.Checks.Single(each => each.Name == "Compression").Capacity, 1);
    }

    [Fact]
    public void ItIsDrawnSquareToItsLengthAndSavedAndExported()
    {
        var (document, _, beams) = Frame();
        var brace = Brace(document, A, B);

        // In 3D a tube along its axis, cut back to the posts' faces 75 from their middles: its axis at 37.5 and 2962.5 there, its radius 44.45
        // reaching up and down 44.45 cos 26.57° = 39.76 - not the 49.7 a plumb cut would.
        var mesh = Beams.Mesh(document, brace)!;
        Assert.True(mesh.IsClosed());
        var (low, high) = mesh.Bounds()!.Value;
        Assert.Equal(2962.5 + 39.76, high.Z, 0);
        Assert.Equal(37.5 - 39.76, low.Z, 0);

        // Saved and read back as it was.
        var back = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var saved = back.Elements.OfType<Beam>().Single(each => each.Id == brace.Id);
        Assert.Equal((BeamUsage.Brace, document.Levels[1].Id, BeamJustification.Centre), (saved.Usage, saved.EndLevelId, saved.Justification));
        Assert.Equal(5.0, back.FindType<BeamType>(saved.TypeId)!.WallThickness);
        Assert.Equal(BeamSection.HollowRound, back.FindType<BeamType>(saved.TypeId)!.Section);

        // To IFC4 as an IfcMember BRACE, its member quantities along it, 6708.2 mm; the beams stay IfcBeams.
        using (var model = IfcExport.Build(document))
        {
            var member = Assert.Single(model.Instances.OfType<IIfcMember>(), each => each.PredefinedType == IfcMemberTypeEnum.BRACE);
            Assert.Equal(beams.Length, model.Instances.OfType<IIfcBeam>().Count());
            var set = model.Instances.OfType<IIfcRelDefinesByProperties>().Where(relation => relation.RelatedObjects.Contains(member))
                .Select(relation => (object)relation.RelatingPropertyDefinition).OfType<IIfcElementQuantity>().Single(each => each.Name == "Qto_MemberBaseQuantities");
            Assert.Equal(6708.2, (double)set.Quantities.OfType<IIfcQuantityLength>().Single(q => q.Name == "Length").LengthValue, 1);
        }

        // To IFC2x3 as an IfcMember called a BRACE.
        using (var model = Ifc2x3Export.Build(document))
            Assert.Single(model.Instances.OfType<Xbim.Ifc2x3.SharedBldgElements.IfcMember>(), each => each.ObjectType?.ToString() == "BRACE");

        // Billed by NRM2 as framed members, bracings: 1-9 m long, up to 25 kg/m - 15.1.2.1.4 (Table 15.1's use 4; 3 is rafters), 69.4 kg, 0.07 t to two places as a bill gives tonnes.
        var item = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).Single(each => each.From.Contains(brace.Id) && each.Rule.StartsWith("15.1."));
        Assert.Equal("15.1.2.1.4", item.Rule);
        Assert.Contains("bracings", item.Description);
        Assert.Equal(0.07, item.Quantity, 4);
    }

    [Fact]
    public void ASectionSeesTheXUpTheFaceBeyondIt()
    {
        var (document, columns, beams) = Frame();
        var up = Brace(document, D, C);
        var down = Brace(document, C, D);
        var behind = Brace(document, A, B);

        // Across the frame at y 2000, looking north: the face D-C 2000 beyond the cut, the face A-B behind the viewer.
        var marker = new SectionMarker { Start = new Point2D(-1000, 2000), End = new Point2D(7000, 2000), LevelId = document.Levels[0].Id };
        document.Add(marker);
        var drawing = SectionProjection.Build(document, marker);
        SectionPiece Seen(Element element) => Assert.Single(drawing.Pieces, piece => piece.ElementId == element.Id && piece.Depth == SectionDepth.Seen);

        // The tube from D seen square on: its axis from the post's face 75 along at 37.5 up to 5925 along at 2962.5, along the section 1000 more;
        // 88.9 across, square to its length - up and down 44.45 cos 26.57° = 39.76 and along 44.45 sin 26.57° = 19.88 at its ends, as long as
        // √(5850² + 2925²) = 6540.4: 6540.4 x 88.9 = 581,400 mm² of it seen, 2000 - 44.45 = 1955.6 from the cut at its nearest.
        var tube = Seen(up);
        Assert.Equal(1000 + 75 - 19.88, tube.Bounds.Left, 0);
        Assert.Equal(37.5 - 39.76, tube.Bounds.Bottom, 0);
        Assert.Equal(1000 + 5925 + 19.88, tube.Bounds.Right, 0);
        Assert.Equal(2962.5 + 39.76, tube.Bounds.Top, 0);
        Assert.InRange(Math.Abs(Polygon2D.SignedArea(tube.Shape!.Select(point => new Point2D(point.X, point.Y)).ToList())), 581400 * 0.99, 581400 * 1.001);
        Assert.Equal(1955.6, tube.Distance!.Value, 1);
        Assert.Equal(SectionPart.Frame, tube.Part);

        // The other up the same face the mirror of it - an X; the one behind the viewer not seen at all.
        var other = Seen(down);
        Assert.Equal(tube.Bounds.Left, other.Bounds.Left, 3);
        Assert.Equal(tube.Bounds.Top, other.Bounds.Top, 3);
        Assert.DoesNotContain(drawing.Pieces, piece => piece.ElementId == behind.Id);

        // The posts at C and D seen whole, the two behind not; the beam along D-C seen; the beams across cut and seen beyond, the one behind neither.
        Assert.Equal(2, columns.Count(column => drawing.Pieces.Any(piece => piece.ElementId == column.Id && piece.Depth == SectionDepth.Seen)));
        Assert.DoesNotContain(drawing.Pieces, piece => piece.ElementId == columns[0].Id || piece.ElementId == columns[1].Id);
        Seen(beams[2]);
        Assert.Contains(drawing.Pieces, piece => piece.ElementId == beams[1].Id && piece.Depth == SectionDepth.Cut);
        Assert.Contains(drawing.Pieces, piece => piece.ElementId == beams[1].Id && piece.Depth == SectionDepth.Seen);
        Assert.DoesNotContain(drawing.Pieces, piece => piece.ElementId == beams[0].Id);
    }

    [Fact]
    public void ALevelDeletedLeavesABraceItsTop()
    {
        var (document, _, _) = Frame();
        var brace = Brace(document, A, B);
        var command = new DeleteLevelCommand(document, document.Levels[1]);
        command.Redo();
        Assert.Equal(Guid.Empty, brace.EndLevelId);
        Assert.Equal(3000, Beams.Line(document, brace, 1), 6);
        command.Undo();
        Assert.Equal(document.Levels[1].Id, brace.EndLevelId);
        Assert.Equal(0, brace.EndOffset);
    }

    [Fact]
    public void TheBraceToolPutsInOneOrTwoCrossed()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                var (document, _, _) = Frame();
                var plan = new PlanView { Document = document, ActiveLevelId = document.Levels[0].Id };
                plan.SetTool(PlanTool.Brace);
                Assert.Same(document.Levels[1], plan.BraceTopLevel());

                // One: foot then top, up to the level over this one, a hollow section to start with.
                Assert.True(plan.ClickBrace(A));
                Assert.True(plan.ClickBrace(B));
                var one = Assert.Single(document.Elements.OfType<Beam>(), beam => beam.Usage == BeamUsage.Brace);
                Assert.Equal((A, B, document.Levels[1].Id, BeamJustification.Centre), (one.Start, one.End, one.EndLevelId, one.Justification));
                Assert.True(Beams.TypeOf(document, one).IsHollow);

                // Crossed: two, one up each way across the bay - an X in its elevation, one line in plan.
                plan.ActiveBraceCrossed = true;
                Assert.True(plan.ClickBrace(B));
                Assert.True(plan.ClickBrace(C));
                var braces = document.Elements.OfType<Beam>().Where(beam => beam.Usage == BeamUsage.Brace).ToList();
                Assert.Equal(3, braces.Count);
                Assert.Contains(braces, brace => brace.Start == B && brace.End == C);
                Assert.Contains(braces, brace => brace.Start == C && brace.End == B);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
}
