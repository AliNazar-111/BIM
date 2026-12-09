using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.Core.Mep;

/// <summary>
/// Safe water in a healthcare building by Health Technical Memorandum 04-01 Part A (2016), on the water pipework drawn: a type 3 thermostatic
/// mixing valve at each shower, bath and bidet (10.59, Table 2) and none at a sink not for washing hands (Table 2); blended water within 2 m of
/// its valve (10.48); each outlet's spur within 3 m (12.5) - the pipework to it alone of its branch's bore, a larger main taken as the
/// circulating or distribution pipework; a servicing valve before each tap and WC (10.56); and hot water leaving its heater at 60°C at least
/// (10.17).
/// </summary>
public static class SafeWater
{
    private const string Htm = "Health Technical Memorandum 04-01 Part A";

    /// <summary>The most blended water downstream of a mixing valve, mm of pipework (10.48).</summary>
    public const double Blended = 2000;

    /// <summary>The longest spur from the circulating pipework or cold main to an outlet, mm of pipework (12.5).</summary>
    public const double Spur = 3000;

    /// <summary>The least temperature hot water leaves its calorifier or water heater at, °C (10.17, 10.5 Note 2) - taken where none is set.</summary>
    public const double Stored = 60;

    public static bool Applies(BimDocument document) => HealthCirculation.Applies(document);

    private static bool Has(string name, params string[] some) => some.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// An outlet Table 2 fits with a type 3 thermostatic mixing valve, and the most it is set to deliver, °C: a shower or hair-wash 41, a bath 44
    /// - 46 for assisted bathing, allowing for the cold of the bath - a bidet 38; none for any other outlet.
    /// </summary>
    public static int? Tempered(ComponentType type) => type.Form switch
    {
        ComponentForm.Shower when type.Load <= 0 => 41,
        ComponentForm.Bath => Has(type.Name, "assisted") ? 46 : 44,
        ComponentForm.Basin or ComponentForm.Sink when Has(type.Name, "bidet") => 38,
        ComponentForm.Basin or ComponentForm.Sink when Has(type.Name, "hair") => 41,
        _ => null
    };

    /// <summary>An outlet thermostatic by its name: its mixing valve part of it.</summary>
    public static bool Thermostatic(ComponentType type) => Has(type.Name, "thermostatic", "tmv");

    /// <summary>A sink not for washing hands - a kitchen's, a dirty utility's, a cleaners' room's: any sink but a scrub or hand-wash sink.</summary>
    public static bool NotForHands(ComponentType type) => type.Form == ComponentForm.Sink && !Has(type.Name, "scrub", "hand", "bidet", "hair");

    /// <summary>A tap or a WC: what a servicing valve goes before and a spur runs to.</summary>
    private static bool Outlet(ComponentType type) =>
        type.Form is ComponentForm.Basin or ComponentForm.Bath or ComponentForm.Shower or ComponentForm.Sink or ComponentForm.Toilet or ComponentForm.WallHungToilet or ComponentForm.Urinal;

    /// <summary>The temperature a hot water system's water leaves its cylinder or water heater at, °C: as set, else 60.</summary>
    public static double StoredTemperature(MepSystem system) => system.FlowTemperature > 0 ? system.FlowTemperature : Stored;

