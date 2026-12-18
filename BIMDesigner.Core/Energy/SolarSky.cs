namespace BIMDesigner.Core.Energy;

/// <summary>
/// The sun and the sky over an hour as they fall on a surface: the sun straight at it, with the bright ring round the sun taken as coming
/// from it; the rest of the sky's dome; the brighter or darker band at the horizon; and what the ground throws back up.
///
/// Perez and others' model of the sky (1990) with Perez's coefficients of 1999 as EnergyPlus publishes them: how clear the sky is, from the
/// sun straight on against the sky's, and how bright, from the sky's against the sun's outside the atmosphere.
/// </summary>
public readonly record struct SolarSky(double Altitude, double Azimuth, double Beam, double Dome, double Horizon, double Global)
{
    private const double Rad = Math.PI / 180;

    /// <summary>The share of the sun on the level that the ground throws back: grass and paving.</summary>
    public const double Albedo = 0.2;

    private static readonly double[] Clearness = { 1.065, 1.23, 1.5, 1.95, 2.8, 4.5, 6.2 };

    private static readonly double[][] Around =
    {
        new[] { -0.0083117, 0.1299457, 0.3296958, 0.5682053, 0.8730280, 1.1326077, 1.0601591, 0.6777470 },
        new[] { 0.5877285, 0.6825954, 0.4868735, 0.1874525, -0.3920403, -1.2367284, -1.5999137, -0.3272588 },
        new[] { -0.0620636, -0.1513752, -0.2210958, -0.2951290, -0.3616149, -0.4118494, -0.3589221, -0.2504286 }
    };

    private static readonly double[][] Along =
    {
        new[] { -0.0596012, -0.0189325, 0.0554140, 0.1088631, 0.2255647, 0.2877813, 0.2642124, 0.1561313 },
        new[] { 0.0721249, 0.0659650, -0.0639588, -0.1519229, -0.4620442, -0.8230357, -1.1272340, -1.3765031 },
        new[] { -0.0220216, -0.0288748, -0.0260542, -0.0139754, 0.0012448, 0.0558651, 0.1310694, 0.2506212 }
    };

    /// <summary>The sky over an hour, the sun at an altitude and an azimuth, degrees, in the middle of it.</summary>
    public static SolarSky Of(WeatherHour hour, double altitude, double azimuth)
    {
        var (normal, diffuse) = (hour.Normal, hour.Diffuse);
        if (altitude <= 0) return new SolarSky(altitude, azimuth, 0, diffuse, 0, hour.Global);
        if (diffuse <= 0) return new SolarSky(altitude, azimuth, normal, 0, 0, hour.Global);

        var zenith = (90 - altitude) * Rad;
        var cube = 1.041 * zenith * zenith * zenith;
        var clear = ((diffuse + normal) / diffuse + cube) / (1 + cube);
        var bin = 0;
        while (bin < Clearness.Length && clear > Clearness[bin]) bin++;
        var mass = 1 / (Math.Sin(altitude * Rad) + 0.50572 * Math.Pow(altitude + 6.07995, -1.6364));
        var bright = diffuse * mass / 1353;
        var around = Math.Clamp(Around[0][bin] + Around[1][bin] * bright + Around[2][bin] * zenith, 0, 1);
        var along = Along[0][bin] + Along[1][bin] * bright + Along[2][bin] * zenith;
        return new SolarSky(altitude, azimuth, normal + diffuse * around / Math.Max(0.087, Math.Cos(zenith)), diffuse * (1 - around), diffuse * along, hour.Global);
    }

    /// <summary>The cosine of the angle the sun strikes a surface at, off square: nought behind it. Its tilt is from the level facing up, its bearing the way it faces from north, degrees.</summary>
    public double Facing(double tilt, double bearing) =>
        Altitude <= 0 ? 0 : Math.Max(0, Math.Cos(tilt * Rad) * Math.Sin(Altitude * Rad) + Math.Sin(tilt * Rad) * Math.Cos(Altitude * Rad) * Math.Cos((Azimuth - bearing) * Rad));

    /// <summary>The sun straight on a surface and the sky and ground's on it, W/m², with so much of the sun reaching it past what stands in its way, and so much of the sky.</summary>
    public (double Direct, double Diffuse) On(double tilt, double bearing, double sunlit = 1, double open = 1)
    {
        var (level, upright) = (Math.Cos(tilt * Rad), Math.Sin(tilt * Rad));
        var sky = Math.Max(0, Dome * (1 + level) / 2 + Horizon * upright) * open;
        return (Beam * Facing(tilt, bearing) * sunlit, sky + Global * Albedo * (1 - level) / 2);
    }
}

