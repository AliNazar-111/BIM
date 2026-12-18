namespace BIMDesigner.Core.Energy;

/// <summary>A layer of a wall, floor or roof: its thickness, m, conductivity, W/mK, density, kg/m³, and specific heat, J/kgK.</summary>
public readonly record struct ThermalLayer(double Thickness, double Conductivity, double Density, double SpecificHeat)
{
    /// <summary>A layer that resists heat and holds none: an air gap, m²K/W.</summary>
    public static ThermalLayer Resisting(double resistance) => new(1, 1 / Math.Max(1e-4, resistance), 0, 0);

    public double Resistance => Thickness / Conductivity;

    /// <summary>The heat it holds, J/m²K.</summary>
    public double Capacity => Thickness * Density * SpecificHeat;
}

/// <summary>What is on the far side of a wall, floor or roof from its room.</summary>
public enum FarSide
{
    /// <summary>Outdoors, in the sun and the wind and under the sky.</summary>
    Outdoors,

    /// <summary>Air at the temperature outside but out of the sun and wind: the void under a floor, a garage, a roof space.</summary>
    Sheltered,

    /// <summary>Something at a steady temperature: the ground.</summary>
    Steady,

    /// <summary>Another of the rooms, whose own wall on its side this is too: each room has the whole of what is round it, worked out with the room beyond as it was a step before.</summary>
    Room,

    /// <summary>Rooms as warm, through which no heat passes.</summary>
    Alike
}

/// <summary>A part of a wall, floor, roof or door round a room: its area, m², its layers from the far side in, what is beyond it, and how it lies - its tilt from level facing up as its outer face does, 0 for a roof, 90 for a wall, 180 for a floor - and its bearing from north, degrees.</summary>
public sealed class ThermalSurface
{
    public required string Name { get; init; }

    public required int Room { get; init; }

    public required double Area { get; init; }

    public required IReadOnlyList<ThermalLayer> Layers { get; init; }

    public FarSide Beyond { get; init; }

    /// <summary>The room beyond, by its number, where it is one.</summary>
    public int Next { get; init; } = -1;

    public double Tilt { get; init; } = 90;

    public double Bearing { get; init; }

    /// <summary>The share of the sun its outer face takes in, and its inner.</summary>
    public double Absorbs { get; init; } = 0.6;

    public double AbsorbsInside { get; init; } = 0.6;

    /// <summary>How rough its outer face is to the wind: 1 for glass, 1.67 for brick.</summary>
    public double Roughness { get; init; } = 1.67;

    /// <summary>The far side's temperature where it is steady, °C, and how freely its face and the air or the ground exchange heat there, W/m²K.</summary>
    public double FarTemperature { get; init; }

    public double FarCoefficient { get; init; } = 5.9;

    public SkyShade? Shade { get; init; }
}

/// <summary>A window, or a glazed door: its whole area and its glass's, m², its U-value as one over the whole, W/m²K, and its glass's g-value, square on; how it lies, as a surface does.</summary>
public sealed class ThermalWindow
{
    public required string Name { get; init; }

    public required int Room { get; init; }

    public required double Area { get; init; }

    public required double Glass { get; init; }

    public required double UValue { get; init; }

    public required double Solar { get; init; }

    public int Panes { get; init; } = 2;

    public double Tilt { get; init; } = 90;

    public double Bearing { get; init; }

    /// <summary>What stands before it; found after the model is read, and before the year is run.</summary>
    public SkyShade? Shade { get; set; }
}

/// <summary>A room: its volume, m³, and floor, m²; the heat its air's own furniture holds, J/K; its gains, W by the hour of the day, to the air and by radiation; the air from outside that leaks in, m³/s, that fans bring in and take out; and what it is heated and cooled to, °C by the hour of the year, if it is.</summary>
public sealed class ThermalRoom
{
    public required string Name { get; init; }

    public required double Volume { get; init; }

    public double Floor { get; init; }

    public double Furniture { get; init; }

    /// <summary>The share of the sun through its glass that falls on light things - furniture, curtains - and warms the air straight away.</summary>
    public double SunToAir { get; init; }

    public double[] Convective { get; init; } = new double[24];

    public double[] Radiant { get; init; } = new double[24];

    /// <summary>Air from outside, m³/s by the hour of the day, as much leaving as comes in: through the fabric's cracks, or a fan's.</summary>
    public double[] Leaks { get; init; } = new double[24];

    public double Supply { get; init; }

    public double Extract { get; init; }

