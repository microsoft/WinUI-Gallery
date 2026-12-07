// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Collections.Generic;
using System.Linq;
using WinUIGallery.Helpers;
using WinUIGallery.Models;

namespace WinUIGallery.Pages;

public sealed partial class HomePage : ItemsPageBase
{
    private Dictionary<string, ControlInfoDataItem>? _itemMap;
    private IReadOnlyList<ControlInfoDataItem>? _recentlyVisitedSamplesList;
    private IReadOnlyList<ControlInfoDataItem>? _recentlyAddedOrUpdatedSamplesList;
    private IReadOnlyList<ControlInfoDataItem>? _favoriteSamplesList;

    public IReadOnlyList<ControlInfoDataItem>? RecentlyVisitedSamplesList
    {
        get => _recentlyVisitedSamplesList;
        private set
        {
            if (!AreSameItems(_recentlyVisitedSamplesList, value))
            {
                _recentlyVisitedSamplesList = value;
                NotifyPropertyChanged();
            }
        }
    }

    public IReadOnlyList<ControlInfoDataItem>? RecentlyAddedOrUpdatedSamplesList
    {
        get => _recentlyAddedOrUpdatedSamplesList;
        private set
        {
            if (_recentlyAddedOrUpdatedSamplesList != value)
            {
                _recentlyAddedOrUpdatedSamplesList = value;
                NotifyPropertyChanged();
            }
        }
    }

    public IReadOnlyList<ControlInfoDataItem>? FavoriteSamplesList
    {
        get => _favoriteSamplesList;
        private set
        {
            if (!AreSameItems(_favoriteSamplesList, value))
            {
                _favoriteSamplesList = value;
                NotifyPropertyChanged();
            }
        }
    }

    public HomePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        ((NavigationViewItem)App.MainWindow.NavigationView.MenuItems.First()).IsSelected = true;

        if (_itemMap is null)
        {
            List<ControlInfoDataItem> allItems = ControlInfoDataSource.Instance.Groups
                .SelectMany(g => g.Items)
                .OrderBy(i => i.Title)
                .ToList();

            Items = allItems;
            _itemMap = allItems.ToDictionary(i => i.UniqueId);
            RecentlyAddedOrUpdatedSamplesList = allItems.Where(i => i.IsNew || i.IsUpdated).ToList();
        }

        RecentlyVisitedSamplesList = GetValidItems(SettingsHelper.Current.RecentlyVisited, isFavorite: false);
        FavoriteSamplesList = GetValidItems(SettingsHelper.Current.Favorites, isFavorite: true);

        VisualStateManager.GoToState(this, RecentlyVisitedSamplesList.Count > 0 ? "Recent" : "NoRecent", true);
        VisualStateManager.GoToState(this, FavoriteSamplesList.Count > 0 ? "Favorites" : "NoFavorites", true);
    }

    public List<ControlInfoDataItem> GetValidItems(List<string> items, bool isFavorite)
    {
        if (Items == null || items == null || items.Count == 0)
            return new List<ControlInfoDataItem>();

        Dictionary<string, ControlInfoDataItem> itemMap = _itemMap ?? Items.ToDictionary(i => i.UniqueId);

        List<ControlInfoDataItem> result = new(items.Count);

        foreach (string id in items)
        {
            if (itemMap.TryGetValue(id, out var item))
            {
                result.Add(item);
            }
            else
            {
                if (isFavorite)
                {
                    SettingsHelper.Current.UpdateFavorites(items => items.Remove(id));
                }
                else
                {
                    SettingsHelper.Current.UpdateRecentlyVisited(items => items.Remove(id));
                }
            }
        }

        return result;
    }

    private static bool AreSameItems(IReadOnlyList<ControlInfoDataItem>? current, IReadOnlyList<ControlInfoDataItem>? next)
    {
        if (ReferenceEquals(current, next))
        {
            return true;
        }

        if (current is null || next is null || current.Count != next.Count)
        {
            return false;
        }

        for (int i = 0; i < current.Count; i++)
        {
            if (!ReferenceEquals(current[i], next[i]))
            {
                return false;
            }
        }

        return true;
    }
}