using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.Infrastructure.Serialization;
using BIMDesigner.UI.Export;
using Xbim.Ifc4.HvacDomain;
using Xunit.Abstractions;

namespace BIMDesigner.Tests;

/// <summary>
/// Homes on a heat network (round 258): SAP's worksheet for one (9b to 13b) - the heat the home needs by Table 4c(3)'s factor and the distribution
/// loss factor, priced as generated and burnt at its plant's efficiency, 1% more as pumping - a heat interface unit's loss, the notional home on a
/// network or not by its kind, Approved Document L's 4.4 and 5.31, and a network read off the model.
/// </summary>
[Collection("Wpf")]
public class SapHeatNetworkTests
{
    private readonly ITestOutputHelper _output;

    public SapHeatNetworkTests(ITestOutputHelper output) => _output = output;

    private static double Box(SapResult result, string box) => result.Lines.Single(line => line.Box == box).Value;

    private void Say(SapResult result) => _output.WriteLine(string.Join("\n", result.Lines.Select(line => $"({line.Box}) {line.What}: {line.Value:0.####} {line.Unit}")));

    /// <summary>The 90 m² house on a communal network from gas boilers at 80%, its distribution loss factor 2.0, its hot water through a heat interface unit.</summary>
    private static SapDwelling Networked(SapHeatNetwork? network = null) => SapTests.House() with
    {
        Heating = new SapHeating(SapHeatSource.HeatNetwork, "Heat network") { ControlType = 3, Controls = "Charging linked to use, programmer and TRVs" },
        HotWater = new SapHotWater(SapWaterHeater.HeatNetwork, 0),
        Network = network ?? new SapHeatNetwork("Boiler house") { InterfaceLoss = 1.44 }
    };

    [Fact]
    public void ANetworksHeatIsWhatTheHomeNeedsByItsFactorsPricedAsGeneratedAndBurntAtItsPlantsEfficiency()
    {
        var home = Networked();
        var result = SapCalculation.Run(home, SapPurpose.Rating);
        Say(result);

        // (307) = (98) x (305) x (306), (310) = (64) x (305a) x (306): charged by use, 1.0; not to the Code of Practice, 2.0. (313): 1% of both as pumping.
        var (space, water) = (Box(result, "307"), Box(result, "310"));
        Assert.Equal(result.SpaceHeating * 1.0 * 2.0, space, 6);
        Assert.Equal(Box(result, "64") * 1.0 * 2.0, water, 6);
        Assert.Equal(0.01 * (space + water), Box(result, "313"), 6);

        // The heat interface unit's 1.44 kWh a day (4.3), and its primary pipes' 14 x (0.0091 x 3 + 0.0263) = 0.7504 a day (Table 3); no circulation pump of its own.
        Assert.Equal(1.44 * 365, Box(result, "57"), 6);
        Assert.Equal(0.7504 * 365, Box(result, "59"), 6);
        Assert.Equal(0, Box(result, "230c"));

        // Its cost: the heat at 4.44p a kWh generated, the fans and lights at electricity's price, and the network's £92 standing charge, no gas one.
        var electric = result.PumpsAndFans + result.Lighting;
        Assert.Equal((space + water) * 4.44 / 100 + electric * SapFuel.Electricity.Price / 100 + 92, result.Cost, 6);
        Assert.Equal(result.Cost, Box(result, "355"), 6);

        // Its emissions and primary energy: the gas burnt, the heat over 80%, at 0.214 and 1.12; its pumping as electricity.
        var networkEmissions = (space + water) * 100 / 80 * 0.214 + 0.01 * (space + water) * SapFuel.Electricity.Emissions;
        Assert.Equal(networkEmissions, Box(result, "373"), 6);
        Assert.Equal(networkEmissions + electric * SapFuel.Electricity.Emissions, result.Emissions, 6);
        Assert.Equal(networkEmissions / (space + water), Box(result, "386"), 6);
        Assert.Equal((space + water) * 100 / 80 * 1.12 + 0.01 * (space + water) * SapFuel.Electricity.PrimaryEnergy + electric * SapFuel.Electricity.PrimaryEnergy, result.PrimaryEnergy, 6);
        Assert.DoesNotContain(result.Lines, line => line.Box is "255" or "272" or "286" or "211" or "219");

        // Flat rate charging, a programmer and room thermostat: 1.05 on both (Table 4c(3)); the design's own loss factor, 1.3.
        var flat = SapCalculation.Run(home with { Network = home.Network! with { SpaceFactor = 1.05, WaterFactor = 1.05, LossFactor = 1.3 } }, SapPurpose.Rating);
        Assert.Equal(flat.SpaceHeating * 1.05 * 1.3, Box(flat, "307"), 6);
        Assert.Equal(Box(flat, "64") * 1.05 * 1.3, Box(flat, "310"), 6);

        // Neither unit nor cylinder known: a 110-litre cylinder's 1.72 x 0.60 a day (4.3c). Both: both lost - the cylinder's 1.2 declared by Table 2b's 0.60.
        var unknown = SapCalculation.Run(home with { Network = home.Network! with { InterfaceLoss = null } }, SapPurpose.Rating);
        Assert.Equal(1.032 * 365, Box(unknown, "57"), 6);
        var both = SapCalculation.Run(home with { HotWater = new SapHotWater(SapWaterHeater.HeatNetwork, 150) { DeclaredLoss = 1.2 } }, SapPurpose.Rating);
        Assert.Equal((1.2 * 0.6 + 1.44) * 365, Box(both, "57"), 6);

        // A heat pump at 300%: 0.086 and 1.969 a kWh of electricity.
        var pumped = SapCalculation.Run(home with { Network = home.Network! with { Sources = new[] { new SapNetworkSource(SapNetworkPlant.HeatPump, 1, 300) } } }, SapPurpose.Rating);
        var heat = Box(pumped, "307") + Box(pumped, "310");
        Assert.Equal(heat * 100 / 300 * 0.086 + 0.01 * heat * SapFuel.Electricity.Emissions, Box(pumped, "373"), 6);
    }

