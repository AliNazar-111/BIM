using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.UI.Export;

namespace BIMDesigner.Tests;

/// <summary>Each rule kept to the buildings it is for (round 190, from the audit of 2026-12-04): a home's not asked of an office, a shop's not of the flats over it.</summary>
[Collection("Wpf")]
public class BuildingUseTests
{
    private static Component Put(BimDocument document, string type, double x, double y, double elevation = double.NaN)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = double.IsNaN(elevation) ? family.DefaultElevation : elevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A 10 x 6 m building in two rooms, a wall down its middle with a door in it.</summary>
    private static (BimDocument Document, Room Left, Room Right, Door Door) Building(string use)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = use;
        var ground = document.Levels[0].Id;
        var outside = document.TypesOf<WallType>().First(type => type.Name.StartsWith("Exterior - Brick", StringComparison.Ordinal));
        var inside = document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 6000), new Point2D(0, 6000) };
        for (var i = 0; i < 4; i++) document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = outside.Id, LevelId = ground, UnconnectedHeight = 3000 });
        var middle = new Wall { Start = new Point2D(5000, 0), End = new Point2D(5000, 6000), TypeId = inside.Id, LevelId = ground, UnconnectedHeight = 3000 };
        document.Add(middle);
        var door = new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Width == 900).Id, LevelId = ground, HostWallId = middle.Id, DistanceAlongWall = 3000 };
        document.Add(door);
        var left = new Room { LevelId = ground, Location = new Point2D(2500, 3000), Name = "Left" };
        var right = new Room { LevelId = ground, Location = new Point2D(7500, 3000), Name = "Right" };
        document.Add(left);
        document.Add(right);
        return (document, left, right, door);
    }

    [Fact]
    public void AnOfficeIsNotRatedBySapNorCheckedForOverheatingNorGivenAHomeUserGuide()
    {
        var (office, _, _, _) = Building("Office");
        Assert.Contains("SBEM", Domestic.NotHomes(office));
        Assert.Null(Overheating.Of(office));
        Assert.Equal(Domestic.NotHomes(office), EnergyReport.WhyNot(office));

        var (house, _, _, _) = Building("House");
        Assert.Null(Domestic.NotHomes(house));
        Assert.Null(Domestic.NotHomes(Building(string.Empty).Document));
    }

    [Fact]
    public void AFlatOverAShopKeepsAHomesBedroomRulesAndAShopsAreNotAskedOfIt()
    {
        // A shop with a flat named in it: the flat's bedroom is a dwelling's, held to the space standard; Approved Document T and the hotel
        // bedroom rules leave it alone.
        var (document, shop, flat, _) = Building("Shop");
        flat.Name = "Bedroom";
        flat.Dwelling = "Flat 1";
        Put(document, "Bed - Double 1350 x 1900", 7500, 3000);
        Assert.True(Toilets.Applies(document));
        Assert.NotNull(Bedrooms.Verdict(document, flat));
        Assert.Null(Lodging.Verdict(document, flat));
        _ = shop;

        // A boarding school's dormitory is not a dwelling's bedroom.
        var (school, _, dorm, _) = Building("School");
        dorm.Name = "Dormitory";
        Put(school, "Bed - Double 1350 x 1900", 7500, 3000);
        Assert.Null(Bedrooms.Verdict(school, dorm));
    }

    [Fact]
    public void AnOfficesLightsAreHeldToVolume2sLuminaireEfficacyAndItsRoomsToNoHomesTarget()
    {
        // The flush ceiling light: 1350 lm from 15 W is 90 luminaire lumens a watt - short of Volume 2's 95 in an office, well over a home's 75 lamp lumens.
        var (office, left, _, _) = Building("Office");
        left.Name = "Office";
        var light = Put(office, "Ceiling Light - Flush", 2500, 3000);
        Assert.Contains(Services.Problems(office, light, office.ProjectInformation.ClearanceStandard), problem => problem.Rule.StartsWith("Approved Document L Volume 2 (6.60a)", StringComparison.Ordinal) && problem.Said.Contains("90"));
        Assert.Null(Lighting.Of(office, left)!.Target);

        var (house, study, _, _) = Building("House");
        study.Name = "Study";
        var lamp = Put(house, "Ceiling Light - Flush", 2500, 3000);
        Assert.DoesNotContain(Services.Problems(house, lamp, house.ProjectInformation.ClearanceStandard), problem => problem.Rule.Contains("6.60a", StringComparison.Ordinal));
        Assert.Equal(200, Lighting.Of(house, study)!.Target!.Lux);
    }

    [Fact]
    public void AGarageInAnOfficeIsNotAHousesIntegralGarage()
    {
        // A room named garage, through an unrated door: FD30S between a house and its garage - not between an office and its car store.
        var (house, garage, _, door) = Building("House");
        garage.Name = "Garage";
        Assert.Contains(Doors.Problems(house, door, house.ProjectInformation.ClearanceStandard), problem => problem.Rule.Contains("5.6", StringComparison.Ordinal));

        var (office, store, _, officeDoor) = Building("Office");
        store.Name = "Garage";
        Assert.DoesNotContain(Doors.Problems(office, officeDoor, office.ProjectInformation.ClearanceStandard), problem => problem.Rule.Contains("between a house and its garage", StringComparison.Ordinal));
    }

    [Fact]
    public void AnOfficesCallPointOffTheSystemIsFlaggedByBs5839Part1()
    {
        // A call point on no fire alarm system: a lone home smoke alarm would be let be, a call point is not.
        var (office, _, _, _) = Building("Office");
        var call = Put(office, "Manual Call Point - BS EN 54-11 Type A", 1000, 100, 1400);
        Assert.Contains(SystemKind.FireAlarm, MepSystems.OpenKinds(office, call));
        Assert.Contains(MepSystems.Problems(office), problem => problem.Element == call && problem.Text.Contains("BS 5839-1", StringComparison.Ordinal));
    }

    [Fact]
    public void ABuildingOtherThanAHomesDrainsCarryWhatBsEn12056sDischargeUnitsGive()
    {
        // Two 6 l WCs, 1.7 discharge units each (BS EN 12056-2 Table 2, System III): 3.4. A gym's toilets are open to the public, K 1.0 - 1.0 x
        // sqrt(3.4) = 1.84 l/s; an office's are used intermittently, K 0.5 - 0.92, under one WC's own 1.7, which it is taken at; a house's by
        // Approved Document H Table 5, one dwelling's 2.5; a shop whose one WC is in a flat named in it, at least that flat's 2.5.
        foreach (var (use, flow, flat) in new[] { ("Gym", Math.Sqrt(3.4), false), ("Office", 1.7, false), ("House", 2.5, false), ("Shop", 2.5, true) })
        {
            var (document, _, right, _) = Building(use);
            if (flat) right.Dwelling = "Flat 1";
            var outfall = Put(document, "Outfall - Foul Sewer", 12000, 3000, 0);
            var (foul, refusal) = MepSystems.Make(document, SystemKind.Foul, new[] { outfall });
            Assert.True(foul is not null, refusal);
            document.Add(foul!);
            var wcs = new[] { Put(document, "WC - Close Coupled", 1000, 600), Put(document, "WC - Close Coupled", 7000, 600) };
            new EditSystemCommand(foul!, "Add", system => system.Members.AddRange(wcs.Select(wc => wc.Id))).Redo();
            var type = document.TypesOf<PipeType>().First(each => each.Material == PipeMaterial.PvcU);
            var bore = PipeSizes.Of(PipeMaterial.PvcU).First(size => size.Inside == 100).Outside;
            Pipe Run(Point3D from, Point3D to)
            {
                var pipe = new Pipe
                {
                    TypeId = type.Id, LevelId = document.Levels[0].Id, Start = new Point2D(from.X, from.Y), End = new Point2D(to.X, to.Y), StartOffset = from.Z, EndOffset = to.Z,
                    Diameter = bore, Kind = SystemKind.Foul, SystemId = foul!.Id
                };
                document.Add(pipe);
                return pipe;
            }
            var junction = new Point3D(4000, 2000, -400);
            foreach (var wc in wcs)
            {
                var waste = Connectors.Placed(document, wc).First(placed => placed.Connector.Kind == SystemKind.Foul).At;
                var drop = new Point3D(waste.X, waste.Y, -350);
                Run(waste, drop);
                Run(drop, junction);
            }
            var last = Run(junction, new Point3D(12000, 3000, -650));

            var load = PipeNetworks.Trace(document, foul!).Loads[last];
            Assert.Equal(flow, Drainage.Flow(SystemKind.Foul, load)!.Value, 6);
            Assert.Equal(use is "House" ? 0 : 3.4, load.DischargeUnits, 9);
            Assert.DoesNotContain(MepSystems.Problems(document), problem => problem.Text.Contains("not worked out here", StringComparison.Ordinal));
        }

        var pool = BimDocument.CreateDefault();
        pool.ProjectInformation.BuildingType = "Swimming Pool";
        Assert.Equal(1.0, Drainage.FrequencyFactor(pool).K);
        pool.ProjectInformation.BuildingType = "Restaurant";
        Assert.Equal(0.7, Drainage.FrequencyFactor(pool).K);
    }

    [Fact]
    public void AnOfficesPartyWallIsNotAHomesSeparatingWallForSound()
    {
        var (office, _, _, _) = Building("Office");
        var wall = office.Walls.First();
        var type = office.GetWallType(wall)!.Duplicate("Party Wall - Office");
        type.Separating = true;
        office.AddType(type);
        wall.TypeId = type.Id;
        Assert.DoesNotContain(WallRules.Problems(office, wall, office.ProjectInformation.ClearanceStandard), problem => problem.Rule.StartsWith("Approved Document E", StringComparison.Ordinal));
    }
}
