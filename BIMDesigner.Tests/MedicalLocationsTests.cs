using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// A healthcare building's final circuits in its medical locations by Health Technical Memorandum 06-01 (2017) chapter 15, round 214: a
/// room's group from its name; a 30 mA RCD on every Group 2 circuit but the Medical IT system's and on Group 1 circuits up to 63 A (15.7),
/// never type AC (15.8); a Group 1 room's sockets on two circuits, one essential (15.9, 15.48); a Group 2 room's critical sockets on two
/// Medical IT circuits (15.22, 15.25) with TN sockets beside them (15.26), unswitched blue sockets on Medical IT (15.27), no indicator
/// lamps (15.29); and a circuit's supply and RCD type kept in the file, copied and undone.
/// </summary>
[Collection("Wpf")]
public class MedicalLocationsTests
{
    private const string Htm = "Health Technical Memorandum 06-01";

    /// <summary>A hospital storey's run of rooms 4 m wide and 5 m deep in the 330 brick, cut by 125 partitions, a room named in each.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var level = document.Levels[0].Id;
        var (length, depth) = (4000.0 * names.Length, 5000.0);
        var outside = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, depth), new Point2D(0, depth) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = level, UnconnectedHeight = 3000 });
        for (var i = 1; i < names.Length; i++) document.Add(new Wall { Start = new Point2D(4000 * i, 0), End = new Point2D(4000 * i, depth), TypeId = inside.Id, LevelId = level, UnconnectedHeight = 3000 });
        var rooms = names.Select((name, i) => new Room { LevelId = level, Location = new Point2D(4000 * i + 2000, depth / 2), Name = name, Number = $"{i + 1}" }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = Type(document, type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static MepSystem Circuit(BimDocument document, Component board, params Component[] fittings)
    {
        var (system, refusal) = MepSystems.Make(document, SystemKind.Power, fittings.Prepend(board).ToList());
        Assert.True(system is not null, refusal);
        document.Add(system!);
        return system!;
    }

    private static List<string> Said(BimDocument document, Room room)
    {
        using var kept = ModelCache.Begin(document);
        return MedicalLocations.Problems(document).Where(problem => problem.Room == room).Select(problem => problem.Said).ToList();
    }

    [Fact]
    public void RoomsAreGroupedByTheirNamesAndSocketsReadAsNamed()
    {
        int? Group(string name) => MedicalLocations.GroupOf(new Room { Name = name });
        Assert.All(new[] { "Operating Theatre 1", "Anaesthetic Room", "Critical Care Bay", "Cath Lab", "Resus", "Interventional Angiography" }, name => Assert.Equal(2, Group(name)));
        Assert.All(new[] { "Ward Bay A", "Single Bedroom", "Treatment Room", "Endoscopy Room", "Dialysis Bay", "MRI Scanner", "CT Room", "Physiotherapy Gym", "Delivery Room" },
            name => Assert.Equal(1, Group(name)));
        Assert.Equal(0, Group("Consulting Room 3"));
        Assert.All(new[] { "Theatre Store", "Lecture Theatre", "Dirty Utility", "Ward Office", "Staff Room", "Waiting Area" }, name => Assert.Null(Group(name)));
        Assert.True(MedicalLocations.ImagingOnly(new Room { Name = "MRI Scanner" }));
        Assert.False(MedicalLocations.ImagingOnly(new Room { Name = "Operating Theatre 1" }));

        var (document, _) = Box("Store");
        var medical = Type(document, "Socket - Double, Unswitched, Medical IT");
        Assert.Equal((ComponentForm.Socket, "Pr_65_72_97_84"), (medical.Form, medical.ClassificationCode));
        Assert.True(MedicalLocations.MedicalSocket(medical));
        Assert.False(MedicalLocations.MedicalSocket(Type(document, "Socket - Double")));
        Assert.True(MedicalLocations.Indicator(Type(document, "Socket - Double").Duplicate("Socket - Double, Switched with Neon")));
        Assert.True(MedicalLocations.Indicator(Type(document, "Socket - Double").Duplicate("Socket - Double, LED Indicator")));
        Assert.False(MedicalLocations.Indicator(Type(document, "Socket - Double").Duplicate("Socket - Double, Labelled")));
        Assert.Equal(new[] { "Normal", "Essential (secondary supply)", "UPS (no break)", "Medical IT" }, Enum.GetValues<CircuitSupply>().Select(supply => supply.Title()));
        // Not a healthcare building: nothing.
        document.ProjectInformation.BuildingType = "Office";
        Assert.Empty(MedicalLocations.Problems(document));
    }

    [Fact]
    public void AGroup1LocationsCircuitsHaveRcdsAndItsSocketsComeFromTwoCircuitsOneEssential()
    {
        var (document, rooms) = Box("Ward Bay A", "Electrical Store");
        var board = Put(document, "Consumer Unit - 12 Way", 6000, 4600);
        var sockets = Circuit(document, board, Put(document, "Socket - Double", 1000, 300), Put(document, "Socket - Double", 3000, 300));
        var lights = Circuit(document, board, Put(document, "Ceiling Light - Flush", 2000, 2500));
        lights.Rcd = false;
        Assert.Equal(CircuitUse.Lighting, lights.Use);
        Assert.Equal(new[]
        {
            $"its circuit {lights.Name} has no 30 mA RCD - {Htm} (15.7) asks a Group 1 medical location's final circuits up to 63 A an RCD of 30 mA at most",
            $"its sockets are all on one circuit, {sockets.Name} - {Htm} (15.9, 15.48) asks a Group 1 medical location's sockets from two different circuits, interleaved, one of them supported by the secondary power supply"
        }, Said(document, rooms[0]));

        // A second socket circuit, on the normal supply too; then on the essential supply, and the lights given their RCD.
        var second = Circuit(document, board, Put(document, "Socket - Double", 2000, 4600));
        Assert.Contains($"none of its socket circuits, {sockets.Name}, {second.Name}, is on the essential supply - {Htm} (15.9) asks one of a Group 1 medical location's two socket circuits supported by the secondary power supply",
            Said(document, rooms[0]));
        second.Supply = CircuitSupply.Essential;
        lights.Rcd = true;
        Assert.Empty(Said(document, rooms[0]));
        // The store is no medical location.
        Assert.Empty(Said(document, rooms[1]));
    }

    [Fact]
    public void AGroup2LocationsCriticalSocketsAreOnTwoMedicalItCircuitsBesideTnOnes()
    {
        var (document, rooms) = Box("Operating Theatre 1", "Cath Lab", "Electrical Store");
        var board = Put(document, "Consumer Unit - 12 Way", 10000, 4600);
        var tn = Circuit(document, board, Put(document, "Socket - Double", 1000, 300));
        tn.RcdType = RcdType.AC;
        Assert.Equal(new[]
        {
            $"its circuit {tn.Name}'s RCD is type AC - {Htm} (15.8) asks a Group 2 medical location's RCDs type A, or type B where smooth DC fault currents may arise - type AC is not permitted",
            $"none of its sockets is on a Medical IT system - {Htm} (15.25, 4.22) asks a Group 2 medical location's sockets for medical equipment critical to a patient's safety on a Medical IT system, isolated from earth and watched by an insulation monitor"
        }, Said(document, rooms[0]));

        // One Medical IT circuit, with no RCD - none asked of it, by HTM 06-01 or BS 7671 - its socket an ordinary switched one.
        var it = Circuit(document, board, Put(document, "Socket - Double", 2000, 300));
        (it.Supply, it.Rcd, tn.RcdType) = (CircuitSupply.MedicalIt, false, RcdType.A);
        Assert.DoesNotContain(Circuits.Problems(document, it), problem => problem.Text.Contains("411.3.3"));
        Assert.Equal(new[]
        {
            $"its Medical IT sockets are all on one circuit, {it.Name} - {Htm} (15.22) asks two Medical IT final circuits, interleaved - two circuits from one transformer at the least - subject to the Electrical Safety Group's risk assessment",
            $"its socket, Socket - Double, is on the Medical IT circuit {it.Name} - {Htm} (15.27) asks a Medical IT system's sockets unswitched, coloured blue and marked \"Medical Equipment Only\""
        }, Said(document, rooms[0]));

        // Two Medical IT circuits of blue unswitched sockets, beside the TN one: nothing.
        var blue = Type(document, "Socket - Double, Unswitched, Medical IT");
        document.Find<Component>(it.Members[0])!.TypeId = blue.Id;
        var other = Circuit(document, board, Put(document, "Socket - Double, Unswitched, Medical IT", 3000, 300));
        (other.Supply, other.Rcd) = (CircuitSupply.MedicalIt, false);
        Assert.Empty(Said(document, rooms[0]));

        // A cath lab with only Medical IT sockets, one with a neon: TN sockets asked as well, and no lamp.
        var neon = Type(document, "Socket - Double").Duplicate("Socket - Double, Unswitched, Medical IT, Neon");
        document.AddType(neon);
        var (a, b) = (Circuit(document, board, Put(document, "Socket - Double, Unswitched, Medical IT", 5000, 300)), Circuit(document, board, Put(document, neon.Name, 7000, 300)));
        (a.Supply, b.Supply) = (CircuitSupply.MedicalIt, CircuitSupply.MedicalIt);
        Assert.Equal(new[]
        {
            $"its sockets are all on its Medical IT system - {Htm} (15.26, 15.44, 15.45) asks a Group 2 medical location TN sockets as well, with an RCD, for equipment a Medical IT system cannot take - a mobile X-ray unit among them",
            $"its socket, Socket - Double, Unswitched, Medical IT, Neon, has an indicator lamp - {Htm} (15.29) asks no lamp, neon or LED indicators on sockets in medical locations"
        }, Said(document, rooms[1]));
    }

    [Fact]
    public void ACircuitsSupplyAndRcdTypeAreKeptCopiedAndUndone()
    {
        var (document, _) = Box("Treatment Room", "Electrical Store");
        var board = Put(document, "Consumer Unit - 12 Way", 6000, 4600);
        var circuit = Circuit(document, board, Put(document, "Socket - Double", 1000, 300));
        Assert.Equal((CircuitSupply.Normal, RcdType.A), (circuit.Supply, circuit.RcdType));
        var before = circuit.Capture();
        (circuit.Supply, circuit.RcdType) = (CircuitSupply.Ups, RcdType.B);

        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document)).Find<MepSystem>(circuit.Id)!;
        Assert.Equal((CircuitSupply.Ups, RcdType.B), (loaded.Supply, loaded.RcdType));
        var supply = circuit.GetInstanceParameters(document).First(parameter => parameter.Definition == MepSystemParameters.Supply);
        Assert.Equal("UPS (no break)", supply.Value);
        Assert.True(supply.TrySet("Medical IT"));
        Assert.Equal(CircuitSupply.MedicalIt, circuit.Supply);
        Assert.Equal("Type B", circuit.GetInstanceParameters(document).First(parameter => parameter.Definition == MepSystemParameters.RcdType).Value);

        var copy = Assert.IsType<MepSystem>(ElementCopy.Clone(circuit));
        Assert.Equal((CircuitSupply.MedicalIt, RcdType.B), (copy.Supply, copy.RcdType));
        circuit.Restore(before);
        Assert.Equal((CircuitSupply.Normal, RcdType.A), (circuit.Supply, circuit.RcdType));
    }
}