    /// <summary>What the water pipework of a healthcare building falls short of, as Health Technical Memorandum 04-01 Part A asks.</summary>
    public static IEnumerable<MepProblem> Problems(BimDocument document)
    {
        if (!Applies(document)) yield break;
        var valves = document.All<PipeValve>().GroupBy(valve => valve.PipeId).ToDictionary(group => group.Key, group => group.ToList());
        var unvalved = new Dictionary<Component, List<string>>();
        foreach (var system in document.All<MepSystem>().Where(system => system.Kind is SystemKind.ColdWater or SystemKind.HotWater).OrderBy(system => system.Kind).ThenBy(system => system.Name, NaturalOrder.Instance))
        {
            var hot = system.Kind == SystemKind.HotWater;

            // 10.17, 10.5 Note 2: 60°C out of the calorifier or water heater.
            if (hot && StoredTemperature(system) < Stored - 1e-6)
                yield return new MepProblem(system, $"its hot water leaves the heater at {StoredTemperature(system):0}°C - {Htm} (10.17, 10.5) asks 60°C at least out of a calorifier or water heater, and 55°C on the flow and return to every outlet, against Legionella");

            if (PipeNetworks.PipesOf(document, system).Count == 0) continue;
            var network = PipeNetworks.Trace(document, system);
            foreach (var fitting in MepSystems.MembersOf(document, system).Where(member => network.FirstPipe.ContainsKey(member)))
            {
                if (document.FindType<ComponentType>(fitting.TypeId) is not { } type || !Outlet(type)) continue;
                var path = PipeValves.PathOf(network, fitting);
                var own = path.TakeWhile(step => network.Loads[step.Pipe].Fittings <= 1).ToList();

                // Its spur: the pipework to it alone of its branch's bore - a larger main taken as the circulating or distribution pipework.
                var branch = path.Count == 0 ? 0 : path[0].Pipe.Diameter;
                var on = path.SelectMany(step => (valves.GetValueOrDefault(step.Pipe.Id) ?? []).Select(valve => (Valve: valve, From: PipeValves.FromFitting(document, network, step.Pipe, valve, step.From)))).ToList();

                // 12.5: the spur - the pipework to it alone - within 3 m of the circulating pipework or the cold main.
                var spur = own.TakeWhile(step => step.Pipe.Diameter <= branch + 0.5).Sum(step => step.Pipe.Length);
                if (spur > Spur + 1e-6)
                    yield return new MepProblem(fitting, $"its {(hot ? "hot" : "cold")} water spur, the pipework to it alone, is {Units.Metres(spur, "0.0")} - {Htm} (12.5) keeps the spur from the circulating pipework or cold water main to an outlet within 3 m, insulated, against water standing in it");

                // 10.56: a service isolation valve before each tap and WC - a WC's cistern on the cold already asked one by the Water Fittings Regulations.
                var mine = own.Select(step => step.Pipe.Id).ToHashSet();
                if ((hot || type.Form is not (ComponentForm.Toilet or ComponentForm.WallHungToilet)) && !on.Any(entry => entry.Valve.Kind is ValveKind.Servicing or ValveKind.Stop && mine.Contains(entry.Valve.PipeId)))
                {
                    if (!unvalved.TryGetValue(fitting, out var services)) unvalved[fitting] = services = new List<string>();
                    services.Add(hot ? "hot" : "cold");
                }

                if (!hot) continue;

                // 10.59, Table 2: a type 3 TMV at a shower, bath or bidet; none at a sink not for washing hands; 10.48: blended water within 2 m of it.
                var mixing = on.Where(entry => entry.Valve.Kind == ValveKind.ThermostaticMixing).OrderBy(entry => entry.From).ToList();
                if (mixing.Count == 0)
                {
                    if (Tempered(type) is { } most && !Thermostatic(type))
                        yield return new MepProblem(fitting, $"no thermostatic mixing valve on its hot water - {Htm} (10.59, Table 2) asks a type 3 TMV at a shower, set to 41°C, at a bath, 44°C - 46°C for assisted bathing - and at a bidet, 38°C; here {most}°C");
                    continue;
                }

                if (NotForHands(type))
                    yield return new MepProblem(fitting, $"a thermostatic mixing valve is on its hot water - {Htm} (Table 2) asks none at an outlet not for washing hands, a sink in a kitchen, dirty utility or cleaners' room, its water as hot as the heater gives it, with a warning sign");
                if (mixing[0].From > Blended + 1e-6)
                    yield return new MepProblem(fitting, $"its thermostatic mixing valve is {Units.Metres(mixing[0].From, "0.0")} back along its pipework - {Htm} (10.48) keeps blended water within 2 m of the mixing valve, the valve as close to the outlet as it can be, and no central blending");
            }
        }

        foreach (var (fitting, services) in unvalved)
            yield return new MepProblem(fitting, $"no servicing valve on the {string.Join(" or ", services)} water pipework to it alone - {Htm} (10.56) fits service isolation valves on all pipework before sanitary tapware and WCs, for servicing, repair and replacement");
    }
}
