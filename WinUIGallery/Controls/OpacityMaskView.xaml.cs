// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using System.Numerics;

namespace WinUIGallery.Controls;

/// <summary>
/// A control that applies an opacity mask to its content.
/// </summary>
[TemplatePart(Name = RootGridTemplateName, Type = typeof(Grid))]
[TemplatePart(Name = MaskContainerTemplateName, Type = typeof(Border))]
[TemplatePart(Name = ContentPresenterTemplateName, Type = typeof(ContentPresenter))]
public partial class OpacityMaskView : ContentControl
{
    // This is from Windows Community Toolkit Labs: https://github.com/CommunityToolkit/Labs-Windows/pull/491

    /// <summary>
    /// Identifies the <see cref="OpacityMask"/> property.
    /// </summary>
    public static readonly DependencyProperty OpacityMaskProperty =
        DependencyProperty.Register(nameof(OpacityMask), typeof(UIElement), typeof(OpacityMaskView), new PropertyMetadata(null, OnOpacityMaskChanged));

    private const string ContentPresenterTemplateName = "PART_ContentPresenter";
    private const string MaskContainerTemplateName = "PART_MaskContainer";
    private const string RootGridTemplateName = "PART_RootGrid";

    private readonly Compositor _compositor = CompositionTarget.GetCompositorForCurrentThread();
    private Border? _maskContainer;
    private CompositionBrush? _visualMask;
    private CompositionMaskBrush? _maskBrush;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpacityMaskView"/> class.
    /// Creates a new instance of the <see cref="OpacityMaskView"/> class.
    /// </summary>
    public OpacityMaskView()
    {
        DefaultStyleKey = typeof(OpacityMaskView);
        ActualThemeChanged += OnActualThemeChanged;
    }

    /// <summary>
    /// Gets or sets a <see cref="UIElement"/> as the opacity mask that is applied to alpha-channel masking for the rendered content of the content.
    /// </summary>
    public UIElement? OpacityMask
    {
        get => (UIElement?)GetValue(OpacityMaskProperty);
        set => SetValue(OpacityMaskProperty, value);
    }

    /// <inheritdoc />
    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        Grid rootGrid = (Grid)GetTemplateChild(RootGridTemplateName);
        ContentPresenter contentPresenter = (ContentPresenter)GetTemplateChild(ContentPresenterTemplateName);
        _maskContainer = (Border)GetTemplateChild(MaskContainerTemplateName);

        _maskBrush = _compositor.CreateMaskBrush();
        _maskBrush.Source = GetVisualBrush(contentPresenter);
        ApplyMask();

        SpriteVisual redirectVisual = _compositor.CreateSpriteVisual();
        redirectVisual.RelativeSizeAdjustment = Vector2.One;
        redirectVisual.Brush = _maskBrush;
        ElementCompositionPreview.SetElementChildVisual(rootGrid, redirectVisual);
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        if (_maskBrush is not null && OpacityMask is Rectangle { Fill: LinearGradientBrush })
        {
            ApplyMask();
        }
    }

    private void ApplyMask()
    {
        if (_maskBrush is null)
        {
            return;
        }

        if (OpacityMask is null)
        {
            _maskBrush.Mask = null;
            return;
        }

        // Fast path: avoid allocating a second offscreen CompositionVisualSurface for simple linear-gradient Rectangle masks.
        if (OpacityMask is Rectangle { Fill: LinearGradientBrush linearBrush })
        {
            CompositionLinearGradientBrush compGradient = _compositor.CreateLinearGradientBrush();
            compGradient.MappingMode = CompositionMappingMode.Relative;
            compGradient.StartPoint = new Vector2((float)linearBrush.StartPoint.X, (float)linearBrush.StartPoint.Y);
            compGradient.EndPoint = new Vector2((float)linearBrush.EndPoint.X, (float)linearBrush.EndPoint.Y);

            foreach (GradientStop stop in linearBrush.GradientStops)
            {
                compGradient.ColorStops.Add(_compositor.CreateColorGradientStop((float)stop.Offset, stop.Color));
            }

            if (_maskContainer is not null)
            {
                _maskContainer.Visibility = Visibility.Collapsed;
            }

            _maskBrush.Mask = compGradient;
            return;
        }

        if (_maskContainer is not null)
        {
            _maskContainer.Visibility = Visibility.Visible;
            _visualMask ??= GetVisualBrush(_maskContainer);
            _maskBrush.Mask = _visualMask;
        }
    }

    private static CompositionBrush GetVisualBrush(UIElement element)
    {
        Visual visual = ElementCompositionPreview.GetElementVisual(element);

        Compositor compositor = visual.Compositor;

        CompositionVisualSurface visualSurface = compositor.CreateVisualSurface();
        visualSurface.SourceVisual = visual;
        ExpressionAnimation sourceSizeAnimation = compositor.CreateExpressionAnimation($"{nameof(visual)}.Size");
        sourceSizeAnimation.SetReferenceParameter(nameof(visual), visual);
        visualSurface.StartAnimation(nameof(visualSurface.SourceSize), sourceSizeAnimation);

        CompositionSurfaceBrush brush = compositor.CreateSurfaceBrush(visualSurface);

        visual.Opacity = 0;

        return brush;
    }

    private static void OnOpacityMaskChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        OpacityMaskView self = (OpacityMaskView)d;
        self.ApplyMask();
    }
}