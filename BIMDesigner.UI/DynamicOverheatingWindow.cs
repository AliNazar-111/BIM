using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BIMDesigner.Core.Energy;
using BIMDesigner.UI.Controls;
using BIMDesigner.UI.Export;

namespace BIMDesigner.UI;

/// <summary>
/// Approved Document O's dynamic method: the homes run hour by hour through a year of weather to CIBSE TM59, worked out on asking, off the
/// window's thread, and stopped if asked. The weather file - CIBSE's, which its user has to have - is chosen here, with what the homes are judged
/// by. Each room is listed with its hours over the limits; one picked is selected in the model and its warmest week drawn. A change to the model
/// or the settings leaves the result said to be out of date, and out of the reports.
/// </summary>
internal sealed class DynamicOverheatingWindow : System.Windows.Window
{
    private readonly MainWindow _main;
    private readonly TreeView _tree = new() { BorderThickness = new Thickness(0) };
    private readonly TemperatureChart _chart = new() { Height = 220 };
    private readonly Border _chartBorder;
    private readonly TextBlock _verdict = new() { Margin = new Thickness(16, 6, 16, 6), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, FontSize = 14 };
    private readonly TextBlock _problem = new();
    private readonly TextBlock _weather = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 4) };
    private readonly Button _choose = new() { Content = "Weather File...", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 4, 18, 4) };
    private readonly ComboBox _route = new() { Width = 190, ItemsSource = new[] { "Naturally ventilated", "Mechanically ventilated" } };
    private readonly CheckBox _vulnerable = Tick("Vulnerable occupants", "Old, ill or very young, as in a care home: the summer's limit a degree lower (TM52's Category I)");
    private readonly CheckBox _shutters = Tick("Secure shutters", "External shutters with means of ventilation, lockable: windows on the ground floor or easily reached may then stay open at night (2.6c, 3.7). The shade they give is not counted");
    private readonly CheckBox _noisy = Tick("Noisy at night", "Noise at night will keep the bedrooms' windows shut from 11 pm to 7 am (3.3)");
    private readonly Button _run = new() { Content = "Run" };
    private readonly Button _report = new() { Content = "Report...", IsEnabled = false, ToolTip = "Write each room against TM59's limits and how it was modelled - what Approved Document O's Appendix B asks the building control body to be given - as a PDF" };
    private CancellationTokenSource? _cancel;
    private bool _filling;

    /// <summary>The weather file last read, by its path and when it was written.</summary>
    private (string Path, DateTime Written, WeatherFile? File, string? Wrong) _read = (string.Empty, default, null, null);

    private static readonly Brush Unmet = DialogLook.Colour(0xE0, 0x5A, 0x4A);
    private static readonly Brush Met = DialogLook.Colour(0x3E, 0xA8, 0x5C);

    private static CheckBox Tick(string text, string tip) => new() { Content = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 18, 4), ToolTip = tip };

    /// <summary>What was last worked out, whether or not the model has changed since.</summary>
    public DynamicAssessment? Result { get; private set; }

    public DynamicOverheatingWindow(MainWindow main)
    {
        _main = main;
        DialogLook.Apply(this, "Overheating - Dynamic Method (CIBSE TM59)", 940, 860);
        MinWidth = 600;
        MinHeight = 520;

        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        _tree.SetResourceReference(BackgroundProperty, "Bg.Window");
        _tree.SetResourceReference(ForegroundProperty, "Text");
        _tree.SelectedItemChanged += (_, _) =>
        {
            if ((_tree.SelectedItem as TreeViewItem)?.Tag is not DynamicRoom room) return;
            _main.SelectFromBrowser(room.Room);
            Draw(room);
        };

        _choose.ToolTip = "The year of weather the homes are run through: CIBSE's design summer year 1 for the 2020s, high emissions, 50th percentile, for the nearest place, as an EnergyPlus weather file (.epw). CIBSE sells them; none comes with BIMDesigner";
        _choose.Click += (_, _) => Choose();
        _route.SelectionChanged += (_, _) => Change(settings => settings.OverheatingRoute = (OverheatingRoute)Math.Max(0, _route.SelectedIndex));
        _vulnerable.Click += (_, _) => Change(settings => settings.VulnerableOccupants = _vulnerable.IsChecked == true);
        _shutters.Click += (_, _) => Change(settings => settings.Shutters = _shutters.IsChecked == true);
        _noisy.Click += (_, _) => Change(settings => settings.NoisyAtNight = _noisy.IsChecked == true);
        _run.Click += async (_, _) =>
        {
            if (_cancel is { } running) running.Cancel();
            else await WorkOut();
        };
        _report.Click += (_, _) => SaveReport();

        var options = new WrapPanel { Margin = new Thickness(16, 0, 16, 2) };
        options.Children.Add(_choose);
        var judged = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 18, 4), ToolTip = "Naturally: the summer's limit, which rises with the weather, and 26 °C in bedrooms at night. Mechanically - the windows not to be relied on, for noise, fumes or security: 26 °C in every occupied room" };
        judged.Children.Add(new TextBlock { Text = "Judged as", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.85 });
        judged.Children.Add(_route);
        options.Children.Add(judged);
        foreach (var tick in new[] { _vulnerable, _shutters, _noisy }) options.Children.Add(tick);

        var close = new Button { Content = "Close" };
        close.Click += (_, _) => Close();

        var lists = new Grid { Margin = new Thickness(16, 0, 16, 8) };
        lists.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        lists.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        lists.Children.Add(new TextBlock { Text = "EACH ROOM  -  PICK ONE TO SELECT IT AND DRAW ITS WARMEST WEEK", FontWeight = FontWeights.SemiBold, Opacity = 0.8, Margin = new Thickness(0, 6, 0, 4) });
        var border = new Border { Child = _tree, BorderThickness = new Thickness(1) }.Lined();
        Grid.SetRow(border, 1);
        lists.Children.Add(border);
        _chartBorder = new Border { Child = _chart, BorderThickness = new Thickness(1), Margin = new Thickness(16, 2, 16, 4), Visibility = Visibility.Collapsed }.Lined();

        var intro = DialogLook.Intro("Where the simplified method will not do - much glass, noise at night, communal heating - or you would rather: the homes as drawn run hour by hour through a year of weather, with CIBSE TM59's people and equipment, and their windows opened as Approved Document O's paragraph 2.6 says.");
        var root = new DockPanel();
        root.Children.Add(DialogLook.Footer(_problem, _run, _report, close));
        foreach (var part in new FrameworkElement[] { intro, options, _weather, _verdict, _chartBorder })
        {
            DockPanel.SetDock(part, Dock.Top);
            root.Children.Add(part);
        }

        root.Children.Add(lists);
        Content = root;

        _seen = (_main.History, _main.History.Depth);
        _main.HistoryChanged += OnHistoryChanged;
        Closed += (_, _) =>
        {
            _main.HistoryChanged -= OnHistoryChanged;
            _cancel?.Cancel();
        };
        Fill();
        if (_main.DynamicOverheating is { } kept) Show(kept);
        else _verdict.Text = string.Empty;
    }

    /// <summary>How many times the model has changed while this window was open: a result worked out across one is said to be out of date.</summary>
    private int _changes;

    /// <summary>The history, and how many steps it had, when last looked at: the project saved, both are the same still, and nothing has changed. The project read again has another.</summary>
    private (Core.Documents.Commands.UndoStack History, int Depth) _seen;

    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        var now = (_main.History, _main.History.Depth);
        if (now == _seen) return;
        _seen = now;
        _changes++;
        Fill();
        if (Result is null) return;
        _report.IsEnabled = false;
        DialogLook.Warn(_problem, "The model or the settings have changed since: Run again to see them.");
    }

    /// <summary>The settings as they are set, and the weather file as it reads.</summary>
    private void Fill()
    {
        var settings = _main.Document.ProjectInformation.Energy;
        _filling = true;
        _route.SelectedIndex = (int)settings.OverheatingRoute;
        _vulnerable.IsChecked = settings.VulnerableOccupants;
        _shutters.IsChecked = settings.Shutters;
        _noisy.IsChecked = settings.NoisyAtNight;
        _filling = false;

        var (file, wrong) = Weather(settings.WeatherFile);
        _weather.ToolTip = settings.WeatherFile.Length > 0 ? settings.WeatherFile : null;
        if (file is not null)
        {
            _weather.Text = $"{file.Name}: {file.Place}, mean {file.MeanTemperature:0.0} °C, warmest {file.Warmest:0.0} °C. " +
                            (file.IsDesignSummer ? "The weather TM59 asks for." : "By its name it is not CIBSE's design summer year 1 for the 2020s, high emissions, 50th percentile: it shows how the homes behave, and not whether they comply.");
            _weather.SetResourceReference(TextBlock.ForegroundProperty, "Text.Muted");
        }
        else
        {
            _weather.Text = wrong ?? "No weather file yet. Choose CIBSE's design summer year for the nearest place (DSY1, 2020s, high emissions, 50th percentile); another .epw file will show how the homes behave, and not whether they comply.";
            if (wrong is not null) _weather.Foreground = Unmet;
            else _weather.SetResourceReference(TextBlock.ForegroundProperty, "Text.Muted");
        }
    }

    /// <summary>The weather file at a path, read once; or what is wrong with it. Neither where none is chosen.</summary>
    private (WeatherFile? File, string? Wrong) Weather(string path)
    {
        if (path.Length == 0) return (null, null);
        var written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        if (_read.Path == path && _read.Written == written) return (_read.File, _read.Wrong);
        try
        {
            _read = (path, written, WeatherFile.Read(path), null);
        }
        catch (WeatherFileException problem)
        {
            _read = (path, written, null, problem.Message);
        }

        return (_read.File, _read.Wrong);
    }

    private void Choose()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Choose a Weather File", Filter = "EnergyPlus weather (*.epw)|*.epw|All files (*.*)|*.*" };
        if (dialog.ShowDialog(this) == true) Use(dialog.FileName);
    }

    /// <summary>Takes a weather file, if it reads as one; what is wrong with it said if not.</summary>
    internal void Use(string path)
    {
        if (Weather(path) is { Wrong: { } wrong })
        {
            DialogLook.Warn(_problem, wrong);
            return;
        }

        DialogLook.Say(_problem, string.Empty);
        Change(settings => settings.WeatherFile = path);
    }

    /// <summary>The project's energy settings changed as one step to undo - nothing done where nothing changes.</summary>
    private void Change(Action<EnergySettings> edit)
    {
        if (_filling) return;
        var settings = _main.Document.ProjectInformation.Energy;
        var after = settings.Copy();
        edit(after);
        if (after.SameAs(settings)) return;
        _main.History.Execute(new SetEnergySettingsCommand(settings, after));
    }

    /// <summary>Runs the homes through the year as the model stands, off the window's thread, saying how far along it is.</summary>
    public async Task WorkOut()
    {
        if (SynchronizationContext.Current is not System.Windows.Threading.DispatcherSynchronizationContext)
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(Dispatcher));

        var document = _main.Document;
        if (DynamicOverheating.WhyNot(document) is { } why)
        {
            DialogLook.Warn(_problem, why);
            return;
        }

        var (weather, wrong) = Weather(document.ProjectInformation.Energy.WeatherFile);
        if (weather is null)
        {
            DialogLook.Warn(_problem, wrong ?? "Choose a weather file first.");
            return;
        }

        var cancel = _cancel = new CancellationTokenSource();
        var changes = _changes;
        var progress = new Progress<double>(share =>
        {
            if (_cancel == cancel && !cancel.IsCancellationRequested) DialogLook.Say(_problem, $"Running the year... {share:0%}");
        });
        _run.Content = "Stop";
        _report.IsEnabled = false;
        DialogLook.Say(_problem, "Reading the model...");
        try
        {
            var result = await Task.Run(() => DynamicOverheating.Prepare(document, weather)?.Run(progress, cancel.Token), cancel.Token);
            if (cancel.IsCancellationRequested || result is null) return;
            if (_changes != changes)
            {
                Show(result);
                _report.IsEnabled = false;
                DialogLook.Warn(_problem, "The model changed while this was being worked out: Run again to see it as it now stands.");
                return;
            }

            _main.KeepDynamicOverheating(result);
            Show(result);
            DialogLook.Say(_problem, string.Empty);
        }
        catch (OperationCanceledException)
        {
            DialogLook.Say(_problem, "Stopped.");
            _report.IsEnabled = _main.DynamicOverheating is not null;
        }
        catch (Exception error)
        {
            DialogLook.Warn(_problem, _changes != changes
                ? $"The year could not be run, the model changing as it was read: Run again. ({error.Message})"
                : $"The year could not be run: {error.Message}");
        }
        finally
        {
            if (_cancel == cancel) _cancel = null;
            cancel.Dispose();
            _run.Content = "Run";
        }
    }

    /// <summary>A result listed: the verdict, each room with its hours over the limits, the shared corridors, and how it was modelled.</summary>
    internal void Show(DynamicAssessment assessment)
    {
        Result = assessment;
        _report.IsEnabled = true;
        _tree.Items.Clear();
        var (said, tone) = OverheatingReport.Verdict(assessment);
        _verdict.Text = said;
        if (tone == ReportTone.Plain) _verdict.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        else _verdict.Foreground = tone == ReportTone.Met ? Met : Unmet;

        TreeViewItem? worst = null;
        var warmest = double.MinValue;
        foreach (var unit in assessment.Units)
        {
            var within = unit.Rooms.Count(room => room.Complies);
            var part = assessment.Units.Count == 1 ? null : Item($"{unit.Said}  -  {within} of {unit.Rooms.Count} rooms within the limits", !unit.Complies, unit.Complies);
            if (part is not null) _tree.Items.Add(part);
            foreach (var room in unit.Rooms)
            {
                var item = RoomItem(room);
                (part?.Items ?? _tree.Items).Add(item);

                // The one to draw first: the warmest of those over, or of them all.
                var heat = room.Warmest.Temperature + (room.Complies ? 0 : 100);
                if (heat > warmest) (worst, warmest) = (item, heat);
            }
        }

        if (assessment.Corridors.Count > 0)
        {
            var shared = Item("Shared corridors and stairs  -  a risk to report over 28 °C, not a failure", assessment.Corridors.Any(room => !room.Complies));
            foreach (var room in assessment.Corridors) shared.Items.Add(RoomItem(room));
            _tree.Items.Add(shared);
        }

        var how = Item("How it was modelled  -  what the building control body is to be told (Appendix B, Part 2b)", false);
        foreach (var (what, told) in assessment.Modelled) how.Items.Add(Item($"{what}: {told}", false));
        _tree.Items.Add(how);
        if (assessment.Notes.Count > 0)
        {
            var notes = Item($"What was taken that the model does not say  -  {assessment.Notes.Count}", false);
            foreach (var note in assessment.Notes) notes.Items.Add(Item(note, false));
            _tree.Items.Add(notes);
        }

        if (worst?.Tag is DynamicRoom first) Draw(first);
    }

    private static TreeViewItem RoomItem(DynamicRoom room)
    {
        var (hour, warm) = room.Warmest;
        var item = Item($"{(room.Complies ? "✓" : "✗")} {room.Name}  -  warmest {warm:0.0} °C at {hour % 24:00}:00 on {TemperatureChart.Day(hour)}", !room.Complies, room.Complies);
        item.Tag = room;
        foreach (var check in room.Checks)
        {
            var line = Item($"{(check.Met ? "✓" : "✗")} {check.Requirement}: {check.Detail}", false, check.Met);
            line.Tag = room;
            item.Items.Add(line);
        }

        return item;
    }

    private void Draw(DynamicRoom room)
    {
        _chart.Show(Result, room);
        _chartBorder.Visibility = Visibility.Visible;
    }

    private static TreeViewItem Item(string text, bool expanded, bool? met = null)
    {
        var header = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (met is { } so) header.Foreground = so ? Met : Unmet;
        return new TreeViewItem { Header = header, IsExpanded = expanded };
    }

    private void SaveReport()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Save the Overheating Report", Filter = "PDF document (*.pdf)|*.pdf", FileName = OverheatingReport.SuggestedFileName(_main.Document) };
        if (dialog.ShowDialog(this) == true) SaveReportTo(dialog.FileName);
    }

    /// <summary>The report written to a file, and how long it runs said.</summary>
    internal void SaveReportTo(string path)
    {
        if (_main.DynamicOverheating is not { } assessment) return;
        try
        {
            var report = OverheatingReport.Build(_main.Document, assessment, MainWindow.AppVersion, DateTime.Today);
            EnergyReport.ToPdf(report, path);
            DialogLook.Say(_problem, $"Saved {Path.GetFileName(path)}: {report.PageCount} pages.");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            DialogLook.Warn(_problem, $"The report could not be saved: {error.Message}");
        }
    }
}
