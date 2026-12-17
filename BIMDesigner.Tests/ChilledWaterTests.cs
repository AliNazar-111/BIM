using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Handover;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Chilled water (round 243): chillers, fan coil units and chilled beams; the water's flow and return;
/// pipes sized for the cooling beyond them and insulated as BS 5422 asks; chillers held to Approved
/// Document L Volume 2's Table 6.6 and fan coil units to its Table 6.9; all of it saved and sent out.
/// </summary>
[Collection("Wpf")]
public class ChilledWaterTests
{
    private static ComponentType Type(BimDocument document, string name) => document.TypesOf<ComponentType>().First(type => type.Name == name);

    private static Component Put(BimDocument document, string type, double x, double y, double rotation = 0)
    {
        var family = Type(document, type);
        var component = new Component
        {
            TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Rotation = rotation, Elevation = family.DefaultElevation
        };
        document.Add(component);
        return component;
    }

    private static BimDocument Office()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Office";
        return document;
    }

    private static Point3D End(BimDocument document, Component fitting, string name) =>
        Connectors.Placed(document, fitting).First(placed => placed.Connector.Name == name).At;

    [Fact]
    public void InsulationIsWorkedAsBs5422WorksItsTables()
    {
        // Magnus at 25 °C and 80%: γ = ln 0.8 + 17.625 x 25 / 268.04 = 1.42073, so 243.04 x 1.42073 / (17.625 - 1.42073) = 21.309 °C.
        Assert.Equal(21.309, ChilledWater.DewPointKept, 3);

        // A bare 21.3 mm pipe at 6 °C: convection 1.25 (19 / 0.0213)^¼ = 6.831, radiation 0.05 σ (298.15² + 279.15²)(577.3) = 0.273;
        // 7.104 x π x 0.0213 x 19 = 9.032 W/m, its face at the water's 6 °C.
        var bare = ChilledWater.Through(21.3, 0, 6);
        Assert.Equal(9.032, bare.Gain, 3);
        Assert.Equal(6, bare.Surface, 6);

        // Table 10 between its rows by outside diameter, in the band the water is in; held at its ends.
        Assert.Equal(3.58, ChilledWater.MostGain(26.9, 6), 9);
        Assert.Equal(3.27 + 0.31 * 0.7 / 5.6, ChilledWater.MostGain(22, 6), 9);
        Assert.Equal(2.72 + 0.33 * 0.7 / 5.6, ChilledWater.MostGain(22, 12), 9);
        Assert.Equal(3.47, ChilledWater.MostGain(10, 2), 9);
        Assert.Equal(16.28, ChilledWater.MostGain(400, 6), 9);

        // 21.3 mm at 6 °C: 20 mm keeps it within Table 10 - 3.09 W/m of 3.27 - but its face at 20.9 °C is under the dew point; 25 mm does both.
        var twenty = ChilledWater.Through(21.3, 20, 6);
        Assert.Equal(3.091, twenty.Gain, 3);
        Assert.True(twenty.Surface < ChilledWater.DewPointKept);
        Assert.Equal(21.504, ChilledWater.Through(21.3, 25, 6).Surface, 3);
        Assert.Equal(25, ChilledWater.Needed(21.3, 6));
        Assert.Equal(35, ChilledWater.Needed(60.3, 6));
        Assert.Equal(25, ChilledWater.Needed(114.3, 12));
    }

    [Fact]
    public void ChillersAreHeldToTable66AndFanCoilUnitsToTable69()
    {
        Assert.Equal(4.0, ChilledWater.LeastSeer(ChillerKind.AirCooled, 399_000));
        Assert.Equal(4.5, ChilledWater.LeastSeer(ChillerKind.AirCooled, 400_000));
        Assert.Equal(5.0, ChilledWater.LeastSeer(ChillerKind.WaterCooled, 399_000));
        Assert.Equal(6.0, ChilledWater.LeastSeer(ChillerKind.WaterCooled, 1_500_000));
        Assert.Equal(6.5, ChilledWater.LeastSeer(ChillerKind.WaterCooled, 1_500_001));
        Assert.Equal(0.7, ChilledWater.LeastSeer(ChillerKind.Absorption, 200_000));

        var document = Office();
        var chiller = Put(document, "Chiller - Air-Cooled 100 kW", 0, 0);
        var unit = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 5000, 2000);
        string? Said(Component component) => ChilledWater.Problems(document).FirstOrDefault(problem => ReferenceEquals(problem.Element, component))?.Text;
        Assert.Null(Said(chiller));
        Assert.Null(Said(unit));

        var type = Type(document, "Chiller - Air-Cooled 100 kW");
        type.Seer = 3.8;
        Assert.Equal("its SEER is 3.8 - Approved Document L Volume 2 (6.33, Table 6.6) asks at least 4.0 of an air-cooled chiller under 400 kW", Said(chiller));
        type.Seer = 0;
        Assert.StartsWith("its SEER is not given", Said(chiller));
        type.ChillerKind = ChillerKind.Absorption;
        type.Seer = 0.6;
        Assert.StartsWith("its full-load EER is 0.6 - ", Said(chiller));
        Assert.Contains("at least 0.7 of an absorption cycle chiller", Said(chiller));
        type.CoolingOutput = 0;
        Assert.StartsWith("its cooling output is not set", Said(chiller));

        var fan = Type(document, "Fan Coil Unit - Ceiling Void 3.0 kW");
        fan.SpecificFanPower = 0.5;
        Assert.Equal("its specific fan power is 0.5 W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) keeps a fan coil unit's to 0.4 W/(l/s), its rating weighted average by BS 8850", Said(unit));

        // A home's is not held to it; nor anything in the US.
        document.ProjectInformation.BuildingType = "House";
        Assert.Null(Said(unit));
        document.ProjectInformation.BuildingType = "Office";
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.Null(Said(unit));
        type.CoolingOutput = 100_000;
        Assert.Null(Said(chiller));
    }

    [Fact]
    public void ChilledWaterRunsAtSixAndTwelveItsBeamsAloneWarmerAndTheUsAt44And56()
    {
        var document = Office();
        var chiller = Put(document, "Chiller - Air-Cooled 100 kW", 0, 0);
        var passive = Put(document, "Chilled Beam - Passive 1200, 400 W", 5000, 2000);
        var active = Put(document, "Chilled Beam - Active 2400, 1200 W", 5000, 4000);
        var beams = MepSystems.Make(document, SystemKind.ChilledWater, new[] { chiller, passive, active }).System!;
        document.Add(beams);
        Assert.Equal(chiller.Id, beams.SourceId);
        Assert.Equal((14.0, 17.0), ChilledWater.Design(document, beams));
        Assert.Equal("14/17 °C - 2 chilled beams cooling 1,600 W; its chiller gives 100,000 W, its fan coil units and chilled beams all told 2% of it", ChilledWater.Describe(document, beams));

        // A flow set keeps the rise; a return set above it is taken.
        beams.FlowTemperature = 15;
        Assert.Equal((15.0, 18.0), ChilledWater.Design(document, beams));
        beams.ReturnTemperature = 19;
        Assert.Equal((15.0, 19.0), ChilledWater.Design(document, beams));
        beams.FlowTemperature = beams.ReturnTemperature = 0;

        var unit = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 8000, 2000);
        beams.Members.Add(unit.Id);
        Assert.Equal((6.0, 12.0), ChilledWater.Design(document, beams));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        var (flow, back) = ChilledWater.Design(document, beams);
        Assert.Equal(44, flow * 1.8 + 32, 9);
        Assert.Equal(56, back * 1.8 + 32, 9);

        // The system's Properties take its temperatures within reason, the return above the flow.
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.ApprovedDocumentM;
        var flowParameter = beams.GetInstanceParameters(document).First(parameter => parameter.Name == MepSystemParameters.FlowTemperature.Name);
        Assert.False(flowParameter.TrySet(2.0));
        Assert.False(flowParameter.TrySet(13.0));
        Assert.True(flowParameter.TrySet(7.0));
        Assert.Equal((7.0, 13.0), ChilledWater.Design(document, beams));
        Assert.Contains("1 fan coil unit and 2 chilled beams cooling 4,600 W", beams.GetInstanceParameters(document).First(parameter => parameter.Name == "Cooling Load").DisplayValue);
    }

    [Fact]
    public void ChilledWaterPipesCarryTheCoolingBeyondThemAndAreSizedAndInsulated()
    {
        // A 100 kW chiller's water at a 6 K rise: 100 000 / (4180 x 6) = 3.987 kg/s. At 9 °C (999.7 kg/m³, 1.336 mPa·s) DN 50's 53 mm
        // bore runs it at 1.81 m/s, over the 1.5 m/s; DN 65's 68.8 mm at 1.07 m/s, Re 55 200, Swamee-Jain f 0.0269, 225 Pa/m: DN 65.
        Assert.Equal(76.1, ChilledWater.ConnectionSize(100_000));

        var document = Office();
        var chiller = Put(document, "Chiller - Air-Cooled 100 kW", 0, 0);
        var left = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 5000, 2000);
        var right = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 5000, 6000);
        var system = MepSystems.Make(document, SystemKind.ChilledWater, new[] { chiller, left, right }).System!;
        document.Add(system);

        var steel = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.GalvanisedSteel);
        Pipe Run(Point3D from, Point3D to, bool back = false)
        {
            var pipe = new Pipe
            {
                TypeId = steel.Id, LevelId = document.Levels[0].Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
                StartOffset = from.Z, EndOffset = to.Z, Diameter = 21.3, Kind = SystemKind.ChilledWater, SystemId = system.Id, Return = back
            };
            document.Add(pipe);
            return pipe;
        }

        var flowTee = new Point3D(3000, 3000, 2800);
        var returnTee = new Point3D(3000, 3200, 2900);
        var main = Run(End(document, chiller, "Chilled Water Flow"), flowTee);
        var toLeft = Run(flowTee, End(document, left, "Chilled Water Flow"));
        Run(flowTee, End(document, right, "Chilled Water Flow"));
        var back = Run(returnTee, End(document, chiller, "Chilled Water Return"), true);
        Run(End(document, left, "Chilled Water Return"), returnTee, true);
        Run(End(document, right, "Chilled Water Return"), returnTee, true);

        var network = PipeNetworks.Trace(document, system);
        Assert.Empty(network.Unreached);
        Assert.Equal(6000, network.Loads[main].Heat, 6);
        Assert.Equal(6000, network.Loads[back].Heat, 6);
        Assert.Equal(3000, network.Loads[toLeft].Heat, 6);
        var carried = HeatingPipes.Of(document, main, network)!;
        Assert.Equal(6000 / (4180 * 6.0), carried.MassFlow, 9);
        Assert.Contains("W of cooling beyond it", PipeNetworks.Describe(document, main));
        Assert.Equal(12, ChilledWater.WaterIn(document, back));
        Assert.Equal(6, ChilledWater.WaterIn(document, main));

        // Sized as heating pipes are, within 1.0 m/s and 300 Pa a metre.
        foreach (var (pipe, diameter) in PipeNetworks.Sized(document, new[] { system })) pipe.Diameter = diameter;
        network = PipeNetworks.Trace(document, system);
        Assert.All(network.Loads.Keys, pipe =>
        {
            var flow = HeatingPipes.Of(document, pipe, network)!;
            Assert.True(flow.Velocity <= 1.0 && flow.Gradient <= 300, $"{pipe.Diameter}: {flow.Velocity} m/s, {flow.Gradient} Pa/m");
        });

        // Not insulated: each said, citing 4.22; insulated as BS 5422 asks: none.
        var said = ChilledWater.Problems(document).Where(problem => problem.Element is Pipe).ToList();
        Assert.Equal(6, said.Count);
        Assert.All(said, problem => Assert.Contains("(4.22)", problem.Text));
        main.Insulation = 10;
        Assert.Contains("insulated 10 mm", ChilledWater.PipeProblem(document, main));
        Assert.Contains("4.23 and 4.24", ChilledWater.PipeProblem(document, main));
        foreach (var pipe in document.All<Pipe>()) pipe.Insulation = ChilledWater.Needed(pipe.Diameter, ChilledWater.WaterIn(document, pipe))!.Value;
        Assert.DoesNotContain(ChilledWater.Problems(document), problem => problem.Element is Pipe);
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Element is Pipe);
        Assert.Contains("BS 5422 asks", main.GetInstanceParameters(document).First(parameter => parameter.Name == "Heat Gain (BS 5422)").DisplayValue);
    }

    [Fact]
    public void FanCoilUnitsAndBeamsHaveTheirConnectorsAndAFourPipeOneHeats()
    {
        var document = Office();
        string[] Names(string type) => Connectors.Of(Type(document, type)).Select(connector => connector.Name).ToArray();
        Assert.Equal(new[] { "Chilled Water Flow", "Chilled Water Return", "Power" }, Names("Chiller - Air-Cooled 100 kW"));
        Assert.Equal(new[] { "Chilled Water Flow", "Chilled Water Return", "Condensate", "Power" }, Names("Fan Coil Unit - Ceiling Void 3.0 kW"));
        Assert.Equal(new[] { "Chilled Water Flow", "Chilled Water Return", "Heating Flow", "Heating Return", "Condensate", "Power" }, Names("Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe"));
        Assert.Equal(new[] { "Chilled Water Flow", "Chilled Water Return" }, Names("Chilled Beam - Passive 1200, 400 W"));
        Assert.Equal(new[] { "Chilled Water Flow", "Chilled Water Return", "Primary Air" }, Names("Chilled Beam - Active 2400, 1200 W"));
        Assert.Equal(76.1, Connectors.Of(Type(document, "Chiller - Air-Cooled 100 kW")).First().Size);

        Assert.True(Heating.IsEmitter(Type(document, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe")));
        Assert.False(Heating.IsEmitter(Type(document, "Fan Coil Unit - Ceiling Void 3.0 kW")));

        // On a heating zone, the pipe to a four-pipe unit carries its heat output as one to a radiator does.
        var boiler = Put(document, "Boiler - Gas System", 0, 0);
        var unit = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe", 5000, 2000);
        var zone = MepSystems.Make(document, SystemKind.Heating, new[] { boiler, unit }).System!;
        document.Add(zone);
        var (from, to) = (End(document, boiler, "Heating Flow"), End(document, unit, "Heating Flow"));
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        var pipe = new Pipe
        {
            TypeId = copper.Id, LevelId = document.Levels[0].Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y),
            StartOffset = from.Z, EndOffset = to.Z, Diameter = 15, Kind = SystemKind.Heating, SystemId = zone.Id
        };
        document.Add(pipe);
        Assert.Equal(2500, PipeNetworks.Trace(document, zone).Loads[pipe].Heat, 6);
    }

    [Fact]
    public void ItIsSavedAndSentOutAsIfcsChillerCooledBeamAndFanCoilUnit()
    {
        var document = Office();
        var chiller = Put(document, "Chiller - Air-Cooled 100 kW", 0, 0);
        var unit = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe", 5000, 2000);
        var passive = Put(document, "Chilled Beam - Passive 1200, 400 W", 5000, 4000);
        var active = Put(document, "Chilled Beam - Active 2400, 1200 W", 5000, 6000);
        var system = MepSystems.Make(document, SystemKind.ChilledWater, new[] { chiller, unit, passive, active }).System!;
        system.FlowTemperature = 7;
        system.ReturnTemperature = 13;
        document.Add(system);
        var type = Type(document, "Chiller - Air-Cooled 100 kW");
        type.ChillerKind = ChillerKind.WaterCooled;
        type.Seer = 5.6;
        var steel = document.TypesOf<PipeType>().First(each => each.Material == PipeMaterial.GalvanisedSteel);
        document.Add(new Pipe { TypeId = steel.Id, LevelId = document.Levels[0].Id, Start = new Point2D(0, 500), End = new Point2D(1000, 500), Kind = SystemKind.ChilledWater, SystemId = system.Id, Return = true, Diameter = 33.7, Insulation = 30 });

        var loaded = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var kept = Type(loaded, "Chiller - Air-Cooled 100 kW");
        Assert.Equal((ChillerKind.WaterCooled, 5.6, 100_000.0), (kept.ChillerKind, kept.Seer, kept.CoolingOutput));
        Assert.Equal((3000.0, 2500.0, 150.0, 0.3), (Type(loaded, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe").CoolingOutput, Type(loaded, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe").HeatOutput,
            Type(loaded, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe").Airflow, Type(loaded, "Fan Coil Unit - Ceiling Void 3.0 kW, 4-Pipe").SpecificFanPower));
        Assert.Equal(30, Type(loaded, "Chilled Beam - Active 2400, 1200 W").Airflow);
        var chilled = loaded.All<MepSystem>().Single(each => each.Kind == SystemKind.ChilledWater);
        Assert.Equal((7.0, 13.0), ChilledWater.Design(loaded, chilled));
        Assert.Equal(4, MepSystems.MembersOf(loaded, chilled).Count + (chilled.SourceId is null ? 0 : 1));
        var pipe = loaded.All<Pipe>().Single();
        Assert.True(pipe.Return);
        Assert.Equal(30, pipe.Insulation);

        using var model = IfcExport.Build(document);
        var ifcChiller = Assert.Single(model.Instances.OfType<IIfcChiller>());
        Assert.Equal(IfcChillerTypeEnum.WATERCOOLED, ifcChiller.PredefinedType);
        var capacity = ifcChiller.IsDefinedBy.Select(by => by.RelatingPropertyDefinition).OfType<IIfcPropertySet>().Single(set => set.Name == "Pset_ChillerTypeCommon")
            .HasProperties.OfType<IIfcPropertySingleValue>().Single(property => property.Name == "NominalCapacity");
        Assert.Equal(100_000, (double)capacity.NominalValue.Value, 3);
        Assert.Equal(new[] { IfcCooledBeamTypeEnum.ACTIVE, IfcCooledBeamTypeEnum.PASSIVE },
            model.Instances.OfType<IIfcCooledBeam>().Select(beam => beam.PredefinedType!.Value).OrderBy(each => each).ToArray());
        Assert.Equal("Fan coil unit", Assert.Single(model.Instances.OfType<IIfcUnitaryEquipment>()).ObjectType?.ToString());
        Assert.Contains(model.Instances.OfType<IIfcDistributionSystem>(), each => each.PredefinedType == IfcDistributionSystemEnum.CHILLEDWATER);
    }

    [Fact]
    public void ChillersFanCoilUnitsAndBeamsAreClassifiedKeptUpAndOfferedToTheirCountry()
    {
        var document = Office();
        var chiller = Type(document, "Chiller - Air-Cooled 100 kW");
        Assert.Equal("Pr_60_60_13_04", LibraryClassification.CodeFor(chiller));
        chiller.ChillerKind = ChillerKind.WaterCooled;
        Assert.Equal("Pr_60_60_13_96", LibraryClassification.CodeFor(chiller));
        chiller.ChillerKind = ChillerKind.Absorption;
        Assert.Equal("Pr_60_60_13_38", LibraryClassification.CodeFor(chiller));
        Assert.Equal("Pr_70_65_03_29", LibraryClassification.CodeFor(Type(document, "Fan Coil Unit - Ceiling Void 3.0 kW")));
        Assert.Equal("Pr_70_60_14_47", LibraryClassification.CodeFor(Type(document, "Chilled Beam - Active 2400, 1200 W")));
        Assert.Equal("Pr_70_60_14_60", LibraryClassification.CodeFor(Type(document, "Chilled Beam - Passive 1200, 400 W")));
        Assert.Equal("Passive climatic beams", LibraryClassification.TitleOf("Pr_70_60_14_60"));

        Assert.Equal(AssetKind.Chiller, Assets.KindOf(chiller));
        Assert.Equal("FCU", ComponentModel.PlanLabel(Type(document, "Fan Coil Unit - Ceiling Void 3.0 kW")));
        var placed = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 0, 0);
        var asset = Assets.Of(document).Single(each => ReferenceEquals(each.Element, placed));
        Assert.Equal("FCU-01", asset.Tag);
        Assert.Contains(MaintenanceLibrary.For(document, asset), task => task.Name == "Clean the drip tray and condensate drain");

        // A chiller's cost plan element is D3030 (cooling generating systems); a chilled water pipe's 5.6 and D3040, not its steel type's D2020.
        var machine = Put(document, "Chiller - Air-Cooled 100 kW", 9000, 0);
        Assert.Equal(("D3030", "Cooling Generating Systems"), CostPlanning.UniFormat(document, machine));
        var steel = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.GalvanisedSteel);
        var chilled = new Pipe { TypeId = steel.Id, LevelId = document.Levels[0].Id, Start = new Point2D(0, 500), End = new Point2D(1000, 500), Kind = SystemKind.ChilledWater, Diameter = 33.7 };
        document.Add(chilled);
        Assert.Equal(("5.6", "D3040"), (CostPlanning.Nrm1(document, chilled).Code, CostPlanning.UniFormat(document, chilled).Code));

        // England's are offered to England; the US's in tons and cfm to the US.
        Assert.True(ProjectTemplates.Fits(document, Type(document, "Chilled Beam - Active 2400, 1200 W")));
        Assert.False(ProjectTemplates.Fits(document, Type(document, "Chiller - Air-Cooled 30 ton")));
        document.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.True(ProjectTemplates.Fits(document, Type(document, "Fan Coil Unit - 400 cfm")));
        Assert.False(ProjectTemplates.Fits(document, Type(document, "Chiller - Air-Cooled 100 kW")));
        Assert.Equal(30 * 12_000 / BIMDesigner.Core.Units.BtuPerHourPerWatt, Type(document, "Chiller - Air-Cooled 30 ton").CoolingOutput, 6);
    }

    [Fact]
    public void AChilledWaterPipeDrawnFromTheChillerIsInsulatedAsBs5422Asks()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (System.Windows.Application.Current is null) new BIMDesigner.UI.App().InitializeComponent();
                var document = Office();
                var history = new BIMDesigner.Core.Documents.Commands.UndoStack();
                var plan = new BIMDesigner.UI.Controls.PlanView { Width = 1000, Height = 800, Document = document, History = history };
                plan.Measure(new System.Windows.Size(1000, 800));
                plan.Arrange(new System.Windows.Rect(0, 0, 1000, 800));
                plan.ActiveLevelId = document.Levels[0].Id;
                plan.ActivePipeTypeId = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.GalvanisedSteel).Id;

                var chiller = Put(document, "Chiller - Air-Cooled 100 kW", 0, 0);
                var unit = Put(document, "Fan Coil Unit - Ceiling Void 3.0 kW", 6000, 3000);
                var system = MepSystems.Make(document, SystemKind.ChilledWater, new[] { chiller, unit }).System!;
                document.Add(system);

                plan.SetTool(BIMDesigner.UI.Controls.PlanTool.Pipe);
                plan.NewPipeOffset = 2300;
                var flow = End(document, chiller, "Chilled Water Flow");
                Assert.True(plan.ClickPipe(new Point2D(flow.X, flow.Y)));
                Assert.True(plan.ClickPipe(new Point2D(flow.X + 1000, flow.Y)));
                var unitFlow = End(document, unit, "Chilled Water Flow");
                Assert.True(plan.ClickPipe(new Point2D(flow.X + 1000, unitFlow.Y)));
                Assert.True(plan.ClickPipe(new Point2D(unitFlow.X, unitFlow.Y)));

                var pipes = document.All<Pipe>().ToList();
                Assert.NotEmpty(pipes);
                Assert.All(pipes, pipe =>
                {
                    Assert.False(pipe.Return);
                    Assert.Equal(system.Id, pipe.SystemId);
                    Assert.True(pipe.Insulation > 0);
                    Assert.Equal(ChilledWater.Needed(pipe.Diameter, 6), pipe.Insulation);
                });
                Assert.DoesNotContain(ChilledWater.Problems(document), problem => problem.Element is Pipe);

                // The unit's return refuses the flow.
                var unitReturn = End(document, unit, "Chilled Water Return");
                Assert.True(plan.ClickPipe(new Point2D(flow.X + 1000, 0)));
                Assert.False(plan.ClickPipe(new Point2D(unitReturn.X, unitReturn.Y)));
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("Failed on the UI thread.", failure);
    }
}
