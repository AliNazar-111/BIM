using System.IO;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>Cable trays, ladders, baskets and trunking as elements (round 186): sized, weighed, drawn, carrying circuits kept apart as asked, saved, and in the IFC.</summary>
public class CableTraysTests
{
    [Fact]
    public void TheLibrarysTraysComeInTheirSizesClassifiedAndWeighedByTheirSheet()
    {
        var document = BimDocument.CreateDefault();
        var types = document.TypesOf<CableTrayType>().ToList();
        Assert.Equal(8, types.Count);
        CableTrayType Named(string name) => types.Single(type => type.Name == name);

        // Uniclass 2015: trays, ladders, baskets, trunking and insulating trays each their own product.
        Assert.Equal("Pr_65_70_11_17", Named("Cable Tray - Perforated, Galvanised").ClassificationCode);
        Assert.Equal("Pr_65_70_11_14", Named("Cable Ladder - Galvanised").ClassificationCode);
        Assert.Equal("Pr_65_70_11_12", Named("Cable Basket - Zinc Plated").ClassificationCode);
        Assert.Equal("Pr_65_70_11_18", Named("Cable Trunking - Galvanised").ClassificationCode);
        Assert.Equal("Pr_65_70_11_41", Named("Cable Tray - PVC").ClassificationCode);

        // The sizes as makers list them, in mm or in inches.
        var tray = Named("Cable Tray - Perforated, Galvanised");
        Assert.Equal("300 x 50", CableTraySizes.Nearest(tray, 290, 50).Name);
        Assert.Equal("12 x 4\"", CableTraySizes.Nearest(Named("Cable Tray - Ventilated Trough, Galvanized (in)"), 300, 100).Name);
        Assert.Contains(CableTraySizes.Of(Named("Cable Trunking - Galvanised")), size => size.Name == "100 x 100");

        // A metre of each by its sheet: a 300 x 50 tray of 1.25 steel its bottom and two sides; a 300 x 100 ladder of 1.5 its two rails with 25 flanges and a rung
        // of 60 every 300; 100 x 100 trunking of 1.0 its four sides.
        Assert.Equal((0.3 + 2 * 0.05) * 0.00125 * 7850, tray.MassPerMetre(new CarrierSize("300 x 50", 300, 50)), 9);
        Assert.Equal((2 * (0.1 + 0.05) * 0.0015 + 1 / 0.3 * 0.3 * 0.06 * 0.0015) * 7850, Named("Cable Ladder - Galvanised").MassPerMetre(new CarrierSize("300 x 100", 300, 100)), 9);
        Assert.Equal(4 * 0.1 * 0.001 * 7850, Named("Cable Trunking - Galvanised").MassPerMetre(new CarrierSize("100 x 100", 100, 100)), 9);
    }

    private static (BimDocument Document, CableTray Tray, MepSystem Power, MepSystem Alarm) Carrying(bool us = false, bool panel = true)
    {
        var document = BimDocument.CreateDefault();
        if (us) document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var level = document.Levels[0];
        var tray = new CableTray
        {
            TypeId = document.TypesOf<CableTrayType>().First().Id, LevelId = level.Id, Start = new Point2D(0, 0), End = new Point2D(6000, 0), Width = 300, Height = 50
        };
        document.Add(tray);
        var power = new MepSystem { Kind = SystemKind.Power, Name = "R1" };
        document.Add(power);
        var alarm = new MepSystem { Kind = SystemKind.FireAlarm, Name = "FA1" };
        if (panel)
        {
            var panelType = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.FireAlarmPanel);
            var unit = new Component { TypeId = panelType.Id, TypeKind = panelType.Kind, LevelId = level.Id, Location = new Point2D(500, 500) };
            document.Add(unit);
            alarm.SourceId = unit.Id;
        }

