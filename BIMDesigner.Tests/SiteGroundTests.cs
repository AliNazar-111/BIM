using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// What is in the ground and on the site (round 260): rock found below the ground broken up (NRM2 5.7.2); the services there before and kept
/// in the ground a dig comes near, run alongside or crossed (5.7.3, 5.7.4) and found first (5.1.1); trees taken down by their girth (5.2) and
/// the site cleared of growth (5.4); and what bored piles bring up taken off site (7.10).
/// </summary>
public class SiteGroundTests
{
    private static IEnumerable<BillItem> Items(Bill bill) => bill.Sections.SelectMany(section => section.Items);

    private static BillItem Item(Bill bill, string rule, string? containing = null) =>
        Items(bill).Single(item => item.Rule == rule && (containing is null || item.Description.Contains(containing, StringComparison.Ordinal)));

    private static Component Plant(BimDocument document, ComponentType type, double x, DesignPhase created = DesignPhase.Existing, DesignPhase? demolished = DesignPhase.New)
    {
        var plant = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, 20000), PhaseCreated = created, PhaseDemolished = demolished };
        document.Add(plant);
        return plant;
    }

    private static Pipe Lay(BimDocument document, string type, SystemKind kind, double diameter, Point2D from, Point2D to, double offset, DesignPhase phase = DesignPhase.Existing, int level = 0)
    {
        var pipe = new Pipe
        {
            TypeId = document.TypesOf<PipeType>().First(each => each.Name == type).Id, Kind = kind, Diameter = diameter, LevelId = document.Levels[level].Id,
            Start = from, End = to, StartOffset = offset, EndOffset = offset, PhaseCreated = phase
        };
        document.Add(pipe);
        return pipe;
    }

    [Fact]
    public void WhatIsDugBelowWhereRockWasFoundIsBrokenUp()
    {
        // The house of the excavation tests on no ground: its strips' ring 21.6 m² - 10.44 under the floor, dug from its underside 250 down,
        // 11.16 outside, from the ground - to their undersides 1,000 down; its floor dug 250 down over 80 m². Rock found 600 down: only the
        // strips go into it, 400 each - 8.64 m³.
        var document = ExcavationTests.House();
        Assert.Equal(0, Excavations.Of(document).InRock);
        Assert.DoesNotContain(Items(BillOfQuantities.Of(document)), item => item.Rule.StartsWith("5.7.2", StringComparison.Ordinal));

        document.ProjectInformation.RockDepth = 600;
        var works = Excavations.Of(document);
        Assert.Equal(600, works.RockDepth);
        Assert.Equal(8.64, works.InRock / 1e9, 6);
        Assert.Equal(0, works.Beds.Single().InRock);
        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Extra over all types of excavation irrespective of depth; breaking up; rock, found 600mm below original ground level", Item(bill, "5.7.2.1").Description);
        Assert.Equal((9.0, "m3"), (Item(bill, "5.7.2.1").Quantity, Item(bill, "5.7.2.1").Unit));

        // 200 down: the floor's last 50 is in it, 4 m³; the strips from 250 under the floor, 10.44 x 0.75, and from 200 outside it, 11.16 x 0.8.
        document.ProjectInformation.RockDepth = 200;
        works = Excavations.Of(document);
        Assert.Equal(4.0, works.Beds.Single().InRock / 1e9, 6);
        Assert.Equal(10.44 * 0.75 + 11.16 * 0.8, works.Foundations.Sum(dig => dig.InRock) / 1e9, 6);
        Assert.Equal(21, Item(BillOfQuantities.Of(document), "5.7.2.1").Quantity);

        // Below everything dug: none of it is in rock.
        document.ProjectInformation.RockDepth = 1200;
        Assert.Equal(0, Excavations.Of(document).InRock);

        // Kept with the project.
        document.ProjectInformation.RockDepth = 600;
        var path = Path.Combine(Path.GetTempPath(), $"rock-{Guid.NewGuid():N}.bimx");
        try
        {
            ProjectFile.Save(document, path);
            Assert.Equal(600, ProjectFile.Load(path).ProjectInformation.RockDepth);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ServicesKeptInTheGroundAreExcavatedAlongsideOrAcrossAndFoundFirst()
    {
        var document = ExcavationTests.House();
        var south = document.All<WallFooting>().Single(footing => document.Find<Wall>(footing.WallId)!.Start.DistanceTo(new Point2D(0, 0)) < 1);
        var north = document.All<WallFooting>().Single(footing => document.Find<Wall>(footing.WallId)!.Start.DistanceTo(new Point2D(10000, 8000)) < 1);
        var floor = document.All<Floor>().Single();
        const string drain = "PVC-U Drain - BS EN 1401", copper = "Copper - BS EN 1057";

        // A foul drain kept, 110 outside, its centre 600 down - its top 545 - right across the house. The south strip's trench, 300 either side of
        // its line and 1,000 deep, comes within 500 of it over 1.6 m, no more than twice the trench and half a metre each side of it: it is crossed
        // there, and at the north strip. The floor's dig, to 250 down, is above it.
        Lay(document, drain, SystemKind.Foul, 110, new Point2D(5000, -3000), new Point2D(5000, 11000), -600);

        // A cold water main kept, 28 copper, 400 down - its top 386 - 700 out from the south wall over 8 m: 400 from the trench's face, alongside it.
        Lay(document, copper, SystemKind.ColdWater, 28, new Point2D(1000, -700), new Point2D(9000, -700), -400);

        // A 22 pipe kept under the floor, 150 down - its top 139 - over 4 m: the floor's dig goes down past it, alongside all the way.
        Lay(document, copper, SystemKind.ColdWater, 22, new Point2D(2000, 2000), new Point2D(2000, 6000), -150);

        // A drain kept deeper than the strips' bottoms - its top 1,445 down - and a new one laid in the work: neither is at risk. Nor is a pipe
        // kept in the first floor's ceiling void, 300 under that floor's level, over the south strip: it is under its own storey's level, not the ground.
        Lay(document, drain, SystemKind.Foul, 110, new Point2D(-2000, 4000), new Point2D(12000, 4000), -1500);
        Lay(document, drain, SystemKind.Foul, 110, new Point2D(7000, -3000), new Point2D(7000, 3000), -600, DesignPhase.New);
        Lay(document, copper, SystemKind.HotWater, 22, new Point2D(500, 0), new Point2D(9500, 0), -300, level: 1);

        var works = Excavations.Of(document);
        var southDig = works.Foundations.Single(dig => dig.Foundation == south);
        var crossed = southDig.Services.Single(risk => risk.Type == "foul water drain");
        Assert.Equal(("100mm", 545.0, 0.0, 1), (crossed.Size, crossed.Depth, crossed.Alongside, crossed.Across));
        var main = southDig.Services.Single(risk => risk.Type == "cold water pipe");
        Assert.Equal(("28mm", 386.0, 0), (main.Size, main.Depth, main.Across));
        Assert.Equal(8000, main.Alongside, 6);
        Assert.Equal(2, southDig.Services.Count);
        Assert.Equal(1, works.Foundations.Single(dig => dig.Foundation == north).Services.Single().Across);
        Assert.All(works.Foundations.Where(dig => dig.Foundation != south && dig.Foundation != north), dig => Assert.Empty(dig.Services));
        var under = works.Beds.Single().Services.Single();
        Assert.Equal(("cold water pipe", "22mm", 139.0, 0), (under.Type, under.Size, under.Depth, under.Across));
        Assert.Equal(4000, under.Alongside, 6);

        var bill = BillOfQuantities.Of(document);
        var across = Item(bill, "5.7.4.1.1");
        Assert.Equal("Extra over all types of excavation irrespective of depth; excavating across existing underground services; existing foul water drain, 100mm, its top not more than 600mm below ground; live, kept in use and protected",
            across.Description);
        Assert.Equal((2.0, "nr"), (across.Quantity, across.Unit));
        Assert.Equal(new[] { south.Id, north.Id }.OrderBy(id => id), across.From.OrderBy(id => id));
        var alongside = Item(bill, "5.7.3.1.1", "28mm");
        Assert.Equal("Extra over all types of excavation irrespective of depth; excavating alongside existing underground services; existing cold water pipe, 28mm, its top not more than 400mm below ground; live, kept in use and protected",
            alongside.Description);
        Assert.Equal((8.0, "m"), (alongside.Quantity, alongside.Unit));
        Assert.Equal(4, Item(bill, "5.7.3.1.1", "22mm, its top not more than 200mm below ground").Quantity);

        // Found before the work, each kind of service once, to the deepest of it the digs come near.
        Assert.Equal("Preliminary sitework; locating underground services; cold water pipe, maximum depth 400mm; where the new excavations come near it", Item(bill, "5.1.1.1.1", "cold water").Description);
        Assert.Equal(new[] { south.Id, floor.Id }.OrderBy(id => id), Item(bill, "5.1.1.1.1", "cold water").From.OrderBy(id => id));
        Assert.Equal("Preliminary sitework; locating underground services; foul water drain, maximum depth 600mm; where the new excavations come near it", Item(bill, "5.1.1.1.1", "foul").Description);
        Assert.Equal((1.0, "item"), (Item(bill, "5.1.1.1.1", "foul").Quantity, Item(bill, "5.1.1.1.1", "foul").Unit));
    }

    [Fact]
    public void TreesTakenDownAreMeasuredByTheirGirthAndTheSiteClearedWhereItsTopsoilIsStripped()
    {
        var document = ExcavationTests.House();
        document.ProjectInformation.TopsoilDepth = 150;
        ComponentType Named(string name) => document.TypesOf<ComponentType>().First(type => type.Name == name);
        var veteran = new ComponentType("Tree - Veteran Oak", BuiltInCategory.Planting, ComponentForm.Tree, 20000, 20000, 22000) { StemDiameter = 1500 };
        document.AddType(veteran);

        // Taken down: an oak of 800 stem - girth 2,513; a large tree of 400 - 1,257; a veteran of 1,500 - 4,712, in the second 1,500 stage over
        // 3,000; a small tree of 150 - 471, under 500, cleared with the site, as the shrub is; a conifer with no stem diameter given.
        var oak = Plant(document, Named("Tree - Oak, English"), 0);
        var large = Plant(document, Named("Tree - Large"), 10000);
        var old = Plant(document, veteran, 20000);
        Plant(document, Named("Tree - Small"), 30000);
        Plant(document, Named("Shrub - 1200"), 35000);
        Plant(document, Named("Conifer - 7 m"), 40000);

        // Kept, and planted in the work: not taken down.
        Plant(document, Named("Tree - Oak, English"), 50000, demolished: null);
        Plant(document, Named("Tree - Large"), 60000, DesignPhase.New, null);

        var bill = BillOfQuantities.Of(document);
        Assert.Equal("Removing trees; girth 500mm to 1,500mm, from its stem's diameter; filling voids with excavated material", Item(bill, "5.2.1.1").Description);
        Assert.Equal(new[] { large.Id }, Item(bill, "5.2.1.1").From);
        Assert.Equal("Removing trees; girth 1,500mm to 3,000mm, from its stem's diameter; filling voids with excavated material", Item(bill, "5.2.2.1").Description);
        Assert.Equal(new[] { oak.Id }, Item(bill, "5.2.2.1").From);
        Assert.Equal("Removing trees; girth 4,500mm to 6,000mm, from its stem's diameter; filling voids with excavated material", Item(bill, "5.2.3.1").Description);
        Assert.Equal((1.0, "nr"), (Item(bill, "5.2.3.1").Quantity, Item(bill, "5.2.3.1").Unit));
        Assert.Equal(new[] { old.Id }, Item(bill, "5.2.3.1").From);
        Assert.Contains("Conifer - 7 m: its stem's diameter is not given, so its girth is not known - give it to measure removing it (5.2)", bill.NotMeasured);

        // The site cleared where its topsoil comes off - the floor's 80 m² and the strips' 11.16 outside it, as the topsoil stripped.
        Assert.Equal("Site clearance; clear site of all vegetation and other growth and dispose off site; where the topsoil is stripped for the work, including 1 tree under 500mm girth and 1 shrub",
            Item(bill, "5.4.1.1").Description);
        Assert.Equal((91.0, "m2"), (Item(bill, "5.4.1.1").Quantity, Item(bill, "5.4.1.1").Unit));
        Assert.Equal(Item(bill, "5.5.2.1").Quantity, Item(bill, "5.4.1.1").Quantity);

        // The stages' edges: 1,500 and 3,000 are in the lower; over 3,000 by 1,500 at a time.
        Assert.Equal(("5.2.1.1", "500mm to 1,500mm"), BillOfQuantities.TreeGirth(1500));
        Assert.Equal(("5.2.2.1", "1,500mm to 3,000mm"), BillOfQuantities.TreeGirth(3000));
        Assert.Equal(("5.2.3.1", "3,000mm to 4,500mm"), BillOfQuantities.TreeGirth(3000.5));
        Assert.Equal(("5.2.3.1", "3,000mm to 4,500mm"), BillOfQuantities.TreeGirth(4500));

        // No topsoil to strip: the growth's clearance is not measured, and said so.
        document.ProjectInformation.TopsoilDepth = 0;
        bill = BillOfQuantities.Of(document);
        Assert.DoesNotContain(Items(bill), item => item.Rule.StartsWith("5.4", StringComparison.Ordinal));
        Assert.Contains(bill.NotMeasured, note => note.StartsWith("Site clearance: trees and stumps under 500mm girth, shrubs and hedges are taken down", StringComparison.Ordinal));
        Assert.Equal(1, Item(bill, "5.2.2.1").Quantity);
    }

    [Fact]
    public void WhatBoredPilesBringUpIsTakenOffSite()
    {
        // Ten piles of 600 diameter, 15 m long: each its section, π 0.3², by its length - 4.241 m³ - 42.4 m³ in all. One kept is not this work's.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0];
        var piles = Enumerable.Range(0, 10).Select(i => new Pile { LevelId = ground.Id, Location = new Point2D(i * 3000, 0), Diameter = 600, Length = 15000 }).ToList();
        foreach (var pile in piles) document.Add(pile);
        document.Add(new Pile { LevelId = ground.Id, Location = new Point2D(0, 9000), Diameter = 600, Length = 15000, PhaseCreated = DesignPhase.Existing });

        var item = Item(BillOfQuantities.Of(document), "7.10.1");
        Assert.Equal("Disposal of excavated materials; off site; from bored piles", item.Description);
        Assert.Equal((42.0, "m3"), (item.Quantity, item.Unit));
        Assert.Equal(piles.Select(pile => pile.Id).OrderBy(id => id), item.From.OrderBy(id => id));
    }
}
