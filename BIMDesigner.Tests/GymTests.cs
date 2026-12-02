using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Tests;

/// <summary>
/// Gyms and floors loaded by their use (round 173): each room's imposed load by BS EN 1991-1-1 and its UK National Annex's Table NA.3 - a gym's
/// 5.0, a shop's 4.0, a restaurant's 2.0, storage by its height - where only homes' 1.5 and offices' 2.5 were known; and a gym's equipment, drawn.
/// </summary>
[Collection("Wpf")]
public class GymTests
{
    /// <summary>A floor 10 m square on a storey, a room on it of a name, the project of a building type: what the floor is loaded with.</summary>
    private static (double Load, string Said) Loaded(string buildingType, string room, int storey = 1, bool seats = false)
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = buildingType;
        var level = document.Levels.OrderBy(each => each.Elevation).ElementAt(storey);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 10000), new Point2D(0, 10000) };
        foreach (var i in Enumerable.Range(0, 4))
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = document.TypesOf<WallType>().First(each => each.Name == "Exterior - Brick on Block 330mm").Id, LevelId = level.Id, UnconnectedHeight = 3000 });
        var floor = new Floor { LevelId = level.Id, TypeId = document.TypesOf<FloorType>().First().Id };
        floor.SetBoundary(corners);
        document.Add(floor);
        document.Add(new Room { LevelId = level.Id, Location = new Point2D(5000, 5000), Name = room });
        if (seats)
        {
            var seat = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.AudienceSeat);
            document.Add(new Component { TypeId = seat.Id, TypeKind = seat.Kind, LevelId = level.Id, Location = new Point2D(5000, 3000) });
        }

        return StructuralLoading.FloorImposed(document, floor);
    }

    [Theory]
    [InlineData("House", "Living Room", 1.5, "A1")]
    [InlineData("Office", "Open Office", 2.5, "B1")]
    [InlineData("Gym", "Gym Floor", 5.0, "C41")]
    [InlineData("Sports centre", "Dance Studio", 5.0, "C41")]
    [InlineData("Shop", "Sales Area", 4.0, "D1")]
    [InlineData("Restaurant", "Dining Room", 2.0, "C11")]
    [InlineData("School", "Classroom", 3.0, "C13")]
    [InlineData("Place of worship", "Church", 5.0, "C51")]
    [InlineData("Theatre", "Stage", 7.5, "C52")]
    [InlineData("Museum", "Gallery", 4.0, "C35")]
    [InlineData("Hotel", "Bedroom", 2.0, "A3")]
    [InlineData("Shop", "Corridor", 4.0, "C33")]
    [InlineData("Office", "Corridor", 3.0, "C31")]
    [InlineData("Sports centre", "Room", 5.0, "C51")]
    [InlineData("Office", "Room", 2.5, "B1")]
    public void AFloorIsLoadedByItsRoomsUse(string building, string room, double load, string category)
    {
        var (found, said) = Loaded(building, room);
        Assert.Equal(load, found, 3);
        Assert.Contains(category, said);
    }

    [Fact]
    public void FixedSeatsStorageAndAGroundFloorOfficeHaveTheirOwn()
    {
        // An auditorium with seats: C21's 4.0. Storage: 2.4 for each metre of its storey, 3 m - 7.2. An office on the ground floor: B2's 3.0.
        Assert.Equal((4.0, true), (Loaded("Theatre", "Hall", seats: true).Load, Loaded("Theatre", "Hall", seats: true).Said.Contains("C21")));
        var stored = Loaded("Warehouse", "Storage");
        Assert.Equal(2.4 * 3.0, stored.Load, 3);
        Assert.Contains("E1", stored.Said);
        Assert.Equal(3.0, Loaded("Office", "Office", storey: 0).Load, 3);
        Assert.Contains("B2", Loaded("Office", "Office", storey: 0).Said);
    }

    [Fact]
    public void TheLibraryHasAGymsEquipmentDrawn()
    {
        var document = BimDocument.CreateDefault();
        ComponentType Type(string name) => document.TypesOf<ComponentType>().Single(each => each.Name == name);

        // A treadmill: its belt on its deck, its console across its front at its top.
        var treadmill = Type("Treadmill - 900 x 2000");
        Assert.Contains(ComponentModel.Parts(treadmill), part => part.Finish == ComponentModel.PartFinish.Dark && part.Top == 1500 && part.Front == 1000);
        // A bike and a rower: a flywheel each, a disc facing forward.
        Assert.Contains(ComponentModel.Parts(Type("Exercise Bike - 600 x 1200")), part => part.Shape == ComponentModel.PartShape.Facing);
        Assert.Contains(ComponentModel.Parts(Type("Rowing Machine - 600 x 2400")), part => part.Shape == ComponentModel.PartShape.Facing);
        // A weight bench: the bar across its rack.
        Assert.Contains(ComponentModel.Parts(Type("Weight Bench and Rack - 1200 x 1800")), part => part.Finish == ComponentModel.PartFinish.Dark && part.To - part.From == 1200);
        Assert.Equal(2, ComponentModel.Parts(Type("Dumbbell Rack - 1500 x 600")).Count(part => part.Finish == ComponentModel.PartFinish.Dark));
        Assert.All(new[] { "Treadmill - 900 x 2000", "Exercise Bike - 600 x 1200", "Rowing Machine - 600 x 2400", "Weight Bench and Rack - 1200 x 1800", "Dumbbell Rack - 1500 x 600" },
            name => Assert.Equal(BuiltInCategory.Furniture, Type(name).Kind));
    }
}
