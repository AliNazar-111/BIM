using System.Globalization;
using System.Text.RegularExpressions;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Core.Documents;

/// <summary>
/// Where the project is on the earth: its site's latitude and longitude, the map grid it is set out on (a projected
/// coordinate reference system, such as British National Grid, EPSG:27700), where the model's origin is on that grid -
/// its survey point - and which way the grid's north is on the plan. The IFC it writes carries all of it, as IfcSite's
/// reference latitude, longitude and elevation and an IfcMapConversion to an IfcProjectedCRS (IFC4 8.18.3.6, 8.18.3.9),
/// and the IFC it reads gives it back; linked models placed by survey point and pictures put by their world files are
/// set out by it too.
///
/// The model's own coordinates are millimetres east and north of its origin, up the plan; a point of the plan is on the
/// grid at the survey point plus the point turned by the grid's angle - the plan's x axis lying (cos g, sin g) in eastings
/// and northings, g the angle grid north is clockwise from up the plan.
/// </summary>
public static class Georeference
{
    /// <summary>
    /// Where the model's origin is on the map grid, mm east and north: as set, or - none set - the survey offset a model
    /// brought from a national grid was moved by, or a world file's picture set. None where neither says.
    /// </summary>
    public static Vector2D? Origin(ProjectInformation project) =>
        project.MapEasting is { } easting && project.MapNorthing is { } northing
            ? new Vector2D(easting * 1000, northing * 1000)
            : project.SurveyOffset.Length > 1 ? project.SurveyOffset : null;

    /// <summary>How far grid north is turned from up the plan, degrees clockwise: as set, or true north's.</summary>
    public static double GridAngle(ProjectInformation project) => project.GridNorth ?? project.TrueNorth;

    /// <summary>The model's frame on the grid: its origin there, mm (the survey offset where nothing places it), and the grid's angle.</summary>
    public static (Vector2D Origin, double Angle) Frame(ProjectInformation project) =>
        (Origin(project) ?? project.SurveyOffset, GridAngle(project));

    /// <summary>A point of the plan, mm, on the grid, mm east and north.</summary>
    public static Point2D ToGrid(ProjectInformation project, Point2D point)
    {
        var (origin, angle) = Frame(project);
        var (cos, sin) = CosSin(angle);
        return new Point2D(origin.X + point.X * cos - point.Y * sin, origin.Y + point.X * sin + point.Y * cos);
    }

    /// <summary>A point on the grid, mm east and north, on the plan.</summary>
    public static Point2D FromGrid(ProjectInformation project, Point2D grid)
    {
        var (origin, angle) = Frame(project);
        var (cos, sin) = CosSin(angle);
        var (x, y) = (grid.X - origin.X, grid.Y - origin.Y);
        return new Point2D(x * cos + y * sin, -x * sin + y * cos);
    }

    /// <summary>
    /// The IfcMapConversion for the IFC written: eastings and northings, metres, of the file's own origin - the model's
    /// placed at its survey offset, as it always has been, so a file read by a program that knows nothing of maps still lines
    /// up with one written before - and the direction of the file's x axis on the grid. None without a map grid named, or
    /// with nowhere on it for the origin.
    /// </summary>
    public static (double Eastings, double Northings, double Abscissa, double Ordinate)? MapConversion(ProjectInformation project)
    {
        if (string.IsNullOrWhiteSpace(project.MapCrs) || Origin(project) is not { } origin) return null;
        var (cos, sin) = CosSin(GridAngle(project));
        var shift = project.SurveyOffset;
        var turned = new Vector2D(shift.X * cos - shift.Y * sin, shift.X * sin + shift.Y * cos);
        var unit = MetresPer(project.MapUnit) * 1000;
        return ((origin.X - turned.X) / unit, (origin.Y - turned.Y) / unit, cos, sin);
    }

    /// <summary>Metres in a unit of a map grid: the foot 0.3048, the US survey foot 1200/3937.</summary>
    public static double MetresPer(MapUnit unit) => unit switch
    {
        MapUnit.Foot => 0.3048,
        MapUnit.UsSurveyFoot => 1200.0 / 3937,
        _ => 1
    };

