// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Windows.Storage;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using WinUIGallery.Helpers;
using WinUIGallery.Models;
using WinUIGallery.Pages;

namespace WinUIGallery;

public sealed partial class MainWindow : Window
{
    private static readonly bool _enableAutomationHelpers =
        string.Equals(Environment.GetEnvironmentVariable("WINUIGALLERY_AUTOMATION_HELPERS"), "1", StringComparison.Ordinal);

    public Windows.System.VirtualKey ArrowKey;
    public Microsoft.UI.Dispatching.DispatcherQueue dispatcherQueue;

    public bool IsAutomationHelpersLoaded => _enableAutomationHelpers;

    private object? FindName(string name) => (Content as FrameworkElement)?.FindName(name);

    private MenuFlyout? _navItemContextFlyout;
    private MenuFlyoutItem? _navItemCopyLinkMenuItem;

    public NavigationView NavigationView
    {
        get { return NavigationViewControl; }
    }

    public Action? NavigationViewLoaded { get; set; }

    private OverlappedPresenter? WindowPresenter { get; }

    private OverlappedPresenterState CurrentWindowState { get; set; }

    public MainWindow()
    {
        this.InitializeComponent();
        SetWindowProperties();
        RootGrid.ActualThemeChanged += (_, _) => TitleBarHelper.ApplySystemThemeToCaptionButtons(this, RootGrid.ActualTheme);
        dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        // Workaround for WinUI issue #9934:
        // https://github.com/microsoft/microsoft-ui-xaml/issues/9934.
        // See `AdjustNavigationViewMargin()` for implementation details.
        if (AppWindow.Presenter is OverlappedPresenter windowPresenter)
        {
            WindowPresenter = windowPresenter;
            CurrentWindowState = WindowPresenter.State;
            AdjustNavigationViewMargin(force: true);
            AppWindow.Changed += (_, _) => AdjustNavigationViewMargin();
        }

        InitializePlacementPersistence();
    }

    private void InitializePlacementPersistence()
    {
        if (NativeMethods.IsAppPackaged)
        {
            // Experimental API that automatically persists the window's placement.
            PlacementId = "MainWindow";
            return;
        }

        // Automatic window placement requires package identity, so unpackaged builds
        // fall back to saving only the window size.
        InitializeSizePersistence();
    }

    private void InitializeSizePersistence()
    {
        ApplicationData appData = ApplicationData.GetForUnpackaged(ProcessInfoHelper.Publisher, ProcessInfoHelper.ProductName);

        const string containerName = "MainWindow_Settings";
        const string valueName = "SavedSize";

        if (appData.LocalSettings.Containers.TryGetValue(containerName, out var settingsContainer) &&
            settingsContainer.Values.TryGetValue(valueName, out object? value) &&
            value is Size savedSize)
        {
            Width = savedSize.Width;
            Height = savedSize.Height;
        }

        Size lastSize = new Size(Width, Height);

        SizeChanged += (s, e) =>
        {
            lastSize = new Size(Width, Height);
        };

        Closed += (s, e) =>
        {
            ApplicationDataContainer appDataContainer = appData.LocalSettings.CreateContainer(containerName, ApplicationDataCreateDisposition.Always);
            appDataContainer.Values[valueName] = lastSize;
        };
    }

    // Adjusts the NavigationView margin based on the window state
    // to fix the gap between the caption buttons and the NavigationView.
    // Use `force = true` to ensure adjustment on the first call.
    private void AdjustNavigationViewMargin(bool? force = null)
    {
        if (WindowPresenter is null ||
            (WindowPresenter.State == CurrentWindowState && force is not true))
        {
            return;
        }

        NavigationView.Margin = WindowPresenter.State == OverlappedPresenterState.Maximized
            ? new Thickness(0, -1, 0, 0)
            : new Thickness(0, -2, 0, 0);
        CurrentWindowState = WindowPresenter.State;
    }

    private void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        NavigationOrientationHelper.UpdateNavigationViewForElement(NavigationOrientationHelper.IsLeftMode());
        TitleBarHelper.ApplySystemThemeToCaptionButtons(this, RootGrid.ActualTheme);
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        PointerPointProperties props = e.GetCurrentPoint(null).Properties;

