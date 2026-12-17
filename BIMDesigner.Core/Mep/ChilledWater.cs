using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Mep;

/// <summary>What a chilled water pipe's insulation does: the heat it lets in a metre, W/m, and how warm its face is, °C.</summary>
public readonly record struct InsulatedPipe(double Gain, double Surface);

/// <summary>
/// Chilled water: a chiller's water out to the fan coil units and chilled beams that cool the rooms,
/// and back.
///
/// A system runs at 6 °C out and 12 °C back unless set - in the US at 44 and 56 °F - and one of chilled
/// beams alone at 14 and 17 °C, warm enough not to wet the ceiling. What each pipe carries is the cooling of
/// the fan coil units and chilled beams beyond it, from their makers' data, and its water that cooling over
/// water's specific heat and the system's rise; its pipes are sized as the heating's are (<see cref="HeatingPipes"/>).
///
/// Approved Document L Volume 2 asks cooling pipework to be insulated along its whole length (4.22), so
/// that it gains no more than BS 5422's Table 10 lets it (4.23), and its condensation to be controlled
/// (4.24). Each pipe's gain and the temperature of its face are worked out by BS EN ISO 12241, as BS 5422
/// works its tables: a horizontal pipe in still air at 25 °C, its insulation a section of 0.035 W/m·K
/// - mineral wool's or nitrile rubber's at 10 °C - with a low emissivity facing (0.05), its surface
/// coefficient by natural convection, 1.25 (ΔT/D)^¼, with radiation; the pipe's wall and the water's film
/// left out. Its face is kept above the dew point of air at 25 °C and 80% - 21.3 °C, BS 5422's air for
/// condensation on chilled water pipes (Table 8). The thickness it asks is the least, in 5 mm steps as
/// sections are sold, that does both. Worked this way, a 17.2 mm pipe at 5 °C wants 23.1 mm for its
/// condensation and a 114.3 mm one 41.2, as against the 22 and 41 Rockwool works out for BS 5422's Table 8.
///
/// A chiller's seasonal energy efficiency ratio is held to Approved Document L Volume 2's Table 6.6
/// (6.33), and a fan coil unit's specific fan power to 0.4 W/(l/s) by its Table 6.9 (6.52).
/// </summary>
public static class ChilledWater
{
    /// <summary>The usual flow and return, °C: 6 out and 12 back.</summary>
    public const double UsualFlow = 6, UsualReturn = 12;

    /// <summary>A system of chilled beams alone: 14 out and 17 back, °C - above a room's dew point.</summary>
    public const double BeamFlow = 14, BeamReturn = 17;

    /// <summary>The US's usual, °C: 44 °F out and 56 °F back.</summary>
    public const double UsFlow = (44 - 32) / 1.8, UsReturn = (56 - 32) / 1.8;

    /// <summary>The air round a chilled water pipe, as BS 5422 takes it for condensation: 25 °C (Table 8) at 80% relative humidity.</summary>
    public const double Ambient = 25, Humidity = 0.80;

    /// <summary>The insulation taken: its thermal conductivity, W/m·K, and its facing's emissivity.</summary>
    public const double Conductivity = 0.035, Emissivity = 0.05;

    /// <summary>The steps sections of insulation are sold in, mm, and the thickest worked to.</summary>
    public const double Step = 5, Thickest = 150;

    private const double StefanBoltzmann = 5.670374e-8;

    /// <summary>
    /// The most a chilled water pipe may gain a metre, W/m, by its steel outside diameter, mm: BS 5422:2009 Table 10, as Approved Document L
    /// Volume 2 (4.23) cites it - its water at 10 °C or more, at 5 to 10, and at 0 to 5 (as Rockwool's guide to Part L reprints it, Table 3).
    /// </summary>
    public static readonly IReadOnlyList<(double Outside, double Ten, double Five, double Zero)> MostGains = new[]
    {
        (17.2, 2.48, 2.97, 3.47), (21.3, 2.72, 3.27, 3.81), (26.9, 3.05, 3.58, 4.18), (33.7, 3.41, 4.01, 4.60), (42.4, 3.86, 4.53, 5.11),
        (48.3, 4.11, 4.82, 5.45), (60.3, 4.78, 5.48, 6.17), (76.1, 5.51, 6.30, 6.70), (88.9, 6.17, 6.90, 7.77), (114.3, 7.28, 8.31, 9.15),
        (139.7, 8.52, 9.49, 10.45), (168.3, 9.89, 10.97, 11.86), (219.1, 12.27, 13.57, 14.61), (273.0, 14.74, 16.28, 17.48)
    };