    /// <summary>The map conversion's scale: a millimetre of the model in the grid's unit - 0.001 for metres.</summary>
    public static double Scale(ProjectInformation project) => 0.001 / MetresPer(project.MapUnit);

    /// <summary>The unit a map conversion read from a file names, by how many metres it is.</summary>
    public static MapUnit UnitOf(double metresPerUnit) =>
        Math.Abs(metresPerUnit - 1200.0 / 3937) < 2e-7 ? MapUnit.UsSurveyFoot : Math.Abs(metresPerUnit - 0.3048) < 2e-7 ? MapUnit.Foot : MapUnit.Metre;

    /// <summary>A unit's name, as a map grid's is written: "m", "ft", "ftUS".</summary>
    public static string Short(MapUnit unit) => unit switch { MapUnit.Foot => "ft", MapUnit.UsSurveyFoot => "ftUS", _ => "m" };

    /// <summary>Grid north at the site worked out: true north turned by the grid's convergence there - none where the grid or the site does not give it.</summary>
    public static double? GridNorthAtSite(ProjectInformation project) =>
        Convergence(project) is { } gamma ? Normalised(project.TrueNorth + gamma) : null;

    /// <summary>The survey point and grid angle a map conversion read from a file gives: its origin on the grid, m, and grid north's angle.</summary>
    public static (double Easting, double Northing, double GridNorth) FromMapConversion(
        double eastings, double northings, double abscissa, double ordinate, double scale, Vector2D shiftInFileUnits, double metresPerMapUnit)
    {
        var angle = Math.Atan2(ordinate, abscissa);
        var length = Math.Sqrt(abscissa * abscissa + ordinate * ordinate);
        var (cos, sin) = length > 0 ? (abscissa / length, ordinate / length) : (1.0, 0.0);
        var (x, y) = (shiftInFileUnits.X * scale, shiftInFileUnits.Y * scale);
        return ((eastings + x * cos - y * sin) * metresPerMapUnit, (northings + x * sin + y * cos) * metresPerMapUnit, Normalised(angle * 180 / Math.PI));
    }

    /// <summary>The site's latitude and longitude, degrees north and east, where both are set.</summary>
    public static (double Latitude, double Longitude)? Site(ProjectInformation project) =>
        project.Render.Latitude is { } latitude && project.Render.Longitude is { } longitude ? (latitude, longitude) : null;

    /// <summary>
    /// The angle grid north is east of true north at the site, degrees - the grid's convergence, tan γ = tan(λ - λ0) sin φ on
    /// a transverse Mercator grid - for British National Grid (central meridian 2° W) and UTM zones; none for another grid, or
    /// a site not placed. Under 3.5° anywhere in Great Britain.
    /// </summary>
    public static double? Convergence(ProjectInformation project)
    {
        if (Site(project) is not var (latitude, longitude) || CentralMeridian(project.MapCrs) is not { } meridian) return null;
        var gamma = Math.Atan(Math.Tan((longitude - meridian) * Math.PI / 180) * Math.Sin(latitude * Math.PI / 180));
        return gamma * 180 / Math.PI;
    }

    /// <summary>A transverse Mercator grid's central meridian, degrees east: British National Grid's, or a UTM zone's (WGS 84 or ETRS89).</summary>
    public static double? CentralMeridian(string crs)
    {
        if (Code(crs) is not { } code) return null;
        if (code == 27700) return -2;
        if (code is >= 32601 and <= 32660) return -183 + 6 * (code - 32600);
        if (code is >= 32701 and <= 32760) return -183 + 6 * (code - 32700);
        if (code is >= 25828 and <= 25838) return -183 + 6 * (code - 25800);
        return null;
    }

    /// <summary>The EPSG code a coordinate reference system is named by - "EPSG:27700", "epsg 27700", "27700" - or none.</summary>
    public static int? Code(string? crs)
    {
        var match = Regex.Match(crs ?? string.Empty, @"^\s*(?:EPSG\s*:?\s*)?(\d{4,6})\s*$", RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var code) ? code : null;
    }