    public Func<int, double?>? HeatTo { get; init; }

    public Func<int, double?>? CoolTo { get; init; }

    /// <summary>The home it is of: the rooms of one are worked out together, with the air that passes among them.</summary>
    public int Home { get; init; }
}

/// <summary>A year in each room, by its number: the air's temperature and the operative temperature averaged over each hour, °C; the heating and cooling, J; and how far open each opening was.</summary>
public sealed record ThermalYear(double[][] Air, double[][] Operative, double[] Heating, double[] Cooling);

/// <summary>
/// A building through a year of weather, ten minutes at a time: how warm each room gets with the sun, the people and the equipment in it, what
/// its walls, floors and ceilings soak up and give back, and the air through its windows.
///
/// Heat through each wall layer by layer, by finite differences taken forward implicitly - slices about √(α·Δt) thick - so a heavy wall's
/// lag is followed whatever its thickness. Each room has its air, warmed and cooled by its surfaces' convection, its gains and the air passing through,
/// and its surfaces exchanging radiation through one mean temperature; the two together give the operative temperature, their average at the
/// slow air of a room (CIBSE). Inside, convection by Walton's coefficients, by the way the heat flows; outside, by the wind and the warmth of
/// the face as EnergyPlus's DOE-2 method has it, and long-wave to the sky, the air and the ground. Windows hold no heat: what their glass takes in of the sun is let
/// in with the rest of its g-value. The sun straight through a window falls on the floor first and is thrown round the room from it; the sky's, round the room.
///
/// The year is run after the December before it, so that the building starts as the winter left it.
/// </summary>
public sealed class ThermalModel
{
    /// <summary>The Stefan-Boltzmann constant, W/m²K⁴.</summary>
    public const double Boltzmann = 5.6697e-8;

    /// <summary>The steps to an hour; the days run before the year starts.</summary>
    public const int Steps = 6, LeadDays = 31;

    private const double Step = 3600.0 / Steps, Kelvin = 273.15, Emissivity = 0.9, Rad = Math.PI / 180;

    /// <summary>The least heat a face is taken to hold, J/m²K: a coat of paint, so that a wall of nothing but insulation has an answer.</summary>
    private const double Skin = 200;

    public required WeatherFile Weather { get; init; }

    public required IReadOnlyList<ThermalRoom> Rooms { get; init; }

    public required IReadOnlyList<ThermalSurface> Surfaces { get; init; }

    public required IReadOnlyList<ThermalWindow> Windows { get; init; }

    public IReadOnlyList<AirOpening> Openings { get; init; } = Array.Empty<AirOpening>();

    /// <summary>What each room leaks by, kg/s for each Pa, for the air network; none, next to nothing.</summary>
    public IReadOnlyList<double>? Leakage { get; init; }

    /// <summary>The building's height, m, whose wind it is in; how the wind slows over the ground about it - its profile's exponent and depth, m.</summary>
    public double Height { get; init; } = 2.7;

    public (double Exponent, double Depth) Terrain { get; init; } = (0.14, 270);

    /// <summary>The share of the heat in the air the fans take out that a heat exchanger gives the air they bring in, and the temperature of the rooms over which it is passed by.</summary>
    public double Recovery { get; init; }

    public double BypassOver { get; init; } = 22;

    /// <summary>What warms the fans' air on the way in, K.</summary>
    public double FanRise { get; init; }

    /// <summary>The weather station's wind at a height over ground of another roughness, m/s (ASHRAE).</summary>
    public static double WindAt(double speed, double height, (double Exponent, double Depth) terrain) =>
        speed * Math.Pow(270 / 10.0, 0.14) * Math.Pow(Math.Max(1, height) / terrain.Depth, terrain.Exponent);

    /// <summary>The share of the sun that glass lets straight through, the rest of its g-value taken in and given off inside, by its U- and g-values (Arasteh, Kohler and Griffith 2009).</summary>
    public static double StraightThrough(double uValue, double solar)
    {
        double Good() => solar > 0.15 ? 0.085775 * solar * solar + 0.963954 * solar - 0.084958 : 0.4104 * solar;
        double Poor() => solar > 0.7206 ? 0.939998 * solar * solar - 0.3032202 * solar : 0.939998 * 0.7206 * 0.7206 - 0.3032202 * 0.7206 - 0.5 * (0.7206 - solar);
        var through = uValue <= 3.4 ? Good() : uValue >= 4.5 ? Poor() : Good() + (Poor() - Good()) * (uValue - 3.4) / 1.1;
        return Math.Clamp(through, 0.3 * solar, solar);
    }