    /// <summary>Whether a fitting cools a room from the chilled water.</summary>
    public static bool IsTerminal(ComponentForm form) => form is ComponentForm.FanCoilUnit or ComponentForm.ChilledBeam or ComponentForm.AirHandlingUnit;

    /// <summary>What a fitting on a chilled water system cools, W: a fan coil unit's or a chilled beam's, from its maker's data.</summary>
    public static double OutputOf(ComponentType type) => IsTerminal(type.Form) ? type.CoolingOutput : 0;

    /// <summary>A chilled water system's flow and return, °C: as set, or the usual.</summary>
    public static (double Flow, double Return) Design(BimDocument document, MepSystem system)
    {
        var members = MepSystems.MembersOf(document, system);
        var beams = members.Count > 0 && members.All(member => document.FindType<ComponentType>(member.TypeId)?.Form == ComponentForm.ChilledBeam);
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        var (flow, back) = beams ? (BeamFlow, BeamReturn) : us ? (UsFlow, UsReturn) : (UsualFlow, UsualReturn);
        var rise = back - flow;
        if (system.FlowTemperature > 0) flow = system.FlowTemperature;
        back = system.ReturnTemperature > flow ? system.ReturnTemperature : flow + rise;
        return (flow, back);
    }

    /// <summary>The size of a chiller's flow and return, mm: the steel pipe that carries its water at a 6 K rise within the heating pipes' limits.</summary>
    public static double ConnectionSize(double capacity)
    {
        var steel = PipeSizes.Of(PipeMaterial.GalvanisedSteel);
        if (capacity <= 0) return steel.First(size => size.Outside >= 60).Outside;
        var mass = capacity / (HeatingPipes.SpecificHeat * (UsualReturn - UsualFlow));
        return (HeatingPipes.Required(PipeMaterial.GalvanisedSteel, mass, (UsualFlow + UsualReturn) / 2) ?? steel[^1]).Outside;
    }

    // ---- insulation ------------------------------------------------------------------

    /// <summary>The dew point of air, °C, at a temperature and relative humidity (0 to 1) - Magnus's, with the constants of <see cref="Psychrometrics.Saturation"/>.</summary>
    public static double DewPoint(double celsius, double humidity)
    {
        var gamma = Math.Log(humidity) + 17.625 * celsius / (celsius + 243.04);
        return 243.04 * gamma / (17.625 - gamma);
    }

    /// <summary>The dew point a chilled water pipe's face is kept above: of air at 25 °C and 80%, °C.</summary>
    public static double DewPointKept => DewPoint(Ambient, Humidity);

    /// <summary>
    /// The most a pipe of this outside diameter (mm) carrying water this cold (°C) may gain, W/m: BS 5422's Table 10 in the band its water is in,
    /// between its rows by outside diameter - at its first row below them, at its last above.
    /// </summary>
    public static double MostGain(double outside, double water)
    {
        double Column((double Outside, double Ten, double Five, double Zero) row) => water >= 10 ? row.Ten : water >= 5 ? row.Five : row.Zero;
        if (outside <= MostGains[0].Outside) return Column(MostGains[0]);
        for (var i = 1; i < MostGains.Count; i++)
            if (outside <= MostGains[i].Outside)
            {
                var (low, high) = (MostGains[i - 1], MostGains[i]);
                return Column(low) + (Column(high) - Column(low)) * (outside - low.Outside) / (high.Outside - low.Outside);
            }

        return Column(MostGains[^1]);
    }

    /// <summary>
    /// What a horizontal pipe of this outside diameter (mm) with this much insulation (mm) round it, carrying water this cold (°C), gains in still
    /// air at 25 °C - W a metre - and how warm the face of its insulation is: BS EN ISO 12241, the insulation's face found by turns.
    /// </summary>
    public static InsulatedPipe Through(double outside, double insulation, double water)
    {
        var faced = (outside + 2 * Math.Max(0, insulation)) / 1000;
        var layer = insulation > 0 ? Math.Log(faced * 1000 / outside) / (2 * Math.PI * Conductivity) : 0;
        var air = Ambient + 273.15;
        var surface = Ambient - 1;
        var gain = 0.0;
        for (var turn = 0; turn < 200; turn++)
        {
            var difference = Math.Max(Ambient - surface, 1e-6);
            var convection = Math.Pow(faced, 3) * difference <= 10 ? 1.25 * Math.Pow(difference / faced, 0.25) : 1.21 * Math.Cbrt(difference);
            var face = surface + 273.15;
            var radiation = Emissivity * StefanBoltzmann * (air * air + face * face) * (air + face);
            var film = 1 / ((convection + radiation) * Math.PI * faced);
            gain = (Ambient - water) / (layer + film);
            var next = Ambient - gain * film;
            if (Math.Abs(next - surface) < 1e-9) break;
            surface = (surface + next) / 2;
        }

        return new InsulatedPipe(gain, surface);
    }

