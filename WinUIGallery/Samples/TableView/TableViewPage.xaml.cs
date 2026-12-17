// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Tabular;
using Microsoft.UI.Xaml.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using Windows.ApplicationModel.DataTransfer;
using WinUIGallery.Helpers;

namespace WinUIGallery.ControlPages;

public sealed partial class TableViewPage : Page
{
    private readonly TableViewSource _filteringGroupingSource = TableViewSource.From(TableViewSampleItem.CreateItems(12));
    private readonly TableViewSource _hierarchySource = TableViewSource.From(TableViewHierarchyItem.CreateItems());
    private readonly ObservableCollection<TableViewLiveItem> _liveItems = TableViewLiveItem.CreateItems();
    private readonly TableViewSource _liveSource;
    private readonly DispatcherTimer _liveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _liveIsNested;
    private TableViewColumn? _headerMenuColumn;
    private readonly List<ItemsRepeater> _rowRepeaters = [];
    private TableViewSampleItem? _editingItem;

    public ObservableCollection<TableViewSampleItem> BasicItems { get; } = TableViewSampleItem.CreateItems();
    public ObservableCollection<TableViewSampleItem> CustomColumnItems { get; } = TableViewSampleItem.CreateItems();
    public ObservableCollection<TableViewSampleItem> EditingItems { get; } = TableViewSampleItem.CreateItems();
    public ObservableCollection<TableViewSampleItem> ContextMenuItems { get; } = TableViewSampleItem.CreateItems();
    public ObservableCollection<TableViewSampleItem> PresentationItems { get; } = TableViewSampleItem.CreateItems(1000);

    private static bool _tabularResourcesLoaded;

    private static void EnsureTabularResources()
    {
        if (_tabularResourcesLoaded)
        {
            return;
        }

        Application.Current.Resources.MergedDictionaries.Add(new TabularControlsResources());
        _tabularResourcesLoaded = true;
    }

    public TableViewPage()
    {
        EnsureTabularResources();

        // With IsLiveShaping, a PropertyChanged on an item re-applies the sort, filter, grouping, and
        // hierarchy, so the row moves and the selection follows it. It's off by default.
        _liveSource = TableViewSource.From(_liveItems);
        _liveSource.IsLiveShaping = true;

        InitializeComponent();
        ApplyRowBanding();
        FilteringGroupingTable.ItemsSource = _filteringGroupingSource;
        ApplyGrouping();
        HierarchyTable.ItemsSource = _hierarchySource;
        ApplyHierarchy();
        LiveDataTable.ItemsSource = _liveSource;
        LiveDataTable.Loaded += LiveDataTable_Loaded;
        LiveDataTable.Unloaded += LiveDataTable_Unloaded;
        _liveTimer.Tick += LiveTimer_Tick;

        TableView[] tables = [BasicTable, FilteringGroupingTable, HierarchyTable, CustomColumnsTable, EditingTable, ContextMenuTable, LiveDataTable, PresentationTable];
        foreach (TableView table in tables)
        {
            table.Loaded += TableView_Loaded;
        }

        Unloaded += TableViewPage_Unloaded;
    }

