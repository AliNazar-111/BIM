using System.Text.RegularExpressions;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Core.Energy;

/// <summary>The home as the model gives it to SAP, and what had to be taken that the model does not say.</summary>
public sealed record SapModel(SapDwelling Home, IReadOnlyList<string> Notes)
{
    /// <summary>What the home is called, where the building's rooms are named into homes - "Flat 3"; nothing for a house on its own.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Whether it is a flat of a block drawn round it: its solar electricity asked of the block, and its rates allowed to be met with the other flats' on average.</summary>
    public bool Block { get; init; }

    /// <summary>The home as a sentence has it: "Flat 3", or "The home".</summary>
    public string Said => Name.Length > 0 ? Name : "The home";

    /// <summary>Whether there is a home to rate at all - a heated room enclosed.</summary>
    public bool Empty => Home.FloorArea <= 0;
}

/// <summary>
/// The home read off the model for SAP 10.3: its heated rooms' floor area and volume, each of their
/// surfaces from the heat loss - with its U-value as its layers or its maker give it, the thermal
/// bridges counted on their own - and its junctions measured round the rooms: lintels, sills and
/// jambs, the ground and intermediate floors, eaves and gables, corners and party walls, each by
/// its length; the heat its surfaces hold; its living room; how it is ventilated and heated, its
/// hot water, showers and baths, its lights and the solar arrays on its roofs.
///
/// A building of several homes - flats, a terrace, flats over a shop - is taken home by home, by the names given in its rooms, each with its own rooms,
/// surfaces, services and fittings (round 249: all of it was rated as one home). What is between a home and the rest of the building goes by what is beyond:
/// another home, or a part heated as the home is, a party wall and nothing lost through a floor or a ceiling (3.6, 3.7); a stair, a corridor or a garage not
/// heated, a surface losing heat with the shelter of Tables 3.1 to 3.3; and a junction shared by two homes, half its ψ in each (SAP conventions 5.11).
/// </summary>
public static class SapSurvey
{
    /// <summary>
    /// The thermal resistance of an unheated space beside the home, m²K/W - an integral garage's with the
    /// walls between it and the home its outside walls, one wall and its floor (Table 3.1): the least.
    /// </summary>
    public const double UnheatedResistance = 0.25;

    /// <summary>What a room is called that is the living room (section 7: the lounge, or the biggest room for sitting in).</summary>
    private static readonly string[] LivingWords = { "living", "lounge", "sitting", "family", "reception", "snug", "drawing" };
    private static readonly string[] NotLivingWords = { "bed", "bath", "shower", "en-suite", "ensuite", "wc", "toilet", "cloak", "utility", "kitchen", "hall", "landing", "store", "cupboard", "study" };

    /// <summary>Where a room's walls meet a floor or a roof, as its junctions are counted.</summary>
    private enum Edge
    {
        Within,
        Party,
        Ground,
        Exposed,
        Loft,
        Rafter,
        Flat
    }

    /// <summary>A side of a room: the wall along it and what is beyond - and nothing where it has no wall.</summary>
    private readonly record struct Side(SapFacing? Facing, Point2D From, Point2D To, Wall? Wall)
    {
        public bool Envelope => Facing is { What: SapBeyond.Open or SapBeyond.Sheltered };
        public bool Party => Facing is { What: SapBeyond.Party };
    }

    private const string NoRoom = "No heated room is enclosed - the home's rooms are wanted, bounded by its walls.";

    private static readonly Room None = new();

    private static SapModel Nothing(string why) => new(new SapDwelling(), new[] { why });

    /// <summary>The home as the model has it, for SAP - a building's only one, or the first of its homes (<see cref="Homes"/>).</summary>
    public static SapModel Of(BimDocument document)
    {
        var homes = Homes(document);
        return homes.FirstOrDefault(home => !home.Empty) ?? homes.FirstOrDefault() ?? Nothing(Domestic.NotHomes(document) ?? NoRoom);
    }

    /// <summary>Each home of the model for SAP, by its name in its rooms: a house on its own as one; in a building of another use, the flats in it.</summary>
    public static IReadOnlyList<SapModel> Homes(BimDocument document) => Block(document).Homes;

    /// <summary>The building's homes for SAP, each on its own, with its solar arrays shared out between them.</summary>
    public static SapBlock Block(BimDocument document)
    {
        using var cache = ModelCache.Begin(document);
        using var outlines = new RoomsOf.Outlines();
        var building = new SapBuilding(document);
        var notes = new List<string>();
        var arrays = Arrays(document, notes);
        var each = arrays.Select(array => array.Array).ToList();
        var homes = building.Homes.Select((_, i) => Read(building, i)).ToList();
        if (building.Named)
        {
            // A room of no home that is not a way to them - a bedroom its flat's name was not given in - is in none of the ratings.
            var stray = building.Rooms.Where(room => room.Heated && building.HomeOf(room.Room) < 0 && Domestic.Rules(document) && !building.Common(room.Room)).Select(room => room.Name).ToList();
            if (stray.Count > 0)
                notes.Add($"{string.Join(", ", stray.Take(6))}{(stray.Count > 6 ? $" and {stray.Count - 6} more" : string.Empty)} {(stray.Count == 1 ? "is" : "are")} named into no home, and so in none of the ratings: set the room's Dwelling where it is part of one.");
            var (area, storeys) = homes.Any(home => home.Home.Flat) ? building.Size() : (0, 0);
            return new SapBlock(Shared(building, homes, arrays, area, notes), each, area, storeys, notes);
        }

        // A home on its own has all of them.
        if (homes.Count > 0 && FireDesign.UseOf(document) == BuildingUse.Flats)
            notes.Add("This is a building of flats with none of its rooms named into one: it is rated as if all of it were one home. Set each room's Dwelling, and each flat is rated by itself.");
        var battery = document.ProjectInformation.Energy.Battery;
        return new SapBlock(homes.Select(home => home.Empty ? home : home with { Home = home.Home with { Photovoltaics = each, Battery = battery }, Notes = home.Notes.Concat(notes).ToList() }).ToList(),
            each, 0, 0, Array.Empty<string>());
    }

    /// <summary>
    /// The solar arrays shared out between the homes (SAP Appendix M1). One over houses is each house's as far as it is over it. A block's are its flats': to
    /// the landlord's supply, each flat has its share of the whole building's floor, with no credit to its costs (case c); to each flat's own supply, its share
    /// of the flats' floor (a); straight to every flat, the same with none sold (b). A battery goes as they do.
    /// </summary>
    private static IReadOnlyList<SapModel> Shared(SapBuilding building, IReadOnlyList<SapModel> homes, IReadOnlyList<(Roof Roof, SapPhotovoltaic Array)> arrays, double totalArea, List<string> notes)
    {
        var settings = building.Document.ProjectInformation.Energy;
        if (arrays.Count == 0) return homes;
        var given = homes.Select(_ => new List<SapPhotovoltaic>()).ToList();
        var flats = homes.Where(home => home.Home.Flat && !home.Empty).Sum(home => home.Home.FloorArea);
        var pooled = false;
        foreach (var (roof, array) in arrays)
        {
            // How much of each home lies under the roof it is on.
            var under = new double[homes.Count];
            foreach (var room in building.Rooms.Where(room => building.HomeOf(room.Room) >= 0))
            {
                var pieces = HeatLoss.Pieces(building.Boundaries[room.Room].Polygon);
                under[building.HomeOf(room.Room)] += room.Area * pieces.Count(roof.Contains) / pieces.Count;
            }

            var over = Enumerable.Range(0, homes.Count).Where(i => under[i] > 0.5 && !homes[i].Empty).ToList();
            if (over.Count > 0 && over.All(i => !homes[i].Home.Flat))
            {
                var all = over.Sum(i => under[i]);
                foreach (var i in over) given[i].Add(array with { PeakPower = array.PeakPower * under[i] / all });
                if (over.Count > 1) notes.Add($"{array.Name}, {array.PeakPower:0.##} kWp, is over {over.Count} houses: each is given the part of it over it.");
                continue;
            }

            if (flats <= 0)
            {
                notes.Add($"{array.Name}, {array.PeakPower:0.##} kWp, is over none of the homes: it is not counted for any of them.");
                continue;
            }

            pooled = true;
            var whole = settings.SolarSupply == SolarSupply.Landlord ? Math.Max(totalArea, flats) : flats;
            for (var i = 0; i < homes.Count; i++)
                if (homes[i].Home.Flat && !homes[i].Empty) given[i].Add(array with { PeakPower = array.PeakPower * homes[i].Home.FloorArea / whole });
        }

        if (pooled)
            notes.Add(settings.SolarSupply switch
            {
                SolarSupply.EachHome => "The solar arrays are taken to feed each flat's own supply, shared by floor area: credited to its emissions, primary energy and costs (SAP Appendix M1, case a).",
                SolarSupply.SharedDirectly => "The solar arrays are taken to feed every flat directly, with no connection of their own to the grid or the landlord's supply: shared by floor area, none of it sold (SAP Appendix M1, case b).",
                _ => $"The solar arrays are taken to feed the landlord's supply: each flat is given its share of the building's {totalArea:0} m², towards its emissions and primary energy but not its costs or its SAP rating (SAP Appendix M1, case c)."
            });
        var total = arrays.Sum(each => each.Array.PeakPower);
        return homes.Select((home, i) => given[i].Count == 0 ? home : home with
        {
            Home = home.Home with
            {
                Photovoltaics = given[i], Battery = settings.Battery * given[i].Sum(array => array.PeakPower) / total,
                Export = !home.Home.Flat || settings.SolarSupply != SolarSupply.SharedDirectly,
                PhotovoltaicsCutCosts = !home.Home.Flat || settings.SolarSupply != SolarSupply.Landlord
            }
        }).ToList();
    }

