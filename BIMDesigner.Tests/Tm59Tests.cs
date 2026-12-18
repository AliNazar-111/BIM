using BIMDesigner.Core.Energy;

namespace BIMDesigner.Tests;

/// <summary>CIBSE TM59's people, equipment and limits, against its tables and what is counted by hand.</summary>
public class Tm59Tests
{
    [Fact]
    public void PeopleAndEquipmentAreGivenByRoomAndHour()
    {
        // A double bedroom: two asleep at 70% of 75 W and 10 W of equipment from 11 pm; both awake from 8 am, one through the day.
        var bedroom = Tm59.Gains(Tm59Profile.DoubleBedroom, 2, 12);
        Assert.Equal(2 * 0.7 * 75 + 10, bedroom[3], 6);
        Assert.Equal(2 * 75 + 80, bedroom[8], 6);
        Assert.Equal(75 + 80, bedroom[12], 6);

        // The lights, 2 W/m² of 12 m², from 6 pm to 11 pm.
        Assert.Equal(75 + 80 + 24, bedroom[18], 6);
        Assert.Equal(2 * 75 + 80 + 24, bedroom[22], 6);
        Assert.Equal(2 * 0.7 * 75 + 10, bedroom[23], 6);
        Assert.Equal(0.7 * 75 + 10, Tm59.Gains(Tm59Profile.SingleBedroom, 2, 12)[3], 6);
        Assert.Equal(75 + 80, Tm59.Gains(Tm59Profile.SingleBedroom, 2, 12)[8], 6);

        // A living room and kitchen in one: as many people as bedrooms, 9 am to 10 pm; cooking from 6 to 8 pm, 450 W.
        Assert.Equal(new[] { 75, 150, 225, 225.0 }, new[] { 1, 2, 3, 5 }.Select(homes => Tm59.People(Tm59Profile.LivingKitchen, 12, homes) * 75));
        Assert.Equal(new[] { 85, 110, 450, 200, 110.0 }, new[] { 3, 12, 18, 20, 22 }.Select(hour => Tm59.Equipment(Tm59Profile.LivingKitchen, hour)));
        Assert.Equal(0, Tm59.People(Tm59Profile.LivingKitchen, 22, 2));

        // Apart, the living room has three quarters of them and the kitchen a quarter.
        Assert.Equal(1.5, Tm59.People(Tm59Profile.Living, 12, 2));
        Assert.Equal(0.5, Tm59.People(Tm59Profile.Kitchen, 12, 2));
        Assert.Equal(new[] { 35, 60, 150, 60.0 }, new[] { 3, 12, 18, 22 }.Select(hour => Tm59.Equipment(Tm59Profile.Living, hour)));
        Assert.Equal(new[] { 50, 300, 50.0 }, new[] { 12, 19, 20 }.Select(hour => Tm59.Equipment(Tm59Profile.Kitchen, hour)));

        // A studio has two in it all the time; a hall nobody, nor lights.
        Assert.Equal(2, Tm59.People(Tm59Profile.Studio, 4, 0));
        Assert.Equal(0, Tm59.Gains(Tm59Profile.None, 2, 10).Sum());
        Assert.Equal(0, Tm59.Gains(Tm59Profile.Communal, 2, 10).Sum());
    }

    [Fact]
    public void TheSummersLimitFollowsTheWeather()
    {
        // Steady at 15 °C: the running mean is too, and the most is 0.33·15 + 18.8 + 3 = 26.75; a degree less for vulnerable occupants.
        Assert.All(Tm59.RunningMean(WeatherYears.Still(15)), mean => Assert.Equal(15, mean, 9));
        Assert.Equal(26.75, Tm59.Limit(15, false), 9);
        Assert.Equal(25.75, Tm59.Limit(15, true), 9);

        // 10 K warmer from day 100: nothing on the day, a fifth of it the day after, 36% the next.
        var means = Tm59.RunningMean(WeatherYears.Made((day, _) => day is >= 100 and < 300 ? 25 : 15));
        Assert.Equal(new[] { 15, 17, 18.6 }, means.Skip(100).Take(3).Select(mean => Math.Round(mean, 6)));

        // December's days stand before January's.
        Assert.True(Tm59.RunningMean(WeatherYears.Made((day, _) => day >= 350 ? 5 : 15))[0] < 5.5);
    }

    [Fact]
    public void TheHoursOverAreCountedAgainstTheHoursOccupied()
    {
        var means = Tm59.RunningMean(WeatherYears.Still(15));
        double[] At(double temperature) => Enumerable.Repeat(temperature, WeatherFile.Hours).ToArray();

        // A bedroom is occupied all 3,672 hours of May to September, 110 of them may be over; its 8,760 in the year, 262; its nights, 32.
        var bedroom = Tm59.Count(At(26.5), Tm59Profile.DoubleBedroom, means, false);
        Assert.Equal((0, 3672, 110), bedroom.Summer);
        Assert.Equal((9 * 365, 32), bedroom.Night);
        Assert.Equal((8760, 8760, 262), bedroom.Fixed);

        // Over the limit by half a degree is a degree, to the nearest; by less, none. 26.75 is the limit.
        Assert.Equal(0, Tm59.Count(At(27.24), Tm59Profile.DoubleBedroom, means, false).Summer.Over);
        Assert.Equal(3672, Tm59.Count(At(27.26), Tm59Profile.DoubleBedroom, means, false).Summer.Over);
        Assert.Equal(3672, Tm59.Count(At(26.26), Tm59Profile.DoubleBedroom, means, true).Summer.Over);

        // A living room is occupied 13 hours a day: 1,989 of the summer's, 59 at most; 4,745 of the year's, 142.
        var living = Tm59.Count(At(26), Tm59Profile.Living, means, false);
        Assert.Equal((0, 1989, 59), living.Summer);
        Assert.Equal((0, 4745, 142), living.Fixed);

        // Only its own hours count: hot from midnight to 8 am, none of them the living room's, seven each night the bedroom's.
        var night = Enumerable.Range(0, WeatherFile.Hours).Select(hour => hour % 24 < 8 ? 30.0 : 20).ToArray();
        Assert.Equal(0, Tm59.Count(night, Tm59Profile.Living, means, false).Fixed.Over);
        Assert.Equal(7 * 365, Tm59.Count(night, Tm59Profile.DoubleBedroom, means, false).Night.Over);

        // A shared corridor by 28 °C, all the time.
        Assert.Equal((0, 8760, 262), Tm59.Count(At(28), Tm59Profile.Communal, means, false).Fixed);
        Assert.Equal(8760, Tm59.Count(At(28.1), Tm59Profile.Communal, means, false).Fixed.Over);
    }
}
