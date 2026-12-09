// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using ColorCode;
using ColorCode.Common;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Windows.ApplicationModel.DataTransfer;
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
    private static readonly ConcurrentDictionary<string, string> _sampleFileCache = new(StringComparer.OrdinalIgnoreCase);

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

    public static readonly DependencyProperty SubstitutionsProperty = DependencyProperty.Register("Substitutions", typeof(IList<ControlExampleSubstitution>), typeof(SampleCodePresenter), new PropertyMetadata(null));
    public IList<ControlExampleSubstitution> Substitutions
    {
        get { return (IList<ControlExampleSubstitution>)GetValue(SubstitutionsProperty); }
        set { SetValue(SubstitutionsProperty, value); }
    }

    public bool IsEmpty => string.IsNullOrEmpty(Code) && string.IsNullOrEmpty(CodeSourceFile);

    private string actualCode = "";
    private static readonly Regex SubstitutionPattern = new Regex(@"\$\(([^\)]+)\)", RegexOptions.Compiled);
    private RichTextBlock? sampleCodeRTB;
    private ScrollBar? _horizontalScrollBar;
    private DispatcherTimer? _scrollTimer;
    private bool _isCodePresenterLoaded;

    public SampleCodePresenter()
    {
        InitializeComponent();
    }

    private static void OnDependencyPropertyChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (target is SampleCodePresenter presenter)
        {
            presenter.ReevaluateVisibility();
            if (presenter._isCodePresenterLoaded)
            {
                presenter.GenerateSyntaxHighlightedContent();
            }
        }
    }

    private void ReevaluateVisibility()
    {
        Visibility = IsEmpty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SampleCodePresenter_Loaded(object sender, RoutedEventArgs e)
    {
        ReevaluateVisibility();
        CopyButtonBorder.Visibility = IsCopyButtonVisible ? Visibility.Visible : Visibility.Collapsed;
        VisualStateManager.GoToState(this, GetSampleLanguageVisualState(), false);
        if (Substitutions != null)
        {
            foreach (var substitution in Substitutions)
            {
                substitution.ValueChanged -= OnValueChanged;
                substitution.ValueChanged += OnValueChanged;
            }
        }
    }

    private void SampleCodePresenter_Unloaded(object sender, RoutedEventArgs e)
    {
        _isCodePresenterLoaded = false;

        if (Substitutions != null)
        {
            foreach (var substitution in Substitutions)
            {
                substitution.ValueChanged -= OnValueChanged;
            }
        }

        if (sampleCodeRTB != null)
        {
            sampleCodeRTB.SelectionChanged -= SampleCodeRTB_SelectionChanged;
        }

        if (_horizontalScrollBar != null)
        {
            _horizontalScrollBar.Scroll -= HorizontalScrollBar_Scroll;
            _horizontalScrollBar.Tag = null;
            _horizontalScrollBar = null;
        }

        if (_scrollTimer != null)
        {
            _scrollTimer.Stop();
            _scrollTimer = null;
        }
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

    private void CodePresenter_Loaded(object sender, RoutedEventArgs e)
    {
        _isCodePresenterLoaded = true;
        GenerateSyntaxHighlightedContent();
    }

    private void SampleCodePresenter_ActualThemeChanged(FrameworkElement sender, object args)
    {
        // If the theme has changed after the user has already opened the app (ie. via settings), then the new locally set theme will overwrite the colors that are set during Loaded.
        // Therefore we need to re-format the REB to use the correct colors.
        if (_isCodePresenterLoaded)
        {
            GenerateSyntaxHighlightedContent();
        }
    }

    private void OnValueChanged(ControlExampleSubstitution sender, object? _)
    {
        if (_isCodePresenterLoaded)
        {
            GenerateSyntaxHighlightedContent();
        }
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
            if (!_sampleFileCache.TryGetValue(sourceRelativePath, out string? sampleString))
            {
                sampleString = await FileLoader.LoadText("Samples/SampleCode/" + sourceRelativePath);
                _sampleFileCache[sourceRelativePath] = sampleString;
            }

            FormatAndRenderSampleFromString(sampleString, presenter, highlightLanguage);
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

        if (SampleType == SampleCodePresenterType.Inline)
        {
            CodeScrollViewer.Content = new TextBlock() { FontFamily = new FontFamily("Consolas, Cascadia Code"), Text = actualCode, IsTextSelectionEnabled = true, TextTrimming = TextTrimming.CharacterEllipsis };
        }
        else
        {
            if (sampleCodeRTB != null)
            {
                sampleCodeRTB.SelectionChanged -= SampleCodeRTB_SelectionChanged;
            }

            var formatter = GenerateRichTextFormatter();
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
        if (_horizontalScrollBar != null)
        {
            return;
        }

        ScrollBar? horizontalScrollBar = FindHorizontalScrollBar(CodeScrollViewer);
        if (horizontalScrollBar != null)
        {
            _horizontalScrollBar = horizontalScrollBar;
            _scrollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(500)
            };
            _scrollTimer.Tick += (s, args) =>
            {
                _scrollTimer?.Stop();
                if (IsCopyButtonVisible && sampleCodeRTB != null && string.IsNullOrEmpty(sampleCodeRTB.SelectedText))
                {
                    CopyButtonBorder.Visibility = Visibility.Visible;
                }
            };
            horizontalScrollBar.Tag = _scrollTimer;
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
