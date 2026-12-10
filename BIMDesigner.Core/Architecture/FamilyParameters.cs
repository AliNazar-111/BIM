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
    public static (IReadOnlyDictionary<string, double> Values, IReadOnlyList<string> Problems) Evaluate(
        IReadOnlyList<FamilyParameter> parameters, double width, double depth, double height)
    {
        var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
        {
            ["Width"] = width, ["Depth"] = depth, ["Height"] = height
        };
        var byName = new Dictionary<string, FamilyParameter>(StringComparer.OrdinalIgnoreCase);
        foreach (var parameter in parameters)
            if (!string.IsNullOrWhiteSpace(parameter.Name) && !values.ContainsKey(parameter.Name.Trim()))
                byName.TryAdd(parameter.Name.Trim(), parameter);
        if (byName.Count == 0) return (values, Array.Empty<string>());

        var names = BuiltIn.Concat(byName.Keys).ToList();
        var working = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var problems = new List<string>();

        double Work(string name)
        {
            if (values.TryGetValue(name, out var known)) return known;

            var parameter = byName[name];
            if (!parameter.IsWorkedOut) return values[name] = Finite(parameter.Value);
            if (!working.Add(name)) throw new FormulaException($"{name} comes back round to itself.");

            double value;
            try
            {
                value = ScheduleFormula.Evaluate(parameter.Formula, names, field => Work(field), Unknown);
                if (!double.IsFinite(value)) throw new FormulaException("It does not come to a number.");
                if (parameter.Kind == FamilyParameterKind.YesNo) value = Math.Abs(value) > 1e-9 ? 1 : 0;
            }
            catch (FormulaException problem)
            {
                problems.Add($"{name}: {problem.Message}");
                value = Finite(parameter.Value);
            }
            finally
            {
                working.Remove(name);
            }

            return values[name] = value;
        }

        foreach (var name in byName.Keys) Work(name);
        return (values, problems);
    }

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
