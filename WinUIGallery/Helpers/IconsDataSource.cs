// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using WinUIGallery.Models;

namespace WinUIGallery.Helpers;
internal partial class IconsDataSource
{
    public static IconsDataSource Instance { get; } = new();

    public static List<IconData> Icons => Instance.icons;

    private List<IconData> icons = new();
    private Task<List<IconData>>? _loadTask;

    private IconsDataSource() { }

    public object _lock = new();

    public Task<List<IconData>> LoadIcons()
    {
        lock (_lock)
        {
            if (icons.Count != 0)
            {
                return Task.FromResult(icons);
            }

            _loadTask ??= Task.Run(LoadIconsCoreAsync);
            return _loadTask;
        }
    }

    private async Task<List<IconData>> LoadIconsCoreAsync()
    {
        List<IconData>? loadedIcons;
        await using (Stream stream = await FileLoader.OpenReadStreamAsync("Samples/Iconography/IconsData.json").ConfigureAwait(false))
        {
            loadedIcons = await JsonSerializer.DeserializeAsync(stream, IconDataListContext.Default.ListIconData).ConfigureAwait(false);
        }

        lock (_lock)
        {
            if (icons.Count == 0 && loadedIcons is not null)
            {
                icons = loadedIcons;
            }

            return icons;
        }
    }
}
