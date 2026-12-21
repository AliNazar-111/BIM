using System.Windows;
using BIMDesigner.Core.Elements;

namespace BIMDesigner.UI;

/// <summary>
/// The windows that stand open beside the plan - Warnings, Heat Loss, the cost plan and the rest: one of
/// each, closed with their project when another is opened in its place, and told of every step in the
/// project open - whichever history keeps it, for a shared project read again has a new one.
/// </summary>
public partial class MainWindow
{
    /// <summary>The windows open on this project; not the keyboard's shortcuts, which are the app's.</summary>
    private readonly List<System.Windows.Window> _toolWindows = new();

    /// <summary>
    /// Raised after every step done, undone or redone in the project open, and once the same project has been read again.
    /// What stands open beside the plan listens to this, not to the history itself, which goes when the project is read again.
    /// </summary>
    internal event EventHandler? HistoryChanged;

    private void RaiseHistoryChanged() => HistoryChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>The window of its kind, brought forward where it is open already.</summary>
    private T Open<T>(ref T? window, Func<T> make, bool ofProject = true) where T : System.Windows.Window
    {
        if (window is { IsLoaded: true })
        {
            window.Activate();
            return window;
        }

        return window = Stand(make(), ofProject);
    }

    /// <summary>A window shown beside the plan, and closed with the project where it is of it.</summary>
    private T Stand<T>(T window, bool ofProject = true) where T : System.Windows.Window
    {
        if (IsLoaded) window.Owner = this;
        if (ofProject)
        {
            _toolWindows.Add(window);
            window.Closed += (_, _) => _toolWindows.Remove(window);
        }

        window.Show();
        return window;
    }

    /// <summary>Every window open on this project closed: another is opened in its place.</summary>
    private void CloseToolWindows()
    {
        foreach (var window in _toolWindows.ToList()) window.Close();
    }

    /// <summary>What a window lists, as the project now has it: read again, it has each anew; deleted since, not at all.</summary>
    private List<Element> Present(IEnumerable<Element> elements) => elements.Select(element => _document.FindElement(element.Id)).OfType<Element>().ToList();
}
