using System.Collections.ObjectModel;
using CancelEventArgs = System.ComponentModel.CancelEventArgs;
using INotifyPropertyChanged = System.ComponentModel.INotifyPropertyChanged;
using PropertyChangedEventArgs = System.ComponentModel.PropertyChangedEventArgs;
using PropertyChangedEventHandler = System.ComponentModel.PropertyChangedEventHandler;
using Win32Exception = System.ComponentModel.Win32Exception;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Documents.Commands;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Infrastructure.Projects;
using BIMDesigner.Infrastructure.Serialization;
using Microsoft.Win32;

namespace BIMDesigner.UI;

/// <summary>
/// The component library (round 242), as a maker's catalogue is browsed: every family the project
/// has, the app's own it does not, and the family files in the library's folders, on cards with a
/// picture of each; found by words, narrowed by category and maker, with favourites and those
/// placed lately; the one picked shown turning in 3D with its maker, model, classification and data;
/// and placed, loaded, put in the place of the project's family of its name, or saved to the library.
/// </summary>
public partial class ComponentLibraryWindow : System.Windows.Window
{
    private readonly BimDocument _document;
    private readonly UndoStack _history;
    private LibrarySettings _settings;
    private LibraryScan _scan = LibraryScan.Empty;
    private IReadOnlyList<CatalogueItem> _items = Array.Empty<CatalogueItem>();
    private readonly ObservableCollection<LibraryCard> _cards = new();
    private readonly Dictionary<(CatalogueSource, string), LibraryCard> _cardOf = new();
    private readonly BimDocument _shown = new();
    private readonly BimDocument _painted = new();
    private readonly Queue<LibraryCard> _toPaint = new();
    private bool _painting;
    private bool _quiet;
    private CatalogueItem? _picked;
    private BuiltInCategory? _category = _left.Category;
    private string? _maker = _left.Maker;

    /// <summary>The pictures drawn, by what each family is: kept while the app runs, so the library opens again at once.</summary>
    private static readonly Dictionary<string, BitmapSource> Pictures = new();

    /// <summary>Where the library was left: it opens again as it was.</summary>
    private static (string Text, BuiltInCategory? Category, string? Maker, CatalogueShow Show, CatalogueSort Sort, string? Picked) _left =
        (string.Empty, null, null, CatalogueShow.Everything, CatalogueSort.Name, null);

    /// <summary>Family files opened from elsewhere, listed with the library's own while the app runs.</summary>
    private static readonly List<string> Opened = new();

    private static readonly (CatalogueShow Show, string Said)[] Shows =
    {
        (CatalogueShow.Everything, "Everything"),
        (CatalogueShow.InProject, "In this project"),
        (CatalogueShow.Standard, "The app's own, not in the project"),
        (CatalogueShow.Files, "Library files"),
        (CatalogueShow.Favourites, "Favourites"),
        (CatalogueShow.Recent, "Placed lately")
    };

    private static readonly (CatalogueSort Sort, string Said)[] Sorts =
    {
        (CatalogueSort.Name, "Name"),
        (CatalogueSort.Category, "Category"),
        (CatalogueSort.Maker, "Maker"),
        (CatalogueSort.Recent, "Placed lately")
    };

    /// <summary>Raised with the family to place, in the project now: the main window picks it in the Component tool.</summary>
    public event EventHandler<ComponentType>? PlaceRequested;

    /// <summary>Raised when a family is loaded into the project, so its pickers list it.</summary>
    public event EventHandler? FamiliesChanged;

    public ComponentLibraryWindow(BimDocument document, UndoStack history)
    {
        InitializeComponent();
        ScreenFit.Apply(this);

        _document = document;
        _history = history;
        _settings = ComponentLibrary.ReadSettings();

        CardList.ItemsSource = _cards;
        _quiet = true;
        ShowPicker.ItemsSource = Shows.Select(entry => entry.Said).ToList();
        ShowPicker.SelectedIndex = Array.FindIndex(Shows, entry => entry.Show == _left.Show);
        SortPicker.ItemsSource = Sorts.Select(entry => entry.Said).ToList();
        SortPicker.SelectedIndex = Array.FindIndex(Sorts, entry => entry.Sort == _left.Sort);
        SearchBox.Text = _left.Text;
        SearchHint.Visibility = _left.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _quiet = false;

        _history.Changed += OnProjectChanged;
        Loaded += (_, _) =>
        {
            Rescan();
            SearchBox.Focus();
        };
    }

