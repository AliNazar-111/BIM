using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Energy;

/// <summary>One thing Approved Document L asks: what it is, whether the home meets it, and how it stands.</summary>
public sealed record FhsCheck(string Requirement, bool Met, string Detail)
{
    /// <summary>What falls short, to pick in the model.</summary>
    public Element? Element { get; init; }

    /// <summary>Whether it is one of the three rates held to the notional home's, which a building's flats may meet on average instead (2.6).</summary>
    public bool Rate { get; init; }
}

/// <summary>
/// A home checked against the Future Homes Standard: its SAP and environmental impact ratings, its
/// emission, primary energy and fabric energy efficiency rates against the notional home's targets,
/// and each other thing Approved Document L 2026 asks of it.
/// </summary>
public sealed record FhsAssessment(SapModel Model, SapDwelling Notional, SapResult Rating, SapResult Dwelling, SapResult Target,
    SapResult DwellingFabric, SapResult TargetFabric, IReadOnlyList<FhsCheck> Checks)
{
    /// <summary>What it is called, in a building of several homes; nothing for a house on its own.</summary>
    public string Name => Model.Name;

    /// <summary>Whether it meets all of them.</summary>
    public bool Complies => Checks.All(check => check.Met);

    /// <summary>Whether it meets its own three targets - not to be asked of a flat where the building's are met on average.</summary>
    public bool OnTarget => Checks.Where(check => check.Rate).All(check => check.Met);

    public double DwellingEmissionRate => Dwelling.EmissionRate;
    public double TargetEmissionRate => Target.EmissionRate;
    public double DwellingPrimaryEnergyRate => Dwelling.PrimaryEnergyRate;
    public double TargetPrimaryEnergyRate => Target.PrimaryEnergyRate;
    public double DwellingFabricEnergyEfficiency => DwellingFabric.FabricEnergyEfficiency;
    public double TargetFabricEnergyEfficiency => TargetFabric.FabricEnergyEfficiency;
}

/// <summary>The rates of a building's flats and their targets, averaged by floor area (Approved Document L 2026, 1.11 and 2.7).</summary>
public sealed record FhsAverages(double FloorArea, double EmissionRate, double TargetEmissionRate, double PrimaryEnergyRate, double TargetPrimaryEnergyRate,
    double FabricEnergyEfficiency, double TargetFabricEnergyEfficiency)
{
    private static bool Within(double ours, double theirs) => Math.Round(ours, 2) <= Math.Round(theirs, 2);

    /// <summary>Whether all three are met: one missed, and the average does for none of them (2.6b).</summary>
    public bool Met => Within(EmissionRate, TargetEmissionRate) && Within(PrimaryEnergyRate, TargetPrimaryEnergyRate) && Within(FabricEnergyEfficiency, TargetFabricEnergyEfficiency);

    public static FhsAverages? Of(IReadOnlyList<FhsAssessment> flats)
    {
        var area = flats.Sum(flat => flat.Model.Home.FloorArea);
        if (area <= 0) return null;
        double Mean(Func<FhsAssessment, double> rate) => flats.Sum(flat => rate(flat) * flat.Model.Home.FloorArea) / area;
        return new FhsAverages(area, Mean(flat => flat.DwellingEmissionRate), Mean(flat => flat.TargetEmissionRate), Mean(flat => flat.DwellingPrimaryEnergyRate),
            Mean(flat => flat.TargetPrimaryEnergyRate), Mean(flat => flat.DwellingFabricEnergyEfficiency), Mean(flat => flat.TargetFabricEnergyEfficiency));
    }
}

/// <summary>
/// The homes of a building checked against the Future Homes Standard: each by itself, and what is asked of a building of flats as one - its rates, flat by
/// flat or on average (2.6), and its solar electricity (5.74). A row of houses is only its houses: no average is taken across them (1.10).
/// </summary>
public sealed record FhsBuilding(SapBlock Block, IReadOnlyList<FhsAssessment> Homes, FhsAverages? Averages, IReadOnlyList<FhsCheck> Checks)
{
    /// <summary>Whether its homes are told apart by name - else it is one home, and all that is to be said is in its own assessment.</summary>
    public bool Named => Block.Homes.Any(home => home.Name.Length > 0);

