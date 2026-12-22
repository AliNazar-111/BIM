using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace BIMDesigner.UI;

/// <summary>
/// The Project Browser kept, not rebuilt (round 254): each refresh builds what it is to show, then merges that into what is
/// shown - an entry that is the same one (the same thing behind it, or the same name where nothing is) kept and given the new
/// text, only what has changed made anew. Rebuilt whole after every edit, it cost seconds on a large building: every entry
/// taken out and put back, its style looked up, the tree walked, and every program reading the screen told of each.
/// </summary>
public partial class MainWindow
{
    /// <summary>What an entry does when picked or double-clicked, kept beside it so an entry kept does what the new one would.</summary>
    private sealed class BrowserEntry
    {
        public MouseButtonEventHandler? Picked;
        public MouseButtonEventHandler? DoublePicked;
        public bool Hooked;

        /// <summary>Whether it was asked to be open, and picked, when last built: the user's opening and picking stand until that changes.</summary>
        public bool? WantedOpen;
        public bool? WantedPicked;
    }

    private static readonly ConditionalWeakTable<TreeViewItem, BrowserEntry> BrowserEntries = new();

    /// <summary>Stands for an entry's contents not yet worked out - an area plan scheme's storeys, measured only once it is opened.</summary>
    private static readonly object NotYetWorkedOut = new();

    private static BrowserEntry EntryOf(TreeViewItem item) => BrowserEntries.GetValue(item, _ => new BrowserEntry());

    /// <summary>What picking an entry does - given the entry picked.</summary>
    private static void OnPicked(TreeViewItem item, MouseButtonEventHandler handler)
    {
        var entry = EntryOf(item);
        entry.Picked = handler;
        Hook(item, entry);
    }

    /// <summary>What double-clicking an entry does - given the entry.</summary>
    private static void OnDoublePicked(TreeViewItem item, MouseButtonEventHandler handler)
    {
        var entry = EntryOf(item);
        entry.DoublePicked = handler;
        Hook(item, entry);
    }

    private static void Hook(TreeViewItem item, BrowserEntry entry)
    {
        if (entry.Hooked) return;
        entry.Hooked = true;
        item.MouseLeftButtonUp += (sender, args) => EntryOf((TreeViewItem)sender).Picked?.Invoke(sender, args);
        item.MouseDoubleClick += (sender, args) => EntryOf((TreeViewItem)sender).DoublePicked?.Invoke(sender, args);
    }

    /// <summary>The entry shown by these names, from the project's down; none where it is not shown.</summary>
    private TreeViewItem? ShownEntry(params string[] path)
    {
        if (ProjectBrowser.Items.Count == 0 || ProjectBrowser.Items[0] is not TreeViewItem at) return null;
        foreach (var name in path)
        {
            at = at.Items.OfType<TreeViewItem>().FirstOrDefault(item => item.Header as string == name)!;
            if (at is null) return null;
        }

        return at;
    }

    /// <summary>Puts what the browser is to show in place of what it shows, keeping each entry that is the same one.</summary>
    private void ShowInBrowser(TreeViewItem project)
    {
        if (ProjectBrowser.Items.Count == 1 && ProjectBrowser.Items[0] is TreeViewItem shown)
        {
            Merge(shown, project);
            return;
        }

        ProjectBrowser.Items.Clear();
        Remember(project);
        ProjectBrowser.Items.Add(project);
    }

    /// <summary>Whether two entries are the same one: the same thing behind them, or with nothing behind them, the same name.</summary>
    private static bool SameEntry(TreeViewItem shown, TreeViewItem fresh) =>
        Equals(shown.Tag, fresh.Tag) && (shown.Tag is not null || Equals(shown.Header, fresh.Header));

    private static readonly DependencyProperty[] Carried =
    [
        HeaderedItemsControl.HeaderProperty, FrameworkElement.TagProperty, Control.FontWeightProperty, Control.FontStyleProperty, Control.ForegroundProperty,
        UIElement.IsEnabledProperty, FrameworkElement.ContextMenuProperty, FrameworkElement.ToolTipProperty
    ];

    /// <summary>One entry made to show what a new one does - its text and what it does, and its entries in turn.</summary>
    private static void Merge(TreeViewItem shown, TreeViewItem fresh)
    {
        foreach (var property in Carried)
        {
            var value = fresh.ReadLocalValue(property);
            if (value == DependencyProperty.UnsetValue)
            {
                if (shown.ReadLocalValue(property) != DependencyProperty.UnsetValue) shown.ClearValue(property);
            }
            else if (!Equals(shown.GetValue(property), value)) shown.SetValue(property, value);
        }

        var (to, from) = (EntryOf(shown), EntryOf(fresh));
        to.Picked = from.Picked;
        to.DoublePicked = from.DoublePicked;
        if (to.Picked is not null || to.DoublePicked is not null) Hook(shown, to);

        // Opened or picked as it was asked to be only where that has changed - the user's own stands.
        if (to.WantedOpen != fresh.IsExpanded) shown.IsExpanded = fresh.IsExpanded;
        if (to.WantedPicked != fresh.IsSelected && shown.IsSelected != fresh.IsSelected) shown.IsSelected = fresh.IsSelected;
        to.WantedOpen = fresh.IsExpanded;
        to.WantedPicked = fresh.IsSelected;

        var incoming = fresh.Items.OfType<TreeViewItem>().ToList();
        fresh.Items.Clear();
        for (var i = 0; i < incoming.Count; i++)
        {
            var next = incoming[i];
            if (i < shown.Items.Count && shown.Items[i] is TreeViewItem kept && SameEntry(kept, next))
            {
                Merge(kept, next);
                continue;
            }

            // Not the same: the one shown here, if it comes later, moved up; otherwise the new one put in.
            var later = -1;
            for (var j = i + 1; j < shown.Items.Count; j++)
                if (shown.Items[j] is TreeViewItem candidate && SameEntry(candidate, next)) { later = j; break; }
            if (later >= 0)
            {
                var moved = (TreeViewItem)shown.Items[later];
                shown.Items.RemoveAt(later);
                shown.Items.Insert(i, moved);
                Merge(moved, next);
            }
            else
            {
                Remember(next);
                shown.Items.Insert(i, next);
            }
        }

        while (shown.Items.Count > incoming.Count) shown.Items.RemoveAt(shown.Items.Count - 1);
    }

    /// <summary>A new entry's asked-for opening and picking noted, all the way down, so a later refresh knows the user's from its own.</summary>
    private static void Remember(TreeViewItem item)
    {
        var entry = EntryOf(item);
        entry.WantedOpen = item.IsExpanded;
        entry.WantedPicked = item.IsSelected;
        foreach (var child in item.Items.OfType<TreeViewItem>()) Remember(child);
    }

    /// <summary>An entry opened with contents not worked out yet in it, or in an entry open inside it - an area plan scheme's: the browser refreshed to work them out.</summary>
    private void OnBrowserEntryOpened(object sender, RoutedEventArgs args)
    {
        static bool Waiting(TreeViewItem item) => item.Items.OfType<TreeViewItem>().Any(child => ReferenceEquals(child.Tag, NotYetWorkedOut) || child.IsExpanded && Waiting(child));
        if (args.OriginalSource is TreeViewItem opened && Waiting(opened)) Dispatcher.BeginInvoke(RefreshProjectBrowser);
    }
}
