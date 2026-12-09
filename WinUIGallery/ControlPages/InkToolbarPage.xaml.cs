using System;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace AppUIBasics.ControlPages
{
    public sealed partial class InkToolbarPage : Page
    {
        private enum DrawingTool
        {
            Pen,
            Highlighter,
            Eraser
        }

        private DrawingTool _tool = DrawingTool.Pen;
        private Color _colour = Colors.Black;
        private bool _rectangleTip;
        private uint? _pointerId;
        private Polyline _stroke;
        private double _strokeWidth;

        public InkToolbarPage()
        {
            this.InitializeComponent();
            inkCanvas.SizeChanged += InkCanvas_SizeChanged;
            UpdatePen();
        }

        private void UpdatePen()
        {
            if (penTipShape != null)
            {
                _rectangleTip = penTipShape.IsChecked != true;
            }
        }

        private void clearAll_Click(object sender, RoutedEventArgs e)
        {
            EndDrawing();
            inkCanvas.Children.Clear();
        }

        private void PenTip_Checked(object sender, RoutedEventArgs e)
        {
            UpdatePen();
        }

        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            EndDrawing();
            _tool = sender == highlighterButton ? DrawingTool.Highlighter
                : sender == eraserButton ? DrawingTool.Eraser : DrawingTool.Pen;
            penButton.IsChecked = _tool == DrawingTool.Pen;
            highlighterButton.IsChecked = _tool == DrawingTool.Highlighter;
            eraserButton.IsChecked = _tool == DrawingTool.Eraser;
        }

        private void Colour_Click(object sender, RoutedEventArgs e)
        {
            EndDrawing();
            switch (((MenuFlyoutItem)sender).Tag as string)
            {
                case "Black": _colour = Colors.Black; break;
                case "Red": _colour = Colors.Red; break;
                case "Blue": _colour = Colors.Blue; break;
                case "Yellow": _colour = Colors.Yellow; break;
                default: throw new InvalidOperationException("Unknown drawing colour.");
            }
        }

        private void InkCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            inkCanvas.Clip = new RectangleGeometry
            {
                Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height)
            };
        }

        private void InkCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(inkCanvas);
            if (_pointerId.HasValue || !point.IsInContact ||
                (e.Pointer.PointerDeviceType == PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed))
            {
                return;
            }

            if (!inkCanvas.CapturePointer(e.Pointer))
            {
                return;
            }

            _pointerId = e.Pointer.PointerId;
            if (_tool == DrawingTool.Eraser)
            {
                EraseAt(point.Position);
            }
            else
            {
                _strokeWidth = _tool == DrawingTool.Highlighter ? 12 : 2;
                _stroke = new Polyline
                {
                    Stroke = new SolidColorBrush(_colour),
                    StrokeThickness = GetStrokeWidth(point),
                    Opacity = _tool == DrawingTool.Highlighter ? 0.35 : 1,
                    StrokeStartLineCap = _rectangleTip ? PenLineCap.Square : PenLineCap.Round,
                    StrokeEndLineCap = _rectangleTip ? PenLineCap.Square : PenLineCap.Round,
                    StrokeLineJoin = _rectangleTip ? PenLineJoin.Miter : PenLineJoin.Round,
                    IsHitTestVisible = false
                };
                _stroke.Points.Add(point.Position);
                // A tiny initial segment makes a stationary press visible as a dot.
                _stroke.Points.Add(new Point(point.Position.X + 0.01, point.Position.Y));
                inkCanvas.Children.Add(_stroke);
            }
            e.Handled = true;
        }

        private void InkCanvas_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pointerId != e.Pointer.PointerId)
            {
                return;
            }

            AddPoint(e.GetCurrentPoint(inkCanvas));
            e.Handled = true;
        }

        private void InkCanvas_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_pointerId != e.Pointer.PointerId)
            {
                return;
            }

            AddPoint(e.GetCurrentPoint(inkCanvas));
            EndDrawing();
            e.Handled = true;
        }

        private void InkCanvas_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (_pointerId == e.Pointer.PointerId)
            {
                EndDrawing();
            }
        }

        private void InkCanvas_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            if (_pointerId == e.Pointer.PointerId)
            {
                _pointerId = null;
                _stroke = null;
            }
        }

        private void AddPoint(PointerPoint point)
        {
            if (_stroke != null)
            {
                _stroke.Points.Add(point.Position);
                _stroke.StrokeThickness = GetStrokeWidth(point);
            }
            else
            {
                EraseAt(point.Position);
            }
        }

        private double GetStrokeWidth(PointerPoint point)
        {
            return point.PointerDeviceType == PointerDeviceType.Pen
                ? _strokeWidth * Math.Max(0.1, point.Properties.Pressure)
                : _strokeWidth;
        }

        private void EndDrawing()
        {
            _pointerId = null;
            _stroke = null;
            inkCanvas.ReleasePointerCaptures();
        }

        private void EraseAt(Point position)
        {
            for (int i = inkCanvas.Children.Count - 1; i >= 0; i--)
            {
                if (!(inkCanvas.Children[i] is Polyline stroke))
                {
                    continue;
                }

                double radius = 5 + stroke.StrokeThickness / 2;
                for (int j = 1; j < stroke.Points.Count; j++)
                {
                    if (DistanceSquared(position, stroke.Points[j - 1], stroke.Points[j]) <= radius * radius)
                    {
                        inkCanvas.Children.RemoveAt(i);
                        break;
                    }
                }
            }
        }

        private static double DistanceSquared(Point point, Point start, Point end)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double lengthSquared = dx * dx + dy * dy;
            double t = lengthSquared == 0 ? 0 : Math.Max(0, Math.Min(1,
                ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / lengthSquared));
            double x = point.X - (start.X + t * dx);
            double y = point.Y - (start.Y + t * dy);
            return x * x + y * y;
        }
    }
}
