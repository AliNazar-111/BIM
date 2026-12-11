using System.Text.RegularExpressions;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;

namespace BIMDesigner.Core.Architecture;

/// <summary>What a family's parameter holds: a length, a plain number, or yes or no.</summary>
public enum FamilyParameterKind
{
    /// <summary>Millimetres, shown in the project's units.</summary>
    Length,

    Number,

    /// <summary>1 for yes, 0 for no: what a solid's Shown formula reads.</summary>
    YesNo
}

/// <summary>
/// A parameter of a family of your own: a seat height, a number of shelves, whether it has arms.
/// Each type of the family has its own value - or works it out from a formula of the others and
/// the family's Width, Depth and Height - and the family's solids can be placed, sized and shown
/// by formulas of them, so a type made with a higher seat has its legs longer.
/// </summary>
public sealed class FamilyParameter
{
    public string Name { get; set; } = string.Empty;

    public FamilyParameterKind Kind { get; set; }

    /// <summary>Its value, for a type: millimetres for a length, 1 or 0 for yes or no. What a formula falls back on when it cannot be worked out.</summary>
    public double Value { get; set; }

    /// <summary>What it is worked out from, when it is: "Height - 300", "if(Width > 1200, 1, 0)". Empty for a value of its own.</summary>
    public string Formula { get; set; } = string.Empty;

    public bool IsWorkedOut => !string.IsNullOrWhiteSpace(Formula);

    /// <summary>
    /// Whether each component put down has its own value of it - a shelf set at its own height in
    /// each bookcase - rather than each type: its Value is then what a new one starts with, and it
    /// is changed in a component's Properties, not Type Properties. One worked out by a formula is
    /// worked out for each component, from its own values.
    /// </summary>
    public bool Instance { get; set; }

    public FamilyParameter Copy() => (FamilyParameter)MemberwiseClone();
}

/// <summary>A family's parameters worked out: each from its value or its formula, in the order they need each other.</summary>
public static class FamilyParameters
{
    /// <summary>What every family's formulas can read without it being added: its box, mm.</summary>
    public static readonly IReadOnlyList<string> BuiltIn = new[] { "Width", "Depth", "Height" };

    /// <summary>What a name a formula does not know is not, in what it says.</summary>
    public const string Unknown = "a parameter of this family";

