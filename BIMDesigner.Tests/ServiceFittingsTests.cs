using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Infrastructure.Interoperability;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>Pipe and duct fittings (round 187): found where runs meet, shaped to them - the runs stopping where they take them - measured, scheduled and in the IFC.</summary>
public class ServiceFittingsTests
{
    private static Pipe Pipe(BimDocument document, PipeMaterial material, Point3D from, Point3D to, double diameter, SystemKind kind = SystemKind.ColdWater, string? name = null)
    {
        var pipe = new Pipe
        {
            TypeId = document.TypesOf<PipeType>().First(type => type.Material == material && (name is null || type.Name.Contains(name))).Id, LevelId = document.Levels[0].Id,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z, Diameter = diameter, Kind = kind
        };
        document.Add(pipe);
        return pipe;
    }

    private static Duct Duct(BimDocument document, string type, Point3D from, Point3D to, double width, double height)
    {
        var duct = new Duct
        {
            TypeId = document.TypesOf<DuctType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z, Width = width, Height = height
        };
        document.Add(duct);
        return duct;
    }

    private static (double, double) Rounded((double Start, double End) trim) => (Math.Round(trim.Start, 6), Math.Round(trim.End, 6));

    [Fact]
    public void TwoPipesAtARightAngleMeetInABendAndStopWhereItTakesThem()
    {
        var document = BimDocument.CreateDefault();
        var along = Pipe(document, PipeMaterial.Copper, new Point3D(0, 0, 2400), new Point3D(1000, 0, 2400), 22);
        var round = Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 2400), new Point3D(1000, 1000, 2400), 22);

        var bend = Assert.Single(ServiceFittings.Of(document));
        Assert.Equal((FittingKind.Bend, "90° bend", "22", along), (bend.Kind, bend.Name, bend.SizeName, bend.Owner));
        Assert.Equal(90, bend.Angle, 6);

        // At one diameter on its centre line, it takes each pipe 22 tan 45° = 22 back from where their lines meet.
        Assert.Equal(22, bend.Radius, 6);
        Assert.All(bend.Legs, leg => Assert.Equal(22, leg.Trim, 6));
        Assert.Equal((0.0, 22.0), Rounded(ServiceFittings.TrimOf(document, along)));
        Assert.Equal((22.0, 0.0), Rounded(ServiceFittings.TrimOf(document, round)));
        Assert.Equal(978, PipeModel.Mesh(document, along)!.Bounds()!.Value.Max.X, 3);
        Assert.Equal(22, PipeModel.Mesh(document, round)!.Bounds()!.Value.Min.Y, 3);

        // Its quantities by hand: its arc 22 x π/2 = 34.558 long; a wall of 1 + 22/20 = 2.1, so 26.2 outside - π 26.2²/4 = 539.13 mm² whole, less the
        // pipe's π 22²/4 = 380.13: 159.00 of fitting; its outside π 26.2 round its arc and its two sockets of 8 + 11 = 19: 82.310 x (34.558 + 38) = 5972.2 mm².
        Assert.Equal(34.558, bend.Length, 3);
        Assert.Equal(539.13, bend.GrossArea, 2);
        Assert.Equal(159.00, bend.NetArea!.Value, 2);
        Assert.Equal(5972.2, bend.OuterSurface, 1);

        // Drawn round the corner, its sockets on over the pipes' ends; and said in each pipe's Properties.
        var mesh = ServiceFittings.Mesh(bend)!;
        Assert.Equal((along.Id, MeshKind.Pipe), (mesh.ElementId, mesh.Kind));
        var box = mesh.Bounds()!.Value;
        Assert.True(box.Min.X < 978 - 18 && box.Max.Y > 22 + 18 && box.Max.X <= 1000 + 13.1 + 0.5, $"{box.Min} {box.Max}");
        Assert.Equal("90° bend 22 at its end", ServiceFittings.Describe(document, along));
        Assert.Equal("90° bend 22 at its start", ServiceFittings.Describe(document, round));
        Assert.Equal("None", ServiceFittings.Describe(document, Pipe(document, PipeMaterial.Copper, new Point3D(0, 5000, 0), new Point3D(1000, 5000, 0), 15)));
    }

    [Fact]
    public void StraightOnTheyAreJoinedPlainOrReducedAndThreeOrFourMakeATeeOrACross()
    {
        var document = BimDocument.CreateDefault();
        var a = Pipe(document, PipeMaterial.Copper, new Point3D(0, 0, 0), new Point3D(1000, 0, 0), 22);
        Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 0), new Point3D(2000, 0, 0), 22);
        Assert.Empty(ServiceFittings.Of(document));

        // 22 to 15: a step of 3.5 a side, tapered at 30° over 3.5 / tan 30° = 6.1 - 10 at least - taking 5 off each.
        Pipe(document, PipeMaterial.Copper, new Point3D(2000, 0, 0), new Point3D(3000, 0, 0), 15);
        var reducer = Assert.Single(ServiceFittings.Of(document));
        Assert.Equal((FittingKind.Reducer, "Reducer", "22 x 15"), (reducer.Kind, reducer.Name, reducer.SizeName));
        Assert.All(reducer.Legs, leg => Assert.Equal(5, leg.Trim, 6));
        Assert.Equal(10, reducer.Length, 6);

        // A branch off the first at a right angle: a tee, each end out far enough to clear the others - the run's 7.5 and 1.75 of wall, the branch's 11 and 2.1.
        Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 0), new Point3D(1000, 800, 0), 15);
        var tee = ServiceFittings.Of(document).Single(fitting => fitting.Kind == FittingKind.Tee);
        Assert.Equal(("Tee", "22 x 22 x 15", 90.0), (tee.Name, tee.SizeName, Math.Round(tee.Angle, 6)));
        Assert.Equal(new[] { 9.25, 9.25, 13.1 }, tee.Legs.Select(leg => Math.Round(leg.Trim, 6)));
        Assert.Equal(a, tee.Owner);

        // And another opposite it: a cross.
        Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 0), new Point3D(1000, -800, 0), 15);
        Assert.Equal(FittingKind.Cross, ServiceFittings.Of(document).Single(fitting => fitting.Legs.Count == 4).Kind);
    }

    [Fact]
    public void ADischargeStacksFootIsARestBendOf200AndBranchesIntoFoulPipesAreSweptAsPartHAsks()
    {
        var document = BimDocument.CreateDefault();
        Pipe ToWaste(Point3D from, Point3D to, double diameter) => Pipe(document, PipeMaterial.PvcU, from, to, diameter, SystemKind.Foul, "1329");
        var stack = ToWaste(new Point3D(0, 0, 0), new Point3D(0, 0, 6000), 110);
        var drain = ToWaste(new Point3D(0, 0, 0), new Point3D(3000, 0, -60), 110);

        // Approved Document H 1.26: at least 200 at its centre line. It turns 180 - (90 + atan(60/3000)) = 88.854°, taking 200 tan 44.427° = 196.04 off each.
        var foot = Assert.Single(ServiceFittings.Of(document));
        Assert.True(foot.StackFoot);
        Assert.Equal(("89° rest bend", 200.0), (foot.Name, foot.Radius));
        Assert.Equal(196.04, foot.Legs[0].Trim, 2);

        // A 100 branch into the stack as big, square on: swept at 50 (1.17); a 40 branch into a 40 one: at 25; at 45°, not swept.
        ToWaste(new Point3D(0, 0, 2500), new Point3D(-2000, 0, 2550), 110);
        var stackSplit = ToWaste(new Point3D(0, 0, 2500), new Point3D(0, 0, 0), 110);
        stack.StartOffset = 2500;
        var joined = ServiceFittings.Of(document).Single(fitting => fitting.Kind == FittingKind.Tee);
        Assert.Equal(("Swept branch", ServiceFittings.StackSweep), (joined.Name, joined.Sweep));
        _ = (drain, stackSplit);

        var waste = ToWaste(new Point3D(5000, 0, 500), new Point3D(7000, 0, 480), 43);
        ToWaste(new Point3D(7000, 0, 480), new Point3D(8000, 0, 470), 43);
        ToWaste(new Point3D(7000, 0, 480), new Point3D(7000, 1000, 500), 43);
        Assert.Equal(ServiceFittings.Sweep, ServiceFittings.Of(document).Single(fitting => fitting.Owner == waste).Sweep);

        var other = ToWaste(new Point3D(5000, 5000, 500), new Point3D(7000, 5000, 480), 43);
        ToWaste(new Point3D(7000, 5000, 480), new Point3D(8000, 5000, 470), 43);
        ToWaste(new Point3D(7000, 5000, 480), new Point3D(6000, 6000, 500), 43);
        var angled = ServiceFittings.Of(document).Single(fitting => fitting.Owner == other);
        Assert.Equal((0.0, "45° branch"), (angled.Sweep, angled.Name));

        // A US project's: not by Part H.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.DoesNotContain(ServiceFittings.Of(document), fitting => fitting.StackFoot || fitting.Sweep > 0);
    }

    [Fact]
    public void ADuctsBendIsAtTheRadiusItsPressureLossIsWorkedOutForAndFlexibleDuctBendsItself()
    {
        var document = BimDocument.CreateDefault();

        // Round spiral: 1.5 x 125 = 187.5 on its centre line; a right angle takes that off each.
        Duct(document, "Round - Galvanised Spiral", new Point3D(0, 0, 2600), new Point3D(2000, 0, 2600), 125, 125);
        Duct(document, "Round - Galvanised Spiral", new Point3D(2000, 0, 2600), new Point3D(2000, 2000, 2600), 125, 125);
        var round = Assert.Single(ServiceFittings.Of(document));
        Assert.Equal((187.5, 187.5), (round.Radius, Math.Round(round.Legs[0].Trim, 6)));
        Assert.True(round.Ducted);
        Assert.Null(round.NetArea);

        // Rectangular, turning on the level: 1.0 times its 300 width; turning up, 1.0 times its 200 height.
        var flat = Duct(document, "Rectangular - Galvanised Steel", new Point3D(0, 5000, 2600), new Point3D(2000, 5000, 2600), 300, 200);
        Duct(document, "Rectangular - Galvanised Steel", new Point3D(2000, 5000, 2600), new Point3D(2000, 7000, 2600), 300, 200);
        var rising = Duct(document, "Rectangular - Galvanised Steel", new Point3D(0, 9000, 2600), new Point3D(2000, 9000, 2600), 300, 200);
        Duct(document, "Rectangular - Galvanised Steel", new Point3D(2000, 9000, 2600), new Point3D(2000, 9000, 4600), 300, 200);
        Assert.Equal(300, ServiceFittings.Of(document).Single(fitting => fitting.Owner == flat).Radius, 6);
        Assert.Equal(200, ServiceFittings.Of(document).Single(fitting => fitting.Owner == rising).Radius, 6);
        Assert.Equal("300 x 200", ServiceFittings.Of(document).Single(fitting => fitting.Owner == flat).SizeName);
        Assert.NotNull(ServiceFittings.Mesh(ServiceFittings.Of(document).Single(fitting => fitting.Owner == rising)));

        // Round to rectangular, straight on: a transition.
        Duct(document, "Round - Galvanised Spiral", new Point3D(-2000, 5000, 2600), new Point3D(0, 5000, 2600), 200, 200);
        var transition = ServiceFittings.Of(document).Single(fitting => fitting.Kind == FittingKind.Transition);
        Assert.Equal("300 x 200 / 200", transition.SizeName);

        // Two lengths of flexible duct at an angle: no fitting.
        Duct(document, "Flexible - Insulated", new Point3D(0, 12000, 2600), new Point3D(1000, 12000, 2600), 125, 125);
        Duct(document, "Flexible - Insulated", new Point3D(1000, 12000, 2600), new Point3D(1000, 13000, 2600), 125, 125);
        Assert.DoesNotContain(ServiceFittings.Of(document), fitting => fitting.At.Y > 11000);
    }

    [Fact]
    public void FittingsAreCountedInTheirScheduleSystemBySystem()
    {
        var document = BimDocument.CreateDefault();
        Pipe(document, PipeMaterial.Copper, new Point3D(0, 0, 0), new Point3D(1000, 0, 0), 22);
        Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 0), new Point3D(1000, 1000, 0), 22);
        Pipe(document, PipeMaterial.Copper, new Point3D(1000, 1000, 0), new Point3D(2000, 1000, 0), 22);
        Pipe(document, PipeMaterial.Copper, new Point3D(2000, 1000, 0), new Point3D(3000, 1000, 0), 15);

        var schedule = Schedule.Run(document, document.Schedules.First(each => each.Name == "Pipe Fitting Schedule"));
        var rows = schedule.Rows.Select(row => (row.Text("Fitting"), row.Text("Size"), row.Text(ScheduleDefinition.CountField))).OrderBy(row => row.Item1).ToList();
        Assert.Equal(new[] { ("90° bend", "22", "2"), ("Reducer", "22 x 15", "1") }, rows);
        Assert.Empty(Schedule.Run(document, document.Schedules.First(each => each.Name == "Duct Fitting Schedule")).Rows);
        Assert.Contains("Fitting", Schedule.AvailableFields(document, Core.Elements.BuiltInCategory.PipeFittings));
    }

    private static IIfcValue? Property(IIfcObject product, string set, string name) =>
        product.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Where(each => each.Name == set)
            .SelectMany(each => each.HasProperties).OfType<IIfcPropertySingleValue>().FirstOrDefault(each => each.Name == name)?.NominalValue;

    private static IIfcPhysicalQuantity? Quantity(IIfcObject product, string set, string name) =>
        product.IsDefinedBy.Select(relation => relation.RelatingPropertyDefinition).OfType<IIfcElementQuantity>().Where(each => each.Name == set)
            .SelectMany(each => each.Quantities).FirstOrDefault(each => each.Name == name);

    [Fact]
    public void FittingsGoOutAsIfc4FittingsWithTheirShapePortsSetsAndQuantities()
    {
        var document = BimDocument.CreateDefault();
        var system = new MepSystem { Kind = SystemKind.ColdWater, Name = "CW" };
        document.Add(system);
        var along = Pipe(document, PipeMaterial.Copper, new Point3D(0, 0, 2400), new Point3D(1000, 0, 2400), 22);
        var round = Pipe(document, PipeMaterial.Copper, new Point3D(1000, 0, 2400), new Point3D(1000, 1000, 2400), 22);
        var on = Pipe(document, PipeMaterial.Copper, new Point3D(1000, 1000, 2400), new Point3D(2000, 1000, 2400), 22);
        var off = Pipe(document, PipeMaterial.Copper, new Point3D(1000, 1000, 2400), new Point3D(1000, 2000, 2400), 15);
        foreach (var pipe in new[] { along, round, on, off }) pipe.SystemId = system.Id;
        var duct = Duct(document, "Rectangular - Galvanised Steel", new Point3D(0, 5000, 2600), new Point3D(2000, 5000, 2600), 300, 200);
        Duct(document, "Rectangular - Galvanised Steel", new Point3D(2000, 5000, 2600), new Point3D(2000, 7000, 2600), 300, 200);

        using var model = IfcExport.Build(document);
        var fittings = model.Instances.OfType<IIfcPipeFitting>().ToList();
        Assert.Equal(2, fittings.Count);
        var bend = fittings.Single(fitting => fitting.PredefinedType == IfcPipeFittingTypeEnum.BEND);
        var tee = fittings.Single(fitting => fitting.PredefinedType == IfcPipeFittingTypeEnum.JUNCTION);
        Assert.Equal(("90° bend 22", "Tee 22 x 22 x 15"), (bend.Name?.ToString(), tee.Name?.ToString()));
        Assert.NotNull(bend.Representation);

        // Its angle in the file's radians; its radius; the tee's kind and its branch's angle.
        Assert.Equal(Math.PI / 2, (double)Property(bend, "Pset_PipeFittingTypeBend", "BendAngle")!.Value, 6);
        Assert.Equal(22, (double)Property(bend, "Pset_PipeFittingTypeBend", "BendRadius")!.Value, 6);
        Assert.Equal("TEE", Property(tee, "Pset_PipeFittingTypeJunction", "JunctionType")!.Value.ToString());
        Assert.Equal(Math.PI / 2, (double)Property(tee, "Pset_PipeFittingTypeJunction", "JunctionLeftAngle")!.Value, 6);
        Assert.Equal(34.6, ((IIfcQuantityLength)Quantity(bend, "Qto_PipeFittingBaseQuantities", "Length")!).LengthValue, 6);
        Assert.Equal(0.000539, ((IIfcQuantityArea)Quantity(bend, "Qto_PipeFittingBaseQuantities", "GrossCrossSectionArea")!).AreaValue, 9);

        // Its ports each joined to the pipe that ends there, where the pipe stops; no port joined twice.
        var ports = model.Instances.OfType<IIfcRelNests>().Single(relation => relation.RelatingObject == bend).RelatedObjects.OfType<IIfcDistributionPort>().ToList();
        Assert.Equal(2, ports.Count);
        var connections = model.Instances.OfType<IIfcRelConnectsPorts>().ToList();
        Assert.All(ports, port => Assert.Single(connections, relation => relation.RelatingPort == port || relation.RelatedPort == port));
        Assert.All(connections.SelectMany(relation => new[] { relation.RelatingPort, relation.RelatedPort }).GroupBy(port => port.EntityLabel), group => Assert.Single(group));
        var segment = model.Instances.OfType<IIfcPipeSegment>().Single(each => each.GlobalId.ToString() == Xbim.Ifc4.UtilityResource.IfcGloballyUniqueId.ConvertToBase64(along.Id).ToString());
        var endPort = model.Instances.OfType<IIfcRelNests>().Single(relation => relation.RelatingObject == segment).RelatedObjects.OfType<IIfcDistributionPort>().Single(port => port.Name == "End");
        Assert.Equal(978, ((IIfcAxis2Placement3D)((IIfcLocalPlacement)endPort.ObjectPlacement).RelativePlacement).Location.X, 3);
        Assert.Contains(connections, relation => relation.RelatedPort == endPort && ports.Contains(relation.RelatingPort));

        // In their system's group; the duct's bend a duct fitting with its quantities; classified as copper pipeline fittings.
        var grouped = model.Instances.OfType<IIfcRelAssignsToGroup>().Single(relation => relation.RelatingGroup.Name == "CW").RelatedObjects.ToList();
        Assert.Contains(bend, grouped);
        Assert.Contains(tee, grouped);
        var ductBend = Assert.Single(model.Instances.OfType<IIfcDuctFitting>());
        Assert.Equal(IfcDuctFittingTypeEnum.BEND, ductBend.PredefinedType);
        Assert.NotNull(Quantity(ductBend, "Qto_DuctFittingBaseQuantities", "OuterSurfaceArea"));
        Assert.Equal(0.15, (double)Property(ductBend, "Pset_DuctFittingOccurrence", "InteriorRoughnessCoefficient")!.Value, 6);
        var classified = model.Instances.OfType<IIfcRelAssociatesClassification>()
            .Single(relation => (relation.RelatingClassification as IIfcClassificationReference)?.Identification?.ToString() == "Pr_65_52_63_18");
        Assert.Contains(bend, classified.RelatedObjects);
        _ = duct;
    }

    [Fact]
    public void AnglesGoToTheIfcInItsRadians()
    {
        // A door's leaf drawn open at 30°: π/6 in the file, whose plane angles are radians - not 30 (round 187).
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(5000, 0), TypeId = document.TypesOf<WallType>().First().Id, LevelId = ground, UnconnectedHeight = 3000 };
        document.Add(wall);
        document.Add(new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Width == 900).Id, LevelId = ground, HostWallId = wall.Id, DistanceAlongWall = 2000, SwingAngle = 30 });

        using var model = IfcExport.Build(document);
        var product = model.Instances.OfType<IIfcDoor>().Single();
        Assert.Equal(Math.PI / 6, (double)Property(product, "BIMDesigner_Parameters", "Swing Angle")!.Value, 6);
    }
}
