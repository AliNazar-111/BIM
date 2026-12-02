using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// Restaurants and cafes (round 172): a commercial kitchen's fittings and a restaurant's booth, drawn; a grease separator on the drains of a
/// commercial hot food kitchen (Approved Document H 2.21); and a basin for washing hands apart from the food sinks (Regulation (EC) No
/// 852/2004, Annex II, Chapter I 4).
/// </summary>
[Collection("Wpf")]
public class RestaurantTests
{
    private static Component Put(BimDocument document, string type, double x, double y, double rotation = 0)
    {
        var family = document.TypesOf<ComponentType>().First(each => each.Name == type);
        var piece = new Component { TypeId = family.Id, TypeKind = family.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(x, y), Rotation = rotation, Elevation = family.DefaultElevation };
        document.Add(piece);
        return piece;
    }

    private static Wall Wall(BimDocument document, double ax, double ay, double bx, double by, string type = "Exterior - Brick on Block 330mm")
    {
        var wall = new Wall { Start = new Point2D(ax, ay), End = new Point2D(bx, by), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    /// <summary>A restaurant's kitchen 8 m by 5 m, its walls round it, a room called Kitchen in it.</summary>
    private static (BimDocument Document, Room Kitchen) Kitchen(string buildingType = "Restaurant")
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = buildingType;
        var corners = new[] { (0.0, -2500.0), (8000.0, -2500.0), (8000.0, 2500.0), (0.0, 2500.0) };
        for (var i = 0; i < 4; i++) Wall(document, corners[i].Item1, corners[i].Item2, corners[(i + 1) % 4].Item1, corners[(i + 1) % 4].Item2);
        var room = new Room { LevelId = document.Levels[0].Id, Location = new Point2D(4000, 0), Name = "Kitchen" };
        document.Add(room);
        return (document, room);
    }

    private static IEnumerable<string> Said(BimDocument document, Element element) =>
        FoodPremises.Problems(document).Where(problem => problem.Element == element).Select(problem => problem.Said);

    [Fact]
    public void TheLibraryHasACommercialKitchenAndABooth()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().Single(each => each.Name == name);

        // A range 900 deep: its hob over its top less its rim, 820 deep - it threw, 60% of its depth past a home's 520 cap; a home's 600 deep cooker's is 520 as before.
        var range = Type("Commercial Range - 6 Burner, Oven 900 x 900");
        Assert.True(FoodPremises.Commercial(range));
        Assert.Equal(820, ComponentModel.Hob(range).Panel.Front - ComponentModel.Hob(range).Panel.Back, 3);
        Assert.NotEmpty(ComponentModel.Parts(range));
        var home = Type("Oven and Hob - 600");
        Assert.Equal(520, ComponentModel.Hob(home).Panel.Front - ComponentModel.Hob(home).Panel.Back, 3);
        Assert.Equal(2, ComponentModel.Parts(Type("Fryer - Twin Tank 800 x 900")).Count(part => part.Finish == ComponentModel.PartFinish.Dark));
        Assert.Contains(ComponentModel.Parts(Type("Combination Oven - 10 Grid on Stand 930 x 800")), part => part.Finish == ComponentModel.PartFinish.Glass);
        Assert.Equal(4, ComponentModel.Parts(Type("Prep Table - Stainless 1800 x 700")).Count(part => part.Finish == ComponentModel.PartFinish.Metal && part.Top >= 860));
        Assert.Equal(2000, Type("Extract Canopy - Wall 2400 x 1200").DefaultElevation);
        Assert.Equal(ComponentForm.Sink, Type("Sink - Stainless Double Bowl 1500 x 700").Form);
        Assert.Equal(ComponentForm.Dishwasher, Type("Dishwasher - Pass Through Hood 700 x 750").Form);
        Assert.Contains(ComponentModel.Parts(Type("Cold Room - Walk-in 2400 x 2400")), part => part.Finish == ComponentModel.PartFinish.Metal && part.Front == 1200);
        Assert.Equal("GS", ComponentModel.PlanLabel(Type("Grease Separator - Below Ground NS 2")));
        Assert.Equal(ComponentForm.GreaseSeparator, Type("Grease Trap - Under Sink 40 l").Form);

        // A booth: its two benches' backs up to its full height, its table between at 750.
        var booth = ComponentModel.Parts(Type("Booth - Banquette 1200 x 1800")).ToList();
        Assert.Equal(2, booth.Count(part => part.Top == 1100));
        Assert.Contains(booth, part => part.Top == 750 && part.Bottom == 720);
        Assert.Equal(ComponentForm.Table, Type("Table - Bistro 700 x 700").Form);
    }