    /// <summary>The library's settings as they are now: its folders, favourites and those placed lately.</summary>
    public LibrarySettings Settings => _settings;

    /// <summary>The families shown, in order.</summary>
    public IReadOnlyList<CatalogueItem> Shown => _cards.Select(card => card.Item).ToList();

    /// <summary>The family picked.</summary>
    public CatalogueItem? Picked => _picked;

    // ---- what is shown --------------------------------------------------------------

    /// <summary>The folders read again, the families opened from elsewhere with them.</summary>
    private void Rescan()
    {
        var scan = ComponentLibrary.Scan(_settings.Folders);
        var files = scan.Files.ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        var problems = scan.Problems.ToList();
        foreach (var path in Opened.Where(path => !files.ContainsKey(path)).ToList())
        {
            try
            {
                files[path] = FamilyFile.Read(path);
            }
            catch (FamilyFileException failure)
            {
                problems.Add(new LibraryProblem(path, failure.Message));
                Opened.Remove(path);
            }
        }

        _scan = new LibraryScan(files, problems);
        FolderList.ItemsSource = _settings.Folders.ToList();
        Recatalogue();
        StatusText.Text = problems.Count == 0
            ? string.Empty
            : $"{problems.Count} file{(problems.Count == 1 ? " was" : "s were")} not read: " + string.Join("; ", problems.Take(3).Select(problem => problem.Said.TrimEnd('.'))) + (problems.Count > 3 ? "; ..." : ".");
    }

    /// <summary>The catalogue made again from the project and the files read, and shown as the query asks.</summary>
    private void Recatalogue()
    {
        _items = ComponentLibrary.Catalogue(_document, _scan);
        Requery(_picked is { } picked ? KeyOf(picked) : _left.Picked);
    }

    private static string KeyOf(CatalogueItem item) => $"{item.Source}|{item.Path ?? item.Key}";

    private CatalogueQuery Query(BuiltInCategory? category, string? maker) => new()
    {
        Text = SearchBox.Text,
        Category = category,
        Maker = maker,
        Show = Shows[Math.Max(0, ShowPicker.SelectedIndex)].Show,
        Sort = Sorts[Math.Max(0, SortPicker.SelectedIndex)].Sort,
        Favourites = _settings.Favourites.ToHashSet(StringComparer.OrdinalIgnoreCase),
        Recent = _settings.Recent
    };

    /// <summary>The cards, categories and makers as the query now asks, the family picked kept picked where it is still shown.</summary>
    private void Requery(string? keep)
    {
        var (category, maker) = (_category, _maker);
        var query = Query(category, maker);
        var found = ComponentCatalogue.Search(_items, query);

        _quiet = true;
        try
        {
            var categories = ComponentCatalogue.Categories(_items, query with { Category = null });
            var categoryRows = new List<Facet> { new("All categories", categories.Sum(entry => entry.Count), null, null) };
            categoryRows.AddRange(categories.Select(entry => new Facet(ComponentCatalogue.CategoryName(entry.Category), entry.Count, entry.Category, null)));
            if (category is { } wanted && categoryRows.All(row => row.Category != wanted))
                categoryRows.Add(new Facet(ComponentCatalogue.CategoryName(wanted), 0, wanted, null));
            CategoryList.ItemsSource = categoryRows;
            CategoryList.SelectedItem = categoryRows.First(row => row.Category == category);

            var makers = ComponentCatalogue.Makers(_items, query with { Maker = null });
            var makerRows = new List<Facet> { new("Any maker", makers.Sum(entry => entry.Count), null, null) };
            makerRows.AddRange(makers.Select(entry => new Facet(entry.Maker, entry.Count, null, entry.Maker)));
            if (maker is { } named && makerRows.All(row => !string.Equals(row.Maker, named, StringComparison.OrdinalIgnoreCase)))
                makerRows.Add(new Facet(named, 0, null, named));
            MakerList.ItemsSource = makerRows;
            MakerList.SelectedItem = makerRows.First(row => string.Equals(row.Maker, maker, StringComparison.OrdinalIgnoreCase));

            _cards.Clear();
            var keys = new HashSet<(CatalogueSource, string)>();
            foreach (var item in found)
            {
                var key = (item.Source, item.Path ?? item.Key);
                keys.Add(key);
                if (!_cardOf.TryGetValue(key, out var card) || !ReferenceEquals(card.Item.Type, item.Type))
                    _cardOf[key] = card = new LibraryCard(item);
                card.Favourite = _settings.Favourites.Contains(item.Key, StringComparer.OrdinalIgnoreCase);
                _cards.Add(card);
            }

            foreach (var gone in _cardOf.Keys.Where(key => !keys.Contains(key)).ToList()) _cardOf.Remove(gone);

            CountText.Text = found.Count == 1 ? "1 FAMILY" : $"{found.Count} FAMILIES";
            // The one picked, or - brought into the project, say - the same family where it is now.
            var picked = _cards.FirstOrDefault(card => KeyOf(card.Item) == keep)
                         ?? (_picked is { } was ? _cards.OrderBy(card => card.Item.Source).FirstOrDefault(card => card.Item.Key == was.Key) : null)
                         ?? _cards.FirstOrDefault();
            CardList.SelectedItem = picked;
            if (picked is not null) CardList.ScrollIntoView(picked);
        }
        finally
        {
            _quiet = false;
        }

        ShowPicked((CardList.SelectedItem as LibraryCard)?.Item);
        PaintPictures();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        SearchHint.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (!_quiet && IsLoaded) Requery(_picked is { } picked ? KeyOf(picked) : null);
    }

