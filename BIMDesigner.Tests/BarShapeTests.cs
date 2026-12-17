using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Round 241: bars bent to BS 8666's shapes - beams' bars bent into Us, slabs' top bars down at their edges, pads' bars up - scheduled by their codes.</summary>
public class BarShapeTests
{
    [Fact]
    public void EachShapeCodeWorksOutItsLengthByBs8666sFormula()
    {
        // The least radii and end projections of Table 2: H12 bent round 24, a leg of 125 at the least; H20 round 70 (3.5d); an H10 link's hook 130.
        Assert.Equal((24.0, 125.0), (BarShapes.Radius(12), BarShapes.EndProjection(12)));
        Assert.Equal((70.0, 190.0, 87.0), (BarShapes.Radius(20), BarShapes.EndProjection(20), BarShapes.Radius(25)));
        Assert.Equal(130, BarShapes.LinkHook(10));

        // 11, an L of H12, 500 by 300: A + B - 0.5r - d = 800 - 12 - 12 = 776.
        Assert.Equal(776, BarShapes.Length("11", 12, new BarDims(500, 300)), 6);
        // 21, a U of H16, 400 + 2000 + 400: A + B + C - r - 2d = 2800 - 32 - 32 = 2736.
        Assert.Equal(2736, BarShapes.Length("21", 16, new BarDims(400, 2000, 400)), 6);
        // 13, an H20 bent back on itself round B = 300: A + 0.57B + C - 1.6d = 2000 + 171 - 32 = 2139.
        Assert.Equal(2139, BarShapes.Length("13", 20, new BarDims(1000, 300, 1000)), 6);
        // 51, an H8 link 440 by 240 with hooks of 115: 2(A + B + C) - 2.5r - 5d = 1590 - 40 - 40 = 1510, scheduled up to the next 25, 1525.
        Assert.Equal(1510, BarShapes.Length("51", 8, new BarDims(440, 240, 115)), 6);
        Assert.Equal(1525, Reinforcement.Scheduled(1510));
        // 77, a helix of H10, ten turns 500 across: at a pitch of 100, no more than A / 5, its turns alone, Cπ(A - d) = 10π x 490 = 15393.8;
        // at 150, more than A / 5, C√((π(A - d))² + B²) = 10 √(1539.38² + 150²) = 15466.7.
        Assert.Equal(15393.8, BarShapes.Length("77", 10, new BarDims(500, 100, 10)), 1);
        Assert.Equal(15466.7, BarShapes.Length("77", 10, new BarDims(500, 150, 10)), 1);

        // A schedule's dimensions to the nearest 5.
        Assert.Equal((445.0, 435.0, 425.0), (BarShapes.Dimension(442.5), BarShapes.Dimension(437.4), BarShapes.Dimension(424)));

        // A US bar: a #5, 15.9 mm, bent round 3db (ACI 318-19 Table 25.3.1's 6db inside diameter), a hook's 12db beyond: a leg of 16db = 254.
        // A #4 tie's 135° hook 6db, 3 in at the least: 2db + db + 76.2 = 114.3; a tie bent round 2db, so a 51's length less 2.5 x 2db + 5db = 10db.
        Assert.Equal((47.7, 254.4), (Math.Round(BarShapes.Radius(15.9, us: true), 1), Math.Round(BarShapes.EndProjection(15.9, us: true), 1)));
        Assert.Equal(114.3, BarShapes.LinkHook(12.7, us: true), 6);
        Assert.Equal(2 * (300 + 200 + 115) - 127, BarShapes.Length("51", 12.7, new BarDims(300, 200, 115), us: true), 6);
        Assert.Equal(("U, hooked both ends", "Closed tie"), (BarShapes.UsSaid("21"), BarShapes.UsSaid("51")));
    }