    /// <summary>The solar arrays on the building's roofs, each on its roof's face turned most to the south.</summary>
    public static IReadOnlyList<SapPhotovoltaic> Arrays(BimDocument document) => Arrays(document, null).Select(each => each.Array).ToList();

    private static IReadOnlyList<(Roof Roof, SapPhotovoltaic Array)> Arrays(BimDocument document, List<string>? notes)
    {
        var arrays = new List<(Roof, SapPhotovoltaic)>();
        foreach (var roof in document.All<Roof>().Where(roof => roof.SolarPeakPower > 0))
        {
            var (orientation, tilt, area) = ArrayOn(document, roof, document.ProjectInformation.TrueNorth);
            var shading = roof.SolarOvershading switch
            {
                PvOvershading.Modest => 0.8,
                PvOvershading.Significant => 0.5,
                PvOvershading.Heavy => 0.35,
                PvOvershading.Severe => 0.2,
                _ => 1.0
            };
            arrays.Add((roof, new SapPhotovoltaic(document.FindType<SlabType>(roof.TypeId)?.Name ?? "Roof", roof.SolarPeakPower, orientation, tilt, shading) { Source = roof }));
            if (area > 0 && roof.SolarPeakPower / 0.22 > area)
                notes?.Add($"{roof.SolarPeakPower:0.##} kWp wants about {roof.SolarPeakPower / 0.22:0} m² of panels at 0.22 kWp/m², more than the {area:0} m² of the roof's face it is on.");
        }

        return arrays;
    }

