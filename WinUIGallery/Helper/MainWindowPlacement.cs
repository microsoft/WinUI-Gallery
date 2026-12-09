using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Windows.Graphics;
using Windows.Storage;

namespace AppUIBasics.Helper
{
    /// <summary>
    /// Gives the main window two things a UWP app got from the system: it reopens with the size, position and
    /// maximized state it had when it was closed, and it cannot be made smaller than 500 x 320 effective pixels,
    /// the UWP default minimum view size.
    /// </summary>
    internal static class MainWindowPlacement
    {
        private const string SettingName = "MainWindowPlacement";
        private const double MinimumWidth = 500;
        private const double MinimumHeight = 320;

        private static bool _restored;
        private static bool _maximizeWhenShown;
        private static RectInt32 _restoredBounds;
        private static double _restoredScale = 1;
        private static int _minimumWidth;
        private static int _minimumHeight;

        /// <summary>Call once, after the window is created and before it is first shown.</summary>
        public static void Restore(AppWindow window)
        {
            if (_restored)
            {
                return;
            }
            _restored = true;

            // The position is in screen pixels; the size is in effective pixels, so the window keeps its size
            // on a display with another scale.
            if (ApplicationData.Current.LocalSettings.Values[SettingName] is ApplicationDataCompositeValue saved
                && saved["X"] is int x && saved["Y"] is int y && saved["Width"] is int width && saved["Height"] is int height)
            {
                // Move first: on a display with another scale, the window takes that scale here, so the size
                // below is right for the display it opens on. Keep it inside a work area that still exists.
                RectInt32 work = DisplayArea.GetFromPoint(new PointInt32(x, y), DisplayAreaFallback.Nearest).WorkArea;
                window.Move(new PointInt32(Math.Clamp(x, work.X, work.X + work.Width - 1), Math.Clamp(y, work.Y, work.Y + work.Height - 1)));
                double scale = ScaleOf(window);
                int w = Math.Min((int)Math.Round(width * scale), work.Width);
                int h = Math.Min((int)Math.Round(height * scale), work.Height);
                window.MoveAndResize(new RectInt32(Math.Clamp(x, work.X, work.X + work.Width - w), Math.Clamp(y, work.Y, work.Y + work.Height - h), w, h));
                _maximizeWhenShown = saved["Maximized"] is true;
            }

            RememberRestoredBounds(window);
            UpdateMinimumSize(window);
            window.Changed += (sender, args) =>
            {
                if (args.DidSizeChange)
                {
                    // Also runs when the window moves to a display with a different scale.
                    UpdateMinimumSize(sender);
                }
                if ((args.DidSizeChange || args.DidPositionChange)
                    && sender.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored })
                {
                    RememberRestoredBounds(sender);
                }
            };
        }

        /// <summary>Call right before the window is first activated.</summary>
        public static void MaximizeIfClosedMaximized(AppWindow window)
        {
            if (_maximizeWhenShown && window.Presenter is OverlappedPresenter presenter)
            {
                presenter.Maximize();
            }
            _maximizeWhenShown = false;
        }

        /// <summary>Call when the window closes.</summary>
        public static void Save(AppWindow window)
        {
            OverlappedPresenterState? state = (window.Presenter as OverlappedPresenter)?.State;
            if (state == OverlappedPresenterState.Restored)
            {
                RememberRestoredBounds(window);
            }
            ApplicationData.Current.LocalSettings.Values[SettingName] = new ApplicationDataCompositeValue
            {
                ["X"] = _restoredBounds.X,
                ["Y"] = _restoredBounds.Y,
                ["Width"] = (int)Math.Round(_restoredBounds.Width / _restoredScale),
                ["Height"] = (int)Math.Round(_restoredBounds.Height / _restoredScale),
                ["Maximized"] = state == OverlappedPresenterState.Maximized,
            };
        }

        private static void RememberRestoredBounds(AppWindow window)
        {
            _restoredBounds = new RectInt32(window.Position.X, window.Position.Y, window.Size.Width, window.Size.Height);
            _restoredScale = ScaleOf(window);
        }

        private static double ScaleOf(AppWindow window)
        {
            uint dpi = GetDpiForWindow(Microsoft.UI.Win32Interop.GetWindowFromWindowId(window.Id));
            return dpi == 0 ? 1 : dpi / 96.0;
        }

        // The presenter's minimum is the outer window size in physical pixels; the UWP minimum was for the content.
        private static void UpdateMinimumSize(AppWindow window)
        {
            if (window.Presenter is not OverlappedPresenter presenter || presenter.State == OverlappedPresenterState.Minimized)
            {
                return;
            }
            double scale = ScaleOf(window);
            int width = (int)Math.Ceiling(MinimumWidth * scale) + window.Size.Width - window.ClientSize.Width;
            int height = (int)Math.Ceiling(MinimumHeight * scale) + window.Size.Height - window.ClientSize.Height;
            if (width != _minimumWidth || height != _minimumHeight)
            {
                _minimumWidth = width;
                _minimumHeight = height;
                presenter.PreferredMinimumWidth = width;
                presenter.PreferredMinimumHeight = height;
            }
        }

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);
    }
}