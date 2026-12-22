using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Tests;

/// <summary>
/// The audit of 2026-12-04's last building-use leftovers (round 192): the rules asked of each dwelling asked of each - a block's flats one by one,
/// a shop's flats too - the parts of a mixed-use building by Approved Document S, Part O's care homes and student halls, and BS EN 17037's own
/// minimum for a room that is not a home's.
/// </summary>
[Collection("Wpf")]
public class DwellingByDwellingTests
{
    private static Component Put(BimDocument document, string type, double x, double y, double elevation = double.NaN)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = double.IsNaN(elevation) ? family.DefaultElevation : elevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A box of a building so long and 10 m deep on the ground, cut by partitions at the x given, a room named in each part.</summary>
    private static (BimDocument Document, List<Room> Rooms) Box(string use, double length, double[] cuts, params string[] names)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(length, 0), new Point2D(length, 10000), new Point2D(0, 10000) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        foreach (var x in cuts) document.Add(new Wall { Start = new Point2D(x, 0), End = new Point2D(x, 10000), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var edges = new[] { 0.0 }.Concat(cuts).Append(length).ToList();
        var rooms = names.Select((name, i) => new Room { LevelId = ground, Location = new Point2D((edges[i] + edges[i + 1]) / 2, 5000), Name = name }).ToList();
        foreach (var room in rooms) document.Add(room);
        return (document, rooms);
    }

    [Fact]
    public void EachFlatsWaterUseIsWorkedOutFromItsOwnFittings()
    {
        // Two flats of a block. Flat 1 a dual flush WC, 6 and 4 l: 6 x 1.46 + 4 x 2.96 = 20.60; the washing machine's 8.17 x 2.1 = 17.16 and the
        // dishwasher's 1.25 x 3.6 = 4.50 as none is fitted: 42.26 x 0.91 + 5 = 43.5 litres a person a day. Flat 2 the same WC and a bath of 300 l
        // with no shower, 300 x 0.50 = 150: 192.26 x 0.91 + 5 = 180.0 - over 125.
        var (document, rooms) = Box("Flats", 12000, new[] { 6000.0 }, "Bathroom", "Bathroom");
        rooms[0].Dwelling = "Flat 1";
        rooms[1].Dwelling = "Flat 2";
        Put(document, "WC - Close Coupled", 1000, 600);
        var wc = Put(document, "WC - Close Coupled", 7000, 600);
        var bath = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Bath).Duplicate("Bath - 300 l");
        bath.Capacity = 300;
        document.AddType(bath);
        Put(document, "Bath - 300 l", 9000, 3000);

        var each = WaterUse.OfEach(document);
        Assert.Equal(new[] { "Flat 1", "Flat 2" }, each.Select(one => one.Dwelling));
        Assert.Equal(43.5, each[0].Result.Consumption, 9);
        Assert.Equal(180.0, each[1].Result.Consumption, 9);
        var problem = Assert.Single(WaterUse.Problems(document));
        Assert.Same(wc, problem.Element);
        Assert.StartsWith("Flat 2 uses 180.0 litres a person a day", problem.Text);

        // Over a shop: the flat's own fittings, the shop's bath left out - a building other than a home was asked none before.
        document.ProjectInformation.BuildingType = "Shop";
        rooms[1].Dwelling = string.Empty;
        var shop = Assert.Single(WaterUse.OfEach(document));
        Assert.Equal(("Flat 1", 43.5), (shop.Dwelling, shop.Result.Consumption));
        Assert.Empty(WaterUse.Problems(document));
        Assert.Equal("Flat 1: 43.5 litres a person a day - Approved Document G (G2) asks 125 at most", WaterUse.Said(document));
    }

    [Fact]
    public void EachFlatOf150SquareMetresAsksTwoHeatingZonesOfItsOwn()
    {
        // A block 20 m by 10 m in two flats of about 97 m² each, one heating zone with a radiator in each: neither flat is 150 m², though the
        // block's rooms add up to 194 - Approved Document L 5.14 asks two zones of neither.
        var (document, rooms) = Box("Flats", 20000, new[] { 10000.0 }, "Living Room", "Living Room");
        rooms[0].Dwelling = "Flat 1";
        rooms[1].Dwelling = "Flat 2";
        Assert.True(MepSystems.DwellingArea(document) >= MepSystems.TwoZoneArea);
        var radiators = new[] { Put(document, "Radiator - 600 x 1000", 3000, 400), Put(document, "Radiator - 600 x 1000", 13000, 400) };
        var (zone, refusal) = MepSystems.Make(document, SystemKind.Heating, radiators);
        Assert.True(zone is not null, refusal);
        document.Add(zone!);
        Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Text.Contains("5.14", StringComparison.Ordinal));