    [Fact]
    public void ANetworkGivingOnlyTheHotWaterHalvesItsStandingCharge()
    {
        // The house heated by its own heat pump; its hot water from the network.
        var home = Networked() with { Heating = SapTests.House().Heating };
        var result = SapCalculation.Run(home, SapPurpose.Rating);
        Say(result);
        Assert.DoesNotContain(result.Lines, line => line.Box == "307");
        var water = Box(result, "310");
        Assert.Equal(Box(result, "64") * 2.0, water, 6);
        Assert.Equal((result.SpaceFuel + result.PumpsAndFans + result.Lighting) * SapFuel.Electricity.Price / 100 + water * 4.44 / 100 + 46, result.Cost, 6);
        Assert.Contains(result.Lines, line => line.Box == "211");
        Assert.DoesNotContain(result.Lines, line => line.Box == "219");
    }

    [Fact]
    public void TheNotionalHomeIsOnACommunalNetworkOrASleevedOneButNotAnUnsleevedDistrictOne()
    {
        // Communal (R1): a heat pump at 300%, a loss factor of 1.15, the PCDB's heat interface unit, no cylinder, no shower heat recovery; charging linked
        // to use, a programmer and TRVs - type 3, 1.0 on both.
        var notional = FutureHomesStandard.Notional(Networked());
        Assert.Equal(SapHeatSource.HeatNetwork, notional.Heating.Source);
        var network = notional.Network!;
        Assert.Equal((SapNetworkPlant.HeatPump, 300.0, 1.15, (double?)1.44), (network.Sources[0].Plant, network.Sources[0].Efficiency, network.LossFactor, network.InterfaceLoss));
        Assert.Equal((3, 1.0, 1.0, true), (notional.Heating.ControlType, network.SpaceFactor, network.WaterFactor, network.ChargedByUse));
        Assert.Equal((SapWaterHeater.HeatNetwork, 0.0, 0.0), (notional.HotWater.Heater, notional.HotWater.CylinderVolume, notional.WasteWaterRecovery));
        var target = SapCalculation.Run(notional, SapPurpose.Compliance);
        var heat = Box(target, "307") + Box(target, "310");
        Assert.Equal(target.SpaceHeating * 1.15, Box(target, "307"), 6);
        Assert.Equal(heat * 100 / 300 * 0.086 + 0.01 * heat * SapFuel.Electricity.Emissions, Box(target, "373"), 6);

        // Open plan, one storey: a programmer and room thermostat - type 2, 1.05 on the space heating.
        var open = FutureHomesStandard.Notional(Networked() with { Storeys = 1, LivingArea = 80 });
        Assert.Equal((2, 1.05, 1.0), (open.Heating.ControlType, open.Network!.SpaceFactor, open.Network.WaterFactor));

        // A district network not sleeved: as if not on it - the air source heat pump at 250%, its cylinder sized to the demand.
        var district = FutureHomesStandard.Notional(Networked(new SapHeatNetwork("City network") { District = true }));
        Assert.Equal((SapHeatSource.HeatPump, 250.0, SapWaterHeater.MainSystem), (district.Heating.Source, district.Heating.SpaceEfficiency, district.HotWater.Heater));
        Assert.Null(district.Network);
        Assert.True(district.HotWater.CylinderVolume > 0);

        // Sleeved (AD L 1.8, 1.9): on the same network, its plant and its loss factor.
        var sleeved = FutureHomesStandard.Notional(Networked(new SapHeatNetwork("City network")
        {
            District = true, Sleeved = true, LossFactor = 1.5, Sources = new[] { new SapNetworkSource(SapNetworkPlant.GasBoilers, 1, 85) }
        }));
        Assert.Equal((SapNetworkPlant.GasBoilers, 85.0, 1.5), (sleeved.Network!.Sources[0].Plant, sleeved.Network.Sources[0].Efficiency, sleeved.Network.LossFactor));

        // A home not on one: its notional not on one either.
        Assert.Null(FutureHomesStandard.Notional(SapTests.House()).Network);
    }

