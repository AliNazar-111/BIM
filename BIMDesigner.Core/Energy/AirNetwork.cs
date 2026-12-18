namespace BIMDesigner.Core.Energy;

/// <summary>What an opening's rule is asked by: the hour of the year and of the day (0 for midnight to one), the room's operative temperature now and as it was at 11 pm, and the air's outside, °C.</summary>
public readonly record struct OpeningMoment(int HourOfYear, int HourOfDay, double Room, double AtEleven, double Outside);

/// <summary>
/// An opening air passes through, between a room and outside or between two rooms: its equivalent area, m², fully open; its height and the
/// height of its middle, m; the way it faces, degrees from north - none for one in a roof, or between rooms; and how far it is open, by its
/// rule. Level - a stairwell, its first room the one below - it passes air up and down only as the rooms' pressures push it, or where the air below is the warmer.
/// </summary>
public sealed class AirOpening
{
    /// <summary>In place of a room: outside.</summary>
    public const int Outside = -1;

    public required string Name { get; init; }

    public required int From { get; init; }

    public int To { get; init; } = Outside;

    public required double Area { get; init; }

    public double Height { get; init; }

    public double Middle { get; init; }

    public double? Bearing { get; init; }

    public bool Level { get; init; }

    /// <summary>How far open it is, 0 to 1; none given, always.</summary>
    public Func<OpeningMoment, double>? Rule { get; init; }
}

/// <summary>Air passing from one room to another, or from outside, kg/s.</summary>
public readonly record struct AirFlow(int From, int To, double Mass);

/// <summary>
/// The air moving through a home: the pressure in each room at which as much comes in as goes out, the wind pushing at one side and the warmth
/// of the rooms lifting it through the rest, and from that the air through each opening.
///
/// Each opening passes Cd·A·√(2·Δp·ρ), Cd 0.62 of its equivalent area - that of a sharp-edged hole. An upright one is taken as two halves, a
/// little over a fifth of its height above and below its middle, so air comes in at the bottom and out at the top as it does, and one window
/// alone passes Cd·A/3·√(g·H·ΔT/T) - the textbook's single-sided ventilation. A room's windows are never taken to exchange less than 0.025·A·V, the
/// wind's own stirring at openings on one side (BS 5925). Wind on a wall by Swami and Chandra's average over its face (1988); on a roof, a lift of half
/// the wind's pressure.
/// </summary>
public sealed class AirNetwork
{
    /// <summary>The discharge coefficient of a sharp-edged hole; gravity, m/s²; the air's specific heat, J/kgK.</summary>
    public const double Discharge = 0.62, Gravity = 9.81, SpecificHeat = 1006;

    /// <summary>The pressure difference under which flow is taken in proportion to it, Pa, so a still room has an answer.</summary>
    private const double Still = 5e-4;

    private readonly AirOpening[] _openings;
    private readonly int[] _index;
    private readonly int[] _rooms;
    private readonly double[] _pressures;
    private readonly double[] _leak;
    private readonly double _sideRatio;

    private readonly double[] _residual;
    private readonly double[] _step;
    private readonly double[] _trial;
    private readonly double[] _density;
    private readonly double[] _fresh;
    private readonly double[] _stirred;
    private readonly double[,] _slope;
    private readonly List<AirFlow> _flows = new();

    /// <summary>A network of some rooms, by their numbers among all of a building's, the openings among them and to outside, and what each leaks, kg/s for each Pa.</summary>
    public AirNetwork(IReadOnlyList<int> rooms, int all, IEnumerable<AirOpening> openings, IReadOnlyList<double> leak, double sideRatio = 1)
    {
        _rooms = rooms.ToArray();
        _index = Enumerable.Repeat(-1, all).ToArray();
        for (var i = 0; i < _rooms.Length; i++) _index[_rooms[i]] = i;
        _openings = openings.Where(opening => _index[opening.From] >= 0 && (opening.To == AirOpening.Outside || _index[opening.To] >= 0)).ToArray();
        _pressures = new double[_rooms.Length];
        _leak = leak.Select(each => Math.Max(each, 1e-7)).ToArray();
        _sideRatio = sideRatio;
        (_residual, _step, _trial, _density) = (new double[_rooms.Length], new double[_rooms.Length], new double[_rooms.Length], new double[_rooms.Length]);
        (_fresh, _stirred) = (new double[_rooms.Length], new double[_rooms.Length]);
        _slope = new double[_rooms.Length, _rooms.Length];
    }

