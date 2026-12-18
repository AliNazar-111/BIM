using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Rendering;
using Vector3 = System.Numerics.Vector3;

namespace BIMDesigner.Core.Energy;

/// <summary>A room over the year of the dynamic method: what it is to TM59, its operative temperature each hour, °C, its hours over the limits, and the checks of them.</summary>
public sealed record DynamicRoom(Room Room, string Name, Tm59Profile Profile, double Floor, double[] Operative, Tm59Hours Hours, IReadOnlyList<FhsCheck> Checks)
{
    public bool Complies => Checks.All(check => check.Met);

    /// <summary>Its warmest hour of the year, and how warm, °C.</summary>
    public (int Hour, double Temperature) Warmest
    {
        get
        {
            var at = Array.IndexOf(Operative, Operative.Max());
            return (at, Operative[at]);
        }
    }
}

/// <summary>A residential unit by the dynamic method: the rooms of it that are judged.</summary>
public sealed record DynamicUnit(string Name, IReadOnlyList<DynamicRoom> Rooms)
{
    public bool Complies => Rooms.All(room => room.Complies);

    public string Said => Name.Length == 0 ? "The home" : Name;
}

/// <summary>
/// Requirement O1 by Approved Document O's dynamic method (Section 2): each unit against TM59's criteria over a year of weather; the shared
/// corridors, whose warmth TM59 has reported and not failed; what the building control body is to be told of how it was modelled (Appendix B,
/// Part 2b); and what was taken that the model does not say.
/// </summary>
public sealed record DynamicAssessment(
    WeatherFile Weather, OverheatingRoute Route, bool Vulnerable, IReadOnlyList<DynamicUnit> Units, IReadOnlyList<DynamicRoom> Corridors,
    IReadOnlyList<(string What, string Said)> Modelled, IReadOnlyList<string> Notes, double[] RunningMean)
{
    /// <summary>Whether every room judged is within TM59's limits, with the weather used.</summary>
    public bool Complies => Units.Count > 0 && Units.All(unit => unit.Complies);

    /// <summary>Whether it shows compliance: within the limits, and with the weather TM59 asks for.</summary>
    public bool Shows => Complies && Weather.IsDesignSummer;

    /// <summary>The most a room's operative temperature should be on a day of the year, °C.</summary>
    public double Limit(int day) => Tm59.Limit(RunningMean[day], Vulnerable);
}

/// <summary>
/// Approved Document O's dynamic method: the homes of a model run hour by hour through a year of weather, to CIBSE TM59 with the limits of
/// paragraph 2.6, where the simplified method will not do - much glass, noise at night, communal heating - or the designer would rather.
///
/// What is run is the model as drawn. Each heated room with its walls, floors, ceilings and roof by their layers - every surface the heat
/// loss survey finds, those between rooms as warm as each other too - scaled to their U-values without the allowance for thermal bridges; its
/// windows by their U- and g-values, shaded hour by hour by what stands before them: their reveals, balconies, eaves, the rest of the building,
/// the linked models round it and the ground. Trees and blinds are left out, as 2.8 and 2.9 ask. A solid ground floor lies on half a metre of soil
/// over ground at the year's mean. The people, equipment and lights are TM59's (<see cref="Tm59"/>), a hot water cylinder's loss is in its room
/// and communal pipes' in the corridors they run through.
///
/// The windows open as 2.6 says: by day from 22 °C, fully at 26; at night fully, where the room is over 23 °C at 11 pm and the window is neither
/// on the ground floor nor easily accessible; those that are, shut at night, and by day while nobody is in the room, unless they have secure
/// shutters. Each to the equivalent area Appendix D's tables give it, no more than 100 mm where it is not guarded (Table 3.1), as the simplified
/// method counts them. Bedroom windows stay shut from 11 pm to 7 am where the site is noisy at night. The front door is shut all the time.
/// Inside, doors stand open, the bedrooms' shut from 11 pm to 8 am but for the gap under them. Air leaks in by the home's air permeability, and
/// continuous fans run as the ventilation is drawn.
///
/// Judged by TM59's criteria: naturally ventilated, (a) each living room, kitchen and bedroom, and (b) each bedroom at night; mechanically, every
/// occupied room against 26 °C - and one with no window that opens, whichever the homes are. Not taken: moisture, boost or purge fans, mechanical cooling - the document asks that it be a last resort.
/// </summary>
public static class DynamicOverheating
{
    /// <summary>What the furniture and the air of a room hold, J/m²K of its floor (ISO 52016-1); how much of the sun let in falls on light things and warms the air at once.</summary>
    private const double Furniture = 10000, SunToAir = 0.1;

    /// <summary>The gap under an internal door, m² (Approved Document F 1.25: 10 mm under a 760 mm door).</summary>
    public const double Undercut = 0.0076;

    /// <summary>What an insulated pipe of a communal system gives off, W a metre.</summary>
    public const double PipeLoss = 10;

    /// <summary>What the rooms are heated to at most, °C, October to April, and from May to September, when the heating only keeps a cold week out.</summary>
    private const double Heated = 21, SetBack = 18;

    /// <summary>The soil under a solid floor taken with it: 0.5 m of clay (ISO 13370).</summary>
    private static readonly ThermalLayer Soil = new(0.5, 1.5, 1500, 2000);

    /// <summary>Why the method cannot be run on a project; none where it can.</summary>
    public static string? WhyNot(BimDocument document)
    {
        if (document.ProjectInformation.ClearanceStandard.IsUs()) return "Approved Document O is England's: this is a US project.";
        if (Overheating.Units(document).Count == 0) return "There is no home in the model that Approved Document O reaches.";
        return Overheating.All(document).Count == 0 ? "No heated room is enclosed yet." : null;
    }

