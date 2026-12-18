using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Serialization;
using BimWindow = BIMDesigner.Core.Architecture.Window;

namespace BIMDesigner.Tests;

/// <summary>Approved Document O's dynamic method on homes as drawn: what each room is taken as, when its windows open, what shades them, and how it is judged.</summary>
[Collection("Wpf")]
public class DynamicOverheatingTests
{
    private static Wall South(BimDocument document) => document.Walls.Take(4).First(wall => Math.Abs(wall.Start.Y - wall.End.Y) < 1 && wall.Start.Y < 0);

    private static BimWindow Glaze(BimDocument document, Room room, Wall wall, string type = "Casement - 1200 x 1200")
    {
        var window = new BimWindow
        {
            TypeId = document.TypesOf<WindowType>().First(each => each.Name == type).Id, LevelId = room.LevelId, HostWallId = wall.Id, SillHeight = 900,
            DistanceAlongWall = Math.Abs(room.Location.X - wall.Start.X)
        };
        document.Add(window);
        return window;
    }

    /// <summary>A bungalow of a row of rooms, a casement facing south in each that is lived in.</summary>
    private static (BimDocument Document, List<Room> Rooms, List<Wall> Partitions) Bungalow(params string[] names)
    {
        var (document, rooms, partitions) = VentilationTests.Row("Generic - 200mm", names);
        foreach (var room in rooms.Where(room => !room.Name.StartsWith("Hall", StringComparison.Ordinal))) Glaze(document, room, South(document));
        return (document, rooms, partitions);
    }

    private static DynamicRun Prepared(BimDocument document, WeatherFile? weather = null)
    {
        var run = DynamicOverheating.Prepare(document, weather ?? WeatherYears.Still(15));
        Assert.NotNull(run);
        return run;
    }

    private static int Of(DynamicRun run, string name) => run.Model.Rooms.ToList().FindIndex(room => room.Name.EndsWith(name, StringComparison.Ordinal));

    private static AirOpening Window(DynamicRun run, string room) => run.Model.Openings.Single(opening => opening.To == AirOpening.Outside && opening.From == Of(run, room));

    private static double Open(AirOpening opening, int hour, double room, double atEleven = 20) => opening.Rule!(new OpeningMoment(0, hour, room, atEleven, 15));

    [Fact]
    public void TheWindowsOpenAsTheDocumentSays()
    {
        var (document, _, _) = Bungalow("Living Room", "Bedroom 1");
        var run = Prepared(document);
        var living = Window(run, "Living Room");

        // By day: shut at 22 °C, fully open at 26, between them in proportion (2.6a).
        Assert.Equal(new[] { 0, 0, 0.5, 1, 1.0 }, new[] { 21.0, 22, 24, 26, 30 }.Select(warm => Open(living, 12, warm)));

        // On the ground floor: shut at night however warm it was at 11 pm, and by day before anybody is in the room (2.6c).
        Assert.Equal(0, Open(living, 2, 30, 30));
        Assert.Equal(0, Open(living, 8, 30));
        Assert.Equal(1, Open(living, 9, 30));

        // A bedroom has somebody in it all day, so it opens; not at night.
        var bedroom = Window(run, "Bedroom 1");
        Assert.Equal(1, Open(bedroom, 8, 30));
        Assert.Equal(0, Open(bedroom, 2, 30, 30));

        // With secure shutters it may stay open: at night where the room was over 23 °C at 11 pm, fully (2.6b).
        document.ProjectInformation.Energy.Shutters = true;
        bedroom = Window(Prepared(document), "Bedroom 1");
        Assert.Equal(0, Open(bedroom, 2, 30, 23));
        Assert.Equal(1, Open(bedroom, 2, 20, 23.1));
        Assert.Equal(1, Open(bedroom, 23, 20, 23.1));

        // Noisy at night: a bedroom's shut from 11 pm to 7 am, the living room's not (3.3).
        document.ProjectInformation.Energy.NoisyAtNight = true;
        run = Prepared(document);
        Assert.Equal(0, Open(Window(run, "Bedroom 1"), 2, 20, 25));
        Assert.Equal(0, Open(Window(run, "Bedroom 1"), 23, 20, 25));
        Assert.Equal(1, Open(Window(run, "Bedroom 1"), 7, 20, 25));
        Assert.Equal(1, Open(Window(run, "Living Room"), 2, 20, 25));
    }

