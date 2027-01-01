using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Geometry;

namespace BIMDesigner.Tests;

/// <summary>
/// The Warnings window quicker on a big storey (round 264): what the escape walk, the doors' rules and the rooms' outlines need is worked out
/// once while the model does not change - each room's grid, each door's sides, the storey's wall bands - so each check gives the same answer
/// whether it is asked inside one drawing or on its own.
/// </summary>
public class StoreyChecksKeptTests
{
    private const string Partition = "Interior - Partition 125mm";

    private static Wall Wall(BimDocument document, double x0, double y0, double x1, double y1, string type = Partition)
    {
        var wall = new Wall { Start = new Point2D(x0, y0), End = new Point2D(x1, y1), TypeId = document.TypesOf<WallType>().First(each => each.Name == type).Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        return wall;
    }

    private static Door Door(BimDocument document, Wall wall, double along, string type = "Fire Door FD30S - 900 x 2100")
    {
        var door = new Door { HostWallId = wall.Id, DistanceAlongWall = along, LevelId = document.Levels[0].Id, TypeId = document.TypesOf<DoorType>().First(each => each.Name == type).Id };
        document.Add(door);
        return door;
    }

    /// <summary>
    /// An office storey 24 m by 10 m: a corridor 2 m wide along its south side with a door out at each end, four offices 6 m by 8 m north of
    /// it each with a door into it, and an opening 2 m square through the floor of the second.
    /// </summary>
    internal static (BimDocument Document, List<Room> Offices, Room Corridor, List<Door> OfficeDoors) Storey()
    {
        var document = BimDocument.CreateDefault();
        document.ProjectInformation.BuildingType = "Office";
        const string brick = "Exterior - Brick on Block 330mm";
        Wall(document, 0, 0, 24000, 0, brick);
        var east = Wall(document, 24000, 0, 24000, 10000, brick);
        Wall(document, 24000, 10000, 0, 10000, brick);
        var west = Wall(document, 0, 10000, 0, 0, brick);
        var corridorWall = Wall(document, 0, 2000, 24000, 2000);
        foreach (var x in new[] { 6000.0, 12000, 18000 }) Wall(document, x, 2000, x, 10000);

        var exterior = document.TypesOf<DoorType>().First(each => each.Function == DoorFunction.Exterior).Name;
        Door(document, west, 9000, exterior);
        Door(document, east, 1000, exterior);
        var officeDoors = new[] { 3000.0, 9000, 15000, 21000 }.Select(along => Door(document, corridorWall, along)).ToList();

        var level = document.Levels[0].Id;
        var corridor = new Room { LevelId = level, Location = new Point2D(12000, 1000), Name = "Corridor", Number = "0" };
        document.Add(corridor);
        var offices = Enumerable.Range(0, 4).Select(k => new Room { LevelId = level, Location = new Point2D(3000 + k * 6000, 6000), Name = "Office", Number = $"{k + 1}" }).ToList();
        foreach (var office in offices) document.Add(office);

        var floor = new Floor { LevelId = level, TypeId = document.TypesOf<FloorType>().First(each => each.Name == "Floor - Screed on Slab 250mm").Id };
        floor.SetBoundary(new[] { new Point2D(0, 0), new Point2D(24000, 0), new Point2D(24000, 10000), new Point2D(0, 10000) });
        floor.SetHoles(new[] { new[] { new Point2D(8000, 5000), new Point2D(10000, 5000), new Point2D(10000, 7000), new Point2D(8000, 7000) } });
        document.Add(floor);
        return (document, offices, corridor, officeDoors);
    }

    /// <summary>Every answer the storey's checks give, in order: the regulations listed, each room's escape and circulation, each door's way, nib and problems.</summary>
    internal static List<string> Answers(BimDocument document)
    {
        var standard = document.ProjectInformation.ClearanceStandard;
        var answers = Warnings.Regulations(document).Select(warning => $"{warning.Heading}|{warning.Said}").ToList();
        foreach (var room in document.All<Room>())
            answers.Add($"{room.Number}|{HorizontalEscape.Verdict(document, room)}|{Circulation.Verdict(document, room)}|{room.GetBoundary(document).Area:0.###}");
        foreach (var door in document.All<Door>())
        {
            var type = document.FindType<DoorType>(door.TypeId)!;
            var way = EscapeRoutes.Way(document, door);
            answers.Add($"{way?.From.Number}>{way?.Into?.Number}|{Doors.Nib(document, door, type):0.###}|{Doors.Nib(document, door, type, following: true):0.###}|"
                        + string.Join(";", Doors.Problems(document, door, standard).Select(problem => problem.Rule)));
        }

        return answers;
    }

    [Fact]
    public void AStoreysChecksAnswerTheSameKeptOrNot()
    {
        var (document, offices, corridor, officeDoors) = Storey();

        // Each office walked out through its door into the corridor.
        foreach (var (office, door) in offices.Zip(officeDoors))
            Assert.Equal<(Room, Room?)?>((office, corridor), EscapeRoutes.Way(document, door));
        Assert.Single(HorizontalEscape.Openings(document, document.Levels[0].Id));

        // Asked on its own, each check works out all it needs afresh; inside one drawing, once and kept. The same answers, in the same order -
        // and some of them warnings, so it is not nothing matched with nothing.
        var alone = Answers(document);
        List<string> kept;
        using (ModelCache.Begin(document)) kept = Answers(document);
        Assert.Equal(alone, kept);
        Assert.NotEmpty(Warnings.Regulations(document));

        // A door moved between one drawing and the next: the next sees it where it now is - nothing kept past the drawing.
        officeDoors[0].DistanceAlongWall = 5000;
        List<string> moved;
        using (ModelCache.Begin(document)) moved = Answers(document);
        Assert.NotEqual(kept, moved);
        Assert.Equal(Answers(document), moved);
    }

    [Fact]
    public void AWallReturningBesideADoorIsFoundAtItsLastStepAndNotBeyond()
    {
        // A partition 8 m long; a 900 door's centre 1000 along it, its latch - hung the usual way - at 1450. A partition crossing it further
        // along: its near face 1000 past the latch, its centre 62.5 further.
        var document = BimDocument.CreateDefault();
        var host = Wall(document, 0, 0, 8000, 0);
        var door = Door(document, host, 1000, "Single - 900 x 2100");
        var type = document.FindType<DoorType>(door.TypeId)!;
        Assert.Equal(1450, door.DistanceAlongWall + type.Width / 2);
        var across = Wall(document, 1450 + 1000 + 62.5, -2000, 1450 + 1000 + 62.5, 2000);

        // The nib is stepped 5 at a time out to 1000: the last step reaches the face - kept or not.
        Assert.Equal(1000, Doors.Nib(document, door, type));
        using (ModelCache.Begin(document)) Assert.Equal(1000, Doors.Nib(document, door, type));

        // 5 further off, past the last step: none returns within 1 m.
        across.Start = new Point2D(across.Start.X + 5, across.Start.Y);
        across.End = new Point2D(across.End.X + 5, across.End.Y);
        Assert.Null(Doors.Nib(document, door, type));
        using (ModelCache.Begin(document)) Assert.Null(Doors.Nib(document, door, type));

        // A wall alongside, 300 off the door's face and running past it, is not one that returns: not a nib.
        Wall(document, 0, 300, 8000, 300);
        Wall(document, 0, -300, 8000, -300);
        using (ModelCache.Begin(document)) Assert.Null(Doors.Nib(document, door, type));

        // Brought back to 1000, found again over them.
        across.Start = new Point2D(across.Start.X - 5, across.Start.Y);
        across.End = new Point2D(across.End.X - 5, across.End.Y);
        using (ModelCache.Begin(document)) Assert.Equal(1000, Doors.Nib(document, door, type));
    }
}
