namespace BIMDesigner.Core.Energy;

/// <summary>Which of TM59's two sets of criteria a home is judged by.</summary>
public enum OverheatingRoute
{
    /// <summary>Its windows open enough to cool it, whether or not it has fans.</summary>
    Natural,

    /// <summary>Its windows cannot be relied on to open - for noise, fumes or security - and it is cooled by its fans.</summary>
    Mechanical
}

/// <summary>What a room is to TM59: whose people, equipment and hours it is given.</summary>
public enum Tm59Profile
{
    /// <summary>A room in which none are taken: a hall, a bathroom.</summary>
    None,
    Studio,
    LivingKitchen,
    Living,
    Kitchen,
    DoubleBedroom,
    SingleBedroom,

    /// <summary>A corridor or stair shared by the homes.</summary>
    Communal
}

/// <summary>How a room fared over the year against TM59: the hours it is over each limit, of the hours it is judged by.</summary>
/// <param name="Summer">Hours its operative temperature is a degree or more over the adaptive limit while it is occupied, May to September; of how many; and the most allowed.</param>
/// <param name="Night">Hours over 26 °C between 10 pm and 7 am in the year.</param>
/// <param name="Fixed">Hours over 26 °C while occupied in the year - a shared corridor's over 28 - of how many, and the most allowed.</param>
public sealed record Tm59Hours((int Over, int Of, int Most) Summer, (int Over, int Most) Night, (int Over, int Of, int Most) Fixed);

/// <summary>
/// CIBSE TM59:2017's design methodology for overheating in homes, which Approved Document O's dynamic method asks for: who is in each room and
/// when, what equipment and lights run, and the limits its temperature is held to.
///
/// The people, 75 W each of heat to the room, and the equipment by the hour, Greenwich time, every day alike. Lighting 2 W/m² from 6 pm to
/// 11 pm. A room's limit in summer rises with the weather: 0.33 of the running mean of the outside temperature and 18.8 °C, and 3 K - 2 K where
/// the occupants are vulnerable. The running mean is each day's mean before it, each counting 0.8 of the one after. The excess is taken to the
/// nearest degree (TM52), so half a degree over counts.
/// </summary>
public static class Tm59
{
    /// <summary>A person's heat to a room that its air feels, W; the lights', W/m², and the hours they are on from and to.</summary>
    public const double Person = 75, Lights = 2;

    public const int LightsFrom = 18, LightsTo = 23;

    /// <summary>The share of the hours a room may be over its limit; a bedroom's night hours over 26 °C in the year at most (1% of 3,285).</summary>
    public const double Share = 0.03;

    public const int NightHours = 32;

    /// <summary>The fixed limits, °C: a bedroom's at night and a mechanically ventilated room's, and a shared corridor's.</summary>
    public const double Fixed = 26, Corridor = 28;

    /// <summary>The first hour of May and the first of October, of the year's.</summary>
    public const int May = 120 * 24, October = 273 * 24;

    /// <summary>Whether a profile is of a bedroom, held to 26 °C at night - a studio's one room is.</summary>
    public static bool Sleeps(Tm59Profile profile) => profile is Tm59Profile.DoubleBedroom or Tm59Profile.SingleBedroom or Tm59Profile.Studio;

    /// <summary>Whether an hour of the day is in the night the bedrooms are judged by: from 10 pm to 7 am.</summary>
    public static bool Night(int hour) => hour is >= 22 or < 7;

    /// <summary>The people in a room in an hour of the day - a share of one where they sleep, or use the room part of the time - in a home of so many bedrooms.</summary>
    public static double People(Tm59Profile profile, int hour, int bedrooms)
    {
        var home = Math.Clamp(bedrooms, 1, 3);
        var day = hour is >= 9 and < 22;
        var asleep = hour is >= 23 or < 8;
        return profile switch
        {
            Tm59Profile.Studio => 2,
            Tm59Profile.LivingKitchen => day ? home : 0,
            Tm59Profile.Living => day ? 0.75 * home : 0,
            Tm59Profile.Kitchen => day ? 0.25 * home : 0,
            Tm59Profile.DoubleBedroom => asleep ? 1.4 : day ? 1 : 2,
            Tm59Profile.SingleBedroom => asleep ? 0.7 : 1,
            _ => 0
        };
    }