    /// <summary>A wall, floor or roof sliced, its slices' temperatures, and what a flow of heat into either face does to both over one step.</summary>
    private sealed class Slab
    {
        public readonly ThermalSurface Of;
        public readonly int Nodes;
        public readonly double[] Temperature, FromFar, FromRoom, Still;

        /// <summary>The tridiagonal equations of a step, eliminated once: what each slice holds, what links it to the next, and its pivot, as one over it.</summary>
        private readonly double[] _holds, _links, _upper, _pivot;

        public Slab(ThermalSurface surface, double start)
        {
            Of = surface;
            var (links, holds) = (new List<double>(), new List<double> { 0 });
            foreach (var layer in surface.Layers)
            {
                var capacity = layer.Capacity;
                var slices = 1;
                if (capacity > 0)
                {
                    var diffusivity = layer.Conductivity / (layer.Density * layer.SpecificHeat);
                    slices = Math.Clamp((int)Math.Ceiling(layer.Thickness / Math.Sqrt(diffusivity * Step)), 1, 30);
                }

                for (var slice = 0; slice < slices; slice++)
                {
                    links.Add(slices / Math.Max(1e-6, layer.Resistance));
                    holds[^1] += capacity / slices / 2;
                    holds.Add(capacity / slices / 2);
                }
            }

            holds[0] = Math.Max(holds[0], Skin);
            holds[^1] = Math.Max(holds[^1], Skin);
            Nodes = holds.Count;
            _holds = holds.Select(each => each / Step).ToArray();
            _links = links.ToArray();
            Temperature = Enumerable.Repeat(start, Nodes).ToArray();
            (_upper, _pivot, Still) = (new double[Nodes], new double[Nodes], new double[Nodes]);
            for (var i = 0; i < Nodes; i++)
            {
                var diagonal = _holds[i] + (i > 0 ? _links[i - 1] : 0) + (i < Nodes - 1 ? _links[i] : 0);
                _pivot[i] = 1 / (i == 0 ? diagonal : diagonal + _links[i - 1] * _upper[i - 1]);
                _upper[i] = i < Nodes - 1 ? -_links[i] * _pivot[i] : 0;
            }

            (FromFar, FromRoom) = (new double[Nodes], new double[Nodes]);
            FromFar[0] = 1;
            FromRoom[^1] = 1;
            Solve(FromFar);
            Solve(FromRoom);
        }

        public double Far => Temperature[0];

        public double Near => Temperature[^1];

        private void Solve(double[] right)
        {
            var (links, pivot, upper) = (_links, _pivot, _upper);
            var carried = right[0] *= pivot[0];
            for (var i = 1; i < right.Length; i++) carried = right[i] = (right[i] + links[i - 1] * carried) * pivot[i];
            for (var i = right.Length - 2; i >= 0; i--) carried = right[i] -= upper[i] * carried;
        }

        /// <summary>The slices' temperatures at the step's end were no heat to pass its faces.</summary>
        public void Rest()
        {
            for (var i = 0; i < Nodes; i++) Still[i] = _holds[i] * Temperature[i];
            Solve(Still);
        }

        /// <summary>The step taken, with the heat into its far face and its room's, W/m².</summary>
        public void Take(double far, double near)
        {
            for (var i = 0; i < Nodes; i++) Temperature[i] = Still[i] + FromFar[i] * far + FromRoom[i] * near;
        }
    }

    /// <summary>A face a room's air and radiation meet: what its temperature would be at the step's end with neither, °C, and how it follows the heat they bring it, K for each W/m².</summary>
    private readonly record struct Face(int Room, double Area, double Convects, double Radiates, double Base, double Follows);

