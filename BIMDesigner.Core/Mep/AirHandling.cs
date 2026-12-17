using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Mep;

/// <summary>The air an air handling unit moves at its design, l/s: supplied to the rooms, returned from them, taken in from outside and let out.</summary>
public readonly record struct AirFlows(double Supply, double Return, double Intake, double Exhaust)
{
    /// <summary>The air it takes back from its return and supplies again, l/s.</summary>
    public double Recirculated => Supply - Intake;
}

/// <summary>
/// Air handling units, VAV boxes and return air (round 244).
///
/// An air handling unit supplies air through its ducts - through VAV boxes, where the air to each zone varies - to the diffusers
/// in the rooms, and draws it back through return grilles. Of what comes back it recirculates what its outdoor air share leaves
/// room for and lets the rest out; what it supplies is its share of outdoor air and that. Each diffuser and grille carries the air
/// it is selected for, its rated airflow; a VAV box what its diffusers carry, or its most where nothing is ducted beyond it yet.
///
/// In England, Approved Document L Volume 2 holds a central balanced system's specific fan power to its Table 6.9 (6.52) - 2.0
/// W/(l/s) with heating and cooling, 1.9 with heating only, 1.5 otherwise, with 1.0 more for HEPA filters, 0.1 for a humidifier
/// and 0.3 where it serves active chilled beams - and a fan assisted VAV box's to 0.5; a system that supplies and extracts has heat
/// recovery where technically feasible (6.58); and a duct delivering heated or cooled air is insulated so it loses or gains no more
/// than its Table 4.6 (4.25): 16.34 W/m² from a heating duct at 35 °C in still air at 15 °C, 6.45 into a cooling duct at 13 °C in
/// still air at 25 °C, for a 600 mm vertical side - worked here by BS EN ISO 12241 as the table's notes ask, its insulation at the
/// 0.04 W/m·K a duct's is given at, with a low emissivity facing (0.05). Worked this way 21 mm at 0.025 W/m·K loses 16.4 W/m² and
/// 36 mm gains 6.3, as against the table's 16.34 and 6.45 for its indicative 21 and 36 mm.
///
/// Approved Document F Volume 2 asks outdoor air to an office's occupiable room at 10 l/s a person or 1 l/s a square metre (1.32):
/// what a diffuser gives of it is its outdoor share, and a VAV box turned down to its least still gives its rooms theirs. A system
/// recirculating air between an office's rooms can run on 100% outdoor air, disinfect what it recirculates with UV-C, or take HEPA
/// filters (1.37). The US's ASHRAE 90.1 and 62.1 are not checked.
/// </summary>
public static class AirHandling
{
    /// <summary>Table 6.9's specific fan power for new buildings, W/(l/s): a central balanced system with heating and cooling, with heating only, any other; a fan assisted VAV box.</summary>
    public const double HeatingAndCooling = 2.0, HeatingOnly = 1.9, OtherBalanced = 1.5, FanAssistedBox = 0.5;

    /// <summary>What Table 6.9's note 3 adds, W/(l/s): for HEPA filters, a humidifier, active chilled beams.</summary>
    public const double HepaAllowance = 1.0, HumidifierAllowance = 0.1, ActiveBeamAllowance = 0.3;

    /// <summary>Table 4.6: the most a heating duct loses and a cooling or dual-purpose duct gains, W/m².</summary>
    public const double HeatingDuctLoss = 16.34, CoolingDuctGain = 6.45;

    /// <summary>Table 4.6's conditions, °C: a heating duct at 35 in air at 15, a cooling duct at 13 in air at 25; and the side of the duct, mm.</summary>
    public const double HeatingDuct = 35, HeatingAir = 15, CoolingDuct = 13, CoolingAir = 25, Side = 600;

    /// <summary>The conductivity a duct's insulation is given at, W/m·K, and its facing's emissivity.</summary>
    public const double Conductivity = 0.04, Emissivity = 0.05;

    private const double StefanBoltzmann = 5.670374e-8;

    public static bool IsUnit(ComponentType? type) => type?.Form == ComponentForm.AirHandlingUnit;