    /// <summary>The homes of a model read, ready to run away from the document: <see cref="DynamicRun.Run"/>. Null where <see cref="WhyNot"/> says why.</summary>
    public static DynamicRun? Prepare(BimDocument document, WeatherFile weather)
    {
        using var cache = ModelCache.Begin(document);
        if (WhyNot(document) is not null || HeatLoss.EverySurface(document) is not { } building) return null;
        return new Survey(document, weather, building).Read();
    }

    /// <summary>A window as it is to be shaded: points on or a little outside it, and the way it faces, in the model.</summary>
    internal sealed record Pane(ThermalWindow Window, IReadOnlyList<Point3D> Points, (double X, double Y, double Z) Normal, double Depth);

    /// <summary>What a room of the run is, for its verdict - and whether any window of it opens.</summary>
    internal sealed record Judged(int Index, Room Room, string Name, string Unit, Tm59Profile Profile, double Floor, bool Opens);

    /// <summary>The model read into the rooms, surfaces, windows and openings the engine runs.</summary>
    private sealed class Survey
    {
        private readonly BimDocument _document;
        private readonly WeatherFile _weather;
        private readonly BuildingHeatLoss _building;
        private readonly EnergySettings _settings;
        private readonly double _north;
        private readonly List<RoomHeatLoss> _rooms;
        private readonly Dictionary<Room, int> _index = new();
        private readonly IReadOnlyList<(string Name, IReadOnlyList<Room> Rooms)> _units;
        private readonly Dictionary<Room, string> _unitOf = new();
        private readonly Tm59Profile[] _profiles;
        private readonly int[] _homes;
        private readonly Dictionary<string, int> _bedrooms = new();
        private readonly List<string> _notes = new();
        private readonly double _ground;

        public Survey(BimDocument document, WeatherFile weather, BuildingHeatLoss building)
        {
            (_document, _weather, _building, _settings) = (document, weather, building, document.ProjectInformation.Energy);
            _north = document.ProjectInformation.TrueNorth;
            _rooms = building.Rooms.Where(room => room.Heated && room.Area > 0 && room.Volume > 0).ToList();
            for (var i = 0; i < _rooms.Count; i++) _index[_rooms[i].Room] = i;
            _units = Overheating.Units(document);
            foreach (var (name, rooms) in _units)
                foreach (var room in rooms) _unitOf[room] = name;
            _ground = Escape.Ground(document);
            _profiles = Profiles();
            _homes = new int[_rooms.Count];
        }

        private void Note(string text)
        {
            if (!_notes.Contains(text)) _notes.Add(text);
        }