        document.Add(alarm);
        return (document, tray, power, alarm);
    }

    [Fact]
    public void ATrayIsBuiltWhereItRunsItsUndersideAtItsOffset()
    {
        var (document, tray, _, _) = Carrying();
        Assert.Equal(6000, tray.Length, 9);
        var mesh = CableTrayModel.Mesh(document, tray)!;
        Assert.Equal(MeshKind.CableTray, mesh.Kind);
        var (min, max) = mesh.Bounds()!.Value;
        var level = document.Levels[0].Elevation;
        Assert.Equal(level + 2700, min.Z, 6);
        Assert.Equal(level + 2750, max.Z, 6);
        Assert.Equal(-150, min.Y, 6);
        Assert.Equal(150, max.Y, 6);
        Assert.Equal(6000, max.X - min.X, 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFireAlarmsCablesAreKeptFromPowerCircuitsByADivider(bool us)
    {
        var (document, tray, _, _) = Carrying(us);

        // Named in Properties, as the circuits carried; a name that is no circuit is refused.
        Assert.True(CableTrays.SetCircuits(document, tray, "R1; fa1"));
        Assert.Equal("R1; FA1", CableTrays.CircuitNames(document, tray));
        Assert.False(CableTrays.SetCircuits(document, tray, "R1; Nothing"));
        Assert.Equal(2, tray.Circuits.Count);

        // A fire alarm run from its panel with a power circuit and nothing between them; a divider puts it right.
        var problem = Assert.Single(CableTrays.Problems(document, tray));
        Assert.Contains(us ? "NEC 760.136(A)" : "BS 5839-1", problem);
        if (!us) Assert.Contains("528.1", problem);
        Assert.Contains(CableTrays.Problems(document), each => each.Element == tray);
        tray.Divided = true;
        Assert.Empty(CableTrays.Problems(document, tray));
        Assert.Contains("divided", CableTrays.Describe(document, tray));
    }

    [Fact]
    public void AHomesAlarmsOnItsLightingAreNotAskedToBeKeptApart()
    {
        var (document, tray, _, _) = Carrying(panel: false);
        CableTrays.SetCircuits(document, tray, "R1, FA1");
        Assert.Empty(CableTrays.Problems(document, tray));
    }

    [Fact]
    public void ATrayIsSavedCopiedAndWrittenToTheIfcWithItsCircuits()
    {
        var (document, tray, power, _) = Carrying();
        CableTrays.SetCircuits(document, tray, "R1");
        tray.Divided = true;
        tray.Mark = "CT-01";

        var path = Path.Combine(Path.GetTempPath(), $"trays-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path);
            var again = opened.All<CableTray>().Single();
            Assert.Equal((tray.Start, tray.End, tray.Width, tray.Height, true, "CT-01"), (again.Start, again.End, again.Width, again.Height, again.Divided, again.Mark));
            Assert.Equal(new[] { power.Id }, again.Circuits);
            Assert.Equal(8, opened.TypesOf<CableTrayType>().Count());
        }
        finally
        {
            File.Delete(path);
        }

        // A copy made alone carries the same circuits until they are copied with it.
        var copy = (CableTray)ElementCopy.Clone(tray)!;
        Assert.Equal(tray.Circuits, copy.Circuits);
        Assert.True(copy.Divided);

        var ifc = Path.Combine(Path.GetTempPath(), $"trays-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Save(document, ifc);
            var lines = File.ReadAllLines(ifc);
            var segment = lines.Single(line => line.Contains("=IFCCABLECARRIERSEGMENT(", StringComparison.Ordinal));
            Assert.Contains(".CABLETRAYSEGMENT.", segment);
            Assert.Contains("'CT-01'", segment);
            Assert.Contains(lines, line => line.Contains("'Qto_CableCarrierSegmentBaseQuantities'", StringComparison.Ordinal));
            Assert.Contains(lines, line => line.Contains("'Pset_CableCarrierSegmentTypeCommon'", StringComparison.Ordinal));

            // In the circuit's group: the relation assigning to R1's circuit lists the tray.
            var id = segment[..segment.IndexOf('=')];
            var circuit = lines.Single(line => line.Contains("=IFCDISTRIBUTIONCIRCUIT(", StringComparison.Ordinal) && line.Contains("'R1'", StringComparison.Ordinal));
            var circuitId = circuit[..circuit.IndexOf('=')];
            Assert.Contains(lines, line => line.Contains("=IFCRELASSIGNSTOGROUP(", StringComparison.Ordinal) && line.Contains(id, StringComparison.Ordinal) && line.Contains(circuitId, StringComparison.Ordinal));
        }
        finally
        {
            File.Delete(ifc);
        }
    }
}
