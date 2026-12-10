using System.Diagnostics;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Collaboration;
using BIMDesigner.Infrastructure.Serialization;

namespace BIMDesigner.Tests;

/// <summary>
/// Worksharing when something goes wrong, round 222: a lock held past the edit's wait, a sharing record damaged, a synchronise
/// whose local copy cannot be saved, an edit that cannot all be taken back, and an element that cannot be drawn off the window's
/// thread - each said, none leaving the model or the central other than it says.
/// </summary>
[Collection("Wpf")]
public class WorksharingFailureTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"share-fail-{Guid.NewGuid():N}");

    public WorksharingFailureTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch (IOException) { }
    }

    /// <summary>A central model of four walls round a 10 by 8 m box; its file.</summary>
    private string Central()
    {
        var document = BimDocument.CreateDefault();
        var type = document.TypesOf<WallType>().First(each => each.Function == WallFunction.Exterior);
        var corners = new[] { new Point2D(0, 0), new Point2D(10000, 0), new Point2D(10000, 8000), new Point2D(0, 8000) };
        for (var i = 0; i < 4; i++)
            document.Add(new Wall { Start = corners[i], End = corners[(i + 1) % 4], TypeId = type.Id, LevelId = document.Levels[0].Id, UnconnectedHeight = 3000, Mark = $"W{i + 1}" });
        var central = Path.Combine(_folder, "office.bimx");
        WorkshareSession.Enable(document, central);
        return central;
    }

    private (WorkshareSession Session, UndoStack History) Person(string central, string user)
    {
        var session = WorkshareSession.CreateLocal(central, user, Path.Combine(_folder, user));
        var history = new UndoStack();
        history.Hold = _ => (null, session.Borrow());
        return (session, history);
    }

    private static Wall Wall(BimDocument document, string mark) => document.Walls.Single(wall => wall.Mark == mark);

    private static IUndoableCommand Move(WorkshareSession session, string mark, double by) =>
        new MoveElementsCommand(new Element[] { Wall(session.Document, mark) }, new Vector2D(0, by), "Move", session.Document);

    [Fact]
    public void AnEditWaitingOnSomeoneElsesSynchroniseIsTakenBackAfterThreeSecondsNotFifteen()
    {
        var central = Central();
        var (ann, history) = Person(central, "ann");

        // Someone synchronising holds the lock beside the central the whole time.
        var clock = Stopwatch.StartNew();
        using (ShareRegistry.Lock(central))
        {
            var failed = Assert.Throws<EditFailedException>(() => history.Execute(Move(ann, "W1", -500)));
            clock.Stop();
            Assert.Contains("Someone else is synchronising", failed.InnerException!.Message);
            Assert.True(failed.TakenBack);
        }

        Assert.InRange(clock.Elapsed.TotalSeconds, 2.9, 10);
        Assert.Equal(0, Wall(ann.Document, "W1").Start.Y);
        Assert.False(history.CanUndo);
        Assert.False(history.IsModified);
        Assert.Empty(ShareRegistry.Read(central).Owners);

        // The lock let go: the same edit borrows.
        history.Execute(Move(ann, "W1", -500));
        Assert.Equal("ann", ShareRegistry.Read(central).Owners[Wall(ann.Document, "W1").Id]);
    }

    [Fact]
    public void ADamagedSharingRecordIsSaidAndNeverTakenForANewEmptyOne()
    {
        var central = Central();
        var (ann, history) = Person(central, "ann");
        history.Execute(Move(ann, "W1", -500));
        var (bob, bobHistory) = Person(central, "bob");

        // The record half written by a file-syncing program: Bob's edit, synchronising and reading it each say so.
        var record = Path.Combine(ShareRegistry.FolderOf(central), "registry.json");
        File.WriteAllText(record, "{ \"Version\": 2, \"Owners\": { \"");
        var centralBefore = File.ReadAllText(central);

        var said = Assert.Throws<IOException>(() => ShareRegistry.Read(central));
        Assert.Contains("sharing record cannot be read", said.Message);
        Assert.Contains("registry.json", said.Message);
        var failed = Assert.Throws<EditFailedException>(() => bobHistory.Execute(Move(bob, "W1", 300)));
        Assert.IsType<IOException>(failed.InnerException);
        Assert.Equal(0, Wall(bob.Document, "W1").Start.Y);
        Assert.Throws<IOException>(() => bob.Synchronize("north wall", relinquish: true));
        Assert.Throws<IOException>(() => ann.Synchronize("south wall", relinquish: true));

        // Nothing written over it, nor to the central: Ann's borrowing is not given away by a record made again empty.
        Assert.Equal("{ \"Version\": 2, \"Owners\": { \"", File.ReadAllText(record));
        Assert.Equal(centralBefore, File.ReadAllText(central));
    }

    [Fact]
    public void ARecordWithAListLeftOutIsReadAsEmptyThere()
    {
        var central = Central();
        File.WriteAllText(Path.Combine(ShareRegistry.FolderOf(central), "registry.json"), "{ \"Version\": 4, \"Owners\": null, \"History\": null }");
        var registry = ShareRegistry.Read(central);
        Assert.Equal(4, registry.Version);
        Assert.Empty(registry.Owners);
        Assert.Empty(registry.History);
        Assert.Null(registry.OwnerOf(Guid.NewGuid(), "Shared Levels and Grids"));
    }

    [Fact]
    public void ASynchroniseWhoseLocalCopyCannotBeSavedTakesNothingOfTheOthersOutNextTime()
    {
        var central = Central();
        var (ann, annHistory) = Person(central, "ann");
        var (bob, bobHistory) = Person(central, "bob");

        // Bob moves the north wall and sends it.
        bobHistory.Execute(Move(bob, "W3", 400));
        bob.Synchronize("north wall", relinquish: true);

        // Ann moves the south wall; her local copy is held open by something else as she synchronises.
        annHistory.Execute(Move(ann, "W1", -500));
        using (new FileStream(ann.LocalPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var failed = Assert.ThrowsAny<Exception>(() => ann.Synchronize("south wall", relinquish: true));
            Assert.True(failed is IOException or UnauthorizedAccessException, failed.ToString());
        }

        // What she sent is in the central, with Bob's; her copy in memory still the old one beside her old base.
        var between = ProjectFile.Load(central);
        Assert.Equal((-500.0, 8400.0), (Wall(between, "W1").Start.Y, Wall(between, "W3").Start.Y));
        Assert.Equal(8000, Wall(ann.Document, "W3").Start.Y, 6);

        // Synchronising again sends nothing that takes Bob's north wall back to where her copy had it.
        ann.Synchronize("south wall, again", relinquish: true);
        var after = ProjectFile.Load(central);
        Assert.Equal((-500.0, 8400.0), (Wall(after, "W1").Start.Y, Wall(after, "W3").Start.Y));
        Assert.Equal((-500.0, 8400.0), (Wall(ann.Document, "W1").Start.Y, Wall(ann.Document, "W3").Start.Y));
    }

    /// <summary>An edit whose own undo goes wrong: it can be neither done nor taken back.</summary>
    private sealed class Stuck(Wall wall) : IUndoableCommand
    {
        public string Name => "Stuck Move";

        public void Redo()
        {
            wall.Start = new Point2D(wall.Start.X, wall.Start.Y - 100);
            throw new InvalidOperationException("the wall would not go");
        }

        public void Undo() => throw new InvalidOperationException("the wall would not come back");
    }

    [Fact]
    public void AnEditThatCannotAllBeTakenBackIsSaidSoAndLeavesTheProjectChanged()
    {
        var document = BimDocument.CreateDefault();
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(5000, 0), LevelId = document.Levels[0].Id };
        document.Add(wall);
        var history = new UndoStack();
        history.MarkClean();

        var failed = Assert.Throws<EditFailedException>(() => history.Execute(new Stuck(wall)));
        Assert.False(failed.TakenBack);
        Assert.Equal("the wall would not come back", failed.NotTakenBack!.Message);
        Assert.True(history.IsModified);
        Assert.False(history.CanUndo);
        Assert.Equal("Stuck Move could not be done, and what it had begun could not all be taken back: the model may be left part changed. Look over what it touched, "
                     + "or open the last saved copy. (the wall would not go; then, taking it back: the wall would not come back)", UI.ErrorReporting.Said(failed));

        // One that was taken back is said as before.
        var plain = new EditFailedException("Move", new InvalidOperationException("no room"));
        Assert.True(plain.TakenBack);
        Assert.StartsWith("Move could not be done, so what it had begun has been taken back: the model is as it was before it.", UI.ErrorReporting.Said(plain));
    }

    [Fact]
    public void AnElementThatCannotBeDrawnOffTheWindowsThreadIsLeftOutNotTheWholeRun()
    {
        var wall = new Wall { Start = new Point2D(0, 0), End = new Point2D(5000, 0) };
        void Throwing(Element element, Exception exception) => throw new InvalidOperationException("the window belongs to another thread");
        DrawFailures.Failed += Throwing;
        try
        {
            var drawn = Task.Run(() => (Bad: DrawFailures.Guard(wall, () => throw new ArgumentException("no shape")), Good: DrawFailures.Guard(wall, () => { }))).Result;
            Assert.Equal((false, true), drawn);
        }
        finally
        {
            DrawFailures.Failed -= Throwing;
        }
    }
}