    /// <summary>The air handling unit feeding a system, or null where it is fed by none.</summary>
    public static Component? UnitOf(BimDocument document, MepSystem? system) =>
        system is not null && MepSystems.SourceOf(document, system) is { } source && IsUnit(document.FindType<ComponentType>(source.TypeId)) ? source : null;

    /// <summary>The air handling unit feeding the system a duct is on, or null.</summary>
    public static Component? UnitOf(BimDocument document, Duct duct) => UnitOf(document, document.Find<MepSystem>(duct.SystemId));

    public static string Title(RecirculationSafeguard safeguard) => safeguard switch
    {
        RecirculationSafeguard.FullOutdoorAir => "100% outdoor air mode",
        RecirculationSafeguard.UltravioletC => "UV-C irradiation",
        RecirculationSafeguard.HepaReady => "Takes HEPA filters",
        _ => "None"
    };

    // ---- its sizes ----------------------------------------------------------------------------

    private static readonly double[] Rounds = { 100, 125, 160, 200, 250, 315, 355, 400, 450, 500, 560, 630, 710, 800, 900, 1000 };

    private static double RoundUp(double diameter) => Rounds.FirstOrDefault(each => each >= diameter - 0.5, Rounds[^1]);

    private static double RoundDown(double diameter) => Rounds.LastOrDefault(each => each <= diameter + 0.5, Rounds[0]);

    /// <summary>An air handling unit's spigots, mm: round, as much as its air passes at 4 m/s, within its casing - 400 where its air is not given.</summary>
    public static double SpigotOf(ComponentType type)
    {
        var at = type.Airflow > 0 ? RoundUp(Math.Sqrt(4 * type.Airflow / 1000 / (Math.PI * 4)) * 1000) : 400;
        return Math.Min(at, RoundDown(Math.Min(type.Width * 0.4, type.Depth * 0.45)));
    }

    /// <summary>An air handling unit's four spigots on its top, mm across and forward of its middle, and their size: the supply, the return, the intake and the exhaust.</summary>
    public static (double Across, double Forward, double Size)[] SpigotsOf(ComponentType type)
    {
        var spigot = SpigotOf(type);
        var (halfW, halfD) = (type.Width / 2, type.Depth / 2);
        var end = Math.Min(halfW * 0.4, spigot / 2 + 150);
        var deck = Math.Min(halfD * 0.5, Math.Max(halfD - spigot / 2 - 50, 0));
        return new[] { (halfW - end, -deck, spigot), (halfW - end, deck, spigot), (-halfW + end, -deck, spigot), (-halfW + end, deck, spigot) };
    }

    /// <summary>A VAV box's round inlet, mm: as much as its most air passes at 8 m/s, within its casing.</summary>
    public static double InletOf(ComponentType type)
    {
        var at = type.Airflow > 0 ? RoundUp(Math.Sqrt(4 * type.Airflow / 1000 / (Math.PI * 8)) * 1000) : 200;
        return Math.Min(at, RoundDown(Math.Min(type.Width, type.Height) * 0.9));
    }

    /// <summary>A VAV box's outlet across its front, mm: the round of the same area as its casing less 50 each way.</summary>
    public static double OutletOf(ComponentType type) =>
        Math.Round(Math.Sqrt(4 * Math.Max(type.Width - 50, 50) * Math.Max(type.Height - 50, 50) / Math.PI));

    /// <summary>The steel pipe a coil of so much (W) takes at its water's mean temperature and rise, mm outside: what carries its water within the heating pipes' limits.</summary>
    public static double CoilPipe(double capacity, double mean, double rise)
    {
        var steel = PipeSizes.Of(PipeMaterial.GalvanisedSteel);
        return (HeatingPipes.Required(PipeMaterial.GalvanisedSteel, capacity / (HeatingPipes.SpecificHeat * Math.Max(rise, 1)), mean) ?? steel[^1]).Outside;
    }

    // ---- its air ------------------------------------------------------------------------------