    /// <summary>
    /// Every parameter's value, with Width, Depth and Height, by name - and why any formula could
    /// not be worked out, which then takes the value kept with it. A formula that comes round to
    /// itself, through others or directly, cannot be.
    /// </summary>
    /// <remarks>
    /// With formulas for the family's Width, Depth or Height - "Seat Height + 450" - those are worked
    /// out with the rest, the size given being what one falls back on. With a component's own values
    /// of its instance parameters, the type's values are worked out first and kept, and only the
    /// instance parameters worked again from the component's: what belongs to the type cannot
    /// come out differently for each one put down.
    /// </remarks>
    public static (IReadOnlyDictionary<string, double> Values, IReadOnlyList<string> Problems) Evaluate(
        IReadOnlyList<FamilyParameter> parameters, double width, double depth, double height,
        IReadOnlyDictionary<string, string>? sizeFormulas = null, IReadOnlyDictionary<string, double>? own = null)
    {
        var size = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["Width"] = width, ["Depth"] = depth, ["Height"] = height
        };
        var byName = new Dictionary<string, FamilyParameter>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in parameters)
            if (!string.IsNullOrWhiteSpace(parameter.Name) && !size.ContainsKey(parameter.Name.Trim()))
                byName.TryAdd(parameter.Name.Trim(), parameter);
        var sized = SizeFormulasOf(sizeFormulas);
        if (byName.Count == 0 && sized.Count == 0) return (size, Array.Empty<string>());

        // The type's: its sizes and every parameter as the type has them, an instance one at the value a new component starts with.
        var problems = new List<string>();
        var seed = size.Where(entry => !sized.ContainsKey(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        var values = Solve(byName, sized, size, seed, null, problems);
        problems.AddRange(Crossings(parameters, sizeFormulas));

        if (own is null || own.Count == 0 || !byName.Values.Any(parameter => parameter.Instance)) return (values, problems);

        // A component's: the type's kept, its instance parameters worked again from its own values.
        var instance = byName.Where(entry => entry.Value.Instance).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        var kept = values.Where(entry => !instance.ContainsKey(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        var more = new List<string>();
        var mine = Solve(byName, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), size, kept, own, more);
        return (mine, problems.Concat(more).Distinct().ToList());
    }

    /// <summary>
    /// The values a family's names come to, each worked out once, in the order they need each
    /// other: from what is already known, a value of its own (or a component's own, for an
    /// instance parameter), or its formula - a size's falling back on the size given.
    /// </summary>
    private static Dictionary<string, double> Solve(
        IReadOnlyDictionary<string, FamilyParameter> byName, IReadOnlyDictionary<string, string> sized, IReadOnlyDictionary<string, double> size,
        IReadOnlyDictionary<string, double> known, IReadOnlyDictionary<string, double>? own, List<string> problems)
    {
        var values = new Dictionary<string, double>(known, StringComparer.OrdinalIgnoreCase);
        var names = BuiltIn.Concat(byName.Keys).ToList();
        var working = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        double Work(string name)
        {
            if (values.TryGetValue(name, out var already)) return already;

            string formula;
            double fallback;
            var yesNo = false;
            if (sized.TryGetValue(name, out var sizeFormula))
                (formula, fallback) = (sizeFormula, size[name]);
            else
            {
                var parameter = byName[name];
                if (!parameter.IsWorkedOut)
                {
                    var value = parameter.Instance && own is not null && own.TryGetValue(name, out var mine) ? Finite(mine) : Finite(parameter.Value);
                    return values[name] = parameter.Kind == FamilyParameterKind.YesNo ? (value != 0 ? 1 : 0) : value;
                }

                (formula, fallback, yesNo) = (parameter.Formula, Finite(parameter.Value), parameter.Kind == FamilyParameterKind.YesNo);
            }

            if (!working.Add(name)) throw new FormulaException($"{name} comes back round to itself.");

            double worked;
            try
            {
                worked = ScheduleFormula.Evaluate(formula, names, field => Work(field), Unknown);
                if (!double.IsFinite(worked)) throw new FormulaException("It does not come to a number.");
                if (yesNo) worked = Math.Abs(worked) > 1e-9 ? 1 : 0;
                if (sized.ContainsKey(name) && worked <= 0)
                    throw new FormulaException($"It comes to {worked.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)}, and a family's {name.ToLowerInvariant()} must be more than nothing.");
            }
            catch (FormulaException problem)
            {
                problems.Add($"{name}: {problem.Message}");
                worked = fallback;
            }
            finally
            {
                working.Remove(name);
            }

            return values[name] = worked;
        }

        foreach (var name in sized.Keys) Work(name);
        foreach (var name in byName.Keys) Work(name);
        return values;
    }

    /// <summary>The size formulas that say anything, by Width, Depth or Height.</summary>
    private static Dictionary<string, string> SizeFormulasOf(IReadOnlyDictionary<string, string>? sizeFormulas)
    {
        var sized = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (sizeFormulas is null) return sized;
        foreach (var name in BuiltIn)
            if (sizeFormulas.TryGetValue(name, out var formula) && !string.IsNullOrWhiteSpace(formula))
                sized[name] = formula.Trim();
        return sized;
    }

    /// <summary>
    /// A family's Width, Depth and Height as their formulas make them, where they have them - each
    /// left as it is where it has none or its formula cannot be worked out.
    /// </summary>
    public static (double Width, double Depth, double Height) Size(
        IReadOnlyList<FamilyParameter> parameters, double width, double depth, double height, IReadOnlyDictionary<string, string>? sizeFormulas)
    {
        if (SizeFormulasOf(sizeFormulas).Count == 0) return (width, depth, height);
        var values = Evaluate(parameters, width, depth, height, sizeFormulas).Values;
        return (values["Width"], values["Depth"], values["Height"]);
    }

    /// <summary>Whether a formula names this - whole, not as part of a longer name.</summary>
    public static bool Reads(string? formula, string name) =>
        !string.IsNullOrWhiteSpace(formula) && name.Trim().Length > 0 &&
        Regex.IsMatch(formula, $@"(?<![\w]){Regex.Escape(name.Trim())}(?![\w])", RegexOptions.IgnoreCase);

    /// <summary>
    /// What the type has that is worked out from what each component has its own of - which it
    /// cannot follow, there being one type and many components: it takes the value a new one starts with.
    /// </summary>
    public static IEnumerable<string> Crossings(IReadOnlyList<FamilyParameter> parameters, IReadOnlyDictionary<string, string>? sizeFormulas)
    {
        var instance = parameters.Where(parameter => parameter.Instance && parameter.Name.Trim().Length > 0).Select(parameter => parameter.Name.Trim()).ToList();
        if (instance.Count == 0) yield break;

        var typeFormulas = SizeFormulasOf(sizeFormulas).Select(entry => (Name: entry.Key, Formula: entry.Value))
            .Concat(parameters.Where(parameter => !parameter.Instance && parameter.IsWorkedOut).Select(parameter => (Name: parameter.Name.Trim(), parameter.Formula)));
        foreach (var (name, formula) in typeFormulas)
            if (instance.FirstOrDefault(each => Reads(formula, each)) is { } read)
                yield return $"{name}: it is the type's, so it cannot follow {read}, which each component has its own of - it is worked out from the value a new one starts with.";
    }

    /// <summary>How Properties, Type Properties and a schedule see a family's parameter.</summary>
    public static ParameterDefinition DefinitionOf(FamilyParameter parameter, ParameterBinding binding) =>
        new(parameter.Name.Trim(),
            parameter.Kind switch { FamilyParameterKind.Length => ParameterDataType.Length, FamilyParameterKind.YesNo => ParameterDataType.YesNo, _ => ParameterDataType.Number },
            binding,
            parameter.Kind == FamilyParameterKind.Length ? ParameterGroup.Dimensions : ParameterGroup.Other);

    /// <summary>A formula of a family's parameters worked out; none where it is empty or cannot be.</summary>
    public static double? Work(string? formula, IReadOnlyDictionary<string, double> values)
    {
        if (string.IsNullOrWhiteSpace(formula)) return null;
        try
        {
            var value = ScheduleFormula.Evaluate(formula, values.Keys.ToList(), name => values.TryGetValue(name, out var v) ? v : null, Unknown);
            return double.IsFinite(value) ? value : null;
        }
        catch (FormulaException)
        {
            return null;
        }
    }

    /// <summary>Why a formula cannot be read, with the names it may use - or null where it can.</summary>
    public static string? Check(string formula, IEnumerable<string> names) =>
        ScheduleFormula.Check(formula, BuiltIn.Concat(names).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Unknown);

    private static double Finite(double value) => double.IsFinite(value) ? value : 0;
}