    private void OnQueryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_quiet && IsLoaded) Requery(_picked is { } picked ? KeyOf(picked) : null);
    }

    private void OnFacetPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_quiet || !IsLoaded) return;
        _category = (CategoryList.SelectedItem as Facet)?.Category;
        _maker = (MakerList.SelectedItem as Facet)?.Maker;
        Requery(_picked is { } picked ? KeyOf(picked) : null);
    }

    private void OnCardPicked(object sender, SelectionChangedEventArgs e)
    {
        if (!_quiet) ShowPicked((CardList.SelectedItem as LibraryCard)?.Item);
    }

    private void OnCardDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject hit && ItemsControl.ContainerFromElement(CardList, hit) is ListBoxItem && PlaceButton.IsVisible)
            Place();
    }

    /// <summary>A project's change - an undo, a family loaded - shown: the project's part of the catalogue made again.</summary>
    private void OnProjectChanged(object? sender, EventArgs e)
    {
        if (IsLoaded) Dispatcher.BeginInvoke(DispatcherPriority.Background, Recatalogue);
    }

    // ---- the family picked ------------------------------------------------------------

    /// <summary>The project's family of the picked one's name, and whether it is the same family.</summary>
    private (ComponentType? Twin, bool Same) TwinOf(CatalogueItem item)
    {
        if (item.Source == CatalogueSource.Project || FamilyFile.Twin(_document, item.Type.Name) is not { } twin) return (null, false);
        return (twin, FamilyFile.SameAs(ComponentLibrary.ContentOf(item, _document, _scan), FamilyFile.Of(twin, _document)));
    }

    private void ShowPicked(CatalogueItem? item)
    {
        _picked = item;
        DetailPanel.Visibility = item is null ? Visibility.Hidden : Visibility.Visible;
        if (item is null) return;

        var type = item.Type;
        Stage(_shown, item);
        if (!ReferenceEquals(Preview.Document, _shown)) Preview.Document = _shown;
        Preview.Rebuild();
        Preview.Aim(-60, 25);
        Preview.ZoomToFit();

        NameText.Text = type.Name;
        KindText.Text = $"{ComponentCatalogue.CategoryName(type.Kind)} · {(type.Form == ComponentForm.Custom ? "a family of its own" : EnumText.Humanise(type.Form).ToLowerInvariant())}";
        var placed = item.Source == CatalogueSource.Project ? _document.All<Component>().Count(component => component.TypeId == type.Id) : 0;
        WhereText.Text = item.Source switch
        {
            CatalogueSource.Project => placed switch { 0 => "In this project, not placed yet.", 1 => "In this project, placed once.", _ => $"In this project, placed {placed} times." },
            CatalogueSource.Standard => "One of the app's own families, not in this project: Place or Load brings it back in.",
            _ => $"A family file: {item.Path}"
        };

        var (twin, same) = TwinOf(item);
        var clash = twin is not null && !same;
        ClashText.Visibility = twin is null ? Visibility.Collapsed : Visibility.Visible;
        if (twin is not null)
        {
            var uses = _document.All<Component>().Count(component => component.TypeId == twin.Id);
            ClashText.Text = same
                ? "This project has this family already, the same: Place places the project's."
                : $"This project has a family called {twin.Name} that is not the same. Replace the Project's puts this one in its place, and the {Count(uses, "component")} placed from it are then built from this one; Load as a Copy brings it in beside it as {TypeNames.Unique(_document, type.Name.Trim())}.";
        }

        PlaceButton.Visibility = clash ? Visibility.Collapsed : Visibility.Visible;
        LoadButton.Visibility = item.Source != CatalogueSource.Project && twin is null ? Visibility.Visible : Visibility.Collapsed;
        ReplaceButton.Visibility = CopyButton.Visibility = clash ? Visibility.Visible : Visibility.Collapsed;
        SaveButton.Visibility = ExportButton.Visibility = item.Source != CatalogueSource.File ? Visibility.Visible : Visibility.Collapsed;
        ShowFavourite(item);
        ShowFacts(item);
    }

    private static string Count(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";

    private void ShowFavourite(CatalogueItem item) =>
        FavouriteButton.Content = _settings.Favourites.Contains(item.Key, StringComparer.OrdinalIgnoreCase) ? "★ A Favourite" : "☆ Add to Favourites";

    /// <summary>What a maker's page says of it: its size and classification, then its data as Type Properties groups it.</summary>
    private void ShowFacts(CatalogueItem item)
    {
        var type = item.Type;
        FactsPanel.Children.Clear();

        void Heading(string text) => FactsPanel.Children.Add(new TextBlock { Text = text.ToUpperInvariant(), Style = (Style)FindResource("Caption"), Margin = new Thickness(0, 14, 0, 4) });
        void Row(string label, UIElement value)
        {
            var row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = label, Foreground = (Brush)FindResource("Text.Muted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 10, 0) });
            Grid.SetColumn(value, 1);
            row.Children.Add(value);
            FactsPanel.Children.Add(row);
        }

        void Fact(string label, string value) => Row(label, new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap });

        string Length(double millimetres) => ParameterFormatter.Format(ParameterDataType.Length, millimetres);

        Heading("Size");
        Fact("Width x depth x height", $"{Length(type.Width)} x {Length(type.Depth)} x {Length(type.Height)}");
        Fact("Placed", type.Placement switch
        {
            ComponentPlacement.FaceBased => "On the face of a wall",
            ComponentPlacement.WorkPlaneBased => "On a level or a face",
            _ => "Standing on its level"
        } + (type.DefaultElevation > 0 ? $", {Length(type.DefaultElevation)} up" : string.Empty));

        var parameters = type.AllTypeParameters(item.Source == CatalogueSource.Project ? _document : _shown).ToList();

        // What a maker's page leads with: who makes it, which model, what it is, where to read more, what it costs and lasts.
        Heading("Product");
        Fact("Maker", ComponentCatalogue.MakerOf(type));
        if (type.ModelNumber.Trim() is { Length: > 0 } model) Fact("Model", model);
        if (type.Description.Trim() is { Length: > 0 } description) Fact("Description", description);
        if (type.Url.Trim() is { Length: > 0 } url)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var page) && (page.Scheme == Uri.UriSchemeHttp || page.Scheme == Uri.UriSchemeHttps))
            {
                var link = new Button { Content = url, Style = (Style)FindResource("Start.Link"), HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Open the maker's page in the browser" };
                link.Click += (_, _) => OpenLink(page.AbsoluteUri);
                Row("Web page", link);
            }
            else Fact("Web page", url);
        }

        if (type.Cost > 0) Fact("Cost", parameters.FirstOrDefault(parameter => parameter.Name == "Cost")?.DisplayValue ?? type.Cost.ToString("0.00"));
        if (type.PartsWarranty > 0 || type.LabourWarranty > 0)
            Fact("Warranty", string.Join(", ", new[] { (type.PartsWarranty, "parts"), (type.LabourWarranty, "labour") }.Where(entry => entry.Item1 > 0).Select(entry => $"{Years(entry.Item1)} {entry.Item2}"))
                             + (type.WarrantyGuarantor.Trim() is { Length: > 0 } guarantor ? $", from {guarantor}" : string.Empty));
        if (type.ExpectedLife > 0) Fact("Expected life", Years(type.ExpectedLife));

        Heading("Classification");
        var code = type.ClassificationCode ?? string.Empty;
        Fact("Uniclass 2015", code.Length == 0 ? "Not classified" : LibraryClassification.Titles.TryGetValue(code, out var title) ? $"{code} {title}" : code);
        Fact("IFC class", ComponentLibrary.IfcClassOf(type));
        if (type.TypeMark.Trim() is { Length: > 0 } mark) Fact("Type mark", mark);
        if (type.Keynote.Trim() is { Length: > 0 } keynote) Fact("Keynote", keynote);
        if (type.AssemblyCode.Trim() is { Length: > 0 } assembly) Fact("Assembly code", assembly);

        // The rest of its data as Type Properties groups it: what the sections above said, and noughts, left out.
        var said = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Type Name", "Width", "Depth", "Height", "Classification", "Classification Title", "Category" };
        var groups = parameters
            .Where(parameter => parameter.Group is not (ParameterGroup.IdentityData or ParameterGroup.Handover) && !said.Contains(parameter.Name)
                                && parameter.DisplayValue is { Length: > 0 } shown && !Nought.IsMatch(shown))
            .GroupBy(parameter => parameter.Group)
            .OrderBy(group => (int)group.Key);
        foreach (var group in groups)
        {
            Heading(EnumText.Humanise(group.Key));
            foreach (var parameter in group) Fact(parameter.Name, parameter.DisplayValue);
        }

        if (type.Parameters.Count > 0)
        {
            Heading("Family parameters");
            foreach (var parameter in type.Parameters)
                Fact(parameter.Name, (parameter.IsWorkedOut ? $"= {parameter.Formula}" : parameter.Kind == FamilyParameterKind.YesNo ? (parameter.Value != 0 ? "Yes" : "No") : Length(parameter.Value))
                                     + (parameter.Instance ? " (each one's own)" : string.Empty));
        }
    }

    /// <summary>A figure that is nought, in whatever unit: "0", "0 mm", "0.00".</summary>
    private static readonly System.Text.RegularExpressions.Regex Nought = new(@"^0([.,]0+)?(\s*\S+)?$");

    private static string Years(double years) => years == 1 ? "1 year" : $"{years:0.#} years";

    private void OpenLink(string address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
        }
        catch (Exception failure) when (failure is Win32Exception or InvalidOperationException)
        {
            StatusText.Text = $"The page could not be opened: {failure.Message}";
        }
    }

    // ---- the pictures -----------------------------------------------------------------

    /// <summary>A document holding one component of the family alone, its material with it, to be drawn.</summary>
    private void Stage(BimDocument stage, CatalogueItem item)
    {
        stage.Elements.Clear();
        foreach (var type in stage.ElementTypes.ToList()) stage.RemoveType(type);
        foreach (var material in stage.Materials.ToList()) stage.RemoveMaterial(material);
        if (ComponentLibrary.MaterialOf(item, _document, _scan) is { } made) stage.AddMaterial(made);
        stage.AddType(item.Type);
        stage.Add(new Component { TypeId = item.Type.Id, TypeKind = item.Type.Kind });
    }

    private string PictureKey(CatalogueItem item) =>
        ComponentLibrary.ContentOf(item, _document, _scan).Fingerprint + "|" + ComponentLibrary.MaterialOf(item, _document, _scan)?.SurfaceColour;

    /// <summary>The cards with no picture drawn, one at a time as the window is idle, so it can be used meanwhile.</summary>
    private void PaintPictures()
    {
        _toPaint.Clear();
        foreach (var card in _cards.Where(card => card.Picture is null)) _toPaint.Enqueue(card);
        if (_painting || _toPaint.Count == 0) return;
        _painting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, PaintNext);
    }

    private void PaintNext()
    {
        if (!IsLoaded || _toPaint.Count == 0)
        {
            _painting = false;
            return;
        }

        var card = _toPaint.Dequeue();
        if (card.Picture is null)
        {
            try
            {
                var key = PictureKey(card.Item);
                if (!Pictures.TryGetValue(key, out var picture)) Pictures[key] = picture = Paint(card.Item);
                card.Picture = picture;
            }
            catch (Exception failure) when (failure is InvalidOperationException or ArgumentException or OutOfMemoryException)
            {
                Infrastructure.Diagnostics.AppLog.Warning($"The library could not draw {card.Name}.", failure);
                card.Picture = Blank;
            }
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, PaintNext);
    }

    private static readonly BitmapSource Blank = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4);

    /// <summary>A family drawn alone from in front and to one side, as the family editor first shows it.</summary>
    private BitmapSource Paint(CatalogueItem item)
    {
        Stage(_painted, item);
        if (!ReferenceEquals(Painter.Document, _painted)) Painter.Document = _painted;
        Painter.Rebuild();
        Painter.Aim(-60, 25);
        Painter.ZoomToFit();
        return Painter.RenderPicture();
    }

    private void OnLookFrom(object sender, RoutedEventArgs e)
    {
        switch ((sender as Button)?.Content as string)
        {
            case "Front": Preview.LookFrom(-90, 0); break;
            case "Side": Preview.LookFrom(0, 0); break;
            case "Top": Preview.LookFrom(-90, Controls.ModelView.MaxPitch); break;
            default: Preview.LookFrom(-60, 25); break;
        }

        Preview.ZoomToFit();
    }

    // ---- placing, loading and saving -------------------------------------------------------

    private void OnPlace(object sender, RoutedEventArgs e) => Place();

    /// <summary>The family picked put in the Component tool: loaded first if the project does not have it, the project's own if it has the same.</summary>
    public void Place()
    {
        if (_picked is not { } item) return;

        var type = item.Source == CatalogueSource.Project ? item.Type : null;
        if (type is null)
        {
            var (twin, same) = TwinOf(item);
            if (twin is not null && !same) return;
            type = twin ?? Load(item, replace: false);
        }

        if (type is null) return;
        _settings.Recent = ComponentCatalogue.Used(_settings.Recent, item.Key);
        ComponentLibrary.WriteSettings(_settings);
        PlaceRequested?.Invoke(this, type);
    }

    private void OnLoad(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item || Load(item, replace: false) is not { } type) return;
        StatusText.Text = $"{type.Name} loaded into the project: Place puts one down, or it is in the Component tool's list.";
    }

    private void OnReplace(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item) return;
        var placed = FamilyFile.Twin(_document, item.Type.Name) is { } twin ? _document.All<Component>().Count(component => component.TypeId == twin.Id) : 0;
        if (Load(item, replace: true) is not { } type) return;
        StatusText.Text = $"{type.Name} put in the place of the project's: the {Count(placed, "component")} placed from it are built from this one now. Undo puts the old one back.";
    }

    private void OnLoadCopy(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item || Load(item, replace: false) is not { } type) return;
        StatusText.Text = $"Loaded as {type.Name}, beside the project's {item.Type.Name}.";
    }

    /// <summary>A family loaded as one step: in the place of the project's of its name, or beside it.</summary>
    private ComponentType? Load(CatalogueItem item, bool replace)
    {
        var command = FamilyFile.Load(_document, ComponentLibrary.ContentOf(item, _document, _scan), replace);
        _history.Execute(command);
        FamiliesChanged?.Invoke(this, EventArgs.Empty);
        return command.Family;
    }

    private void OnSaveToLibrary(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item) return;
        var folder = _settings.Folders.FirstOrDefault() ?? ComponentLibrary.DefaultFolder;
        if (_settings.Folders.Count == 0)
        {
            _settings.Folders.Add(folder);
            ComponentLibrary.WriteSettings(_settings);
        }

        var path = ComponentLibrary.PathFor(item.Type, folder);
        var there = File.Exists(path);
        if (Save(item, path))
        {
            Rescan();
            StatusText.Text = there ? $"{item.Type.Name} saved over the library's copy: {path}" : $"{item.Type.Name} saved to the library: {path}";
        }
    }

    private void OnSaveToFile(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item) return;
        var dialog = new SaveFileDialog
        {
            Title = "Save a Family File",
            Filter = FamilyFile.FileFilter,
            FileName = ComponentLibrary.FileNameOf(item.Type.Name) + FamilyFile.Extension
        };
        if (dialog.ShowDialog(this) != true) return;
        if (Save(item, dialog.FileName)) StatusText.Text = $"{item.Type.Name} saved to {dialog.FileName}";
    }

    private bool Save(CatalogueItem item, string path)
    {
        try
        {
            FamilyFile.Save(item.Type, item.Source == CatalogueSource.Standard ? ComponentLibrary.StandardLibrary : _document, path);
            return true;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = $"{item.Type.Name} could not be saved: {failure.Message}";
            return false;
        }
    }

    /// <summary>A family file from anywhere shown in the library, picked: to look at, load or place.</summary>
    public void Open(string path)
    {
        var full = Path.GetFullPath(path);
        if (!Opened.Contains(full, StringComparer.OrdinalIgnoreCase)) Opened.Add(full);
        _left.Picked = $"{CatalogueSource.File}|{full}";
        _picked = null;
        (_category, _maker) = (null, null);
        _quiet = true;
        ShowPicker.SelectedIndex = 0;
        SearchBox.Text = string.Empty;
        _quiet = false;
        Rescan();
    }

    private void OnOpenFile(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Open a Family File", Filter = FamilyFile.FileFilter };
        if (dialog.ShowDialog(this) == true) Open(dialog.FileName);
    }

    private void OnFavourite(object sender, RoutedEventArgs e)
    {
        if (_picked is not { } item) return;
        if (_settings.Favourites.RemoveAll(key => string.Equals(key, item.Key, StringComparison.OrdinalIgnoreCase)) == 0) _settings.Favourites.Add(item.Key);
        ComponentLibrary.WriteSettings(_settings);
        foreach (var card in _cards) card.Favourite = _settings.Favourites.Contains(card.Item.Key, StringComparer.OrdinalIgnoreCase);
        ShowFavourite(item);
        if (ShowPicker.SelectedIndex >= 0 && Shows[ShowPicker.SelectedIndex].Show == CatalogueShow.Favourites) Requery(KeyOf(item));
    }

    // ---- the folders ----------------------------------------------------------------

    /// <summary>Another folder looked in.</summary>
    public void AddFolder(string folder)
    {
        if (_settings.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
        _settings.Folders.Add(folder);
        ComponentLibrary.WriteSettings(_settings);
        Rescan();
    }

    private void OnAddFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Add a Library Folder" };
        if (dialog.ShowDialog(this) == true) AddFolder(dialog.FolderName);
    }

    private void OnRemoveFolder(object sender, RoutedEventArgs e)
    {
        if (FolderList.SelectedItem is not string folder) return;
        _settings.Folders.RemoveAll(entry => string.Equals(entry, folder, StringComparison.OrdinalIgnoreCase));
        ComponentLibrary.WriteSettings(_settings);
        Rescan();
    }

    private void OnLookAgain(object sender, RoutedEventArgs e) => Rescan();

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _history.Changed -= OnProjectChanged;
        _left = (SearchBox.Text, _category, _maker,
            Shows[Math.Max(0, ShowPicker.SelectedIndex)].Show, Sorts[Math.Max(0, SortPicker.SelectedIndex)].Sort,
            _picked is { } picked ? KeyOf(picked) : null);
    }

    /// <summary>A category or a maker the families can be narrowed to, with how many it would show.</summary>
    private sealed record Facet(string Label, int Count, BuiltInCategory? Category, string? Maker);
}