    /// <summary>One home of a building read off the model - all but its solar arrays.</summary>
    private static SapModel Read(SapBuilding building, int home)
    {
        var document = building.Document;
        var name = building.Homes[home].Name;
        var notes = new List<string>();
        var project = document.ProjectInformation;
        var settings = project.Energy;
        var north = project.TrueNorth;
        var all = building.Rooms.Where(room => building.HomeOf(room.Room) == home).ToList();
        var heated = all.Where(room => room.Heated && room.Area > 0).ToList();
        if (heated.Count == 0) return Nothing(name.Length == 0 ? NoRoom : $"{name} has no heated room enclosed by walls yet.") with { Name = name };

        var levels = building.Levels;
        Datums.Level? LevelOf(Guid id) => levels.FirstOrDefault(level => level.Id == id);
        var storeys = heated.Select(room => room.Room.LevelId).Distinct().ToList();
        bool Mine(Room? room) => room is not null && building.HomeOf(room) == home;

        // A storey of its own over a room - or a void on that storey, over a stair - and its walls are counted from floor to floor; else to its ceiling (section 1).
        var heights = new Dictionary<Room, double>();
        double StoreyHeight(RoomHeatLoss room)
        {
            if (heights.TryGetValue(room.Room, out var known)) return known;
            var height = room.Volume / room.Area;
            if (room is { UnderFloor: >= 0.5, FloorOver: { } floor } && (storeys.Contains(floor.LevelId) || !building.Named))
            {
                var over = HeatLoss.Pieces(building.Boundaries[room.Room].Polygon).Where(floor.Contains).Select(at => building.RoomAt(floor.LevelId, at, room.Room)).ToList();
                if (over.Count(there => there is null || Mine(there)) * 2 >= over.Count) height = room.Storey;
            }
            else if (room.UnderFloor <= 0) height = Math.Max(height, room.Storey);

            return heights[room.Room] = height;
        }

        // Its size to the inside of its outside walls (box 4): its rooms and the floor under the partitions between them - and its volume storey by storey.
        var floorArea = heated.Sum(room => room.Area) + Partitions(document, heated);
        var volume = heated.Sum(room => room.Area * StoreyHeight(room))
                     + heated.GroupBy(room => room.Room.LevelId).Sum(storey => Partitions(document, heated, storey.Key) * storey.Sum(room => room.Area * StoreyHeight(room)) / storey.Sum(room => room.Area));
        var lowest = levels.FirstOrDefault(level => storeys.Contains(level.Id));
        var groundFloor = all.Where(room => room.Room.LevelId == lowest?.Id).Sum(room => room.Area) + (lowest is null ? 0 : Partitions(document, heated, lowest.Id));

        // Its living room: one called so, or the biggest room for sitting in.
        bool Says(Room room, IEnumerable<string> words) => words.Any(word => room.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        var living = heated.Where(room => Says(room.Room, LivingWords)).OrderByDescending(room => room.Area).FirstOrDefault();
        if (living is null)
        {
            living = heated.Where(room => !Says(room.Room, NotLivingWords)).OrderByDescending(room => room.Area).FirstOrDefault()
                     ?? heated.OrderByDescending(room => room.Area).First();
            notes.Add($"No room is called a living room or lounge: {living.Name}, the biggest room for sitting in, is taken as the living area.");
        }

        // What each side of each room is: a wall to a heated room, a party wall, a wall of the envelope - or no wall.
        var sides = new Dictionary<Room, Side[]>();
        var beyond = new Dictionary<(Room, Guid, Room?), SapFacing>();
        foreach (var room in heated)
        {
            var boundary = building.Boundaries[room.Room];
            var polygon = boundary.Polygon;
            var turn = Polygon2D.SignedArea(polygon) >= 0 ? 1 : -1;
            var found = sides[room.Room] = new Side[polygon.Count];
            for (var i = 0; i < polygon.Count && i < boundary.Sides.Count; i++)
            {
                var (from, to) = (polygon[i], polygon[(i + 1) % polygon.Count]);
                if (boundary.Sides[i] is not { } wall || from.DistanceTo(to) < 1) continue;
                var along = (to - from) * (1 / from.DistanceTo(to));
                var outward = new Vector2D(along.Y, -along.X) * turn;
                var type = document.GetWallType(wall);
                var inside = from + (to - from) * 0.5 + outward * ((type?.Width ?? 0) + 150);
                var next = building.RoomAt(room.Room.LevelId, inside, room.Room);

                // A separating wall with no room drawn beyond it: the house next door's.
                var attached = next is null && type?.Separating == true;
                var facing = next is null ? new SapFacing(attached ? SapBeyond.Party : SapBeyond.Open, attached ? 2 : 1)
                    : building.Facing(home, next, () => building.AcrossIsOutside(next, inside, outward));
                found[i] = new Side(facing, from, to, wall);
                beyond.TryAdd((room.Room, wall.Id, next), facing);
            }
        }

        // Its surfaces, from the heat loss: what faces outside, the ground, an unheated space or a neighbour.
        var elements = new List<SapElement>();
        var shelters = new SortedDictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var room in heated)
        foreach (var line in room.Lines.Where(line => line.Kind != HeatSurface.SlabEdge))
        {
            var through = line.Through;
            var host = through as Wall ?? (through is Opening opening ? document.Find<Wall>(opening.HostWallId) : null);
            var type = host is null ? null : document.GetWallType(host);
            var facing = line.Next is null ? new SapFacing(through is Wall && type?.Separating == true ? SapBeyond.Party : SapBeyond.Open)
                : host is not null && beyond.TryGetValue((room.Room, host.Id, line.Next), out var judged) ? judged
                : building.Facing(home, line.Next);

            // Its top storey's walls to its ceiling, whatever the heat loss counts them to.
            var area = Math.Max(0, line.Area - line.Run * Math.Max(0, room.Storey - StoreyHeight(room)));
            if (facing.What == SapBeyond.Own || area <= 0) continue;
            if (facing.What == SapBeyond.Party)
            {
                // A party wall; a door or a window in one, and a floor or a ceiling between homes, lose nothing (3.6).
                if (through is Wall && type is not null) elements.Add(new SapElement(line.What, SapSurface.PartyWall, area, PartyU(document, type)) { Source = through });
                continue;
            }

            // Table 6e's solid door to an unheated corridor has the corridor in its U-value already.
            var sheltered = facing.What == SapBeyond.Sheltered;
            var allowed = line.Kind == HeatSurface.Door && through is Door door && document.FindType<DoorType>(door.TypeId) is { HeatTransferCoefficient: <= 0 };
            var u = sheltered && !allowed ? 1 / (1 / line.Bare + facing.Resistance) : line.Bare;
            if (sheltered && !Mine(line.Next)) shelters[line.Next!.ToString()] = facing.Resistance;
            var orientation = line.Facing is { } way ? ((way - north) % 360 + 360) % 360 : 180;
            switch (line.Kind)
            {
                case HeatSurface.Wall:
                    elements.Add(new SapElement(line.What, SapSurface.Wall, area, u) { Source = through, Orientation = orientation });
                    break;
                case HeatSurface.Door:
                    elements.Add(new SapElement(line.What, SapSurface.Door, area, u) { Source = through, Orientation = orientation });
                    break;
                case HeatSurface.Window:
                    var (g, frame, light, triple, curtain) = GlazingOf(document, through);
                    var kind = through is RoofWindow or Roof ? line.Tilt is < 1 ? SapSurface.Rooflight : SapSurface.RoofWindow : SapSurface.Window;
                    elements.Add(new SapElement(line.What, kind, area, u)
                    {
                        Source = through, Orientation = orientation, Tilt = line.Tilt ?? 90, SolarTransmittance = sheltered ? 0 : g, FrameFactor = frame,
                        LightTransmittance = light, Triple = triple, CurtainWall = curtain, Indoors = sheltered
                    });
                    break;
                case HeatSurface.Roof or HeatSurface.CeilingUnderLoft or HeatSurface.Ceiling:
                    elements.Add(new SapElement(line.What, SapSurface.Roof, area, u) { Source = through, Tilt = 0 });
                    break;
                default:
                    elements.Add(new SapElement(line.What, SapSurface.Floor, area, u) { Source = through, Tilt = 0 });
                    break;
            }
        }

        foreach (var (room, resistance) in shelters)
            notes.Add($"{room} is taken as not heated - no heater is drawn in it and no temperature set for it. What is between it and {(name.Length == 0 ? "the home" : name)} loses heat, less a resistance of {resistance:0.0#} m²K/W for the space (Tables 3.1 to 3.3).");

        // Its junctions and the heat its surfaces hold, room by room round each one's walls.
        var lengths = new Dictionary<(string Code, int Dwellings, double Shelter), double>();
        void Count(string code, double metres, int dwellings = 1, double shelter = 1)
        {
            if (metres > 1e-6) lengths[(code, dwellings, shelter)] = lengths.GetValueOrDefault((code, dwellings, shelter)) + metres;
        }

        double capacity = 0;
        foreach (var room in heated)
        {
            var boundary = building.Boundaries[room.Room];
            var polygon = boundary.Polygon;
            var turn = Polygon2D.SignedArea(polygon) >= 0 ? 1 : -1;
            var height = StoreyHeight(room);
            var level = LevelOf(room.Room.LevelId);
            var below = level is null ? null : building.Next(level.Id, above: false);
            var roofLine = room.Lines.FirstOrDefault(line => line.Kind is HeatSurface.Roof or HeatSurface.CeilingUnderLoft);
            var roof = roofLine?.Through as Roof;
            var roofed = roofLine?.Kind == HeatSurface.CeilingUnderLoft ? Edge.Loft
                : roofLine is not null ? roof is not null && roof.Surface(document).IsFlat ? Edge.Flat : Edge.Rafter
                : Edge.Within;
            var floored = room.Lines.Any(line => line.Kind == HeatSurface.Floor);

            // What is under its floor and over its ceiling just inside a wall, a step at a time along it: each with its share, and how many homes share the junction there.
            List<(Edge Edge, int Dwellings, double Share)> Along(Side side, Vector2D inward, Func<Point2D, (Edge, int)?> at)
            {
                const int steps = 10;
                var found = Enumerable.Range(0, steps).Select(i => at(side.From + (side.To - side.From) * ((i + 0.5) / steps) + inward * 150)).OfType<(Edge Edge, int Dwellings)>().ToList();
                return found.Count == 0 ? new List<(Edge, int, double)> { (Edge.Within, 1, 1) }
                    : found.GroupBy(each => each).Select(group => (group.Key.Edge, group.Key.Dwellings, (double)group.Count() / found.Count)).ToList();
            }

            (Edge, int)? Storey(Guid storey, Point2D at, Edge open)
            {
                var next = building.RoomAt(storey, at, room.Room);
                if (next is null) return building.InWall(storey, at) ? null : (open, 1);
                var facing = building.Facing(home, next);
                return facing.What switch { SapBeyond.Own => (Edge.Within, 1), SapBeyond.Party => (Edge.Party, facing.Dwellings), _ => (open, 1) };
            }

            (Edge, int)? Under(Point2D at) => below is null ? (Edge.Ground, 1) : floored ? Storey(below.Id, at, Edge.Exposed) : (Edge.Within, 1);
            (Edge, int)? Over(Point2D at) => room is { UnderFloor: > 0, FloorOver: { } floor } && (room.UnderFloor >= 1 || floor.Contains(at)) ? Storey(floor.LevelId, at, Edge.Flat) : (roofed, 1);

            var round = sides[room.Room];
            foreach (var side in round)
            {
                if (side is not { Facing: { } facing, Wall: { } wall }) continue;
                var (from, to) = (side.From, side.To);
                var length = from.DistanceTo(to) / 1000;
                var along = (to - from) * (1 / (length * 1000));
                var outward = new Vector2D(along.Y, -along.X) * turn;
                var curtain = document.FindType<CurtainWallType>(wall.TypeId);
                var type = document.GetWallType(wall);

                // The heat it holds: an inside wall from both faces, as each room sees its own; the envelope's from inside.
                var openings = OpeningsIn(document, wall, type, from, to, side.Envelope);
                var net = Math.Max(0, length * height - openings.Sum(opening => opening.Width * opening.Height));
                if (curtain is null && type is not null)
                    capacity += net * (side.Envelope || side.Party ? Kappa(document, type.Structure, fromStart: false)
                        : (Kappa(document, type.Structure, true) + Kappa(document, type.Structure, false)) / 2);
                if (facing.What == SapBeyond.Own) continue;

                var bottom = Along(side, outward * -1, Under);
                var top = Along(side, outward * -1, Over);
                if (side.Party)
                {
                    foreach (var (edge, _, share) in bottom)
                        Count(edge switch { Edge.Ground => "P1", Edge.Exposed => "P7", Edge.Party => "P3", _ => "P2" }, length * share, facing.Dwellings);
                    foreach (var (edge, _, share) in top)
                        if (edge is Edge.Loft or Edge.Flat) Count("P4", length * share, facing.Dwellings);
                        else if (edge == Edge.Rafter) Count("P5", share * (roof is null ? length : SlopedLength(document, roof, from, to, outward * -50)), facing.Dwellings);
                        else if (edge == Edge.Party) Count("P3", length * share, facing.Dwellings);
                    continue;
                }

                // Round its windows and doors - none counted in curtain walling, whose U-value has them.
                var shelter = facing.Shelter;
                foreach (var (wide, high, window) in openings)
                {
                    Count("E2", wide, 1, shelter);
                    if (window) Count("E3", wide, 1, shelter);
                    Count("E4", 2 * high, 1, shelter);
                }

                foreach (var (edge, dwellings, share) in bottom)
                    Count(edge switch { Edge.Ground => "E5", Edge.Exposed => "E20", Edge.Party => "E7", _ => "E6" }, length * share, dwellings, shelter);
                foreach (var (edge, dwellings, share) in top)
                    switch (edge)
                    {
                        case Edge.Loft or Edge.Rafter when roof is not null && Gable(document, roof, from, to, outward * -50):
                            Count(edge == Edge.Loft ? "E12" : "E13", share * (edge == Edge.Loft ? length : SlopedLength(document, roof, from, to, outward * -50)), 1, shelter);
                            break;
                        case Edge.Loft:
                            Count("E10", length * share, 1, shelter);
                            break;
                        case Edge.Rafter:
                            Count("E11", length * share, 1, shelter);
                            break;
                        case Edge.Flat:
                            Count("E14", length * share, 1, shelter);
                            break;
                        case Edge.Party:
                            Count("E7", length * share, dwellings, shelter);
                            break;
                    }
            }

            // Its corners: two walls of the envelope meeting - outward, or turned in - and a party wall meeting the envelope, square on or, staggered, in one line.
            for (var i = 0; i < round.Length; i++)
            {
                var before = round[(i - 1 + round.Length) % round.Length];
                var after = round[i];
                if (before.Wall is null || after.Wall is null) continue;
                var a = before.To - before.From;
                var b = after.To - after.From;
                var cross = turn * (a.X * b.Y - a.Y * b.X) / (a.Length * b.Length);
                if (before.Envelope && after.Envelope)
                {
                    if (Math.Abs(cross) >= 0.1) Count(cross > 0 ? "E16" : "E17", height, 1, Math.Max(before.Facing!.Value.Shelter, after.Facing!.Value.Shelter));
                }
                else if (before.Envelope && after.Party || before.Party && after.Envelope)
                {
                    var (party, outer) = before.Party ? (before, after) : (after, before);
                    Count(Math.Abs(cross) < 0.1 ? "E25" : "E18", height, party.Facing!.Value.Dwellings, outer.Facing!.Value.Shelter);
                }
            }

            // Its floor's top and its ceiling's underside.
            var centre = boundary.Centroid;
            if (document.All<Floor>().FirstOrDefault(slab => slab.LevelId == room.Room.LevelId && slab.Contains(centre)) is { } underfoot
                && document.FindType<SlabType>(underfoot.TypeId) is { } floorType)
                capacity += room.Area * Kappa(document, floorType.Structure, fromStart: true);
            var floorLevel = (level?.Elevation ?? 0) + room.Room.BaseOffset;
            if (RoomHeadroom.Over(document, floorLevel, centre, RoomHeadroom.Covers(document, room.Room, polygon))?.By is { } overhead
                && document.FindType<SlabType>(overhead.TypeId) is { } overType)
                capacity += room.Area * Kappa(document, overType.Structure, fromStart: false);

            // Round its roof windows, and a rooflight's kerb.
            foreach (var line in room.Lines.Where(line => line.Through is RoofWindow))
            {
                var window = (RoofWindow)line.Through!;
                if (document.FindType<RoofWindowType>(window.TypeId) is not { } windowType) continue;
                var built = window.Built(windowType);
                if (line.Tilt is < 1) Count("R11", 2 * (built.Width + built.Height) / 1000);
                else
                {
                    Count("R1", built.Width / 1000);
                    Count("R2", built.Width / 1000);
                    Count("R3", 2 * built.Height / 1000);
                }
            }
        }

        // What the heat loss could not find out - a U-value not given, a floor missing - said once each.
        foreach (var note in heated.SelectMany(room => room.Notes.Where(note => !note.EndsWith(HeatLoss.AsItsWall, StringComparison.Ordinal)).Select(note => $"{room.Name}: {note}")).Distinct().Take(12))
            notes.Add(char.ToUpperInvariant(note[0]) + note[1..] + ".");

        var thermalMass = capacity > 0 ? capacity / floorArea : 250;
        if (capacity <= 0) notes.Add("The heat the walls and floors hold could not be worked out from their layers: a medium thermal mass, 250 kJ/m²K, is taken.");

        // A junction's own ψ and Table K1's are the whole junction's, shared by the homes it is between; Table R2's are each home's (its notes a and c).
        SapJunction Junction(string code, int dwellings, double shelter, double length)
        {
            var known = SapJunctions.All.TryGetValue(code, out var junction);
            var own = settings.Psi.TryGetValue(code, out var given);
            var each = !own && settings.Bridging != ThermalBridging.Defaults;
            return new SapJunction(code, known ? junction.What : code, length, own ? given : !known ? 0 : each ? junction.Reference : junction.Default) { Dwellings = each ? 1 : dwellings, Shelter = shelter };
        }

        var junctions = settings.Bridging == ThermalBridging.YValue
            ? new List<SapJunction>()
            : lengths.OrderBy(entry => entry.Key.Code).ThenByDescending(entry => entry.Key.Shelter).ThenBy(entry => entry.Key.Dwellings)
                .Select(entry => Junction(entry.Key.Code, entry.Key.Dwellings, entry.Key.Shelter, entry.Value))
                .GroupBy(junction => (junction.Code, junction.Dwellings, junction.Shelter)).Select(group => group.First() with { Length = group.Sum(junction => junction.Length) }).ToList();
        notes.Add(settings.Bridging switch
        {
            ThermalBridging.ReferenceDetails => "Each junction is taken at the notional home's ψ (Table R2): the details are to be designed and calculated to achieve them, or their own ψ given.",
            ThermalBridging.Defaults => "Each junction is taken at SAP's default ψ (Table K1), as for details not calculated.",
            _ => $"The thermal bridges are taken as a y-value of {settings.YValue:0.00} W/m²K over the area facing outside."
        });

        // Its services: the fittings in its rooms, and what serves them - or all there are, where it is the building's one home.
        var fittings = building.Pieces.Where(entry => name.Length == 0 || Mine(entry.Room)).ToList();
        var (ventilation, fanPower, recovery, fans, central) = VentilationOf(building, fittings, notes);
        var chimneys = document.All<Chimney>().Count(chimney => name.Length == 0 || Mine(Beside(building, chimney)));
        if (chimneys > 0) notes.Add($"{chimneys} chimney{(chimneys == 1 ? " is" : "s are")} taken as open, 80 m³/h each - Approved Document L 2026 asks for no chimney or flue without an appliance.");

        var (heating, source, network) = HeatingOf(building, name, heated, fittings, notes);
        var showers = new List<SapShower>();
        var baths = 0;
        double lumens = 0, watts = 0;
        var warm = heated.Select(room => room.Room).ToHashSet();
        foreach (var (_, type, room) in fittings)
        {
            if (room is null || !warm.Contains(room)) continue;
            if (type.Form == ComponentForm.Shower) showers.Add(new SapShower(type.FlowRate > 0 ? type.FlowRate : DefaultShowerFlow(fittings, source), type.Load > 0 ? type.Load / 1000 : 0));
            else if (type.Form == ComponentForm.Bath) baths++;
            else if (type.Kind == BuiltInCategory.LightingFixtures)
            {
                lumens += Lighting.LumensOf(type);
                watts += Circuits.LoadOf(type);
            }
        }

        if (lumens <= 0) notes.Add("No fixed lights are drawn: SAP's allowance for a home without them is taken (L5b), at 21.3 lm/W.");
        (var hotWater, network) = HotWaterOf(building, fittings, heating, network, notes);

        var cooling = heating.Source != SapHeatSource.HeatNetwork && source is { } cooler && document.FindType<ComponentType>(cooler.TypeId) is { CoolingOutput: > 0 };
        if (cooling) notes.Add("The heat pump cools as well: the whole home is taken as cooled, at SAP's SEER for an unknown class, 4.3 (Table 10c).");

        // A flat: another part of the building over it or under it. A home named in its rooms is told by that; one on its own by what is set.
        var (block, divided) = building.Named ? building.Stack(home) : (0, false);
        var flat = settings.Flat || divided;
        var between = AgainstNeighbours(sides.Values.SelectMany(each => each).ToList());
        if (between > settings.ShelteredSides) notes.Add($"{(between == 1 ? "One of its sides is" : $"{between} of its sides are")} against the rest of the building all the way across: {(between == 1 ? "it is" : "they are")} taken as sheltered (2.6), more than the {settings.ShelteredSides} set.");

        var rated = new SapDwelling
        {
            FloorArea = floorArea, Volume = volume, Storeys = Math.Max(1, storeys.Count), Flat = flat, BlockStoreys = flat ? block : 0, LivingArea = living.Area, GroundFloorArea = groundFloor,
            Elements = elements, Junctions = junctions, YValue = settings.YValue, ThermalMass = thermalMass,
            ShelteredSides = Math.Max(settings.ShelteredSides, between), Overshading = settings.Overshading, AirPermeability = project.AirPermeability,
            Ventilation = ventilation, SpecificFanPower = fanPower, HeatRecovery = recovery, CentralExtract = central, OpenChimneys = chimneys, IntermittentFans = fans,
            Heating = heating, HotWater = hotWater, Network = network, Showers = showers, Baths = baths, WaterTarget = true,
            WasteWaterRecovery = settings.WasteWaterRecovery, WasteWaterUtilisation = settings.WasteWaterUtilisation,
            LightingLumens = lumens, LightingWatts = watts,
            CooledFraction = cooling ? 1 : 0, Seer = cooling ? 4.3 : 0
        };

        // A heat pump with no cylinder drawn: one sized to the hot water used, its loss as for one not specified.
        if (heating.Source == SapHeatSource.HeatPump && hotWater is { Heater: SapWaterHeater.MainSystem, CylinderVolume: <= 0 })
        {
            var sized = Math.Round(SapCalculation.HotWaterDemand(rated).OrderBy(litres => litres).ElementAt(8));
            rated = rated with { HotWater = hotWater with { CylinderVolume = sized, HeatPumpInUse = 0.60 } };
            notes.Add($"No hot water cylinder is drawn for the heat pump: one of {sized:0} litres, the hot water used on a busy day, is taken, with SAP's in-use factor for a cylinder not specified (Table N8).");
        }

        return new SapModel(rated, notes) { Name = name, Block = building.Named && flat };
    }