    /// <summary>What a room's equipment gives off in an hour of the day, W.</summary>
    public static double Equipment(Tm59Profile profile, int hour) => profile switch
    {
        Tm59Profile.Studio or Tm59Profile.LivingKitchen => hour switch { 18 or 19 => 450, 20 or 21 => 200, >= 9 => 110, _ => 85 },
        Tm59Profile.Living => hour switch { >= 18 and < 22 => 150, >= 9 => 60, _ => 35 },
        Tm59Profile.Kitchen => hour is 18 or 19 ? 300 : 50,
        Tm59Profile.DoubleBedroom or Tm59Profile.SingleBedroom => hour is >= 8 and < 23 ? 80 : 10,
        _ => 0
    };

    /// <summary>The heat given off in a room in each hour of the day, W, with the lights over its floor.</summary>
    public static double[] Gains(Tm59Profile profile, int bedrooms, double floor) => Enumerable.Range(0, 24).Select(hour =>
        People(profile, hour, bedrooms) * Person + Equipment(profile, hour)
        + (profile is not Tm59Profile.None and not Tm59Profile.Communal && hour is >= LightsFrom and < LightsTo ? Lights * floor : 0)).ToArray();

    /// <summary>Whether anybody is in a room of a profile in an hour of the day; a shared corridor is judged all the time.</summary>
    public static bool Occupied(Tm59Profile profile, int hour) => profile == Tm59Profile.Communal || People(profile, hour, 1) > 0;

    /// <summary>The running mean of the outside temperature for each day of the year, °C: the days before it, each counting four fifths of the one after it, December's before January's.</summary>
    public static double[] RunningMean(WeatherFile weather)
    {
        const double carried = 0.8;
        var days = weather.Year.Chunk(24).Select(day => day.Average(hour => hour.DryBulb)).ToArray();
        var means = new double[days.Length];
        var mean = days[^1];
        for (var round = 0; round < 2; round++)
            for (var day = 0; day < days.Length; day++)
            {
                mean = (1 - carried) * days[(day + days.Length - 1) % days.Length] + carried * mean;
                means[day] = mean;
            }

        return means;
    }

    /// <summary>The most a room's operative temperature should be on a day of a running mean, °C: Category II of TM52 (BS EN 15251), or Category I for vulnerable occupants.</summary>
    public static double Limit(double runningMean, bool vulnerable) => 0.33 * runningMean + 18.8 + (vulnerable ? 2 : 3);

    /// <summary>A year of a room's operative temperatures, °C, counted against the limits.</summary>
    public static Tm59Hours Count(IReadOnlyList<double> operative, Tm59Profile profile, IReadOnlyList<double> runningMean, bool vulnerable)
    {
        int over = 0, occupied = 0, night = 0, hot = 0, always = 0;
        var most = profile == Tm59Profile.Communal ? Corridor : Fixed;
        for (var hour = 0; hour < operative.Count; hour++)
        {
            var clock = hour % 24;
            if (Night(clock) && operative[hour] > Fixed) night++;
            if (!Occupied(profile, clock)) continue;
            always++;
            if (operative[hour] > most) hot++;
            if (hour is < May or >= October) continue;
            occupied++;
            if (Math.Floor(operative[hour] - Limit(runningMean[hour / 24], vulnerable) + 0.5) >= 1) over++;
        }

        return new Tm59Hours((over, occupied, (int)Math.Floor(Share * occupied)), (night, NightHours), (hot, always, (int)Math.Floor(Share * always)));
    }
}
