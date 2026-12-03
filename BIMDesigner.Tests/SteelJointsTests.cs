using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Datums;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>Steel joints as objects (round 182): end plates, fin plates and base plates written on their members, fitted from the analysis, checked as given, laid in the model and written to the IFC.</summary>
public class SteelJointsTests
{
    private static readonly SteelSection Ub = new("I Section", 406.4, 177.9, 12.8, 7.8, 7600, 21600e4, 1160e4, 1060e3, 130e3, 1190e3, 202e3, 45e4, 0.5e12, 10);

    [Fact]
    public void AJointIsWrittenAndReadBothWays()
    {
        // As P358 sets a partial depth end plate out, in mm; read back to the same.
        const string end = "End plate 150 x 250 x 10 S275, 6 M20 8.8 in 3 rows at 70, 90 gauge, 6 fillets";
        var joint = SteelJoint.Parse(end)!;
        Assert.Equal((SteelJointKind.EndPlate, 150.0, 250.0, 10.0, "S275", 6, 20.0, "8.8", 3, 70.0, 90.0, 6.0),
            (joint.Kind, joint.Width, joint.Depth, joint.Thickness, joint.Grade, joint.Bolts, joint.Bolt, joint.BoltGrade, joint.Rows, joint.Pitch, joint.Gauge, joint.Weld));
        Assert.Equal(2, joint.Lines);
        Assert.Equal(22, joint.Hole);
        Assert.Equal(245, joint.TensileArea);
        Assert.Equal(end, joint.ToString());

        // Typed loosely, the rest as P358 has it, and tidied.
        Assert.Equal(end, SteelJoint.Parse("end plate 150x250x10, 6 M20")!.ToString());

        // A fin plate's one line has no gauge; a base plate's bolts are grade 4.6 unless said.
        Assert.Equal("Fin plate 110 x 220 x 10 S275, 3 M20 8.8 in 3 rows at 70, 6 fillets", SteelJoint.Parse("Fin plate 110 x 220 x 10, 3 M20")!.ToString());
        Assert.Equal("4.6", SteelJoint.Parse("Base plate 360 x 400 x 15 S275, 4 M20 in 2 rows at 90, 100 gauge")!.BoltGrade);

        // In the US, in inches: a 3/4 in A325-N's hole is 13/16 in, its area the Manual's 0.442 in², and a plate over a foot still in inches.
        const string us = "End plate 6\" x 9\" x 3/8\" A36, 6 3/4\" A325-N in 3 rows at 3\", 3 1/2\" gauge, 1/4\" fillets";
        var tab = SteelJoint.Parse(us)!;
        Assert.Equal((152.4, 228.6, 9.525, 19.05, 76.2, 88.9, 6.35), (tab.Width, tab.Depth, tab.Thickness, tab.Bolt, tab.Pitch, tab.Gauge, tab.Weld));
        Assert.True(tab.Us);
        Assert.Equal(20.6, tab.Hole, 6);
        Assert.Equal(285, tab.TensileArea);
        Assert.Equal(us, tab.ToString());
        const string base_ = "Base plate 14 1/2\" x 16\" x 1 1/4\" A36, 4 3/4\" F1554-36 in 2 rows at 13\", 11\" gauge, 5/16\" fillets";
        Assert.Equal(base_, SteelJoint.Parse(base_)!.ToString());

        // What cannot be made is not read: no thickness, bolts that do not fill their rows; blank clears it, nonsense is refused.
        Assert.Null(SteelJoint.Parse("End plate 150 x 250, 6 M20"));
        Assert.Null(SteelJoint.Parse("End plate 150 x 250 x 10 S275, 5 M20 8.8 in 2 rows at 70"));
        var held = "x";
        Assert.True(SteelJoints.Take(" ", value => held = value));
        Assert.Equal(string.Empty, held);
        Assert.False(SteelJoints.Take("a plate", value => held = value));
    }