    [Theory]
    [InlineData(1.4)]
    [InlineData(0)]
    public void APatioDoorOpensAsAWindowDoesAndTheFrontDoorStaysShut(double given)
    {
        // A living room with French doors and no window, and a hall with the front door; whether or not their types say what their U-values are (2026-12-18:
        // a door of unknown U-value was left out of the home altogether, and its glass and its free area with it).
        var (document, rooms, _) = VentilationTests.Row("Generic - 200mm", "Living Room", "Hall");
        foreach (var (room, name) in new[] { (rooms[0], "French Double - 1500 x 2100"), (rooms[1], "Front Door - 1000 x 2100") })
        {
            var type = document.TypesOf<DoorType>().First(each => each.Name == name);
            type.HeatTransferCoefficient = given;
            document.Add(new Door { TypeId = type.Id, LevelId = room.LevelId, HostWallId = South(document).Id, DistanceAlongWall = Math.Abs(room.Location.X - South(document).Start.X) });
        }

        // The simplified method: 0.65 of 3.15 m² is glass, and two leaves 0.75 m wide and 2.1 m high open fully - 1.28 m² at 2 m high and 1.44 at 2.25 (Table D9).
        // The half-glazed front door is nothing to either method: it was counted as 1.8 m² of the home's free area.
        var simple = Assert.Single(Overheating.Of(document)!.Openings);
        Assert.Same(rooms[0], simple.Room);
        Assert.Equal((0.65 * 3.15, 2 * (1.28 + 0.4 * (1.44 - 1.28))), (simple.Glazing, Math.Round(simple.Equivalent, 9)));

        var run = Prepared(document);
        var patio = Window(run, "Living Room");
        Assert.Equal(simple.Equivalent, patio.Area, 9);
        Assert.Equal((1, 0), (Open(patio, 12, 30), Open(patio, 2, 30, 30)));
        Assert.DoesNotContain(run.Model.Openings, opening => opening.To == AirOpening.Outside && opening.From == Of(run, "Hall"));
        Assert.Equal(0.65 * 3.15, run.Model.Windows.Single(window => window.Room == Of(run, "Living Room")).Glass, 9);
        var result = run.Run();
        Assert.DoesNotContain(result.Notes, note => note.Contains("no window that opens"));
        Assert.Equal(given == 0, result.Notes.Any(note => note.Contains("French Double") && note.Contains("2.8 W/m²K is taken")));
    }

    [Fact]
    public void AnUpstairsBedroomsWindowOpensAtNight()
    {
        // A bedroom on the first floor, its sill nearly 4 m up: out of reach, so open on a warm night with no shutters.
        var document = BimDocument.CreateDefault();
        var first = document.Levels.First(level => level.Name == "First Floor");
        var (type, slab) = (document.TypesOf<WallType>().First(each => each.Function == WallFunction.Exterior), document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm"));
        var corners = new[] { new Point2D(0, 0), new Point2D(5000, 0), new Point2D(5000, 4000), new Point2D(0, 4000) };
        var rooms = new List<Room>();
        foreach (var level in new[] { document.Levels[0], first })
        {
            var walls = Enumerable.Range(0, 4).Select(i => new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = level.Id, UnconnectedHeight = first.Elevation }).ToList();
            foreach (var wall in walls) document.Add(wall);
            var floor = new Floor { LevelId = level.Id, TypeId = slab.Id };
            floor.SetBoundary(corners);
            document.Add(floor);
            var room = new Room { LevelId = level.Id, Location = new Point2D(2500, 2000), Name = level == first ? "Bedroom 1" : "Living Room", Number = $"{rooms.Count + 1}" };
            document.Add(room);
            rooms.Add(room);
            Glaze(document, room, walls[0]);
        }

        var roof = new Roof { LevelId = first.Id, TypeId = document.TypesOf<RoofType>().First(each => each.Name.Contains("Flat")).Id, HeightOffset = first.Elevation };
        roof.SetBoundary(corners);
        document.Add(roof);
        var run = Prepared(document);
        Assert.Equal(1, Open(Window(run, "Bedroom 1"), 2, 20, 23.5));
        Assert.Equal(0, Open(Window(run, "Bedroom 1"), 2, 20, 22.5));
        Assert.Equal(0, Open(Window(run, "Living Room"), 2, 20, 23.5));

        // No more than 100 mm of it, unguarded as it is (3.9), so less than the same window's below.
        Assert.True(Window(run, "Bedroom 1").Area < Window(run, "Living Room").Area / 3);

        // The floor between them is each room's, the other beyond it, at one temperature as they are kept: no heat loss counts it, and this does.
        var (up, down) = (Of(run, "Bedroom 1"), Of(run, "Living Room"));
        var under = Assert.Single(run.Model.Surfaces, surface => surface.Room == up && surface.Next == down);
        var over = Assert.Single(run.Model.Surfaces, surface => surface.Room == down && surface.Next == up);
        Assert.Equal((180, 0), (under.Tilt, over.Tilt));
        Assert.Equal(under.Layers.Sum(layer => layer.Capacity), over.Layers.Sum(layer => layer.Capacity), 3);

        // The slab's screed is uppermost: the last layer in from below for the room over it, the first for the one under.
        Assert.Equal(under.Layers[^1].Density, over.Layers[0].Density);

        // Away from the document, the year is run.
        var result = run.Run();
        Assert.Equal(new[] { "Bedroom 1", "Living Room" }, result.Units.Single().Rooms.Select(room => room.Room.Name).Order());
    }