    /// <summary>Runs the year. The progress told is the share of it done.</summary>
    public ThermalYear Run(IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        var count = Rooms.Count;
        var year = Weather.Year;
        var start = year[(365 - LeadDays) * 24].DryBulb;
        var initial = Math.Max(18, start);
        var slabs = Surfaces.Select(surface => new Slab(surface, surface.Beyond is FarSide.Outdoors or FarSide.Sheltered ? (initial + start) / 2 : initial)).ToArray();
        var (air, radiant) = (Enumerable.Repeat(initial, count).ToArray(), Enumerable.Repeat(initial, count).ToArray());
        var atEleven = Enumerable.Repeat(initial, count).ToArray();
        var (glassIn, glassOut) = (Enumerable.Repeat(initial, Windows.Count).ToArray(), Enumerable.Repeat(start, Windows.Count).ToArray());
        var result = new ThermalYear(
            Enumerable.Range(0, count).Select(_ => new double[WeatherFile.Hours]).ToArray(), Enumerable.Range(0, count).Select(_ => new double[WeatherFile.Hours]).ToArray(),
            new double[count], new double[count]);

        // Each room's faces, and their areas to share the sun and radiant gains over.
        var homes = Rooms.Select((room, index) => (room.Home, index)).GroupBy(each => each.Home, each => each.index).Select(each => each.ToArray()).ToArray();
        var (homeOf, place) = (new int[count], new int[count]);
        for (var home = 0; home < homes.Length; home++)
            for (var i = 0; i < homes[home].Length; i++) (homeOf[homes[home][i]], place[homes[home][i]]) = (home, i);
        var slabsOf = Enumerable.Range(0, homes.Length).Select(home => Enumerable.Range(0, slabs.Length).Where(s => homeOf[Surfaces[s].Room] == home).ToArray()).ToArray();
        var windowsOf = Enumerable.Range(0, homes.Length).Select(home => Enumerable.Range(0, Windows.Count).Where(w => homeOf[Windows[w].Room] == home).ToArray()).ToArray();
        var (faces, floors, takes, floorTakes) = (new double[count], new double[count], new double[count], new double[count]);
        void Counts(int room, double area, double absorbs, bool floor)
        {
            faces[room] += area;
            takes[room] += area * absorbs;
            if (!floor) return;
            floors[room] += area;
            floorTakes[room] += area * absorbs;
        }

        foreach (var surface in Surfaces) Counts(surface.Room, surface.Area, surface.AbsorbsInside, surface.Tilt > 150);

        const double lostThroughGlass = 0.8;
        foreach (var window in Windows) Counts(window.Room, window.Area, lostThroughGlass, false);

        var (transmits, settles) = (new double[Windows.Count], new double[Windows.Count]);
        var links = new double[Windows.Count];
        for (var w = 0; w < Windows.Count; w++)
        {
            var window = Windows[w];
            transmits[w] = StraightThrough(window.UValue, window.Solar);
            links[w] = 1 / Math.Max(0.01, 1 / window.UValue - 0.17);

            // What its glass takes in of the sun is let in with the rest, put on its inner face: so much more as passes back out from there.
            settles[w] = (window.Solar - transmits[w]) / (1 - 0.13 * window.UValue);
        }

        var networks = homes.Select(rooms => new AirNetwork(rooms, count, Openings, rooms.Select(room => Leakage is null ? 0 : Leakage[room]).ToArray())).ToArray();

        // The hour's weather as it falls on each surface and window.
        var sunOut = new double[slabs.Length];
        var (onFloor, around, toAir, onGlass) = (new double[count], new double[count], new double[count], new double[Windows.Count]);
        var (sunFloor, sunRound) = (new double[count], new double[count]);
        var clockStart = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(-Weather.UtcOffset);
        var steps = Enumerable.Range(0, homes.Length).Select(home => new HomeStep(homes[home].Length, count, slabsOf[home].Length + windowsOf[home].Length)).ToArray();

        for (var hour = -LeadDays * 24; hour < WeatherFile.Hours; hour++)
        {
            if ((hour & 127) == 0)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Report((hour + LeadDays * 24.0) / (WeatherFile.Hours + LeadDays * 24));
            }

            var of = (hour + WeatherFile.Hours) % WeatherFile.Hours;
            var (now, before, clock) = (year[of], year[(of + WeatherFile.Hours - 1) % WeatherFile.Hours], of % 24);
            var (altitude, azimuth) = Rendering.SunPosition.Of(Weather.Latitude, Weather.Longitude, clockStart.AddHours(of + 0.5));
            var sky = SolarSky.Of(now, altitude, azimuth);
            var sun = now.Global > 0 || now.Normal > 0 || now.Diffuse > 0;
            for (var s = 0; s < slabs.Length; s++)
            {
                if (slabs[s].Of.Beyond != FarSide.Outdoors) continue;
                var surface = slabs[s].Of;
                if (!sun) sunOut[s] = 0;
                else
                {
                    var (direct, diffuse) = sky.On(surface.Tilt, surface.Bearing, surface.Shade?.Sunlit(altitude, azimuth) ?? 1, surface.Shade?.Open ?? 1);
                    sunOut[s] = surface.Absorbs * (direct + diffuse);
                }
            }

            Array.Clear(sunFloor);
            Array.Clear(sunRound);
            Array.Clear(toAir);
            for (var w = 0; w < Windows.Count; w++)
            {
                onGlass[w] = 0;
                if (!sun) continue;
                var window = Windows[w];
                var (direct, diffuse) = sky.On(window.Tilt, window.Bearing, window.Shade?.Sunlit(altitude, azimuth) ?? 1, window.Shade?.Open ?? 1);
                direct *= GlassAngle.At(sky.Facing(window.Tilt, window.Bearing), window.Panes);
                diffuse *= GlassAngle.Diffuse(window.Panes);
                onGlass[w] = settles[w] * (direct + diffuse) * window.Glass / window.Area;
                var light = Rooms[window.Room].SunToAir;
                toAir[window.Room] += light * transmits[w] * (direct + diffuse) * window.Glass;
                sunFloor[window.Room] += (1 - light) * transmits[w] * direct * window.Glass;
                sunRound[window.Room] += (1 - light) * transmits[w] * diffuse * window.Glass;
            }

            for (var room = 0; room < count; room++)
            {
                // The sun on the floor: what it takes in, W/m² for each unit it absorbs; the rest is thrown round the room, as is the sky's.
                onFloor[room] = floors[room] > 0 ? sunFloor[room] / floors[room] : 0;
                var thrown = sunRound[room] + (floors[room] > 0 ? sunFloor[room] * (1 - floorTakes[room] / floors[room]) : sunFloor[room]);
                around[room] = takes[room] > 0 ? thrown / takes[room] : 0;
            }

            var airPressure = now.Pressure;
            var skyTemperature = Math.Pow(now.Infrared / Boltzmann, 0.25) - Kelvin;
            if (clock == 23)
                for (var room = 0; room < count; room++) atEleven[room] = (air[room] + radiant[room]) / 2;

            for (var step = 0; step < Steps; step++)
            {
                var part = (step + 1.0) / Steps;
                var outside = before.DryBulb + (now.DryBulb - before.DryBulb) * part;
                var speed = before.WindSpeed + (now.WindSpeed - before.WindSpeed) * part;
                var wind = WindAt(speed, Height, Terrain);
                void Home(int home)
                {
                    var work = steps[home];
                    work.Used = 0;
                    foreach (var s in slabsOf[home])
                    {
                        slabs[s].Rest();
                        Meets(work, s, outside, wind, now.WindFrom, skyTemperature, clock);
                    }

                    foreach (var w in windowsOf[home]) Looks(work, w, outside, wind, now.WindFrom, skyTemperature, clock);
                    Settle(home, work, outside, wind, now.WindFrom, airPressure, of, clock, hour >= 0);
                }

                if (homes.Length > 3) Parallel.For(0, homes.Length, Home);
                else
                    for (var home = 0; home < homes.Length; home++) Home(home);

                // Every wall moved on with its room's new temperatures.
                for (var s = 0; s < slabs.Length; s++) Move(s, outside, wind, now.WindFrom, skyTemperature, clock);
                for (var w = 0; w < Windows.Count; w++) Glaze(w, outside, wind, now.WindFrom, skyTemperature, clock);
                for (var home = 0; home < homes.Length; home++)
                for (var i = 0; i < homes[home].Length; i++)
                {
                    var room = homes[home][i];
                    (air[room], radiant[room]) = (steps[home].Answer[2 * i], steps[home].Answer[2 * i + 1]);
                    if (hour < 0) continue;
                    result.Air[room][hour] += air[room] / Steps;
                    result.Operative[room][hour] += (air[room] + radiant[room]) / 2 / Steps;
                }
            }
        }