        private static bool Says(string text, params string[] words) => words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));

        /// <summary>What each room is to TM59, by what it is called, what is in it and what else is in its home.</summary>
        private Tm59Profile[] Profiles()
        {
            var kinds = _rooms.Select(room => Lighting.KindOf(_document, room.Room, room.Room.GetBoundary(_document).Polygon)).ToArray();
            var profiles = new Tm59Profile[_rooms.Count];
            foreach (var (unit, members) in _units)
            {
                var mine = members.Where(_index.ContainsKey).Select(room => _index[room]).ToList();
                bool Sleeps(int i) => Overheating.Bedroom(_document, _rooms[i].Room, _rooms[i].Room.GetBoundary(_document));
                bool Cooks(int i) => kinds[i] == LitRoom.Kitchen || Says(_rooms[i].Room.Name, "kitchen");
                bool Lives(int i) => Says(_rooms[i].Room.Name, "living", "lounge", "sitting", "open plan", "open-plan", "family");
                foreach (var i in mine)
                {
                    var name = _rooms[i].Room.Name;
                    if (Says(name, "studio", "bedsit") || Sleeps(i) && (Cooks(i) || Lives(i))) profiles[i] = Tm59Profile.Studio;
                    else if (Sleeps(i))
                        profiles[i] = Bedrooms.Of(_document, _rooms[i].Room, _rooms[i].Room.GetBoundary(_document).Polygon) is { } beds
                            ? beds == Bedrooms.Kind.Single ? Tm59Profile.SingleBedroom : Tm59Profile.DoubleBedroom
                            : _rooms[i].Area >= 11.5 ? Tm59Profile.DoubleBedroom : Tm59Profile.SingleBedroom;
                    else if (Cooks(i)) profiles[i] = Lives(i) ? Tm59Profile.LivingKitchen : Tm59Profile.Kitchen;
                    else if (kinds[i] is LitRoom.Living or LitRoom.Family or LitRoom.Dining or LitRoom.Study) profiles[i] = Tm59Profile.Living;
                }

                // A kitchen with nowhere else to sit is the living room too.
                if (!mine.Any(i => profiles[i] is Tm59Profile.Living or Tm59Profile.LivingKitchen or Tm59Profile.Studio))
                    foreach (var i in mine.Where(i => profiles[i] == Tm59Profile.Kitchen)) profiles[i] = Tm59Profile.LivingKitchen;
                _bedrooms[unit] = mine.Count(i => profiles[i] is Tm59Profile.DoubleBedroom or Tm59Profile.SingleBedroom);
                foreach (var i in mine.Where(i => kinds[i] is LitRoom.Dining or LitRoom.Study && profiles[i] == Tm59Profile.Living))
                    Note($"{_rooms[i].Name}: TM59 has no profile for a dining room or a study of its own - judged as a living room, with a living room's people and equipment.");
                if (_bedrooms[unit] > 3) Note($"{(unit.Length == 0 ? "The home" : unit)} has {_bedrooms[unit]} bedrooms: TM59's people are for up to three, and are taken as for three.");
            }

            for (var i = 0; i < _rooms.Count; i++)
                if (!_unitOf.ContainsKey(_rooms[i].Room)) profiles[i] = Tm59Profile.Communal;
            if (Overheating.Residences(_document) is { } kind)
                Note($"Table 0.1's {kind}: TM59 gives no profile for shared lounges, dining rooms and kitchens - they are given those of a home's.");
            return profiles;
        }

        public DynamicRun Read()
        {
            var openings = Openings();
            var shutters = _settings.Shutters;
            var surfaces = new List<ThermalSurface>();
            var panes = new List<Pane>();
            for (var i = 0; i < _rooms.Count; i++)
            {
                var before = surfaces.Count;
                foreach (var line in _rooms[i].Lines) Read(i, line, surfaces, panes);
                foreach (var note in _rooms[i].Notes.Where(note => !note.EndsWith(HeatLoss.AsItsWall, StringComparison.Ordinal))) Note($"{_rooms[i].Name}: {note}.");
                if (_rooms[i].Notes.Any(note => note.EndsWith(HeatLoss.AsItsWall, StringComparison.Ordinal))) Note("Doors between rooms whose U-value is not given are taken as the walls they are in.");
                if (surfaces.Count == before) surfaces.Add(new ThermalSurface { Name = "Its walls", Room = i, Area = _rooms[i].Area * 3, Layers = new[] { new ThermalLayer(0.0125, 0.25, 800, 840) }, Beyond = FarSide.Alike });
            }

            // The air that leaks in, and what the fans bring and take; what stands giving off heat in a room.
            var permeability = _document.ProjectInformation.AirPermeability;
            var fans = Ventilation.ForHeatLoss(_document);
            var unit = Ventilation.Units(_document).Select(each => _document.FindType<ComponentType>(each.TypeId)).OfType<ComponentType>().FirstOrDefault();
            var fanPower = fans is null ? 0 : unit?.SpecificFanPower > 0 ? unit.SpecificFanPower : 2.0;
            var steady = StandingGains(out var communal);
            var rooms = _rooms.Select((room, i) =>
            {
                var profile = _profiles[i];
                var gains = Tm59.Gains(profile, _bedrooms.GetValueOrDefault(_unitOf.GetValueOrDefault(room.Room) ?? string.Empty), room.Area);
                var leaks = permeability * HeatLoss.FlowFactor * room.Envelope / 3600;
                var (supply, extract) = fans?.Rooms.GetValueOrDefault(room.Room) ?? (0, 0);
                var heat = Math.Min(Heated, room.Temperature ?? Heated);
                return new ThermalRoom
                {
                    Name = room.Name, Volume = room.Volume, Floor = room.Area, Furniture = Furniture * room.Area, SunToAir = SunToAir, Home = _homes[i],
                    Convective = gains.Select(each => each / 2 + steady[i]).ToArray(), Radiant = gains.Select(each => each / 2).ToArray(),
                    Leaks = Enumerable.Repeat(leaks, 24).ToArray(), Supply = supply / 3600, Extract = extract / 3600,
                    HeatTo = hour => hour is >= Tm59.May and < Tm59.October ? Math.Min(SetBack, heat) : heat
                };
            }).ToList();

            var top = _rooms.Max(room => FloorOf(room.Room) + room.Volume / room.Area * 1000);
            var terrain = _document.ProjectInformation.Terrain;
            var model = new ThermalModel
            {
                Weather = _weather, Rooms = rooms, Surfaces = surfaces, Windows = panes.Select(pane => pane.Window).ToList(), Openings = openings,
                Leakage = _rooms.Select(room => 0.1 * permeability * room.Envelope / 3600 * 1.2 / 50).ToList(),
                Height = Math.Max(2.5, (top - _ground) / 1000),
                Terrain = terrain switch
                {
                    WindTerrain.Sea => (0.10, 210),
                    WindTerrain.Suburban => (0.22, 370),
                    WindTerrain.Town => (0.33, 460),
                    _ => (0.14, 270)
                },
                Recovery = fans?.Efficiency ?? 0, FanRise = fans is { Efficiency: > 0 } ? fanPower / 2 * 1000 / (1.2 * AirNetwork.SpecificHeat) : 0
            };

            var opens = openings.Where(opening => opening.To == AirOpening.Outside).Select(opening => opening.From).ToHashSet();
            var judged = _rooms.Select((room, i) => new Judged(i, room.Room, room.Name, _unitOf.GetValueOrDefault(room.Room) ?? string.Empty, _profiles[i], room.Area, opens.Contains(i))).ToList();
            if (_settings.OverheatingRoute == OverheatingRoute.Natural)
            {
                foreach (var room in judged.Where(room => !room.Opens && room.Profile is not Tm59Profile.None and not Tm59Profile.Communal))
                    Note($"{room.Name} has no window that opens: it is held to 26 °C, as a mechanically ventilated room is.");
                if (_settings.NoisyAtNight) Note("The bedrooms' windows are shut at night for noise, and the homes judged as naturally ventilated all the same: where their fans are to cool them, judge them as mechanically ventilated.");
            }

            var vulnerable = _settings.VulnerableOccupants || Overheating.Residences(_document) == "residential (institutional)";
            var scene = panes.Any(pane => pane.Points.Count > 0) ? Daylight.SceneOf(_document) : null;
            return new DynamicRun(model, panes, scene, _north, judged, _units.Select(each => each.Name).ToList(), _settings.OverheatingRoute, vulnerable,
                Modelled(panes, fans, fanPower, permeability, vulnerable, communal), _notes);
        }

        private double FloorOf(Room room) => (_document.FindLevel(room.LevelId)?.Elevation ?? 0) + room.BaseOffset;

        private double? Bearing(double? facing) => facing is { } way ? ((way - _north) % 360 + 360) % 360 : null;

        /// <summary>A surface of a room as the heat loss finds it, as the engine takes it.</summary>
        private void Read(int room, HeatLossLine line, List<ThermalSurface> surfaces, List<Pane> panes)
        {
            if (line.Kind == HeatSurface.SlabEdge || line.Area <= 0 || line.Bare <= 0) return;
            var outside = line.Path == HeatPath.Outside;
            var bearing = Bearing(line.Facing) ?? 0;
            if (line.Kind == HeatSurface.Window && outside)
            {
                var (g, _, _, triple, _) = SapSurvey.GlazingOf(_document, line.Through);
                var single = line.Through is Window window && _document.FindType<WindowType>(window.TypeId)?.GlazingType.Contains("single", StringComparison.OrdinalIgnoreCase) == true;
                var glass = new ThermalWindow
                {
                    Name = line.What, Room = room, Area = line.Area, Glass = Math.Min(line.Area, Overheating.GlassOf(_document, line)), UValue = Math.Min(5.7, line.Bare), Solar = g > 0 ? g : 0.63,
                    Panes = triple ? 3 : single ? 1 : 2, Tilt = line.Tilt ?? 90, Bearing = bearing
                };
                panes.Add(PaneOf(glass, line));
                return;
            }

            var next = line.Next is { } neighbour && _index.TryGetValue(neighbour, out var at) ? at : -1;
            var beyond = line.Path switch
            {
                HeatPath.Outside => FarSide.Outdoors,
                HeatPath.Ground => line.Kind == HeatSurface.SuspendedFloor ? FarSide.Sheltered : FarSide.Steady,
                HeatPath.Room when next >= 0 => FarSide.Room,

                // An inside wall with no room behind it is taken as a party wall: next door as warm.
                HeatPath.Unheated when line.Next is null && line.Kind is HeatSurface.Wall or HeatSurface.Door => FarSide.Alike,
                _ => FarSide.Sheltered
            };
            var tilt = line.Kind switch
            {
                HeatSurface.Roof or HeatSurface.CeilingUnderLoft or HeatSurface.Ceiling => 0.0,
                HeatSurface.GroundFloor or HeatSurface.SuspendedFloor or HeatSurface.Floor => 180,
                _ => 90
            };
            var (films, far) = line.Kind switch
            {
                HeatSurface.Roof or HeatSurface.CeilingUnderLoft or HeatSurface.Ceiling => (0.14, 0.10),
                HeatSurface.GroundFloor or HeatSurface.SuspendedFloor or HeatSurface.Floor => (0.21, 0.17),
                _ => (0.17, 0.13)
            };
            var layers = Layers(line, room);
            if (beyond == FarSide.Steady)
            {
                // ISO 13370: the floor, half a metre of soil, and as much more as brings the whole to its U-value, over ground at the year's mean.
                var own = layers.Sum(layer => layer.Resistance);
                var rest = Math.Max(0.05, 1 / line.Bare - 0.17 - own - Soil.Resistance);
                surfaces.Add(new ThermalSurface
                {
                    Name = line.What, Room = room, Area = line.Area, Layers = layers.Prepend(Soil).ToList(), Beyond = beyond, Tilt = tilt,
                    FarTemperature = _weather.MeanTemperature, FarCoefficient = 1 / rest
                });
                return;
            }

            surfaces.Add(new ThermalSurface
            {
                Name = line.What, Room = room, Area = line.Area, Layers = Scaled(layers, 1 / line.Bare - films), Beyond = beyond, Next = next, Tilt = tilt, Bearing = bearing,
                FarCoefficient = 1 / far
            });
        }

        /// <summary>A wall's, floor's or roof's layers from the far side to the room; a door, or what has none known, as nothing but its resistance.</summary>
        private List<ThermalLayer> Layers(HeatLossLine line, int room)
        {
            CompoundStructure? structure = null;
            var reversed = false;
            switch (line.Through)
            {
                case Wall wall when _document.GetWallType(wall) is { } type:
                    structure = type.Structure;

                    // The layers run from the outer face in: turned round where the room is on that side of the wall.
                    var centre = _rooms[room].Room.GetBoundary(_document).Centroid;
                    reversed = line.Path != HeatPath.Outside && wall.Locate(type.Structure, centre).Across > 0;
                    break;
                case Floor floor:
                    structure = _document.FindType<SlabType>(floor.TypeId)?.Structure;

                    // From the top down: turned round for the room over it.
                    reversed = line.Kind is HeatSurface.GroundFloor or HeatSurface.SuspendedFloor or HeatSurface.Floor;
                    break;
                case Roof roof:
                    structure = _document.FindType<SlabType>(roof.TypeId)?.Structure;
                    break;
            }

            var layers = new List<ThermalLayer>();
            foreach (var layer in structure?.Layers.Where(layer => layer.Thickness > 0) ?? Enumerable.Empty<MaterialLayer>())
            {
                if (_document.FindMaterial(layer.MaterialId) is not { } material) continue;
                if (material.Density < 5) layers.Add(ThermalLayer.Resisting(Math.Max(0.05, Thermal.AirGap(layer.Thickness))));
                else if (material.ThermalConductivity > 0) layers.Add(new ThermalLayer(layer.Thickness / 1000, material.ThermalConductivity, material.Density, SapSurvey.SpecificHeat(material)));
            }

            if (reversed) layers.Reverse();
            return layers.Count > 0 ? layers : new List<ThermalLayer> { ThermalLayer.Resisting(1 / line.Bare - 0.17) };
        }

        /// <summary>Layers brought to a resistance, m²K/W, by the one that resists most - a wall's insulation, with the studs its U-value counts, a ceiling's, with the loft over it.</summary>
        private static IReadOnlyList<ThermalLayer> Scaled(List<ThermalLayer> layers, double resistance)
        {
            var own = layers.Sum(layer => layer.Resistance);
            var short_ = Math.Max(0.02, resistance) - own;
            if (Math.Abs(short_) < 0.005) return layers;
            var most = layers.IndexOf(layers.MaxBy(layer => layer.Resistance));
            var wanted = Math.Max(0.02, layers[most].Resistance + short_);
            layers[most] = layers[most] with { Conductivity = layers[most].Thickness / wanted };
            return layers;
        }

        /// <summary>Where a window's glass is looked for, to find what shades it: points over it just outside the wall's or the roof's face, and how far in to look.</summary>
        private Pane PaneOf(ThermalWindow window, HeatLossLine line)
        {
            const int across = 4, up = 4;
            const double proud = 20;
            var points = new List<Point3D>();
            switch (line.Through)
            {
                case Opening opening when _document.Find<Wall>(opening.HostWallId) is { } wall && _document.GetWallType(wall) is { } type && _document.FindType<OpeningType>(opening.TypeId) is { } openingType && line.Facing is { } facing:
                {
                    var half = type.Structure.TotalWidth / 2;
                    var out_ = new Vector2D(Math.Sin(facing * Math.PI / 180), Math.Cos(facing * Math.PI / 180));
                    var middle = wall.PointAt(type.Structure, opening.DistanceAlongWall, 0);
                    var side = (wall.PointAt(type.Structure, opening.DistanceAlongWall, half) - middle).Dot(out_) >= 0 ? 1 : -1;
                    var floor = _document.FindLevel(opening.LevelId)?.Elevation ?? 0;
                    var (sill, height) = opening.Placed(_document, openingType, wall);
                    var width = opening.WidthOf(openingType);
                    for (var i = 0; i < across; i++)
                    for (var j = 0; j < up; j++)
                    {
                        var at = wall.PointAt(type.Structure, opening.DistanceAlongWall + width * ((i + 0.5) / across - 0.5) * 0.9, side * (half + proud));
                        points.Add(new Point3D(at.X, at.Y, floor + sill + height * (0.05 + 0.9 * (j + 0.5) / up)));
                    }

                    return new Pane(window, points, (out_.X, out_.Y, 0), 2 * half + proud);
                }

                case Wall curtain when line.Facing is { } facing:
                {
                    var out_ = new Vector2D(Math.Sin(facing * Math.PI / 180), Math.Cos(facing * Math.PI / 180));
                    var floor = _document.FindLevel(curtain.LevelId)?.Elevation ?? 0;
                    for (var i = 0; i < 2 * across; i++)
                    for (var j = 0; j < up; j++)
                    {
                        var at = curtain.Start + (curtain.End - curtain.Start) * ((i + 0.4) / (2 * across)) + out_ * 200;
                        points.Add(new Point3D(at.X, at.Y, floor + 300 + 2000 * (j + 0.4) / up));
                    }

                    return new Pane(window, points, (out_.X, out_.Y, 0), 400);
                }

                case RoofWindow roofWindow when RoofWindows.Frame(_document, roofWindow) is { } frame:
                {
                    var (a, b) = (-frame.Plane.A, -frame.Plane.B);
                    var length = Math.Sqrt(a * a + b * b + 1);
                    var normal = (X: a / length, Y: b / length, Z: 1 / length);
                    var corners = frame.Glass;
                    for (var i = 0; i < across; i++)
                    for (var j = 0; j < up; j++)
                    {
                        var at = corners[0] + (corners[1] - corners[0]) * ((i + 0.5) / across) + (corners[^1] - corners[0]) * ((j + 0.5) / up);
                        points.Add(new Point3D(at.X + normal.X * 150, at.Y + normal.Y * 150, frame.Top(at) + normal.Z * 150));
                    }

                    return new Pane(window, points, normal, 500);
                }

                default: return new Pane(window, points, (0, 0, 1), 0);
            }
        }

        /// <summary>The windows, doors and stairs air passes through, with their rules; and which rooms share their air, as homes.</summary>
        private List<AirOpening> Openings()
        {
            var openings = new List<AirOpening>();
            var shutters = _settings.Shutters;
            var noisy = _settings.NoisyAtNight;
            var storeys = _rooms.Select(room => _document.FindLevel(room.Room.LevelId)?.Elevation ?? 0).ToArray();
            var lowest = storeys.Min();

            // Windows and glazed doors, as far as the simplified method has them open - the entrance door shut.
            foreach (var opening in Overheating.All(_document).SelectMany(unit => unit.Openings).Where(opening => opening.Equivalent > 0))
            {
                if (!_index.TryGetValue(opening.Room, out var room)) continue;
                var accessible = storeys[room] <= lowest + 1 || Security.EasilyAccessible(_document, opening.Element);
                var (profile, sleeps) = (_profiles[room], Tm59.Sleeps(_profiles[room]));
                var (height, middle) = Span(opening);
                openings.Add(new AirOpening
                {
                    Name = opening.Name, From = room, Area = opening.Equivalent, Height = height, Middle = middle, Bearing = opening.Element is RoofWindow ? null : opening.Bearing,
                    Rule = moment =>
                    {
                        var hour = moment.HourOfDay;
                        if (noisy && sleeps && hour is >= 23 or < 7) return 0;
                        if (hour is >= 23 or < 8) return (!accessible || shutters) && moment.AtEleven > 23 ? 1 : 0;
                        if (accessible && !shutters && !Tm59.Occupied(profile, hour)) return 0;
                        return Math.Clamp((moment.Room - 22) / 4, 0, 1);
                    }
                });
            }

            // Inside: doors within a home, the bedrooms' shut while they sleep; the openings where one room runs into another; and the stairs.
            var joined = Enumerable.Range(0, _rooms.Count).ToArray();
            int Find(int i) => joined[i] == i ? i : joined[i] = Find(joined[i]);
            bool Together(Room? a, Room? b, out int one, out int other)
            {
                (one, other) = (-1, -1);
                if (a is null || b is null || ReferenceEquals(a, b) || !_index.TryGetValue(a, out one) || !_index.TryGetValue(b, out other)) return false;
                return _unitOf.GetValueOrDefault(a) == _unitOf.GetValueOrDefault(b);
            }

            foreach (var door in _document.All<Door>())
            {
                if (_document.Find<Wall>(door.HostWallId) is not { } wall || _document.FindType<DoorType>(door.TypeId) is not { } type) continue;
                var (a, b) = Doors.RoomsBeside(_document, door);
                if (!Together(a, b, out var one, out var other)) continue;
                var (shared, sleeps) = (!_unitOf.ContainsKey(a!), Tm59.Sleeps(_profiles[one]) || Tm59.Sleeps(_profiles[other]));
                var floor = ((_document.FindLevel(wall.LevelId)?.Elevation ?? 0) - _ground) / 1000;
                var (width, height) = (door.WidthOf(type) / 1000, door.HeightOf(type) / 1000);
                joined[Find(one)] = Find(other);
                openings.Add(new AirOpening { Name = $"Under {type.Name}", From = one, To = other, Area = Undercut, Middle = floor });

                // A shared corridor's doors are fire doors, kept shut.
                if (!shared)
                    openings.Add(new AirOpening
                    {
                        Name = type.Name, From = one, To = other, Area = width * height, Height = height, Middle = floor + height / 2,
                        Rule = sleeps ? moment => moment.HourOfDay is >= 23 or < 8 ? 0 : 1 : null
                    });
            }

            foreach (var line in _document.All<RoomSeparator>().Where(line => line.Length > 1))
            {
                var middle = line.Start.MidpointTo(line.End);
                var side = (line.End - line.Start).NormalisedOrDefault(Vector2D.UnitX).PerpendicularLeft();
                if (!Together(RoomsOf.Containing(_document, line.LevelId, middle + side * 150), RoomsOf.Containing(_document, line.LevelId, middle - side * 150), out var one, out var other)) continue;
                joined[Find(one)] = Find(other);
                var height = Math.Min(_rooms[one].Volume / _rooms[one].Area, _rooms[other].Volume / _rooms[other].Area);
                openings.Add(new AirOpening
                {
                    Name = "Open between rooms", From = one, To = other, Area = line.Length / 1000 * height, Height = height, Middle = (storeys[one] - _ground) / 1000 + height / 2
                });
            }

            foreach (var stair in _document.All<Stair>().Where(stair => stair.TopLevelId is not null))
            {
                var walk = Stairs.Layout(_document, stair).WalkingLine;
                if (walk.Count < 2) continue;
                if (!Together(RoomsOf.Containing(_document, stair.LevelId, walk[0]), RoomsOf.Containing(_document, stair.TopLevelId!.Value, walk[^1]), out var foot, out var head)) continue;
                joined[Find(foot)] = Find(head);
                openings.Add(new AirOpening
                {
                    Name = "Stair", From = foot, To = head, Area = Math.Max(0.6, stair.Width / 1000) * 2.5, Middle = (storeys[head] - _ground) / 1000, Level = true
                });
            }

            var homes = new Dictionary<int, int>();
            for (var i = 0; i < _rooms.Count; i++)
            {
                var root = Find(i);
                if (!homes.TryGetValue(root, out var home)) homes[root] = home = homes.Count;
                _homes[i] = home;
            }

            return openings;
        }

        /// <summary>How high the part of an opening that opens is, and its middle over the ground, m.</summary>
        private (double Height, double Middle) Span(OverheatingOpening opening)
        {
            if (opening.Element is RoofWindow window && RoofWindows.Frame(_document, window) is { } frame)
            {
                var (low, high) = (frame.Corners.Min(frame.Top), frame.Corners.Max(frame.Top));
                return (Math.Max(0.1, (high - low) / 1000), ((low + high) / 2 - _ground) / 1000);
            }

            if (opening.Element is not Opening inWall || _document.Find<Wall>(inWall.HostWallId) is not { } wall || _document.FindType<OpeningType>(inWall.TypeId) is not { } type) return (0, 0);
            var floor = _document.FindLevel(inWall.LevelId)?.Elevation ?? 0;
            var (sill, height) = inWall.Placed(_document, type, wall);
            var (from, to) = (0.0, height);
            if (type is WindowType windowType && WindowLights.Of(windowType).Where(light => light.Opens).ToList() is { Count: > 0 } lights)
            {
                var scale = height / Math.Max(1, windowType.Height);
                (from, to) = (lights.Min(light => light.Bottom) * scale, lights.Max(light => light.Top) * scale);
            }

            return ((to - from) / 1000, (floor + sill + (from + to) / 2 - _ground) / 1000);
        }

        /// <summary>The heat that stands in each room all the time, W: a cylinder's loss, and communal pipes' in the corridors.</summary>
        private double[] StandingGains(out double communal)
        {
            var gains = new double[_rooms.Count];
            foreach (var cylinder in _document.All<Component>())
            {
                if (_document.FindType<ComponentType>(cylinder.TypeId) is not { Form: ComponentForm.HotWaterCylinder } type) continue;
                if (RoomsOf.Of(_document, cylinder) is not { } room || !_index.TryGetValue(room, out var at)) continue;
                var loss = type.StandingLoss > 0 ? type.StandingLoss : 1.45;
                gains[at] += loss * 1000 / 24;
                Note($"{type.Name} gives off {loss * 1000 / 24:0} W in {_rooms[at].Name}{(type.StandingLoss > 0 ? string.Empty : ": its loss is not given, and 1.45 kWh a day is taken")}.");
            }

            communal = 0;
            if (_units.Count < 2) return gains;
            foreach (var (room, run) in Overheating.CommunalPipes(_document, _units, uprights: true))
            {
                if (!_index.TryGetValue(room, out var at)) continue;
                gains[at] += run * PipeLoss;
                communal += run;
            }

            if (communal > 0) Note($"{communal:0.0} m of communal heating and hot water pipes in the shared corridors are taken to give off {PipeLoss:0} W a metre, insulated.");
            return gains;
        }

        /// <summary>What the building control body is to be told of the modelling (Appendix B, Part 2b).</summary>
        private IReadOnlyList<(string What, string Said)> Modelled(
            IReadOnlyList<Pane> panes, (double Efficiency, IReadOnlyDictionary<Room, (double Supply, double Extract)> Rooms)? fans, double fanPower, double permeability, bool vulnerable, double communal)
        {
            var said = new List<(string, string)>
            {
                ("Weather file", $"{_weather.Name} - {_weather.Place}{(_weather.IsDesignSummer ? ", design summer year 1 for the 2020s, high emissions, 50th percentile, as TM59 asks" : ". It is not CIBSE's design summer year 1 for the 2020s, high emissions, 50th percentile, by its name: the results show how the homes behave, and not compliance")}"),
                ("Units modelled", _units.Count == 1 ? "The whole home" : $"All {_units.Count} of them, together with the shared corridors and stairs, so no sample had to be chosen"),
                ("Occupancy", "TM59:2017's, by room: bedrooms all day and night, living rooms and kitchens from 9 am to 10 pm, 75 W of heat from each person" + (vulnerable ? "; the occupants taken as vulnerable (Category I)" : string.Empty)),
                ("Equipment and lighting", $"TM59:2017's, by room and hour; lighting 2 W/m² from 6 pm to 11 pm{(communal > 0 ? $"; communal pipes {PipeLoss:0} W a metre" : string.Empty)}"),
                ("Window opening", "By day (8 am to 11 pm) from 22 °C, fully open at 26 °C; at night fully open where the room is over 23 °C at 11 pm, except on the ground floor and where easily accessible, where they are shut"
                                   + (_settings.Shutters ? " unless shuttered securely, as here" : ", as they are by day while nobody is in the room") + (_settings.NoisyAtNight ? "; bedroom windows shut from 11 pm to 7 am for noise" : string.Empty)
                                   + ". The entrance door shut all the time. Inside doors open, the bedrooms' shut from 11 pm to 8 am"),
                ("Heating", $"To {Heated:0} °C from October to April and {SetBack:0} °C the rest of the year, nothing given off by its pipes"),
                ("Free areas", "Each window's equivalent area by Appendix D's tables, 100 mm open at most where it is not guarded (Table 3.1) - listed with the simplified method's openings"),
                ("Infiltration and fans", $"{permeability:0.##} m³/h·m² at 50 Pa, a twentieth of it all the time" + (fans is not { } running ? "; no continuous fans"
                    : running.Efficiency > 0 ? $"; supply and extract with heat recovery, {running.Rooms.Values.Sum(each => each.Supply) / 3.6:0} l/s, passed by its heat exchanger when the rooms are over 22 °C, its fans {fanPower:0.0#} W/(l/s)"
                    : $"; continuous extract, {running.Rooms.Values.Sum(each => each.Extract) / 3.6:0} l/s")),
                ("Glazing", panes.Count == 0 ? "None" : string.Join("; ", panes.Select(pane => pane.Window).GroupBy(window => (U: Math.Round(window.UValue, 2), G: Math.Round(window.Solar, 2))).OrderByDescending(each => each.Sum(window => window.Glass))
                    .Select(each => $"{each.Sum(window => window.Glass):0.0} m² of glass of g-value {each.Key.G:0.00}, in windows of {each.Key.U:0.00} W/m²K"))),
                ("Shading", "What stands before each window in the model: its reveal, balconies, eaves, the building itself and linked models. Blinds, curtains and trees are not counted (2.8, 2.9)" + (_settings.Shutters ? ", nor the shutters' own shade" : string.Empty)),
                ("Mechanical cooling", "None")
            };
            if (_settings.Shutters) Note("The shutters are taken to keep open windows secure; the shade they give is not counted.");
            if (fans is { Efficiency: > 0 }) Note("The heat recovery unit is taken to have a summer bypass.");
            Note("Outside walls and roofs are taken to absorb 0.6 of the sun on them and as unshaded; the ground round the building to throw 0.2 of it back.");
            return said;
        }
    }
}

