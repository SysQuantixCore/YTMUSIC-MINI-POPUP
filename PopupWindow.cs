using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Bitmap = System.Drawing.Bitmap;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Encoder = System.Drawing.Imaging.Encoder;
using EncoderParameter = System.Drawing.Imaging.EncoderParameter;
using EncoderParameters = System.Drawing.Imaging.EncoderParameters;
using Graphics = System.Drawing.Graphics;
using ImageCodecInfo = System.Drawing.Imaging.ImageCodecInfo;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using DrawingImage = System.Drawing.Image;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace YTMusicPopup
{
    public class PopupWindow : Window
    {
        private WebView2 _webView;
        private Button? _btnAuth;
        private SettingsWindow? _settingsWindow;
        private ToastWindow? _toast;
        private Task<CoreWebView2Environment>? _environmentTask;
        private string? _lastLoginCheckUrl;
        private readonly AppSettings _settings = AppSettings.Load();
        private bool _isClosing = false;
        private bool _keepOpenForAuth = false;
        private bool _isLoggedIn = false;
        private int _screenshotIndex = 0;
        private bool _trimmedForProfile = false;
        private static readonly HttpClient _httpClient = new();
        private string? _lastWallpaperArtUrl;
        private string? _lastAlbumArtUrl;
        private string _lastVideoId = "";
        private string _currentTitle = "";
        private string _currentArtist = "";
        private bool _nitroActive = false;
        private string? _nitroResumeUrl = null;
        private bool _wallpaperApplied = false;
        private bool _manualWallpaperApplied = false;

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int VK_LEFT = 0x25;
        private const int VK_UP = 0x26;
        private const int VK_RIGHT = 0x27;
        private const int VK_DOWN = 0x28;
        private const int VK_SNAPSHOT = 0x2C;
        private const int VK_CONTROL = 0x11;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        private LowLevelKeyboardProc? _keyboardProc;
        private IntPtr _keyboardHook = IntPtr.Zero;

        public event EventHandler? LoginStateChanged;

        public bool IsLoggedIn => _isLoggedIn;

        private const string OfficialLoginUrl =
            "https://accounts.google.com/ServiceLogin?service=youtube&uilel=3&passive=true&continue=https%3A%2F%2Fwww.youtube.com%2Fsignin%3Faction_handle_signin%3Dtrue%26app%3Ddesktop%26hl%3Den%26next%3Dhttps%253A%252F%252Fmusic.youtube.com%252F&hl=en-US";

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hwProc);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        private const uint SPI_SETDESKWALLPAPER = 0x0014;
        private const uint SPI_GETDESKWALLPAPER = 0x0073;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWallpaper(uint action, uint param, string value, uint flags);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWallpaper(uint action, uint param, StringBuilder value, uint flags);

        public PopupWindow()
        {
            _environmentTask = CreateWebViewEnvironmentAsync();
            _isLoggedIn = _settings.LastKnownLoggedIn;

            Title = "YT Music";
            Width = 390;
            Height = 540;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = _settings.AlwaysOnTop;
            ShowInTaskbar = false;

            Deactivated += (s, e) =>
            {
                if (!_isClosing && !_keepOpenForAuth && _settingsWindow?.IsVisible != true)
                {
                    _toast?.Close();
                    Hide();
                    TrimMemory();
                }
            };

            var mainBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 18, 18)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(45, 45, 45)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                ClipToBounds = true
            };

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = CreateTopBar();
            Grid.SetRow(topBar, 0);
            grid.Children.Add(topBar);

            _webView = new WebView2
            {
                DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, 18, 18, 18)
            };
            Grid.SetRow(_webView, 1);
            grid.Children.Add(_webView);

            mainBorder.Child = grid;
            Content = mainBorder;

            Loaded += async (s, e) => await InitializeWebViewAsync();

            _keyboardProc = KeyboardHookProc;
            _keyboardHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyboardProc, GetModuleHandle(null), 0);
        }

        private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && wParam == (IntPtr)WM_KEYDOWN && !_isClosing)
            {
                bool active = IsActive;
                bool enabled = active
                    ? _settings.ShortcutsWhenActive
                    : _settings.ShortcutsInStandby;

                if (enabled)
                {
                    // Standby requires Ctrl + arrows so plain arrows still work in other apps
                    bool ctrlDown = (GetKeyState(VK_CONTROL) & 0x80) != 0;
                    if (active || ctrlDown)
                    {
                        int key = Marshal.ReadInt32(lParam);
                        bool handled = true;

                        switch (key)
                        {
                            case VK_RIGHT:
                                NextTrack();
                                break;
                            case VK_LEFT:
                                PreviousTrack();
                                break;
                            case VK_UP:
                                AdjustVolume(5);
                                break;
                            case VK_DOWN:
                                AdjustVolume(-5);
                                break;
                            case VK_SNAPSHOT:
                                if (active) CaptureScreenshot();
                                else handled = false;
                                break;
                            default:
                                handled = false;
                                break;
                        }

                        if (handled) return IntPtr.Zero;
                    }
                }
            }

            return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private Border CreateTopBar()
        {
            var bar = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(24, 24, 24)),
                Padding = new Thickness(12, 0, 8, 0)
            };

            bar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && !IsClickOnButton(e.OriginalSource))
                    DragMove();
            };

            var dock = new DockPanel { LastChildFill = true };

            var title = new TextBlock
            {
                Text = "YT Music Mini",
                Foreground = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(title, Dock.Left);

            var controlsPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            _btnAuth = new Button
            {
                Content = _isLoggedIn ? "Sign Out" : "Sign In / Register",
                ToolTip = _isLoggedIn
                    ? "Sign out of YouTube Music"
                    : "Open official YouTube Music sign-in or account creation page",
                Height = 24,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(0, 0, 6, 0),
                Background = new SolidColorBrush(_isLoggedIn
                    ? Color.FromRgb(80, 80, 80)
                    : Color.FromRgb(204, 0, 41)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            _btnAuth.Click += (s, e) =>
            {
                if (_isLoggedIn)
                    Logout();
                else
                    OpenLoginOrRegister();
            };

            var btnSettings = CreateHeaderButton("⚙", "Settings", () => OpenSettings());
            var btnScreenshot = CreateHeaderButton("📷", "Take screenshot (ScreenShots folder)", () => CaptureScreenshot());
            var btnHome = CreateHeaderButton("⌂", "Home", () => NavigateHome());
            var btnHide = CreateHeaderButton("—", "Minimize to Tray", () =>
            {
                _keepOpenForAuth = false;
                _settingsWindow?.Close();
                _toast?.Close();
                Hide();
                TrimMemory();
            });

            controlsPanel.Children.Add(_btnAuth);
            controlsPanel.Children.Add(btnSettings);
            controlsPanel.Children.Add(btnScreenshot);
            controlsPanel.Children.Add(btnHome);
            controlsPanel.Children.Add(btnHide);

            dock.Children.Add(title);
            dock.Children.Add(controlsPanel);
            bar.Child = dock;

            return bar;
        }

        private static IEnumerable<string> GetArtUrlCandidates(string url, string videoId)
        {
            // Best quality: YouTube's own video thumbnails (up to 1280x720)
            if (!string.IsNullOrWhiteSpace(videoId))
            {
                foreach (string name in new[] { "maxresdefault", "sddefault", "hq720", "hqdefault" })
                    yield return $"https://i.ytimg.com/vi/{videoId}/{name}.jpg";
            }

            yield return url;

            if (Regex.IsMatch(url, @"i\.ytimg\.com|img\.youtube\.com", RegexOptions.IgnoreCase))
            {
                foreach (string name in new[] { "maxresdefault", "sddefault", "hq720", "hqdefault" })
                {
                    yield return Regex.Replace(
                        url,
                        @"/(?:maxresdefault|sddefault|hq720|hqdefault|mqdefault|default|0|1|2|3)\.jpg",
                        "/" + name + ".jpg",
                        RegexOptions.IgnoreCase);
                }
            }
            else
            {
                // Google user content thumbnails: ask for the largest size
                string baseUrl = Regex.Replace(url, @"=[sw]\d+.*$", "", RegexOptions.IgnoreCase);
                foreach (string size in new[] { "s2000", "s1200", "w2000-h2000-l90-rj", "w1200-h1200-l90-rj" })
                    yield return baseUrl + "=" + size;
            }
        }

        private async Task ApplyAlbumArtWallpaperAsync(string url, string videoId, bool force = false)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            if (!force && !_settings.UseAlbumArtAsWallpaper) return;
            if (!force && url == _lastWallpaperArtUrl) return;
            _lastWallpaperArtUrl = url;

            byte[]? bestImage = null;
            int bestArea = 0;

            var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
            int targetWidth = screen.Width;
            int targetHeight = screen.Height;

            try
            {
                foreach (string candidate in GetArtUrlCandidates(url, videoId).Distinct())
                {
                    try
                    {
                        byte[] bytes = await _httpClient.GetByteArrayAsync(candidate);
                        using var stream = new MemoryStream(bytes);
                        using DrawingImage decoded = DrawingImage.FromStream(stream);

                        int area = decoded.Width * decoded.Height;
                        if (area > bestArea)
                        {
                            bestArea = area;
                            bestImage = bytes;
                        }
                        if (decoded.Width >= targetWidth) break;
                    }
                    catch
                    {
                        // Try the next URL variant
                    }
                }

                if (bestImage == null) return;

                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "YTMusicPopup", "Wallpapers");
                Directory.CreateDirectory(folder);

                string path = Path.Combine(folder, "current.jpg");
                using var source = new MemoryStream(bestImage);
                using DrawingImage decodedBest = DrawingImage.FromStream(source);

                // Render at the actual screen resolution using high-quality resampling
                using var final = new Bitmap(targetWidth, targetHeight, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                using var graphics = Graphics.FromImage(final);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;

                double scale = Math.Max(
                    (double)targetWidth / decodedBest.Width,
                    (double)targetHeight / decodedBest.Height);
                int drawWidth = (int)Math.Ceiling(decodedBest.Width * scale);
                int drawHeight = (int)Math.Ceiling(decodedBest.Height * scale);
                graphics.DrawImage(decodedBest,
                    (targetWidth - drawWidth) / 2,
                    (targetHeight - drawHeight) / 2,
                    drawWidth, drawHeight);

                ImageCodecInfo jpegCodec = ImageCodecInfo.GetImageEncoders()
                    .First(codec => codec.FormatID == ImageFormat.Jpeg.Guid);
                using var encoderParams = new EncoderParameters(1);
                encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 95L);
                final.Save(path, jpegCodec, encoderParams);

                SetDesktopWallpaper(path, "10", "0");
                _wallpaperApplied = true;

                try
                {
                    File.AppendAllText(Path.Combine(folder, "wallpaper.log"),
                        $"{DateTime.Now:HH:mm:ss} source={url} videoId={videoId} " +
                        $"best={decodedBest.Width}x{decodedBest.Height} saved={targetWidth}x{targetHeight}" + Environment.NewLine);
                }
                catch { }
            }
            catch
            {
                // Network or wallpaper failures must not affect playback
            }
        }

        private void CaptureOriginalWallpaperIfNeeded()
        {
            if (!string.IsNullOrEmpty(_settings.OriginalWallpaperPath)) return;

            var buffer = new StringBuilder(260);
            if (GetWallpaper(SPI_GETDESKWALLPAPER, (uint)buffer.Capacity, buffer, 0))
            {
                _settings.OriginalWallpaperPath = buffer.ToString();

                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop");
                    if (key != null)
                    {
                        _settings.OriginalWallpaperStyle = key.GetValue("WallpaperStyle") as string ?? "10";
                        _settings.OriginalTileWallpaper = key.GetValue("TileWallpaper") as string ?? "0";
                    }
                }
                catch { }

                _settings.Save();
            }
        }

        private static void SetDesktopWallpaper(string path, string style, string tile)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop", true);
                if (key != null)
                {
                    key.SetValue("Wallpaper", path, RegistryValueKind.String);
                    key.SetValue("WallpaperStyle", style, RegistryValueKind.String);
                    key.SetValue("TileWallpaper", tile, RegistryValueKind.String);
                }
            }
            catch { }

            SetWallpaper(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }

        private async void OnWallpaperOptionChanged(bool enabled)
        {
            if (enabled)
            {
                CaptureOriginalWallpaperIfNeeded();

                // The page only posts the artwork when the track changes, so reapply it now
                if (!string.IsNullOrEmpty(_lastAlbumArtUrl))
                {
                    _lastWallpaperArtUrl = null;
                    await ApplyAlbumArtWallpaperAsync(_lastAlbumArtUrl, _lastVideoId);
                }
            }
            else if (_wallpaperApplied)
            {
                RestoreWallpaper();
            }
        }

        private async void OnSetLastWallpaperRequested()
        {
            if (_manualWallpaperApplied)
            {
                RestoreWallpaper();
                ShowToast("Original wallpaper restored", "🖼️");
                return;
            }

            if (string.IsNullOrEmpty(_lastAlbumArtUrl))
            {
                ShowToast("No album art available yet", "⚠️");
                return;
            }

            CaptureOriginalWallpaperIfNeeded();
            _lastWallpaperArtUrl = null;
            await ApplyAlbumArtWallpaperAsync(_lastAlbumArtUrl, _lastVideoId, force: true);

            if (_wallpaperApplied)
            {
                _manualWallpaperApplied = true;
                ShowToast("Wallpaper set to last album art", "🖼️");
            }
            else
            {
                ShowToast("Could not set the wallpaper", "⚠️");
            }
        }

        private void RestoreWallpaper()
        {
            string original = _settings.OriginalWallpaperPath;
            if (!string.IsNullOrEmpty(original) && File.Exists(original))
                SetDesktopWallpaper(original, _settings.OriginalWallpaperStyle, _settings.OriginalTileWallpaper);

            _wallpaperApplied = false;
            _manualWallpaperApplied = false;
            _lastWallpaperArtUrl = null;
        }

        private bool IsNitroTrack()
        {
            return _currentTitle.IndexOf("2 MUCH", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   _currentArtist.IndexOf("Don Toliver", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void UpdateNitroState()
        {
            bool active = IsNitroTrack();

            // Discovering the easter egg permanently unlocks NITRO. From then on
            // the button stays available and the DSP applies to every song/video.
            if (active && !_settings.NitroUnlocked)
            {
                _settings.NitroUnlocked = true;
                _settings.Save();
                ShowToast("NITRO unlocked\navailable for all media", "🏎️");
            }

            if (active == _nitroActive) return;

            _nitroActive = active;
            _settingsWindow?.SetNitroVisible(active || _settings.NitroUnlocked);
        }

        private void OpenSettings()
        {
            if (_settingsWindow?.IsVisible == true)
            {
                _settingsWindow.Close();
                return;
            }

            _settingsWindow = new SettingsWindow(_settings);
            _settingsWindow.AlwaysOnTopChanged += (s, e) => Topmost = _settings.AlwaysOnTop;
            _settingsWindow.WallpaperOptionChanged += (s, enabled) => OnWallpaperOptionChanged(enabled);
            _settingsWindow.SetLastWallpaperRequested += (s, e) => OnSetLastWallpaperRequested();
            _settingsWindow.NitroRequested += (s, e) => ToggleNitroAudio();
            _settingsWindow.SetNitroVisible(_nitroActive || _settings.NitroUnlocked);
            _settingsWindow.SetNitroAudioActive(_settings.NitroAudioEnabled);
            _settingsWindow.Closed += (s, e) =>
            {
                if (ReferenceEquals(_settingsWindow, s))
                    _settingsWindow = null;
                if (!_isClosing) Activate();
            };
            _settingsWindow.ShowNear(this);
        }

        private void ShowToast(string message, string icon = "📷")
        {
            try
            {
                _toast?.Close();
                _toast = new ToastWindow(message, icon);
                _toast.ShowNear(this);
            }
            catch { }
        }

        private void CaptureScreenshot()
        {
            Dispatcher.BeginInvoke(new Action(CaptureScreenshotCore), DispatcherPriority.Render);
        }

        private void CaptureScreenshotCore()
        {
            try
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                if (handle == IntPtr.Zero || !GetWindowRect(handle, out RECT rect)) return;

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (width <= 0 || height <= 0) return;

                string folder = Path.Combine(AppContext.BaseDirectory, "ScreenShots");
                Directory.CreateDirectory(folder);

                string stamp = DateTime.Now.ToString("MM_dd-HH-mm", System.Globalization.CultureInfo.InvariantCulture);
                string prefix = "Screen(" + stamp + ")-";
                string path;

                do
                {
                    string index = _screenshotIndex.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
                    path = Path.Combine(folder, prefix + index + ".jpg");
                    _screenshotIndex++;
                }
                while (File.Exists(path));

                using var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using var graphics = Graphics.FromImage(bitmap);
                graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new System.Drawing.Size(width, height));

                ImageCodecInfo jpegCodec = ImageCodecInfo.GetImageEncoders()
                    .First(codec => codec.FormatID == ImageFormat.Jpeg.Guid);

                using var encoderParams = new EncoderParameters(1);
                encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 92L);
                bitmap.Save(path, jpegCodec, encoderParams);

                ShowToast("Screenshot saved\n" + Path.GetFileName(path));
            }
            catch { }
        }

        private static bool IsClickOnButton(object originalSource)
        {
            DependencyObject? element = originalSource as DependencyObject;
            while (element != null)
            {
                if (element is Button) return true;
                element = VisualTreeHelper.GetParent(element);
            }
            return false;
        }

        private Button CreateHeaderButton(string text, string tooltip, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                ToolTip = tooltip,
                Width = 26,
                Height = 26,
                Margin = new Thickness(2, 0, 0, 0),
                Background = Brushes.Transparent,
                Foreground = Brushes.LightGray,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                Cursor = Cursors.Hand
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private Task<CoreWebView2Environment> CreateWebViewEnvironmentAsync()
        {
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "YTMusicPopup_Profile"
            );

            // NITRO requires the GPU path; never emit --disable-gpu while it is on.
            string gpuArgs;
            if (_settings.NitroAudioEnabled)
            {
                gpuArgs = "";
            }
            else
            {
                gpuArgs = _settings.GraphicsAcceleration switch
                {
                    "Disabled" => " --disable-gpu",
                    "Forced" => " --ignore-gpu-blocklist --enable-gpu-rasterization",
                    _ => ""
                };
            }

            string nitroArgs = _settings.NitroAudioEnabled
                ? BuildProfile.NitroAudioArgs + BuildProfile.NitroRendererLimit
                : "";

            string rendererLimit = BuildProfile.Is64Bit || _settings.NitroAudioEnabled
                ? ""
                : " --renderer-process-limit=2";

            var options = new CoreWebView2EnvironmentOptions
            {
                AdditionalBrowserArguments =
                    "--no-first-run " +
                    "--no-default-browser-check " +
                    "--disable-features=" + BuildProfile.DisabledFeatures + " " +
                    "--disable-background-networking " +
                    "--disable-component-update " +
                    "--disable-domain-reliability " +
                    "--disable-default-apps " +
                    "--disable-extensions " +
                    "--disable-sync " +
                    "--disable-breakpad " +
                    "--disk-cache-size=" + BuildProfile.DiskCacheBytes +
                    rendererLimit +
                    gpuArgs +
                    nitroArgs
            };

            return CoreWebView2Environment.CreateAsync(null, userDataFolder, options);
        }

        private async Task InitializeWebViewAsync()
        {
            var env = await (_environmentTask ??= CreateWebViewEnvironmentAsync());
            await _webView.EnsureCoreWebView2Async(env);

            WireWebViewEvents();

            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                window.addEventListener('DOMContentLoaded', () => {
                    if (window.location.hostname !== 'music.youtube.com') return;

                    const style = document.createElement('style');
                    style.innerHTML = `
                        #guide, tp-yt-app-drawer { display: none !important; }
                        ::-webkit-scrollbar { width: 4px; }
                        ::-webkit-scrollbar-thumb { background: #444; border-radius: 2px; }

                        .ytp-chrome-bottom, .ytp-chrome-top, .ytp-gradient-bottom,
                        .ytp-gradient-top, ytmusic-player-bar {
                            opacity: 1 !important;
                            visibility: visible !important;
                        }
                        .ytp-idle .ytp-chrome-bottom, .ytp-idle .ytp-chrome-top {
                            opacity: 1 !important;
                            visibility: visible !important;
                        }

                        /* Block stray clicks on video surface so pausing cannot resume unexpectedly */
                        #song-video { pointer-events: none !important; }
                        .ytp-chrome-bottom, .ytp-chrome-top, .ytp-chrome-controls,
                        .ytp-button, ytmusic-player-bar { pointer-events: auto !important; }
                    `;
                    document.head.appendChild(style);

                    setInterval(() => {
                        const player = document.querySelector('#movie_player');
                        if (player) player.classList.remove('ytp-idle');
                    }, 700);

                    // Switch to the video tab by default instead of static album art
                    let attempts = 0;
                    const viewTimer = setInterval(() => {
                        if (window.__ytmDefaultViewApplied || attempts++ > 12) {
                            clearInterval(viewTimer);
                            return;
                        }
                        const tabs = document.querySelectorAll('[role=tab], tp-yt-paper-tab');
                        for (const tab of tabs) {
                            const text = (tab.innerText || tab.textContent || '').trim().toLowerCase();
                            if (text !== 'video' && text !== 'vÍdeo') continue;

                            window.__ytmDefaultViewApplied = true;
                            const selected = tab.getAttribute('aria-selected') === 'true' ||
                                             tab.classList.contains('iron-selected');
                            if (!selected) tab.click();
                            clearInterval(viewTimer);
                            break;
                        }
                    }, 400);
                });
            ");

            // Send the current Media Session artwork (album cover) to the host
            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                let lastTrackKey = null;
                setInterval(() => {
                    if (window.location.hostname !== 'music.youtube.com') return;
                    const media = navigator.mediaSession && navigator.mediaSession.metadata;
                    const art = media && media.artwork && media.artwork[0] && media.artwork[0].src;
                    const title = (media && media.title) || '';
                    const artist = (media && media.artist) || '';
                    const key = art + '|' + title + '|' + artist;
                    if (art && key !== lastTrackKey) {
                        lastTrackKey = key;
                        const videoId = new URLSearchParams(location.search).get('v') || '';
                        window.chrome.webview.postMessage({
                            type: 'albumart', url: art, videoId: videoId, title: title, artist: artist
                        });
                    }
                }, 1500);
            ");

            // NITRO audio graph: compressor + 3-band EQ inserted on the media element.
            // Once unlocked it follows the current <video> element, so it keeps
            // processing every song and video even when YouTube replaces the player.
            await _webView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(@"
                window.__ytmNitro = {
                    enabled: " + (_settings.NitroAudioEnabled ? "true" : "false") + @",
                    ctx: null,
                    source: null,
                    video: null,
                    compressor: null,
                    low: null,
                    mid: null,
                    high: null,

                    ensureSource: function () {
                        const Ctx = window.AudioContext || window.webkitAudioContext;
                        if (!Ctx) return false;

                        const video = document.querySelector('video');
                        if (!video) return false;

                        if (!this.ctx) {
                            this.ctx = new Ctx();

                            this.low = this.ctx.createBiquadFilter();
                            this.low.type = 'lowshelf';
                            this.low.frequency.value = 180;
                            this.low.gain.value = 3;

                            this.mid = this.ctx.createBiquadFilter();
                            this.mid.type = 'peaking';
                            this.mid.frequency.value = 1200;
                            this.mid.Q.value = 0.9;
                            this.mid.gain.value = -1.5;

                            this.high = this.ctx.createBiquadFilter();
                            this.high.type = 'highshelf';
                            this.high.frequency.value = 6000;
                            this.high.gain.value = 2.5;

                            this.compressor = this.ctx.createDynamicsCompressor();
                            this.compressor.threshold.value = -18;
                            this.compressor.knee.value = 12;
                            this.compressor.ratio.value = 4;
                            this.compressor.attack.value = 0.004;
                            this.compressor.release.value = 0.18;

                            this.low.connect(this.mid);
                            this.mid.connect(this.high);
                            this.high.connect(this.compressor);
                            this.compressor.connect(this.ctx.destination);
                        }

                        // YouTube swaps the <video> element between tracks/videos.
                        // createMediaElementSource can only be called once per element,
                        // so rebind when the element changes.
                        if (this.video !== video) {
                            if (this.source) {
                                try { this.source.disconnect(); } catch (e) { }
                            }
                            this.video = video;
                            this.source = this.ctx.createMediaElementSource(video);
                            this.source.connect(this.low);
                        }

                        if (this.ctx.state === 'suspended') this.ctx.resume();
                        return true;
                    },

                    apply: function (on) {
                        this.enabled = on;
                        if (on && !this.ensureSource()) return false;
                        if (!this.ctx) return false;

                        this.compressor.threshold.value = on ? -18 : 0;
                        this.compressor.ratio.value = on ? 4 : 1;
                        this.low.gain.value = on ? 3 : 0;
                        this.mid.gain.value = on ? -1.5 : 0;
                        this.high.gain.value = on ? 2.5 : 0;
                        return true;
                    }
                };

                setInterval(() => {
                    if (!window.__ytmNitro.enabled) return;
                    window.__ytmNitro.ensureSource();
                }, 1500);
            ");

            string target = _nitroResumeUrl ?? "https://music.youtube.com";
            _nitroResumeUrl = null;
            _webView.CoreWebView2.Navigate(target);
        }

        private void WireWebViewEvents()
        {
            // Keep popup open while native JS dialogs (e.g. beforeunload) are active
            _webView.CoreWebView2.ScriptDialogOpening += (s, e) =>
            {
                _keepOpenForAuth = true;
                if (e.Kind == CoreWebView2ScriptDialogKind.Beforeunload)
                    e.Accept();
                ReleaseKeepOpenAfterDelay(2500);
            };

            // Receive the album art URL sent by the injected script
            _webView.CoreWebView2.WebMessageReceived += async (s, e) =>
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(e.WebMessageAsJson);
                    if (doc.RootElement.TryGetProperty("type", out JsonElement type) &&
                        type.GetString() == "albumart" &&
                        doc.RootElement.TryGetProperty("url", out JsonElement url))
                    {
                        string videoId = doc.RootElement.TryGetProperty("videoId", out JsonElement id)
                            ? id.GetString() ?? ""
                            : "";
                        string artUrl = url.GetString() ?? "";
                        _lastAlbumArtUrl = artUrl;
                        _lastVideoId = videoId;
                        _currentTitle = doc.RootElement.TryGetProperty("title", out JsonElement titleEl)
                            ? titleEl.GetString() ?? ""
                            : "";
                        _currentArtist = doc.RootElement.TryGetProperty("artist", out JsonElement artistEl)
                            ? artistEl.GetString() ?? ""
                            : "";
                        UpdateNitroState();
                        await ApplyAlbumArtWallpaperAsync(artUrl, videoId);
                    }
                }
                catch { }
            };

            _webView.CoreWebView2.NavigationCompleted += async (s, e) =>
            {
                string currentUrl = _webView.CoreWebView2.Source ?? "";
                if (currentUrl.StartsWith("https://music.youtube.com", StringComparison.OrdinalIgnoreCase))
                {
                    _keepOpenForAuth = false;
                    if (currentUrl == _lastLoginCheckUrl) return;

                    _lastLoginCheckUrl = currentUrl;
                    await UpdateLoginStateAsync();

                    if (!BuildProfile.Is64Bit && !_trimmedForProfile)
                    {
                        _trimmedForProfile = true;
                        TrimMemory();
                    }
                }
            };
        }

        private async void ToggleNitroAudio()
        {
            bool enable = !_settings.NitroAudioEnabled;
            _settings.NitroAudioEnabled = enable;
            _settings.Save();
            _settingsWindow?.SetNitroAudioActive(enable);

            bool applied = false;
            try
            {
                if (_webView.CoreWebView2 != null)
                {
                    string script = "window.__ytmNitro && window.__ytmNitro.apply(" +
                                    (enable ? "true" : "false") + ");";
                    string result = await _webView.CoreWebView2.ExecuteScriptAsync(script);
                    applied = result.Contains("true");
                }
            }
            catch { }

            if (enable)
            {
                if (applied)
                {
                    ShowToast("NITRO ON\nactive for all songs and videos", "🏎️");
                }
                else
                {
                    ShowToast("NITRO enabled\nrestart popup for GPU path", "🏎️");
                }
            }
            else
            {
                ShowToast("NITRO OFF\nstandard audio active", "🔊");
            }
        }

        public async void NavigateHome()
        {
            if (_webView?.CoreWebView2 == null) return;

            _keepOpenForAuth = true;

            try
            {
                // Use SPA navigation to avoid a full page reload and native "unsaved changes" prompts
                await _webView.CoreWebView2.ExecuteScriptAsync(@"
                    (() => {
                        const link = document.querySelector('a[href='/'], ytmusic-nav-bar a[href='/']');
                        if (link) { link.click(); return; }
                        history.pushState(null, '', '/');
                        window.dispatchEvent(new PopStateEvent('popstate'));
                    })()
                ");
            }
            catch { }

            ReleaseKeepOpenAfterDelay();
        }

        private void ReleaseKeepOpenAfterDelay(int milliseconds = 1500)
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            EventHandler? handler = null;
            handler = (s, e) =>
            {
                timer.Stop();
                timer.Tick -= handler;
                if (!_isClosing)
                {
                    _keepOpenForAuth = false;
                    Activate();
                }
            };
            timer.Tick += handler;
            timer.Start();
        }

        public void OpenLoginOrRegister()
        {
            _keepOpenForAuth = true;
            _lastLoginCheckUrl = null;

            if (!IsVisible)
            {
                Show();
                PositionNearTray();
            }

            Activate();
            _webView.CoreWebView2?.Navigate(OfficialLoginUrl);
        }

        public void Logout()
        {
            _keepOpenForAuth = true;
            _lastLoginCheckUrl = null;

            if (!IsVisible)
            {
                Show();
                PositionNearTray();
            }

            Activate();

            _webView.CoreWebView2?.Navigate(
                "https://accounts.google.com/Logout?hl=en-US&continue=https%3A%2F%2Fmusic.youtube.com");
        }

        private async Task UpdateLoginStateAsync()
        {
            if (_webView?.CoreWebView2 == null) return;

            bool loggedIn = false;

            try
            {
                var cookieNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var uri in new[] { "https://music.youtube.com/", "https://accounts.google.com/" })
                {
                    var cookies = await _webView.CoreWebView2.CookieManager.GetCookiesAsync(uri);
                    foreach (var cookie in cookies)
                        cookieNames.Add(cookie.Name);
                }
                loggedIn = new[] { "SID", "HSID", "SSID" }.Any(name => cookieNames.Contains(name));
            }
            catch { }

            if (!loggedIn)
            {
                try
                {
                    string result = await _webView.CoreWebView2.ExecuteScriptAsync(@"
                        (() => {
                            const nav = document.querySelector('ytmusic-nav-bar');
                            if (!nav) return false;
                            return !!nav.querySelector('#avatar-button, ytmusic-avatar-button, #account-button, [aria-label*=\'account\' i], [aria-label*=\'conta\' i]');
                        })()
                    ");
                    loggedIn = result.Contains("true");
                }
                catch { }
            }

            if (loggedIn == _isLoggedIn) return;

            _isLoggedIn = loggedIn;
            _settings.LastKnownLoggedIn = loggedIn;
            _settings.Save();
            RefreshAuthButton();
            LoginStateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RefreshAuthButton()
        {
            if (_btnAuth == null) return;

            _btnAuth.Content = _isLoggedIn ? "Sign Out" : "Sign In / Register";
            _btnAuth.ToolTip = _isLoggedIn
                ? "Sign out of YouTube Music"
                : "Open official YouTube Music sign-in or account creation page";
            _btnAuth.Background = new SolidColorBrush(_isLoggedIn
                ? Color.FromRgb(80, 80, 80)
                : Color.FromRgb(204, 0, 41));
        }

        public void PositionNearTray()
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - Width - 12;
            Top = workArea.Bottom - Height - 12;
        }

        public async void TogglePlayPause()
        {
            if (_webView?.CoreWebView2 != null)
            {
                await _webView.CoreWebView2.ExecuteScriptAsync(
                    "document.querySelector('#play-pause-button')?.click();"
                );
            }
        }

        public async void NextTrack()
        {
            if (_webView?.CoreWebView2 != null)
            {
                await _webView.CoreWebView2.ExecuteScriptAsync(
                    "document.querySelector('.next-button')?.click();"
                );
            }
        }

        public async void PreviousTrack()
        {
            if (_webView.CoreWebView2 == null) return;

            await _webView.CoreWebView2.ExecuteScriptAsync(@"
                (() => {
                    const selectors = [
                        '.prev-button',
                        '#previous-button',
                        'ytmusic-player-bar .prev-button',
                        'button[title*=Previous i]',
                        'button[aria-label*=previous i]'
                    ];
                    for (const selector of selectors) {
                        const button = document.querySelector(selector);
                        if (button) { button.click(); return; }
                    }
                })()
            ");
        }

        public async void AdjustVolume(int delta)
        {
            if (_webView.CoreWebView2 == null) return;

            string script = @"
                (() => {
                    const roots = [document];
                    document.querySelectorAll('ytmusic-player-bar, ytmusic-app').forEach(el => {
                        if (el.shadowRoot) roots.push(el.shadowRoot);
                    });

                    const selectors = [
                        '#volume-slider',
                        'tp-yt-paper-slider[aria-label*=volume i]',
                        'tp-yt-paper-slider',
                        '[role=slider][aria-label*=volume i]'
                    ];

                    for (const root of roots) {
                        for (const selector of selectors) {
                            const slider = root.querySelector(selector);
                            if (!slider) continue;

                            let current = Number(slider.getAttribute('value'));
                            if (!Number.isFinite(current)) current = Number(slider.value);
                            if (!Number.isFinite(current)) current = 50;

                            const next = Math.max(0, Math.min(100, current + " + delta + @"));
                            slider.value = next;
                            slider.setAttribute('value', String(next));
                            slider.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
                            slider.dispatchEvent(new Event('change', { bubbles: true, composed: true }));
                            return;
                        }
                    }
                })()
            ";

            await _webView.CoreWebView2.ExecuteScriptAsync(script);
        }

        private void TrimMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle);
            }
            catch { }
        }

        public void CloseAndDispose()
        {
            _isClosing = true;

            if (_keyboardHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            _keyboardProc = null;

            // Keep the wallpaper applied after the app closes; it is restored only
            // when the user disables the option or clicks "Set wallpaper" again.
            _settingsWindow?.Close();
            _toast?.Close();
            _webView?.Dispose();
            Close();
        }
    }
}