    /// <summary>
    /// The least insulation a pipe of this outside diameter (mm) carrying water this cold (°C) wants, mm, in the steps sections are sold in: its gain
    /// within BS 5422's Table 10 and its face above the dew point; null past the thickest worked to.
    /// </summary>
    public static double? Needed(double outside, double water)
    {
        var most = MostGain(outside, water);
        var dew = DewPointKept;
        for (var thickness = Step; thickness <= Thickest + 1e-9; thickness += Step)
            if (Through(outside, thickness, water) is var insulated && insulated.Gain <= most + 1e-9 && insulated.Surface >= dew - 1e-9)
                return thickness;
        return null;
    }

    /// <summary>The water in a chilled water pipe, °C: its system's flow, or its return on the way back.</summary>
    public static double WaterIn(BimDocument document, Pipe pipe) =>
        document.Find<MepSystem>(pipe.SystemId) is { } system ? Design(document, system) is var (flow, back) && pipe.Return ? back : flow
        : pipe.Return ? UsualReturn : UsualFlow;

    // ---- what is said and what is wanting ---------------------------------------------------

    /// <summary>The least SEER Approved Document L Volume 2's Table 6.6 asks of a chiller of this kind and capacity (W) - an absorption chiller's full-load EER.</summary>
    public static double LeastSeer(ChillerKind kind, double capacity) => kind switch
    {
        ChillerKind.Absorption => 0.7,
        ChillerKind.WaterCooled => capacity < 400_000 ? 5.0 : capacity <= 1_500_000 ? 6.0 : 6.5,
        _ => capacity < 400_000 ? 4.0 : 4.5
    };

    /// <summary>A chiller's kind and size as Table 6.6 has its row.</summary>
    private static string RowOf(ChillerKind kind, double capacity) => kind switch
    {
        ChillerKind.Absorption => "an absorption cycle chiller",
        ChillerKind.WaterCooled => capacity < 400_000 ? "a water-to-water chiller under 400 kW" : capacity <= 1_500_000 ? "a water-to-water chiller of 400 to 1500 kW" : "a water-to-water chiller over 1500 kW",
        _ => capacity < 400_000 ? "an air-cooled chiller under 400 kW" : "an air-cooled chiller of 400 kW or more"
    };

    /// <summary>The most specific fan power a fan coil unit may have, W/(l/s): Approved Document L Volume 2 Table 6.9, its rating weighted average by BS 8850.</summary>
    public const double FanCoilFanPower = 0.4;

    /// <summary>A chilled water system's cooling, as its Properties say it: its water, its fan coil units and chilled beams and what they cool, and its chiller.</summary>
    public static string Describe(BimDocument document, MepSystem system)
    {
        var (flow, back) = Design(document, system);
        var terminals = MepSystems.MembersOf(document, system).Select(member => document.FindType<ComponentType>(member.TypeId)).OfType<ComponentType>().Where(type => IsTerminal(type.Form)).ToList();
        if (terminals.Count == 0) return $"{Units.FlowAndReturn(flow, back)} - nothing on it cooling a room yet";
        var cooling = terminals.Sum(OutputOf);
        var said = $"{Units.FlowAndReturn(flow, back)} - {Count(terminals)} cooling {Units.Watts(cooling, "#,0")}";
        if (MepSystems.SourceOf(document, system) is not { } chiller || document.FindType<ComponentType>(chiller.TypeId) is not { CoolingOutput: > 0 } type) return said;
        var all = MepSystems.FedBy(document, chiller, SystemKind.ChilledWater).Sum(fed => MepSystems.MembersOf(document, fed)
            .Select(member => document.FindType<ComponentType>(member.TypeId)).OfType<ComponentType>().Sum(OutputOf));
        return $"{said}; its chiller gives {Units.Watts(type.CoolingOutput, "#,0")}, its fan coil units and chilled beams all told {all / type.CoolingOutput:P0} of it";
    }

    private static string Count(IReadOnlyList<ComponentType> terminals) => string.Join(" and ", terminals
        .GroupBy(type => type.Form switch { ComponentForm.FanCoilUnit => "fan coil unit", ComponentForm.AirHandlingUnit => "air handling unit", _ => "chilled beam" })
        .OrderBy(group => group.Key switch { "fan coil unit" => 0, "chilled beam" => 1, _ => 2 })
        .Select(group => $"{group.Count()} {group.Key}{(group.Count() == 1 ? string.Empty : "s")}"));