    /// <summary>
    /// How many of a home's four sides are against its neighbours the whole way across - a party wall, or a common stair or corridor - and so sheltered (2.6): its
    /// walls facing outside, and those not, by the way they face.
    /// </summary>
    private static int AgainstNeighbours(IReadOnlyList<Side> sides)
    {
        var walls = sides.Where(side => side.Facing is { What: not SapBeyond.Own } && side.From.DistanceTo(side.To) > 1).ToList();
        if (walls.Count == 0) return 0;
        double Way(Side side) => Math.Atan2(side.To.Y - side.From.Y, side.To.X - side.From.X) * 180 / Math.PI;
        var straight = Way(walls.MaxBy(side => side.From.DistanceTo(side.To)));
        return walls.GroupBy(side => ((int)Math.Round((Way(side) - straight) / 90) % 4 + 4) % 4).Count(facing =>
        {
            var open = facing.Where(side => side.Facing!.Value.What == SapBeyond.Open).Sum(side => side.From.DistanceTo(side.To));
            return open < 0.05 * facing.Sum(side => side.From.DistanceTo(side.To));
        });
    }

    /// <summary>The room a chimney's hearth is in: round it, or beside it where it is built into a wall.</summary>
    private static Room? Beside(SapBuilding building, Chimney chimney)
    {
        var turn = chimney.Angle * Math.PI / 180;
        var (along, across) = (new Vector2D(Math.Cos(turn), Math.Sin(turn)), new Vector2D(-Math.Sin(turn), Math.Cos(turn)));
        var (wide, deep) = (chimney.Width / 2 + 150, chimney.Depth / 2 + 150);
        return new[] { along * 0, across * deep, across * -deep, along * wide, along * -wide }
            .Select(off => building.RoomAt(chimney.LevelId, chimney.Location + off, None)).FirstOrDefault(room => room is not null);
    }