        progress?.Report(1);
        return result;

        // How a wall's face exchanges heat with its room: with its air, with the rest of the room, W/m²K, and the sun and gains that fall on it, W/m².
        (double Convects, double Radiates, double Gets) Inside(int room, double face, double tilt, double absorbs, int clock) =>
            (Convection(air[room] - face, tilt), Radiation(radiant[room], face), absorbs * (around[room] + (tilt < 30 ? onFloor[room] : 0)) + Rooms[room].Radiant[clock] / faces[room]);

        (double Convects, double Radiates, double Gets) NearSide(int s, int clock) =>
            Inside(slabs[s].Of.Room, slabs[s].Near, 180 - slabs[s].Of.Tilt, slabs[s].Of.AbsorbsInside, clock);

        // What its far face gives up for each degree it is warmer, W/m²K, and what comes to it at nought.
        (double Holds, double Gets) FarFace(int s, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var surface = slabs[s].Of;
            switch (surface.Beyond)
            {
                case FarSide.Outdoors:
                    var (holds, gets) = Outdoors(slabs[s].Far, surface.Tilt, surface.Bearing, surface.Roughness, outside, wind, from, skyTemperature);
                    return (holds, gets + sunOut[s]);
                case FarSide.Sheltered: return (surface.FarCoefficient, surface.FarCoefficient * outside);
                case FarSide.Steady: return (surface.FarCoefficient, surface.FarCoefficient * surface.FarTemperature);
                case FarSide.Room:
                    var theirs = Inside(surface.Next, slabs[s].Far, surface.Tilt, surface.AbsorbsInside, clock);
                    return (theirs.Convects + theirs.Radiates, theirs.Gets + theirs.Convects * air[surface.Next] + theirs.Radiates * radiant[surface.Next]);
                default: return (0, 0);
            }
        }

