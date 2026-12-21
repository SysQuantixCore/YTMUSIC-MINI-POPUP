using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;
using Point = System.Drawing.Point;

namespace YTMusicPopup
{
    public class Program
    {
        private static Mutex? _mutex;
        private static NotifyIcon? _trayIcon;
        private static PopupWindow? _popupWindow;
        private static ToolStripMenuItem? _authMenuItem;
        private static Icon? _trayIconImage;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [STAThread]
        public static void Main()
        {
            const string appName = "YTMusicPopup_SingleInstance_Mutex";
            _mutex = new Mutex(true, appName, out bool createdNew);

            if (!createdNew)
            {
                _mutex.Dispose();
                return;
            }

            try
            {
                var app = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };

                SetupTrayIcon(app);

                _popupWindow = new PopupWindow();
                _popupWindow.LoginStateChanged += (s, e) => UpdateAuthMenuItem();
                _popupWindow.Show();
                _popupWindow.PositionNearTray();

                app.Run();
            }
            finally
            {
                _trayIcon?.Dispose();
                _trayIconImage?.Dispose();
                _mutex.ReleaseMutex();
                _mutex.Dispose();
            }
        }

        private static void SetupTrayIcon(Application app)
        {
            _trayIconImage = LoadTrayIcon();
            _trayIcon = new NotifyIcon
            {
                Icon = _trayIconImage,
                Visible = true,
                Text = "YouTube Music Mini"
            };

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Show / Hide Player", null, (s, e) => ToggleWindow());
            _authMenuItem = new ToolStripMenuItem("Sign In / Create Account");
            _authMenuItem.Click += (s, e) =>
            {
                if (_popupWindow == null) return;

                if (!_popupWindow.IsVisible)
                {
                    _popupWindow.Show();
                    _popupWindow.PositionNearTray();
                }
                _popupWindow.Activate();

                if (_popupWindow.IsLoggedIn)
                    _popupWindow.Logout();
                else
                    _popupWindow.OpenLoginOrRegister();
            };
            contextMenu.Items.Add(_authMenuItem);

            contextMenu.Opening += (s, e) => UpdateAuthMenuItem();
            
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add("Play / Pause", null, (s, e) => _popupWindow?.TogglePlayPause());
            contextMenu.Items.Add("Next Song", null, (s, e) => _popupWindow?.NextTrack());
            contextMenu.Items.Add(new ToolStripSeparator());
            contextMenu.Items.Add("Exit", null, (s, e) =>
            {
                _trayIcon.Visible = false;
                _popupWindow?.CloseAndDispose();
                app.Shutdown();
            });

            _trayIcon.ContextMenuStrip = contextMenu;

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ToggleWindow();
                }
            };
        }

        private static void UpdateAuthMenuItem()
        {
            if (_authMenuItem == null) return;

            bool loggedIn = _popupWindow?.IsLoggedIn ?? false;
            string text = loggedIn ? "Sign Out" : "Sign In / Create Account";
            if (_authMenuItem.Text != text)
                _authMenuItem.Text = text;
        }

        private static void ToggleWindow()
        {
            if (_popupWindow == null) return;

            if (_popupWindow.IsVisible)
            {
                _popupWindow.Hide();
            }
            else
            {
                _popupWindow.Show();
                _popupWindow.PositionNearTray();
                _popupWindow.Activate();
            }
        }

        private static Icon LoadTrayIcon()
        {
            string iconPath = Path.Combine(AppContext.BaseDirectory, "favicon.ico");
            if (File.Exists(iconPath))
            {
                try
                {
                    return new Icon(iconPath);
                }
                catch
                {
                    // Fall back to the built-in icon if the file is invalid
                }
            }
            return CreateMinimalMusicIcon();
        }

        private static Icon CreateMinimalMusicIcon()
        {
            using var bitmap = new Bitmap(16, 16);
            using var g = Graphics.FromImage(bitmap);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var brush = new SolidBrush(Color.FromArgb(255, 0, 51));
            g.FillEllipse(brush, 1, 1, 14, 14);

            using var whiteBrush = new SolidBrush(Color.White);
            Point[] playTriangle = {
                new Point(7, 5),
                new Point(7, 11),
                new Point(12, 8)
            };
            g.FillPolygon(whiteBrush, playTriangle);

            IntPtr handle = bitmap.GetHicon();
            try
            {
                using var temp = Icon.FromHandle(handle);
                return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
    }
}