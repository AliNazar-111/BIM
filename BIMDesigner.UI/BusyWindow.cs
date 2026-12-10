using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BIMDesigner.UI;

/// <summary>What a long job says as it goes, and whether it has been asked to stop.</summary>
public sealed class BusyWork
{
    private readonly Action<string, double?> _said;

    internal BusyWork(CancellationToken token, Action<string, double?> said) => (Token, _said) = (token, said);

    /// <summary>A job nobody watches: nothing said, never stopped.</summary>
    internal static BusyWork Unwatched => new(CancellationToken.None, (_, _) => { });

    /// <summary>Set once Stop is pressed.</summary>
    public CancellationToken Token { get; }

    /// <summary>What it is doing now, and how far along it is - nought to one - where it knows.</summary>
    public void Say(string doing, double? share = null) => _said(doing, share);

    /// <summary>Stops here - an OperationCanceledException - where Stop has been pressed.</summary>
    public void StopIfAsked() => Token.ThrowIfCancellationRequested();
}

/// <summary>
/// A long job - an export, a save, a synchronise, a clash run, a video - done while a small window says what it is doing and how
/// far along it is, with Stop where it can be stopped part-way. The main window takes no input meanwhile, so the model is not
/// changed under the job; a job done within a moment shows no window at all.
/// </summary>
internal static class Busy
{
    /// <summary>How long a job is given before its window is shown.</summary>
    private static readonly TimeSpan Moment = TimeSpan.FromMilliseconds(400);

    [ThreadStatic]
    private static int _working;

    /// <summary>
    /// Whether a long job is under way from this thread's windows: what is done on a timer meanwhile - a recovery copy, a look at the
    /// central model or the links - waits for it, the model being read off the window's thread.
    /// </summary>
    public static bool Working => _working > 0;

    /// <summary>Whether the window can be shown over: one on screen, on this thread. Not, the job is simply done here - as in the tests.</summary>
    private static bool Shown(Window? owner) =>
        owner is { IsLoaded: true, IsVisible: true } && owner.Dispatcher.CheckAccess() && Application.Current is not null;

    /// <summary>
    /// The job done off the window's thread - the window goes on drawing - and what it gives back. Stopped, it throws
    /// OperationCanceledException; gone wrong, what went wrong, as if it had been done here.
    /// </summary>
    public static T Run<T>(Window? owner, string title, string doing, Func<BusyWork, T> job, bool stoppable = false)
    {
        if (!Shown(owner)) return job(BusyWork.Unwatched);

        _working++;
        try
        {
            return Watched(owner!, title, doing, job, stoppable);
        }
        finally
        {
            _working--;
        }
    }

    private static T Watched<T>(Window owner, string title, string doing, Func<BusyWork, T> job, bool stoppable)
    {
        using var cancel = new CancellationTokenSource();
        var gate = new object();
        (string Doing, double? Share) said = (doing, null);
        var work = new BusyWork(cancel.Token, (text, share) => { lock (gate) said = (text, share); });

        // The project's units are held for the window's thread: the job's thread given them, so what it writes - a manual, a
        // spreadsheet - is in feet and inches where the project is, as it was done here.
        var units = Core.Units.System;
        var task = Task.Run(() =>
        {
            using (Core.Units.Use(units)) return job(work);
        });
        try
        {
            task.Wait(Moment);
        }
        catch (AggregateException)
        {
            // Gone wrong already: thrown below, as it went wrong.
        }

        if (!task.IsCompleted)
        {
            var window = new BusyWindow(owner, title, doing, stoppable ? cancel : null);
            var timer = new DispatcherTimer(DispatcherPriority.Background, window.Dispatcher) { Interval = TimeSpan.FromMilliseconds(120) };
            timer.Tick += (_, _) =>
            {
                lock (gate) window.Show(said.Doing, said.Share);
            };
            timer.Start();
            task.ContinueWith(_ => window.Dispatcher.BeginInvoke(window.Finish), TaskScheduler.Default);
            window.ShowDialog();
            timer.Stop();
        }

        return task.GetAwaiter().GetResult();
    }