    [Fact]
    public void AFoodBusinessIsKnownByItsTypeOrItsCooking()
    {
        Assert.True(FoodPremises.Business(Kitchen("Restaurant").Document));
        Assert.True(FoodPremises.Business(Kitchen("Cafe").Document));
        Assert.True(FoodPremises.Business(Kitchen("Hotel").Document));
        var (office, _) = Kitchen("Office");
        Assert.False(FoodPremises.Business(office));
        Put(office, "Fryer - Twin Tank 800 x 900", 2000, 2000);
        Assert.True(FoodPremises.Business(office));
        Assert.False(FoodPremises.Business(Kitchen("House").Document));
    }

    [Fact]
    public void AKitchenHasABasinForHandsApartFromItsSinks()
    {
        var (document, room) = Kitchen();
        Put(document, "Sink - Stainless Double Bowl 1500 x 700", 1500, 2000);
        Put(document, "Grease Trap - Under Sink 40 l", 1500, 1900);
        Assert.Contains(Said(document, room), said => said.Contains("no basin for washing hands") && said.Contains("852/2004") && said.Contains("Chapter I 4"));
        Put(document, "Basin - Hand Rinse 400", 7600, 0, 270);
        Assert.Empty(Said(document, room));
    }

    [Fact]
    public void ACommercialKitchensSinkHasAGreaseSeparatorUnderItOrInTheModel()
    {
        // No drain drawn: none anywhere - said of the sink and the dishwasher.
        var (document, _) = Kitchen();
        Put(document, "Basin - Hand Rinse 400", 7600, 0, 270);
        var sink = Put(document, "Sink - Stainless Double Bowl 1500 x 700", 1500, 2000);
        var dishwasher = Put(document, "Dishwasher - Pass Through Hood 700 x 750", 6000, 2000);
        Assert.Contains(Said(document, sink), said => said.Contains("there is none in the model") && said.Contains("(2.21)"));
        Assert.Contains(Said(document, dishwasher), said => said.Contains("(2.21)"));

        // A grease trap under the sink: the sink met; the dishwasher's drain not drawn, the trap in the model is taken for it.
        Put(document, "Grease Trap - Under Sink 40 l", 1500, 1900);
        Assert.Empty(Said(document, sink));
        Assert.Empty(Said(document, dishwasher));

        // An office's tea point is no hot food kitchen.
        var (office, _) = Kitchen("Office");
        var teaSink = Put(office, "Sink Unit - 1000", 1500, 2000);
        Assert.Empty(Said(office, teaSink));
    }

    [Fact]
    public void ADrainFromTheKitchenRunsPastTheSeparator()
    {
        // The sink's drain drawn to the sewer: a separator 3 m off it is not on it; one beside the drain is.
        var (document, _) = Kitchen();
        Put(document, "Basin - Hand Rinse 400", 7600, 0, 270);
        var sink = Put(document, "Sink - Stainless Double Bowl 1500 x 700", 1500, 2000);
        var outfall = Put(document, "Outfall - Foul Sewer", 20000, 2000);
        outfall.Elevation = 0;
        var (foul, refusal) = MepSystems.Make(document, SystemKind.Foul, new[] { outfall, sink });
        Assert.True(foul is not null, refusal);
        document.Add(foul!);
        var waste = Connectors.Placed(document, sink).First(placed => placed.Connector.Kind == SystemKind.Foul).At;
        var type = document.TypesOf<PipeType>().First(each => each.Material == PipeMaterial.PvcU);
        document.Add(new Pipe
        {
            TypeId = type.Id, LevelId = document.Levels[0].Id, Start = new Point2D(waste.X, waste.Y), End = new Point2D(20000, 2000), StartOffset = waste.Z, EndOffset = -600,
            Diameter = PipeSizes.Of(PipeMaterial.PvcU).First(size => size.Inside == 100).Outside, Kind = SystemKind.Foul, SystemId = foul!.Id
        });
        Assert.Contains(PipeNetworks.Trace(document, foul).FirstPipe.Keys, fitting => fitting == sink);

        var separator = Put(document, "Grease Separator - Below Ground NS 2", 12000, 5000);
        Assert.Contains(Said(document, sink), said => said.Contains("drains to the outfall past no grease separator"));
        separator.Location = new Point2D(12000, 2300);
        Assert.Empty(Said(document, sink));
    }
}
