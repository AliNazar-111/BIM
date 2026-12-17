using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// Offices and banks (round 174): an office's outdoor air supplied mechanically at 10 l/s a person or 1 l/s a square metre, the more
/// (Approved Document F Volume 2 1.32); an office's and a bank's fittings drawn; a bank's counters as Approved Document M Volume 2 asks of
/// any reception point.
/// </summary>
[Collection("Wpf")]
public class OfficesAndBanksTests
{
    private static Component Put(BimDocument document, string type, double x, double y)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    /// <summary>A room 10 m by 6 m, its walls round it, in a building of a type.</summary>
    private static (BimDocument Document, Room Room) Room(string buildingType, string name)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = buildingType;
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 6000), new Point2D(0, 6000) };
        foreach (var i in Enumerable.Range(0, 4))
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = document.TypesOf<WallType>().First(each => each.Name == "Interior - Partition 125mm").Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        var room = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(5000, 3000), Name = name };
        document.Add(room);
        return (document, room);
    }

    [Fact]
    public void AnOfficesRoomSuppliedMechanicallyHasItsOutdoorAir()
    {
        // Eight desks and a diffuser rated 80 l/s: 10 l/s a person, 80, against 1 l/s a square metre, 59 - met.
        var (document, room) = Room("Office", "Open Office");
        for (var i = 0; i < 8; i++) Put(document, "Desk - Workstation 1600 x 800", 1500 + 2000 * (i % 4), 1500 + 3000 * (i / 4));
        Put(document, "Supply Diffuser - Square 600, 80 l/s", 5000, 3000);
        string Said() => WindowRules.Verdict(document, room) ?? string.Empty;
        Assert.DoesNotContain("(1.32)", Said());

        // Twelve people in it, as its occupant count says: 120 l/s asked.
        room.OccupantCount = 12;
        Assert.Contains("its supply terminals give 80 l/s of outdoor air for 12 people", Said());
        Assert.Contains("Approved Document F Volume 2 (1.32)", Said());
        Assert.Contains("120 l/s", Said());

        // A second diffuser: 160 l/s, met.
        Put(document, "Supply Diffuser - Square 600, 80 l/s", 7000, 3000);
        Assert.DoesNotContain("(1.32)", Said());

        // Supplied by nothing - ventilated naturally - it is not judged here.
        var (natural, open) = Room("Office", "Open Office");
        open.OccupantCount = 12;
        Assert.DoesNotContain("(1.32)", WindowRules.Verdict(natural, open) ?? string.Empty);
    }

    [Fact]
    public void ABanksCountersAreAskedALoweredPart()
    {
        // A bank's teller counter alone: no section 1500 wide, 760 high at most, with a knee recess - Approved Document M Volume 2 (3.6e) asks a
        // reception point one. Its lowered counter beside it: met.
        var (document, room) = Room("Bank", "Banking Hall");
        Assert.Equal(PurposeGroup.Office, HorizontalEscape.Purpose(document));
        Put(document, "Bank Counter - Teller 2400 at 1050", 3000, 5000);
        Assert.Contains("(3.6e)", Facilities.Verdict(document, room) ?? string.Empty);
        Put(document, "Bank Counter - Lowered 1500 at 760, Knee Recess", 6000, 5000);
        Assert.DoesNotContain("(3.6e)", Facilities.Verdict(document, room) ?? string.Empty);
    }

    [Fact]
    public void TheLibraryHasAnOfficesAndABanksFittingsDrawn()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().Single(each => each.Name == name);
        Assert.Equal(ComponentForm.Desk, Type("Desk - Workstation 1600 x 800").Form);
        Assert.Equal(ComponentForm.Table, Type("Table - Meeting 3600 x 1200").Form);
        Assert.Equal(ComponentForm.Drawers, Type("Filing Cabinet - 4 Drawer 470 x 620").Form);
        Assert.Equal(80, Type("Supply Diffuser - Square 600, 80 l/s").RatedAirflow);
        Assert.Equal(500, Type("Bank Counter - Lowered 1500 at 760, Knee Recess").KneeRecess);
        Assert.Contains(ComponentModel.Parts(Type("Copier - Multifunction 620 x 700")), part => part.Finish == ComponentModel.PartFinish.Dark && part.Top == 1200);
        Assert.Contains(ComponentModel.Parts(Type("Server Rack - 42U 600 x 1000")), part => part.Finish == ComponentModel.PartFinish.Dark && part.Front == 500);
        Assert.Contains(ComponentModel.Parts(Type("Safe - Floor 600 x 600")), part => part.Finish == ComponentModel.PartFinish.Metal);
        Assert.Equal(2, ComponentModel.Parts(Type("Queue Barrier - Post and Belt 2000")).Count(part => part.Finish == ComponentModel.PartFinish.Metal && part.Top == 1000));
    }
}