    /// <summary>
    /// The air an air handling unit moves at its design: what its supply systems' diffusers and VAV boxes carry - its most where none is
    /// ducted yet - what its return grilles carry, its outdoor share of the supply taken in, and what comes back beyond what it recirculates let out.
    /// </summary>
    public static AirFlows Flows(BimDocument document, Component unit)
    {
        var type = document.FindType<ComponentType>(unit.TypeId);
        double Moved(SystemKind kind) => MepSystems.FedBy(document, unit, kind)
            .Sum(system => DuctNetworks.Trace(document, system).Loads.Values.Where(load => load.Toward is null).Sum(load => load.Flow));
        var supply = Moved(SystemKind.SupplyAir);
        if (supply <= 0) supply = type?.Airflow ?? 0;
        var back = Moved(SystemKind.ReturnAir);
        var intake = supply * Math.Clamp(type?.OutdoorAirShare ?? 1, 0, 1);
        return new AirFlows(supply, back, intake, Math.Max(0, back - (supply - intake)));
    }

    /// <summary>The share of what a supply terminal gives that is outdoor air: its air handling unit's outdoor air share, or all of it.</summary>
    public static double OutdoorShareOf(BimDocument document, Component terminal) =>
        UnitOf(document, MepSystems.MemberOf(document, terminal, SystemKind.SupplyAir)) is { } unit && document.FindType<ComponentType>(unit.TypeId) is { } type
            ? Math.Clamp(type.OutdoorAirShare, 0, 1)
            : 1;

    /// <summary>Whether a unit supplies and extracts: air returned to it, or heat recovered from what it lets out.</summary>
    public static bool Balanced(BimDocument document, Component unit, ComponentType type) =>
        type.HeatRecovery > 0 || MepSystems.FedBy(document, unit, SystemKind.ReturnAir).Any(system => MepSystems.MembersOf(document, system).Count > 0);

    private static IEnumerable<ComponentType> Served(BimDocument document, Component unit) =>
        MepSystems.FedBy(document, unit, SystemKind.SupplyAir).SelectMany(system => MepSystems.MembersOf(document, system))
            .Select(member => document.FindType<ComponentType>(member.TypeId)).OfType<ComponentType>();

    /// <summary>
    /// The most specific fan power Table 6.9 lets a central balanced system have, W/(l/s), and its row: with heating and cooling - its own coils,
    /// or reheat in the VAV boxes it serves - with heating only, or any other; and what note 3 adds for HEPA filters, a humidifier and active chilled beams.
    /// </summary>
    public static (double Limit, string Row) FanPowerLimit(BimDocument document, Component unit, ComponentType type)
    {
        var served = Served(document, unit).ToList();
        var heats = type.HeatOutput > 0 || served.Any(each => each is { Form: ComponentForm.VavBox, HeatOutput: > 0 });
        var cools = type.CoolingOutput > 0;
        var (limit, row) = heats && cools ? (HeatingAndCooling, "a central balanced system with heating and cooling")
            : heats ? (HeatingOnly, "a central balanced system with heating only")
            : (OtherBalanced, "any other central balanced system");
        var extras = new List<string>();
        if (type.Hepa) extras.Add($"{HepaAllowance:0.0} for its HEPA filters");
        if (type.Humidifier) extras.Add($"{HumidifierAllowance:0.0} for its humidifier");
        if (served.Any(each => each is { Form: ComponentForm.ChilledBeam, Airflow: > 0 })) extras.Add($"{ActiveBeamAllowance:0.0} for the active chilled beams it serves");
        var allowed = limit + (type.Hepa ? HepaAllowance : 0) + (type.Humidifier ? HumidifierAllowance : 0)
                      + (served.Any(each => each is { Form: ComponentForm.ChilledBeam, Airflow: > 0 }) ? ActiveBeamAllowance : 0);
        return (allowed, extras.Count == 0 ? row : $"{row}, {limit:0.0} - and {string.Join(", ", extras)}");
    }

    // ---- its ducts' insulation ------------------------------------------------------------------