    /// <summary>
    /// What is wanting in the chilled water: a chiller, fan coil unit or chilled beam whose cooling is not given; in England, a chiller's SEER
    /// under Table 6.6, a fan coil unit's fan power over Table 6.9 outside a home, and a chilled water pipe not insulated as BS 5422 asks.
    /// </summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        var us = document.ProjectInformation.ClearanceStandard.IsUs();
        foreach (var component in document.All<Component>())
        {
            if (document.FindType<ComponentType>(component.TypeId) is not { } type) continue;
            switch (type.Form)
            {
                case ComponentForm.Chiller:
                    if (type.CoolingOutput <= 0)
                    {
                        yield return new MepProblem(component, "its cooling output is not set - its maker's capacity at its chilled water's temperatures, which its fan coil units and chilled beams are set against");
                        break;
                    }

                    if (us) break;
                    var least = LeastSeer(type.ChillerKind, type.CoolingOutput);
                    var ratio = type.ChillerKind == ChillerKind.Absorption ? "full-load EER" : "SEER";
                    if (type.Seer <= 0)
                        yield return new MepProblem(component, $"its {ratio} is not given - Approved Document L Volume 2 (6.33, Table 6.6) asks at least {least:0.0#} of {RowOf(type.ChillerKind, type.CoolingOutput)}");
                    else if (type.Seer < least - 1e-9)
                        yield return new MepProblem(component, $"its {ratio} is {type.Seer:0.0#} - Approved Document L Volume 2 (6.33, Table 6.6) asks at least {least:0.0#} of {RowOf(type.ChillerKind, type.CoolingOutput)}");
                    break;

                case ComponentForm.FanCoilUnit or ComponentForm.ChilledBeam:
                    if (type.CoolingOutput <= 0)
                        yield return new MepProblem(component, "its cooling output is not set - its maker's, at its system's chilled water and the room's air, is what its pipes carry");
                    if (!us && type.Form == ComponentForm.FanCoilUnit && type.SpecificFanPower > FanCoilFanPower + 1e-9 && !Domestic.Rules(document, component))
                        yield return new MepProblem(component,
                            $"its specific fan power is {type.SpecificFanPower:0.0#} W/(l/s) - Approved Document L Volume 2 (6.52, Table 6.9) keeps a fan coil unit's to {FanCoilFanPower:0.0} W/(l/s), its rating weighted average by BS 8850");
                    break;
            }
        }

        if (us) yield break;
        foreach (var pipe in document.All<Pipe>().Where(pipe => pipe.Kind == SystemKind.ChilledWater))
            if (PipeProblem(document, pipe) is { } said)
                yield return new MepProblem(pipe, said);
    }

    /// <summary>What is wanting in a chilled water pipe's insulation; null where it has enough.</summary>
    public static string? PipeProblem(BimDocument document, Pipe pipe)
    {
        var water = WaterIn(document, pipe);
        if (Needed(pipe.Diameter, water) is not { } needed || pipe.Insulation >= needed - 0.01) return null;
        var most = MostGain(pipe.Diameter, water);
        var now = Through(pipe.Diameter, pipe.Insulation, water);
        var asks = $"{needed:0} mm keeps it within BS 5422's {most:0.00} W/m (Table 10) and its face above the {DewPointKept:0.0} °C dew point of air at 25 °C and 80% (Table 8)";
        return pipe.Insulation <= 0
            ? $"not insulated: its water at {water:0.#} °C gains {now.Gain:0.0} W/m and wets it - Approved Document L Volume 2 (4.22) insulates cooling pipework along its whole length; {asks}"
            : $"insulated {pipe.Insulation:0} mm: it gains {now.Gain:0.00} W/m, its face at {now.Surface:0.0} °C - {asks} (Approved Document L Volume 2, 4.23 and 4.24)";
    }

    /// <summary>How a chilled water pipe's insulation stands, for its Properties.</summary>
    public static string DescribeInsulation(BimDocument document, Pipe pipe)
    {
        var water = WaterIn(document, pipe);
        var now = Through(pipe.Diameter, pipe.Insulation, water);
        var needed = Needed(pipe.Diameter, water);
        return $"Water at {water:0.#} °C: gains {now.Gain:0.00} W/m, its face at {now.Surface:0.0} °C" + (needed is { } mm ? $" - BS 5422 asks {mm:0} mm" : string.Empty);
    }
}
