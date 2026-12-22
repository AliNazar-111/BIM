using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Tests;

/// <summary>
/// What is beyond a room's walls, floor and ceiling (round 249). A floor was judged by its middle alone, and over a partition between two rooms below it was
/// taken as over a space nobody heats - its heat lost there; and a top storey's walls ran up to the next level drawn, with nothing on it. A wall whose middle
/// meets a partition was always right, its outline split there: held to it here.
/// </summary>
[Collection("Wpf")]
public class HeatLossBeyondTests
{
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public HeatLossBeyondTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    private void Say(BimDocument document)
    {
        foreach (var room in HeatLoss.EverySurface(document)!.Rooms)
        {
            _output.WriteLine($"{room.Name}: {room.Area:0.00} m2, {room.Volume:0.00} m3, {string.Join("; ", room.Notes)}; {string.Join(" | ", room.Room.GetBoundary(document).Polygon.Select(p => $"{p.X:0},{p.Y:0}"))}");
            foreach (var line in room.Lines) _output.WriteLine($"    {line.What} {line.Area:0.00} {line.Path} next {line.Next}");
        }
    }

    internal static WallType Outside(BimDocument document) => document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior);

    internal static WallType Partition(BimDocument document) => document.TypesOf<WallType>().First(type => type.Name == "Interior - Partition 125mm");

    internal static Wall Put(BimDocument document, WallType type, Guid level, double x1, double y1, double x2, double y2, double height = 3000)
    {
        var wall = new Wall { Start = new Point2D(x1, y1), End = new Point2D(x2, y2), TypeId = type.Id, LevelId = level, UnconnectedHeight = height };
        document.Add(wall);
        return wall;
    }

    /// <summary>Four outside walls round a clear space of these sizes, its corner at the origin, on a level, with a floor under them.</summary>
    internal static void Shell(BimDocument document, Guid level, double length, double depth)
    {
        var outside = Outside(document);
        var half = outside.Structure.TotalWidth / 2;
        var corners = new[] { new Point2D(-half, -half), new Point2D(length + half, -half), new Point2D(length + half, depth + half), new Point2D(-half, depth + half) };
        for (var i = 0; i < 4; i++) Put(document, outside, level, corners[i].X, corners[i].Y, corners[(i + 1) % 4].X, corners[(i + 1) % 4].Y);
        var floor = new Floor { LevelId = level, TypeId = document.TypesOf<FloorType>().First(type => type.Name == "Floor - Screed on Slab 250mm").Id };
        floor.SetBoundary(corners);
        document.Add(floor);
    }

    internal static Roof Flat(BimDocument document, Guid level, double length, double depth, double over)
    {
        var half = Outside(document).Structure.TotalWidth / 2;
        var roof = new Roof { LevelId = level, TypeId = document.TypesOf<RoofType>().First(type => type.Name.Contains("Flat")).Id, HeightOffset = over };
        roof.SetBoundary(new[] { new Point2D(-half, -half), new Point2D(length + half, -half), new Point2D(length + half, depth + half), new Point2D(-half, depth + half) });
        document.Add(roof);
        return roof;
    }

    internal static Room Name(BimDocument document, Guid level, double x, double y, string name, string dwelling = "")
    {
        var room = new Room { LevelId = level, Location = new Point2D(x, y), Name = name, Number = $"{document.All<Room>().Count() + 1}", Dwelling = dwelling };
        document.Add(room);
        return room;
    }

    [Fact]
    public void AWallWhoseMiddleMeetsAPartitionBeyondFacesTheRoomsEitherSideOfIt()
    {
        // A living room 8 m long, and behind it a kitchen and a study 3937.5 mm wide with a partition of 125 mm between them - right at its back wall's middle.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        Shell(document, ground, 8000, 8125);
        var partition = Partition(document);
        var half = Outside(document).Structure.TotalWidth / 2;
        Put(document, partition, ground, -half, 4062.5, 8000 + half, 4062.5);
        Put(document, partition, ground, 4000, 4062.5, 4000, 8125 + half);
        Flat(document, ground, 8000, 8125, 3000);
        var living = Name(document, ground, 4000, 2000, "Living Room");
        Name(document, ground, 2000, 6000, "Kitchen");
        Name(document, ground, 6000, 6000, "Study");

        // All three kept at 21 °C: nothing passes between them.
        Say(document);
        var loss = HeatLoss.Surveyed(document)!;
        Assert.All(loss.Rooms, room => Assert.DoesNotContain(room.Lines, line => line.What.Contains("not heated", StringComparison.Ordinal)));
        Assert.DoesNotContain(loss.Of(living)!.Lines, line => line.Path != HeatPath.Outside && line.Kind == HeatSurface.Wall);
    }

    [Fact]
    public void AFloorWhoseMiddleIsOverAPartitionBelowIsOverTheRoomsEitherSideOfIt()
    {
        // A bedroom over the whole of a kitchen and a living room, its middle right over the partition between them.
        var document = BimDocument.CreateDefault();
        var (ground, first) = (document.Levels[0].Id, document.Levels[1].Id);
        Shell(document, ground, 8000, 5000);
        Shell(document, first, 8000, 5000);
        var half = Outside(document).Structure.TotalWidth / 2;
        Put(document, Partition(document), ground, 4000, -half, 4000, 5000 + half);
        Flat(document, first, 8000, 5000, 3000);
        Name(document, ground, 2000, 2500, "Kitchen");
        Name(document, ground, 6000, 2500, "Living Room");
        var bedroom = Name(document, first, 4000, 2500, "Bedroom");

        Say(document);
        var loss = HeatLoss.Surveyed(document)!;
        Assert.DoesNotContain(loss.Of(bedroom)!.Lines, line => line.Kind == HeatSurface.Floor);
    }

    [Fact]
    public void AWallUnderTheRoofIsAsHighAsItsRoomThoughALevelIsDrawnAbove()
    {
        // A bungalow of one room 4 m by 3 m, its flat roof 2.4 m over the floor, in a project with a First Floor level at 3 m that nothing is on.
        var document = BimDocument.CreateDefault();
        var ground = document.Levels[0].Id;
        Shell(document, ground, 4000, 3000);
        var roof = Flat(document, ground, 4000, 3000, 2400);
        var room = Name(document, ground, 2000, 1500, "Studio");
        Say(document);
        var height = (roof.GetBottomElevation(document) - document.Levels[0].Elevation) / 1000;
        Assert.InRange(height, 1.9, 2.41);
        Assert.Equal(14 * height, HeatLoss.Surveyed(document)!.Of(room)!.Lines.Where(line => line.Kind == HeatSurface.Wall).Sum(line => line.Area), 2);
    }
}