    /// <summary>
    /// What a duct's side loses a square metre, W/m² - negative for what it gains - with so much insulation (mm) of this conductivity round it,
    /// the duct at one temperature and the still air round it at another: BS EN ISO 12241 for a 600 mm vertical side, its face found by turns.
    /// </summary>
    public static double DuctFlux(double thickness, double conductivity, double duct, double air)
    {
        var layer = Math.Max(0, thickness) / 1000 / conductivity;
        var height = Side / 1000;
        var surface = (duct + air) / 2;
        var flux = 0.0;
        for (var turn = 0; turn < 200; turn++)
        {
            var difference = Math.Max(Math.Abs(surface - air), 1e-6);
            var convection = Math.Pow(height, 3) * difference <= 10 ? 1.32 * Math.Pow(difference / height, 0.25) : 1.74 * Math.Cbrt(difference);
            var (outside, face) = (air + 273.15, surface + 273.15);
            var radiation = Emissivity * StefanBoltzmann * (outside * outside + face * face) * (outside + face);
            var film = 1 / (convection + radiation);
            flux = (duct - air) / (layer + film);
            var next = air + flux * film;
            if (Math.Abs(next - surface) < 1e-9) break;
            surface = (surface + next) / 2;
        }

        return flux;
    }

    /// <summary>
    /// The insulation an air handling unit's supply ducts want, mm at 0.04 W/m·K in 5 mm steps, and the rule: Table 4.6's cooling or dual-purpose duct
    /// where it cools, its heating duct where it only heats; none where it neither heats nor cools the air.
    /// </summary>
    public static (double Thickness, string Rule)? InsulationAsked(BimDocument document, Component unit)
    {
        if (document.FindType<ComponentType>(unit.TypeId) is not { } type || type.HeatOutput <= 0 && type.CoolingOutput <= 0) return null;
        var cooling = type.CoolingOutput > 0;
        var (duct, air, most) = cooling ? (CoolingDuct, CoolingAir, CoolingDuctGain) : (HeatingDuct, HeatingAir, HeatingDuctLoss);
        for (var thickness = 5.0; thickness <= 150 + 1e-9; thickness += 5)
            if (Math.Abs(DuctFlux(thickness, Conductivity, duct, air)) <= most + 1e-9)
                return (thickness, cooling
                    ? $"Approved Document L Volume 2 (4.25, Table 4.6) insulates a duct delivering cooled air so it gains no more than {CoolingDuctGain:0.00} W/m² - {thickness:0} mm at 0.04 W/m·K, by BS EN ISO 12241 for the duct at 13 °C in still air at 25 °C"
                    : $"Approved Document L Volume 2 (4.25, Table 4.6) insulates a duct delivering heated air so it loses no more than {HeatingDuctLoss:0.00} W/m² - {thickness:0} mm at 0.04 W/m·K, by BS EN ISO 12241 for the duct at 35 °C in still air at 15 °C");
        return null;
    }

    // ---- what is said ---------------------------------------------------------------------------

    /// <summary>What an air handling unit or a VAV box moves at its design, as its Properties say it.</summary>
    public static string Describe(BimDocument document, Component component)
    {
        if (document.FindType<ComponentType>(component.TypeId) is not { } type) return string.Empty;
        if (type.Form == ComponentForm.VavBox)
        {
            if (MepSystems.MemberOf(document, component, SystemKind.SupplyAir) is not { } system) return "On no supply system yet";
            var network = DuctNetworks.Trace(document, system);
            if (!network.Boxes.TryGetValue(component, out var through)) return "No duct reaches its inlet yet";
            var range = $"its most {Units.Airflow(type.Airflow, "0")}, its least {Units.Airflow(type.MinimumAirflow, "0")}";
            return network.Beyond.TryGetValue(component, out var beyond)
                ? $"{beyond.Count} terminal{(beyond.Count == 1 ? string.Empty : "s")} beyond it want{(beyond.Count == 1 ? "s" : string.Empty)} {Units.Airflow(through, "0")} at their design - {range}"
                : $"Nothing ducted beyond it yet: taken at {range}";
        }

        var flows = Flows(document, component);
        var share = Math.Clamp(type.OutdoorAirShare, 0, 1);
        var said = $"Supplies {Units.Airflow(flows.Supply, "0")}, {share:P0} of it outdoor air; {Units.Airflow(flows.Return, "0")} returned, {Units.Airflow(flows.Exhaust, "0")} let out";
        return type.Airflow > 0 ? $"{said} - {flows.Supply / type.Airflow:P0} of the most it moves" : said;
    }