    /// <summary>The homes with no heated room enclosed yet, which could not be rated.</summary>
    public IReadOnlyList<SapModel> Unrated => Block.Homes.Where(home => home.Empty).ToList();

    /// <summary>What a home still misses: its own targets left out for a flat where the building's averages do instead.</summary>
    public IReadOnlyList<FhsCheck> Missed(FhsAssessment home) => home.Checks.Where(check => !check.Met && !(check.Rate && home.Model.Block && Averages is { Met: true })).ToList();

    /// <summary>Whether every home is rated and meets what is asked of it, and the building what is asked of it.</summary>
    public bool Complies => Homes.Count > 0 && Unrated.Count == 0 && Checks.All(check => check.Met) && Homes.All(home => Missed(home).Count == 0);

    /// <summary>What was taken of every one of its homes alike, to be said once.</summary>
    public IReadOnlyList<string> Alike => Homes.Count < 2 ? Array.Empty<string>() : Homes[0].Model.Notes.Where(note => Homes.All(home => home.Model.Notes.Contains(note))).ToList();
}

/// <summary>
/// The Future Homes Standard for a new home in England - The Building Regulations etc. (Amendment)
/// (England) Regulations 2026 (S.I. 2026/335), in force from 24 March 2027, with Approved Document L
/// Volume 1, 2026 edition - worked by SAP 10.3, its only approved method so far.
///
/// The home's dwelling emission rate, primary energy rate and fabric energy efficiency against the
/// targets its notional twin sets (SAP 10.3 Appendix R): the same size and shape, its walls at 0.18,
/// floors 0.13, roofs 0.11, windows 1.2 and doors 1.0 W/m²K, its glazing at most a quarter of the
/// floor area, its junctions at Table R2's ψ, 4 m³/h·m² at 50 Pa with decentralised extract, an air
/// source heat pump at 250% heating and hot water, waste water heat recovery on two or more storeys,
/// lighting at 120 lm/W, and its solar array as the home's up to 40% of the ground floor over 4.5.
/// And the limiting U-values and air permeability (Table 3.1), heating and hot water only from fuels
/// at or below 0.086 kgCO2e and 1.969 kWh of primary energy a kWh (4.4), the fans' specific fan power
/// and heat recovery (Table 5.6, 5.55), lighting at 105 lm/W (5.57), and requirement L3's solar output:
/// at least that of 0.22 kWp a m² over 40% of a house's ground floor, facing south-east to south-west
/// at 45° and not shaded (5.73) - taken at south-east, the least that range gives.
///
/// A building of flats is checked flat by flat, and as one for what the document asks of the building: the three rates may be met on average, weighted by
/// floor area, instead of by every flat (2.6, 2.7), and L3's output is asked of the arrays on the building, or of each flat's part of them (5.74).
/// </summary>
public static class FutureHomesStandard
{
    /// <summary>Table 3.1's limiting U-values, area-weighted, W/m²K, and air permeability, m³/h·m² at 50 Pa.</summary>
    public const double RoofLimit = 0.16, WallLimit = 0.26, FloorLimit = 0.18, PartyWallLimit = 0.20, WindowLimit = 1.6, RooflightLimit = 2.2, DoorLimit = 1.6;
    public const double AirPermeabilityLimit = 8.0;

    /// <summary>Table 5.6's largest specific fan power for a new home, W/(l/s), and the least heat recovery (5.55).</summary>
    public const double DecentralisedExtractLimit = 0.3, CentralExtractLimit = 0.5, BalancedLimit = 1.4, LeastHeatRecovery = 0.73;

    /// <summary>The least efficacy of a fixed light, lumens a circuit-watt (5.57).</summary>
    public const double LeastEfficacy = 105;

    /// <summary>Requirement L3's panels: 0.22 kWp a m² over 40% of the ground floor (5.73, equation 5.1).</summary>
    public const double PanelPower = 0.22, PanelShare = 0.4;

    /// <summary>The fuels heating and hot water may use, at most, kgCO2e/kWh and kWh of primary energy a kWh (4.4).</summary>
    public const double FuelEmissionsLimit = 0.086, FuelPrimaryLimit = 1.969;