    [Fact]
    public void AJointGivenIsCheckedAsTheDesignWasAndATooLightOneFails()
    {
        // The end plate a 406 UB wants at 100 kN, written down: two rows, 244 deep - 0.6 of the beam to the millimetre.
        var designed = SteelJoints.EndPlate(Ub, SteelJoints.EndPlateRows(100, Ub, false), false);
        Assert.Equal("End plate 150 x 244 x 10 S275, 4 M20 8.8 in 2 rows at 70, 90 gauge, 6 fillets", designed.ToString());

        // Given back, every check comes to what the design found, and nothing is wanted; its setting out is checked besides.
        var (asDesigned, wants) = JointDesign.EndPlateEurocode(100, Ub, 12);
        var (asGiven, nothing) = JointDesign.EndPlateEurocode(100, Ub, 12, designed);
        Assert.Contains("150 by 244 by 10", wants);
        Assert.Equal(string.Empty, nothing);
        foreach (var check in asDesigned) Assert.Equal(check.Capacity, asGiven.Single(each => each.Name == check.Name).Capacity, 9);
        Assert.Contains(asGiven, check => check.Name == "Bolts' pitch" && check.Demand == 2.2 * 22 && check.Capacity == 70);
        Assert.Contains(asGiven, check => check.Name == "Bolts within the plate" && check.Demand == 40 + 70 + 40 && check.Capacity == 244);

        // At 500 kN those four bolts at 0.8 of 94.08 kN are too few; and rows 40 apart are closer than 2.2 d0.
        Assert.True(JointDesign.EndPlateEurocode(500, Ub, 12, designed).Checks.Single(check => check.Name == "Bolts in shear").Ratio > 1);
        var close = SteelJoint.Parse("End plate 150 x 244 x 10 S275, 4 M20 8.8 in 2 rows at 40, 90 gauge, 6 fillets")!;
        Assert.True(JointDesign.EndPlateEurocode(100, Ub, 12, close).Checks.Single(check => check.Name == "Bolts' pitch").Ratio > 1);

        // A fin plate in two lines by the elastic method. The 406's own is four M20 in one line, 60 from the weld; two lines 70 apart on a plate 180 wide put the group's centre 95 out,
        // its bolts 35 either side of it and 35 and 105 above and below: Ip = 8 x 35² + 4 x (35² + 105²) = 58,800, α = 95 x 35 / Ip, β = 95 x 105 / Ip, the group 8 Fv / √((1 + 8α)² + (8β)²).
        var one = SteelJoints.FinPlate(Ub, false);
        Assert.Equal(4, one.Bolts);
        var two = one with { Width = 180, Bolts = 8, Gauge = 70 };
        double Group(SteelJoint joint) => JointDesign.FinPlateEurocode(300, Ub, 12, joint).Checks.Single(check => check.Name == "Bolt group in shear").Capacity;
        Assert.Equal(JointDesign.FinPlateEurocode(300, Ub, 12).Checks.Single(check => check.Name == "Bolt group in shear").Capacity, Group(one), 9);
        var (alpha, beta, fv) = (95.0 * 35 / 58800, 95.0 * 105 / 58800, 0.6 * 800 * 245 / 1.25 / 1000);
        Assert.Equal(8 * fv / Math.Sqrt(Math.Pow(1 + 8 * alpha, 2) + Math.Pow(8 * beta, 2)), Group(two), 9);

        // A base plate given thinner than its load asks: its bearing width c, tp √(fy / 3 fjd), and with it what it carries, fall.
        var column = new SteelSection("I Section", 152.4, 152.2, 6.8, 5.8, 2900, 1250e4, 400e4, 164e3, 52.6e3, 182e3, 80.2e3, 4.6e4, 0.03e12, 7);
        var thick = SteelJoint.Parse("Base plate 260 x 260 x 25 S275, 4 M20 4.6 in 2 rows at 60, 95 gauge, 6 fillets")!;
        var thin = thick with { Thickness = 10 };
        Assert.True(JointDesign.BasePlateEurocode(1200, column, 28, thin).Check.Capacity < JointDesign.BasePlateEurocode(1200, column, 28, thick).Check.Capacity);
    }