        if (props.IsXButton1Pressed)
        {
            if (rootFrame.CanGoBack)
            {
                rootFrame.GoBack();
                e.Handled = true;
            }
        }
        else if (props.IsXButton2Pressed)
        {
            if (rootFrame.CanGoForward)
            {
                rootFrame.GoForward();
                e.Handled = true;
            }
        }
    }

    private void SetWindowProperties()
    {
#if DEBUG || DEBUG_UNPACKAGED
        this.Title = "WinUI Gallery Dev";
        titleBar.Subtitle = "Dev";
#else
        this.Title = "WinUI Gallery";
#endif
        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(titleBar);
        this.AppWindow.SetIcon("Assets/Tiles/GalleryIcon.ico");
        this.AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        MinWidth = 640;
        MinHeight = 500;
    }

    private void OnPaneDisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
    {
        if (sender.PaneDisplayMode == NavigationViewPaneDisplayMode.Top)
        {
            titleBar.IsPaneToggleButtonVisible = false;
        }
        else
        {
            titleBar.IsPaneToggleButtonVisible = true;
        }
    }

    /// <summary>
    /// Gets the frame of the StartupWindow.
    /// </summary>
    /// <returns>The frame of the StartupWindow.</returns>
    /// <exception cref="Exception">Thrown if the window doesn't have a frame with the name "rootFrame".</exception>
    public Frame GetRootFrame()
    {
        SuspensionManager.RegisterFrame(rootFrame, "AppFrame");
        rootFrame.Language = Windows.Globalization.ApplicationLanguages.Languages[0];
        rootFrame.NavigationFailed += OnNavigationFailed;
        return rootFrame;
    }

    /// <summary>
    /// Invoked when Navigation to a certain page fails
    /// </summary>
    /// <param name="sender">The Frame which failed navigation</param>
    /// <param name="e">Details about the navigation failure</param>
    void OnNavigationFailed(object sender, NavigationFailedEventArgs e)
    {
        throw new Exception("Failed to load Page " + e.SourcePageType.FullName);
    }

    // Wraps a call to rootFrame.Navigate to give the Page a way to know which NavigationRootPage is navigating.
    // Please call this function rather than rootFrame.Navigate to navigate the rootFrame.
    public void Navigate(Type pageType, object? targetPageArguments = null, NavigationTransitionInfo? navigationTransitionInfo = null)
    {
        rootFrame.Navigate(pageType, targetPageArguments, navigationTransitionInfo);

        // Ensure the NavigationView selection is set to the correct item to mark the sample's page as visited
        if (pageType.Equals(typeof(ItemPage)) && targetPageArguments != null)
        {
            // Mark the item sample's page visited
            SettingsHelper.Current.UpdateRecentlyVisited(items => items.AddAsFirst(targetPageArguments.ToString() ?? "", SettingsHelper.MaxRecentlyVisitedSamples));
        }
    }

    public void EnsureNavigationSelection(string id)
    {
        foreach (object rawGroup in this.NavigationView.MenuItems)
        {
            if (rawGroup is NavigationViewItem group)
            {
                foreach (object rawItem in group.MenuItems)
                {
                    if (rawItem is NavigationViewItem item)
                    {
                        if ((string)item.Tag == id)
                        {
                            group.IsExpanded = true;
                            NavigationView.SelectedItem = item;
                            item.IsSelected = true;
                            return;
                        }
                        else if (item.MenuItems.Count > 0)
                        {
                            foreach (var rawInnerItem in item.MenuItems)
                            {
                                if (rawInnerItem is NavigationViewItem innerItem)
                                {
                                    if ((string)innerItem.Tag == id)
                                    {
                                        group.IsExpanded = true;
                                        item.IsExpanded = true;
                                        NavigationView.SelectedItem = innerItem;
                                        innerItem.IsSelected = true;
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    public void AddNavigationMenuItems()
    {
        DataTemplate navigationItemContentTemplate = (DataTemplate)NavigationViewControl.Resources["NavigationItemContentTemplate"];

        foreach (var group in ControlInfoDataSource.Instance.Groups.OrderBy(i => i.Title).Where(i => !i.IsSpecialSection))
        {
            var itemGroup = new NavigationViewItem() { Content = group.Title, Tag = group.UniqueId, DataContext = group, Icon = GetIcon(group.IconGlyph) };
            itemGroup.ContextRequested += OnNavigationItemContextRequested;

            AutomationProperties.SetName(itemGroup, group.Title);
            AutomationProperties.SetAutomationId(itemGroup, group.UniqueId);

            foreach (var item in group.Items)
            {
                var itemInGroup = new NavigationViewItem()
                {
                    IsEnabled = item.IncludedInBuild,
                    Content = item,
                    ContentTemplate = navigationItemContentTemplate,
                    DataContext = item,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Tag = item.UniqueId,
                };
                itemInGroup.ContextRequested += OnNavigationItemContextRequested;

                itemGroup.MenuItems.Add(itemInGroup);
                AutomationProperties.SetName(itemInGroup, item.IsExperimental ? $"{item.Title}, Experimental" : item.Title);
                AutomationProperties.SetAutomationId(itemInGroup, item.UniqueId);
            }

            NavigationViewControl.MenuItems.Add(itemGroup);
        }

        Home.Loaded += OnHomeMenuItemLoaded;
    }

    private void OnNavigationItemContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        if (sender is not NavigationViewItem navItem)
        {
            return;
        }

        string? copyText = navItem.DataContext switch
        {
            ControlInfoDataItem item => $"Copy Link to {item.Title} sample",
            ControlInfoDataGroup group => $"Copy Link to {group.Title} samples",
            _ => null,
        };

        if (copyText is null)
        {
            return;
        }

        if (_navItemContextFlyout is null || _navItemCopyLinkMenuItem is null)
        {
            _navItemCopyLinkMenuItem = new MenuFlyoutItem()
            {
                Icon = new FontIcon() { Glyph = "\uE8C8" },
            };
            _navItemCopyLinkMenuItem.Click += OnMenuFlyoutItemClick;
            _navItemContextFlyout = new MenuFlyout() { Items = { _navItemCopyLinkMenuItem } };
        }

        _navItemCopyLinkMenuItem.Text = copyText;
        _navItemCopyLinkMenuItem.Tag = navItem.DataContext;

        FlyoutShowOptions showOptions = new();
        if (args.TryGetPosition(navItem, out Point position))
        {
            showOptions.Position = position;
        }

        _navItemContextFlyout.ShowAt(navItem, showOptions);
        args.Handled = true;
    }

    private void OnMenuFlyoutItemClick(object sender, RoutedEventArgs e)
    {
        switch ((sender as MenuFlyoutItem)?.Tag)
        {
            case ControlInfoDataItem item:
                ProtocolActivationClipboardHelper.Copy(item);
                return;
            case ControlInfoDataGroup group:
                ProtocolActivationClipboardHelper.Copy(group);
                return;
        }
    }

    private static IconElement GetIcon(string imagePath)
    {
        return imagePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ?
                    (IconElement)new BitmapIcon() { UriSource = new Uri(imagePath, UriKind.RelativeOrAbsolute), ShowAsMonochrome = false } :
                    (IconElement)new FontIcon()
                    {
                        Glyph = imagePath
                    };
    }

    private void OnHomeMenuItemLoaded(object sender, RoutedEventArgs e)
    {
        if (NavigationViewControl.DisplayMode == NavigationViewDisplayMode.Expanded)
        {
            controlsSearchBox.Focus(FocusState.Keyboard);
        }
    }

    private async void OnNavigationViewControlLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is NavigationView navigationView)
        {
            navigationView.RegisterPropertyChangedCallback(NavigationView.IsPaneOpenProperty, OnIsPaneOpenChanged);
        }

        if (NavigationViewLoaded is not null)
        {
            // Delay necessary to ensure NavigationView visual state can match deep-linked navigation.
            await Task.Delay(500);
            NavigationViewLoaded?.Invoke();
        }
    }

    private void OnIsPaneOpenChanged(DependencyObject sender, DependencyProperty dp)
    {
        if (sender is not NavigationView navigationView)
        {
            return;
        }

        var announcementText = navigationView.IsPaneOpen ? "Navigation Pane Opened" : "Navigation Pane Closed";

        UIHelper.AnnounceActionForAccessibility(navigationView, announcementText, "NavigationViewPaneIsOpenChangeNotificationId");
    }

    private void OnNavigationViewSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            if (rootFrame.CurrentSourcePageType != typeof(SettingsPage))
            {
                Navigate(typeof(SettingsPage));
            }
        }
        else
        {
            var selectedItem = args.SelectedItemContainer;
            if (selectedItem == AllControlsItem)
            {
                if (rootFrame.CurrentSourcePageType != typeof(AllControlsPage))
                {
                    Navigate(typeof(AllControlsPage));
                }
            }
            else if (selectedItem == Home)
            {
                if (rootFrame.CurrentSourcePageType != typeof(HomePage))
                {
                    Navigate(typeof(HomePage));
                }
            }
            else if (selectedItem == ColorItem)
            {
                Navigate(typeof(ItemPage), "Color");
            }
            else if (selectedItem == GeometryItem)
            {
                Navigate(typeof(ItemPage), "Geometry");
            }
            else if (selectedItem == IconographyItem)
            {
                Navigate(typeof(ItemPage), "Iconography");
            }
            else if (selectedItem == SpacingItem)
            {
                Navigate(typeof(ItemPage), "Spacing");
            }
            else if (selectedItem == TypographyItem)
            {
                Navigate(typeof(ItemPage), "Typography");
            }
            else if (selectedItem == AccessibilityScreenReaderPage)
            {
                Navigate(typeof(ItemPage), "AccessibilityScreenReader");
            }
            else if (selectedItem == AccessibilityKeyboardPage)
            {
                Navigate(typeof(ItemPage), "AccessibilityKeyboard");
            }
            else if (selectedItem == AccessibilityContrastPage)
            {
                Navigate(typeof(ItemPage), "AccessibilityColorContrast");
            }
            else if (selectedItem == XamlResourcesPage)
            {
                Navigate(typeof(ItemPage), "XamlResources");
            }
            else if (selectedItem == XamlStylesPage)
            {
                Navigate(typeof(ItemPage), "XamlStyles");
            }
            else if (selectedItem == BindingPage)
            {
                Navigate(typeof(ItemPage), "Binding");
            }
            else if (selectedItem == TemplatesPage)
            {
                Navigate(typeof(ItemPage), "Templates");
            }
            else if (selectedItem == CustomUserControlsPage)
            {
                Navigate(typeof(ItemPage), "CustomUserControls");
            }
            else if (selectedItem == CustomXamlConditionalsPage)
            {
                Navigate(typeof(ItemPage), "CustomXamlConditionals");
            }
            else if (selectedItem == ScratchPadPage)
            {
                Navigate(typeof(ItemPage), "ScratchPad");
            }
            else
            {
                if (selectedItem.DataContext is ControlInfoDataGroup)
                {
                    var itemId = ((ControlInfoDataGroup)selectedItem.DataContext).UniqueId;
                    Navigate(typeof(SectionPage), itemId);
                }
                else if (selectedItem.DataContext is ControlInfoDataItem)
                {
                    var item = (ControlInfoDataItem)selectedItem.DataContext;
                    Navigate(typeof(ItemPage), item.UniqueId);
                }
            }
        }
    }

    private void OnRootFrameNavigated(object sender, NavigationEventArgs e)
    {
        if (TestContentLoadedCheckBox is not null)
        {
            TestContentLoadedCheckBox.IsChecked = true;
        }
    }

    private void OnRootFrameNavigating(object sender, NavigatingCancelEventArgs e)
    {
        if (TestContentLoadedCheckBox is not null)
        {
            TestContentLoadedCheckBox.IsChecked = false;
        }
    }

    private void OnControlsSearchBoxTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            var suggestions = new List<ControlInfoDataItem>();

            var querySplit = sender.Text.Split(" ");
            foreach (var group in ControlInfoDataSource.Instance.Groups)
            {
                var matchingItems = group.Items.Where(
                    item =>
                    {
                        // Idea: check for every word entered (separated by space) if it is in the name, 
                        // e.g. for query "split button" the only result should "SplitButton" since its the only query to contain "split" and "button"
                        // If any of the sub tokens is not in the string, we ignore the item. So the search gets more precise with more words
                        bool flag = item.IncludedInBuild;
                        foreach (string queryToken in querySplit)
                        {
                            // Check if token is not in the title or any of the search tags
                            bool tokenMatches = item.Title.IndexOf(queryToken, StringComparison.CurrentCultureIgnoreCase) >= 0
                                || item.Tags.Any(tag => tag.IndexOf(queryToken, StringComparison.CurrentCultureIgnoreCase) >= 0);
                            if (!tokenMatches)
                            {
                                // Token is not in string, so we ignore this item.
                                flag = false;
                            }
                        }
                        return flag;
                    });
                foreach (var item in matchingItems)
                {
                    suggestions.Add(item);
                }
            }
            if (suggestions.Count > 0)
            {
                controlsSearchBox.ItemsSource = suggestions.OrderByDescending(i => i.Title.StartsWith(sender.Text, StringComparison.CurrentCultureIgnoreCase)).ThenBy(i => i.Title).ToList();
            }
            else
            {
                controlsSearchBox.ItemsSource = new string[] { "No results found" };
            }
        }
    }

    private void OnControlsSearchBoxQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (args.ChosenSuggestion is ControlInfoDataItem infoDataItem)
        {
            var hasChangedSelection = EnsureItemIsVisibleInNavigation(infoDataItem.Title);

            // In case the menu selection has changed, it means that it has triggered
            // the selection changed event, that will navigate to the page already
            if (!hasChangedSelection)
            {
                Navigate(typeof(ItemPage), infoDataItem.UniqueId);
            }
        }
        else if (!string.IsNullOrEmpty(args.QueryText))
        {
            Navigate(typeof(SearchResultsPage), args.QueryText);
        }
    }

    public bool EnsureItemIsVisibleInNavigation(string name)
    {
        bool changedSelection = false;
        foreach (object rawItem in NavigationView.MenuItems)
        {
            // Check if we encountered the separator
            if (rawItem is not NavigationViewItem item)
            {
                // Skipping this item
                continue;
            }

            // Check if we are this category
            if ((string)item.Content == name)
            {
                NavigationView.SelectedItem = item;
                changedSelection = true;
            }
            // We are not :/
            else
            {
                // Maybe one of our items is?
                if (item.MenuItems.Count != 0)
                {
                    foreach (NavigationViewItem child in item.MenuItems)
                    {
                        if (child.DataContext is ControlInfoDataItem childData && childData.Title == name)
                        {
                            // We are the item corresponding to the selected one, update selection!

                            // Deal with differences in displaymodes
                            if (NavigationView.PaneDisplayMode == NavigationViewPaneDisplayMode.Top)
                            {
                                // In Topmode, the child is not visible, so set parent as selected
                                // Everything else does not work unfortunately
                                NavigationView.SelectedItem = item;
                                item.StartBringIntoView();
                            }
                            else
                            {
                                // Expand so we animate
                                item.IsExpanded = true;
                                // Ensure parent is expanded so we actually show the selection indicator
                                NavigationView.UpdateLayout();
                                // Set selected item
                                NavigationView.SelectedItem = child;
                                child.StartBringIntoView();
                            }
                            // Set to true to also skip out of outer for loop
                            changedSelection = true;
                            // Break out of child iteration for loop
                            break;
                        }
                    }
                }
            }
            // We updated selection, break here!
            if (changedSelection)
            {
                break;
            }
        }
        return changedSelection;
    }
    private void CtrlF_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        controlsSearchBox.Focus(FocusState.Programmatic);
    }

    #region Helpers for test automation

    private static string _error = string.Empty;
    private static string _log = string.Empty;

    private async void WaitForIdleInvokerButton_Click(object sender, RoutedEventArgs e)
    {
        _idleStateEnteredCheckBox.IsChecked = false;
        await Windows.System.Threading.ThreadPool.RunAsync(WaitForIdleWorker);

        _logReportingTextBox.Text = _log;

        if (_error.Length == 0)
        {
            _idleStateEnteredCheckBox.IsChecked = true;
        }
        else
        {
            // Setting Text will raise a property-changed event, so even if we
            // immediately set it back to the empty string, we'll still get the
            // error-reported event that we can detect and handle.
            _errorReportingTextBox.Text = _error;
            _errorReportingTextBox.Text = string.Empty;

            _error = string.Empty;
        }
    }

    private static void WaitForIdleWorker(IAsyncAction action)
    {
        _error = IdleSynchronizer.TryWait(out _log);
    }

    private void CloseAppInvokerButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        Application.Current.Exit();
    }

    private void GoBackInvokerButton_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        if (this.rootFrame.CanGoBack)
        {
            this.rootFrame.GoBack();
        }
    }

    private void WaitForDebuggerInvokerButton_Click(object sender, RoutedEventArgs e)
    {
        DebuggerAttachedCheckBox.IsChecked = false;

        var dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();

        var workItem = new Windows.System.Threading.WorkItemHandler((IAsyncAction _) =>
        {
            while (!Windows.Win32.PInvoke.IsDebuggerPresent())
            {
                Thread.Sleep(1000);
            }

            Windows.Win32.PInvoke.DebugBreak();

            dispatcherQueue.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                new Microsoft.UI.Dispatching.DispatcherQueueHandler(() =>
                {
                    DebuggerAttachedCheckBox.IsChecked = true;
                }));
        });

        var asyncAction = Windows.System.Threading.ThreadPool.RunAsync(workItem);
    }

    #endregion

    private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        NavigationViewControl.IsPaneOpen = !NavigationViewControl.IsPaneOpen;
    }

    private void TitleBar_BackRequested(TitleBar sender, object args)
    {
        if (this.rootFrame.CanGoBack)
        {
            this.rootFrame.GoBack();
        }
    }
}