/// <summary>A model read for the dynamic method, to be run away from the document - on another thread - and judged.</summary>
public sealed class DynamicRun
{
    private readonly ThermalModel _model;
    private readonly IReadOnlyList<DynamicOverheating.Pane> _panes;
    private readonly RenderScene? _scene;
    private readonly double _north;
    private readonly IReadOnlyList<DynamicOverheating.Judged> _rooms;
    private readonly IReadOnlyList<string> _units;
    private readonly OverheatingRoute _route;
    private readonly bool _vulnerable;
    private readonly IReadOnlyList<(string What, string Said)> _modelled;
    private readonly IReadOnlyList<string> _notes;

    internal DynamicRun(
        ThermalModel model, IReadOnlyList<DynamicOverheating.Pane> panes, RenderScene? scene, double north, IReadOnlyList<DynamicOverheating.Judged> rooms, IReadOnlyList<string> units,
        OverheatingRoute route, bool vulnerable, IReadOnlyList<(string What, string Said)> modelled, IReadOnlyList<string> notes)
    {
        (_model, _panes, _scene, _north, _rooms, _units, _route, _vulnerable, _modelled, _notes) = (model, panes, scene, north, rooms, units, route, vulnerable, modelled, notes);
    }

    /// <summary>The building as it is run.</summary>
    public ThermalModel Model => _model;