    /// <summary>The average pressure on a wall's face, as a share of the wind's own, with the wind from an angle off square to it, degrees, and the wall's length over the wall beside it's.</summary>
    public static double PressureOn(double angle, double sideRatio = 1)
    {
        var a = Math.Abs(((angle % 360) + 540) % 360 - 180) * Math.PI / 180;
        var g = Math.Log(Math.Max(0.05, sideRatio));
        var (half, whole) = (Math.Sin(a / 2), Math.Sin(a));
        var inside = 1.248 - 0.703 * half - 1.175 * whole * whole + 0.131 * Math.Pow(Math.Sin(2 * a * g), 3) + 0.769 * Math.Cos(a / 2) + 0.07 * g * g * half * half + 0.717 * Math.Cos(a / 2) * Math.Cos(a / 2);
        return 0.6 * Math.Log(Math.Max(0.05, inside));
    }

    /// <summary>The air's density at a temperature, °C, and the air pressure, Pa.</summary>
    public static double Density(double temperature, double pressure) => pressure / (287.05 * (temperature + 273.15));

    /// <summary>How far open each opening is now.</summary>
    public double[] Shares(Func<AirOpening, double> share) => Array.ConvertAll(_openings, opening => opening.Rule is null ? 1 : Math.Clamp(share(opening), 0, 1));

    /// <summary>
    /// The air through each opening, with the rooms at their temperatures, °C, by their numbers; the air outside and its pressure; the wind at
    /// the roof's height, m/s, and where from; how far each opening is open; and the air fans bring each room less what they take from it, kg/s.
    /// </summary>
    public IReadOnlyList<AirFlow> Solve(double[] temperatures, double outside, double atmosphere, double wind, double from, double[] shares, double[] fans)
    {
        var n = _rooms.Length;
        var open = Density(outside, atmosphere);
        var gust = 0.5 * open * wind * wind;
        for (var i = 0; i < n; i++) _density[i] = Density(temperatures[_rooms[i]], atmosphere);

        var residual = Balance(_pressures, true);
        for (var round = 0; round < 60 && residual.Worst > 1e-6 + 2e-4 * residual.Moving; round++)
        {
            for (var i = 0; i < n; i++) _step[i] = -_residual[i];
            Solve(_slope, _step, n);

            // Newton's step, halved until it leaves less unbalanced.
            var share = 1.0;
            var before = residual.Sum;
            for (var halving = 0;; halving++)
            {
                for (var i = 0; i < n; i++) _trial[i] = _pressures[i] + share * _step[i];
                residual = Balance(_trial, false);
                if (residual.Sum < before * (1 - 0.1 * share) || halving == 12) break;
                share /= 2;
            }

            Array.Copy(_trial, _pressures, n);
            residual = Balance(_pressures, true);
        }

        _flows.Clear();
        Array.Clear(_fresh);
        Array.Clear(_stirred);
        for (var o = 0; o < _openings.Length; o++)
        {
            var opening = _openings[o];
            if (shares[o] <= 0) continue;
            for (var half = 0; half < Halves(opening); half++)
            {
                var (mass, _) = Through(o, half, _pressures, false);
                if (mass > 0) _flows.Add(new AirFlow(opening.From, opening.To, mass));
                else if (mass < 0) _flows.Add(new AirFlow(opening.To, opening.From, -mass));
                if (opening.To == AirOpening.Outside && mass < 0) _fresh[_index[opening.From]] -= mass;
            }

            if (opening.To == AirOpening.Outside) _stirred[_index[opening.From]] += 0.025 * opening.Area * shares[o] * wind * open;
            else if (opening.Level)
            {
                // Warmer air under cooler: the two change places through a level opening (Epstein 1988), whatever the pressures pass.
                var (a, b) = (_index[opening.From], _index[opening.To]);
                var lighter = (_density[b] - _density[a]) / ((_density[a] + _density[b]) / 2);
                if (lighter > 0)
                {
                    var swapped = 0.055 * Math.Sqrt(Gravity * lighter * Math.Pow(opening.Area * shares[o], 2.5)) * _density[a];
                    _flows.Add(new AirFlow(opening.From, opening.To, swapped));
                    _flows.Add(new AirFlow(opening.To, opening.From, swapped));
                }
            }
        }

        for (var i = 0; i < n; i++)
        {
            if (_fresh[i] >= _stirred[i]) continue;
            _flows.Add(new AirFlow(AirOpening.Outside, _rooms[i], _stirred[i] - _fresh[i]));
            _flows.Add(new AirFlow(_rooms[i], AirOpening.Outside, _stirred[i] - _fresh[i]));
        }

        return _flows;

        static int Halves(AirOpening opening) => opening.Height > 0 && !opening.Level ? 2 : 1;

        // The air from the opening's room to the other side through one half of it, kg/s, and how it changes with the pressure difference.
        (double Mass, double Slope) Through(int at, int half, double[] pressures, bool slope)
        {
            var opening = _openings[at];
            var a = _index[opening.From];
            var halves = Halves(opening);
            var height = opening.Middle + (halves == 2 ? (half == 0 ? -1 : 1) * 2.0 / 9 * opening.Height : 0);
            double beyond, theirs;
            if (opening.To == AirOpening.Outside)
            {
                theirs = open;
                beyond = -open * Gravity * height + gust * (opening.Bearing is { } bearing ? PressureOn(from - bearing, _sideRatio) : -0.5);
            }
            else
            {
                theirs = _density[_index[opening.To]];
                beyond = pressures[_index[opening.To]] - theirs * Gravity * height;
            }

            var x = pressures[a] - _density[a] * Gravity * height - beyond;
            var area = Discharge * opening.Area * shares[at] / halves * Math.Sqrt(2 * (x >= 0 ? _density[a] : theirs));
            var square = x * x + Still * Still;
            return (area * x * Math.Pow(square, -0.25), slope ? area * Math.Pow(square, -1.25) * (x * x / 2 + Still * Still) : 0);
        }

        (double Worst, double Sum, double Moving) Balance(double[] pressures, bool slope)
        {
            if (slope) Array.Clear(_slope);
            double moving = 0;
            for (var i = 0; i < n; i++)
            {
                var leaks = _leak[i] * pressures[i];
                _residual[i] = fans[i] - leaks;
                moving = Math.Max(moving, Math.Abs(fans[i]));
                if (slope) _slope[i, i] = -_leak[i];
            }

            for (var o = 0; o < _openings.Length; o++)
            {
                if (shares[o] <= 0) continue;
                var (a, b) = (_index[_openings[o].From], _openings[o].To == AirOpening.Outside ? -1 : _index[_openings[o].To]);
                for (var half = 0; half < Halves(_openings[o]); half++)
                {
                    var (mass, rate) = Through(o, half, pressures, slope);
                    moving = Math.Max(moving, Math.Abs(mass));
                    _residual[a] -= mass;
                    if (b >= 0) _residual[b] += mass;
                    if (!slope) continue;
                    _slope[a, a] -= rate;
                    if (b < 0) continue;
                    _slope[a, b] += rate;
                    _slope[b, a] += rate;
                    _slope[b, b] -= rate;
                }
            }

            double worst = 0, sum = 0;
            for (var i = 0; i < n; i++)
            {
                worst = Math.Max(worst, Math.Abs(_residual[i]));
                sum += Math.Abs(_residual[i]);
            }

            return (worst, sum, moving);
        }
    }

