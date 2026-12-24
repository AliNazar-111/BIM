using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Energy;
using BIMDesigner.Core.Parameters;

namespace BIMDesigner.UI;

/// <summary>
/// The home's energy rating by SAP 10.3, and whether it meets the Future Homes Standard: its SAP
/// and environmental impact ratings on their A to G scales; its emission, primary energy and fabric
/// energy efficiency rates against the targets its notional twin sets; each other thing Approved
/// Document L 2026 asks; what was taken that the model does not say, with the settings for it; its
/// surfaces and its junctions - each junction's ψ to be given from its calculated detail - and the
/// worksheets of the home and of the notional home. Anything picked is selected in the model.
///
/// A building of several homes opens on the building: every home's ratings and rates in a table, what is asked of the building as one, and what each home
/// misses - and any home picked, there or at the top, is shown as a home by itself is (round 249).
/// </summary>
internal sealed class EnergyRatingWindow : System.Windows.Window
{
    private readonly MainWindow _main;
    private readonly TreeView _tree = new() { BorderThickness = new Thickness(0) };
    private readonly StackPanel _ratings = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 12, 16, 6) };
    private readonly TextBlock _problem = new();
    private readonly ComboBox _overshading = new() { Width = 170 };
    private readonly ComboBox _sheltered = new() { Width = 60, ItemsSource = new[] { "0", "1", "2", "3", "4" } };
    private readonly ComboBox _bridging = new() { Width = 270 };
    private readonly TextBox _yValue = new() { Width = 56 };
    private readonly TextBox _recovery = new() { Width = 56 };
    private readonly TextBox _battery = new() { Width = 56 };
    private readonly CheckBox _flat = new() { Content = "A flat", VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _location = new() { Width = 130, ItemsSource = new[] { "By postcode", "Moderate risk", "High risk" } };
    private readonly TextBox _postcode = new() { Width = 90 };
    private readonly CheckBox _shutters = new() { Content = "External shutters", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
    private readonly CheckBox _noisy = new() { Content = "Noisy at night", VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _showing = new() { MinWidth = 170, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _picker = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 12, 16, 0), Visibility = Visibility.Collapsed };
    private readonly ComboBox _supply = new() { Width = 220 };
    private FrameworkElement _supplyOption = null!;
    private readonly WrapPanel _network = new() { Margin = new Thickness(16, 0, 16, 6), Visibility = Visibility.Collapsed };
    private readonly ComboBox _networkKind = new() { Width = 150, ItemsSource = new[] { "Communal", "District", "District, sleeved" } };
    private readonly ComboBox _networkLosses = new() { Width = 280, ItemsSource = NetworkLossChoices };
    private readonly TextBox _networkFactor = new() { Width = 56 };
    private readonly CheckBox _chargedByUse = new() { Content = "Charged by use, a heat meter in each home", VerticalAlignment = VerticalAlignment.Center };
    private FhsBuilding? _building;
    private IReadOnlyList<OverheatingAssessment> _overheating = Array.Empty<OverheatingAssessment>();

    /// <summary>The home shown, by its name; the building as a whole where none is.</summary>
    private string? _home;
    private bool _filling;

    private const string Whole = "The building";
    private static readonly string[] Supplies = { "The landlord's supply", "Each flat's own supply", "Straight to every flat, none sold" };
    private static readonly string[] NetworkLossChoices =
        { "Not to the Code of Practice - 2.0", "To the Code of Practice - 1.5", "Two homes, pipes inside them - 1.0", "The design's own" };

    private static readonly Brush Unmet = DialogLook.Colour(0xE0, 0x5A, 0x4A);
    private static readonly Brush Met = DialogLook.Colour(0x3E, 0xA8, 0x5C);

    // The bands' colours, A to G, as an energy performance certificate draws them.
    internal static readonly Color[] CostColours =
    {
        Color.FromRgb(0x00, 0x80, 0x54), Color.FromRgb(0x19, 0xB4, 0x59), Color.FromRgb(0x8D, 0xCE, 0x46), Color.FromRgb(0xFF, 0xD5, 0x00),
        Color.FromRgb(0xFC, 0xAA, 0x65), Color.FromRgb(0xEF, 0x80, 0x23), Color.FromRgb(0xE9, 0x15, 0x3B)
    };

    internal static readonly Color[] ImpactColours =
    {
        Color.FromRgb(0x2E, 0x8B, 0xC0), Color.FromRgb(0x4A, 0xA3, 0xD3), Color.FromRgb(0x6D, 0xB7, 0xDD), Color.FromRgb(0x92, 0xC9, 0xE6),
        Color.FromRgb(0xA9, 0xB9, 0xC6), Color.FromRgb(0x8E, 0x98, 0xA3), Color.FromRgb(0x6C, 0x75, 0x7D)
    };

    private static readonly string[] Bridges = { "ψ as the notional home's (Table R2)", "SAP's defaults (Table K1)", "A y-value" };

    public EnergyRatingWindow(MainWindow main)
    {
        _main = main;
        DialogLook.Apply(this, "Energy Rating and Overheating", 900, 880);
        MinWidth = 560;
        MinHeight = 520;

        ScrollViewer.SetHorizontalScrollBarVisibility(_tree, ScrollBarVisibility.Disabled);
        _tree.SetResourceReference(BackgroundProperty, "Bg.Window");
        _tree.SetResourceReference(ForegroundProperty, "Text");
        _tree.SelectedItemChanged += (_, _) =>
        {
            if ((_tree.SelectedItem as TreeViewItem)?.Tag is Element element) _main.SelectFromBrowser(element);
        };

        // What the model does not say, set here.
        _overshading.ItemsSource = EnumText.Choices<SapOvershading>();
        _bridging.ItemsSource = Bridges;
        _overshading.SelectionChanged += (_, _) =>
        {
            if (EnumText.TryParse<SapOvershading>(_overshading.SelectedItem as string, out var shading)) Change(settings => settings.Overshading = shading);
        };
        _sheltered.SelectionChanged += (_, _) => Change(settings => settings.ShelteredSides = Math.Max(0, _sheltered.SelectedIndex));
        _bridging.SelectionChanged += (_, _) => Change(settings => settings.Bridging = (ThermalBridging)Math.Max(0, _bridging.SelectedIndex));
        _yValue.LostFocus += (_, _) => Number(_yValue, 0, 1, value => Change(settings => settings.YValue = value));
        _recovery.LostFocus += (_, _) => Number(_recovery, 0, 100, value => Change(settings => settings.WasteWaterRecovery = value / 100));
        _battery.LostFocus += (_, _) => Number(_battery, 0, 1000, value => Change(settings => settings.Battery = value));
        _supply.ItemsSource = Supplies;
        _supply.SelectionChanged += (_, _) => Change(settings => settings.SolarSupply = (SolarSupply)Math.Max(0, _supply.SelectedIndex));
        _showing.SelectionChanged += (_, _) =>
        {
            if (!_filling) ShowHome(_showing.SelectedIndex <= 0 ? null : _showing.SelectedItem as string);
        };
        _flat.Click += (_, _) => Change(settings => settings.Flat = _flat.IsChecked == true);
        _location.SelectionChanged += (_, _) => Change(settings => settings.OverheatingLocation = (OverheatingLocation)Math.Max(0, _location.SelectedIndex));
        _postcode.LostFocus += (_, _) => Change(settings => settings.Postcode = _postcode.Text.Trim().ToUpperInvariant());
        _postcode.KeyDown += (_, args) =>
        {
            if (args.Key != System.Windows.Input.Key.Enter) return;
            Change(settings => settings.Postcode = _postcode.Text.Trim().ToUpperInvariant());
            args.Handled = true;
        };
        _shutters.Click += (_, _) => Change(settings => settings.Shutters = _shutters.IsChecked == true);
        _noisy.Click += (_, _) => Change(settings => settings.NoisyAtNight = _noisy.IsChecked == true);
        _networkKind.SelectionChanged += (_, _) => Change(settings => settings.NetworkKind = (HeatNetworkKind)Math.Max(0, _networkKind.SelectedIndex));
        _networkLosses.SelectionChanged += (_, _) => Change(settings => settings.NetworkLosses = (NetworkLosses)Math.Max(0, _networkLosses.SelectedIndex));
        _networkFactor.LostFocus += (_, _) => Number(_networkFactor, 1, 5, value => Change(settings => settings.NetworkLossFactor = value));
        _chargedByUse.Click += (_, _) => Change(settings => settings.NetworkChargedByUse = _chargedByUse.IsChecked == true);

        var options = new WrapPanel { Margin = new Thickness(16, 2, 16, 6) };
        FrameworkElement Option(string label, FrameworkElement control, string tip)
        {
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 18, 4), ToolTip = tip };
            pair.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.85 });
            pair.Children.Add(control);
            options.Children.Add(pair);
            return pair;
        }

        Option("Overshading", _overshading, "How much the windows are shaded by what is round the home (Table 6d); 'very little' is taken as average for the regulations");
        Option("Sheltered sides", _sheltered, "Sides sheltered by buildings or trees as tall as the home within ten times its height (box 19); a side wholly against the rest of the building is counted anyway (2.6)");
        Option("Thermal bridges", _bridging, "How each junction's ψ is taken where its own is not given below");
        Option("y-value", _yValue, "W/m²K over the area facing outside, where the bridges are taken as a y-value");
        Option("Shower heat recovery (%)", _recovery, "Instantaneous waste water heat recovery on the showers: its efficiency; 0 for none");
        Option("Battery (kWh)", _battery, "A battery's usable capacity for the solar electricity; 0 for none - in a block, the building's, shared out as its arrays are");
        _supplyOption = Option("Solar to", _supply, "What the solar arrays on a building of flats feed (SAP Appendix M1). The landlord's supply: each flat is given its share of the building's whole floor, " +
                                                    "towards its emissions and primary energy, not its costs or its SAP rating. Each flat's own supply: its share of the flats' floor, towards all three. " +
                                                    "Straight to every flat, with no connection to the grid or the landlord's supply: the same, none of it sold");
        _flat.ToolTip = "Whether the home is a flat, where what is over or under it is not drawn; one with another home, a shop or a common part over or under it is taken as one anyway";
        options.Children.Add(_flat);

        // What Part O asks that the model does not say.
        var overheating = new WrapPanel { Margin = new Thickness(16, 0, 16, 6) };
        overheating.Children.Add(new TextBlock { Text = "Overheating:", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4), Opacity = 0.85 });
        void Overheating(string label, FrameworkElement control, string tip)
        {
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 18, 4), ToolTip = tip };
            pair.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.85 });
            pair.Children.Add(control);
            overheating.Children.Add(pair);
        }

        Overheating("Location", _location, "Approved Document O's risk category (1.3): by the postcode - the high risk part of London in Table C1 - or as set");
        Overheating("Postcode", _postcode, "The site's postcode, or its district (SW1A); left empty, the one in the project's address");
        _shutters.ToolTip = "External shutters with means of ventilation on the glazing, lockable: shading it (1.9) and keeping it secure open at night (3.7)";
        _noisy.ToolTip = "Noise at night will keep the windows shut - as the planning authority found: only dynamic thermal modelling (TM59) can then show compliance (3.1 to 3.3)";
        _noisy.Margin = new Thickness(0, 0, 18, 0);
        overheating.Children.Add(_shutters);
        overheating.Children.Add(_noisy);
        var dynamic = new Button
        {
            Content = "Dynamic Method...", Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 4, 0, 4),
            ToolTip = "Approved Document O's other way (Section 2): the homes run hour by hour through a year of weather by CIBSE TM59 - where the simplified method will not do, or finds too much glass or too little opening"
        };
        dynamic.Click += (_, _) => _main.OpenDynamicOverheating();
        overheating.Children.Add(dynamic);

        // A heat network's, where a home is on one: what SAP cannot see in the model (Appendix C, Table 12c; AD L 1.6 to 1.9, 5.31).
        _network.Children.Add(new TextBlock { Text = "Heat network:", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4), Opacity = 0.85 });
        void Network(string label, FrameworkElement control, string tip)
        {
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 18, 4), ToolTip = tip };
            pair.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), Opacity = 0.85 });
            pair.Children.Add(control);
            _network.Children.Add(pair);
        }

        Network("Kind", _networkKind, "Communal: the building's own plant, its notional home on a communal network too, its heat from a heat pump at 300%. District: heat brought from outside the site, which 4.4(b) allows " +
                                      "whatever it burns, its notional home as if not on it - unless sleeved, declared as AD L 1.8 and 1.9 ask, when the notional home is on the same network");
        Network("Distribution loss factor", _networkLosses, "SAP's for the network's pipes (Table 12c): 2.0 for one not designed and commissioned to CIBSE and the ADE's Heat Networks Code of Practice; 1.5 for one that is; " +
                                                          "1.0 for one system shared by two homes, its pipes inside them; or the design's own, at least 1, its developer's notice to be given to the assessor (C3.1)");
        Network("Design factor", _networkFactor, "The design's distribution loss factor, where that is chosen: at least 1.0");
        _chargedByUse.ToolTip = "Each home charged for the heat it uses, on a heat meter of its own - asked of a network to six homes or more (AD L 5.31) - or, not ticked, at a flat rate (Table 4c(3))";
        _network.Children.Add(_chargedByUse);

        var close = new Button { Content = "Close" };
        close.Click += (_, _) => Close();
        var report = new Button { Content = "Report...", ToolTip = "Write the rating, the Future Homes Standard and Part O checks, the home as SAP takes it, what was assumed and the worksheets as a PDF report to hand on" };
        report.Click += (_, _) => SaveReport();

        var lists = new Grid { Margin = new Thickness(16, 0, 16, 8) };
        lists.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        lists.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        lists.Children.Add(new TextBlock { Text = "THE CHECKS, THE HOME AS SAP TAKES IT AND ITS WORKSHEETS  -  PICK A SURFACE TO SELECT IT", FontWeight = FontWeights.SemiBold, Opacity = 0.8, Margin = new Thickness(0, 6, 0, 4) });
        var border = new Border { Child = _tree, BorderThickness = new Thickness(1) }.Lined();
        Grid.SetRow(border, 1);
        lists.Children.Add(border);

        _picker.Children.Add(new TextBlock { Text = "Showing", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
        _picker.Children.Add(_showing);

        var root = new DockPanel();
        DockPanel.SetDock(_picker, Dock.Top);
        DockPanel.SetDock(_ratings, Dock.Top);
        DockPanel.SetDock(options, Dock.Top);
        DockPanel.SetDock(overheating, Dock.Top);
        DockPanel.SetDock(_network, Dock.Top);
        root.Children.Add(DialogLook.Footer(_problem, report, close));
        root.Children.Add(_picker);
        root.Children.Add(_ratings);
        root.Children.Add(options);
        root.Children.Add(_network);
        root.Children.Add(overheating);
        root.Children.Add(lists);
        Content = root;

        _main.HistoryChanged += OnHistoryChanged;
        Closed += (_, _) => _main.HistoryChanged -= OnHistoryChanged;
        Refresh();
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>The report written where it is asked to be, as the model now stands.</summary>
    private void SaveReport()
    {
        var document = _main.Document;
        if (Export.EnergyReport.WhyNot(document) is { } why)
        {
            DialogLook.Warn(_problem, why);
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save the Energy and Overheating Report",
            Filter = "PDF document (*.pdf)|*.pdf",
            FileName = Export.EnergyReport.SuggestedFileName(document)
        };
        if (dialog.ShowDialog(this) != true) return;
        SaveReportTo(dialog.FileName);
    }

    /// <summary>The report written to a file, and how long it runs said.</summary>
    internal void SaveReportTo(string path)
    {
        try
        {
            if (Export.EnergyReport.Build(_main.Document, MainWindow.AppVersion, DateTime.Today, _main.DynamicOverheating) is not { } report) return;
            Export.EnergyReport.ToPdf(report, path);
            DialogLook.Say(_problem, $"Saved {System.IO.Path.GetFileName(path)}: {report.PageCount} pages.");
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            DialogLook.Warn(_problem, $"The report could not be saved: {error.Message}");
        }
    }

    /// <summary>A number typed into a box, if it is one and within reason; the box put back if not.</summary>
    private void Number(TextBox box, double least, double most, Action<double> use)
    {
        if (_filling) return;
        if (double.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var value) && value >= least && value <= most) use(value);
        else Refresh();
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

    /// <summary>Works the rating and the check out again, as the model now stands.</summary>
    public void Refresh()
    {
        var document = _main.Document;
        var settings = document.ProjectInformation.Energy;
        _filling = true;
        _overshading.SelectedItem = EnumText.Humanise(settings.Overshading);
        _sheltered.SelectedIndex = Math.Clamp(settings.ShelteredSides, 0, 4);
        _bridging.SelectedIndex = (int)settings.Bridging;
        _yValue.Text = settings.YValue.ToString("0.00", CultureInfo.CurrentCulture);
        _yValue.IsEnabled = settings.Bridging == ThermalBridging.YValue;
        _recovery.Text = (settings.WasteWaterRecovery * 100).ToString("0", CultureInfo.CurrentCulture);
        _battery.Text = settings.Battery.ToString("0.#", CultureInfo.CurrentCulture);
        _flat.IsChecked = settings.Flat;
        _supply.SelectedIndex = (int)settings.SolarSupply;
        _location.SelectedIndex = (int)settings.OverheatingLocation;
        _postcode.Text = settings.Postcode;
        _shutters.IsChecked = settings.Shutters;
        _noisy.IsChecked = settings.NoisyAtNight;
        _networkKind.SelectedIndex = (int)settings.NetworkKind;
        _networkLosses.SelectedIndex = (int)settings.NetworkLosses;
        _networkFactor.Text = settings.NetworkLossFactor.ToString("0.00", CultureInfo.CurrentCulture);
        _networkFactor.IsEnabled = settings.NetworkLosses == NetworkLosses.Design;
        _chargedByUse.IsChecked = settings.NetworkChargedByUse;
        _filling = false;

        _tree.Items.Clear();
        _ratings.Children.Clear();
        _problem.Text = string.Empty;
        _building = null;
        _picker.Visibility = _supplyOption.Visibility = _network.Visibility = Visibility.Collapsed;
        if (document.ProjectInformation.ClearanceStandard.IsUs())
        {
            var us = Wrapped("SAP and the Future Homes Standard rate new homes in England; this is a US project. Its heating and cooling loads are in Heat Loss.");
            us.MaxWidth = 820;
            _ratings.Children.Add(us);
            return;
        }

        if (!Domestic.HasHomes(document) && Domestic.NotHomes(document) is { } notHomes)
        {
            // The ratings lie side by side: the note held to the window's width so it wraps.
            var note = Wrapped(notHomes + " Its heat loss is in Heat Loss.");
            note.MaxWidth = 820;
            _ratings.Children.Add(note);

            // A care home's or student hall's units, a shop's flats: Part O reaches them (2026-12-04 audit).
            OverheatingParts(Overheating.All(document));
            DynamicPart();
            return;
        }

        var building = FutureHomesStandard.Building(document);
        if (building.Homes.Count == 0)
        {
            _ratings.Children.Add(Wrapped(SapSurvey.Of(document).Notes.FirstOrDefault() ?? "Nothing to rate yet."));
            return;
        }

        // Its homes to pick from, the one shown kept where it is still there.
        _building = building;
        _overheating = Overheating.All(document);
        _supplyOption.Visibility = building.Homes.Any(home => home.Model.Block) ? Visibility.Visible : Visibility.Collapsed;
        _network.Visibility = building.Homes.Any(home => home.Model.Home.OnNetwork) ? Visibility.Visible : Visibility.Collapsed;
        if (building.Named)
        {
            _filling = true;
            _showing.ItemsSource = building.Homes.Select(home => home.Name).Prepend(Whole).ToList();
            _picker.Visibility = Visibility.Visible;
            _filling = false;
        }

        ShowHome(_home);
    }

    /// <summary>One home of the building shown, by its name - or, none asked for or it gone, the building as a whole; a home on its own as it is.</summary>
    internal void ShowHome(string? name)
    {
        if (_building is not { } building) return;
        var assessment = building.Named ? building.Homes.FirstOrDefault(home => home.Name == name) : building.Homes[0];
        _home = building.Named ? assessment?.Name : name;
        _filling = true;
        if (building.Named) _showing.SelectedIndex = assessment is null ? 0 : building.Homes.ToList().IndexOf(assessment) + 1;
        _filling = false;
        _tree.Items.Clear();
        _ratings.Children.Clear();
        if (assessment is null) ShowBuilding(building);
        else ShowHome(building, assessment);
    }

    /// <summary>The building as a whole: its homes in a table, what is asked of it as one, what was taken, and what each home misses.</summary>
    private void ShowBuilding(FhsBuilding building)
    {
        var behind = building.Homes.Where(home => building.Missed(home).Count > 0).ToList();
        var asked = building.Checks.Count(check => !check.Met);
        // The ratings lie side by side: this held to the window's width so it wraps.
        var panel = new StackPanel { MaxWidth = 840 };
        panel.Children.Add(new TextBlock
        {
            Text = building.Complies ? $"{(building.Homes.Count == 1 ? $"{building.Homes[0].Name} meets" : $"All {building.Homes.Count} homes meet")} the Future Homes Standard"
                : "Does not meet the Future Homes Standard - " + string.Join(", ", new[]
                {
                    behind.Count > 0 ? $"{behind.Count} of {building.Homes.Count} homes fall{(behind.Count == 1 ? "s" : string.Empty)} short" : string.Empty,
                    asked > 0 ? $"{asked} of {building.Checks.Count} things asked of the building not met" : string.Empty,
                    building.Unrated.Count > 0 ? $"{building.Unrated.Count} not rated yet" : string.Empty
                }.Where(part => part.Length > 0)),
            FontWeight = FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap, Foreground = building.Complies ? Met : Unmet, Margin = new Thickness(0, 0, 0, 6)
        });
        panel.Children.Add(new ScrollViewer { Content = Homes(building), MaxHeight = 236, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var overheating = _overheating;
        if (overheating.Count > 0)
        {
            var hot = overheating.Count(each => !each.Complies);
            panel.Children.Add(new TextBlock
            {
                Text = hot == 0 ? $"All {overheating.Count} units meet Part O by the simplified method" : $"{hot} of {overheating.Count} units do not meet Part O by the simplified method",
                FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = hot == 0 ? Met : Unmet, Margin = new Thickness(0, 8, 0, 2)
            });
        }

        DynamicVerdict(panel);
        panel.Children.Add(Wrapped("Each rate against its target: emissions in kgCO2e/m², primary energy and fabric energy efficiency in kWh/m² a year. SAP 10.3, UK average climate; Approved Document L 2026, in force from 24 March 2027.", 0.75));
        _ratings.Children.Add(panel);

        if (building.Checks.Count > 0)
        {
            var checks = Item($"What Approved Document L 2026 asks of the building as one  -  {building.Checks.Count - asked} of {building.Checks.Count} met", null, true);
            foreach (var check in building.Checks) checks.Items.Add(CheckItem(check));
            _tree.Items.Add(checks);
        }

        // Each home, and what it misses.
        var homes = Item($"The homes  -  {building.Homes.Count - behind.Count} of {building.Homes.Count} meet what is asked of a home", null, true);
        foreach (var home in building.Homes)
        {
            var missed = building.Missed(home);
            var item = Item($"{(missed.Count == 0 ? "✓" : "✗")} {home.Name}: {(home.Model.Home.Flat ? "a flat" : "a house")} of {home.Model.Home.FloorArea:0.0} m², {home.Model.Home.Heating.Name}  -  " +
                            (missed.Count > 0 ? $"{missed.Count} of {home.Checks.Count} checks not met" : home.Complies ? "every check met" : "every check met, its own targets by the building's averages"), null);
            ((TextBlock)item.Header).Foreground = missed.Count == 0 ? Met : Unmet;
            foreach (var check in missed) item.Items.Add(CheckItem(check));
            homes.Items.Add(item);
        }

        foreach (var home in building.Unrated)
        {
            var item = Item($"✗ {home.Notes.FirstOrDefault() ?? $"{home.Name} could not be rated."}", null);
            ((TextBlock)item.Header).Foreground = Unmet;
            homes.Items.Add(item);
        }

        _tree.Items.Add(homes);
        Taken("What was taken of every home that the model does not say", building.Block.Notes.Concat(building.Alike).ToList());
        if (building.Block.Arrays.Count > 0) ArraysItem($"Solar arrays on the building  -  {building.Block.Arrays.Sum(array => array.PeakPower):0.00} kWp", building.Block.Arrays);
        OverheatingParts(overheating);
        DynamicPart();
    }

    /// <summary>The homes of a building in a table, their ratings and each rate over its target - and the flats' averages. A home's name shows it.</summary>
    private Grid Homes(FhsBuilding building)
    {
        var table = new Grid { Margin = new Thickness(0, 0, 14, 0) };
        var headings = new[] { "Home", "Floor, m²", "SAP", "Impact", "Emissions / target", "Primary energy / target", "Fabric / target" };
        foreach (var _ in headings) table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var row = 0;
        void Put(int column, FrameworkElement cell)
        {
            cell.Margin = new Thickness(0, 2, 22, 2);
            cell.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            table.Children.Add(cell);
        }

        void Say(int column, string text, Brush? colour = null, bool strong = false)
        {
            var block = new TextBlock { Text = text, FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, HorizontalAlignment = column == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right };
            if (colour is not null) block.Foreground = colour;
            Put(column, block);
        }

        void Against(int column, double ours, double theirs, bool strong = false) =>
            Say(column, $"{(Math.Round(ours, 2) <= Math.Round(theirs, 2) ? "✓" : "✗")} {ours:0.00} / {theirs:0.00}", Math.Round(ours, 2) <= Math.Round(theirs, 2) ? Met : Unmet, strong);

        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < headings.Length; i++) Say(i, headings[i], strong: true);
        foreach (var home in building.Homes)
        {
            row++;
            table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(home.Name)) { ToolTip = $"Show {home.Name}: its checks, its surfaces, its junctions and its worksheets" };
            link.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Accent");
            link.Click += (_, _) => ShowHome(home.Name);
            Put(0, new TextBlock(link));
            Say(1, $"{home.Model.Home.FloorArea:0.0}");
            Say(2, $"{home.Rating.SapRating} {SapCalculation.Band(home.Rating.SapRating)}");
            Say(3, $"{home.Rating.EnvironmentalImpact} {SapCalculation.Band(home.Rating.EnvironmentalImpact)}");
            Against(4, home.DwellingEmissionRate, home.TargetEmissionRate);
            Against(5, home.DwellingPrimaryEnergyRate, home.TargetPrimaryEnergyRate);
            Against(6, home.DwellingFabricEnergyEfficiency, home.TargetFabricEnergyEfficiency);
        }

        if (building.Averages is not { } mean || building.Homes.Count(home => home.Model.Block) < 2) return table;
        row++;
        table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Say(0, "The flats, on average", strong: true);
        Say(1, $"{mean.FloorArea:0.0}", strong: true);
        Against(4, mean.EmissionRate, mean.TargetEmissionRate, true);
        Against(5, mean.PrimaryEnergyRate, mean.TargetPrimaryEnergyRate, true);
        Against(6, mean.FabricEnergyEfficiency, mean.TargetFabricEnergyEfficiency, true);
        return table;
    }

    private static TreeViewItem CheckItem(FhsCheck check)
    {
        var item = Item($"{(check.Met ? "✓" : "✗")} {check.Requirement}: {check.Detail}", check.Element);
        ((TextBlock)item.Header).Foreground = check.Met ? Met : Unmet;
        return item;
    }

    /// <summary>What was taken that the model does not say, a line each.</summary>
    private void Taken(string title, IReadOnlyList<string> said)
    {
        if (said.Count == 0) return;
        var notes = Item($"{title}  -  {said.Count}", null, true);
        foreach (var note in said) notes.Items.Add(Item(note, null));
        _tree.Items.Add(notes);
    }

    private void ArraysItem(string title, IReadOnlyList<SapPhotovoltaic> arrays)
    {
        var item = Item(title, null);
        foreach (var array in arrays)
            item.Items.Add(Item($"{array.Name}: {array.PeakPower:0.00} kWp facing {Compass(array.Orientation)} at {array.Tilt:0}°, overshading factor {array.Shading:0.00}", array.Source));
        _tree.Items.Add(item);
    }

    /// <summary>What the dynamic method last found, in a line, where it has been run.</summary>
    private void DynamicVerdict(Panel verdict)
    {
        if (_main.DynamicOverheating is not { } run) return;
        var (said, tone) = Export.OverheatingReport.Verdict(run);
        var line = new TextBlock { Text = said.Contains("dynamic method", StringComparison.Ordinal) ? said : $"Dynamic method: {char.ToLowerInvariant(said[0])}{said[1..]}", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4) };
        if (tone != Export.ReportTone.Plain) line.Foreground = tone == Export.ReportTone.Met ? Met : Unmet;
        verdict.Children.Add(line);
    }

    /// <summary>A home by itself: its ratings, its checks, what was taken, its surfaces, its junctions, its arrays and its worksheets.</summary>
    private void ShowHome(FhsBuilding building, FhsAssessment assessment)
    {
        var settings = _main.Document.ProjectInformation.Energy;

        // The ratings, as an energy performance certificate shows them, and the verdict beside them.
        var rating = assessment.Rating;
        _ratings.Children.Add(Chart("Energy efficiency (SAP)", rating.SapRating, CostColours));
        _ratings.Children.Add(Chart("Environmental impact", rating.EnvironmentalImpact, ImpactColours));
        var verdict = new StackPanel { Margin = new Thickness(18, 0, 0, 0), MaxWidth = 380 };
        var unmet = assessment.Checks.Count(check => !check.Met);
        var missed = building.Missed(assessment).Count;
        verdict.Children.Add(new TextBlock
        {
            Text = missed > 0 ? $"Does not meet the Future Homes Standard - {missed} of {assessment.Checks.Count} checks not met"
                : assessment.Complies ? "Meets the Future Homes Standard" : "Meets the Future Homes Standard - its own targets missed, but the building's met on average (2.6b)",
            FontWeight = FontWeights.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap, Foreground = missed == 0 ? Met : Unmet, Margin = new Thickness(0, 0, 0, 8)
        });
        foreach (var check in assessment.Checks.Take(3))
            verdict.Children.Add(new TextBlock { Text = $"{(check.Met ? "✓" : "✗")} {check.Requirement}: {check.Detail}", TextWrapping = TextWrapping.Wrap, Foreground = check.Met ? Met : Unmet, Margin = new Thickness(0, 0, 0, 4) });
        var overheating = _overheating.Where(each => assessment.Name.Length == 0 || each.Unit == assessment.Name).ToList();
        if (overheating is [var one])
        {
            var hot = one.Checks.Count(check => !check.Met);
            verdict.Children.Add(new TextBlock
            {
                Text = one.Complies ? "Meets Part O by the simplified method" : $"Does not meet Part O by the simplified method - {hot} of {one.Checks.Count} checks not met",
                FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = one.Complies ? Met : Unmet, Margin = new Thickness(0, 4, 0, 4)
            });
        }
        else if (overheating.Count > 1)
        {
            // Each flat by itself (1.4).
            var hot = overheating.Count(each => !each.Complies);
            verdict.Children.Add(new TextBlock
            {
                Text = hot == 0 ? $"All {overheating.Count} units meet Part O by the simplified method" : $"{hot} of {overheating.Count} units do not meet Part O by the simplified method",
                FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Foreground = hot == 0 ? Met : Unmet, Margin = new Thickness(0, 4, 0, 4)
            });
        }

        if (assessment.Name.Length == 0) DynamicVerdict(verdict);
        verdict.Children.Add(Wrapped($"£{rating.Cost:#,0} a year at SAP's prices; {rating.SpaceHeating / rating.FloorArea:0} kWh/m² of space heating. " +
                                     "SAP 10.3, UK average climate; Approved Document L 2026, in force from 24 March 2027; Approved Document O 2021.", 0.75));
        _ratings.Children.Add(verdict);

        // What Approved Document L asks, each met or not.
        var checks = Item($"What Approved Document L 2026 asks  -  {assessment.Checks.Count - unmet} of {assessment.Checks.Count} met", null, true);
        foreach (var check in assessment.Checks) checks.Items.Add(CheckItem(check));

        _tree.Items.Add(checks);

        OverheatingParts(overheating);
        DynamicPart(assessment.Name);
        var model = assessment.Model;
        Taken("What was taken that the model does not say", model.Notes);

        var home = model.Home;
        _tree.Items.Add(Item($"The home: {home.FloorArea:0.0} m² over {home.Storeys} storey{(home.Storeys == 1 ? string.Empty : "s")}, {home.Volume:0} m³, living area {home.LivingArea:0.0} m², " +
                             $"{home.AirPermeability:0.#} m³/h·m² at 50 Pa, thermal mass {home.ThermalMass:0} kJ/m²K; {home.Heating.Name}, {home.Heating.ControlsSaid}", null));

        // Its surfaces, kind by kind.
        var surfaces = Item($"Surfaces  -  ΣAU {home.Elements.Sum(element => element.Area * element.U):0.0} W/K", null);
        foreach (var kind in home.Elements.GroupBy(element => element.Kind))
        {
            var group = Item($"{EnumText.Humanise(kind.Key)}: {kind.Sum(element => element.Area):0.00} m²", null);
            foreach (var element in kind)
                group.Items.Add(Item($"{element.Name}: {element.Area:0.00} m² at U {element.U:0.00}" +
                                     (element.Glazed ? $", facing {Compass(element.Orientation)}{(element.Kind == SapSurface.Window ? string.Empty : $" at {element.Tilt:0}°")}, g {element.SolarTransmittance:0.00}, frame factor {element.FrameFactor:0.0}" : string.Empty),
                    element.Source));
            surfaces.Items.Add(group);
        }

        _tree.Items.Add(surfaces);

        // Its junctions, each with its ψ to give from its calculated detail.
        var bridgingTotal = home.Junctions.Count > 0 ? home.Junctions.Sum(junction => junction.Loss) : home.YValue * home.Elements.Where(element => element.Kind != SapSurface.PartyWall).Sum(element => element.Area);
        var bridges = Item($"Thermal bridges  -  {bridgingTotal:0.0} W/K" + (home.Junctions.Count == 0 ? $", a y-value of {home.YValue:0.00}" : "  -  type a junction's own ψ, or clear it for the setting's"), null);
        foreach (var junction in home.Junctions)
            bridges.Items.Add(JunctionRow(junction, settings));
        _tree.Items.Add(bridges);

        // The solar arrays, against requirement L3.
        if (home.Photovoltaics.Count > 0)
            ArraysItem($"{(model.Block ? "Its part of the building's solar arrays" : "Solar arrays")}  -  {home.Photovoltaics.Sum(array => array.PeakPower):0.00} kWp, {rating.PhotovoltaicGenerated:#,0} kWh a year", home.Photovoltaics);

        _tree.Items.Add(Worksheet("Worksheet - the home, for its emission and primary energy rates", assessment.Dwelling));
        _tree.Items.Add(Worksheet("Worksheet - the notional home, for the targets", assessment.Target));
        _tree.Items.Add(Worksheet("Worksheet - the home's ratings (typical gains)", assessment.Rating));
        _tree.Items.Add(Worksheet("Fabric energy efficiency - the home", assessment.DwellingFabric));
        _tree.Items.Add(Worksheet("Fabric energy efficiency - the notional home", assessment.TargetFabric));
    }

    /// <summary>A junction's line: what it is, how long, its ψ - typed to give its own - and what it loses.</summary>
    private TreeViewItem JunctionRow(SapJunction junction, EnergySettings settings)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new TextBlock { Text = $"{junction.Code} {junction.What}: {junction.Length:0.00} m at ψ ", VerticalAlignment = VerticalAlignment.Center, ToolTip = junction.Counted.Length > 0 ? $"Counted{junction.Counted}" : null });
        var psi = new TextBox { Text = junction.Psi.ToString("0.000", CultureInfo.CurrentCulture), Width = 56, ToolTip = "Its ψ, W/m·K, from its calculated detail - the whole junction's, though two homes share it; clear it for the setting's" };
        if (settings.Psi.ContainsKey(junction.Code)) psi.FontWeight = FontWeights.SemiBold;
        psi.LostFocus += (_, _) =>
        {
            var text = psi.Text.Trim();
            if (text.Length == 0) Change(each => each.Psi.Remove(junction.Code));
            else if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) && value is > -1 and < 5)
            {
                if (Math.Abs(value - junction.Psi) > 1e-9) Change(each => each.Psi[junction.Code] = value);
            }
            else Refresh();
        };
        row.Children.Add(psi);
        row.Children.Add(new TextBlock { Text = $" W/m·K{junction.Counted}  =  {junction.Loss:0.00} W/K", VerticalAlignment = VerticalAlignment.Center });
        return new TreeViewItem { Header = row };
    }

    /// <summary>A worksheet, box by box.</summary>
    private static TreeViewItem Worksheet(string title, SapResult result)
    {
        var item = Item(title, null);
        foreach (var line in result.Lines)
            item.Items.Add(Item($"({line.Box})  {line.What}: {line.Value.ToString(Math.Abs(line.Value) >= 100 ? "#,0" : "0.###", CultureInfo.CurrentCulture)} {line.Unit}".TrimEnd(), null));
        return item;
    }

    /// <summary>A rating on its scale, A to G: each band a bar longer than the one above, the rating marked against its own.</summary>
    private static FrameworkElement Chart(string title, int rating, Color[] colours)
    {
        var bands = new[] { ('A', "92+"), ('B', "81-91"), ('C', "69-80"), ('D', "55-68"), ('E', "39-54"), ('F', "21-38"), ('G', "1-20") };
        var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 0), Width = 196 };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        var band = SapCalculation.Band(rating);
        for (var i = 0; i < bands.Length; i++)
        {
            var (letter, range) = bands[i];
            var row = new Grid { Height = 19, Margin = new Thickness(0, 0, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            var light = i is 2 or 3 or 4;
            var bar = new Border
            {
                Width = 70 + i * 13, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(colours[i]),
                Child = new TextBlock
                {
                    Text = $"{range}  {letter}", FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right, Foreground = light ? Brushes.Black : Brushes.White
                }
            };
            row.Children.Add(bar);
            if (letter == band)
            {
                var mark = new Border
                {
                    Background = new SolidColorBrush(colours[i]),
                    Child = new TextBlock { Text = $"{rating} {letter}", FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = light ? Brushes.Black : Brushes.White }
                };
                Grid.SetColumn(mark, 1);
                row.Children.Add(mark);
            }

            panel.Children.Add(row);
        }

        return panel;
    }

    /// <summary>Part O's checks for each residential unit, and each room and opening as the simplified method counts them.</summary>
    private void OverheatingParts(IReadOnlyList<OverheatingAssessment> all)
    {
        foreach (var overheating in all)
        {
            var part = Item($"Overheating{(overheating.Unit.Length > 0 ? $" - {overheating.Unit}" : string.Empty)} - Approved Document O, simplified method  -  {overheating.Checks.Count(check => check.Met)} of {overheating.Checks.Count} met", null, all.Count == 1 || !overheating.Complies);
            part.Items.Add(Item($"{overheating.Said} is {overheating.Location}; {overheating.CrossVentilation}. Its floor {overheating.FloorArea:0.0} m², its glazing {overheating.Glazing:0.00} m², most of it facing {overheating.Facade}; " +
                                $"it opens to {overheating.TotalFree:0.00} m² of equivalent area against {overheating.TotalFreeRequired:0.00}.", null));
            foreach (var check in overheating.Checks)
            {
                var item = Item($"{(check.Met ? "✓" : "✗")} {check.Requirement}: {check.Detail}", check.Element);
                ((TextBlock)item.Header).Foreground = check.Met ? Met : Unmet;
                part.Items.Add(item);
            }

            var rooms = Item("Rooms - their glazing as a share of their floor, and a bedroom's opening at night", null);
            foreach (var room in overheating.Rooms.OrderByDescending(room => room.Share))
                rooms.Items.Add(Item($"{room.Name}: {room.Glazing:0.00} m² of glass, {room.Share * 100:0.#}% of {room.FloorArea:0.0} m², most facing {room.Facade}" +
                                     (room.Bedroom ? $"; opens {room.NightFree:0.00} m² at night" : string.Empty), room.Room));
            part.Items.Add(rooms);
            var openings = Item("Openings - their glass, and the equivalent area they open to (Appendix D)", null);
            foreach (var opening in overheating.Openings)
                openings.Items.Add(Item($"{opening.Name} in {opening.Room.Name}: {opening.Glazing:0.00} m² of glass, facing {(opening.Bearing is { } way ? Compass(way) : "up")}; " +
                                        $"opens {opening.Equivalent:0.00} m² by day, {opening.NightEquivalent:0.00} at night - {opening.Note}", opening.Element));
            part.Items.Add(openings);
            _tree.Items.Add(part);
        }
    }

    /// <summary>What the dynamic method last found of the model as it stands, room by room - one home's, or all of them; nothing where it has not been run since the model changed.</summary>
    private void DynamicPart(string home = "")
    {
        if (_main.DynamicOverheating is not { } run) return;
        var rooms = run.Units.Where(unit => home.Length == 0 || unit.Name == home).SelectMany(unit => unit.Rooms.Select(room => (Unit: unit, Room: room))).ToList();
        if (rooms.Count == 0) return;
        var part = Item($"Overheating - Approved Document O, dynamic method (TM59), {run.Weather.Name}  -  {rooms.Count(each => each.Room.Complies)} of {rooms.Count} rooms within the limits", null, rooms.Any(each => !each.Room.Complies));
        foreach (var (unit, room) in rooms)
            foreach (var check in room.Checks)
            {
                var item = Item($"{(check.Met ? "✓" : "✗")} {(run.Units.Count > 1 ? $"{unit.Said}, " : string.Empty)}{room.Name}: {check.Requirement} - {check.Detail}", room.Room);
                ((TextBlock)item.Header).Foreground = check.Met ? Met : Unmet;
                part.Items.Add(item);
            }

        foreach (var room in home.Length == 0 ? run.Corridors : Array.Empty<DynamicRoom>())
            part.Items.Add(Item($"{room.Name}, shared: {room.Checks[0].Requirement} - {room.Checks[0].Detail}", room.Room));
        _tree.Items.Add(part);
    }

    /// <summary>The nearest of the sixteen compass points to a bearing from true north.</summary>
    internal static string Compass(double bearing)
    {
        var points = new[] { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };
        return points[(int)Math.Round(((bearing % 360) + 360) % 360 / 22.5) % 16];
    }

    private static TreeViewItem Item(string text, Element? element, bool expanded = false) =>
        new() { Header = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, Tag = element, IsExpanded = expanded };

    private static TextBlock Wrapped(string text, double opacity = 1) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = opacity, Margin = new Thickness(0, 0, 0, 4) };
}
