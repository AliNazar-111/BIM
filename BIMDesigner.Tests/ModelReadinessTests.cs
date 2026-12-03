using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Mep;

namespace BIMDesigner.Tests;

/// <summary>How ready a model's data is to be handed on, in five domains (round 185): only what the model holds is counted, and what is missing is named.</summary>
public class ModelReadinessTests
{
    private static ReadinessCheck Named(ReadinessReport report, string name) => report.Checks.Single(check => check.Name == name);

    [Fact]
    public void ANewProjectIsMarkedOnlyForWhereItIsAndWhoItIsFor()
    {
        var document = BimDocument.CreateDefault();
        var report = ModelReadiness.Of(document);

        // Untitled, unnumbered, no client, no address; not yet placed on the earth.
        var identity = Named(report, "Project named, numbered, its client and address");
        Assert.Equal((0, 4), (identity.Ready, identity.Of));
        Assert.Equal(new[] { "its name", "its number", "its client", "its address" }, identity.Missing);
        Assert.Equal(0, Named(report, "Placed on the earth").Ready);

        // Nothing else is there to check: no domain but the first counted, and so the whole is the first.
        Assert.All(report.Checks.Where(check => check.Domain != ModelReadiness.Where), check => Assert.Equal(0, check.Of));
        Assert.Null(report.ShareOf(ModelReadiness.Structure));
        Assert.Equal(0, report.Overall, 9);

        // Named, numbered, for a client, at an address: half of where it is, and so half overall.
        (document.ProjectInformation.Name, document.ProjectInformation.Number, document.ProjectInformation.Client, document.ProjectInformation.Address) = ("Mill House", "P-104", "A Client", "1 High Street");
        report = ModelReadiness.Of(document);
        Assert.Equal(4, Named(report, "Project named, numbered, its client and address").Ready);
        Assert.Equal(0.5, report.Overall, 9);
    }

    [Fact]
    public void ASteelFramesJointsAreCountedAndItsTypesClassified()
    {
        var (document, _, _) = SteelJointsTests.Frame(false);
        var joints = Named(ModelReadiness.Of(document), "Steel beams' ends and columns' feet with their joints");

        // Four beams framing into columns at both ends, four columns on pads: twelve joints, none yet given.
        Assert.Equal((0, 12), (joints.Ready, joints.Of));
        Assert.Contains("Beam B1's start", joints.Missing);
        Assert.Equal(8, joints.Elements.Count);

        var model = AnalyticalModel.Of(document);
        SteelJoints.Apply(SteelJoints.Fit(document, StructuralAnalysis.Run(document, model, StructuralLoading.Of(document, model))));
        var report = ModelReadiness.Of(document);
        Assert.Equal((12, 12), (Named(report, "Steel beams' ends and columns' feet with their joints").Ready, Named(report, "Steel beams' ends and columns' feet with their joints").Of));
        Assert.Equal(1, report.ShareOf(ModelReadiness.Structure)!.Value, 9);

        // The library's column and beam types come classified; a type of the project's own, not, until it is given a code.
        var classified = Named(report, "Types in use classified");
        Assert.True(classified.Of >= 2);
        var own = Beams.TypeOf(document, document.All<Beam>().First()).Duplicate("UB of our own");
        own.ClassificationCode = string.Empty;
        document.AddType(own);
        document.All<Beam>().First().TypeId = own.Id;
        var after = Named(ModelReadiness.Of(document), "Types in use classified");
        Assert.Contains("UB of our own (1 used)", after.Missing);
        Assert.Equal(classified.Of + 1, after.Of);
    }

    [Fact]
    public void TheEnclosureServicesAndDataAreCountedByWhatIsInTheModel()
    {
        var document = BimDocument.CreateDefault();
        var level = document.Levels[0].Id;
        var wallType = document.TypesOf<WallType>().First(type => type.Name == "Exterior - Brick on Block 330mm");
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(8000, 0), TypeId = wallType.Id, LevelId = level, UnconnectedHeight = 3000 };
        document.Add(wall);
        var door = new Door { TypeId = document.TypesOf<DoorType>().First(type => type.Name == "Front Door - 1000 x 2100").Id, LevelId = level, HostWallId = wall.Id, DistanceAlongWall = 2000 };
        document.Add(door);

        // The wall's and the door's types say their ratings; the door has no mark.
        var report = ModelReadiness.Of(document);
        Assert.Equal((2, 2), (Named(report, "Types of the enclosure saying their fire rating").Ready, Named(report, "Types of the enclosure saying their fire rating").Of));
        Assert.Equal((0, 1), (Named(report, "Doors and windows marked").Ready, Named(report, "Doors and windows marked").Of));

        // A wall type whose rating is cleared is missing it, the walls of it to go to.
        wallType.FireRating = string.Empty;
        var rating = Named(ModelReadiness.Of(document), "Types of the enclosure saying their fire rating");
        Assert.Equal(new[] { "Exterior - Brick on Block 330mm (1 used)" }, rating.Missing);
        Assert.Same(wall, rating.Elements.Single());

        // A pipe in no system; a room with no number; a fitting of a type of the project's own, made of nothing said.
        var pipe = new Pipe { Kind = SystemKind.ColdWater, LevelId = level, Start = new Point2D(0, 1000), End = new Point2D(3000, 1000) };
        document.Add(pipe);
        document.Add(new Room { LevelId = level, Location = new Point2D(4000, 3000), Name = "Office" });
        var plain = new ComponentType("Plinth of our own", BuiltInCategory.Furniture, ComponentForm.Table, 900, 600, 750);
        document.AddType(plain);
        document.Add(new Component { TypeId = plain.Id, TypeKind = plain.Kind, LevelId = level, Location = new Point2D(2000, 2000) });
        report = ModelReadiness.Of(document);
        Assert.Equal((0, 1), (Named(report, "Pipes and ducts in a named system").Ready, Named(report, "Pipes and ducts in a named system").Of));
        Assert.Equal(new[] { "Office" }, Named(report, "Rooms named and numbered").Missing);
        Assert.Equal(new[] { "Plinth of our own (1 used)" }, Named(report, "Fittings, furniture and equipment saying what they are made of").Missing);

        // Put right: a system for the pipe, a number for the room, what the plinth is made of, a mark on the door.
        var system = new MepSystem { Kind = SystemKind.ColdWater, Name = "CW 1" };
        document.Add(system);
        pipe.SystemId = system.Id;
        document.All<Room>().Single().Number = "G01";
        plain.MadeOf = "Oak";
        door.Mark = "D1";
        report = ModelReadiness.Of(document);
        foreach (var name in new[] { "Pipes and ducts in a named system", "Rooms named and numbered", "Fittings, furniture and equipment saying what they are made of", "Doors and windows marked" })
            Assert.Equal(Named(report, name).Of, Named(report, name).Ready);
    }
}