    /// <summary>A coordinate reference system's name as written: "EPSG:" and its code where it is one, as typed where not.</summary>
    public static string Named(string? crs) =>
        Code(crs) is { } code ? $"EPSG:{code}" : (crs ?? string.Empty).Trim();

    /// <summary>What IfcProjectedCRS says of a grid known here: its geodetic and vertical datums, its projection and zone.</summary>
    public static (string? Description, string? Geodetic, string? Vertical, string? Projection, string? Zone) Describe(string crs)
    {
        var code = Code(crs);
        if (code == 27700) return ("OSGB 1936 / British National Grid", "OSGB36", "ODN", "Transverse Mercator", null);
        if (code is >= 32601 and <= 32660) return ($"WGS 84 / UTM zone {code - 32600}N", "WGS84", null, "UTM", $"{code - 32600}N");
        if (code is >= 32701 and <= 32760) return ($"WGS 84 / UTM zone {code - 32700}S", "WGS84", null, "UTM", $"{code - 32700}S");
        if (code is >= 25828 and <= 25838) return ($"ETRS89 / UTM zone {code - 25800}N", "ETRS89", null, "UTM", $"{code - 25800}N");
        return (null, null, null, null, null);
    }

    /// <summary>Whether everything that places the project on the earth is known: a map grid, its survey point on it, and the site's latitude and longitude.</summary>
    public static bool Complete(ProjectInformation project) =>
        !string.IsNullOrWhiteSpace(project.MapCrs) && Origin(project) is not null && Site(project) is not null;