    [Fact]
    public void ADistrictNetworkPassesFourFourAndACommunalOneByItsFuelAndSixHomesOrMoreWantAHeatMeterEach()
    {
        List<FhsCheck> Checks(SapHeatNetwork network) => FutureHomesStandard.Assess(new SapModel(Networked(network), Array.Empty<string>())).Checks.ToList();
        FhsCheck Fuel(SapHeatNetwork network) => Checks(network).Single(check => check.Requirement.StartsWith("Heating and hot water fuel", StringComparison.Ordinal));

        // Communal from gas boilers: 0.214 over 0.086. From a heat pump: 0.086 and 1.969, within. District: 4.4(b), whatever it burns.
        var gas = Fuel(new SapHeatNetwork("Boiler house"));
        _output.WriteLine(gas.Detail);
        Assert.False(gas.Met);
        Assert.Contains("0.214 kgCO2e/kWh", gas.Detail);
        Assert.True(Fuel(new SapHeatNetwork("Plant room") { Sources = new[] { new SapNetworkSource(SapNetworkPlant.HeatPump, 1, 300) } }).Met);
        Assert.True(Fuel(new SapHeatNetwork("City network") { District = true }).Met);

        // 5.31: asked of a network to six homes or more (5.25) - met charged by use, on a meter in each home; not at a flat rate. Not asked for five.
        bool? Meters(SapHeatNetwork network) => Checks(network).SingleOrDefault(check => check.Requirement == "Heat meters (5.31)")?.Met;
        Assert.Null(Meters(new SapHeatNetwork("Boiler house") { Homes = 5 }));
        Assert.True(Meters(new SapHeatNetwork("Boiler house") { Homes = 6 }));
        Assert.False(Meters(new SapHeatNetwork("Boiler house") { Homes = 6, ChargedByUse = false }));
        Assert.False(Meters(new SapHeatNetwork("City network") { District = true, ChargedByUse = false }));
    }

    /// <summary>Four flats, two a storey either side of a stair, a gas boiler in a plant room outside feeding a zone with a radiator and a heat interface unit in each.</summary>
    private static (BimDocument Document, MepSystem Zone, List<Component> Radiators, List<Component> Units) Block()
    {
        var (document, _) = SapFlatsTests.Block();
        var boiler = VentilationTests.Put(document, "Boiler - Gas System", 5125, -2500);
        var radiators = new List<Component>();
        var units = new List<Component>();
        foreach (var level in new[] { document.Levels[0].Id, document.Levels[1].Id })
            foreach (var x in new[] { 2000.0, 8250.0 })
            {
                var radiator = VentilationTests.Put(document, "Radiator - 600 x 1000", x, 400);
                var unit = VentilationTests.Put(document, "Heat Interface Unit - Instantaneous Hot Water", x, 4600);
                radiator.LevelId = unit.LevelId = level;
                radiators.Add(radiator);
                units.Add(unit);
            }

        var (zone, refusal) = MepSystems.Make(document, SystemKind.Heating, radiators.Concat(units).ToList());
        Assert.True(zone is not null, refusal);
        document.Add(zone!);
        zone!.SourceId = boiler.Id;
        return (document, zone, radiators, units);
    }