    /// <summary>
    /// The floor under the home's own partitions, m² - what its rooms leave out of the floor measured to the
    /// inside of its outside walls (SAP's total floor area, Approved Document O's floor area): each wall
    /// with one of its rooms on both sides, by its thickness, along as much of it as has. On one storey, or all.
    /// </summary>
    public static double Partitions(BimDocument document, IReadOnlyCollection<RoomHeatLoss> rooms, Guid? level = null)
    {
        var outlines = rooms.Where(room => level is null || room.Room.LevelId == level)
            .GroupBy(room => room.Room.LevelId)
            .ToDictionary(storey => storey.Key, storey => storey.Select(room => room.Room.GetBoundary(document).Polygon).ToList());
        var boxes = outlines.ToDictionary(storey => storey.Key, storey => storey.Value.SelectMany(polygon => polygon).Aggregate(BoundingBox2D.Empty, (box, point) => box.Include(point)));
        double area = 0;
        foreach (var wall in document.Walls.Where(wall => outlines.ContainsKey(wall.LevelId) && wall.Length >= 1))
        {
            if (document.FindType<CurtainWallType>(wall.TypeId) is not null || document.GetWallType(wall) is not { } type) continue;
            if (type.Function == WallFunction.Exterior || type.Separating) continue;
            var (reached, box) = (ModelCache.Bounds(wall).Expand(type.Width + 200), boxes[wall.LevelId]);
            if (reached.MaxX < box.MinX || reached.MinX > box.MaxX || reached.MaxY < box.MinY || reached.MinY > box.MaxY) continue;
            bool In(Point2D point) => outlines[wall.LevelId].Any(polygon => Polygon2D.Contains(polygon, point));

            // Along it a step at a time: the share of it with a room either side.
            var steps = Math.Max(4, (int)(wall.Length / 100));
            var between = 0;
            for (var i = 0; i < steps; i++)
            {
                var along = wall.Length * (i + 0.5) / steps;
                var at = wall.LocationCurve.PointAt(along);
                var ahead = wall.LocationCurve.PointAt(Math.Min(wall.Length, along + 1)) - wall.LocationCurve.PointAt(Math.Max(0, along - 1));
                if (ahead.Length < 1e-9) continue;
                var across = new Vector2D(ahead.Y, -ahead.X) * (1 / ahead.Length) * (type.Width / 2 + 100);
                if (In(at + across) && In(at - across)) between++;
            }

            area += wall.Length * between / steps * type.Width / 1e6;
        }

        return area;
    }

    /// <summary>The windows and doors in a wall along a side of a room, as the heat loss counts them: each one's width and height, m, and whether it is a window.</summary>
    private static List<(double Width, double Height, bool Window)> OpeningsIn(BimDocument document, Wall wall, WallType? type, Point2D from, Point2D to, bool envelope)
    {
        var found = new List<(double, double, bool)>();
        if (type is null || document.FindType<CurtainWallType>(wall.TypeId) is not null) return found;
        var length = from.DistanceTo(to);
        var along = (to - from) * (1 / length);
        var outward = new Vector2D(along.Y, -along.X);
        foreach (var opening in WallOpenings.Of(document, wall))
        {
            if (document.FindType<OpeningType>(opening.TypeId) is not { } openingType || openingType.HeatTransferCoefficient <= 0 && !envelope) continue;
            var (spanFrom, spanTo) = opening.GetSpan(openingType);
            var at = wall.PointAt(type.Structure, (spanFrom + spanTo) / 2, 0);
            var offset = (at - from).Dot(along);
            if (offset < -50 || offset > length + 50 || Math.Abs((at - from).Dot(outward)) > type.Width / 2 + 100) continue;
            found.Add((opening.WidthOf(openingType) / 1000, opening.HeightOf(openingType) / 1000, opening is Window));
        }

        return found;
    }

    /// <summary>Whether the roof over a wall rises along it - a gable - rather than keeping level along it, an eaves.</summary>
    private static bool Gable(BimDocument document, Roof roof, Point2D from, Point2D to, Vector2D inward)
    {
        var surface = roof.Surface(document);
        var heights = Enumerable.Range(0, 5).Select(i => surface.HeightAt(from + (to - from) * (i / 4.0) + inward)).ToList();
        return heights.Max() - heights.Min() > 100;
    }

    /// <summary>A wall's length along the roof over it, m: up a gable's rake as well as along it.</summary>
    private static double SlopedLength(BimDocument document, Roof roof, Point2D from, Point2D to, Vector2D inward)
    {
        var surface = roof.Surface(document);
        double total = 0;
        for (var i = 0; i < 8; i++)
        {
            var a = from + (to - from) * (i / 8.0) + inward;
            var b = from + (to - from) * ((i + 1) / 8.0) + inward;
            var rise = surface.HeightAt(b) - surface.HeightAt(a);
            total += Math.Sqrt(a.DistanceTo(b) * a.DistanceTo(b) + rise * rise);
        }

        return total / 1000;
    }

    /// <summary>
    /// The heat a face of an element holds, kJ/m²K (box 35's κ): its layers' thickness, density and
    /// specific heat from that face in, as far as half its thickness, an insulating layer or 100 mm,
    /// whichever comes first (BS EN ISO 13786's simple method, as SAP's Table 1e takes it).
    /// </summary>
    public static double Kappa(BimDocument document, CompoundStructure structure, bool fromStart)
    {
        var layers = fromStart ? structure.Layers.ToList() : structure.Layers.Reverse().ToList();
        var limit = Math.Min(structure.Layers.Sum(layer => layer.Thickness) / 2, 100);
        double depth = 0, kappa = 0;
        foreach (var layer in layers.Where(layer => layer.Thickness > 0))
        {
            if (document.FindMaterial(layer.MaterialId) is not { } material) break;
            if (material.Density >= 5 && material.ThermalConductivity is > 0 and <= 0.08) break;
            var taken = Math.Min(layer.Thickness, limit - depth);
            if (taken <= 0) break;
            kappa += taken / 1000 * material.Density * SpecificHeat(material) / 1000;
            depth += taken;
        }

        return kappa;
    }