    /// <summary>The project's georeference in a line - what it is, or what is missing from it.</summary>
    public static string Status(ProjectInformation project)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(project.MapCrs)) missing.Add("no map coordinate system");
        if (Origin(project) is null) missing.Add("no survey point easting and northing");
        if (Site(project) is null) missing.Add("no site latitude and longitude");

        var said = new List<string>();
        if (!string.IsNullOrWhiteSpace(project.MapCrs)) said.Add(Named(project.MapCrs));
        if (Origin(project) is { } origin)
        {
            var unit = MetresPer(project.MapUnit) * 1000;
            said.Add($"origin at E {origin.X / unit:#,0.000} {Short(project.MapUnit)}, N {origin.Y / unit:#,0.000} {Short(project.MapUnit)}, {project.SiteAltitude:0.###} m above datum");
        }
        said.Add($"grid north {GridAngle(project):0.###}° clockwise from up the plan{(project.GridNorth is null ? " (true north's)" : string.Empty)}");
        if (Site(project) is var (latitude, longitude))
            said.Add($"site at {Math.Abs(latitude):0.######}° {(latitude < 0 ? "S" : "N")}, {Math.Abs(longitude):0.######}° {(longitude < 0 ? "W" : "E")}");
        if (Convergence(project) is { } gamma && project.GridNorth is null && Math.Abs(gamma) >= 0.05)
            said.Add($"at the site grid north is {Math.Abs(gamma):0.##}° {(gamma >= 0 ? "east" : "west")} of true north: Grid North {Normalised(project.TrueNorth + gamma):0.##}° (type \"site\") where True North is not read off the map");

        return (missing.Count == 0 ? "Georeferenced: " : $"Not fully georeferenced ({string.Join(", ", missing)}): ") + string.Join("; ", said);
    }

    // ---- angles as IFC writes them ------------------------------------------------------------

    /// <summary>
    /// An angle as an IfcCompoundPlaneAngleMeasure: degrees, minutes, seconds and millionths of a second, all of the angle's
    /// sign - how IfcSite gives its reference latitude and longitude.
    /// </summary>
    public static long[] Compound(double degrees)
    {
        var sign = degrees < 0 ? -1 : 1;
        var micro = (long)Math.Round(Math.Abs(degrees) * 3600e6);
        var (d, rest) = Math.DivRem(micro, 3600L * 1_000_000);
        var (m, rest2) = Math.DivRem(rest, 60L * 1_000_000);
        var (s, millionths) = Math.DivRem(rest2, 1_000_000);
        return new[] { sign * d, sign * m, sign * s, sign * millionths };
    }

    /// <summary>An IfcCompoundPlaneAngleMeasure's degrees, minutes, seconds and millionths back as degrees.</summary>
    public static double FromCompound(IReadOnlyList<long> parts)
    {
        double At(int i) => i < parts.Count ? parts[i] : 0;
        return At(0) + At(1) / 60 + At(2) / 3600 + At(3) / 3.6e9;
    }

    // ---- the address as IfcPostalAddress gives it --------------------------------------------

    private static readonly Regex UkPostcode = new(@"^(.*?)[\s,]*\b([A-Z]{1,2}\d[A-Z\d]?\s*\d[A-Z]{2})$", RegexOptions.IgnoreCase);
    private static readonly Regex UsZip = new(@"^(.*?)[\s,]*\b(\d{5}(?:-\d{4})?)$");
    private static readonly Regex UsState = new(@"^[A-Z]{2}$");

    /// <summary>
    /// An address typed in lines or between commas as a postal address: its lines, town, region (a US state) and postcode or
    /// ZIP code, and country - the postcode off the end of its last line, the town the line before it.
    /// </summary>
    public static (IReadOnlyList<string> Lines, string? Town, string? Region, string? PostalCode, string Country) Postal(string address, bool us)
    {
        var parts = (address ?? string.Empty).Split('\n', ',').Select(part => part.Trim()).Where(part => part.Length > 0).ToList();
        string? postcode = null, region = null, town = null;
        if (parts.Count > 0 && (us ? UsZip : UkPostcode).Match(parts[^1]) is { Success: true } match)
        {
            postcode = match.Groups[2].Value.ToUpperInvariant();
            parts[^1] = match.Groups[1].Value.Trim();
            if (parts[^1].Length == 0) parts.RemoveAt(parts.Count - 1);
        }
        if (us && parts.Count > 1 && UsState.IsMatch(parts[^1]))
        {
            region = parts[^1];
            parts.RemoveAt(parts.Count - 1);
        }
        else if (us && parts.Count > 0 && Regex.Match(parts[^1], @"^(.*\S)\s+([A-Z]{2})$") is { Success: true } state)
        {
            region = state.Groups[2].Value;
            parts[^1] = state.Groups[1].Value;
        }
        if (parts.Count > 1)
        {
            town = parts[^1];
            parts.RemoveAt(parts.Count - 1);
        }
        return (parts, town, region, postcode, us ? "United States" : "United Kingdom");
    }

    /// <summary>A postal address read from a file back as the one line the project's address is kept in.</summary>
    public static string Address(IEnumerable<string> lines, string? town, string? region, string? postcode)
    {
        var parts = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()).ToList();
        if (!string.IsNullOrWhiteSpace(town)) parts.Add(town.Trim());
        var last = string.Join(" ", new[] { region, postcode }.Where(part => !string.IsNullOrWhiteSpace(part)).Select(part => part!.Trim()));
        if (last.Length > 0) parts.Add(last);
        return string.Join(", ", parts);
    }

    /// <summary>An angle in degrees typed as a number, or with N, S, E or W after it - south and west negative - or none.</summary>
    public static double? ParseAngle(string? text, double limit)
    {
        var said = (text ?? string.Empty).Trim().Replace("°", " ").Trim();
        if (said.Length == 0) return null;
        var sign = 1;
        var last = char.ToUpperInvariant(said[^1]);
        if (last is 'N' or 'S' or 'E' or 'W')
        {
            if (last is 'S' or 'W') sign = -1;
            said = said[..^1].Trim();
        }
        return double.TryParse(said, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
               || double.TryParse(said, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            ? Math.Abs(value) <= limit ? sign * value : null
            : null;
    }

    private static (double Cos, double Sin) CosSin(double degrees)
    {
        var turn = degrees * Math.PI / 180;
        var (cos, sin) = (Math.Cos(turn), Math.Sin(turn));
        return (Math.Abs(cos) < 1e-15 ? 0 : cos, Math.Abs(sin) < 1e-15 ? 0 : sin);
    }

    private static double Normalised(double degrees) => (degrees % 360 + 360) % 360;
}