    /// <summary>The home in the model checked; null where no heated room is enclosed.</summary>
    public static FhsAssessment? Of(BimDocument document)
    {
        var model = SapSurvey.Of(document);
        return model.Empty ? null : Assess(model);
    }

    /// <summary>Every home of the building checked, each by itself, and the building as one where there are flats in it.</summary>
    public static FhsBuilding Building(BimDocument document) => Building(SapSurvey.Block(document));

    /// <summary>A building's homes checked.</summary>
    public static FhsBuilding Building(SapBlock block)
    {
        var homes = block.Homes.Where(home => !home.Empty).Select(Assess).ToList();
        var flats = homes.Where(home => home.Model.Block).ToList();
        var checks = new List<FhsCheck>();
        var averages = FhsAverages.Of(flats);
        if (averages is null) return new FhsBuilding(block, homes, null, checks);

        var over = flats.Where(flat => !flat.OnTarget).ToList();
        var said = $"on average over {averages.FloorArea:0.0} m²: emissions {averages.EmissionRate:0.00} against {averages.TargetEmissionRate:0.00} kgCO2e/m², primary energy {averages.PrimaryEnergyRate:0.00} against " +
                   $"{averages.TargetPrimaryEnergyRate:0.00} kWh/m², fabric energy efficiency {averages.FabricEnergyEfficiency:0.00} against {averages.TargetFabricEnergyEfficiency:0.00} kWh/m²";
        checks.Add(new FhsCheck("The flats' rates (2.6)", over.Count == 0 || averages.Met,
            over.Count == 0 ? $"every flat meets its own three targets; {said}"
            : $"{Names(over)} {(over.Count == 1 ? "misses its" : "miss their")} own targets; {said} - " +
              (averages.Met ? "all three met on average, which does instead (2.6b)" : "all three have to be met, by every flat or on average")));
        checks.Add(Photovoltaics(block, flats));
        return new FhsBuilding(block, homes, averages, checks);
    }

    private static string Names(IReadOnlyList<FhsAssessment> homes) =>
        homes.Count > 4 ? $"{homes.Count} flats" : homes.Count == 1 ? homes[0].Name : $"{string.Join(", ", homes.Take(homes.Count - 1).Select(home => home.Name))} and {homes[^1].Name}";

    private static double Output(IEnumerable<SapPhotovoltaic> arrays) => arrays.Sum(array => 0.8 * array.PeakPower * SapClimate.Annual(array.Orientation, array.Tilt) * array.Shading);

    /// <summary>
    /// Requirement L3 for a building of flats (5.74): what its arrays make in a year against 0.22 kWp a m² over 40% of its ground floor - its gross internal
    /// area over its storeys (equation 5.2) - at 45°, facing south-east, not shaded; or each flat's part of them against its own part of that (5.3).
    /// </summary>
    private static FhsCheck Photovoltaics(SapBlock block, IReadOnlyList<FhsAssessment> flats)
    {
        var ground = block.TotalArea / Math.Max(1, block.Storeys);
        var peak = PanelPower * PanelShare * ground;
        var benchmark = 0.8 * peak * SapClimate.Annual(135, 45);
        var output = Output(block.Arrays);
        var whole = output >= benchmark - 0.5;
        var each = !whole && block.TotalArea > 0 && flats.All(flat => Output(flat.Model.Home.Photovoltaics) >= benchmark * flat.Model.Home.FloorArea / block.TotalArea - 0.5);
        var asked = $"{benchmark:#,0} kWh a year - {peak:0.00} kWp at 45° facing south-east to south-west - from a ground floor of {ground:0.0} m², its {block.TotalArea:0} m² over {block.Storeys} storey{(block.Storeys == 1 ? string.Empty : "s")}";
        return new FhsCheck("The building's on-site electricity (L3, 5.74)", whole || each,
            block.Arrays.Count == 0 ? $"No solar array: L3 asks for {asked}. Set a roof's Solar PV."
            : whole ? $"{output:#,0} kWh a year against {asked}"
            : each ? $"{output:#,0} kWh a year, short of {asked}; but each flat's part is at least its own part of that (5.74b)"
            : $"{output:#,0} kWh a year against {asked}; short of it, the arrays have to cover the roof as far as is reasonably practicable (5.76, Appendix B)");
    }

