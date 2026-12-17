// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using WinUIGallery.Controls;
using WinUIGallery.Helpers;
using WinUIGallery.Models;

namespace WinUIGallery.Pages;

/// <summary>
/// A page that displays details for a single item within a group.
/// </summary>
public sealed partial class ItemPage : Page
{
    private static readonly ConcurrentDictionary<Type, MethodInfo?> _onNavigatedFromCache = new();
    private static string WinUIBaseUrl = "https://github.com/microsoft/microsoft-ui-xaml/tree/main/controls/dev";
    private static string GalleryBaseUrl = "https://github.com/microsoft/WinUI-Gallery/tree/main/WinUIGallery/Samples/";

    public ControlInfoDataItem? Item
    {
        get { return _item; }
        set { _item = value; }
    }

    private ControlInfoDataItem? _item;
    private ElementTheme? _currentElementTheme;

    public ItemPage()
    {
        this.InitializeComponent();
        Loaded += (s, e) => SetInitialVisuals();
    }

    public void SetInitialVisuals()
    {
        pageHeader.ToggleThemeAction = OnToggleTheme;
        App.MainWindow.NavigationViewLoaded = OnNavigationViewLoaded;
        this.Focus(FocusState.Programmatic);
    }

    private void OnNavigationViewLoaded()
    {
        if (this.Item is not null)
        {
            App.MainWindow.EnsureNavigationSelection(this.Item.UniqueId);
        }
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is string uniqueId)
        {
            var group = await ControlInfoDataSource.GetGroupFromItemAsync(uniqueId);
            var item = group?.Items.FirstOrDefault(x => x.UniqueId.Equals(uniqueId));

            if (item != null)
            {
                Item = item;

                // Load control page into frame.
                NavigationPageMappings.PageDictionary.TryGetValue("WinUIGallery.ControlPages." + item.UniqueId + "Page", out Type? pageType);
                
                if (pageType != null && group != null)
                {
                    // Attach Navigated event to add RepositionThemeTransition after navigation
                    contentFrame.Navigated += ContentFrame_Navigated;
                    var pageName = $"{item.UniqueId}/{pageType.Name}";
                    pageHeader.SetControlSourceLink(WinUIBaseUrl, item.SourcePath);
                    pageHeader.SetSamplePageSourceLinks(GalleryBaseUrl, pageName);
                    System.Diagnostics.Debug.WriteLine(string.Format("[ItemPage] Navigate to {0}", pageType.ToString()));
                    this.contentFrame.Navigate(pageType);
                }
                App.MainWindow.EnsureNavigationSelection(item.UniqueId);

                if (contentFrame.Content is Page loadedPage && PageScrollBehaviorHelper.GetSuppressHostScrolling(loadedPage))
                {
                    // Disabling page scrolling, as the page itself will have ScrollViewers to handle specific scrolling use cases
                    svPanel.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
                }
            }
        }
        base.OnNavigatedTo(e);
    }

    private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is Page loadedPage)
        {
            // Add RepositionThemeTransition to the root Panel of the loaded page
            if (loadedPage.Content is Panel panel)
            {
                if (panel.ChildrenTransitions == null)
                {
                    panel.ChildrenTransitions = new TransitionCollection();
                }

                // Insure we don't add duplicate RepositionThemeTransition
                bool hasReposition = false;
                foreach (var t in panel.ChildrenTransitions)
                {
                    if (t is RepositionThemeTransition)
                    {
                        hasReposition = true;
                        break;
                    }
                }

                if (!hasReposition)
                {
                    panel.ChildrenTransitions.Add(new RepositionThemeTransition());
                }
            }
        }
        contentFrame.Navigated -= ContentFrame_Navigated; // Cleanup event handler
    }

    protected override void OnNavigatingFrom(NavigatingCancelEventArgs e)
    {
        if (_currentElementTheme.HasValue)
        {
            SetControlExamplesTheme(ThemeHelper.ActualTheme);
            _currentElementTheme = null;
        }
        base.OnNavigatingFrom(e);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        App.MainWindow.NavigationViewLoaded = null;
        pageHeader.ToggleThemeAction = null;
        pageHeader.CopyLinkAction = null;

        // We use cached reflection to call an overridden OnNavigatedFrom when the user leaves this page.
        // See this PR for more information: https://github.com/microsoft/WinUI-Gallery/pull/145
        if (contentFrame.Content is Page innerPage)
        {
            MethodInfo? dynMethod = _onNavigatedFromCache.GetOrAdd(innerPage.GetType(), FindOverriddenOnNavigatedFrom);
            dynMethod?.Invoke(innerPage, new object[] { e });
        }

        base.OnNavigatedFrom(e);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Page subclasses preserve protected OnNavigatedFrom overrides.")]
    private static MethodInfo? FindOverriddenOnNavigatedFrom(Type type)
    {
        MethodInfo? method = type.GetMethod("OnNavigatedFrom", BindingFlags.NonPublic | BindingFlags.Instance);
        return method?.DeclaringType == typeof(Page) ? null : method;
    }

    public static ItemPage? GetForElement(object obj)
    {
        UIElement element = (UIElement)obj;
        Window? window = WindowHelper.GetWindowForElement(element);
        if (window != null)
        {
            return (ItemPage)window.Content;
        }
        return null;
    }

    private void OnToggleTheme()
    {
        var currentElementTheme = ((_currentElementTheme ?? ElementTheme.Default) == ElementTheme.Default) ? ThemeHelper.ActualTheme : _currentElementTheme;
        var newTheme = currentElementTheme == ElementTheme.Dark ? ElementTheme.Light : ElementTheme.Dark;
        SetControlExamplesTheme(newTheme);
    }

    private void SetControlExamplesTheme(ElementTheme theme)
    {
        var controlExamples = (this.contentFrame.Content as UIElement)?.GetDescendantsOfType<SampleThemeListener>();

        if (controlExamples != null)
        {
            _currentElementTheme = theme;
            foreach (var controlExample in controlExamples)
            {
                controlExample.RequestedTheme = theme;
            }
            if (controlExamples.Count() == 0)
            {
                this.RequestedTheme = theme;
            }
        }
    }
}
