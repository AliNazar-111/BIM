using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.UI.Export;
using static BIMDesigner.Tests.HeatLossBeyondTests;

namespace BIMDesigner.Tests;

/// <summary>
/// SAP worked home by home (round 249): each flat, house of a terrace or flat over a shop with its own rooms, surfaces, junctions, services and part of
/// the solar arrays; what is between it and the rest of the building; and the building's averages and its solar electricity.
/// </summary>
[Collection("Wpf")]
public class SapFlatsTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public SapFlatsTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private void Say(SapBlock block)
    {
        _output.WriteLine($"{block.TotalArea:0.00} m2 over {block.Storeys} storeys; {string.Join(" / ", block.Notes)}");
        foreach (var model in block.Homes)
        {
            var home = model.Home;
            _output.WriteLine($"== {model.Name}: {home.FloorArea:0.00} m2, {home.Volume:0.00} m3, storeys {home.Storeys}, flat {home.Flat}, block {home.BlockStoreys}, sheltered {home.ShelteredSides}, {home.Heating.Name}, pv {string.Join("+", home.Photovoltaics.Select(array => $"{array.PeakPower:0.000}"))}");
            foreach (var element in home.Elements) _output.WriteLine($"   {element.Kind} {element.Name}: {element.Area:0.000} at {element.U:0.0000}");
            foreach (var junction in home.Junctions) _output.WriteLine($"   {junction.Code} {junction.Length:0.000} at {junction.Psi:0.00}{junction.Counted}");
            foreach (var note in model.Notes) _output.WriteLine($"   - {note}");
        }
    }

    private static double Along(SapDwelling home, string code, int dwellings = 1, double shelter = 1) =>
        home.Junctions.Where(junction => junction.Code == code && junction.Dwellings == dwellings && Math.Abs(junction.Shelter - shelter) < 1e-9).Sum(junction => junction.Length);

    private static double All(SapDwelling home, string code) => home.Junctions.Where(junction => junction.Code == code).Sum(junction => junction.Length);

    /// <summary>
    /// Two storeys of two flats, 4 m by 5 m each of one room, with a stair 2 m wide between them - nobody heats it - under a flat roof. The flats' walls to
    /// the stair are partitions of 125 mm.
    /// </summary>
    internal static (BimDocument Document, Roof Roof) Block()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Flats";
        document.ProjectInformation.Energy.ShelteredSides = 0;
        var half = Outside(document).Structure.TotalWidth / 2;
        var flat = 0;
        foreach (var level in new[] { document.Levels[0].Id, document.Levels[1].Id })
        {
            Shell(document, level, 10250, 5000);
            foreach (var x in new[] { 4062.5, 6187.5 }) Put(document, Partition(document), level, x, -half, x, 5000 + half);
            Name(document, level, 2000, 2500, "Living Room", $"Flat {++flat}");
            Name(document, level, 5125, 2500, "Stair");
            Name(document, level, 8250, 2500, "Living Room", $"Flat {++flat}");
        }

        return (document, Flat(document, document.Levels[1].Id, 10250, 5000, 3000));
    }

    [Fact]
    public void EachFlatOfABlockIsRatedByItselfWithWhatIsRoundItAsSapTakesIt()
    {
        var (document, _) = Block();
        var energy = document.ProjectInformation.Energy;
        energy.Bridging = ThermalBridging.Defaults;
        var block = SapSurvey.Block(document);
        Say(block);
        Assert.Equal(new[] { "Flat 1", "Flat 2", "Flat 3", "Flat 4" }, block.Homes.Select(home => home.Name));
        Assert.All(block.Homes, home => Assert.Equal((20.0, 1, 2, true, true), (Math.Round(home.Home.FloorArea, 6), home.Home.Storeys, home.Home.BlockStoreys, home.Home.Flat, home.Block)));

        // Its walls to its ceiling, not to the floor above, though another flat is there: 13 m to outside, 5 m to the stair - that less 2.5 m²K/W, the wall across the stair being another flat's.
        var (lower, upper) = (block.Homes[0].Home, block.Homes[2].Home);
        var height = lower.Volume / 20;
        var slab = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Structure.TotalWidth / 1000;
        Assert.Equal((document.Levels[1].Elevation - document.Levels[0].Elevation) / 1000 - slab, height, 3);
        var walls = lower.Elements.Where(element => element.Kind == SapSurface.Wall).ToList();
        var outside = Thermal.UValue(document, Outside(document).Structure)!.Value;
        var inside = Thermal.UValue(document, Partition(document).Structure)!.Value;
        Assert.Equal(13 * height, walls.Where(wall => Math.Abs(wall.U - outside) < 1e-9).Sum(wall => wall.Area), 3);
        var sheltered = Assert.Single(walls, wall => wall.Name.Contains("Stair"));
        Assert.Equal(5 * height, sheltered.Area, 3);
        Assert.InRange(sheltered.U, 0.2, 1 / 2.5);
        Assert.Equal(2.5 + 1 / inside, 1 / sheltered.U, 1);
        Assert.Contains(block.Homes[0].Notes, note => note.Contains("Stair") && note.Contains("not heated") && note.Contains("2.5 m²K/W"));

        // Nothing lost between the flats: the lower one's ceiling and the upper one's floor are in neither, nor a party wall.
        Assert.Equal(20, lower.Elements.Where(element => element.Kind == SapSurface.Floor).Sum(element => element.Area), 6);
        Assert.DoesNotContain(lower.Elements, element => element.Kind == SapSurface.Roof);
        Assert.Equal(20, upper.Elements.Where(element => element.Kind == SapSurface.Roof).Sum(element => element.Area), 6);
        Assert.DoesNotContain(upper.Elements, element => element.Kind == SapSurface.Floor);

        // Its junctions: the ground floor's its own, the floor between two flats half in each, and what is to the stair at 0.71 of its ψ (Figure 2.3).
        Assert.Equal((13.0, 5.0), (Math.Round(Along(lower, "E5"), 6), Math.Round(Along(lower, "E5", 1, 0.71), 6)));
        Assert.Equal((13.0, 5.0), (Math.Round(Along(lower, "E7", 2), 6), Math.Round(Along(lower, "E7", 2, 0.71), 6)));
        Assert.Equal((13.0, 5.0), (Math.Round(Along(upper, "E7", 2), 6), Math.Round(Along(upper, "E7", 2, 0.71), 6)));
        Assert.Equal((13.0, 5.0), (Math.Round(Along(upper, "E14"), 6), Math.Round(Along(upper, "E14", 1, 0.71), 6)));
        Assert.Equal((0.0, 0.0, 0.0), (All(upper, "E5"), All(lower, "E14"), All(lower, "E6")));
        Assert.Equal(4 * height, All(lower, "E16"), 3);
        Assert.Equal((13 + 5 * 0.71) * 0.32 + (13 + 5 * 0.71) * 0.28 / 2 + 4 * height * 0.18, lower.Junctions.Sum(junction => junction.Loss), 3);

        // At Table R2's ψ, each home's own, the floor between the flats is not halved; and so for the notional flat either way.
        energy.Bridging = ThermalBridging.ReferenceDetails;
        var referenced = SapSurvey.Block(document).Homes[0].Home;
        Assert.Equal((13.0, 0.0), (Math.Round(Along(referenced, "E7"), 6), Along(referenced, "E7", 2)));
        Assert.Equal(referenced.Junctions.Sum(junction => junction.Loss), FutureHomesStandard.Notional(lower).Junctions.Sum(junction => junction.Loss), 6);

        // One of its four sides is against the stair all the way across: sheltered (2.6).
        Assert.All(block.Homes, home => Assert.Equal(1, home.Home.ShelteredSides));
        energy.ShelteredSides = 3;
        Assert.Equal(3, SapSurvey.Block(document).Homes[0].Home.ShelteredSides);
    }

    [Fact]
    public void ACommonPartWithItsOwnHeaterIsAPartyWallAndACorridorsShelterGoesByWhatIsRoundIt()
    {
        // The stair on the ground floor with a radiator in it: heated as the flats are, the wall to it a party wall and the junctions there not shared with another home.
        var (document, _) = Block();
        document.ProjectInformation.Energy.Bridging = ThermalBridging.Defaults;
        VentilationTests.Put(document, "Radiator - 600 x 1000", 5125, 400);
        var home = SapSurvey.Block(document).Homes[0].Home;
        var height = home.Volume / 20;
        Assert.DoesNotContain(home.Elements, element => element.Kind == SapSurface.Wall && element.Name.Contains("Stair"));
        Assert.Equal(5 * height, home.Elements.Where(element => element.Kind == SapSurface.PartyWall).Sum(element => element.Area), 3);
        Assert.Equal(0, All(home, "E5") - 13, 6);
        Assert.Equal(5, Along(home, "P1"), 6);
        Assert.Equal(2 * height, Along(home, "E18"), 3);

        // Three storeys of one flat with a corridor 1.5 m wide along it, its far wall outside: 0.5 m²K/W on the ground and the top, 0.6 between two others (Table 3.3).
        var corridors = BimDocument.CreateDefault();
        corridors.ProjectInformation.BuildingType = "Flats";
        while (corridors.Levels.Count() < 3) corridors.AddLevel(new Core.Datums.Level { Name = "Second Floor", Elevation = 2 * corridors.Levels[1].Elevation });
        var levels = corridors.Levels.OrderBy(level => level.Elevation).Take(3).ToList();
        var half = Outside(corridors).Structure.TotalWidth / 2;
        for (var i = 0; i < 3; i++)
        {
            Shell(corridors, levels[i].Id, 12000, 5625);
            Put(corridors, Partition(corridors), levels[i].Id, -half, 4062.5, 12000 + half, 4062.5);
            Name(corridors, levels[i].Id, 6000, 2000, "Living Room", $"Flat {i + 1}");
            Name(corridors, levels[i].Id, 6000, 4900, "Corridor");
        }

        Flat(corridors, levels[2].Id, 12000, 5625, 3000);
        var three = SapSurvey.Block(corridors);
        var u = Thermal.UValue(corridors, Partition(corridors).Structure)!.Value;
        double Beyond(int flat) => 1 / Assert.Single(three.Homes[flat].Home.Elements, element => element.Name.Contains("Corridor")).U;
        Assert.Equal(0.1, Beyond(1) - Beyond(0), 6);
        Assert.Equal(Beyond(0), Beyond(2), 6);
        Assert.InRange(Beyond(0) - 0.5, 1 / u - 0.15, 1 / u + 0.15);


        // Its front 12 m and its two sides 4 m each face outside; its back, 12 m, the corridor. The middle flat's party floors go round it twice, below and above.
        double Metres(int flat, string code, double shelter) => Math.Round(Along(three.Homes[flat].Home, code, 1, shelter), 6);
        Assert.Equal((20.0, 12.0), (Metres(0, "E5", 1), Metres(0, "E5", 0.85)));
        Assert.Equal((40.0, 24.0), (Metres(1, "E7", 1), Metres(1, "E7", 0.82)));
        Assert.All(three.Homes, each => Assert.Equal(3, each.Home.BlockStoreys));
    }

    [Fact]
    public void ASemiDetachedHousesPartyWallJunctionsAreHalfInEach()
    {
        // One room 4 m by 5 m under a flat roof, its right wall a separating one with the house next door not drawn.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "House";
        document.ProjectInformation.Energy.Bridging = ThermalBridging.Defaults;
        document.ProjectInformation.Energy.ShelteredSides = 0;
        var ground = document.Levels[0].Id;
        Shell(document, ground, 4000, 5000);
        Flat(document, ground, 4000, 5000, 3000);
        Name(document, ground, 2000, 2500, "Living Room");
        var party = document.TypesOf<WallType>().First(type => type.Separating);
        document.Walls.Single(wall => wall.Start.X > 4000 && wall.End.X > 4000).TypeId = party.Id;
        var model = SapSurvey.Of(document);
        Say(SapSurvey.Block(document));
        var home = model.Home;
        Assert.Equal((string.Empty, false, false), (model.Name, model.Block, home.Flat));
        Assert.Equal((5.0, 5.0), (Math.Round(Along(home, "P1", 2), 1), Math.Round(Along(home, "P4", 2), 1)));
        Assert.True(Along(home, "E18", 2) > 4);
        Assert.Equal((0.0, 0.0), (Along(home, "P1"), Along(home, "E18")));
        Assert.Equal(Along(home, "E18", 2) * 0.24 / 2, home.Junctions.Single(junction => junction.Code == "E18").Loss, 9);

        // The party wall runs the length of a side of it (2.6).
        Assert.Equal(1, home.ShelteredSides);
    }

    [Fact]
    public void ABlocksArraysAreSharedOutAsTheyAreWiredAndItIsHeldToL3AsOne()
    {
        // 4 kWp on the block's roof: its 10.25 m by 5 m, twice, 102.5 m²; each flat 20.
        var (document, roof) = Block();
        roof.SolarPeakPower = 4;
        var energy = document.ProjectInformation.Energy;
        energy.Battery = 10;
        var bare = FutureHomesStandard.Building(Block().Document).Homes[0];
        var building = FutureHomesStandard.Building(document);
        Say(building.Block);
        foreach (var check in building.Checks) _output.WriteLine($"{check.Met} {check.Requirement}: {check.Detail}");
        Assert.Equal((102.5, 2), (Math.Round(building.Block.TotalArea, 1), building.Block.Storeys));
        var first = building.Homes[0].Model.Home;
        Assert.Equal(4 * 20 / building.Block.TotalArea, Assert.Single(first.Photovoltaics).PeakPower, 9);
        Assert.Equal(10 * 20 / building.Block.TotalArea, first.Battery, 9);

        // Fed to the landlord: less carbon, and not a penny off the flat's bills nor a point on its rating (Appendix M1, c).
        Assert.True(building.Homes[0].DwellingEmissionRate < bare.DwellingEmissionRate);
        Assert.Equal((bare.Rating.Cost, bare.Rating.SapRating), (building.Homes[0].Rating.Cost, building.Homes[0].Rating.SapRating));
        Assert.True(building.Homes[0].Rating.EnvironmentalImpact >= bare.Rating.EnvironmentalImpact);

        // To each flat's own supply: a quarter each, off its bills too (a); straight to them all, none of it sold (b).
        energy.SolarSupply = SolarSupply.EachHome;
        var own = FutureHomesStandard.Building(document).Homes[0];
        Assert.Equal((1.0, 2.5, true), (own.Model.Home.Photovoltaics.Single().PeakPower, own.Model.Home.Battery, own.Model.Home.Export));
        Assert.True(own.Rating.Cost < bare.Rating.Cost && own.Rating.PhotovoltaicExported > 0);
        energy.SolarSupply = SolarSupply.SharedDirectly;
        var shared = FutureHomesStandard.Building(document).Homes[0];
        Assert.Equal((1.0, false, 0.0), (shared.Model.Home.Photovoltaics.Single().PeakPower, shared.Model.Home.Export, shared.Rating.PhotovoltaicExported));

        // L3 is the block's: 0.22 kWp a m² over 40% of 51.25 m² (5.74), and asked of no flat by itself; the arrays lie flat at 30° to the south.
        energy.SolarSupply = SolarSupply.Landlord;
        var peak = 0.22 * 0.4 * building.Block.TotalArea / 2;
        var wanted = 0.8 * peak * SapClimate.Annual(135, 45);
        var one = 0.8 * SapClimate.Annual(180, 30);
        Assert.All(building.Homes, home => Assert.DoesNotContain(home.Checks, check => check.Requirement.StartsWith("On-site")));
        FhsCheck Solar(double power)
        {
            roof.SolarPeakPower = power;
            return Assert.Single(FutureHomesStandard.Building(document).Checks, check => check.Requirement.Contains("L3, 5.74"));
        }

        Assert.True(Solar(wanted / one + 0.01).Met);
        Assert.False(Solar(wanted / one - 0.05).Met);

        // Wired to the flats, each one's part of its own part of that will do (5.74b): 80 m² of flats in 102.5.
        energy.SolarSupply = SolarSupply.EachHome;
        Assert.True(Solar(wanted / one * 80 / 102 + 0.02).Met);
        Assert.False(Solar(wanted / one * 80 / 103 - 0.05).Met);
        Assert.False(Solar(0).Met);

        // The notional flat's array is held to 40% of its floor over the block's storeys, over 4.5 (Table R1): 20 / 2 of it, not 20.
        Assert.Equal(0.4 * 20 / 2 / 4.5, FutureHomesStandard.Notional(own.Model.Home).Photovoltaics.Sum(array => array.PeakPower), 6);
    }

    [Fact]
    public void ABlocksFlatsMeetTheirTargetsEachOrAllOnAverageAndATerraceIsNotAveraged()
    {
        // A flat built to the notional's specification meets its targets exactly; one twice its floor with better walls is under them, and one with worse walls over.
        var plain = SapTests.House() with { Flat = true, BlockStoreys = 4 };
        SapDwelling Walls(double u) => plain with { Elements = plain.Elements.Select(element => element.Kind == SapSurface.Wall ? element with { U = u } : element).ToList() };
        SapModel Named(SapDwelling home, string name) => new(home, Array.Empty<string>()) { Name = name, Block = true };
        var array = new[] { new SapPhotovoltaic("Roof", 40, 180, 35, 1) };
        FhsBuilding Of(params SapModel[] homes) => FutureHomesStandard.Building(new SapBlock(homes, array, 400, 4, Array.Empty<string>()));

        var (better, worse) = (Named(Walls(0.12), "Flat 1"), Named(Walls(0.21), "Flat 2"));
        var building = Of(better, worse);
        foreach (var check in building.Checks) _output.WriteLine($"{check.Met} {check.Requirement}: {check.Detail}");
        var (one, two) = (building.Homes[0], building.Homes[1]);
        Assert.True(one.OnTarget && !two.OnTarget);
        Assert.Equal((one.DwellingPrimaryEnergyRate + two.DwellingPrimaryEnergyRate) / 2, building.Averages!.PrimaryEnergyRate, 9);
        Assert.Equal((one.TargetFabricEnergyEfficiency + two.TargetFabricEnergyEfficiency) / 2, building.Averages.TargetFabricEnergyEfficiency, 9);
        Assert.True(building.Averages.Met);
        Assert.Empty(building.Missed(two));
        Assert.True(building.Complies, string.Join("; ", building.Checks.Concat(building.Homes.SelectMany(home => building.Missed(home))).Where(check => !check.Met).Select(check => check.Detail)));

        // Weighted by floor area (2.7): three times as much of the worse one, and it is not enough.
        var weighed = Of(better, worse, worse with { Name = "Flat 3" }, worse with { Name = "Flat 4" });
        Assert.Equal((one.DwellingEmissionRate + 3 * two.DwellingEmissionRate) / 4, weighed.Averages!.EmissionRate, 9);
        Assert.False(weighed.Averages.Met);
        Assert.False(weighed.Complies);
        Assert.Contains(weighed.Missed(weighed.Homes[1]), check => check.Rate);

        // The rest of what is asked is asked of each: a leaky flat is not made up for by the others.
        var leaky = Of(better, better with { Name = "Flat 2", Home = better.Home with { AirPermeability = 9 } });
        Assert.False(leaky.Complies);
        Assert.Contains(leaky.Missed(leaky.Homes[1]), check => check.Requirement == "Air permeability");

        // Houses are held each to its own (1.10): the same two as houses of a terrace, no average is taken and the worse one falls short.
        SapModel House(SapModel flat) => flat with { Block = false, Home = flat.Home with { Flat = false, Photovoltaics = new[] { new SapPhotovoltaic("Roof", 5, 180, 35, 1) } } };
        var terrace = Of(House(better), House(worse));
        Assert.Null(terrace.Averages);
        Assert.Empty(terrace.Checks);
        Assert.False(terrace.Complies);
        Assert.Contains(terrace.Missed(terrace.Homes[1]), check => check.Rate);
        Assert.All(terrace.Homes, home => Assert.Contains(home.Checks, check => check.Requirement.Contains("5.73")));
    }

    [Fact]
    public void ATerracesHousesAreRatedEachWithTheArrayOverIt()
    {
        // Two houses of two storeys, 4 m and 6 m wide by 5 m, a separating wall between them, under one flat roof with 5 kWp on it.
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "House";
        document.ProjectInformation.Energy.Bridging = ThermalBridging.Defaults;
        var party = document.TypesOf<WallType>().First(type => type.Separating);
        var (half, thick) = (Outside(document).Structure.TotalWidth / 2, party.Structure.TotalWidth);
        foreach (var level in document.Levels.OrderBy(level => level.Elevation).Take(2).Select(level => level.Id).ToList())
        {
            var upstairs = level != document.Levels[0].Id;
            Shell(document, level, 10000 + thick, 5000);
            Put(document, party, level, 4000 + thick / 2, -half, 4000 + thick / 2, 5000 + half);
            Name(document, level, 2000, 2500, upstairs ? "Bedroom" : "Living Room", "House 1");
            Name(document, level, 7000 + thick, 2500, upstairs ? "Bedroom" : "Living Room", "House 2");
        }

        Flat(document, document.Levels[1].Id, 10000 + thick, 5000, 2700).SolarPeakPower = 5;
        var building = FutureHomesStandard.Building(document);
        Say(building.Block);
        var homes = building.Homes.Select(home => home.Model.Home).ToList();
        Assert.All(building.Homes, home => Assert.False(home.Model.Block || home.Model.Home.Flat));
        Assert.Equal((40.0, 60.0, 2, 2), (Math.Round(homes[0].FloorArea, 3), Math.Round(homes[1].FloorArea, 3), homes[0].Storeys, homes[1].Storeys));
        Assert.Equal((2.0, 3.0), (Math.Round(homes[0].Photovoltaics.Single().PeakPower, 2), Math.Round(homes[1].Photovoltaics.Single().PeakPower, 2)));
        Assert.All(homes, home => Assert.True(home.PhotovoltaicsCutCosts && home.Export));
        Assert.Empty(building.Checks);
        Assert.Contains(building.Block.Notes, note => note.Contains("over 2 houses"));

        // Its lower storey floor to floor, its upper to the ceiling (section 1): 5 m of party wall as high.
        var storey = document.Levels[1].Elevation / 1000;
        var upper = homes[0].Volume / 20 - storey;
        Assert.Equal((3.0, 2.7), (storey, Math.Round(upper, 6)));
        Assert.Equal(5 * (storey + upper), homes[0].Elements.Where(element => element.Kind == SapSurface.PartyWall).Sum(element => element.Area), 3);
        Assert.Equal((5.0, 5.0), (Math.Round(Along(homes[0], "P1", 2), 6), Math.Round(Along(homes[0], "P4", 2), 6)));
        Assert.Equal(13, All(homes[0], "E6"), 6);
        Assert.Equal(0, All(homes[0], "E7"));
        Assert.Equal(2 * (storey + upper), Along(homes[0], "E18", 2), 3);
    }

    [Fact]
    public void TheFlatOverAShopIsRatedAndTheShopIsNot()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Shop";
        document.ProjectInformation.Energy.Bridging = ThermalBridging.Defaults;
        var (ground, first) = (document.Levels[0].Id, document.Levels[1].Id);
        foreach (var level in new[] { ground, first }) Shell(document, level, 8000, 5000);
        Flat(document, first, 8000, 5000, 3000);
        Name(document, ground, 4000, 2500, "Sales Floor");
        var living = Name(document, first, 4000, 2500, "Living Room");
        Assert.False(Domestic.HasHomes(document));
        Assert.Empty(SapSurvey.Block(document).Homes);
        Assert.NotNull(EnergyReport.WhyNot(document));

        living.Dwelling = "Flat 1";
        var building = FutureHomesStandard.Building(document);
        Say(building.Block);
        var only = Assert.Single(building.Homes);
        Assert.Equal(("Flat 1", true, 2), (only.Name, only.Model.Home.Flat, only.Model.Home.BlockStoreys));
        Assert.Null(EnergyReport.WhyNot(document));

        // The shop is heated: nothing lost through the floor to it, and the junction round that floor the flat's alone.
        Assert.DoesNotContain(only.Model.Home.Elements, element => element.Kind == SapSurface.Floor);
        Assert.Equal(26, Along(only.Model.Home, "E7"), 6);
        Assert.Equal((80.0, 2), (Math.Round(building.Block.TotalArea, 3), building.Block.Storeys));

        // The Home User Guide is still not for a shop, and says where its flats are rated.
        Assert.Contains("do reach its flats", Domestic.NotHomes(document));

        // A care home's named suites are rooms for residential purposes, not dwellings.
        document.ProjectInformation.BuildingType = "Care Home";
        Assert.Empty(SapSurvey.Block(document).Homes);
    }

    [Fact]
    public void EachFlatHasItsOwnHeatingFansAndFittings()
    {
        // Flat 1 with a heat pump outside, its radiator on the zone it feeds; a fan and a shower in it. Nothing in the others.
        var (document, _) = Block();
        var pump = VentilationTests.Put(document, "Heat Pump - Air Source 7 kW", 2000, -1500);
        var radiator = VentilationTests.Put(document, "Radiator - 600 x 1000", 2000, 400);
        VentilationTests.Put(document, "Extract Fan - Continuous dMEV", 500, 2500);
        VentilationTests.Put(document, "Shower Enclosure - Corner 900 x 900", 1000, 4200);
        var (zone, refusal) = MepSystems.Make(document, SystemKind.Heating, new[] { radiator });
        Assert.True(zone is not null, refusal);
        document.Add(zone!);
        zone!.SourceId = pump.Id;
        var block = SapSurvey.Block(document);
        Say(block);
        var (one, two) = (block.Homes[0].Home, block.Homes[1].Home);
        Assert.Equal((SapHeatSource.HeatPump, SapVentilation.Extract, 1), (one.Heating.Source, one.Ventilation, one.Showers.Count));
        Assert.Equal((SapHeatSource.DirectElectric, SapVentilation.Natural, 0), (two.Heating.Source, two.Ventilation, two.Showers.Count));

        // Its zone taken away, which flat the pump heats is not known, and it is said; a radiator of Flat 2 put on it, and it heats two homes - a heat network (round 258).
        zone.SourceId = null;
        Assert.Contains(SapSurvey.Block(document).Homes[1].Notes, note => note.Contains("which home it heats is not known"));
        zone.SourceId = pump.Id;
        var second = VentilationTests.Put(document, "Radiator - 600 x 1000", 8250, 400);
        zone.Members.Add(second.Id);
        var shared = SapSurvey.Block(document).Homes[0];
        Assert.Contains(shared.Notes, note => note.Contains("serves 2 homes: a communal heat network"));
        Assert.Equal((SapHeatSource.HeatNetwork, SapNetworkPlant.HeatPump), (shared.Home.Heating.Source, shared.Home.Network!.Sources[0].Plant));
    }

    [Fact]
    public void TheReportOfABlockSumsItsHomesUpAndGivesEachItsChapterAndItsWorksheets()
    {
        var (document, roof) = Block();
        roof.SolarPeakPower = 4;
        document.ProjectInformation.Name = "Mill Court";
        document.ProjectInformation.Energy.Bridging = ThermalBridging.Defaults;
        document.ProjectInformation.Energy.Psi["E16"] = 0.05;
        var pages = EnergyReportTests.OnUiThread(() => EnergyReport.Build(document, "1", new DateTime(2026, 12, 21))!.Drawings().Select(EnergyReportTests.Words).ToList());
        var building = FutureHomesStandard.Building(document);
        string Bare(string text) => EnergyReportTests.Bare(text);
        Assert.Contains(Bare("4 flats, 80.0 m² of floor between them, in 103 m² over 2 storeys"), pages[0]);
        Assert.Contains(Bare("all 4 fall short of what is asked of a home, and neither thing asked of the building as one is met"), pages[0]);
        var all = string.Join(" ", pages);
        foreach (var home in building.Homes)
        {
            Assert.Contains(Bare($"{home.DwellingPrimaryEnergyRate:0.00} / {home.TargetPrimaryEnergyRate:0.00}"), all);
            Assert.Contains(Bare($"{home.Name}'s worksheets"), all);
            Assert.Single(pages, page => page.StartsWith(Bare(home.Name) + Bare("A flat of 1 storey, 20.0 m² of floor."), StringComparison.Ordinal));
        }

        foreach (var said in new[] { "The flats, on average", $"{building.Averages!.EmissionRate:0.00} / {building.Averages.TargetEmissionRate:0.00}", "The building's on-site electricity (L3, 5.74)", "Its part of the building's solar arrays",
                     "Party floor between dwellings, shared by 2 homes, x 0.71 to a space not heated", "the whole junction's: one shared by two homes is half in each" })
            Assert.Contains(Bare(said), all);

        Assert.DoesNotContain(Bare("(63a)Recovered from the showers' waste water-0"), all);

        // What is taken of all four alike is said once, not in each one's chapter; and how the arrays are taken to be wired, once.
        Assert.Equal(2, all.Split(Bare("No fixed lights are drawn")).Length);
        Assert.Equal(2, all.Split(Bare("feed the landlord's supply")).Length);

        // A home by itself has its report as before.
        foreach (var room in document.All<Room>().ToList()) room.Dwelling = string.Empty;
        var one = string.Join(" ", EnergyReportTests.OnUiThread(() => EnergyReport.Build(document, "1", DateTime.Today)!.Drawings().Select(EnergyReportTests.Words).ToList()));
        Assert.Contains(Bare("Appendix A - the home's worksheet"), one);
        Assert.DoesNotContain(Bare("on average"), one);
    }

    [Fact]
    public void ABlockWhoseRoomsAreNotNamedIntoFlatsSaysSoAndARoomOfNoHomeIsPointedOut()
    {
        var (document, _) = Block();
        document.All<Room>().First(room => room.Dwelling == "Flat 4").Dwelling = string.Empty;
        var block = SapSurvey.Block(document);
        Assert.Equal(3, block.Homes.Count);
        Assert.Contains(block.Notes, note => note.Contains("Living Room") && note.Contains("named into no home"));
        foreach (var room in document.All<Room>()) room.Dwelling = string.Empty;
        var whole = Assert.Single(SapSurvey.Block(document).Homes);
        Assert.Contains(whole.Notes, note => note.Contains("none of its rooms named into one"));
        Assert.Equal(string.Empty, whole.Name);
    }
}