    /// <summary>A job with nothing to give back, done off the window's thread.</summary>
    public static void Run(Window? owner, string title, string doing, Action<BusyWork> job, bool stoppable = false) =>
        Run<bool>(owner, title, doing, work =>
        {
            job(work);
            return true;
        }, stoppable);

    /// <summary>
    /// A job that must be done on the window's own thread - a video, each frame pictured from the 3D view - while the small window
    /// says how far along it is and the main window takes no input: what was pictured is the model as it was when it began.
    /// </summary>
    public static Task RunHere(Window? owner, string title, string doing, Func<BusyWork, Task> job, bool stoppable = true)
    {
        if (!Shown(owner)) return job(BusyWork.Unwatched);

        _working++;
        try
        {
            return Watched(owner!, title, doing, job, stoppable);
        }
        finally
        {
            _working--;
        }
    }

    private static Task Watched(Window owner, string title, string doing, Func<BusyWork, Task> job, bool stoppable)
    {
        using var cancel = new CancellationTokenSource();
        BusyWindow? window = null;
        var work = new BusyWork(cancel.Token, (text, share) => window?.Show(text, share));
        Task? task = null;
        window = new BusyWindow(owner, title, doing, stoppable ? cancel : null);
        window.ContentRendered += (_, _) =>
        {
            if (task is not null) return;
            task = Started(job, work);
            task.ContinueWith(_ => window.Dispatcher.BeginInvoke(window.Finish), TaskScheduler.Default);
        };
        window.ShowDialog();
        return task ?? Task.CompletedTask;
    }

    /// <summary>The job begun, what it throws before its first wait kept in its task rather than thrown out of the window's event.</summary>
    private static Task Started(Func<BusyWork, Task> job, BusyWork work)
    {
        try
        {
            return job(work);
        }
        catch (Exception error)
        {
            return Task.FromException(error);
        }
    }
}

/// <summary>The small window a long job is said in: what it is doing, a bar for how far along, and Stop where it can be stopped.</summary>
internal sealed class BusyWindow : Window
{
    private readonly TextBlock _doing = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 18, 18, 10) };
    private readonly ProgressBar _bar = new() { Height = 6, Margin = new Thickness(18, 0, 18, 14), IsIndeterminate = true, Minimum = 0, Maximum = 1 };
    private readonly TextBlock _said = new();
    private readonly CancellationTokenSource? _stop;
    private Button? _stopButton;
    private bool _finished;

    public BusyWindow(Window owner, string title, string doing, CancellationTokenSource? stop)
    {
        _stop = stop;
        DialogLook.Apply(this, title, 460, 170);
        Owner = owner;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        _doing.Text = doing;

        var root = new DockPanel();
        var buttons = new List<Button>();
        if (stop is not null)
        {
            _stopButton = new Button { Content = "Stop", ToolTip = "Stop it where it has got to: nothing is left half done", IsCancel = true };
            _stopButton.Click += (_, _) => Stopping();
            buttons.Add(_stopButton);
        }

        root.Children.Add(DialogLook.Footer(_said, buttons.ToArray()));
        var middle = new StackPanel();
        middle.Children.Add(_doing);
        middle.Children.Add(_bar);
        root.Children.Add(middle);
        Content = root;

        // Closed only when the job is done: closing it before is stopping it, where it can be stopped.
        Closing += (_, e) =>
        {
            if (_finished) return;
            e.Cancel = true;
            if (_stop is not null) Stopping();
        };
    }

    private void Stopping()
    {
        if (_stop is null || _stop.IsCancellationRequested) return;
        _stop.Cancel();
        if (_stopButton is not null) _stopButton.IsEnabled = false;
        DialogLook.Say(_said, "Stopping...");
    }

    /// <summary>What it is doing now, and how far along, where it knows.</summary>
    public void Show(string doing, double? share)
    {
        _doing.Text = doing;
        if (share is { } part && double.IsFinite(part))
        {
            _bar.IsIndeterminate = false;
            _bar.Value = Math.Clamp(part, 0, 1);
        }
        else
        {
            _bar.IsIndeterminate = true;
        }
    }

    /// <summary>The job done: the window closes, and what it gave back - or threw - goes on from where it was begun.</summary>
    public void Finish()
    {
        _finished = true;
        Close();
    }
}