        // A wall's face this step, as its room's air and radiation find it.
        void Meets(HomeStep work, int s, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var slab = slabs[s];
            var (convects, radiates, gets) = NearSide(s, clock);
            var (holds, comes) = FarFace(s, outside, wind, from, skyTemperature, clock);
            var (baa, bab, bba, bbb) = (slab.FromRoom[^1], slab.FromFar[^1], slab.FromRoom[0], slab.FromFar[0]);
            var (a11, a12, a21, a22) = (1 + baa * (convects + radiates), bab * holds, bba * (convects + radiates), 1 + bbb * holds);
            var determinant = a11 * a22 - a12 * a21;
            var follows = (a22 * baa - a12 * bba) / determinant;
            var still = (a22 * slab.Still[^1] - a12 * slab.Still[0] + (a22 * bab - a12 * bbb) * comes) / determinant;
            work.Add(new Face(slab.Of.Room, slab.Of.Area, convects, radiates, still + follows * gets, follows));
        }

        // The wall's step, with its room's new temperatures.
        void Move(int s, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var slab = slabs[s];
            var room = slab.Of.Room;
            var (convects, radiates, gets) = NearSide(s, clock);
            var answer = steps[homeOf[room]].Answer;
            var warms = gets + convects * answer[2 * place[room]] + radiates * answer[2 * place[room] + 1];
            var (hold, (holdFar, comes)) = (convects + radiates, FarFace(s, outside, wind, from, skyTemperature, clock));
            var (baa, bab, bba, bbb) = (slab.FromRoom[^1], slab.FromFar[^1], slab.FromRoom[0], slab.FromFar[0]);
            var (a11, a12, a21, a22) = (1 + baa * hold, bab * holdFar, bba * hold, 1 + bbb * holdFar);
            var determinant = a11 * a22 - a12 * a21;
            var (one, two) = (slab.Still[^1] + baa * warms + bab * comes, slab.Still[0] + bba * warms + bbb * comes);
            var (near, far) = ((a22 * one - a12 * two) / determinant, (a11 * two - a21 * one) / determinant);
            slab.Take(comes - holdFar * far, warms - hold * near);
        }

        (double Convects, double Radiates, double Gets, double Holds, double OutGets) Pane(int w, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var window = Windows[w];
            var room = window.Room;
            var (holds, gets) = Outdoors(glassOut[w], window.Tilt, window.Bearing, 1, outside, wind, from, skyTemperature);
            var (convects, radiates, warmed) = Inside(room, glassIn[w], 180 - window.Tilt, 0, clock);
            return (convects, radiates, onGlass[w] + warmed, holds, gets);
        }

        void Looks(HomeStep work, int w, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var (convects, radiates, gets, holds, outGets) = Pane(w, outside, wind, from, skyTemperature, clock);
            var determinant = (convects + radiates + links[w]) * (holds + links[w]) - links[w] * links[w];
            var follows = (holds + links[w]) / determinant;
            work.Add(new Face(Windows[w].Room, Windows[w].Area, convects, radiates, follows * gets + links[w] * outGets / determinant, follows));
        }