    [Fact]
    public void RoomsAreTakenAsWhatTheyAreAndADoorJoinsThem()
    {
        var (document, rooms, partitions) = Bungalow("Kitchen", "Living Room", "Hall", "Bedroom 1");
        document.Add(new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Single - 900 x 2100").Id, LevelId = rooms[0].LevelId, HostWallId = partitions[0].Id, DistanceAlongWall = partitions[0].Length / 2 });
        document.Add(new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Single - 900 x 2100").Id, LevelId = rooms[0].LevelId, HostWallId = partitions[2].Id, DistanceAlongWall = partitions[2].Length / 2 });
        var run = Prepared(document);

        // One bedroom: one person about the home by day, three quarters in the living room and a quarter in the kitchen, 75 W each; 60 and 50 W of equipment; nobody in the hall.
        double At(string name, int hour) => run.Model.Rooms[Of(run, name)].Convective[hour] + run.Model.Rooms[Of(run, name)].Radiant[hour];
        Assert.Equal(0.75 * 75 + 60, At("Living Room", 12), 6);
        Assert.Equal(0.25 * 75 + 50, At("Kitchen", 12), 6);
        Assert.Equal(0, At("Hall", 20), 6);
        Assert.Equal(1.4 * 75 + 10, At("Bedroom 1", 3), 6);

        // The doors: the kitchen's open all the time, the bedroom's shut from 11 pm to 8 am, with the gap under each.
        AirOpening Door(string a, string b) => run.Model.Openings.Single(opening => opening.To != AirOpening.Outside && opening.Height > 0 && new[] { opening.From, opening.To }.Order().SequenceEqual(new[] { Of(run, a), Of(run, b) }.Order()));
        Assert.Null(Door("Kitchen", "Living Room").Rule);
        Assert.Equal(new[] { 0, 0, 1, 1, 0.0 }, new[] { 0, 7, 8, 22, 23 }.Select(hour => Open(Door("Hall", "Bedroom 1"), hour, 25)));
        Assert.Equal(2, run.Model.Openings.Count(opening => opening.Area == DynamicOverheating.Undercut));

        // Rooms a door joins are worked out together; those with a wall between, apart.
        Assert.Equal(run.Model.Rooms[Of(run, "Kitchen")].Home, run.Model.Rooms[Of(run, "Living Room")].Home);
        Assert.NotEqual(run.Model.Rooms[Of(run, "Living Room")].Home, run.Model.Rooms[Of(run, "Hall")].Home);

        // The hall is not judged: the rest are, the kitchen and the living room by the summer's limit, the bedroom by its nights too.
        var result = run.Run();
        Assert.Equal(new[] { "Bedroom 1", "Kitchen", "Living Room" }, result.Units.Single().Rooms.Select(room => room.Room.Name).Order());
        Assert.Equal(2, result.Units.Single().Rooms.Single(room => room.Room.Name == "Bedroom 1").Checks.Count);
        Assert.Single(result.Units.Single().Rooms.Single(room => room.Room.Name == "Kitchen").Checks);
        Assert.Equal(Tm59Profile.Kitchen, result.Units.Single().Rooms.Single(room => room.Room.Name == "Kitchen").Profile);
    }

    [Fact]
    public void ABalconyOverAWindowShadesIt()
    {
        var (document, rooms, _) = Bungalow("Living Room", "Bedroom 1");
        var run = Prepared(document);
        run.Run();
        ThermalWindow Glass(string name) => run.Model.Windows.Single(window => window.Room == Of(run, name));
        var bare = Glass("Living Room").Shade!;

        // Facing south, its reveals its only shade: the winter sun comes in full, none from the north; a little of the sky is lost.
        Assert.Equal(180, Glass("Living Room").Bearing, 3);
        Assert.Equal(1, bare.Sunlit(20, 180), 1);
        Assert.Equal(0, bare.Sunlit(30, 0), 2);
        Assert.InRange(bare.Open, 0.7, 0.95);

        // A slab over the living room's, its underside 2.25 m up and its edge 1.74 m out from the glass: the sun at 60° is kept out; at 15° its shadow's
        // edge is 1.74·tan 15° = 0.47 m down, at 1.78, a quarter of the way down the glass.
        var slab = new Floor { LevelId = rooms[0].LevelId, TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id, HeightOffset = 2500 };
        slab.SetBoundary(new[] { new Point2D(-1000, -1900), new Point2D(4100, -1900), new Point2D(4100, -400), new Point2D(-1000, -400) });
        document.Add(slab);
        run = Prepared(document);
        run.Run();
        var under = Glass("Living Room").Shade!;
        Assert.True(under.Sunlit(60, 180) < 0.1, $"{under.Sunlit(60, 180):0.00} of it lit at 60°.");
        Assert.InRange(under.Sunlit(15, 180), 0.65, 0.85);
        Assert.True(under.Open < bare.Open - 0.2);

        // The bedroom's beside it keeps most of its own.
        Assert.True(Glass("Bedroom 1").Shade!.Sunlit(60, 180) > 0.5);
    }

    [Fact]
    public void AHomeIsJudgedByTheWeatherItIsRunWith()
    {
        // A still, sunless 12 °C all year: nothing overheats - but it is not the weather TM59 asks for, so it shows nothing.
        var (document, rooms, _) = Bungalow("Living Room", "Bedroom 1");
        var cool = Prepared(document, WeatherYears.Still(12)).Run();
        Assert.True(cool.Complies);
        Assert.False(cool.Shows);
        Assert.Contains("not compliance", cool.Modelled.Single(line => line.What == "Weather file").Said);

        // The same by the name CIBSE gives its file for it.
        var named = Prepared(document, WeatherYears.Still(12, "London_LHR_DSY1_2020High50.epw")).Run();
        Assert.True(named.Shows);

        // 29 °C all summer, 12 in winter: the running mean is 29 and the limit 31.37, and the sealed air of the night carries each room over 26 °C.
        var hot = Prepared(document, WeatherYears.Made((day, _) => day is >= 120 and < 273 ? 29 : 12)).Run();
        Assert.False(hot.Complies);
        var bedroom = hot.Units.Single().Rooms.Single(room => ReferenceEquals(room.Room, rooms[1]));
        Assert.Contains(bedroom.Checks, check => check.Requirement.EndsWith("(b)") && !check.Met && ReferenceEquals(check.Element, rooms[1]));
        Assert.True(bedroom.Hours.Night.Over > 1300, $"{bedroom.Hours.Night.Over} night hours over.");
        Assert.True(bedroom.Warmest.Temperature > 29);
        Assert.Equal(31.37, hot.Limit(250), 1);

        // Judged as mechanically ventilated, each room has the one limit: 26 °C, 3% of its hours in the year.
        document.ProjectInformation.Energy.OverheatingRoute = OverheatingRoute.Mechanical;
        var mechanical = Prepared(document, WeatherYears.Still(12)).Run();
        Assert.All(mechanical.Units.Single().Rooms, room => Assert.Contains("mechanically ventilated", Assert.Single(room.Checks).Requirement));
        Assert.Contains("262 allowed", mechanical.Units.Single().Rooms.Single(room => ReferenceEquals(room.Room, rooms[1])).Checks[0].Detail);

        // Its occupants vulnerable, the limit a degree lower.
        document.ProjectInformation.Energy.VulnerableOccupants = true;
        Assert.Equal(cool.Limit(100) - 1, Prepared(document, WeatherYears.Still(12)).Run().Limit(100), 9);
    }

    [Fact]
    public void ARoomWithNoWindowThatOpensIsHeldTo26Degrees()
    {
        var (document, rooms, _) = VentilationTests.Row("Generic - 200mm", "Living Room", "Bedroom 1");
        Glaze(document, rooms[0], South(document));
        var result = Prepared(document).Run();
        var bedroom = result.Units.Single().Rooms.Single(room => ReferenceEquals(room.Room, rooms[1]));
        Assert.Equal("Over 26 °C while occupied (no window opens)", Assert.Single(bedroom.Checks).Requirement);
        Assert.Contains(result.Notes, note => note.Contains("Bedroom 1 has no window that opens"));
    }

    [Fact]
    public void HeatRecoveryKeepsItsHeatInWinterAndPassesItByInSummer()
    {
        var (document, rooms, _) = VentilationTests.Row("Generic - 200mm", VentilationTests.Home);
        VentilationTests.Ventilate(document, rooms);
        var run = Prepared(document);

        // Its 25 l/s supplied to the living room and bedrooms, a third each, and taken from the kitchen and bathroom.
        Assert.Equal(25, run.Model.Rooms.Sum(room => room.Supply) * 1000, 3);
        Assert.Equal(25, run.Model.Rooms.Sum(room => room.Extract) * 1000, 3);
        Assert.Equal(25.0 / 3, run.Model.Rooms[Of(run, "Living Room")].Supply * 1000, 3);
        Assert.InRange(run.Model.Recovery, 0.5, 1);
        Assert.True(run.Model.FanRise > 0);

        // Through a still summer at 18 °C its air, passed by the exchanger, holds the sealed rooms cooler than they are without it.
        var warm = WeatherYears.Made((day, _) => day is >= 120 and < 273 ? 18 : 5);
        var with = Prepared(document, warm).Run().Units.Single().Rooms.Single(room => room.Room.Name == "Bedroom 1");
        var (bare, _, _) = VentilationTests.Row("Generic - 200mm", VentilationTests.Home);
        var without = Prepared(bare, warm).Run().Units.Single().Rooms.Single(room => room.Room.Name == "Bedroom 1");
        Assert.True(with.Operative[6000] < without.Operative[6000] - 1, $"{with.Operative[6000]:0.0} °C with it and {without.Operative[6000]:0.0} without.");
    }

    [Fact]
    public void ACareHomesRoomsAreJudgedApartAndItsCorridorReported()
    {
        var (document, rooms, partitions) = Bungalow("Bedroom 1", "Corridor", "Bedroom 2");
        document.ProjectInformation.BuildingType = "Care Home";
        foreach (var partition in partitions)
            document.Add(new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Single - 900 x 2100").Id, LevelId = rooms[0].LevelId, HostWallId = partition.Id, DistanceAlongWall = partition.Length / 2 });

        // A heating system serving both bedrooms, its pipe 2 m along the corridor: 10 W a metre there, all the time.
        Component Radiator(Room room)
        {
            var type = document.TypesOf<ComponentType>().First(each => each.Name == "Radiator - 600 x 1000");
            var radiator = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = room.LevelId, Location = new Point2D(room.Location.X, 2900), Elevation = type.DefaultElevation };
            document.Add(radiator);
            return radiator;
        }

        var (zone, refusal) = MepSystems.Make(document, SystemKind.Heating, new[] { Radiator(rooms[0]), Radiator(rooms[2]) });
        Assert.True(zone is not null, refusal);
        document.Add(zone!);
        var copper = document.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        var x = rooms[1].Location.X;
        document.Add(new Pipe { TypeId = copper.Id, LevelId = rooms[0].LevelId, Start = new Point2D(x, 500), End = new Point2D(x, 2500), StartOffset = 2400, EndOffset = 2400, Diameter = 22, Kind = SystemKind.Heating, SystemId = zone!.Id });

        var run = Prepared(document);
        var corridor = run.Model.Rooms[Of(run, "Corridor")];
        Assert.Equal(20, corridor.Convective[4] + corridor.Radiant[4], 6);
        Assert.Contains("communal pipes", run.Run().Modelled.Single(line => line.What.StartsWith("Equipment")).Said);

        // Each bedroom a unit of its own, its occupants vulnerable whatever is ticked; its door is a home's front door, shut to the corridor's air.
        var result = run.Run();
        Assert.Equal(new[] { "1 Bedroom 1", "3 Bedroom 2" }, result.Units.Select(unit => unit.Name).Order());
        Assert.True(result.Vulnerable);
        Assert.DoesNotContain(run.Model.Openings, opening => opening.To != AirOpening.Outside);

        // The corridor against 28 °C, 3% of the whole year: reported, and not counted in whether the homes comply.
        var shared = Assert.Single(result.Corridors);
        Assert.Contains("28 °C", Assert.Single(shared.Checks).Requirement);
        Assert.Equal((8760, 262), (shared.Hours.Fixed.Of, shared.Hours.Fixed.Most));
        var hot = Prepared(document, WeatherYears.Made((day, _) => day is >= 200 and < 220 ? 35 : 12)).Run();
        Assert.False(hot.Corridors.Single().Complies);
    }

    [Fact]
    public void WhatTheBuildingControlBodyIsToldIsAllThere()
    {
        var (document, _, _) = Bungalow("Living Room", "Bedroom 1");
        var told = Prepared(document).Run().Modelled.Select(line => line.What).ToList();

        // Appendix B, Part 2b's list.
        foreach (var what in new[] { "Weather file", "Units modelled", "Occupancy", "Equipment and lighting", "Window opening", "Free areas", "Infiltration and fans", "Glazing", "Shading", "Mechanical cooling" })
            Assert.Contains(what, told);
    }

    [Fact]
    public void AProjectTheMethodIsNotForSaysWhyNot()
    {
        var (us, _, _) = Bungalow("Living Room", "Bedroom 1");
        us.ProjectInformation.ClearanceStandard = ClearanceStandard.Irc;
        Assert.Contains("US project", DynamicOverheating.WhyNot(us));
        Assert.Null(DynamicOverheating.Prepare(us, WeatherYears.Still(10)));
        var (office, _, _) = Bungalow("Living Room", "Bedroom 1");
        office.ProjectInformation.BuildingType = "Office";
        Assert.Contains("no home", DynamicOverheating.WhyNot(office));
        Assert.NotNull(DynamicOverheating.WhyNot(BimDocument.CreateDefault()));
        Assert.Null(DynamicOverheating.WhyNot(Bungalow("Living Room", "Bedroom 1").Document));
    }

    [Fact]
    public void TheWeatherFileAndTheCriteriaAreKeptWithTheProject()
    {
        var folder = Directory.CreateTempSubdirectory("tm59-").FullName;
        try
        {
            var (document, _, _) = Bungalow("Living Room", "Bedroom 1");
            var weather = Path.Combine(folder, "weather", "Testford.epw");
            Directory.CreateDirectory(Path.GetDirectoryName(weather)!);
            File.WriteAllLines(weather, WeatherYears.Lines((_, day, hour) => WeatherYears.Line(day, hour, 10, 5)));
            var settings = document.ProjectInformation.Energy;
            var after = settings.Copy();
            (after.WeatherFile, after.OverheatingRoute, after.VulnerableOccupants) = (weather, OverheatingRoute.Mechanical, true);
            Assert.False(after.SameAs(settings));
            var history = new UndoStack();
            history.Execute(new SetEnergySettingsCommand(settings, after));
            Assert.Equal((weather, OverheatingRoute.Mechanical, true), (settings.WeatherFile, settings.OverheatingRoute, settings.VulnerableOccupants));
            history.Undo();
            Assert.Equal((string.Empty, OverheatingRoute.Natural, false), (settings.WeatherFile, settings.OverheatingRoute, settings.VulnerableOccupants));
            history.Redo();

            // Saved and opened; then the folder moved, the weather file found beside the project as it was.
            var path = Path.Combine(folder, "home.bimx");
            ProjectFile.Save(document, path);
            var opened = ProjectFile.Load(path).ProjectInformation.Energy;
            Assert.Equal((weather, OverheatingRoute.Mechanical, true), (opened.WeatherFile, opened.OverheatingRoute, opened.VulnerableOccupants));
            var moved = folder + "-moved";
            Directory.Move(folder, moved);
            folder = moved;
            var found = ProjectFile.Load(Path.Combine(moved, "home.bimx"));
            Assert.Equal(Path.Combine(moved, "weather", "Testford.epw"), found.ProjectInformation.Energy.WeatherFile);
            Assert.Equal("Testford, GBR", WeatherFile.Read(found.ProjectInformation.Energy.WeatherFile).Place);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
