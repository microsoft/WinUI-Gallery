//*********************************************************
//
// Copyright (c) Microsoft. All rights reserved.
// THIS CODE IS PROVIDED *AS IS* WITHOUT WARRANTY OF
// ANY KIND, EITHER EXPRESS OR IMPLIED, INCLUDING ANY
// IMPLIED WARRANTIES OF FITNESS FOR A PARTICULAR
// PURPOSE, MERCHANTABILITY, OR NON-INFRINGEMENT.
//
//*********************************************************
using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AppUIBasics.Common;
using AppUIBasics.Data;
using AppUIBasics.Helper;
using Windows.ApplicationModel.Activation;
using Windows.Foundation.Metadata;
using Windows.System.Profile;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace AppUIBasics
{
    /// <summary>
    /// Provides application-specific behavior to supplement the default Application class.
    /// </summary>
    sealed partial class App : Application
    {
        private bool _closePreparationInProgress;
        private bool _closePreparationCompleted;
        // Completes when OnLaunched has shown the first page. Activations redirected from other
        // processes wait for it, and then for each other (see OnRedirectedActivation).
        private readonly TaskCompletionSource _launched = new TaskCompletionSource();
        private Task _activation;

        /// <summary>
        /// Initializes the singleton Application object.  This is the first line of authored code
        /// executed, and as such is the logical equivalent of main() or WinMain().
        /// </summary>
        public App()
        {
            this.InitializeComponent();
            _activation = _launched.Task;
            

            if (ApiInformation.IsApiContractPresent("Windows.Foundation.UniversalApiContract", 6))
            {
                this.FocusVisualKind = AnalyticsInfo.VersionInfo.DeviceFamily == "Xbox" ? FocusVisualKind.Reveal : FocusVisualKind.HighVisibility;
            }
        }

        public void EnableSound(bool withSpatial = false)
        {
            ElementSoundPlayer.State = ElementSoundPlayerState.On;

            if(!withSpatial)
                ElementSoundPlayer.SpatialAudioMode = ElementSpatialAudioMode.Off;
            else
                ElementSoundPlayer.SpatialAudioMode = ElementSpatialAudioMode.On;
        }

        public static TEnum GetEnum<TEnum>(string text) where TEnum : struct
        {
            if (!typeof(TEnum).GetTypeInfo().IsEnum)
            {
                throw new InvalidOperationException("Generic parameter 'TEnum' must be an enum.");
            }
            return (TEnum)Enum.Parse(typeof(TEnum), text);
        }

        /// <summary>
        /// Invoked when the application starts, including protocol and file activation.
        /// </summary>
        /// <param name="args">Details about the launch request and process.</param>
        protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            if (MainWindow == null)
            {
                MainWindow = new global::Microsoft.UI.Xaml.Window();
                MainWindow.Title = global::Windows.ApplicationModel.Package.Current.DisplayName;
                MainWindow.AppWindow.Closing += MainWindow_Closing;
            }
#if DEBUG
            //if (System.Diagnostics.Debugger.IsAttached)
            //{
            //    this.DebugSettings.EnableFrameRateCounter = true;
            //}

            if (System.Diagnostics.Debugger.IsAttached)
            {
                this.DebugSettings.BindingFailed += DebugSettings_BindingFailed;
            }
#endif
            //draw into the title bar
            global::AppUIBasics.App.MainWindow.ExtendsContentIntoTitleBar = true;
            MainWindowPlacement.Restore(MainWindow.AppWindow);

            var activation = Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs();
            try
            {
                await EnsureWindow(ActivationInfo.From((IActivatedEventArgs)activation.Data));
            }
            finally
            {
                _launched.TrySetResult();
            }
        }

        private void DebugSettings_BindingFailed(object sender, BindingFailedEventArgs e)
        {
            
        }

        /// <summary>
        /// What EnsureWindow needs from an activation. A redirected activation is copied into this as soon as it
        /// arrives (see Program.cs): its arguments belong to the process that redirected it, which exits right
        /// after, and reading them later fails with RPC_S_SERVER_UNAVAILABLE.
        /// </summary>
        internal sealed record ActivationInfo(ActivationKind Kind, ApplicationExecutionState PreviousExecutionState, string Arguments, Uri Uri)
        {
            internal static ActivationInfo From(IActivatedEventArgs args) => new(
                args.Kind,
                args.PreviousExecutionState,
                (args as ILaunchActivatedEventArgs)?.Arguments,
                (args as IProtocolActivatedEventArgs)?.Uri);
        }

        private async Task EnsureWindow(ActivationInfo args)
        {
            // No matter what our destination is, we're going to need control data loaded - let's knock that out now.
            // We'll never need to do this again.
            await ControlInfoDataSource.Instance.GetGroupsAsync();

            Frame rootFrame = GetRootFrame();

            ThemeHelper.Initialize();

            if (args.PreviousExecutionState == ApplicationExecutionState.Terminated
                    || args.PreviousExecutionState == ApplicationExecutionState.Suspended)
            {
                try
                {
                    await SuspensionManager.RestoreAsync();
                }
                catch (SuspensionManagerException)
                {
                    //Something went wrong restoring state.
                    //Assume there is no state and continue
                }

                MainWindowPlacement.MaximizeIfClosedMaximized(MainWindow.AppWindow);
                global::AppUIBasics.App.MainWindow.Activate();

                UpdateNavigationBasedOnSelectedPage(rootFrame);
                return;
            }

            Type targetPageType = typeof(NewControlsPage);
            string targetPageArguments = string.Empty;

            if (args.Kind == ActivationKind.Launch)
            {
                targetPageArguments = args.Arguments;
            }
            else if (args.Kind == ActivationKind.Protocol)
            {
                Match match;

                string targetId = string.Empty;

                switch (args.Uri?.AbsoluteUri)
                {
                    case string s when IsMatching(s, "(/*)category/(.*)"):
                        targetId = match.Groups[2]?.ToString();
                        if (targetId == "AllControls")
                        {
                            targetPageType = typeof(AllControlsPage);
                        }
                        else if (targetId == "NewControls")
                        {
                            targetPageType = typeof(NewControlsPage);
                        }
                        else if (ControlInfoDataSource.Instance.Groups.Any(g => g.UniqueId == targetId))
                        {
                            targetPageType = typeof(SectionPage);
                        }
                        break;

                    case string s when IsMatching(s, "(/*)item/(.*)"):
                        targetId = match.Groups[2]?.ToString();
                        if (ControlInfoDataSource.Instance.Groups.Any(g => g.Items.Any(i => i.UniqueId == targetId)))
                        {
                            targetPageType = typeof(ItemPage);
                        }
                        break;
                }

                targetPageArguments = targetId;

                bool IsMatching(string parent, string expression)
                {
                    match = Regex.Match(parent, expression);
                    return match.Success;
                }
            }

            rootFrame.Navigate(targetPageType, targetPageArguments);

            if (targetPageType == typeof(NewControlsPage))
            {
                ((Microsoft.UI.Xaml.Controls.NavigationViewItem)((NavigationRootPage)global::AppUIBasics.App.MainWindow.Content).NavigationView.MenuItems[0]).IsSelected = true;
            }
            else if (targetPageType == typeof(ItemPage))
            {
                NavigationRootPage.Current.EnsureNavigationSelection(targetPageArguments);
            }

            // Ensure the current window is active
            MainWindowPlacement.MaximizeIfClosedMaximized(MainWindow.AppWindow);
            global::AppUIBasics.App.MainWindow.Activate();
        }

        /// <summary>
        /// Handles a launch or winui2gallery: link that another process passed to this one (see Program.cs).
        /// UWP raised OnLaunched or OnActivated in the running instance for these.
        /// </summary>
        internal async void OnRedirectedActivation(ActivationInfo activation)
        {
            // Handle one activation at a time, after start-up has finished. EnsureWindow is not safe to
            // run twice at once: both runs would load the control data and add every group twice.
            Task previous = _activation;
            var current = new TaskCompletionSource();
            _activation = current.Task;
            try
            {
                await previous;

                if (MainWindow?.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter
                    && presenter.State == Microsoft.UI.Windowing.OverlappedPresenterState.Minimized)
                {
                    presenter.Restore();
                }

                await EnsureWindow(activation);
            }
            finally
            {
                current.SetResult();
            }
        }

        private static void UpdateNavigationBasedOnSelectedPage(Frame rootFrame)
        {
            // Check if we brought back an ItemPage
            if (rootFrame.Content is ItemPage itemPage)
            {
                // We did, so bring the selected item back into view
                string name = itemPage.Item.Title;
                if (global::AppUIBasics.App.MainWindow.Content is NavigationRootPage nav)
                {
                    // Finally brings back into view the correct item.
                    // But first: Update page layout!
                    nav.EnsureItemIsVisibleInNavigation(name);
                }
            }
        }

        private Frame GetRootFrame()
        {
            Frame rootFrame;
            if (!(global::AppUIBasics.App.MainWindow.Content is NavigationRootPage rootPage))
            {
                rootPage = new NavigationRootPage();
                rootFrame = (Frame)rootPage.FindName("rootFrame");
                if (rootFrame == null)
                {
                    throw new Exception("Root frame not found");
                }
                SuspensionManager.RegisterFrame(rootFrame, "AppFrame");
                rootFrame.Language = Windows.Globalization.ApplicationLanguages.Languages[0];
                rootFrame.NavigationFailed += OnNavigationFailed;

                global::AppUIBasics.App.MainWindow.Content = rootPage;
                global::AppUIBasics.App.MainWindow.SystemBackdrop = new global::Microsoft.UI.Xaml.Media.MicaBackdrop();
            }
            else
            {
                rootFrame = (Frame)rootPage.FindName("rootFrame");
            }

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

        private async Task PrepareForCloseAsync()
        {
            await SuspensionManager.SaveAsync();
            UpdateNavigationBasedOnSelectedPage(GetRootFrame());
        }

        private async void MainWindow_Closing(Microsoft.UI.Windowing.AppWindow sender, Microsoft.UI.Windowing.AppWindowClosingEventArgs args)
        {
            if (_closePreparationCompleted)
            {
                return;
            }

            args.Cancel = true;
            if (_closePreparationInProgress)
            {
                return;
            }

            _closePreparationInProgress = true;
            try
            {
                await PrepareForCloseAsync();
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Primary window close preparation failed: {0}", exception);
                return;
            }
            finally
            {
                _closePreparationInProgress = false;
            }

            _closePreparationCompleted = true;
            MainWindowPlacement.Save(sender);
            // From here on, a new launch starts a new instance instead of being sent to this closing one.
            Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().UnregisterKey();
            MainWindow.Close();
        }

    public static global::Microsoft.UI.Xaml.Window MainWindow { get; private set; } = null!;
    }
}