        void Glaze(int w, double outside, double wind, double from, double skyTemperature, int clock)
        {
            var (convects, radiates, gets, holds, outGets) = Pane(w, outside, wind, from, skyTemperature, clock);
            var room = Windows[w].Room;
            var answer = steps[homeOf[room]].Answer;
            var warms = gets + convects * answer[2 * place[room]] + radiates * answer[2 * place[room] + 1];
            var (inner, outer) = (convects + radiates + links[w], holds + links[w]);
            var determinant = inner * outer - links[w] * links[w];
            (glassIn[w], glassOut[w]) = ((outer * warms + links[w] * outGets) / determinant, (inner * outGets + links[w] * warms) / determinant);
        }

        // A home's rooms' air and radiant temperatures at the step's end, with the air passing through it.
        void Settle(int home, HomeStep work, double outside, double wind, double from, double pressure, int of, int clock, bool counted)
        {
            var rooms = homes[home];
            var n = rooms.Length;
            for (var i = 0; i < n; i++) work.Guess[rooms[i]] = air[rooms[i]];
            var network = networks[home];
            var shares = network.Shares(opening => opening.Rule!(new OpeningMoment(of, clock, (air[opening.From] + radiant[opening.From]) / 2, atEleven[opening.From], outside)));
            var density = AirNetwork.Density(outside, pressure);
            double taken = 0, drawn = 0;
            for (var i = 0; i < n; i++)
            {
                var room = Rooms[rooms[i]];
                work.Fans[i] = (room.Supply - room.Extract) * density;
                taken += room.Extract * air[rooms[i]];
                drawn += room.Extract;
            }

            var stale = drawn > 0 ? taken / drawn : outside;
            var supplied = outside + FanRise + (stale < BypassOver ? Recovery * Math.Max(0, stale - outside) : 0);
            var windowed = shares.Length > 0 && (n > 1 || shares.Any(share => share > 0));
            for (var round = 0; round < (windowed ? 2 : 1); round++)
            {
                IReadOnlyList<AirFlow> flows = windowed ? network.Solve(work.Guess, outside, pressure, wind, from, shares, work.Fans) : Array.Empty<AirFlow>();
                Array.Clear(work.Matrix);
                for (var i = 0; i < n; i++)
                {
                    var room = Rooms[rooms[i]];
                    var holds = (room.Volume * AirNetwork.Density(air[rooms[i]], pressure) * AirNetwork.SpecificHeat + room.Furniture) / Step;
                    var leaks = room.Leaks[clock] * density * AirNetwork.SpecificHeat;
                    var brought = room.Supply * density * AirNetwork.SpecificHeat;
                    work.Matrix[2 * i, 2 * i] = holds + leaks + brought;
                    work.Right[2 * i] = holds * air[rooms[i]] + leaks * outside + brought * supplied + room.Convective[clock] + toAir[rooms[i]];
                    work.Right[2 * i + 1] = 0;
                }

                foreach (var flow in flows)
                {
                    if (flow.To == AirOpening.Outside) continue;
                    var (i, carries) = (place[flow.To], flow.Mass * AirNetwork.SpecificHeat);
                    work.Matrix[2 * i, 2 * i] += carries;
                    if (flow.From == AirOpening.Outside) work.Right[2 * i] += carries * outside;
                    else work.Matrix[2 * i, 2 * place[flow.From]] -= carries;
                }

                for (var f = 0; f < work.Used; f++)
                {
                    ref var face = ref work.Faces[f];
                    var i = 2 * place[face.Room];
                    var (c, r) = (face.Area * face.Convects, face.Area * face.Radiates);
                    work.Matrix[i, i] += c * (1 - face.Follows * face.Convects);
                    work.Matrix[i, i + 1] -= c * face.Follows * face.Radiates;
                    work.Right[i] += c * face.Base;
                    work.Matrix[i + 1, i] -= r * face.Follows * face.Convects;
                    work.Matrix[i + 1, i + 1] += r * (1 - face.Follows * face.Radiates);
                    work.Right[i + 1] += r * face.Base;
                }

                Conditioned(home, work, of, counted && round == (windowed ? 1 : 0));
                for (var i = 0; i < n; i++) work.Guess[rooms[i]] = (work.Guess[rooms[i]] + work.Answer[2 * i]) / 2;
            }
        }