    /// <summary>A home checked.</summary>
    public static FhsAssessment Assess(SapModel model)
    {
        var home = model.Home;
        var notional = Notional(home);
        var rating = SapCalculation.Run(home, SapPurpose.Rating);
        var dwelling = SapCalculation.Run(home, SapPurpose.Compliance);
        var target = SapCalculation.Run(notional, SapPurpose.Compliance);
        var dwellingFabric = SapCalculation.Run(home, SapPurpose.FabricEfficiency);
        var targetFabric = SapCalculation.Run(notional, SapPurpose.FabricEfficiency);

        var checks = new List<FhsCheck>();
        void Target(string what, double ours, double theirs, string unit)
        {
            var (a, b) = (Math.Round(ours, 2), Math.Round(theirs, 2));
            checks.Add(new FhsCheck(what, a <= b, $"{a:0.00} against a target of {b:0.00} {unit}{(a <= b ? string.Empty : $" - {a - b:0.00} over")}") { Rate = true });
        }

        Target("Dwelling emission rate", dwelling.EmissionRate, target.EmissionRate, "kgCO2e/m²");
        Target("Dwelling primary energy rate", dwelling.PrimaryEnergyRate, target.PrimaryEnergyRate, "kWh/m²");
        Target("Dwelling fabric energy efficiency", dwellingFabric.FabricEnergyEfficiency, targetFabric.FabricEnergyEfficiency, "kWh/m²");

        // Table 3.1: each kind of element's U-value, averaged over its area.
        void Limit(string what, Func<SapElement, bool> kind, double limit)
        {
            var these = home.Elements.Where(kind).Where(element => element.Area > 0).ToList();
            if (these.Count == 0) return;
            var average = these.Sum(element => element.Area * element.U) / these.Sum(element => element.Area);
            var worst = these.MaxBy(element => element.U)!;
            checks.Add(new FhsCheck($"{what}, limiting U-value", Math.Round(average, 2) <= limit,
                $"{average:0.00} W/m²K over {these.Sum(element => element.Area):0.0} m², at most {limit:0.00}" + (worst.U > limit ? $"; the worst {worst.Name} at {worst.U:0.00}" : string.Empty))
            {
                Element = worst.U > limit ? worst.Source : null
            });
        }

        Limit("Roofs", element => element.Kind == SapSurface.Roof, RoofLimit);
        Limit("Walls", element => element.Kind == SapSurface.Wall, WallLimit);
        Limit("Floors", element => element.Kind == SapSurface.Floor, FloorLimit);
        Limit("Party walls", element => element.Kind == SapSurface.PartyWall, PartyWallLimit);
        Limit("Windows, roof windows and curtain walling", element => element.Kind is SapSurface.Window or SapSurface.RoofWindow, WindowLimit);
        Limit("Rooflights", element => element.Kind == SapSurface.Rooflight, RooflightLimit);
        Limit("Doors", element => element.Kind == SapSurface.Door, DoorLimit);
        checks.Add(new FhsCheck("Air permeability", home.AirPermeability <= AirPermeabilityLimit,
            $"{home.AirPermeability:0.0} m³/h·m² at 50 Pa, at most {AirPermeabilityLimit:0.0} - to be shown by a test of every home, as built"));

        // 4.4: heating and hot water from low-carbon fuels only, or from a district heat network; a communal one's by the fuels its plant burns, the worst of them.
        var network = home.OnNetwork ? home.Network ?? new SapHeatNetwork("Heat network") : null;
        var gas = home.Heating.Source == SapHeatSource.GasBoiler;
        var worst = network is { District: false } ? network.Sources.Select(source => source.Fuel).MaxBy(fuel => fuel.Emissions) : null;
        if (network is { District: true })
            checks.Add(new FhsCheck("Heating and hot water fuel (4.4)", true, $"{network.Name}: a district heat network, which 4.4(b) allows whatever it burns"));
        else if (gas)
            checks.Add(new FhsCheck("Heating and hot water fuel (4.4)", false,
                $"Mains gas, {SapFuel.MainsGas.Emissions:0.000} kgCO2e/kWh and a primary energy factor of {SapFuel.MainsGas.PrimaryEnergy:0.00}: over {FuelEmissionsLimit} and {FuelPrimaryLimit} - a heat pump, direct electric heating or a district heat network is wanted"));
        else if (worst is not null)
        {
            var low = worst.Emissions <= FuelEmissionsLimit && worst.PrimaryEnergy <= FuelPrimaryLimit;
            checks.Add(new FhsCheck("Heating and hot water fuel (4.4)", low,
                $"{network!.Name}: a communal heat network, its heat from {network.SourcesSaid}, {worst.Emissions:0.000} kgCO2e/kWh and a primary energy factor of {worst.PrimaryEnergy:0.000}" +
                (low ? $" - within {FuelEmissionsLimit} and {FuelPrimaryLimit}" : $": over {FuelEmissionsLimit} and {FuelPrimaryLimit} - heat pumps on it, or a district heat network, are wanted")));
        }
        else
            checks.Add(new FhsCheck("Heating and hot water fuel (4.4)", true,
                $"{home.Heating.Name}: electricity, {SapFuel.Electricity.Emissions:0.000} kgCO2e/kWh and {SapFuel.Electricity.PrimaryEnergy:0.000}"));

        // 5.25 and 5.31: a network to six homes or more, a heat meter for each of them.
        if (network is not null && (network.Homes >= 6 || network.District))
            checks.Add(new FhsCheck("Heat meters (5.31)", network.ChargedByUse, network.ChargedByUse
                ? $"Each home on {network.Name} charged for the heat it uses, on a heat meter of its own - asked of a network to six homes or more (5.25)"
                : $"{network.Name} serves {(network.District ? "a district" : $"{network.Homes} homes")}, its heat charged at a flat rate: a network to six homes or more is to have a heat meter for each (5.25, 5.31) - set its heat as charged by use, on a meter in each home"));

        // Table 5.6 and 5.55: the fans' power and the heat recovered.
        switch (home.Ventilation)
        {
            case SapVentilation.Extract:
                var limit = home.CentralExtract ? CentralExtractLimit : DecentralisedExtractLimit;
                checks.Add(new FhsCheck("Extract ventilation's specific fan power (Table 5.6)", home.SpecificFanPower is > 0 && home.SpecificFanPower <= limit,
                    home.SpecificFanPower > 0 ? $"{home.SpecificFanPower:0.00} W/(l/s), at most {limit:0.0}" : $"not given - at most {limit:0.0} W/(l/s)"));
                break;
            case SapVentilation.HeatRecovery or SapVentilation.Balanced:
                checks.Add(new FhsCheck("Supply and extract ventilation's specific fan power (Table 5.6)", home.SpecificFanPower is > 0 && home.SpecificFanPower <= BalancedLimit,
                    home.SpecificFanPower > 0 ? $"{home.SpecificFanPower:0.00} W/(l/s), at most {BalancedLimit:0.0}" : $"not given - at most {BalancedLimit:0.0} W/(l/s)"));
                checks.Add(new FhsCheck("Heat recovery (5.55)", home.HeatRecovery >= LeastHeatRecovery,
                    $"{home.HeatRecovery:P0}, at least {LeastHeatRecovery:P0}"));
                break;
        }

        if (home.LightingWatts > 0)
        {
            var efficacy = home.LightingLumens / home.LightingWatts;
            checks.Add(new FhsCheck("Fixed lighting's efficacy (5.57)", efficacy >= LeastEfficacy, $"{efficacy:0} lm a circuit-watt on average, each at least {LeastEfficacy:0}"));
        }

        // Asked of the block, not of a flat in it (Building).
        if (!model.Block) checks.Add(Photovoltaics(home));
        return new FhsAssessment(model, notional, rating, dwelling, target, dwellingFabric, targetFabric, checks);
    }

