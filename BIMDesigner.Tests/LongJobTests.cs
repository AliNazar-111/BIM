using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using BIMDesigner.Core;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Coordination;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Views;
using BIMDesigner.Infrastructure.Interoperability;
using BIMDesigner.UI;
using Window = System.Windows.Window;

namespace BIMDesigner.Tests;

/// <summary>
/// Long jobs - an IFC export, a clash run - saying how far along they are and stopped part-way where asked, with nothing half
/// written left behind; and the small window they are done under, the main window drawing meanwhile.
/// </summary>
[Collection("Wpf")]
public class LongJobTests
{
    private static string Folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"long-jobs-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        return folder;
    }

    [Fact]
    public void AnIfcExportSaysHowFarAlongItIsInOrderAndLeavesNoTemporaryFile()
    {
        var folder = Folder();
        try
        {
            foreach (var (name, save) in new (string, Action<BimDocument, string, IfcExportOptions>)[]
                     {
                         ("ifc4.ifc", (document, path, options) => IfcExport.Save(document, path, options)),
                         ("ifc2x3.ifc", (document, path, options) => Ifc2x3Export.Save(document, path, options))
                     })
            {
                var steps = new List<(string Doing, double Share)>();
                var path = Path.Combine(folder, name);
                save(ConstructionTests.House(), path, new IfcExportOptions { Progress = (doing, share) => steps.Add((doing, share)) });

                Assert.True(File.Exists(path));
                Assert.Equal([name], Directory.GetFiles(folder, name.Replace(".ifc", "*")).Select(Path.GetFileName));
                Assert.Equal(("Walls", 0.05), steps[0]);
                Assert.Equal(("Writing the file", 0.95), steps[^1]);
                Assert.True(steps.Count >= 10, string.Join(", ", steps));
                for (var i = 1; i < steps.Count; i++) Assert.True(steps[i].Share > steps[i - 1].Share, $"{steps[i - 1]} then {steps[i]}");
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AnIfcExportStoppedPartWayWritesNothingAndLeavesWhatWasThereAlone()
    {
        var folder = Folder();
        try
        {
            foreach (var (name, save) in new (string, Action<BimDocument, string, IfcExportOptions>)[]
                     {
                         ("ifc4.ifc", (document, path, options) => IfcExport.Save(document, path, options)),
                         ("ifc2x3.ifc", (document, path, options) => Ifc2x3Export.Save(document, path, options))
                     })
            {
                var path = Path.Combine(folder, name);

                // Stopped before it began: nothing.
                using (var stopped = new CancellationTokenSource())
                {
                    stopped.Cancel();
                    Assert.ThrowsAny<OperationCanceledException>(() => save(ConstructionTests.House(), path, new IfcExportOptions { Cancel = stopped.Token }));
                }

                Assert.Empty(Directory.GetFiles(folder));

                // A file there from before, and an export stopped once it has written the floors: the file from before as it was.
                File.WriteAllText(path, "the export before");
                using var stop = new CancellationTokenSource();
                var steps = new List<string>();
                Assert.ThrowsAny<OperationCanceledException>(() => save(ConstructionTests.House(), path, new IfcExportOptions
                {
                    Cancel = stop.Token,
                    Progress = (doing, _) =>
                    {
                        steps.Add(doing);
                        if (doing.StartsWith("Floors")) stop.Cancel();
                    }
                }));
                Assert.Equal(2, steps.Count);
                Assert.Equal("Walls", steps[0]);
                Assert.StartsWith("Floors", steps[1]);
                Assert.Equal("the export before", File.ReadAllText(path));
                Assert.Equal([name], Directory.GetFiles(folder).Select(Path.GetFileName));
                File.Delete(path);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AnIfcFileThatCannotBePutInPlaceLeavesNoTemporaryFile()
    {
        var folder = Folder();
        try
        {
            // Where it is going is a folder: written beside it, then not put there - the error said, nothing left over.
            var path = Path.Combine(folder, "taken.ifc");
            Directory.CreateDirectory(path);
            // Refused as access, or as a clash of names: either way said as the file not written.
            var four = Assert.ThrowsAny<Exception>(() => IfcExport.Save(ConstructionTests.House(), path));
            Assert.True(four is IOException or UnauthorizedAccessException, four.ToString());
            Assert.Empty(Directory.GetFiles(folder));
            var two = Assert.ThrowsAny<Exception>(() => Ifc2x3Export.Save(ConstructionTests.House(), path));
            Assert.True(two is IOException or UnauthorizedAccessException, two.ToString());
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>The house with its desk pushed 60 mm into the front wall, and a test of furniture through walls.</summary>
    private static (BimDocument Document, ClashTest Test) Clashing()
    {
        var document = BimDocument.CreateDefault();
        var wall = new Wall
        {
            Start = new Point2D(0, 0), End = new Point2D(6000, 0), LevelId = document.Levels[0].Id, UnconnectedHeight = 2700,
            TypeId = document.TypesOf<WallType>().First(type => type.Function == WallFunction.Exterior && type.Log is null).Id
        };
        document.Add(wall);
        var type = document.TypesOf<ComponentType>().Single(type => type.Name.StartsWith("Desk - 1500"));
        var desk = new Component { TypeId = type.Id, TypeKind = type.Kind, LevelId = wall.LevelId, Location = new Point2D(3000, 2000) };
        document.Add(desk);
        var meshes = ModelMeshBuilder.Build(document);
        var face = ModelMeshBuilder.Bounds(meshes.Where(mesh => mesh.ElementId == wall.Id || mesh.OwnerId == wall.Id))!.Value.Min.Y;
        var back = ModelMeshBuilder.Bounds(meshes.Where(mesh => mesh.ElementId == desk.Id || mesh.OwnerId == desk.Id))!.Value.Max.Y;
        desk.Location = new Point2D(desk.Location.X, desk.Location.Y + (face - back) + 60);

        var test = new ClashTest { Name = "test", Kind = ClashKind.Hard, Tolerance = 10 };
        test.SelectionA.Add(BuiltInCategory.Furniture);
        test.SelectionB.Add(BuiltInCategory.Walls);
        return (document, test);
    }

    [Fact]
    public void AClashRunSearchedApartFromBeingRecordedFindsWhatItDidAndStoppedRecordsNothing()
    {
        var now = new DateTime(2026, 12, 10);

        // Searched, then recorded: as run at once.
        var (once, onceTest) = Clashing();
        var whole = Assert.Single(ClashDetective.Run(once, onceTest, now));
        var (apart, apartTest) = Clashing();
        var found = ClashDetective.Search(apart, apartTest);
        Assert.Empty(apartTest.Results);
        Assert.Null(apartTest.LastRun);
        var recorded = Assert.Single(ClashDetective.Record(apart, apartTest, now, found));
        Assert.Equal((whole.Distance, whole.Description, whole.Name), (recorded.Distance, recorded.Description, recorded.Name));
        Assert.Equal(now, apartTest.LastRun);

        // Run again, stopped: an OperationCanceledException, and what was recorded as it was.
        recorded.Status = ClashStatus.Reviewed;
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => ClashDetective.Search(apart, apartTest, cancel: stop.Token));
        Assert.Equal(ClashStatus.Reviewed, Assert.Single(apartTest.Results).Status);
        Assert.Equal(now, apartTest.LastRun);
    }

    // The busy window is the UI's own: reached as the window reaches it.
    private static readonly Type BusyType = typeof(MainWindow).Assembly.GetType("BIMDesigner.UI.Busy")!;

    private static T Run<T>(Window? owner, Func<BusyWork, T> job, bool stoppable = false)
    {
        var run = BusyType.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(method => method is { Name: "Run", IsGenericMethodDefinition: true })
            .MakeGenericMethod(typeof(T));
        try
        {
            return (T)run.Invoke(null, [owner, "A long job", "Working it out", job, stoppable])!;
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    private static void OnUiThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                if (Application.Current is null) new App().InitializeComponent();
                action();
            }
            catch (Exception exception) { failure = exception; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) throw new Exception("The window failed on the UI thread.", failure);
    }

    /// <summary>A window on screen, loaded, for a long job to be done over.</summary>
    private static Window Shown()
    {
        var window = new Window { Width = 320, Height = 200, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = 40, Top = 40 };
        window.Show();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (!window.IsLoaded && clock.Elapsed < TimeSpan.FromSeconds(10))
        {
            var frame = new DispatcherFrame();
            window.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => frame.Continue = false);
            Dispatcher.PushFrame(frame);
        }

        Assert.True(window.IsLoaded);
        return window;
    }

    [Fact]
    public void AJobWithNoWindowOnScreenIsDoneWhereItIsAskedAndWhatGoesWrongIsThrownAsItWent()
    {
        var here = Environment.CurrentManagedThreadId;
        Assert.Equal(here, Run(null, _ => Environment.CurrentManagedThreadId));

        var thrown = Assert.Throws<InvalidOperationException>(() => Run<int>(null, _ => throw new InvalidOperationException("the disc is full")));
        Assert.Equal("the disc is full", thrown.Message);
    }

    [Fact]
    public void ALongJobIsDoneOffTheWindowsThreadInTheProjectsUnitsUnderASmallWindowThatGoesWhenItIsDone()
    {
        OnUiThread(() =>
        {
            var owner = Shown();
            try
            {
                var here = Environment.CurrentManagedThreadId;
                using (Units.Use(UnitSystem.Imperial))
                {
                    var (thread, units, busy, said) = Run(owner, work =>
                    {
                        work.Say("Half way", 0.5);
                        Thread.Sleep(700);

                        // The small window up over the main one meanwhile, saying where the job has got to.
                        var (shown, text) = owner.Dispatcher.Invoke(() =>
                        {
                            var window = owner.OwnedWindows.Cast<Window>().SingleOrDefault(each => each.GetType().Name == "BusyWindow");
                            return (window is { IsVisible: true }, window is null ? string.Empty : Texts(window));
                        });
                        return (Environment.CurrentManagedThreadId, Units.System, shown, text);
                    });

                    Assert.NotEqual(here, thread);
                    Assert.Equal(UnitSystem.Imperial, units);
                    Assert.True(busy);
                    Assert.Contains("Half way", said);
                }

                // Gone once the job is done; a job done within a moment shows none.
                Assert.Empty(owner.OwnedWindows);
                Assert.Equal(7, Run(owner, _ => 7));
                Assert.Empty(owner.OwnedWindows);

                // What goes wrong off the window's thread is thrown here, as it went wrong.
                var thrown = Assert.Throws<IOException>(() => Run<int>(owner, _ =>
                {
                    Thread.Sleep(600);
                    throw new IOException("the disc is full");
                }));
                Assert.Equal("the disc is full", thrown.Message);
                Assert.Empty(owner.OwnedWindows);
            }
            finally
            {
                // Hidden, not closed: the first window on the application's thread is its main one, and closing that ends it for the tests after.
                owner.Hide();
            }
        });
    }

    [Fact]
    public void ClosingTheSmallWindowStopsAStoppableJobAndOnlyThat()
    {
        OnUiThread(() =>
        {
            var owner = Shown();
            try
            {
                // Closed part-way: stopped, the job told so and ending where it has got to.
                Assert.ThrowsAny<OperationCanceledException>(() => Run(owner, work =>
                {
                    Thread.Sleep(600);
                    owner.Dispatcher.Invoke(() => owner.OwnedWindows.Cast<Window>().Single(each => each.GetType().Name == "BusyWindow").Close());
                    Assert.True(work.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(5)));
                    work.StopIfAsked();
                    return 0;
                }, stoppable: true));
                Assert.Empty(owner.OwnedWindows);

                // One that cannot be stopped is not stopped by it: the window stays until the job is done.
                var (stopped, stillThere) = Run(owner, work =>
                {
                    Thread.Sleep(600);
                    var there = owner.Dispatcher.Invoke(() =>
                    {
                        var window = owner.OwnedWindows.Cast<Window>().Single(each => each.GetType().Name == "BusyWindow");
                        window.Close();
                        return window.IsVisible;
                    });
                    return (work.Token.WaitHandle.WaitOne(TimeSpan.FromMilliseconds(200)), there);
                });
                Assert.False(stopped);
                Assert.True(stillThere);
                Assert.Empty(owner.OwnedWindows);
            }
            finally
            {
                // Hidden, not closed: the first window on the application's thread is its main one, and closing that ends it for the tests after.
                owner.Hide();
            }
        });
    }

    /// <summary>Every piece of text in a window, as shown.</summary>
    private static string Texts(DependencyObject root)
    {
        var texts = new List<string>();
        void Walk(DependencyObject node)
        {
            if (node is System.Windows.Controls.TextBlock { Text: { Length: > 0 } text }) texts.Add(text);
            foreach (var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>()) Walk(child);
        }

        Walk(root);
        return string.Join(" | ", texts);
    }
}
