using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using Xbim.Ifc4.Interfaces;

namespace BIMDesigner.Tests;

/// <summary>
/// Safe water in a healthcare building by Health Technical Memorandum 04-01 Part A, round 211: a type 3 thermostatic mixing valve at a shower,
/// bath or bidet and none at a sink not for washing hands (10.59, Table 2), blended water within 2 m of its valve (10.48), spurs within 3 m
/// (12.5), a servicing valve before each tap (10.56), and hot water stored at 60°C (10.17) - the mixing valve saved and sent out as IFC.
/// </summary>
[Collection("Wpf")]
public class SafeWaterTests
{
    private const string Htm = "Health Technical Memorandum 04-01 Part A";

    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var component = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(component);
        return component;
    }

    private static Pipe Run(BimDocument document, Point3D from, Point3D to, MepSystem system)
    {
        var pipe = new Pipe
        {
            TypeId = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper).Id, LevelId = document.Levels[0].Id,
            Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z,
            Diameter = 15, Kind = system.Kind, SystemId = system.Id
        };
        document.Add(pipe);
        return pipe;
    }

    private static Point3D Hot(BimDocument document, Component component) => Connectors.Placed(document, component).First(placed => placed.Connector.Kind == SystemKind.HotWater).At;

    private static PipeValve Valve(BimDocument document, Pipe pipe, double along, ValveKind kind)
    {
        var valve = new PipeValve { PipeId = pipe.Id, LevelId = pipe.LevelId, Along = along, Kind = kind };
        new AddPipeValveCommand(document, valve).Redo();
        return valve;
    }

    /// <summary>
    /// A hospital's hot water: an unvented cylinder at the origin, its draw-off up to a tee at (1000, 0, 2400), and a branch from the tee
    /// to a level-access shower so far up the plan, a clinical basin and a kitchen sink.
    /// </summary>
    private static (BimDocument Document, MepSystem Hot, Pipe Main, Pipe ToShower, Pipe ToBasin, Pipe ToSink, Component Shower, Component Basin, Component Sink) Ward(double showerY)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var cylinder = Put(document, "Hot Water Cylinder - Unvented 210 l", 0, 0);
        var shower = Put(document, "Shower - Level Access 1200 x 1200", 1000, showerY);
        var basin = Put(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 2000, 1000);
        var sink = Put(document, "Sink Unit - 600", 2500, 800);
        var (hot, refusal) = MepSystems.Make(document, SystemKind.HotWater, new[] { cylinder, shower, basin, sink });
        Assert.True(hot is not null, refusal);
        document.Add(hot!);
        var tee = new Point3D(1000, 0, 2400);
        var main = Run(document, Hot(document, cylinder), tee, hot!);
        return (document, hot!, main, Run(document, tee, Hot(document, shower), hot!), Run(document, tee, Hot(document, basin), hot!), Run(document, tee, Hot(document, sink), hot!), shower, basin, sink);
    }

    private static List<string> Said(BimDocument document, Element element)
    {
        using var kept = ModelCache.Begin(document);
        return SafeWater.Problems(document).Where(problem => ReferenceEquals(problem.Element, element)).Select(problem => problem.Text).ToList();
    }

    [Fact]
    public void OutletsAreReadByTheirNamesAndHotWaterIsStoredAt60()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().First(each => each.Name == name);
        Assert.Equal(41, SafeWater.Tempered(Type("Shower - Level Access 1200 x 1200")));
        Assert.Equal(44, SafeWater.Tempered(Type("Bath - 1800 x 800")));
        Assert.Equal(46, SafeWater.Tempered(Type("Bath - Assisted, Variable Height 2400 x 800")));
        Assert.Null(SafeWater.Tempered(Type("Shower - Electric 9.5 kW")));
        Assert.Null(SafeWater.Tempered(Type("Basin - Wall Hung")));
        Assert.False(SafeWater.Thermostatic(Type("Shower - Level Access 1200 x 1200")));
        Assert.True(SafeWater.NotForHands(Type("Sink Unit - 600")));
        Assert.False(SafeWater.NotForHands(Type("Basin - Wall Hung")));
        Assert.Equal("Thermostatic mixing valve", ValveKind.ThermostaticMixing.Title());

        // A hot water system's temperature out of its heater: 60°C where none is set, set in its Properties between 40 and 90.
        var (ward, hot, _, _, _, _, _, _, _) = Ward(1600);
        var temperature = hot.GetInstanceParameters(ward).First(parameter => parameter.Definition == MepSystemParameters.FlowTemperature);
        Assert.Equal(60.0, temperature.Value);
        Assert.False(temperature.TrySet(30.0));
        Assert.True(temperature.TrySet(65.0));
        Assert.Equal(65, hot.FlowTemperature);

        // Not a healthcare building: none of it asked.
        ward.ProjectInformation.BuildingType = "Office";
        Assert.Empty(SafeWater.Problems(ward));
    }

    [Fact]
    public void ShowersHaveTheirMixingValveSinksNoneSpursAreShortAndEachOutletCanBeShutOff()
    {
        // A shower 5 m up the plan with no mixing valve, nothing with a servicing valve.
        var (document, _, _, toShower, _, _, shower, basin, sink) = Ward(5000);
        Assert.True(toShower.Length > 3000);
        Assert.Equal(new[]
        {
            $"its hot water spur, the pipework to it alone, is {Units.Metres(toShower.Length, "0.0")} - {Htm} (12.5) keeps the spur from the circulating pipework or cold water main to an outlet within 3 m, insulated, against water standing in it",
            $"no thermostatic mixing valve on its hot water - {Htm} (10.59, Table 2) asks a type 3 TMV at a shower, set to 41°C, at a bath, 44°C - 46°C for assisted bathing - and at a bidet, 38°C; here 41°C",
            $"no servicing valve on the hot water pipework to it alone - {Htm} (10.56) fits service isolation valves on all pipework before sanitary tapware and WCs, for servicing, repair and replacement"
        }, Said(document, shower));
        Assert.All(new[] { basin, sink }, outlet => Assert.Equal($"no servicing valve on the hot water pipework to it alone - {Htm} (10.56) fits service isolation valves on all pipework before sanitary tapware and WCs, for servicing, repair and replacement", Assert.Single(Said(document, outlet))));

        // The shower 1.6 m up, its supply within 3 m of the tee; a servicing valve on each branch and a mixing valve half a metre from the shower: met.
        (document, var hot, var main, toShower, var toBasin, var toSink, shower, basin, sink) = Ward(1600);
        Assert.True(toShower.Length is > 2000 and < 3000);
        foreach (var branch in new[] { toShower, toBasin, toSink }) Valve(document, branch, 200, ValveKind.Servicing);
        var mixing = Valve(document, toShower, toShower.Length - 500, ValveKind.ThermostaticMixing);
        Assert.All(new Element[] { shower, basin, sink, hot }, element => Assert.Empty(Said(document, element)));

        // The mixing valve back at the tee, more than 2 m of blended water; one on the sink's branch, a sink not for washing hands; the water
        // stored at 50°C.
        mixing.Along = 0;
        Valve(document, toSink, toSink.Length - 300, ValveKind.ThermostaticMixing);
        hot.FlowTemperature = 50;
        Assert.Equal($"its thermostatic mixing valve is {Units.Metres(toShower.Length, "0.0")} back along its pipework - {Htm} (10.48) keeps blended water within 2 m of the mixing valve, the valve as close to the outlet as it can be, and no central blending", Assert.Single(Said(document, shower)));
        Assert.Equal($"a thermostatic mixing valve is on its hot water - {Htm} (Table 2) asks none at an outlet not for washing hands, a sink in a kitchen, dirty utility or cleaners' room, its water as hot as the heater gives it, with a warning sign", Assert.Single(Said(document, sink)));
        Assert.Equal($"its hot water leaves the heater at 50°C - {Htm} (10.17, 10.5) asks 60°C at least out of a calorifier or water heater, and 55°C on the flow and return to every outlet, against Legionella", Assert.Single(Said(document, hot)));
        Assert.Contains(MepSystems.ProblemsOf(document, hot), problem => problem.Text.StartsWith("its hot water leaves the heater at 50°C"));
        Assert.Empty(Said(document, basin));
        Assert.NotNull(main);
    }

    [Fact]
    public void AMixingValveAndAStoredTemperatureAreSavedAndTheValveSentOutAsAnIfcMixingValve()
    {
        var (document, hot, _, toShower, _, _, _, _, _) = Ward(1600);
        var mixing = Valve(document, toShower, toShower.Length - 500, ValveKind.ThermostaticMixing);
        hot.FlowTemperature = 65;

        var opened = ProjectFile.FromJson(ProjectFile.ToJson(document));
        Assert.Equal(ValveKind.ThermostaticMixing, opened.Find<PipeValve>(mixing.Id)!.Kind);
        Assert.Equal(65, opened.Find<MepSystem>(hot.Id)!.FlowTemperature);

        using var model = IfcExport.Build(document);
        var valve = Assert.Single(model.Instances.OfType<IIfcValve>(), each => each.Name.ToString()!.StartsWith("Thermostatic mixing valve "));
        Assert.Equal(IfcValveTypeEnum.MIXING, valve.PredefinedType);
    }

    [Fact]
    public void ASpurIsTheOutletsOwnBranchNotTheLargerMainItHangsFrom()
    {
        // A cylinder's 22 mm main 4 m along to a tee, a 15 mm branch down from it to a basin - all of it serving the basin alone: its spur is
        // the branch, the main the distribution pipework.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Hospital";
        var cylinder = Put(document, "Hot Water Cylinder - Unvented 210 l", 0, 0);
        var basin = Put(document, "Basin - Clinical Wash-Hand 500, No Plug or Overflow", 4000, 1000);
        var (hot, refusal) = MepSystems.Make(document, SystemKind.HotWater, new[] { cylinder, basin });
        Assert.True(hot is not null, refusal);
        document.Add(hot!);
        var tee = new Point3D(4000, 0, 2400);
        var main = Run(document, Hot(document, cylinder), tee, hot!);
        main.Diameter = 22;
        var branch = Run(document, tee, Hot(document, basin), hot!);
        Valve(document, branch, 100, ValveKind.Servicing);
        Assert.True(branch.Length < 3000 && main.Length + branch.Length > 3000);
        Assert.Empty(Said(document, basin));

        // The main drawn at 15 mm too, the basin's own bore: all of it its spur.
        main.Diameter = 15;
        Assert.Equal($"its hot water spur, the pipework to it alone, is {Units.Metres(main.Length + branch.Length, "0.0")} - {Htm} (12.5) keeps the spur from the circulating pipework or cold water main to an outlet within 3 m, insulated, against water standing in it",
            Assert.Single(Said(document, basin)));
    }
}
