// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Composition;
using Microsoft.UI.Content;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace WinUIGallery.ControlPages;

public sealed partial class ContentIslandPage : Page
{
    private sealed class IslandEntry(ChildSiteLink childSiteLink, Rectangle rect, EventHandler<object?> layoutUpdatedHandler)
    {
        public ChildSiteLink ChildSiteLink { get; } = childSiteLink;

        public HelmetScenario.HelmetIsland? HelmetIsland { get; set; }

        public Rectangle Rect { get; } = rect;

        public EventHandler<object?> LayoutUpdatedHandler { get; } = layoutUpdatedHandler;
    }

    private readonly List<IslandEntry> _islandEntries = [];
    private Task<HelmetScenario.HelmetModelAssets>? _sharedAssetsTask;
    private HelmetScenario.HelmetModelAssets? _sharedAssets;
    private int _loadGeneration;

    public ContentIslandPage()
    {
        InitializeComponent();
        Unloaded += OnUnloaded;
    }

    private int NextHostElementIndex { get; set; } = 0;

    private async void LoadModel_Click(object sender, RoutedEventArgs e)
    {
        _rectanglePanel.Visibility = Visibility.Visible;
        await LoadModel();
    }

    private Rectangle? GetNextHostElement()
    {
        if (NextHostElementIndex < _rectanglePanel.Children.Count)
        {
            return ((Rectangle)_rectanglePanel.Children[NextHostElementIndex++]);
        }

        return null;
    }

    public async Task LoadModel()
    {
        ContentIsland parentIsland = XamlRoot.ContentIsland;

        Rectangle? rect = GetNextHostElement();
        if (rect == null)
        {
            return;
        }

        ContainerVisual placementVisual = (ContainerVisual)ElementCompositionPreview.GetElementVisual(rect);
        Vector2 size = rect.ActualSize;

        // The ChildSiteLink must live as long as the visual connection between parent and child islands.
#pragma warning disable CA2000 // Dispose objects before losing scope
        ChildSiteLink childSiteLink = ChildSiteLink.Create(parentIsland, placementVisual);
#pragma warning restore CA2000

        // We also need to keep the offset of the ChildContentLink within the parent ContentIsland in sync
        // with that of the placementElement for UIA to work correctly.
        EventHandler<object?> layoutUpdatedEventHandler = new((s, e) =>
        {
            // NOTE: Do as little work in here as possible because it gets called for every
            // xaml layout change on this thread!
            var transform = rect.TransformToVisual(null);
            Windows.Foundation.Point point = transform.TransformPoint(new Windows.Foundation.Point(0, 0));
            childSiteLink.LocalToParentTransformMatrix = System.Numerics.Matrix4x4.CreateTranslation(
                (float)(point.X),
                (float)(point.Y),
                0);
        });
        rect.LayoutUpdated += layoutUpdatedEventHandler;
        layoutUpdatedEventHandler.Invoke(null, null);

        placementVisual.Size = size;
        childSiteLink.ActualSize = size;

        // Track the entry before the await so OnUnloaded can dispose it even if the page
        // is navigated away while the island is still loading.
        IslandEntry entry = new(childSiteLink, rect, layoutUpdatedEventHandler);
        _islandEntries.Add(entry);

        int generation = _loadGeneration;
        Task<HelmetScenario.HelmetModelAssets> assetsTask =
            _sharedAssetsTask ??= HelmetScenario.LoadAssetsAsync(placementVisual.Compositor);

        HelmetScenario.HelmetModelAssets assets;
        try
        {
            assets = await assetsTask;
        }
        catch
        {
            if (generation == _loadGeneration)
            {
                _sharedAssetsTask = null;
                entry.Rect.LayoutUpdated -= entry.LayoutUpdatedHandler;
                entry.ChildSiteLink.Dispose();
                _islandEntries.Remove(entry);
            }

            throw;
        }

        if (generation != _loadGeneration || childSiteLink.IsClosed)
        {
            // The page was unloaded while the shared assets were loading; release them immediately.
            assets.Dispose();
            return;
        }

        _sharedAssets = assets;

        // The HelmetIsland is connected to the ChildSiteLink and disposed in OnUnloaded.
#pragma warning disable CA2000 // Dispose objects before losing scope
        HelmetScenario.HelmetIsland helmetIsland = HelmetScenario.CreateIsland(placementVisual.Compositor, assets);
#pragma warning restore CA2000
        entry.HelmetIsland = helmetIsland;
        childSiteLink.Connect(helmetIsland.Island);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _loadGeneration++;

        foreach (IslandEntry entry in _islandEntries)
        {
            entry.Rect.LayoutUpdated -= entry.LayoutUpdatedHandler;
            entry.ChildSiteLink.Dispose();
            entry.HelmetIsland?.Dispose();
        }

        _islandEntries.Clear();
        NextHostElementIndex = 0;

        _sharedAssets?.Dispose();
        _sharedAssets = null;

        if (_sharedAssetsTask is { IsCompletedSuccessfully: true } completedTask)
        {
            completedTask.Result.Dispose();
        }

        _sharedAssetsTask = null;
    }
}