    // ---- what is wanting ----------------------------------------------------------------------

    /// <summary>
    /// What is wanting in the air handling: a unit moving less than its terminals want, its available pressure not given, recirculating with nothing
    /// returned; a box passing less than its diffusers want, or its least above its most; a terminal it serves with no rated airflow. In England,
    /// outside a home, Table 6.9's fan power, 6.58's heat recovery, 1.37's recirculation in an office, and 1.32's outdoor air at a box's least.
    /// </summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var office = HorizontalEscape.Applies(document) && HorizontalEscape.Purpose(document) == PurposeGroup.Office;
        foreach (var component in document.All<Component>())
        {
            if (document.FindType<ComponentType>(component.TypeId) is not { } type) continue;
            if (type.Form == ComponentForm.AirHandlingUnit)
                foreach (var problem in UnitProblems(document, component, type, us, office)) yield return problem;
            else if (type.Form == ComponentForm.VavBox)
                foreach (var problem in BoxProblems(document, component, type, us, office)) yield return problem;
        }

        // The diffusers and grilles a unit serves carry what they are selected for.
        foreach (var system in document.All<MepSystem>().Where(system => system.Kind is SystemKind.SupplyAir or SystemKind.ReturnAir && UnitOf(document, system) is not null))
            foreach (var member in MepSystems.MembersOf(document, system))
                if (document.FindType<ComponentType>(member.TypeId) is { Form: ComponentForm.SupplyTerminal or ComponentForm.ReturnTerminal, RatedAirflow: <= 0 })
                    yield return new MepProblem(member, $"on {system.Name}, but its rated airflow is not given - the air it is selected to pass, which its duct back to the air handling unit carries");
    }

    private static IEnumerable<MepProblem> UnitProblems(BimDocument document, Component unit, ComponentType type, bool us, bool office)
    {
        var flows = Flows(document, unit);
        if (type.Airflow > 0 && flows.Supply > type.Airflow + 0.05)
            yield return new MepProblem(unit, $"its terminals want {Units.Airflow(flows.Supply, "0")} at their design - it moves {Units.Airflow(type.Airflow, "0")} at most");
        if (type.AvailablePressure <= 0)
            yield return new MepProblem(unit, "its available pressure is not given - what its fans have for its ducts at its design airflow, from its maker's data, which its ducts are sized to");
        var share = Math.Clamp(type.OutdoorAirShare, 0, 1);
        if (share < 1 - 1e-9 && flows.Return <= 0 && MepSystems.FedBy(document, unit, SystemKind.SupplyAir).Count > 0)
            yield return new MepProblem(unit, $"it recirculates {1 - share:P0} of what it supplies, but no return air comes back to it - a return system from grilles in the rooms it serves");

        if (us || Domestic.Rules(document, unit)) yield break;
        if (Balanced(document, unit, type))
        {
            var (limit, row) = FanPowerLimit(document, unit, type);
            if (type.SpecificFanPower <= 0)
                yield return new MepProblem(unit, $"its specific fan power is not given - Approved Document L Volume 2 (6.52, Table 6.9) asks no more than {limit:0.0#} W/(l/s) of {row}, worked by BS EN 16798-3 at its design airflow");
            else if (type.SpecificFanPower > limit + 1e-9)
                yield return new MepProblem(unit, $"its specific fan power is {type.SpecificFanPower:0.0#} W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) asks no more than {limit:0.0#} of {row}");
            if (type.HeatRecovery <= 0)
                yield return new MepProblem(unit, "it supplies and extracts with no heat recovery - Approved Document L Volume 2 (6.58) fits a ventilation system that supplies and extracts with heat recovery where it is technically feasible");
        }

        // Recirculating between an office's rooms: a way of lowering the risk of an airborne infection going round them (1.37).
        if (office && share < 1 - 1e-9 && type.Safeguard == RecirculationSafeguard.None && !type.Hepa)
        {
            using var outlines = new RoomsOf.Outlines();
            var rooms = MepSystems.FedBy(document, unit, SystemKind.SupplyAir).SelectMany(system => MepSystems.MembersOf(document, system))
                .Select(member => RoomsOf.Containing(document, member.LevelId, member.Location)).OfType<Room>().Distinct().Count();
            if (rooms > 1)
                yield return new MepProblem(unit,
                    $"it recirculates {1 - share:P0} of its air between {rooms} rooms with nothing to lower the risk of an airborne infection going round them - Approved Document F Volume 2 (1.37) has an office's recirculating system able to run on 100% outdoor air, disinfect what it recirculates with UV-C, or take HEPA filters");
        }
    }

    private static IEnumerable<MepProblem> BoxProblems(BimDocument document, Component box, ComponentType type, bool us, bool office)
    {
        if (type.Airflow <= 0)
        {
            yield return new MepProblem(box, "its most airflow is not given - what it passes fully open, from its maker's data, which its inlet duct is sized for");
            yield break;
        }

        if (type.MinimumAirflow > type.Airflow + 1e-9)
            yield return new MepProblem(box, $"its least airflow, {Units.Airflow(type.MinimumAirflow, "0")}, is more than its most, {Units.Airflow(type.Airflow, "0")}");
        if (!us && !Domestic.Rules(document, box) && type.SpecificFanPower > FanAssistedBox + 1e-9)
            yield return new MepProblem(box, $"its fan's specific fan power is {type.SpecificFanPower:0.0#} W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) keeps a fan assisted terminal VAV unit's to {FanAssistedBox:0.0}");

        if (MepSystems.MemberOf(document, box, SystemKind.SupplyAir) is not { } system) yield break;
        var network = DuctNetworks.Trace(document, system);
        if (!network.Beyond.TryGetValue(box, out var beyond)) yield break;
        var wanted = network.Boxes.GetValueOrDefault(box);
        if (wanted > type.Airflow + 0.05)
            yield return new MepProblem(box, $"the terminals beyond it want {Units.Airflow(wanted, "0")} at their design - it passes {Units.Airflow(type.Airflow, "0")} at most");

        // Turned down to its least, still the outdoor air 1.32 asks for the office rooms its diffusers are in: each diffuser's share of its room's.
        if (us || !office || type.MinimumAirflow <= 0) yield break;
        var asked = 0.0;
        using (var outlines = new RoomsOf.Outlines())
            foreach (var terminal in beyond)
            {
                if (document.FindType<ComponentType>(terminal.TypeId) is not { Form: ComponentForm.SupplyTerminal, RatedAirflow: > 0 } kind
                    || RoomsOf.Containing(document, terminal.LevelId, terminal.Location) is not { } room) continue;
                var outline = room.GetBoundary(document).Polygon;
                if (WindowRules.OfficeOutdoorAir(document, room, outline) is not var (roomAsked, _)) continue;
                var all = document.All<Component>().Where(piece => RoomsOf.Holds(document, room, outline, piece))
                    .Select(piece => document.FindType<ComponentType>(piece.TypeId)).Where(each => each is { Form: ComponentForm.SupplyTerminal, RatedAirflow: > 0 }).Sum(each => each!.RatedAirflow);
                asked += all > 0 ? roomAsked * kind.RatedAirflow / all : 0;
            }

        var given = type.MinimumAirflow * OutdoorShareOf(document, box);
        if (asked > 0 && given < asked - 0.05)
            yield return new MepProblem(box,
                $"at its least airflow, {Units.Airflow(type.MinimumAirflow, "0")}, it gives {Units.Airflow(given, "0")} of outdoor air - Approved Document F Volume 2 (1.32) asks {Units.Airflow(asked, "0")} for the office rooms its diffusers serve: 10 l/s a person or 1 l/s a square metre, whichever is more");
    }
}