    private void TableView_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TableView table)
        {
            return;
        }

        ItemsRepeater? rowsRepeater = table.GetDescendantsOfType<ItemsRepeater>()
            .FirstOrDefault(element => element.Name == "PART_RowsRepeater");
        if (rowsRepeater is null)
        {
            return;
        }

        if (!_rowRepeaters.Contains(rowsRepeater))
        {
            _rowRepeaters.Add(rowsRepeater);
            rowsRepeater.ElementPrepared += RowsRepeater_ElementPrepared;
        }

        foreach (TableViewRow row in rowsRepeater.GetDescendantsOfType<TableViewRow>())
        {
            BindRowAutomationName(row);
        }
    }

    private static void RowsRepeater_ElementPrepared(ItemsRepeater sender, ItemsRepeaterElementPreparedEventArgs args)
    {
        if (args.Element is TableViewRow row)
        {
            BindRowAutomationName(row);
        }
    }

    private static void BindRowAutomationName(TableViewRow row)
    {
        row.SetBinding(
            AutomationProperties.NameProperty,
            new Binding
            {
                Mode = BindingMode.OneWay,
                Path = new PropertyPath(nameof(TableViewSampleItem.AutomationName)),
            });
    }

    private void TableViewPage_Unloaded(object sender, RoutedEventArgs e)
    {
        foreach (ItemsRepeater rowsRepeater in _rowRepeaters)
        {
            rowsRepeater.ElementPrepared -= RowsRepeater_ElementPrepared;
        }

        _rowRepeaters.Clear();
    }

    private void BasicTable_SelectionChanged(TableView sender, SelectionChangedEventArgs args)
    {
        SelectionStatusText.Text = sender.SelectedItem is TableViewSampleItem item
            ? $"Selected: {item.Name} (ID {item.Id})."
            : "No row selected.";
    }

    private void SelectionModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SelectionModeComboBox.SelectedItem is ComboBoxItem { Tag: string selectionMode })
        {
            BasicTable.SelectionMode = Enum.Parse<TableViewSelectionMode>(selectionMode);
        }
    }

    private void BasicTable_Sorted(TableView sender, TableViewSortedEventArgs args)
    {
        SortStatusText.Text = args.Direction == SortDirection.None
            ? "Rows are in source order."
            : $"Sorted by {args.Column.Header}, {args.Direction.ToString().ToLowerInvariant()}.";
    }

    private void FreezeFirstColumnToggle_Toggled(object sender, RoutedEventArgs e)
    {
        BasicIdColumn.FrozenEdge = FreezeFirstColumnToggle.IsOn
            ? TableViewFrozenEdge.Leading
            : TableViewFrozenEdge.None;
    }

    private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string text = FilterBox.Text.Trim();
        if (text.Length == 0)
        {
            _filteringGroupingSource.ClearFilter();
            return;
        }

        _filteringGroupingSource.Filter(item => item is TableViewSampleItem sampleItem &&
            (sampleItem.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) ||
             sampleItem.Category.Contains(text, StringComparison.CurrentCultureIgnoreCase)));
    }

    private void GroupByComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyGrouping();
    }

    private void ApplyGrouping()
    {
        // SelectionChanged can run before the named ComboBox is initialized.
        if (GroupByComboBox is null)
        {
            return;
        }

        if (GroupByComboBox.SelectedIndex == 1)
        {
            _filteringGroupingSource.GroupBy(item => ((TableViewSampleItem)item).Category);
        }
        else
        {
            _filteringGroupingSource.ClearGroupBy();
        }
    }

    private void ExpandAllGroups_Click(object sender, RoutedEventArgs e)
    {
        FilteringGroupingTable.ExpandAllGroups();
    }

    private void CollapseAllGroups_Click(object sender, RoutedEventArgs e)
    {
        FilteringGroupingTable.CollapseAllGroups();
    }

    private void ApplyHierarchy()
    {
        // A null parent key makes a top-level row.
        _hierarchySource.ParentBy(
            item => ((TableViewHierarchyItem)item).Id,
            item => ((TableViewHierarchyItem)item).ParentId);
    }

    private void HierarchyFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        string text = HierarchyFilterBox.Text.Trim();
        if (text.Length == 0)
        {
            _hierarchySource.ClearFilter();
            return;
        }

        // Matching rows keep their ancestors, which stay expanded while the filter is active.
        _hierarchySource.Filter(item => item is TableViewHierarchyItem hierarchyItem &&
            hierarchyItem.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    private void ExpandAllRows_Click(object sender, RoutedEventArgs e)
    {
        HierarchyTable.ExpandAllRows();
    }

    private void CollapseAllRows_Click(object sender, RoutedEventArgs e)
    {
        HierarchyTable.CollapseAllRows();
    }

    private void EditingTable_BeginningEdit(TableView sender, TableViewBeginningEditEventArgs args)
    {
        if (args.Item is TableViewSampleItem item)
        {
            SetEditingItem(item);
            ClearValidationMessage();
        }
    }

    private void EditingTable_CellEditEnding(TableView sender, TableViewCellEditEndingEventArgs args)
    {
        ClearValidationMessage();
        QueueEditCleanup(sender);
    }

    private void EditingItem_ErrorsChanged(object? sender, DataErrorsChangedEventArgs e)
    {
        if (sender is not TableViewSampleItem item)
        {
            return;
        }

        foreach (object error in item.GetErrors(e.PropertyName))
        {
            ValidationInfoBar.Message = error + " Enter a name or press Esc to cancel the edit.";
            ValidationInfoBar.IsOpen = true;
            break;
        }
    }

    private void QueueEditCleanup(TableView table)
    {
        // CellEditEnding runs before the control finishes committing or rolling back the value.
        if (!table.DispatcherQueue.TryEnqueue(() =>
            {
                if (!table.IsEditing)
                {
                    SetEditingItem(null);
                    ClearValidationMessage();
                }
            }))
        {
            SetEditingItem(null);
        }
    }

    private void EditingTable_Unloaded(object sender, RoutedEventArgs e)
    {
        SetEditingItem(null);
    }

    private void SetEditingItem(TableViewSampleItem? item)
    {
        if (_editingItem == item)
        {
            return;
        }

        if (_editingItem is not null)
        {
            _editingItem.ErrorsChanged -= EditingItem_ErrorsChanged;
        }

        _editingItem = item;

        if (_editingItem is not null)
        {
            _editingItem.ErrorsChanged += EditingItem_ErrorsChanged;
        }
    }

    private void ClearValidationMessage()
    {
        ValidationInfoBar.IsOpen = false;
        ValidationInfoBar.Message = string.Empty;
    }

    private void CopyName_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TableViewSampleItem item })
        {
            CopyToClipboard(item.Name);
        }
    }

    private void CopyRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TableViewSampleItem item })
        {
            CopyToClipboard($"{item.Id}\t{item.Name}\t{item.Category}\t{item.Value}");
        }
    }

    private void NextCategory_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TableViewSampleItem item })
        {
            string[] categories = ["Alpha", "Beta", "Gamma"];
            item.Category = categories[(Array.IndexOf(categories, item.Category) + 1) % categories.Length];
            ContextMenuStatusText.Text = $"Moved {item.Name} to {item.Category}.";
        }
    }

    private void RemoveRow_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: TableViewSampleItem item } && ContextMenuItems.Remove(item))
        {
            ContextMenuStatusText.Text = $"Removed {item.Name}.";
        }
    }

    private void RestoreItems_Click(object sender, RoutedEventArgs e)
    {
        ContextMenuItems.Clear();
        foreach (TableViewSampleItem item in TableViewSampleItem.CreateItems())
        {
            ContextMenuItems.Add(item);
        }

        ContextMenuStatusText.Text = "Restored all items.";
    }

    private void HeaderMenu_Opening(object sender, object e)
    {
        MenuFlyout menu = (MenuFlyout)sender;
        _headerMenuColumn = ContextMenuTable.Columns.First(column => column.HeaderContextFlyout == menu);
        if (menu.Items[0] is MenuFlyoutItem hideItem)
        {
            hideItem.Text = $"Hide {_headerMenuColumn?.Header}";
            hideItem.IsEnabled = _headerMenuColumn is not null &&
                ContextMenuTable.Columns.Count(column => column.Visibility == Visibility.Visible) > 1;
        }
    }

    private void HideColumn_Click(object sender, RoutedEventArgs e)
    {
        if (_headerMenuColumn is not null)
        {
            _headerMenuColumn.Visibility = Visibility.Collapsed;
            ContextMenuStatusText.Text = $"Hid the {_headerMenuColumn.Header} column.";
        }
    }

    private void ShowAllColumns_Click(object sender, RoutedEventArgs e)
    {
        foreach (TableViewColumn column in ContextMenuTable.Columns)
        {
            column.Visibility = Visibility.Visible;
        }

        ContextMenuStatusText.Text = "Showed all columns.";
    }

    private void CopyToClipboard(string text)
    {
        DataPackage package = new();
        package.SetText(text);
        Clipboard.SetContent(package);
        ContextMenuStatusText.Text = $"Copied \"{text}\".";
    }

    private void LiveDataTable_Loaded(object sender, RoutedEventArgs e)
    {
        if (LiveDataTable.Columns.All(column => column.SortDirection == SortDirection.None))
        {
            LiveDataTable.SortByColumn(LiveValueColumn, SortDirection.Descending);
        }

        if (LiveUpdatesToggle.IsOn)
        {
            _liveTimer.Start();
        }
    }

    private void LiveDataTable_Unloaded(object sender, RoutedEventArgs e)
    {
        _liveTimer.Stop();
    }

    private void LiveTimer_Tick(object? sender, object e)
    {
        for (int i = 0; i < 3; i++)
        {
            _liveItems[Random.Shared.Next(_liveItems.Count)].Update(Random.Shared.Next(-15, 16));
        }
    }

    private void LiveShapingModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ApplyLiveShaping();
    }

    private void ApplyLiveShaping()
    {
        // SelectionChanged can run before the named controls are initialized.
        if (LiveShapingModeComboBox?.SelectedItem is not ComboBoxItem { Tag: string mode } || LiveDataTable is null)
        {
            return;
        }

        bool nested = mode is "Hierarchy" or "GroupedHierarchy";
        bool grouped = mode is "Grouped" or "GroupedHierarchy";

        // A second ParentBy replaces the relation and resets expansion, so declare it only once.
        if (nested && !_liveIsNested)
        {
            _liveSource.ParentBy(
                item => ((TableViewLiveItem)item).Id,
                item => ((TableViewLiveItem)item).ParentId);
        }
        else if (!nested && _liveIsNested)
        {
            _liveSource.ClearParentBy();
        }

        _liveIsNested = nested;

        // Grouping buckets only the top-level rows; each keeps its nested rows when its trend changes.
        if (grouped)
        {
            _liveSource.GroupBy(item => ((TableViewLiveItem)item).Trend);
        }
        else
        {
            _liveSource.ClearGroupBy();
        }

        if (nested)
        {
            LiveDataTable.ExpandAllRows();
        }
    }

    private void LiveUpdatesToggle_Toggled(object sender, RoutedEventArgs e)
    {
        // Toggled can run while InitializeComponent applies IsOn; Loaded starts the timer then.
        if (LiveUpdatesToggle.IsOn && LiveDataTable is { IsLoaded: true })
        {
            _liveTimer.Start();
        }
        else
        {
            _liveTimer.Stop();
        }
    }

    private void LiveShapingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        // Off: cells still update, but rows keep their place until the next sort or filter.
        if (LiveShapingToggle is not null)
        {
            _liveSource.IsLiveShaping = LiveShapingToggle.IsOn;
        }
    }

    private void LiveFilterToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (LiveFilterToggle.IsOn)
        {
            _liveSource.Filter(item => ((TableViewLiveItem)item).Value >= 50);
        }
        else
        {
            _liveSource.ClearFilter();
        }
    }

    private void DensityComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DensityComboBox.SelectedItem is ComboBoxItem { Tag: string density })
        {
            PresentationTable.Density = Enum.Parse<TableViewDensity>(density);
        }
    }

    private void GridLinesComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GridLinesComboBox.SelectedItem is ComboBoxItem { Tag: string visibility })
        {
            PresentationTable.GridLinesVisibility = Enum.Parse<TableViewGridLinesVisibility>(visibility);
        }
    }

    private void RowBandingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        ApplyRowBanding();
    }

    private void ApplyRowBanding()
    {
        if (PresentationTable is null || RowBandingToggle is null)
        {
            return;
        }

        if (RowBandingToggle.IsOn)
        {
            // Equivalent to {ThemeResource SubtleFillColorSecondaryBrush}, so the brush updates when the theme changes.
            PresentationTable.SetThemeResourceBinding(TableView.AlternatingRowBackgroundProperty, "SubtleFillColorSecondaryBrush");
        }
        else
        {
            PresentationTable.AlternatingRowBackground = null;
        }

        RowBandingToggle.Tag = RowBandingToggle.IsOn
            ? "ThemeResource SubtleFillColorSecondaryBrush"
            : "x:Null";
    }

    private void EmptyStateToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (EmptyStateToggle.IsOn)
        {
            PresentationItems.Clear();
        }
        else if (PresentationItems.Count == 0)
        {
            foreach (TableViewSampleItem item in TableViewSampleItem.CreateItems(1000))
            {
                PresentationItems.Add(item);
            }
        }
    }
}