    /// <summary>Shades the windows, runs the year and judges each room. The progress told is the share done.</summary>
    public DynamicAssessment Run(IProgress<double>? progress = null, CancellationToken cancel = default)
    {
        Shade(cancel);
        var year = _model.Run(progress, cancel);
        var means = Tm59.RunningMean(_model.Weather);
        DynamicRoom Judge(DynamicOverheating.Judged room)
        {
            var hours = Tm59.Count(year.Operative[room.Index], room.Profile, means, _vulnerable);
            return new DynamicRoom(room.Room, room.Name, room.Profile, room.Floor, year.Operative[room.Index], hours, Checks(room, hours).ToList());
        }

        var units = _units.Select(unit => new DynamicUnit(unit, _rooms.Where(room => room.Unit == unit && room.Profile is not Tm59Profile.None and not Tm59Profile.Communal).Select(Judge).ToList()))
            .Where(unit => unit.Rooms.Count > 0).ToList();
        var corridors = _rooms.Where(room => room.Profile == Tm59Profile.Communal).Select(Judge).ToList();
        return new DynamicAssessment(_model.Weather, _route, _vulnerable, units, corridors, _modelled, _notes, means);
    }

    /// <summary>The checks TM59 makes of a room, by whether its home is taken as naturally or mechanically ventilated.</summary>
    private IEnumerable<FhsCheck> Checks(DynamicOverheating.Judged room, Tm59Hours hours)
    {
        static string Of(int over, int most) => over == 0 ? $"none, {most} allowed" : $"{over:N0} hour{(over == 1 ? string.Empty : "s")}, {most} allowed";
        if (room.Profile == Tm59Profile.Communal)
        {
            yield return new FhsCheck("Over 28 °C (a risk to report, not a failure)", hours.Fixed.Over <= hours.Fixed.Most, $"{Of(hours.Fixed.Over, hours.Fixed.Most)} - 3% of the year's {hours.Fixed.Of:N0}") { Element = room.Room };
            yield break;
        }

        if (_route == OverheatingRoute.Mechanical || !room.Opens)
        {
            yield return new FhsCheck($"Over 26 °C while occupied ({(room.Opens || _route == OverheatingRoute.Mechanical ? "mechanically ventilated" : "no window opens")})", hours.Fixed.Over <= hours.Fixed.Most, $"{Of(hours.Fixed.Over, hours.Fixed.Most)} - 3% of the year's {hours.Fixed.Of:N0} occupied") { Element = room.Room };
            yield break;
        }

        yield return new FhsCheck("A degree or more over the adaptive limit, May to September (a)", hours.Summer.Over <= hours.Summer.Most,
            $"{Of(hours.Summer.Over, hours.Summer.Most)} - 3% of {hours.Summer.Of:N0} occupied") { Element = room.Room };
        if (Tm59.Sleeps(room.Profile))
            yield return new FhsCheck("Over 26 °C from 10 pm to 7 am (b)", hours.Night.Over <= hours.Night.Most, $"{Of(hours.Night.Over, hours.Night.Most)} - 1% of the year's nights") { Element = room.Room };
    }

