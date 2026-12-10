using System.Text.Json.Nodes;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Infrastructure.Collaboration;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// What a project file keeps and what opening one says: a figure set to nought kept as nought, a
/// footing built plain keeping its bars, shutters taken off keeping their finish; a file from a newer
/// build noticed - its fields named, the save warned, the central model refused - and what could not
/// be brought back said; an older project's types given their codes; "NaN" not taken as a number.
/// </summary>
public class FileSafetyTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"filesafety-{Guid.NewGuid():N}");

    public FileSafetyTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    private static BimDocument Reopened(BimDocument document) => ProjectFile.FromJson(ProjectFile.ToJson(document));

    [Fact]
    public void AFamilysFigureSetToNoughtComesBackAsNought()
    {
        // Saved only when more than nought, a WC asked to flush nothing came back flushing 6 litres,
        // and a hob with no gas its library's 11 kW.
        var document = BimDocument.CreateDefault();
        var wc = document.TypesOf<ComponentType>().First(type => type.Form == ComponentForm.Toilet);
        var gas = document.TypesOf<ComponentType>().First(type => type.GasInput > 0);
        var light = document.TypesOf<ComponentType>().First(type => type.Lumens > 0);
        wc.FlushVolume = 0;
        wc.PartFlushVolume = 0;
        gas.GasInput = 0;
        light.Lumens = 0;

        var again = Reopened(document);

        Assert.Equal(0, again.FindType<ComponentType>(wc.Id)!.FlushVolume);
        Assert.Equal(0, again.FindType<ComponentType>(wc.Id)!.PartFlushVolume);
        Assert.Equal(0, again.FindType<ComponentType>(gas.Id)!.GasInput);
        Assert.Equal(0, again.FindType<ComponentType>(light.Id)!.Lumens);

        // One set to something still comes back as it was.
        wc.FlushVolume = 4.5;
        Assert.Equal(4.5, Reopened(document).FindType<ComponentType>(wc.Id)!.FlushVolume);
    }

    [Fact]
    public void AFootingBuiltPlainKeepsItsBars()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 };
        document.Add(wall);
        var strip = new FootingType("Strip", FootingKind.Strip) { Width = 600, Thickness = 225 };
        document.AddType(strip);
        var footing = new WallFooting { WallId = wall.Id, LevelId = document.Levels[0].Id, TypeId = strip.Id, Depth = 1000, Reinforced = false, Bars = "4 H16" };
        document.Add(footing);

        var plain = Reopened(document).Find<WallFooting>(footing.Id)!;
        Assert.False(plain.Reinforced);
        Assert.Equal("4 H16", plain.Bars);

        footing.Reinforced = true;
        var reinforced = Reopened(document).Find<WallFooting>(footing.Id)!;
        Assert.True(reinforced.Reinforced);
        Assert.Equal("4 H16", reinforced.Bars);

        // A file from before format 4 said plain by having no bars, and still opens so.
        var older = ProjectFile.ToJson(document).Replace($"\"formatVersion\": {ProjectFile.CurrentFormatVersion}", "\"formatVersion\": 3");
        var node = JsonNode.Parse(older)!;
        node["wallFootings"]![0]!["bars"] = null;
        node["wallFootings"]![0]!.AsObject().Remove("reinforced");
        var opened = ProjectFile.FromJson(node.ToJsonString()).Find<WallFooting>(footing.Id)!;
        Assert.False(opened.Reinforced);
        Assert.Equal("3 H12", opened.Bars);
    }

    [Fact]
    public void ShuttersTakenOffKeepTheirFinish()
    {
        var document = BimDocument.CreateDefault();
        var window = document.TypesOf<WindowType>().First();
        window.Shutters = WindowShutters.None;
        window.ShutterFinish = "Painted Sage Green";

        Assert.Equal("Painted Sage Green", Reopened(document).FindType<WindowType>(window.Id)!.ShutterFinish);
    }

    [Fact]
    public void AFileIsWrittenInFormatFourAndOpensWithNothingToSay()
    {
        var document = BimDocument.CreateDefault();
        var json = ProjectFile.ToJson(document);
        Assert.Equal(4, ProjectFile.CurrentFormatVersion);
        Assert.Contains("\"formatVersion\": 4", json);

        var again = ProjectFile.FromJson(json);
        Assert.Empty(again.OpenNotes);
        Assert.Empty(again.NewerFields);
        Assert.Empty(ProjectFile.UnknownFields(json));
    }

    [Fact]
    public void AFieldThisBuildDoesNotKnowIsNamedAsItOpens()
    {
        // An older build read what it did not know as not there, and saving dropped it without a word.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000 });
        var node = JsonNode.Parse(ProjectFile.ToJson(document))!;
        node["walls"]![0]!["glazingRatio"] = 0.4;
        node["spaceFrames"] = new JsonArray();

        var opened = ProjectFile.FromJson(node.ToJsonString());

        Assert.Equal(new[] { "spaceFrames", "walls[].glazingRatio" }, opened.NewerFields);
        Assert.Single(opened.Walls);
    }

    [Fact]
    public void WhatCouldNotBeBroughtBackIsSaid()
    {
        var document = BimDocument.CreateDefault();
        var chair = document.TypesOf<ComponentType>().First(type => type.Kind == BuiltInCategory.Furniture);
        document.Add(new Component { TypeId = chair.Id, TypeKind = chair.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(1000, 1000) });
        document.Add(new Component { TypeId = chair.Id, TypeKind = chair.Kind, LevelId = document.Levels[0].Id, Location = new Point2D(2000, 1000) });
        var node = JsonNode.Parse(ProjectFile.ToJson(document))!;

        // Their family gone from the file: dropped as it opened, without a word, before.
        foreach (var each in node["components"]!.AsArray()) each!["typeId"] = Guid.NewGuid().ToString();
        var opened = ProjectFile.FromJson(node.ToJsonString());

        var note = Assert.Single(opened.OpenNotes);
        Assert.StartsWith("2 components could not be placed", note);
        Assert.EndsWith("were left out", note);
    }

    [Fact]
    public void AnOlderProjectsTypesGetTheirCodesButAFormatFourOnesKeepWhatWasLeft()
    {
        var document = BimDocument.CreateDefault();
        var wall = document.TypesOf<WallType>().First(type => type.ClassificationCode.Length > 0);
        var code = wall.ClassificationCode;
        wall.ClassificationCode = string.Empty;
        var json = ProjectFile.ToJson(document);

        // Saved before codes were given, a type had none: opened, it gets one as a new project's would.
        var older = ProjectFile.FromJson(json.Replace("\"formatVersion\": 4", "\"formatVersion\": 3"));
        Assert.Equal(code, older.FindType<WallType>(wall.Id)!.ClassificationCode);

        // From format 4 on, a code left empty was left so.
        Assert.Equal(string.Empty, ProjectFile.FromJson(json).FindType<WallType>(wall.Id)!.ClassificationCode);
    }

    [Fact]
    public void NotANumberIsNotTakenAsOneAndCannotStopASave()
    {
        foreach (var text in new[] { "NaN", "Infinity", "-Infinity", "1e400", "NaN mm" })
            Assert.False(Units.TryParseLength(text, out _), text);
        Assert.False(Units.TryParseArea("NaN", out _));
        Assert.False(Units.TryParseFall("NaN", out _));
        Assert.False(ParameterFormatter.TryParse(ParameterDataType.Number, "NaN", out _));
        Assert.False(ParameterFormatter.TryParse(ParameterDataType.Angle, "Infinity", out _));
        Assert.True(Units.TryParseLength("2400", out var length));
        Assert.Equal(2400, length);

        // And one that got in another way is written, not a save failed with the work in it.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, BaseOffset = double.NaN };
        document.Add(wall);
        var path = Path.Combine(_folder, "nan.bimx");
        ProjectFile.Save(document, path);
        Assert.Single(ProjectFile.Load(path, false).Walls);
    }

    [Fact]
    public void ACentralModelFromANewerBuildIsNotSynchronised()
    {
        // Merged here, the fields this build does not know would be missing from what was sent,
        // and so taken out of the central model.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Mark = "W1" });
        var central = Path.Combine(_folder, "central.bimx");
        WorkshareSession.Enable(document, central);
        var ann = WorkshareSession.CreateLocal(central, "ann", Path.Combine(_folder, "ann"));

        var node = JsonNode.Parse(File.ReadAllText(central))!;
        node["walls"]![0]!["glazingRatio"] = 0.4;
        File.WriteAllText(central, node.ToJsonString());
        var before = File.ReadAllText(central);

        ann.Document.Walls.Single().Mark = "W1a";
        var refused = Assert.Throws<ProjectFileException>(() => ann.Synchronize("mark", relinquish: false));
        Assert.Contains("newer version", refused.Message);
        Assert.Contains("walls[].glazingRatio", refused.Message);
        Assert.Equal(before, File.ReadAllText(central));
        Assert.Throws<ProjectFileException>(() => ann.ReloadLatest());

        // And a new copy of it is not made either.
        Assert.Throws<ProjectFileException>(() => WorkshareSession.CreateLocal(central, "bob", Path.Combine(_folder, "bob")));
    }
    [Fact]
    public void ABorrowWithTheCentralOutOfReachIsRefusedNotMadeAgainEmpty()
    {
        // The lock made the central's folder again where it had gone, read a registry with nothing
        // borrowed by anyone in it, and let the edit through.
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First();
        document.Add(new Wall { Start = new Point2D(0, 0), End = new Point2D(6000, 0), TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Mark = "W1" });
        var share = Path.Combine(_folder, "share");
        Directory.CreateDirectory(share);
        var central = Path.Combine(share, "central.bimx");
        WorkshareSession.Enable(document, central);
        var ann = WorkshareSession.CreateLocal(central, "ann", Path.Combine(_folder, "ann"));

        Directory.Move(share, share + "-away");
        ann.Document.Walls.Single().Mark = "W1a";
        var refused = Assert.Throws<IOException>(() => ann.Borrow());
        Assert.Contains("cannot be reached", refused.Message);
        Assert.False(Directory.Exists(share));

        // Back in reach, it is borrowed as ever.
        Directory.Move(share + "-away", share);
        Assert.Null(ann.Borrow());
        Assert.Equal("ann", ShareRegistry.Read(central).Owners.Values.Single());
    }
}