    /// <summary>
    /// Requirement L3 (5.73): the home's solar arrays' output over a year against that of 0.22 kWp a m²
    /// over 40% of its ground floor, facing south-east at 45° and not shaded; a flat's is the block's to meet (5.74).
    /// </summary>
    public static FhsCheck Photovoltaics(SapDwelling home)
    {
        var output = Output(home.Photovoltaics);
        if (home.Flat)
            return new FhsCheck("On-site electricity (L3, 5.74)", true,
                $"{output:#,0} kWh a year from the arrays on it; a block of flats meets L3 together, its arrays sized to 40% of its ground floor - draw the block, its rooms named into flats, to check it");
        var peak = PanelPower * PanelShare * home.GroundFloorArea;
        var benchmark = 0.8 * peak * SapClimate.Annual(135, 45);
        var met = output >= benchmark - 0.5;
        return new FhsCheck("On-site electricity (L3, 5.73)", met,
            home.Photovoltaics.Count == 0
                ? $"No solar array: L3 asks for {benchmark:#,0} kWh a year - {peak:0.00} kWp facing south-east to south-west at 45° - from a {home.GroundFloorArea:0.0} m² ground floor. Set a roof's Solar PV."
                : $"{output:#,0} kWh a year against {benchmark:#,0} - {peak:0.00} kWp at 45° facing south-east to south-west" +
                  (met ? string.Empty : "; short of it, the arrays have to cover the roof as far as is reasonably practicable (5.73b, Appendix B)"));
    }

