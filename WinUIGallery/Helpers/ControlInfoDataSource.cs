// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using WinUIGallery.Models;

namespace WinUIGallery.Helpers;

/// <summary>
/// Creates a collection of groups and items with content read from a static json file.
///
/// ControlInfoSource initializes with data read from a static json file included in the
/// project.  This provides sample data at both design-time and run-time.
/// </summary>
public sealed partial class ControlInfoDataSource
{
    private static readonly object _lock = new();
    private Task? _loadTask;

    #region Singleton

    private static readonly ControlInfoDataSource _instance;

    public static ControlInfoDataSource Instance
    {
        get
        {
            return _instance;
        }
    }

    static ControlInfoDataSource()
    {
        _instance = new ControlInfoDataSource();
    }

    private ControlInfoDataSource() { }

    #endregion

    private readonly IList<ControlInfoDataGroup> _groups = new List<ControlInfoDataGroup>();
    private readonly Dictionary<string, ControlInfoDataGroup> _groupsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ControlInfoDataItem> _itemsById = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ControlInfoDataGroup> _groupByItemId = new(StringComparer.Ordinal);

    public IList<ControlInfoDataGroup> Groups
    {
        get { return _groups; }
    }

    public async Task<IEnumerable<ControlInfoDataGroup>> GetGroupsAsync()
    {
        await _instance.GetControlInfoDataAsync();

        return _instance.Groups;
    }

    public static async Task<ControlInfoDataGroup?> GetGroupAsync(string uniqueId)
    {
        await _instance.GetControlInfoDataAsync();
        return _instance._groupsById.TryGetValue(uniqueId, out ControlInfoDataGroup? group) ? group : null;
    }

    public static async Task<ControlInfoDataItem?> GetItemAsync(string uniqueId)
    {
        await _instance.GetControlInfoDataAsync();
        return _instance._itemsById.TryGetValue(uniqueId, out ControlInfoDataItem? item) ? item : null;
    }

    public static async Task<ControlInfoDataGroup?> GetGroupFromItemAsync(string uniqueId)
    {
        await _instance.GetControlInfoDataAsync();
        return _instance._groupByItemId.TryGetValue(uniqueId, out ControlInfoDataGroup? group) ? group : null;
    }

    private Task GetControlInfoDataAsync()
    {
        lock (_lock)
        {
            if (_groups.Count != 0)
            {
                return Task.CompletedTask;
            }

            _loadTask ??= Task.Run(LoadControlInfoDataCoreAsync);
            return _loadTask;
        }
    }

    private async Task LoadControlInfoDataCoreAsync()
    {
        Root? controlInfoDataGroup;
        await using (Stream stream = await FileLoader.OpenReadStreamAsync("SampleSupport/Data/ControlInfoData.json").ConfigureAwait(false))
        {
            controlInfoDataGroup = await JsonSerializer.DeserializeAsync(stream, RootContext.Default.Root).ConfigureAwait(false);
        }

        if (controlInfoDataGroup is null)
        {
            return;
        }

        lock (_lock)
        {
            if (_groups.Count != 0)
            {
                return;
            }

            HashSet<string> addedTitles = new(StringComparer.Ordinal);
            foreach (ControlInfoDataGroup group in controlInfoDataGroup.Groups)
            {
                List<ControlInfoDataItem> includedItems = new(group.Items.Count);
                foreach (ControlInfoDataItem item in group.Items)
                {
                    string badgeString = item switch
                    {
                        { IsExperimental: true } => "Experimental",
                        { IsNew: true } => "New",
                        { IsUpdated: true } => "Updated",
                        { IsPreview: true } => "Preview",
                        _ => string.Empty,
                    };

                    NavigationPageMappings.PageDictionary.TryGetValue("WinUIGallery.ControlPages." + item.UniqueId + "Page", out Type? pageType);

                    item.BadgeString = badgeString;
                    item.IncludedInBuild = pageType is not null;
                    item.ImagePath ??= "ms-appx:///Assets/ControlImages/Placeholder.png";

                    if (item.IncludedInBuild)
                    {
                        includedItems.Add(item);
                    }
                }

                group.Items = new(includedItems);

                if (addedTitles.Add(group.Title))
                {
                    Groups.Add(group);
                    _groupsById.TryAdd(group.UniqueId, group);
                    foreach (ControlInfoDataItem item in group.Items)
                    {
                        _itemsById.TryAdd(item.UniqueId, item);
                        _groupByItemId.TryAdd(item.UniqueId, group);
                    }
                }
            }
        }
    }
}
