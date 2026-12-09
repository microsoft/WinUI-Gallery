using System;
using System.Collections.Generic;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace AppUIBasics.ControlPages
{
    public sealed partial class InkCanvasPage : Page
    {
        private sealed class ActiveStroke
        {
            public Polyline Line { get; set; }
            public double Width { get; set; }
        }

        private readonly Dictionary<uint, ActiveStroke> _activeStrokes = new Dictionary<uint, ActiveStroke>();
        private bool _initialized;
        private Color _penColor = Colors.Black;
        private double _strokeWidth = 5;
        private bool _highlighter;
        private bool _roundTip = true;

        public InkCanvasPage()
        {
            this.InitializeComponent();

            _initialized = true;
            UpdatePen();
        }

        private void penColor_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdatePen();
        }

        private void strokeSize_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
        {
            UpdatePen();
        }

        private void drawAsHighlighter_CheckedChanged(object sender, RoutedEventArgs e)
        {
            UpdatePen();

        }

        private void UpdatePen()
        {
            if (!_initialized)
            {
                return;
            }

            switch (penColor.SelectedValue.ToString())
            {
                case "Black":
                    _penColor = Colors.Black;
                    break;
                case "Red":
                    _penColor = Colors.Red;
                    break;
                case "Blue":
                    _penColor = Colors.Blue;
                    break;
                case "Green":
                    _penColor = Colors.Green;
                    break;
            }

            _strokeWidth = strokeSize.Value;
            _highlighter = drawAsHighlighter.IsChecked == true;
            _roundTip = penTipShape.IsChecked == true;
        }

        private void clearAll_Click(object sender, RoutedEventArgs e)
        {
            _activeStrokes.Clear();
            Control1.ReleasePointerCaptures();
            Control1.Children.Clear();
        }

        private void PenTip_Checked(object sender, RoutedEventArgs e)
        {
            UpdatePen();
        }

        private void Control1_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(Control1);
            if (!point.IsInContact || _activeStrokes.ContainsKey(e.Pointer.PointerId))
            {
                return;
            }

            if (!Control1.CapturePointer(e.Pointer))
            {
                return;
            }

            var line = new Polyline
            {
                Stroke = new SolidColorBrush(_penColor),
                Opacity = _highlighter ? 0.4 : 1,
                StrokeStartLineCap = _roundTip ? PenLineCap.Round : PenLineCap.Square,
                StrokeEndLineCap = _roundTip ? PenLineCap.Round : PenLineCap.Square,
                StrokeLineJoin = _roundTip ? PenLineJoin.Round : PenLineJoin.Miter,
                IsHitTestVisible = false
            };
            var stroke = new ActiveStroke
            {
                Line = line,
                Width = _strokeWidth * (_highlighter ? 2 : 1)
            };
            UpdateThickness(stroke, point);
            line.Points.Add(point.Position);
            Control1.Children.Add(line);
            _activeStrokes.Add(e.Pointer.PointerId, stroke);
            e.Handled = true;
        }

        private void Control1_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_activeStrokes.TryGetValue(e.Pointer.PointerId, out var stroke))
            {
                var point = e.GetCurrentPoint(Control1);
                stroke.Line.Points.Add(point.Position);
                UpdateThickness(stroke, point);
                e.Handled = true;
            }
        }

        private static void UpdateThickness(ActiveStroke stroke, PointerPoint point)
        {
            var pressure = point.Properties.Pressure;
            stroke.Line.StrokeThickness = point.PointerDeviceType == PointerDeviceType.Pen && pressure > 0
                ? Math.Max(0.5, stroke.Width * pressure * 2)
                : stroke.Width;
        }

        private void Control1_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_activeStrokes.TryGetValue(e.Pointer.PointerId, out var stroke))
            {
                stroke.Line.Points.Add(e.GetCurrentPoint(Control1).Position);
                _activeStrokes.Remove(e.Pointer.PointerId);
                Control1.ReleasePointerCapture(e.Pointer);
                e.Handled = true;
            }
        }

        private void Control1_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (_activeStrokes.Remove(e.Pointer.PointerId))
            {
                Control1.ReleasePointerCapture(e.Pointer);
                e.Handled = true;
            }
        }

        private void Control1_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            _activeStrokes.Remove(e.Pointer.PointerId);
        }

        private void Control1_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            Control1.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height)
            };
        }
    }
}