    [Fact]
    public void AZoneFeedingRadiatorsInSeveralFlatsIsAHeatNetworkAndItsHeatInterfaceUnitsGiveTheHotWater()
    {
        var (document, zone, radiators, _) = Block();
        var block = SapSurvey.Block(document);
        foreach (var model in block.Homes) _output.WriteLine($"== {model.Name}: {model.Home.Heating.Name}, {model.Home.Heating.Controls}\n   - {string.Join("\n   - ", model.Notes)}");
        Assert.Equal(4, block.Homes.Count);
        foreach (var model in block.Homes)
        {
            var home = model.Home;
            var network = home.Network!;
            Assert.Equal((SapHeatSource.HeatNetwork, SapWaterHeater.HeatNetwork), (home.Heating.Source, home.HotWater.Heater));
            Assert.Equal((4, SapNetworkPlant.GasBoilers, 80.0, 2.0, (double?)1.44), (network.Homes, network.Sources[0].Plant, network.Sources[0].Efficiency, network.LossFactor, network.InterfaceLoss));

            // No room thermostat: Table 4e's flat rate programmer, no room thermostat - type 1, 0.3 warmer, 1.10 on the heat - said; the hot water's charged by use, 1.0.
            Assert.Equal((1, 0.3, 1.10, 1.0), (home.Heating.ControlType, home.Heating.TemperatureAdjustment, network.SpaceFactor, network.WaterFactor));
            Assert.Contains(model.Notes, note => note.Contains("wants a room thermostat"));
            Assert.Contains(model.Notes, note => note.Contains("Boiler - Gas System serves 4 homes: a communal heat network"));
            Assert.Contains(model.Notes, note => note.Contains("the PCDB's default for a heat interface unit, 1.44 kWh/day"));
            Assert.DoesNotContain(model.Notes, note => note.Contains("taken as this home's own"));
        }

        // A thermostat in Flat 1, beside its radiator: a room thermostat and TRVs, charged by use - type 3, 1.0.
        var thermostat = VentilationTests.Put(document, "Room Thermostat", 1000, 2500);
        var one = SapSurvey.Block(document).Homes.Single(home => home.Name == "Flat 1").Home;
        Assert.Equal((3, 0.0, 1.0), (one.Heating.ControlType, one.Heating.TemperatureAdjustment, one.Network!.SpaceFactor));
        Assert.StartsWith("Charging linked to use, room thermostat and TRVs", one.Heating.Controls, StringComparison.Ordinal);

        // At a flat rate: type 2, 1.05 on both.
        var settings = document.ProjectInformation.Energy;
        settings.NetworkChargedByUse = false;
        one = SapSurvey.Block(document).Homes.Single(home => home.Name == "Flat 1").Home;
        Assert.Equal((2, 1.05, 1.05, false), (one.Heating.ControlType, one.Network!.SpaceFactor, one.Network.WaterFactor, one.Network.ChargedByUse));
        settings.NetworkChargedByUse = true;

        // Its distribution loss factor as set: to the Code of Practice, 1.5; the design's own, 1.25; one shared by two homes, not so for four - 2.0, and said.
        double Factor() => SapSurvey.Block(document).Homes[0].Home.Network!.LossFactor;
        settings.NetworkLosses = NetworkLosses.CodeOfPractice;
        Assert.Equal(1.5, Factor());
        (settings.NetworkLosses, settings.NetworkLossFactor) = (NetworkLosses.Design, 1.25);
        Assert.Equal(1.25, Factor());
        settings.NetworkLosses = NetworkLosses.TwoHomes;
        Assert.Equal(2.0, Factor());
        Assert.Contains(SapSurvey.Block(document).Homes[0].Notes, note => note.Contains("set as one system shared by two homes, but it serves 4"));
        settings.NetworkLosses = NetworkLosses.NotToCodeOfPractice;

        // A district network: the notional home as if not on it, and 4.4 met though it burns gas.
        settings.NetworkKind = HeatNetworkKind.District;
        var building = FutureHomesStandard.Building(document);
        Assert.All(building.Homes, home => Assert.True(home.Model.Home.Network!.District));
        Assert.All(building.Homes, home => Assert.Equal(SapHeatSource.HeatPump, home.Notional.Heating.Source));
        Assert.All(building.Homes, home => Assert.True(home.Checks.Single(check => check.Requirement.StartsWith("Heating and hot water fuel", StringComparison.Ordinal)).Met));
        settings.NetworkKind = HeatNetworkKind.Communal;

        // The radiators taken off it: each flat heated by electric heaters of its own, the network giving it only the hot water.
        foreach (var radiator in radiators) zone.Members.Remove(radiator.Id);
        foreach (var model in SapSurvey.Block(document).Homes)
        {
            Assert.Equal((SapHeatSource.DirectElectric, SapWaterHeater.HeatNetwork, 4), (model.Home.Heating.Source, model.Home.HotWater.Heater, model.Home.Network!.Homes));
            Assert.False(model.Home.Heating.Source == SapHeatSource.HeatNetwork);
        }
    }