    /// <summary>Finds how much of each window each part of the sky lights, by lines from its glass out through the model.</summary>
    private void Shade(CancellationToken cancel)
    {
        if (_scene is not { } scene) return;
        Parallel.ForEach(_panes.Where(pane => pane.Points.Count > 0), new ParallelOptions { CancellationToken = cancel }, pane =>
        {
            var out_ = new Vector3((float)pane.Normal.X, (float)pane.Normal.Y, (float)pane.Normal.Z);

            // The glass: what a line in from each point meets first, where it is glass; a point on a frame or a glazing bar is left out.
            var from = new List<Vector3>();
            foreach (var point in pane.Points)
            {
                var start = scene.ToScene(point);
                if (scene.Intersect(start, -out_, (float)(pane.Depth / 1000), out var hit) && scene.Materials[scene.MaterialOf[hit.Triangle]].Glass) from.Add(start - out_ * (hit.T - 0.002f));
            }

            if (from.Count == 0) from.AddRange(pane.Points.Select(scene.ToScene));
            var lit = new double[SkyShade.Rows, SkyShade.Columns];
            for (var row = 0; row < SkyShade.Rows; row++)
            for (var column = 0; column < SkyShade.Columns; column++)
            {
                var (altitude, azimuth) = SkyShade.Towards(row, column);
                var way = SunPosition.Direction(altitude, azimuth, _north);
                var direction = new Vector3((float)way.X, (float)way.Y, (float)way.Z);

                // Edge on and behind, as the edge it nearly sees: what it is asked for between the two is right.
                var square = Vector3.Dot(direction, out_);
                if (square < 0.03f) direction = Vector3.Normalize(direction + out_ * (0.03f - square));
                lit[row, column] = from.Average(origin => scene.Transmission(origin, direction));
            }

            pane.Window.Shade = new SkyShade(lit, pane.Window.Tilt, pane.Window.Bearing);
        });
    }
}