/// <summary>A family on a card: its picture once drawn, its name, category and maker, where it is, and whether it is a favourite.</summary>
public sealed class LibraryCard : INotifyPropertyChanged
{
    private ImageSource? _picture;
    private bool _favourite;

    public LibraryCard(CatalogueItem item) => Item = item;

    public CatalogueItem Item { get; }

    public string Name => Item.Type.Name;

    public string Category => ComponentCatalogue.CategoryName(Item.Type.Kind);

    public string Maker => ComponentCatalogue.MakerOf(Item.Type) is var maker && maker == ComponentCatalogue.NoMaker ? "No maker given" : maker;

    public string Badge => Item.Source switch
    {
        CatalogueSource.Project => "In project",
        CatalogueSource.Standard => "App's own",
        _ => "Library file"
    };

    public Brush BadgeBrush => Item.Source switch
    {
        CatalogueSource.Project => Badges[0],
        CatalogueSource.Standard => Badges[1],
        _ => Badges[2]
    };

    private static readonly Brush[] Badges =
    {
        Frozen(Color.FromArgb(0xD8, 0x2E, 0x7D, 0x4F)),
        Frozen(Color.FromArgb(0xD8, 0x5A, 0x5F, 0x6B)),
        Frozen(Color.FromArgb(0xD8, 0x2F, 0x6F, 0xB5))
    };

    private static Brush Frozen(Color colour)
    {
        var brush = new SolidColorBrush(colour);
        brush.Freeze();
        return brush;
    }

    public ImageSource? Picture
    {
        get => _picture;
        set
        {
            _picture = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Picture)));
        }
    }

    public bool Favourite
    {
        get => _favourite;
        set
        {
            if (_favourite == value) return;
            _favourite = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Star)));
        }
    }

    public string Star => _favourite ? "★" : string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;
}
