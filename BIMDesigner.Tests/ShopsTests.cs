using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// Shops and shopping centres (round 171): a shopping centre, a mall, a supermarket read as shop and commercial, purpose group 4 - not as
/// assembly by its "centre"; the other new building types each in its group; and the library's shop fittings, drawn.
/// </summary>
[Collection("Wpf")]
public class ShopsTests
{
    [Theory]
    [InlineData("Shopping centre", PurposeGroup.ShopAndCommercial)]
    [InlineData("Shopping mall", PurposeGroup.ShopAndCommercial)]
    [InlineData("Supermarket", PurposeGroup.ShopAndCommercial)]
    [InlineData("Shopping arcade", PurposeGroup.ShopAndCommercial)]
    [InlineData("Cafe", PurposeGroup.ShopAndCommercial)]
    [InlineData("Bank", PurposeGroup.Office)]
    [InlineData("Gym", PurposeGroup.AssemblyAndRecreation)]
    [InlineData("Cinema", PurposeGroup.AssemblyAndRecreation)]
    [InlineData("Place of worship", PurposeGroup.AssemblyAndRecreation)]
    [InlineData("Sports centre", PurposeGroup.AssemblyAndRecreation)]
    public void EachBuildingTypeIsReadInItsPurposeGroup(string buildingType, PurposeGroup group)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = buildingType;
        Assert.Equal(group, HorizontalEscape.Purpose(document));
    }

    [Fact]
    public void TheLibraryHasAShopsFittingsDrawn()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().Single(each => each.Name == name);

        // Shelving in the aisles and against the walls, a display table: shapes the library has already.
        Assert.Equal(ComponentForm.Shelving, Type("Shelving - Gondola 1250 x 900, 1800 High").Form);
        Assert.True(Type("Shelving - Wall Bay 1000 x 500, 2100 High").AgainstWall);
        Assert.Equal(ComponentForm.Table, Type("Table - Display 1500 x 900").Form);

        // A checkout: its desk 900 high, the conveyor on its customer's side - its front - and the till's screen over the desk.
        var checkout = ComponentModel.Parts(Type("Checkout - 1800 x 900")).ToList();
        Assert.Contains(checkout, part => part.Finish == ComponentModel.PartFinish.Dark && part.Top == 900 && part.Front == 450);
        Assert.Contains(checkout, part => part.Finish == ComponentModel.PartFinish.Dark && part.Bottom == 900 && part.Top == 1250);

        // A clothes rail: its rail across the top, between its uprights.
        var rail = ComponentModel.Parts(Type("Clothes Rail - 1500 x 500")).ToList();
        Assert.Contains(rail, part => part.Finish == ComponentModel.PartFinish.Metal && part.Top == 1600 && part.To - part.From == 1500);

        // A cash machine: its screen and keypad on its face, lettered ATM on plan.
        var atm = Type("Cash Machine - Through Wall");
        Assert.Equal(2, ComponentModel.Parts(atm).Count(part => part.Finish == ComponentModel.PartFinish.Dark && part.Front == atm.Depth / 2));
        Assert.Equal("ATM", ComponentModel.PlanLabel(atm));
    }

    [Fact]
    public void AShoppingCentresStaffAreLookedAfterToo()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Shopping centre";
        Assert.True(Workplace.Applies(document));
    }
}
