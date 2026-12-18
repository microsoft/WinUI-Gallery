// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using ColorCode;
using ColorCode.Common;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using WinUIGallery.Helpers;

namespace WinUIGallery.Controls;

public enum SampleCodePresenterType
{
    XAML,
    CSharp,
    Inline
}

public sealed partial class SampleCodePresenter : UserControl
{
    public static readonly DependencyProperty CodeProperty = DependencyProperty.Register("Code", typeof(string), typeof(SampleCodePresenter), new PropertyMetadata("", OnDependencyPropertyChanged));
    public string Code
    {
        get { return (string)GetValue(CodeProperty); }
        set { SetValue(CodeProperty, value); }
    }

    public static readonly DependencyProperty CodeSourceFileProperty = DependencyProperty.Register("CodeSourceFile", typeof(object), typeof(SampleCodePresenter), new PropertyMetadata(null, OnDependencyPropertyChanged));
    public string CodeSourceFile
    {
        get { return (string)GetValue(CodeSourceFileProperty); }
        set { SetValue(CodeSourceFileProperty, value); }
    }

    public static readonly DependencyProperty SampleTypeProperty = DependencyProperty.Register("SampleType", typeof(SampleCodePresenterType), typeof(SampleCodePresenter), new PropertyMetadata(SampleCodePresenterType.XAML));
    public SampleCodePresenterType SampleType
    {
        get { return (SampleCodePresenterType)GetValue(SampleTypeProperty); }
        set { SetValue(SampleTypeProperty, value); }
    }

    public static readonly DependencyProperty IsCopyButtonVisibleProperty = DependencyProperty.Register("IsCopyButtonVisible", typeof(bool), typeof(SampleCodePresenter), new PropertyMetadata(true, OnIsCopyButtonVisibleChanged));
    public bool IsCopyButtonVisible
    {
        get { return (bool)GetValue(IsCopyButtonVisibleProperty); }
        set { SetValue(IsCopyButtonVisibleProperty, value); }
    }

    private static void OnIsCopyButtonVisibleChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is SampleCodePresenter presenter)
        {
            presenter.CopyButtonBorder.Visibility = (bool)args.NewValue ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public static readonly DependencyProperty SubstitutionsProperty = DependencyProperty.Register("Substitutions", typeof(IList<ControlExampleSubstitution>), typeof(SampleCodePresenter), new PropertyMetadata(null, OnSubstitutionsChanged));
    public IList<ControlExampleSubstitution> Substitutions
    {
        get { return (IList<ControlExampleSubstitution>)GetValue(SubstitutionsProperty); }
        set { SetValue(SubstitutionsProperty, value); }
    }

    public bool IsEmpty => string.IsNullOrEmpty(Code) && string.IsNullOrEmpty(CodeSourceFile);

    // Substitution values can change at input rate (for example while dragging a slider), so re-rendering is throttled.
    private static readonly TimeSpan SubstitutionRenderDelay = TimeSpan.FromMilliseconds(100);

    private string actualCode = "";
    private static Regex SubstitutionPattern = new Regex(@"\$\(([^\)]+)\)");
    private RichTextBlock? sampleCodeRTB;

    private readonly List<ControlExampleSubstitution> subscribedSubstitutions = new List<ControlExampleSubstitution>();
    private DispatcherQueueTimer? substitutionRenderTimer;
    private bool isRenderPending = true;
    private bool isWaitingForVisibility;

    private string? cachedSourceFile;
    private string? cachedSourceText;
    private string? loadingSourceFile;

    public SampleCodePresenter()
    {
        this.InitializeComponent();
    }

    private static void OnDependencyPropertyChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is SampleCodePresenter presenter)
        {
            presenter.ReevaluateVisibility();
            presenter.RequestRender();
        }
    }

    private static void OnSubstitutionsChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is SampleCodePresenter presenter)
        {
            if (presenter.IsLoaded)
            {
                presenter.SubscribeToSubstitutions();
            }

            presenter.RequestRender();
        }
    }

    private void ReevaluateVisibility()
    {
        if (IsEmpty)
        {
            Visibility = Visibility.Collapsed;
        }
        else
        {
            Visibility = Visibility.Visible;
        }
    }

    private void SampleCodePresenter_Loaded(object sender, RoutedEventArgs e)
    {
        ReevaluateVisibility();
        CopyButtonBorder.Visibility = IsCopyButtonVisible ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, GetSampleLanguageVisualState(), false);
        SubscribeToSubstitutions();
        RenderIfPending();
    }

    private void SampleCodePresenter_Unloaded(object sender, RoutedEventArgs e)
    {
        // Loaded can be raised before Unloaded when the control is moved within the tree.
        if (IsLoaded)
        {
            return;
        }

        UnsubscribeFromSubstitutions();
        substitutionRenderTimer?.Stop();
        StopWaitingForVisibility();

        // Substitution changes are no longer observed, so render again the next time the control loads.
        isRenderPending = true;
    }

    private void SubscribeToSubstitutions()
    {
        UnsubscribeFromSubstitutions();
        if (Substitutions != null)
        {
            foreach (var substitution in Substitutions)
            {
                substitution.ValueChanged += OnValueChanged;
                subscribedSubstitutions.Add(substitution);
            }
        }
    }

    private void UnsubscribeFromSubstitutions()
    {
        foreach (var substitution in subscribedSubstitutions)
        {
            substitution.ValueChanged -= OnValueChanged;
        }
        subscribedSubstitutions.Clear();
    }

    private string GetSampleLanguageVisualState()
    {
        switch (SampleType)
        {
            case SampleCodePresenterType.XAML:
                return "XAMLSample";
            case SampleCodePresenterType.CSharp:
                return "CSharpSample";
            default:
                return "InlineSample";
        }
    }

    private void SampleCodePresenter_ActualThemeChanged(FrameworkElement sender, object args)
    {
        // If the theme has changed after the user has already opened the app (ie. via settings), then the new locally set theme will overwrite the colors that are set during Loaded.
        // Therefore we need to re-format the REB to use the correct colors.
        RequestRender();
    }

    private void OnValueChanged(ControlExampleSubstitution sender, object? _)
    {
        isRenderPending = true;

        // A hidden presenter renders the latest values once it becomes visible.
        if (isWaitingForVisibility)
        {
            return;
        }

        if (substitutionRenderTimer == null)
        {
            substitutionRenderTimer = DispatcherQueue.CreateTimer();
            substitutionRenderTimer.Interval = SubstitutionRenderDelay;
            substitutionRenderTimer.IsRepeating = false;
            substitutionRenderTimer.Tick += (timer, args) => RenderIfPending();
        }

        if (!substitutionRenderTimer.IsRunning)
        {
            substitutionRenderTimer.Start();
        }
    }

    private void RequestRender()
    {
        isRenderPending = true;
        RenderIfPending();
    }

    private void RenderIfPending()
    {
        if (!isRenderPending || !IsLoaded)
        {
            return;
        }

        if (IsEmpty)
        {
            // Nothing to show, and the control collapses itself while empty.
            isRenderPending = false;
            StopWaitingForVisibility();
            return;
        }

        if (!IsEffectivelyVisible())
        {
            // Skip highlighting while collapsed (for example in a closed Expander or an unselected code tab).
            StartWaitingForVisibility();
            return;
        }

        StopWaitingForVisibility();
        isRenderPending = false;
        GenerateSyntaxHighlightedContent();
    }

    private bool IsEffectivelyVisible()
    {
        DependencyObject? current = this;
        while (current != null)
        {
            if (current is UIElement { Visibility: Visibility.Collapsed })
            {
                return false;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return true;
    }

    private void StartWaitingForVisibility()
    {
        if (!isWaitingForVisibility)
        {
            isWaitingForVisibility = true;
            LayoutUpdated += SampleCodePresenter_LayoutUpdated;
        }
    }

    private void StopWaitingForVisibility()
    {
        if (isWaitingForVisibility)
        {
            isWaitingForVisibility = false;
            LayoutUpdated -= SampleCodePresenter_LayoutUpdated;
        }
    }

    private void SampleCodePresenter_LayoutUpdated(object? sender, object e)
    {
        // LayoutUpdated is raised inside the layout loop, so content rendered here is laid out before the next frame.
        if (IsEffectivelyVisible())
        {
            RenderIfPending();
        }
    }

    private Uri GetDerivedSource(string sourceRelativePath)
    {
        Uri derivedSource = new Uri(new Uri("ms-appx:///Samples/SampleCode/"), sourceRelativePath);

        return derivedSource;
    }

    private string GetDerivedSourceUnpackaged(string sourceRelativePath)
    {
        string derviedSourceString = "Samples\\SampleCode\\" + sourceRelativePath;
        return derviedSourceString;
    }

    private void GenerateSyntaxHighlightedContent()
    {
        var language = SampleType switch
        {
            SampleCodePresenterType.XAML => Languages.Xml,
            SampleCodePresenterType.CSharp => Languages.CSharp,
            _ => Languages.Markdown
        };
        if (!string.IsNullOrEmpty(Code))
        {
            FormatAndRenderSampleFromString(Code, CodePresenter, language);
        }
        else
        {
            FormatAndRenderSampleFromFile(CodeSourceFile, CodePresenter, language);
        }
    }

    private async void FormatAndRenderSampleFromFile(string sourceRelativePath, ContentPresenter presenter, ILanguage highlightLanguage)
    {
        if (sourceRelativePath != null && sourceRelativePath.EndsWith("txt", StringComparison.Ordinal))
        {
            if (sourceRelativePath == cachedSourceFile && cachedSourceText != null)
            {
                FormatAndRenderSampleFromString(cachedSourceText, presenter, highlightLanguage);
                return;
            }

            // A load for this file is already in progress and renders the latest values when it completes.
            if (sourceRelativePath == loadingSourceFile)
            {
                return;
            }

            loadingSourceFile = sourceRelativePath;
            string sampleString;
            try
            {
                StorageFile? file = null;
                if (!NativeMethods.IsAppPackaged)
                {
                    var relativePath = GetDerivedSourceUnpackaged(sourceRelativePath);

                    var sourcePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, relativePath));

                    file = await StorageFile.GetFileFromPathAsync(sourcePath);
                }
                else
                {
                    Uri derivedSource = GetDerivedSource(sourceRelativePath);
                    file = await StorageFile.GetFileFromApplicationUriAsync(derivedSource);
                }

                sampleString = await FileIO.ReadTextAsync(file);
            }
            finally
            {
                if (loadingSourceFile == sourceRelativePath)
                {
                    loadingSourceFile = null;
                }
            }

            // Ignore the result if a different source was set while the file was loading.
            if (sourceRelativePath == CodeSourceFile)
            {
                cachedSourceFile = sourceRelativePath;
                cachedSourceText = sampleString;
                RequestRender();
            }
        }
        else
        {
            presenter.Visibility = Visibility.Collapsed;
        }
    }

    private void FormatAndRenderSampleFromString(string sampleString, ContentPresenter presenter, ILanguage highlightLanguage)
    {
        // Make sure the presenter is visible in case it was collapsed due to no code being present.
        presenter.Visibility = Visibility.Visible;

        // Trim out stray blank lines at start and end.
        sampleString = sampleString.TrimStart('\n').TrimEnd();

        // Also trim out spaces at the end of each line
        sampleString = string.Join('\n', sampleString.Split('\n').Select(s => s.TrimEnd()));

        if (Substitutions != null)
        {
            // Perform any applicable substitutions.
            sampleString = SubstitutionPattern.Replace(sampleString, match =>
            {
                foreach (var substitution in Substitutions)
                {
                    if (substitution.Key == match.Groups[1].Value)
                    {
                        return substitution.ValueAsString();
                    }
                }
                throw new KeyNotFoundException(match.Groups[1].Value);
            });
        }

        actualCode = sampleString;

        var name = GetSampleLanguageVisualState() == "InlineSample" ? actualCode : SampleType.ToString();
        var automationName = "Copy " + name + " Code";
        AutomationProperties.SetName(CopyCodeButton, automationName);

        var formatter = GenerateRichTextFormatter();
        if (SampleType == SampleCodePresenterType.Inline)
        {
            CodeScrollViewer.Content = new TextBlock() { FontFamily = new FontFamily("Consolas, Cascadia Code"), Text = actualCode, IsTextSelectionEnabled = true, TextTrimming = TextTrimming.CharacterEllipsis };
            CodeScrollViewer.UpdateLayout();
        }
        else
        {
            sampleCodeRTB = new RichTextBlock { FontFamily = new FontFamily("Consolas, Cascadia Code") };
            formatter.FormatRichTextBlock(sampleString, highlightLanguage, sampleCodeRTB);
            CodePresenter.Content = sampleCodeRTB;
            CodeScrollViewer.Content = CodePresenter;
            sampleCodeRTB.SelectionChanged += SampleCodeRTB_SelectionChanged;
        }
    }

    private void SampleCodeRTB_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is RichTextBlock sampleCode)
        {
            if (!IsCopyButtonVisible)
            {
                CopyButtonBorder.Visibility = Visibility.Collapsed;
            }
            else if (!string.IsNullOrEmpty(sampleCode.SelectedText))
            {
                CopyButtonBorder.Visibility = Visibility.Collapsed;
            }
            else
            {
                CopyButtonBorder.Visibility = Visibility.Visible;
            }
        }
    }

    private RichTextBlockFormatter GenerateRichTextFormatter()
    {
        var formatter = new RichTextBlockFormatter(ActualTheme);

        if (ActualTheme == ElementTheme.Dark)
        {
            UpdateFormatterDarkThemeColors(formatter);
        }

        return formatter;
    }

    private void UpdateFormatterDarkThemeColors(RichTextBlockFormatter formatter)
    {
        // Replace the default dark theme resources with ones that more closely align to VS Code dark theme.
        formatter.Styles.Remove(formatter.Styles[ScopeName.XmlAttribute]);
        formatter.Styles.Remove(formatter.Styles[ScopeName.XmlAttributeQuotes]);
        formatter.Styles.Remove(formatter.Styles[ScopeName.XmlAttributeValue]);
        formatter.Styles.Remove(formatter.Styles[ScopeName.HtmlComment]);
        formatter.Styles.Remove(formatter.Styles[ScopeName.XmlDelimiter]);
        formatter.Styles.Remove(formatter.Styles[ScopeName.XmlName]);

        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.XmlAttribute)
        {
            Foreground = "#FF87CEFA",
            ReferenceName = "xmlAttribute"
        });
        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.XmlAttributeQuotes)
        {
            Foreground = "#FFFFA07A",
            ReferenceName = "xmlAttributeQuotes"
        });
        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.XmlAttributeValue)
        {
            Foreground = "#FFFFA07A",
            ReferenceName = "xmlAttributeValue"
        });
        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.HtmlComment)
        {
            Foreground = "#FF6B8E23",
            ReferenceName = "htmlComment"
        });
        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.XmlDelimiter)
        {
            Foreground = "#FF808080",
            ReferenceName = "xmlDelimiter"
        });
        formatter.Styles.Add(new ColorCode.Styling.Style(ScopeName.XmlName)
        {
            Foreground = "#FF5F82E8",
            ReferenceName = "xmlName"
        });
    }

    private void CopyCodeButton_Click(object sender, RoutedEventArgs e)
    {
        DataPackage package = new DataPackage();
        package.SetText(actualCode);
        Clipboard.SetContent(package);
    }

    private void CodeScrollViewer_Loaded(object sender, RoutedEventArgs e)
    {
        ScrollBar? horizontalScrollBar = FindHorizontalScrollBar(CodeScrollViewer);
        if (horizontalScrollBar != null)
        {
            // Create a timer and store it in the ScrollBar's Tag property.
            DispatcherTimer scrollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            scrollTimer.Tick += (s, args) =>
            {
                scrollTimer.Stop();
                if (IsCopyButtonVisible && sampleCodeRTB != null && string.IsNullOrEmpty(sampleCodeRTB.SelectedText))
                {
                    CopyButtonBorder.Visibility = Visibility.Visible;
                }
            };
            horizontalScrollBar.Tag = scrollTimer;

            horizontalScrollBar.Scroll += HorizontalScrollBar_Scroll;
        }
    }

    private void HorizontalScrollBar_Scroll(object sender, ScrollEventArgs e)
    {
        if (sender is ScrollBar scrollBar)
        {
            // Immediately collapse the button when scrolling starts.
            CopyButtonBorder.Visibility = Visibility.Collapsed;

            // Retrieve the timer from the ScrollBar's Tag.
            if (scrollBar.Tag is DispatcherTimer scrollTimer)
            {
                // Restart the timer so that it ticks only after scrolling stops.
                if (scrollTimer.IsEnabled)
                {
                    scrollTimer.Stop();
                }
                scrollTimer.Start();
            }
        }
    }

    private ScrollBar? FindHorizontalScrollBar(DependencyObject element)
    {
        if (element is ScrollBar sb && sb.Orientation == Orientation.Horizontal)
        {
            return sb;
        }

        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            var result = FindHorizontalScrollBar(child);
            if (result != null)
            {
                return result;
            }
        }

        return null;
    }
}