    /// <summary>A steel frame 6 m by 4 m on pads, its beams 305 UBs or W12s: its columns run on up past its beams, so each beam frames into a column's side on an end plate.</summary>
    internal static (BimDocument Document, List<Column> Columns, List<Beam> Beams) Frame(bool us)
    {
        var document = BimDocument.CreateDefault();
        if (us) document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var levels = document.Levels.Where(level => level.Elevation >= 0).OrderBy(level => level.Elevation).ToList();
        if (levels.Count < 3)
        {
            var roof = new Level { Name = "Roof", Elevation = levels[^1].Elevation + 3000 };
            document.AddLevel(roof);
            levels.Add(roof);
        }
        var columnType = document.TypesOf<ColumnType>().First(type => type.Structural && type.Shape == ColumnShape.IBeam);
        var beamType = document.TypesOf<BeamType>().First(type => type.Name == (us ? "W12x26" : "UB 305x165x40"));
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) };
        var columns = corners.Select(corner => new Column { TypeId = columnType.Id, LevelId = levels[0].Id, TopLevelId = levels[2].Id, Location = corner, Structural = true }).ToList();
        foreach (var column in columns) document.Add(column);
        var beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = beamType.Id, LevelId = levels[1].Id, Start = corners[i], End = corners[(i + 1) % 4], Mark = $"B{i + 1}" }).ToList();
        foreach (var beam in beams) document.Add(beam);
        foreach (var column in columns) document.Add(Footings.Fit(document, column));
        return (document, columns, beams);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFramesJointsAreFittedFromItsAnalysisAndCheckedAsGiven(bool us)
    {
        var (document, columns, beams) = Frame(us);
        var model = AnalyticalModel.Of(document);
        var analysis = StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model));
        var fitted = SteelJoints.Fit(document, analysis);

        // Each beam's two ends on an end plate, each column's foot on a base plate.
        Assert.Equal(12, fitted.Count);
        Assert.Equal(8, fitted.Count(each => each.Element is Beam && each.Text.StartsWith("End plate", StringComparison.Ordinal)));
        Assert.Equal(4, fitted.Count(each => each.Element is Column && each.Field == SteelJoints.BaseField && each.Text.StartsWith("Base plate", StringComparison.Ordinal)));
        Assert.All(fitted, each => Assert.NotNull(SteelJoint.Parse(each.Text)));
        Assert.All(fitted, each => Assert.Equal(us, SteelJoint.Parse(each.Text)!.Us));

        // Put on: the joints read as given, wanting nothing, and still enough; asked again, nothing more to fit.
        SteelJoints.Apply(fitted);
        Assert.All(beams, beam => Assert.NotEmpty(beam.StartJoint));
        var second = SecondOrderAnalysis.Run(document, analysis);
        var joints = JointDesign.Of(document, second).Where(joint => joint.Kind is "Steel end plate" or "Base plate" or "Holding-down bolts").ToList();
        Assert.NotEmpty(joints);
        Assert.All(joints, joint => Assert.True(joint.Given, joint.Name));
        Assert.All(joints, joint => Assert.Equal(string.Empty, joint.Wants));
        Assert.All(joints, joint => Assert.True(joint.Enough, $"{joint.Name}: {joint.Worst?.Name} {joint.Ratio:0.00}"));
        Assert.Empty(SteelJoints.Fit(document, analysis, second));

        // Taken off again, as the step's undo does; and a structure nothing holds up is given none.
        SteelJoints.Apply(fitted.Select(each => each with { Text = string.Empty }));
        Assert.All(columns, column => Assert.Equal(string.Empty, column.BasePlate));
        foreach (var pad in document.Elements.Where(Footings.IsFoundation).ToList()) document.Remove(pad);
        var bare = AnalyticalModel.Of(document);
        Assert.Empty(SteelJoints.Fit(document, StructuralAnalysis.Run(document, bare, StructuralLoading.Of(document, bare))));
    }

    [Fact]
    public void AJointIsLaidWhereItIsAndKeptAndCopiedWithItsMember()
    {
        var (document, columns, beams) = Frame(false);
        var beam = beams[0];
        var column = columns[0];
        beam.StartJoint = "End plate 150 x 250 x 10 S275, 6 M20 8.8 in 3 rows at 70, 90 gauge, 6 fillets";
        column.BasePlate = "Base plate 360 x 400 x 15 S275, 4 M20 4.6 in 2 rows at 90, 100 gauge, 6 fillets";
        var beamType = Beams.TypeOf(document, beam);
        var columnType = document.FindType<ColumnType>(column.TypeId)!;

        // The beam runs along x into the column's web at x = tw/2: the plate's 10 inside that face, square to the beam, its top under the beam's top flange.
        var (face, _) = Beams.Ends(document, beam);
        Assert.Equal(columnType.WebThickness / 2, face.X, 6);
        Assert.Same(column, Beams.HeldBy(document, beam, true));
        var laid = SteelJoints.Laid(document, beam).Single();
        Assert.Equal(SteelJoints.StartField, laid.Field);
        Assert.Equal(face.X + 5, laid.Plate.Centre.X, 6);
        Assert.Equal(1, Math.Abs(laid.Plate.Through.X), 6);
        var top = Beams.Top(document, beam, 0) - beamType.FlangeThickness;
        Assert.Equal(top - 125, laid.Plate.Centre.Z, 6);

        // Six bolts, the first row 40 under the plate's top, each from inside the beam out through the column's web.
        Assert.Equal(6, laid.Bolts.Count);
        Assert.Equal(top - 40, laid.Bolts.Max(bolt => bolt.From.Z), 6);
        Assert.All(laid.Bolts, bolt => Assert.True(bolt.From.X > face.X && bolt.To.X < face.X - columnType.WebThickness));

        // The base plate under the column's foot, the column standing on it; its four bolts cast 300 into the pad, through the plate and past their nuts.
        var bottom = column.GetBaseElevation(document);
        var plate = SteelJoints.Laid(document, column).Single();
        Assert.Equal(bottom + 7.5, plate.Plate.Centre.Z, 6);
        Assert.Equal(4, plate.Bolts.Count);
        Assert.All(plate.Bolts, bolt => Assert.Equal(bottom - 300, bolt.From.Z, 6));
        Assert.All(plate.Bolts, bolt => Assert.Equal(bottom + 15 + 30, bolt.To.Z, 6));
        Assert.All(plate.Bolts, bolt => Assert.True(bolt.Anchor));

        // In 3D as the member's own, but no solid to clash with the column it bolts to.
        var meshes = SteelJoints.Meshes(document, beam);
        Assert.Single(meshes);
        Assert.Equal(MeshKind.Joint, meshes[0].Kind);
        Assert.Equal(beam.Id, meshes[0].ElementId);
        var test = new ClashTest { Tolerance = 1 };
        test.SelectionA.Add(BuiltInCategory.StructuralFraming);
        test.SelectionB.Add(BuiltInCategory.StructuralColumns);
        var withJoints = ClashDetective.Run(document, test, DateTime.Now).Count;
        var (start, foot) = (beam.StartJoint, column.BasePlate);
        (beam.StartJoint, column.BasePlate) = (string.Empty, string.Empty);
        Assert.Equal(ClashDetective.Run(document, test, DateTime.Now).Count, withJoints);
        (beam.StartJoint, column.BasePlate) = (start, foot);

        // Saved and opened, and copied, with its joints.
        var path = Path.Combine(Path.GetTempPath(), $"joints-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path);
            Assert.Equal(beam.StartJoint, opened.All<Beam>().Single(each => each.Id == beam.Id).StartJoint);
            Assert.Equal(column.BasePlate, opened.All<Column>().Single(each => each.Id == column.Id).BasePlate);
        }
        finally
        {
            File.Delete(path);
        }

        var copy = (Beam)ElementCopy.Clone(beam)!;
        Assert.Equal(beam.StartJoint, copy.StartJoint);
    }

    [Fact]
    public void JointsGoToTheIfcAsAssembliesOfPlatesAndBolts()
    {
        var (document, _, _) = Frame(false);
        var model = AnalyticalModel.Of(document);
        SteelJoints.Apply(SteelJoints.Fit(document, StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model))));
        var bolts = SteelJoints.All(document).Sum(laid => laid.Bolts.Count);
        var path = Path.Combine(Path.GetTempPath(), $"joints-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, path);
            var lines = File.ReadAllLines(path);
            int Count(string entity) => lines.Count(line => line.Contains($"={entity}(", StringComparison.Ordinal));

            // Twelve joints, each an assembly of its plate and bolts; each realising its connection - eight beams to columns, four columns to pads.
            Assert.Equal(12, Count("IFCELEMENTASSEMBLY"));
            Assert.Equal(12, Count("IFCPLATE"));
            Assert.Equal(bolts, Count("IFCMECHANICALFASTENER"));
            Assert.Equal(16, lines.Count(line => line.Contains("=IFCMECHANICALFASTENER(", StringComparison.Ordinal) && line.Contains(".ANCHORBOLT.", StringComparison.Ordinal)));
            Assert.Equal(12, Count("IFCRELCONNECTSWITHREALIZINGELEMENTS"));
            Assert.Equal(12, lines.Count(line => line.Contains("'Qto_PlateBaseQuantities'", StringComparison.Ordinal)));
            Assert.Contains(lines, line => line.Contains("=IFCMATERIAL('S275'", StringComparison.Ordinal));
            Assert.Contains(lines, line => line.Contains("=IFCMATERIAL('Grade 8.8'", StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