    [Fact]
    public void ACylinderServingSeveralFlatsIsANetworksStoreAndTheReportSaysWhatTheNetworkIs()
    {
        // A cylinder in the stair feeding a shower in Flats 1 and 2; nothing heating it drawn.
        var (document, _) = SapFlatsTests.Block();
        var cylinder = VentilationTests.Put(document, "Hot Water Cylinder - Unvented 210 l", 5125, 2500);
        var showers = new[] { VentilationTests.Put(document, "Shower Enclosure - Corner 900 x 900", 1000, 4200), VentilationTests.Put(document, "Shower Enclosure - Corner 900 x 900", 9250, 4200) };
        var (hot, refusal) = MepSystems.Make(document, SystemKind.HotWater, showers);
        Assert.True(hot is not null, refusal);
        document.Add(hot!);
        hot!.SourceId = cylinder.Id;
        var flat = SapSurvey.Block(document).Homes.Single(home => home.Name == "Flat 1");
        foreach (var note in flat.Notes) _output.WriteLine(note);
        Assert.Equal((SapWaterHeater.HeatNetwork, 0.0, (double?)null, 2), (flat.Home.HotWater.Heater, flat.Home.HotWater.CylinderVolume, flat.Home.Network!.InterfaceLoss, flat.Home.Network.Homes));
        Assert.Contains(flat.Notes, note => note.Contains("Hot Water Cylinder - Unvented 210 l serves 2 homes: their hot water is a heat network's"));
        Assert.Contains(flat.Notes, note => note.Contains("What heats the heat network is not drawn"));
        Assert.Equal(1.032 * 365, Box(SapCalculation.Run(flat.Home, SapPurpose.Rating), "57"), 6);

        // The network's flats in the report: what the network is, and its worksheet.
        var (networked, _, _, _) = Block();
        var all = string.Join(" ", EnergyReportTests.OnUiThread(() => EnergyReport.Build(networked, "1", new DateTime(2026, 12, 24))!.Drawings().Select(EnergyReportTests.Words).ToList()));
        foreach (var said in new[] { "a communal heat network: its heat from gas boilers at 80%; distribution loss factor 2.00, charging factor 1.10",
                     "From the heat network, through a heat interface unit losing 1.44 kWh a day", "Heat required from the network for space heating" })
            Assert.True(all.Contains(EnergyReportTests.Bare(said), StringComparison.Ordinal), said);
        Assert.DoesNotContain(EnergyReportTests.Bare("Heat meters (5.31)"), all);
    }

    [Fact]
    public void TheNetworksSettingsAndAHeatInterfaceUnitsLossAreKeptAndItIsExportedAsAHeatExchanger()
    {
        var (document, _, _, units) = Block();
        var settings = document.ProjectInformation.Energy;
        (settings.NetworkKind, settings.NetworkLosses, settings.NetworkLossFactor, settings.NetworkChargedByUse) = (HeatNetworkKind.DistrictSleeved, NetworkLosses.Design, 1.3, false);
        var type = document.FindType<ComponentType>(units[0].TypeId)!;
        type.StandingLoss = 0.9;

        var kept = ProjectFile.FromJson(ProjectFile.ToJson(document));
        var energy = kept.ProjectInformation.Energy;
        Assert.Equal((HeatNetworkKind.DistrictSleeved, NetworkLosses.Design, 1.3, false), (energy.NetworkKind, energy.NetworkLosses, energy.NetworkLossFactor, energy.NetworkChargedByUse));
        Assert.Equal(0.9, kept.TypesOf<ComponentType>().Single(each => each.Name == type.Name).StandingLoss);
        Assert.Equal(0.9, SapSurvey.Block(kept).Homes[0].Home.Network!.InterfaceLoss);

        // Left as they come, nothing written; read back the same.
        var plain = ProjectFile.FromJson(ProjectFile.ToJson(BimDocument.CreateDefault())).ProjectInformation.Energy;
        Assert.Equal((HeatNetworkKind.Communal, NetworkLosses.NotToCodeOfPractice, 1.5, true), (plain.NetworkKind, plain.NetworkLosses, plain.NetworkLossFactor, plain.NetworkChargedByUse));

        using var model = IfcExport.Build(document);
        Assert.Equal(4, model.Instances.OfType<IfcHeatExchanger>().Count(item => item.PredefinedType == Xbim.Ifc4.Interfaces.IfcHeatExchangerTypeEnum.PLATE));
    }
}