/// <summary>
/// How much of what glass lets through square on it still lets through at an angle, by Karlsson and Roos's formula (2000) for ordinary glass:
/// nearly all to 45°, some nine tenths at 60°, nothing edge on.
/// </summary>
public static class GlassAngle
{
    private static readonly double[] Spread = { 0, OverSky(1), OverSky(2), OverSky(3) };

    /// <summary>At an angle, by the cosine of it off square, for one to three panes.</summary>
    public static double At(double cosine, int panes)
    {
        const double q = 4;
        var p = Math.Clamp(panes, 1, 3);
        var z = Math.Acos(Math.Clamp(cosine, 0, 1)) / (Math.PI / 2);
        var (a, b) = (8.0, 0.25 / q);
        return Math.Clamp(1 - a * Math.Pow(z, 5.2 + 0.7 * q) - b * z * z - (1 - a - b) * Math.Pow(z, 5.26 + 0.06 * p + (0.73 + 0.04 * p) * q), 0, 1);
    }

    /// <summary>For light from all over the sky alike.</summary>
    public static double Diffuse(int panes) => Spread[Math.Clamp(panes, 1, 3)];

    private static double OverSky(int panes)
    {
        const int parts = 900;
        double sum = 0;
        for (var i = 0; i < parts; i++)
        {
            var angle = (i + 0.5) / parts * Math.PI / 2;
            sum += At(Math.Cos(angle), panes) * Math.Sin(2 * angle);
        }

        return sum / parts * Math.PI / 2;
    }
}

/// <summary>
/// What stands between a surface and the sky - reveals, overhangs, balconies, other buildings - as the share of it each part of the sky lights:
/// by altitude, every six degrees from 3° up, and round the compass every ten.
/// </summary>
public sealed class SkyShade
{
    /// <summary>The parts of the sky asked about: rows up, and round the compass.</summary>
    public const int Rows = 15, Columns = 36;

    private readonly double[,] _lit;

    /// <summary>A table of the share lit, and the surface's tilt and bearing, degrees, for the share of the sky's light that still reaches it.</summary>
    public SkyShade(double[,] lit, double tilt, double bearing)
    {
        if (lit.GetLength(0) != Rows || lit.GetLength(1) != Columns) throw new ArgumentException("A sky shade is 15 rows by 36.", nameof(lit));
        _lit = lit;
        double all = 0, open = 0;
        for (var row = 0; row < Rows; row++)
        for (var column = 0; column < Columns; column++)
        {
            var (altitude, azimuth) = Towards(row, column);
            var weight = new SolarSky(altitude, azimuth, 0, 0, 0, 0).Facing(tilt, bearing) * Math.Cos(altitude * Math.PI / 180);
            all += weight;
            open += weight * lit[row, column];
        }

        Open = all > 0 ? open / all : 1;
    }

    /// <summary>The share of the sky's even light that reaches the surface.</summary>
    public double Open { get; }

    /// <summary>The way to a part of the sky, degrees: its altitude, and its azimuth round from north.</summary>
    public static (double Altitude, double Azimuth) Towards(int row, int column) => (3 + 6.0 * row, 10.0 * column);

    /// <summary>The share of the surface in the sun with the sun at an altitude and an azimuth, degrees.</summary>
    public double Sunlit(double altitude, double azimuth)
    {
        var up = Math.Clamp((altitude - 3) / 6, 0, Rows - 1);
        var round = ((azimuth % 360 + 360) % 360) / 10;
        var (row, column) = (Math.Min((int)up, Rows - 2), (int)round % Columns);
        var (u, r) = (up - row, round - Math.Floor(round));
        var next = (column + 1) % Columns;
        return (1 - u) * ((1 - r) * _lit[row, column] + r * _lit[row, next]) + u * ((1 - r) * _lit[row + 1, column] + r * _lit[row + 1, next]);
    }
}