    /// <summary>Solves a set of simultaneous equations in place, the answer left in the right-hand side.</summary>
    internal static void Solve(double[,] matrix, double[] right, int n)
    {
        for (var k = 0; k < n; k++)
        {
            var pivot = k;
            for (var i = k + 1; i < n; i++)
                if (Math.Abs(matrix[i, k]) > Math.Abs(matrix[pivot, k])) pivot = i;
            if (pivot != k)
            {
                for (var j = k; j < n; j++) (matrix[k, j], matrix[pivot, j]) = (matrix[pivot, j], matrix[k, j]);
                (right[k], right[pivot]) = (right[pivot], right[k]);
            }

            var diagonal = matrix[k, k];
            if (Math.Abs(diagonal) < 1e-300) continue;
            for (var i = k + 1; i < n; i++)
            {
                var factor = matrix[i, k] / diagonal;
                if (factor == 0) continue;
                for (var j = k; j < n; j++) matrix[i, j] -= factor * matrix[k, j];
                right[i] -= factor * right[k];
            }
        }

        for (var i = n - 1; i >= 0; i--)
        {
            var sum = right[i];
            for (var j = i + 1; j < n; j++) sum -= matrix[i, j] * right[j];
            right[i] = Math.Abs(matrix[i, i]) < 1e-300 ? 0 : sum / matrix[i, i];
        }
    }
}