        // One flat of both rooms, 194 m², on the one zone: asked.
        rooms[1].Dwelling = "Flat 1";
        var area = rooms.Sum(room => room.GetBoundary(document).Area) / 1e6;
        var asked = Assert.Single(MepSystems.Problems(document), problem => problem.Text.Contains("5.14", StringComparison.Ordinal));
        Assert.Same(zone, asked.Element);
        Assert.StartsWith($"Flat 1's rooms come to {area:0} m²", asked.Text);
    }

    [Fact]
    public void AMixedUseBuildingsFlatsAreAskedS1AndTheShopsSpacesS4()
    {
        // A shop with a flat in it, 2 spaces for the flat - one assigned to it, one to no one, which counts as the homes' (5.3) - and 11 assigned
        // to the shop. The flat's: one charge point asked of its 2 spaces (S6(1), S1). The shop's, past 10: one charge point and cable routes to one
        // in five of the other 10, 2 (S6(3), S4).
        var (document, rooms) = Box("Shop", 12000, new[] { 6000.0 }, "Shop", "Living Room");
        rooms[1].Dwelling = "Flat 1";
        var bays = Enumerable.Range(0, 13).Select(i => Put(document, "Parking Bay - 2400 x 4800", 1200 + 2400 * i, -10000, 0)).ToList();
        bays[0].AssignedTo = "Flat 1";
        foreach (var bay in bays.Skip(2)) bay.AssignedTo = "Shop";

        var said = EvCharging.Problems(document).Select(problem => problem.Text).ToList();
        Assert.Equal(3, said.Count);
        Assert.Contains("0 of the 2 associated parking spaces assigned to the dwellings outside a covered car park have a charge point - Approved Document S (S6(1), S1(2), 1.1, 1.4) asks 1", said[0]);
        Assert.StartsWith("none of the 11 parking spaces assigned to the premises that are not dwellings has a charge point - Approved Document S (S6(3), S4, 3.1a, 3.3)", said[1]);
        Assert.Equal("0 of the other premises' other parking spaces have cable routes - Approved Document S (S6(3), S4, 3.1b, 3.4) asks at least one in five of them, 2", said[2]);

        // A charge point at the flat's space: its part is met; the shop's stands.
        Put(document, "EV Charge Point - 7.4 kW Pedestal", 1200, -7300, 0);
        Assert.Equal(2, EvCharging.Problems(document).Count());

        // Saved and opened, the spaces keep whose they are.
        var path = Path.Combine(Path.GetTempPath(), $"s6-{Guid.NewGuid():N}.bimx");
        try
        {
            Infrastructure.Serialization.ProjectFile.Save(document, path);
            var opened = Infrastructure.Serialization.ProjectFile.Load(path);
            Assert.Equal(11, opened.All<Component>().Count(piece => piece.AssignedTo == "Shop"));
            Assert.Equal(2, EvCharging.Problems(opened).Count());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PartOReachesACareHomesRoomsAndAShopsFlatsEachByItself()
    {
        // A care home is residential (institutional) in Table 0.1: each resident's room and shared lounge checked by itself (1.4), and so not as one.
        var (home, rooms) = Box("Care Home", 15000, new[] { 6000.0, 8000.0 }, "Bedroom 1", "Corridor", "Lounge");
        Assert.Equal("residential (institutional)", Overheating.Residences(home));
        Assert.Equal(new[] { "Bedroom 1", "Lounge" }, Overheating.Units(home).Select(unit => unit.Name));
        Assert.Equal(new[] { "Bedroom 1", "Lounge" }, Overheating.All(home).Select(each => each.Unit));
        Assert.Null(Overheating.Of(home));
        Assert.Contains("Part O does reach it", Domestic.NotHomes(home));

        // A heating zone serving both, its pipe run level along the corridor 4 m: 1.13 takes the simplified method away.
        var (zone, refusal) = MepSystems.Make(home, SystemKind.Heating, new[] { Put(home, "Radiator - 600 x 1000", 3000, 400), Put(home, "Radiator - 600 x 1000", 12000, 400) });
        Assert.True(zone is not null, refusal);
        home.Add(zone!);
        var copper = home.TypesOf<PipeType>().First(type => type.Material == PipeMaterial.Copper);
        home.Add(new Pipe { TypeId = copper.Id, LevelId = home.Levels[0].Id, Start = new Point2D(7000, 1000), End = new Point2D(7000, 5000), StartOffset = 2400, EndOffset = 2400, Diameter = 22, Kind = SystemKind.Heating, SystemId = zone!.Id });
        Assert.All(Overheating.All(home), each => Assert.Contains(each.Checks, check => check.Requirement == "Communal heating and hot water (1.13)" && !check.Met && check.Detail.StartsWith("4.0 m")));

        // The resident's room with a window facing north only is not cross-ventilated (1.4); with one facing south too, it is.
        var casement = home.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200");
        var walls = home.Walls.Take(4).ToList();
        home.Add(new Core.Architecture.Window { TypeId = casement.Id, LevelId = home.Levels[0].Id, HostWallId = walls[2].Id, DistanceAlongWall = 12000, SillHeight = 900 });
        Assert.False(Overheating.All(home).Single(each => each.Unit == "Bedroom 1").CrossVentilated);
        home.Add(new Core.Architecture.Window { TypeId = casement.Id, LevelId = home.Levels[0].Id, HostWallId = walls[0].Id, DistanceAlongWall = 3000, SillHeight = 900 });
        Assert.True(Overheating.All(home).Single(each => each.Unit == "Bedroom 1").CrossVentilated);
        Assert.False(Overheating.All(home).Single(each => each.Unit == "Lounge").CrossVentilated);

        // A student hall is residential (other); a hotel Part O does not reach (O1), nor a hospital (Table 0.1).
        home.ProjectInformation.BuildingType = "Student Accommodation";
        Assert.Equal("residential (other)", Overheating.Residences(home));
        foreach (var other in new[] { "Hotel", "Hospital", "Office" })
        {
            home.ProjectInformation.BuildingType = other;
            Assert.Empty(Overheating.All(home));
            Assert.Contains("Part O's overheating check", Domestic.NotHomes(home));
        }

        // A shop's flat (0.7): the flat only.
        home.ProjectInformation.BuildingType = "Shop";
        rooms[2].Dwelling = "Flat 1";
        Assert.Equal("Flat 1", Assert.Single(Overheating.All(home)).Unit);
        Assert.Contains("SAP, the Future Homes Standard and Part O do reach its flats", Domestic.NotHomes(home));

        // A house is one home, as before.
        home.ProjectInformation.BuildingType = "House";
        rooms[2].Dwelling = string.Empty;
        Assert.Equal(string.Empty, Assert.Single(Overheating.All(home)).Unit);
        Assert.NotNull(Overheating.Of(home));
    }

    [Fact]
    public void ARoomOfABuildingOtherThanAHomeIsHeldToBsEn17037sMinimum()
    {
        // The UK annex sets a home's rooms' targets; an office's room is held to the standard's own minimum, 300 lux over half and 100 over 95%.
        var (document, rooms) = Box("Office", 6000, Array.Empty<double>(), "Office");
        var south = document.Walls.First();
        document.Add(new Core.Architecture.Window { TypeId = document.TypesOf<WindowType>().First(type => type.Name == "Casement - 1200 x 1200").Id, LevelId = rooms[0].LevelId, HostWallId = south.Id, DistanceAlongWall = 3000, SillHeight = 900 });
        var office = Daylight.Assess(document, new DaylightSettings { Quality = DaylightQuality.Draft }).Rooms.Single();
        Assert.Null(office.Target);
        Assert.Null(office.MeetsAnnex);
        Assert.Equal(office.Level != DaylightLevel.Below, office.Meets);

        // The same room in a house is a study's, 150 lux over half.
        document.ProjectInformation.BuildingType = "House";
        var study = Daylight.Assess(document, new DaylightSettings { Quality = DaylightQuality.Draft }).Rooms.Single();
        Assert.Equal(150, study.Target);
        Assert.Equal(study.MeetsAnnex == true, study.Meets);

        // Met by level alone where no target is set.
        Assert.True(new RoomDaylight(rooms[0], LitRoom.Study, null, Array.Empty<DaylightPoint>(), 2.2, 0.8, DaylightLevel.Minimum, null, 0, DaylightLevel.Below, 1).Meets);
        Assert.False(new RoomDaylight(rooms[0], LitRoom.Study, null, Array.Empty<DaylightPoint>(), 1.2, 0.3, DaylightLevel.Below, null, 0, DaylightLevel.Below, 1).Meets);
        Assert.False(new RoomDaylight(rooms[0], LitRoom.Study, 150, Array.Empty<DaylightPoint>(), 3, 1, DaylightLevel.Minimum, false, 0, DaylightLevel.Below, 1).Meets);
    }
}