    [Fact]
    public void ABeamsTopBarsBentDownAndItsBottomBarsBentUpAreUs()
    {
        var (document, beam, _) = Frame();
        (beam.TopBars, beam.BottomBars, beam.Links) = ("2 H12", "3 H20", "H8 @ 200");
        var said = beam.GetInstanceParameters(document).ToList();
        Assert.Equal("Straight", said.Single(parameter => parameter.Name == "Top Bar Ends").Value);
        Assert.True(said.Single(parameter => parameter.Name == "Top Bar Ends").TrySet("Bent Down"));
        Assert.True(said.Single(parameter => parameter.Name == "Bottom Bar Ends").TrySet("Bent Up"));
        Assert.Equal((BarEnds.Bent, BarEnds.Bent), (beam.TopBarEnds, beam.BottomBarEnds));

        // The beam, 300 by 500 and 6 m, 30 cover and H8 links: inside the links 38 from each face. The top bars bent down to 38 off its bottom,
        // each leg 500 - 38 - 38 = 424 out to out, its run 6000 - 2 x 38 = 5924: shape 21 of 425 + 5925 + 425 - r - 2d = 6775 - 24 - 24 = 6727, 6750.
        var top = Beams.Top(document, beam, 0);
        var bars = Reinforcement.Bars(document, beam);
        var topBars = bars.Where(bar => !bar.Link && bar.Size == "H12").ToList();
        Assert.Equal(2, topBars.Count);
        Assert.All(topBars, bar => Assert.Equal(("21", new BarDims(424, 5924, 424)), (bar.Shape, bar.Dims)));
        // Its legs' outer faces on the links: their centres 44 in from the beam's ends, their feet 38 up from its bottom.
        Assert.Equal((44.0, top - 500 + 38), (Math.Round(topBars[0].Points[0].X, 6), Math.Round(topBars[0].Points[0].Z, 6)));

        // The bottom bars up to under the top bars, 38 + 12 down from the top, and inside their legs, 38 + 12 in: each leg
        // 500 - 50 - 38 = 412, its run 6000 - 2 x 50 = 5900 - to the 5, 410 + 5900 + 410 - 70 - 40 = 6610, 6625.
        Assert.All(bars.Where(bar => !bar.Link && bar.Size == "H20"), bar => Assert.Equal(("21", new BarDims(412, 5900, 412)), (bar.Shape, bar.Dims)));

        // Cut along the beam 2 mm off its middle bottom bar: that bar's U, from its underside 38 up to its legs' tops 50 under the beam's top -
        // 412 tall - and from one leg's outer face to the other's, 50 in from each end: 5900 long.
        var marker = new SectionMarker { LevelId = beam.LevelId, Start = new Point2D(-500, 2), End = new Point2D(6500, 2) };
        document.Add(marker);
        var cutU = Assert.Single(SectionProjection.Build(document, marker).Pieces, piece => piece.Description == "Reinforcement" && piece.ElementId == beam.Id && piece.Bounds.Height > 100);
        Assert.InRange(cutU.Bounds.Height, 410, 412.01);
        Assert.InRange(cutU.Bounds.Width, 5895, 5900.01);
        document.Remove(marker);

        // As scheduled, the links still the 51s of round 181 - 30 of them, 440 by 240 with their hooks of 115, 1525 long.
        var lines = Reinforcement.LinesOf(document, beam, () => "01");
        Assert.Equal(("21", 2, 425.0, 5925.0, 425.0, 6750.0), lines.Single(line => line.Size == "H12") is var u ? (u.Shape, u.Each, u.A, u.B, u.C, u.Length) : default);
        Assert.Equal(("21", 3, 410.0, 5900.0, 410.0, 6625.0), lines.Single(line => line.Size == "H20") is var v ? (v.Shape, v.Each, v.A, v.B, v.C, v.Length) : default);
        Assert.Equal(("51", 30, 1525.0), lines.Single(line => line.Size == "H8") is var link ? (link.Shape, link.Each, link.Length) : default);
        Assert.Equal("2 H12 shape 21; 3 H20 shape 21; 30 H8 shape 51", said.Single(parameter => parameter.Name == "Bar Shapes").Value);

        // Billed as bent bars, 11.34.1.2, by size, to two places of a tonne: the H12 Us 2 x 6.75 x 0.888 = 12.0 kg, 0.01 t; the H20s 3 x 6.625 x 2.466
        // = 49.0 kg, 0.05 t.
        var bent = BillOfQuantities.Of(document).Sections.SelectMany(section => section.Items).Where(item => item.Rule == "11.34.1.2").ToList();
        Assert.Equal(new[] { ("High yield steel bars; H12 nominal size; bent", 0.01), ("High yield steel bars; H20 nominal size; bent", 0.05) },
            bent.Select(item => (item.Description, item.Quantity)).OrderBy(item => item.Description).ToArray());

        // In the IFC each U an IfcReinforcingBarType saying its code and its dimensions, the beam's links theirs.
        using var model = IfcExport.Build(document);
        var types = model.Instances.OfType<IIfcReinforcingBarType>().ToList();
        var h12 = types.Single(type => type.Name == "H12 shape 21");
        Assert.Equal(("21", 6750.0), ((string)h12.BendingShapeCode!.Value, (double)h12.BarLength!.Value));
        Assert.Equal(new[] { 425.0, 5925, 425 }, h12.BendingParameters.Select(value => (double)(Xbim.Ifc4.MeasureResource.IfcLengthMeasure)value).ToArray());
        Assert.Equal(2, h12.Types.SelectMany(relation => relation.RelatedObjects).Count());
        var h8 = types.Single(type => type.Name == "H8 shape 51");
        Assert.Equal(IfcReinforcingBarTypeEnum.LIGATURE, h8.PredefinedType);
        Assert.Equal(30, h8.Types.SelectMany(relation => relation.RelatedObjects).Count());

        // Kept in the project file, and in a copy.
        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document)).All<Beam>().Single(each => each.Id == beam.Id);
        Assert.Equal((BarEnds.Bent, BarEnds.Bent), (kept.TopBarEnds, kept.BottomBarEnds));
        var copy = (Beam)ElementCopy.Clone(beam)!;
        Assert.Equal((BarEnds.Bent, BarEnds.Bent), (copy.TopBarEnds, copy.BottomBarEnds));
    }

    [Fact]
    public void ASlabsTopBarsAreBentDownAtItsEdgesButNotAtItsOpenings()
    {
        var (document, _, slab) = Frame();
        (slab.TopBars, slab.BottomBars, slab.TopBarEnds) = ("H12 @ 200", "H12 @ 200", BarEnds.Bent);

        // The slab, 6 by 4 m and 250: its top bars 30 + 12 + 6 under its top, bent down to the bottom bars' top, 30 + 24 over its bottom: a leg of
        // 250 - 42 - 54 = 154 the bars along it, 154 + 12 = 166 those across it laid on them. Their runs from cover to cover: 5940 and 3940.
        // Along it 20 Us, 155 + 5940 + 155 - 24 - 24 = 6202, 6225; across it 30, 165 + 3940 + 165 - 48 = 4222, 4225.
        var lines = Reinforcement.LinesOf(document, slab, () => "01").Where(line => line.Shape != "00").ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(("21", 20, 155.0, 5940.0, 6225.0), (lines[0].Shape, lines[0].Each, lines[0].A, lines[0].B, lines[0].Length));
        Assert.Equal(("21", 30, 165.0, 3940.0, 4225.0), (lines[1].Shape, lines[1].Each, lines[1].A, lines[1].B, lines[1].Length));

        // A 1 m opening at (2000, 1000): the five bars each way it cuts bent down at the slab's edge only - Ls, shape 11, their runs from the
        // cover at the edge to 30 short of the opening. Along: 1940 + 155 - 12 - 12 = 2071, 2075, and 2940 + 155 - 24 = 3071, 3075; across:
        // 940 + 165 - 24 = 1081, 1100, and 1940 + 165 - 24 = 2081, 2100.
        slab.SetHoles(new[] { new[] { new Point2D(2000, 1000), new Point2D(3000, 1000), new Point2D(3000, 2000), new Point2D(2000, 2000) } });
        lines = Reinforcement.LinesOf(document, slab, () => "01").Where(line => line.Shape != "00").ToList();
        Assert.Equal(15, lines.Single(line => line is { Shape: "21", B: 5940 }).Each);
        Assert.Equal(25, lines.Single(line => line is { Shape: "21", B: 3940 }).Each);
        Assert.Equal(new[] { (5, 940.0, 165.0, 1100.0), (5, 1940.0, 155.0, 2075.0), (5, 1940.0, 165.0, 2100.0), (5, 2940.0, 155.0, 3075.0) },
            lines.Where(line => line.Shape == "11").Select(line => (line.Each, line.A, line.B, line.Length)).OrderBy(line => line.A).ThenBy(line => line.B).ToArray());

        // A 150 slab: a leg of 150 - 96 = 54, shorter than the 125 an H12 is bent to - left straight, and why said.
        var concrete = document.FindType<FloorType>(slab.TypeId)!.Structure.Layers.First(layer => layer.Function == LayerFunction.Structure).MaterialId;
        var thin = new FloorType("Slab - Concrete 150", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, concrete, 150)));
        document.AddType(thin);
        slab.TypeId = thin.Id;
        Assert.DoesNotContain(Reinforcement.Bars(document, slab), bar => bar.Shape != "00");
        Assert.Contains("Its top bars are left straight at its edges: a 54 mm leg is shorter than the 125 an H12 bar is bent to at least (BS 8666's end projection P).",
            Reinforcement.ShapesSaid(document, slab));

        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document)).All<Floor>().Single(each => each.Id == slab.Id);
        Assert.Equal(BarEnds.Bent, kept.TopBarEnds);
        Assert.Equal(BarEnds.Bent, ((Floor)ElementCopy.Clone(slab)!).TopBarEnds);
    }

    [Fact]
    public void APadsBarsAreBentUpAtTheirEnds()
    {
        var document = BimDocument.CreateDefault();
        var column = new Column { TypeId = document.TypesOf<ColumnType>().First(type => type.Name == "Concrete 300 x 300").Id, LevelId = document.Levels[0].Id, TopLevelId = document.Levels[1].Id, Location = new Point2D(0, 0), Structural = true };
        document.Add(column);
        var type = new FootingType("Pad 1200 x 1200 x 500", FootingKind.Pad) { Width = 1200, Length = 1200, Thickness = 500, MaterialId = document.TypesOf<FootingType>().First().MaterialId };
        document.AddType(type);
        var pad = new PadFooting { ColumnId = column.Id, LevelId = column.LevelId, Location = column.Location, TypeId = type.Id, Depth = 1000, Reinforced = true, Bars = "H12 @ 200" };
        document.Add(pad);
        Assert.True(pad.GetInstanceParameters(document).Single(parameter => parameter.Name == "Bar Ends").TrySet("Bent Up"));

        // Under 75 cover: the bars along at 81 up, their legs up to 75 under its top - 500 - 75 - 75 = 350; those across on them, 338, 340. Each
        // run 1200 - 150 = 1050. Six each way, (1200 - 2 x 81) / 200 = 5.2, 5 + 1. 350 + 1050 + 350 - 48 = 1702, 1725; 340 + 1050 + 340 - 48 = 1682, 1700.
        var lines = Reinforcement.LinesOf(document, pad, () => "01");
        Assert.Equal(new[] { ("21", 6, 350.0, 1050.0, 1725.0), ("21", 6, 340.0, 1050.0, 1700.0) },
            lines.Select(line => (line.Shape, line.Each, line.A, line.B, line.Length)).ToArray());
        Assert.Equal("12 H12 shape 21", Reinforcement.ShapesSaid(document, pad));

        // A pad 250 deep: legs of 100 and 88 - too short; left straight, the bars of round 177 again.
        type.Thickness = 250;
        Assert.All(Reinforcement.LinesOf(document, pad, () => "01"), line => Assert.Equal("00", line.Shape));
        Assert.Contains("Its bars are left straight: a 88 mm leg is shorter than the 125 an H12 bar is bent to at least", Reinforcement.ShapesSaid(document, pad));

        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document)).All<PadFooting>().Single();
        Assert.Equal(BarEnds.Bent, kept.BarEnds);
        Assert.Equal(BarEnds.Bent, ((PadFooting)ElementCopy.Clone(pad)!).BarEnds);
    }

    [Fact]
    public void TheWholeScheduleComesBackFromTheProjectFile()
    {
        var (document, beam, slab) = Frame();
        (beam.TopBars, beam.BottomBars, beam.Links, beam.TopBarEnds, beam.BottomBarEnds) = ("2 H12", "3 H20", "H8 @ 200", BarEnds.Bent, BarEnds.Bent);
        (slab.TopBars, slab.BottomBars, slab.TopBarEnds) = ("H12 @ 200", "H12 @ 200", BarEnds.Bent);
        var pad = document.All<PadFooting>().First();
        (pad.Reinforced, pad.BarEnds) = (true, BarEnds.Bent);

        var before = Reinforcement.Schedule(document);
        var after = Reinforcement.Schedule(ProjectFile.FromJson(ProjectFile.ToJson(document)));
        Assert.Equal(string.Join(Environment.NewLine, before), string.Join(Environment.NewLine, after));
    }

    /// <summary>ConcreteBarsTests' frame: four 300 square columns on pads at the corners of 6 by 4 m, concrete beams round, a 250 slab.</summary>
    private static (BimDocument Document, Beam Beam, Floor Slab) Frame()
    {
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0], document.Levels[1]);
        var columnType = document.TypesOf<ColumnType>().First(type => type.Name == "Concrete 300 x 300");
        var beamType = document.TypesOf<BeamType>().First(type => type.Name == "Concrete 300x500");
        var corners = new[] { new Point2D(0, 0), new Point2D(6000, 0), new Point2D(6000, 4000), new Point2D(0, 4000) };
        foreach (var corner in corners)
        {
            var column = new Column { TypeId = columnType.Id, LevelId = ground.Id, TopLevelId = first.Id, Location = corner, Structural = true };
            document.Add(column);
            document.Add(Footings.Fit(document, column));
        }

        var beams = Enumerable.Range(0, 4).Select(i => new Beam { TypeId = beamType.Id, LevelId = first.Id, Start = corners[i], End = corners[(i + 1) % 4] }).ToList();
        foreach (var each in beams) document.Add(each);
        var concrete = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Structure.Layers.First(layer => layer.Function == LayerFunction.Structure).MaterialId;
        var slabType = new FloorType("Slab - Concrete 250", new CompoundStructure(new MaterialLayer(LayerFunction.Structure, concrete, 250)));
        document.AddType(slabType);
        var slab = new Floor { TypeId = slabType.Id, LevelId = first.Id };
        slab.SetBoundary(corners);
        document.Add(slab);
        return (document, beams[0], slab);
    }
}