    /// <summary>A material's specific heat, J/kgK, by what it is: masonry, concrete and plaster 840, timber 1600, insulation 1450, glass 750, steel 450.</summary>
    internal static double SpecificHeat(Material material)
    {
        bool Is(params string[] words) => words.Any(word => material.Name.Contains(word, StringComparison.OrdinalIgnoreCase));
        if (material.Density < 5) return 1000;
        if (Is("plywood")) return 1700;
        if (Is("timber", "wood", "osb", "chipboard", "softwood", "hardwood", "oak", "pine", "joist", "stud")) return 1600;
        if (Is("wool", "eps", "xps", "polystyrene", "foam", "pir", "pur", "phenolic", "insulation", "polyiso")) return 1450;
        if (Is("glass")) return 750;
        if (Is("steel", "alumin", "metal", "iron", "copper", "zinc")) return 450;
        return 840;
    }

    /// <summary>A party wall's U-value as SAP has it (Table 3.10): none for a solid or fully filled one, 0.2 for an unfilled cavity sealed at its edges.</summary>
    private static double PartyU(BimDocument document, WallType type) =>
        type.Structure.Layers.Any(layer => layer.Function == LayerFunction.ThermalAir && document.FindMaterial(layer.MaterialId) is { Density: < 5 }) ? 0.2 : 0;

    /// <summary>A glazed opening's solar transmittance, frame factor and light transmittance (Tables 6b and 6c), whether triple glazed, and whether curtain walling.</summary>
    internal static (double G, double Frame, double Light, bool Triple, bool Curtain) GlazingOf(BimDocument document, Element? through)
    {
        static double FrameFactor(string material) =>
            new[] { "alumin", "steel", "metal", "bronze" }.Any(word => material.Contains(word, StringComparison.OrdinalIgnoreCase)) ? 0.8 : 0.7;
        switch (through)
        {
            case Window window when document.FindType<WindowType>(window.TypeId) is { } type:
                var glazing = type.GlazingType;
                var triple = glazing.Contains("triple", StringComparison.OrdinalIgnoreCase);
                var single = glazing.Contains("single", StringComparison.OrdinalIgnoreCase);
                var g = type.SolarHeatGainCoefficient > 0 ? type.SolarHeatGainCoefficient : triple ? 0.57 : single ? 0.85 : 0.63;
                return (g, FrameFactor(type.FrameMaterial), triple ? 0.70 : single ? 0.90 : 0.80, triple, false);
            case RoofWindow roofWindow when document.FindType<RoofWindowType>(roofWindow.TypeId) is { } type:
                return (type.SolarHeatGainCoefficient, 0.7, 0.80, false, false);
            case Roof roof when GlazedRoofs.TypeOf(document, roof) is { } glazedRoof:
                return (glazedRoof.SolarHeatGainCoefficient, GlazedRoofs.GlassShare(document, roof), 0.80, false, false);
            case Door door when document.FindType<DoorType>(door.TypeId) is { } type:
                return (0.63, FrameFactor(type.FrameMaterial), 0.80, false, false);
            case Wall:
                return (0.63, 0.8, 0.80, false, true);
            default:
                return (0.63, 0.7, 0.80, false, false);
        }
    }

    /// <summary>How many homes have fittings on the systems of these kinds a source feeds.</summary>
    private static int Serves(SapBuilding building, Component source, params SystemKind[] kinds) =>
        building.Document.All<MepSystem>().Where(system => kinds.Contains(system.Kind) && system.SourceId == source.Id)
            .SelectMany(system => MepSystems.MembersOf(building.Document, system)).Select(member => building.Pieces.FirstOrDefault(entry => entry.Piece == member).Room).OfType<Room>()
            .Select(building.HomeOf).Where(home => home >= 0).Distinct().Count();

    /// <summary>How the home is ventilated, its fans' specific fan power and a heat recovery unit's efficiency, and the intermittent fans and hoods extracting outside.</summary>
    private static (SapVentilation Kind, double FanPower, double Recovery, int Fans, bool Central) VentilationOf(
        SapBuilding building, IReadOnlyList<(Component Piece, ComponentType Type, Room? Room)> fittings, List<string> notes)
    {
        var document = building.Document;
        var pieces = fittings.Select(entry => entry.Piece).ToHashSet();
        var types = fittings.Select(entry => entry.Type).ToList();
        var intermittent = types.Count(type => type.Form == ComponentForm.ExtractFan && type.ContinuousRate <= 0 || type.Form == ComponentForm.CookerHood && type.ExtractRate > 0);

        // The unit its valves are on, wherever that stands.
        ComponentType? On(IReadOnlyList<Component> units, SystemKind kind)
        {
            if (units.FirstOrDefault(unit => MepSystems.FedBy(document, unit, kind).Any(system => MepSystems.MembersOf(document, system).Any(pieces.Contains))) is not { } on) return null;
            var type = document.FindType<ComponentType>(on.TypeId);
            if (Serves(building, on, kind) is > 1 and var homes) notes.Add($"{type?.Name} ventilates {homes} homes: its fan power and any heat recovery are taken as given, for each of them alike.");
            return type;
        }

        if (On(Ventilation.Units(document), SystemKind.SupplyAir) is { } recovering)
        {
            if (recovering.SpecificFanPower <= 0) notes.Add("The heat recovery unit's specific fan power is not given: SAP's default, 2.0 W/(l/s), is taken (Table 4g).");
            return (SapVentilation.HeatRecovery, recovering.SpecificFanPower, recovering.HeatRecovery, intermittent, false);
        }

        var central = On(Ventilation.ExtractUnits(document), SystemKind.ExtractAir);
        var continuous = types.Where(type => type is { Form: ComponentForm.ExtractFan, ContinuousRate: > 0 }).ToList();
        if (central is null && continuous.Count == 0) return (SapVentilation.Natural, 0, 0, intermittent, false);
        var decentralised = continuous.Where(type => type.SpecificFanPower > 0).Select(type => type.SpecificFanPower).DefaultIfEmpty(0).Average();
        var power = central?.SpecificFanPower > 0 ? central.SpecificFanPower : decentralised;
        if (power <= 0) notes.Add("The extract fans' specific fan power is not given: SAP's default, 0.8 W/(l/s), is taken (Table 4g).");
        return (SapVentilation.Extract, power, 0, intermittent, central is not null);
    }