        // The equations solved, rooms under what they are heated to held at it and those over what they are cooled to, and the heat that takes counted.
        void Conditioned(int home, HomeStep work, int of, bool counted)
        {
            var rooms = homes[home];
            var n = rooms.Length;
            Array.Clear(work.Held);
            for (var round = 0; round < 4; round++)
            {
                Array.Copy(work.Matrix, work.Solving, work.Matrix.Length);
                Array.Copy(work.Right, work.Answer, 2 * n);
                for (var i = 0; i < n; i++)
                {
                    if (work.Held[i] is not { } held) continue;
                    for (var j = 0; j < 2 * n; j++) work.Solving[2 * i, j] = j == 2 * i ? 1 : 0;
                    work.Answer[2 * i] = held;
                }

                AirNetwork.Solve(work.Solving, work.Answer, 2 * n);
                var changed = false;
                for (var i = 0; i < n; i++)
                {
                    var room = Rooms[rooms[i]];
                    if (work.Held[i] is null && room.HeatTo?.Invoke(of) is { } heat && work.Answer[2 * i] < heat - 1e-6) (work.Held[i], changed) = (heat, true);
                    else if (work.Held[i] is null && room.CoolTo?.Invoke(of) is { } cool && work.Answer[2 * i] > cool + 1e-6) (work.Held[i], changed) = (cool, true);
                }

                if (!changed) break;
            }

            if (!counted) return;
            for (var i = 0; i < n; i++)
            {
                if (work.Held[i] is null) continue;
                var gives = -work.Right[2 * i];
                for (var j = 0; j < 2 * n; j++) gives += work.Matrix[2 * i, j] * work.Answer[j];
                if (gives > 0) result.Heating[rooms[i]] += gives * Step;
                else result.Cooling[rooms[i]] -= gives * Step;
            }
        }
    }

    /// <summary>What one home's step is worked out in.</summary>
    private sealed class HomeStep
    {
        public readonly Face[] Faces;
        public readonly double[] Right, Answer, Fans;
        public readonly double[,] Matrix, Solving;
        public readonly double?[] Held;
        public int Used;

        /// <summary>The rooms' air while a step settles, by their numbers among all the building's.</summary>
        public readonly double[] Guess;

        public HomeStep(int rooms, int all, int faces)
        {
            Faces = new Face[faces];
            Guess = new double[all];
            (Right, Answer, Fans, Held) = (new double[2 * rooms], new double[2 * rooms], new double[rooms], new double?[rooms]);
            (Matrix, Solving) = (new double[2 * rooms, 2 * rooms], new double[2 * rooms, 2 * rooms]);
        }

        public void Add(Face face) => Faces[Used++] = face;
    }

    /// <summary>How freely a face inside gives heat to the air, W/m²K, by how much warmer the air is, K, and the tilt of the face as seen from the room: 0 for a floor, 180 for a ceiling (Walton 1983).</summary>
    private static double Convection(double warmer, double tilt)
    {
        var slope = Math.Abs(Math.Cos(tilt * Rad));
        var root = Math.Cbrt(Math.Abs(warmer));
        if (slope < 0.05) return Math.Max(0.1, 1.31 * root);

        // Air warmer than a ceiling, or cooler than a floor, stirs; the other way round it lies still.
        var stirs = warmer > 0 ? tilt > 90 : tilt < 90;
        return Math.Max(0.1, stirs ? 9.482 * root / (7.283 - slope) : 1.810 * root / (1.382 + slope));
    }

    /// <summary>How freely a face and the rest of the room exchange radiation, W/m²K.</summary>
    private static double Radiation(double mean, double face)
    {
        var (a, b) = (mean + Kelvin, face + Kelvin);
        return Emissivity * Boltzmann * (a * a + b * b) * (a + b);
    }

    /// <summary>How an outer face exchanges heat with the air, the sky and the ground: for each degree it is warmer, W/m²K, and what comes to it at nought.</summary>
    private static (double Holds, double Gets) Outdoors(double face, double tilt, double bearing, double roughness, double outside, double wind, double from, double skyTemperature)
    {
        var level = Math.Cos(tilt * Rad);
        var still = Convection(outside - face, tilt);
        var off = Math.Abs(((from - bearing) % 360 + 540) % 360 - 180);
        var (a, b) = tilt < 10 || off <= 90 ? (3.26, 0.89) : (3.55, 0.617);
        var blown = a * Math.Pow(Math.Max(0, wind), b);
        var convects = still + roughness * (Math.Sqrt(still * still + blown * blown) - still);

        // The sky's share of what the face sees, part of it taken by the air near the ground; the ground as warm as the air.
        var up = (1 + level) / 2;
        var clear = up * Math.Sqrt(up);
        var toSky = clear * Radiation(skyTemperature, face);
        var toAir = (1 - clear) * Radiation(outside, face);
        return (convects + toSky + toAir, (convects + toAir) * outside + toSky * skyTemperature);
    }
}