    /// <summary>The notional home SAP 10.3's Appendix R sets the targets by, for a home.</summary>
    public static SapDwelling Notional(SapDwelling home)
    {
        // Its openings at most a quarter of the floor area: the doors kept, the glazing cut down in proportion and walled or roofed instead.
        var doors = home.Elements.Where(element => element.Kind == SapSurface.Door).Sum(element => element.Area);
        var glazing = home.Elements.Where(element => element.Glazed).Sum(element => element.Area);
        var most = 0.25 * home.FloorArea;
        var scale = doors + glazing > most && glazing > 0 ? Math.Max(0, most - doors) / glazing : 1;
        var elements = new List<SapElement>();
        double walled = 0, roofed = 0;
        foreach (var element in home.Elements)
        {
            switch (element.Kind)
            {
                case SapSurface.Wall:
                    elements.Add(element with { U = 0.18 });
                    break;
                case SapSurface.PartyWall:
                    elements.Add(element with { U = 0 });
                    break;
                case SapSurface.Floor:
                    elements.Add(element with { U = 0.13 });
                    break;
                case SapSurface.Roof:
                    elements.Add(element with { U = 0.11 });
                    break;
                case SapSurface.Door:
                    elements.Add(element with { U = 1.0 });
                    break;
                case SapSurface.Window:
                    elements.Add(element with { Area = element.Area * scale, U = element.CurtainWall ? 1.3 : 1.2 });
                    walled += element.Area * (1 - scale);
                    break;
                case SapSurface.RoofWindow:
                    elements.Add(element with { Area = element.Area * scale, U = 1.2 + (element.Triple ? 0.2 : 0.3) });
                    roofed += element.Area * (1 - scale);
                    break;
                case SapSurface.Rooflight:
                    elements.Add(element with { Area = element.Area * scale, U = 1.7 });
                    roofed += element.Area * (1 - scale);
                    break;
            }
        }

        if (walled > 0) elements.Add(new SapElement("Wall where the glazing is over a quarter of the floor area", SapSurface.Wall, walled, 0.18));
        if (roofed > 0) elements.Add(new SapElement("Roof where the glazing is over a quarter of the floor area", SapSurface.Roof, roofed, 0.11));

        // A heat pump at 250%, its controls as Table R1 has them; its hot water in a cylinder as the home's, or sized to its demand. Not on a heat network.
        var heatPump = home.Heating.Source == SapHeatSource.HeatPump;
        var open = home.Storeys == 1 && home.LivingArea > 0.7 * home.FloorArea;
        var notional = home with
        {
            Elements = elements,
            // Table R2's ψ are each home's own, not a junction's shared (its notes a and c).
            Junctions = home.Junctions.GroupBy(junction => (junction.Code, junction.Shelter))
                .Select(group => group.First() with { Length = group.Sum(junction => junction.Length), Psi = SapJunctions.Reference(group.Key.Code), Dwellings = 1 }).ToList(),
            YValue = 0.05,
            AirPermeability = 4,
            Ventilation = SapVentilation.Extract,
            CentralExtract = false,
            SpecificFanPower = 0.15,
            HeatRecovery = 0,
            OpenChimneys = 0, OpenFlues = 0, IntermittentFans = 0, PassiveVents = 0, FluelessFires = 0,
            Heating = new SapHeating(SapHeatSource.HeatPump, "Air source heat pump, SCOP 2.5")
            {
                SpaceEfficiency = 250, WaterEfficiency = 250, Output = heatPump ? home.Heating.Output : 0,
                Responsiveness = heatPump ? home.Heating.Responsiveness : 1, ControlType = open ? 1 : 3,
                Controls = open ? "Programmer and room thermostat" : "Time and temperature zone control, TRVs"
            },
            Showers = home.Showers.Select(_ => new SapShower(8)).ToList(),
            WaterTarget = true,
            WasteWaterRecovery = home.Storeys > 1 ? 0.5 : 0,
            WasteWaterUtilisation = 0.98,
            LightingLumens = SapCalculation.ReferenceLighting(home.FloorArea, home.Occupancy),
            LightingWatts = SapCalculation.ReferenceLighting(home.FloorArea, home.Occupancy) / 120,
            CooledFraction = 0,
            Seer = 0,
            Battery = 0,
            Network = null
        };

        // On a heat network (R1, R5; AD L 1.6 to 1.9): a communal one's notional home is on one too - its heat from a heat pump at 300%, a distribution loss
        // factor of 1.15, a heat interface unit as the PCDB's and no cylinder - and a sleeved district one's on the home's own; one not sleeved, as if not on it.
        if (home.OnNetwork && home.Network is { } actual && (!actual.District || actual.Sleeved))
        {
            notional = notional with
            {
                Heating = new SapHeating(SapHeatSource.HeatNetwork, actual.District ? $"{actual.Name}, sleeved" : "Communal heat network, heat pump at 300%")
                {
                    Responsiveness = home.Heating.Source == SapHeatSource.HeatNetwork ? home.Heating.Responsiveness : 1, ControlType = open ? 2 : 3,
                    Controls = open ? "Charging linked to use, programmer and room thermostat" : "Charging linked to use, programmer and TRVs"
                },
                Network = (actual.District ? actual : new SapHeatNetwork("Notional communal heat network") { Sources = new[] { new SapNetworkSource(SapNetworkPlant.HeatPump, 1, 300) }, LossFactor = 1.15 })
                    with { SpaceFactor = open ? 1.05 : 1.0, WaterFactor = 1.0, ChargedByUse = true, InterfaceLoss = SapHeatNetwork.DefaultInterfaceLoss, Homes = actual.Homes },
                HotWater = actual.District && home.HotWater.Heater == SapWaterHeater.HeatNetwork ? home.HotWater : new SapHotWater(SapWaterHeater.HeatNetwork, 0),
                WasteWaterRecovery = 0
            };
        }
        else
        {
            var volume = home.HotWater.CylinderVolume > 0 && home.HotWater.Heater != SapWaterHeater.PointOfUse
                ? home.HotWater.CylinderVolume
                : SapCalculation.HotWaterDemand(notional).OrderBy(litres => litres).ElementAt(8);
            notional = notional with
            {
                HotWater = new SapHotWater(SapWaterHeater.MainSystem, volume) { DeclaredLoss = 0.85 * (0.2 + 0.051 * Math.Pow(volume, 2.0 / 3)) }
            };
        }

        // Its solar array as the home's, up to 40% of the ground floor over 4.5 - for a flat, its floor over the storeys of its block (Table R1).
        var cap = PanelShare * (home.Flat ? home.FloorArea / Math.Max(1, Math.Max(home.BlockStoreys, home.Storeys)) : home.GroundFloorArea) / 4.5;
        var total = home.Photovoltaics.Sum(array => array.PeakPower);
        if (total > cap && total > 0)
            notional = notional with { Photovoltaics = home.Photovoltaics.Select(array => array with { PeakPower = array.PeakPower * cap / total }).ToList() };
        return notional;
    }
}