    /// <summary>
    /// What heats the home - its heat pump or boiler, or electric heaters where none is drawn - with its efficiencies, emitters and controls; or, where what
    /// feeds its heating zone heats other homes too, the heat network it is on (round 258), its controls Table 4e's group 3 by how the heat is charged.
    /// </summary>
    private static (SapHeating Heating, Component? Source, SapHeatNetwork? Network) HeatingOf(
        SapBuilding building, string name, List<RoomHeatLoss> heated, IReadOnlyList<(Component Piece, ComponentType Type, Room? Room)> fittings, List<string> notes)
    {
        // The zones its radiators are on and what feeds them - an outside unit stands in no room of its own - or a heat pump or a boiler in it. A heat
        // interface unit on a zone heats the home only through emitters of its own on it: alone, it gives the hot water.
        var document = building.Document;
        var pieces = fittings.Where(entry => entry.Type.Form != ComponentForm.HeatInterfaceUnit).Select(entry => entry.Piece).ToHashSet();
        var zoned = document.All<MepSystem>().Where(system => system.Kind == SystemKind.Heating).ToList();
        var on = zoned.Where(system => name.Length == 0 || MepSystems.MembersOf(document, system).Any(pieces.Contains)).ToList();
        var sources = on.Select(zone => MepSystems.SourceOf(document, zone)).OfType<Component>()
            .Concat(fittings.Where(entry => entry.Type.Form is ComponentForm.HeatPump or ComponentForm.Boiler).Select(entry => entry.Piece))
            .Distinct().ToList();
        var source = sources.FirstOrDefault(each => document.FindType<ComponentType>(each.TypeId)?.Form == ComponentForm.HeatPump)
                     ?? sources.FirstOrDefault(each => document.FindType<ComponentType>(each.TypeId)?.Form == ComponentForm.Boiler);
        var type = source is null ? null : document.FindType<ComponentType>(source.TypeId);
        if (type is null)
        {
            var loose = name.Length == 0 ? null : building.Pieces.FirstOrDefault(entry => entry.Type.Form is ComponentForm.HeatPump or ComponentForm.Boiler
                && (entry.Room is null || building.HomeOf(entry.Room) < 0) && zoned.All(system => system.SourceId != entry.Piece.Id)).Type?.Name;
            if (loose is not null) notes.Add($"{loose} stands outside the homes and feeds no heating zone, so which home it heats is not known: put {name}'s radiators on a zone it feeds if it is this one.");
            notes.Add($"No heat pump or boiler is drawn{(name.Length == 0 ? string.Empty : $" for {name}")}: direct-acting electric heaters with their own thermostats are taken, as SAP does for a new home with no heating given (9.1).");
            return (new SapHeating(SapHeatSource.DirectElectric, "Direct-acting electric heaters") { ControlType = 3, Controls = "Appliance thermostats" }, null, null);
        }

        var homes = Serves(building, source!, SystemKind.Heating);

        // Its emitters and controls: thermostats in its rooms, its zones, radiators with TRVs or floors heated.
        var warm = heated.Select(room => room.Room).ToHashSet();
        var thermostats = fittings.Count(entry => entry.Type.Form == ComponentForm.Thermostat && entry.Room is { } room && warm.Contains(room));
        var zones = on.Count;
        var radiators = fittings.Any(entry => entry.Type.Form is ComponentForm.Radiator or ComponentForm.TowelRail);
        var floorHeated = heated.Where(room => fittings.Any(entry => entry.Type.Form == ComponentForm.UnderfloorHeating && entry.Room == room.Room)).Sum(room => room.Area);
        var heatPump = type.Form == ComponentForm.HeatPump;
        var (control, controls) = thermostats >= 2 && zones >= 2 ? (3, "Time and temperature zone control")
            : thermostats >= 1 && radiators ? (2, "Programmer, room thermostat and TRVs")
            : thermostats >= 2 ? (2, "Programmer and at least two room thermostats")
            : thermostats == 1 ? (1, "Programmer and room thermostat")
            : (1, "Programmer, no room thermostat");
        if (thermostats == 0) notes.Add("No room thermostat is drawn in the heated rooms: the heating is taken as timed only, its rooms warmer for it (Table 4e).");
        var responsiveness = floorHeated > heated.Sum(room => room.Area) / 2 ? 0.75 : 1.0;

        // A heat network: Table 4e's group 3, its controls with how the heat is charged, and Table 4c(3)'s factor on the heat for them.
        if (homes > 1)
        {
            var byUse = document.ProjectInformation.Energy.NetworkChargedByUse;
            var (kind, adjustment, factor, said) = thermostats >= 2 && (zones >= 2 || !radiators) ? (byUse ? 3 : 2, 0.0, byUse ? 1.0 : 1.05, "programmer and at least two room thermostats")
                : thermostats >= 1 && radiators ? (byUse ? 3 : 2, 0.0, byUse ? 1.0 : 1.05, "room thermostat and TRVs")
                : thermostats == 1 ? (byUse ? 2 : 1, 0.0, 1.05, "programmer and room thermostat")
                : (1, 0.3, 1.10, "programmer, no room thermostat");
            if (thermostats == 0 && byUse)
            {
                notes.Add("Heat charged by use wants a room thermostat to go with it: with none, Table 4e's flat rate charging with a programmer and no room thermostat is taken.");
                byUse = false;
            }

            var network = NetworkFrom(building, type, homes, notes) with { SpaceFactor = factor };
            return (new SapHeating(SapHeatSource.HeatNetwork, $"Heat network from {type.Name}")
            {
                ControlType = kind, TemperatureAdjustment = adjustment, Controls = $"{(byUse ? "Charging linked to use" : "Flat rate charging")}, {said}",
                Responsiveness = responsiveness, RoomThermostat = thermostats > 0
            }, source, network);
        }

        var heating = new SapHeating(heatPump ? SapHeatSource.HeatPump : SapHeatSource.GasBoiler, type.Name)
        {
            Output = type.HeatOutput, Combi = !heatPump && type.HotWater == BoilerHotWater.Combi, ControlType = control, Controls = controls,
            Responsiveness = responsiveness, RoomThermostat = thermostats > 0, TemperatureAdjustment = thermostats > 0 ? 0 : heatPump ? 0.3 : 0.6,
            SpaceEfficiency = type.SpaceEfficiency > 0 ? type.SpaceEfficiency : heatPump ? 170 : 84,
            WaterEfficiency = type.WaterEfficiency > 0 ? type.WaterEfficiency : heatPump ? 170 : type.HotWater == BoilerHotWater.Combi ? 75 : 74
        };
        if (type.SpaceEfficiency <= 0 || type.WaterEfficiency <= 0)
            notes.Add(heatPump
                ? $"{type.Name}'s seasonal efficiencies are not given: SAP's default for an air source heat pump, 170%, is taken (Table 4a) - its PCDB figures are wanted."
                : $"{type.Name}'s seasonal efficiencies are not given: SAP's defaults for a condensing gas boiler, 84% heating and {heating.WaterEfficiency:0}% hot water, are taken (Table 4b).");
        if (!heatPump) notes.Add($"{type.Name} is taken to burn mains gas.");
        return (heating, source, null);
    }

    /// <summary>
    /// The heat network a plant feeds, as SAP takes one not in the PCDB (Appendix C): the plant's own efficiency or Table 4a's for it on a network - boilers
    /// 80%, a heat pump 300% - and the distribution loss factor as the project's settings take it (C3.1, Table 12c). Boilers are taken to burn mains gas.
    /// </summary>
    private static SapHeatNetwork NetworkFrom(SapBuilding building, ComponentType? plant, int homes, List<string> notes)
    {
        var settings = building.Document.ProjectInformation.Energy;
        var kind = plant?.Form == ComponentForm.HeatPump ? SapNetworkPlant.HeatPump : SapNetworkPlant.GasBoilers;
        var given = plant is null ? 0 : plant.Form == ComponentForm.HotWaterCylinder ? plant.WaterEfficiency : plant.SpaceEfficiency;
        var efficiency = given > 0 ? given : SapNetworkSource.Default(kind);
        var source = new SapNetworkSource(kind, 1, efficiency);
        if (plant is null)
            notes.Add($"What heats the heat network is not drawn, or not on a heating zone to it: {source.Said} at Table 4a's {efficiency:0}% are taken - draw its plant, its pipes to the homes on a zone it feeds.");
        else if (given <= 0)
            notes.Add($"{plant.Name}'s efficiency is not given: Table 4a's {efficiency:0}% for {source.Said} on a heat network is taken - its own is wanted.");
        if (plant is { Form: ComponentForm.Boiler } && plant.Fuel != ApplianceFuel.Gas)
            notes.Add($"{plant.Name} burns {plant.Fuel.ToString().ToLowerInvariant()}: Table 12's heat network rows for other fuels are not taken here - mains gas is.");

        var (factor, why) = settings.NetworkLosses switch
        {
            NetworkLosses.CodeOfPractice => (1.5, "designed and commissioned to CIBSE and the ADE's Heat Networks Code of Practice, as is to be shown by its designer and its commissioning engineer (C3.1, Table 12c)"),
            NetworkLosses.TwoHomes when homes <= 2 => (1.0, "one system shared by two homes, its pipes not outside their heated space (Table 12c)"),
            NetworkLosses.Design => (Math.Max(1, settings.NetworkLossFactor), "the design's own, its developer's notice of it to be given to the assessor; a shortfall as built may fail the regulations (C3.1)"),
            _ => (2.0, "SAP's for one not designed and commissioned to CIBSE and the ADE's Heat Networks Code of Practice, or not shown to be (C3.1, Table 12c)")
        };
        if (settings.NetworkLosses == NetworkLosses.TwoHomes && homes > 2)
            notes.Add($"The heat network is set as one system shared by two homes, but it serves {homes}: 2.0 is taken as its distribution loss factor.");

        var district = settings.NetworkKind != HeatNetworkKind.Communal;
        notes.Add($"{plant?.Name ?? "The heat network"} {(homes > 1 ? $"serves {homes} homes" : "serves the home")}: a {(district ? "district" : "communal")} heat network, worked on SAP's worksheet for one (9b to 13b) - " +
                  $"{source.Said} at {efficiency:0}%; its distribution loss factor {factor:0.00}, {why}; its heat at Table 12's 4.44 p/kWh, " +
                  $"{(settings.NetworkChargedByUse ? "each home charged for what it uses, on its own heat meter" : "charged at a flat rate")}.");
        return new SapHeatNetwork(plant?.Name ?? "Heat network")
        {
            Sources = new[] { source }, LossFactor = factor, ChargedByUse = settings.NetworkChargedByUse, Homes = homes,
            District = district, Sleeved = settings.NetworkKind == HeatNetworkKind.DistrictSleeved,
            WaterFactor = settings.NetworkChargedByUse ? 1.0 : 1.05
        };
    }

    /// <summary>A shower's flow where its own is not given (Table J4): 11 l/min from a combi, an unvented cylinder or a heat interface unit, 9 otherwise.</summary>
    private static double DefaultShowerFlow(IReadOnlyList<(Component Piece, ComponentType Type, Room? Room)> fittings, Component? source) =>
        source is not null || fittings.Any(entry => entry.Type.Form is ComponentForm.HotWaterCylinder or ComponentForm.HeatInterfaceUnit) ? 11 : 9;

    /// <summary>
    /// What heats the hot water, and its cylinder: its volume and its maker's declared loss. From a heat network (round 258): through a heat interface unit in
    /// the home - its tested standing loss, or the PCDB's default for one - or a cylinder in it, or straight from a store of the building's; and a network giving
    /// only the hot water where the home's heating is its own (C6).
    /// </summary>
    private static (SapHotWater HotWater, SapHeatNetwork? Network) HotWaterOf(SapBuilding building, IReadOnlyList<(Component Piece, ComponentType Type, Room? Room)> fittings,
        SapHeating heating, SapHeatNetwork? network, List<string> notes)
    {
        // Its own cylinder or heat interface unit, or the one elsewhere its taps are on.
        var document = building.Document;
        var pieces = fittings.Select(entry => entry.Piece).ToHashSet();
        var cylinder = fittings.FirstOrDefault(entry => entry.Type.Form == ComponentForm.HotWaterCylinder).Type;
        var feeding = document.All<MepSystem>().Where(system => system.Kind == SystemKind.HotWater && MepSystems.MembersOf(document, system).Any(pieces.Contains))
            .Select(system => MepSystems.SourceOf(document, system)).OfType<Component>().ToList();
        Component? Fed(ComponentForm form) => feeding.FirstOrDefault(each => document.FindType<ComponentType>(each.TypeId)?.Form == form);
        var unit = fittings.FirstOrDefault(entry => entry.Type.Form == ComponentForm.HeatInterfaceUnit).Piece ?? Fed(ComponentForm.HeatInterfaceUnit);
        Component? store = null;
        var communal = 0;
        if (cylinder is null && unit is null && Fed(ComponentForm.HotWaterCylinder) is { } shared)
        {
            cylinder = document.FindType<ComponentType>(shared.TypeId);
            if (Serves(building, shared, SystemKind.HotWater) is > 1 and var homes) (store, communal) = (shared, homes);
        }

        // Its volume - given, or in its name - and its maker's declared loss.
        (double Volume, double? Declared) Stored(ComponentType tank)
        {
            var litres = tank.Capacity > 0 ? tank.Capacity
                : Regex.Match(tank.Name, @"(\d+(?:\.\d+)?)\s*(l|litre|litres)\b", RegexOptions.IgnoreCase) is { Success: true } said ? double.Parse(said.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
                : Regex.Match(tank.Name, @"(\d+(?:\.\d+)?)\s*gal", RegexOptions.IgnoreCase) is { Success: true } gallons ? double.Parse(gallons.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * Units.LitresPerGallon
                : 0;
            if (litres <= 0)
            {
                litres = 150;
                notes.Add($"{tank.Name}'s volume is not given: 150 litres is taken.");
            }

            if (tank.StandingLoss <= 0) notes.Add($"{tank.Name}'s declared heat loss is not given: its loss is worked out for 50 mm of factory insulation (Table 2).");
            return (litres, tank.StandingLoss > 0 ? tank.StandingLoss : null);
        }

        // From a heat network: through a heat interface unit, from a store of the building's, or - with the heating the network's - to a cylinder in the home or straight to its taps.
        if (unit is not null || store is not null || network is not null)
        {
            // What heats it: the plant on the heating zone the unit or the store's coil is on.
            var plant = network is null && MepSystems.MemberOf(document, unit ?? store!, SystemKind.Heating) is { } zone ? MepSystems.SourceOf(document, zone) : null;
            var plantType = plant is null ? null : document.FindType<ComponentType>(plant.TypeId);
            if (plantType?.Form is not (ComponentForm.Boiler or ComponentForm.HeatPump)) (plant, plantType) = (null, null);
            var on = network ?? NetworkFrom(building, plantType, Math.Max(Math.Max(plant is null ? 0 : Serves(building, plant, SystemKind.Heating), communal), 1), notes);
            if (unit is not null && document.FindType<ComponentType>(unit.TypeId) is { } interfaceUnit)
            {
                on = on with { InterfaceLoss = interfaceUnit.StandingLoss > 0 ? interfaceUnit.StandingLoss : SapHeatNetwork.DefaultInterfaceLoss };
                if (interfaceUnit.StandingLoss <= 0)
                    notes.Add($"{interfaceUnit.Name}'s standing loss is not given: the PCDB's default for a heat interface unit, {SapHeatNetwork.DefaultInterfaceLoss:0.00} kWh/day, is taken (4.3) - its own as tested is wanted.");
            }

            if (cylinder is not null && store is null)
            {
                var (litres, given) = Stored(cylinder);
                notes.Add($"{cylinder.Name} is taken as heated by the heat network{(unit is null ? string.Empty : ", its loss counted with the heat interface unit's")}.");
                return (new SapHotWater(SapWaterHeater.HeatNetwork, litres) { DeclaredLoss = given }, on);
            }

            if (unit is null)
                notes.Add((store is not null ? $"{cylinder!.Name} serves {communal} homes: their hot water is a heat network's, stored for the building, none in the home. "
                                             : "No cylinder or heat interface unit is drawn in the home: its hot water is taken as the heat network's. ")
                          + $"With neither known, SAP's loss for a 110-litre cylinder is taken, {SapHeatNetwork.UnknownStoreLoss:0.000} kWh/day (4.3c).");
            return (new SapHotWater(SapWaterHeater.HeatNetwork, 0), on);
        }

        var (volume, declared) = cylinder is null ? (0, null) : Stored(cylinder);

        switch (heating.Source)
        {
            case SapHeatSource.HeatPump:
                return (new SapHotWater(SapWaterHeater.MainSystem, volume) { DeclaredLoss = declared }, network);
            case SapHeatSource.GasBoiler when heating.Combi && cylinder is null:
                return (new SapHotWater(SapWaterHeater.MainSystem, 0), network);
            case SapHeatSource.GasBoiler:
                if (cylinder is null)
                {
                    notes.Add("The system boiler has no hot water cylinder drawn: one of 150 litres is taken.");
                    volume = 150;
                }

                return (new SapHotWater(SapWaterHeater.MainSystem, volume) { DeclaredLoss = declared }, network);
            default:
                if (cylinder is null) notes.Add("No cylinder or water heater is drawn: the hot water is taken as heated by electricity where it is drawn.");
                return (cylinder is null ? new SapHotWater(SapWaterHeater.PointOfUse, 0) : new SapHotWater(SapWaterHeater.Immersion, volume) { DeclaredLoss = declared }, network);
        }
    }

    /// <summary>
    /// Where a roof's solar array lies: the way the face turned most to the south faces (degrees clockwise
    /// from true north) and its pitch - or on a flat roof on frames facing south at 30° - and that face's area, m².
    /// </summary>
    public static (double Orientation, double Tilt, double Area) ArrayOn(BimDocument document, Roof roof, double north)
    {
        var surface = roof.Surface(document);
        var best = (Orientation: 180.0, Tilt: 30.0, Area: Polygon2D.Area(roof.Boundary) / 1e6, Sun: double.MinValue);
        if (surface.IsFlat || surface.Facets.Count == 0) return (best.Orientation, best.Tilt, best.Area);
        foreach (var facet in surface.Facets)
        {
            var plane = facet.Plane;
            if (plane.Rise < 0.01) continue;
            var orientation = ((Math.Atan2(-plane.A, -plane.B) * 180 / Math.PI - north) % 360 + 360) % 360;
            var sun = SapClimate.Annual(orientation, plane.SlopeDegrees);
            if (sun > best.Sun) best = (orientation, plane.SlopeDegrees, facet.SlopingArea / 1e6, sun);
        }

        return (best.Orientation, best.Tilt, best.Area);
    }
}
