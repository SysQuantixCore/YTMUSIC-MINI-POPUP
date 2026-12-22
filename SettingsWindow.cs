using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;
using Color = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;

namespace YTMusicPopup
{
    /// <summary>
    /// Separate top-level window so opening settings never hides/shows the WebView2 HWND
    /// (which caused rendering artifacts) and is not hidden behind it (airspace).
    /// </summary>
    internal sealed class SettingsWindow : Window
    {
        private readonly AppSettings _settings;

        public event EventHandler? AlwaysOnTopChanged;

        public event EventHandler<bool>? WallpaperOptionChanged;

        public event EventHandler? SetLastWallpaperRequested;

        public event EventHandler? NitroRequested;

        private readonly Button _nitroButton;

        public SettingsWindow(AppSettings settings)
        {
            _settings = settings;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;

            var border = new Border
            {
                Width = 360,
                Background = new SolidColorBrush(Color.FromRgb(28, 28, 28)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 16,
                    ShadowDepth = 2,
                    Opacity = 0.6,
                    Color = Colors.Black
                }
            };

            var stack = new StackPanel();

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            var close = new Button
            {
                Content = "✕",
                Width = 24,
                Height = 24,
                Background = Brushes.Transparent,
                Foreground = Brushes.LightGray,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Close"
            };
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            header.Children.Add(close);
            header.Children.Add(new TextBlock
            {
                Text = "Settings",
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            });
            stack.Children.Add(header);

            stack.Children.Add(CreateCheckBox(
                "Shortcuts when pop-up is active",
                "Arrow keys + PrintScreen while the pop-up is focused",
                _settings.ShortcutsWhenActive,
                value =>
                {
                    _settings.ShortcutsWhenActive = value;
                    _settings.Save();
                }));

            stack.Children.Add(CreateCheckBox(
                "Shortcuts in standby (Ctrl + arrows)",
                "Ctrl + arrows work even when the pop-up is in the tray",
                _settings.ShortcutsInStandby,
                value =>
                {
                    _settings.ShortcutsInStandby = value;
                    _settings.Save();
                }));

            stack.Children.Add(CreateCheckBox(
                "Always on top",
                "Keep the pop-up above other windows",
                _settings.AlwaysOnTop,
                value =>
                {
                    _settings.AlwaysOnTop = value;
                    _settings.Save();
                    AlwaysOnTopChanged?.Invoke(this, EventArgs.Empty);
                }));

            var wallpaperRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var setLastButton = new Button
            {
                Content = "Set wallpaper",
                ToolTip = "Set the most recent album art as the current desktop wallpaper (click again to restore)",
                Height = 22,
                Padding = new Thickness(8, 0, 8, 0),
                FontSize = 10,
                Background = new SolidColorBrush(Color.FromRgb(60, 60, 60)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            setLastButton.Click += (s, e) => SetLastWallpaperRequested?.Invoke(this, EventArgs.Empty);
            DockPanel.SetDock(setLastButton, Dock.Right);
            wallpaperRow.Children.Add(setLastButton);
            wallpaperRow.Children.Add(CreateCheckBox(
                "Use album art as wallpaper",
                "Changes the Windows wallpaper on every track",
                _settings.UseAlbumArtAsWallpaper,
                value =>
                {
                    _settings.UseAlbumArtAsWallpaper = value;
                    _settings.Save();
                    WallpaperOptionChanged?.Invoke(this, value);
                }));
            stack.Children.Add(wallpaperRow);

            _nitroButton = new Button
            {
                Content = "NITRO",
                Visibility = _settings.NitroUnlocked ? Visibility.Visible : Visibility.Collapsed,
                Height = 28,
                Margin = new Thickness(0, 2, 0, 10),
                Background = new SolidColorBrush(Color.FromRgb(12, 12, 12)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(225, 0, 35)),
                BorderThickness = new Thickness(1, 0, 4, 0),
                FontSize = 13,
                FontWeight = FontWeights.ExtraBold,
                FontStyle = FontStyles.Italic,
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "Easter egg - click to toggle GPU audio processing"
            };
            _nitroButton.Click += (s, e) => NitroRequested?.Invoke(this, EventArgs.Empty);
            stack.Children.Add(_nitroButton);

            var gpuPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            gpuPanel.Children.Add(new TextBlock
            {
                Text = "Graphics acceleration",
                Foreground = Brushes.White,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var gpuCombo = new ComboBox { Width = 300 };
            gpuCombo.Items.Add(new ComboBoxItem { Content = "If available (default)", Tag = "Auto" });
            gpuCombo.Items.Add(new ComboBoxItem { Content = "Disabled (software)", Tag = "Disabled" });
            gpuCombo.Items.Add(new ComboBoxItem { Content = "Forced", Tag = "Forced" });
            foreach (ComboBoxItem item in gpuCombo.Items)
            {
                if ((item.Tag as string) == _settings.GraphicsAcceleration)
                {
                    gpuCombo.SelectedItem = item;
                    break;
                }
            }
            gpuCombo.SelectionChanged += (s, e) =>
            {
                if (gpuCombo.SelectedItem is ComboBoxItem item && item.Tag is string value)
                {
                    _settings.GraphicsAcceleration = value;
                    _settings.Save();
                }
            };
            gpuPanel.Children.Add(gpuCombo);
            gpuPanel.Children.Add(new TextBlock
            {
                Text = "Applied after restarting the popup.",
                Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                FontSize = 10,
                Margin = new Thickness(0, 3, 0, 0)
            });
            stack.Children.Add(gpuPanel);

            stack.Children.Add(new TextBlock
            {
                Text = "Keys (pop-up active):\n  →  Next track        ←  Previous track\n  ↑  Volume +5%       ↓  Volume -5%\n  PrtSc  Take screenshot",
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0)
            });

            stack.Children.Add(new TextBlock
            {
                Text = "Build: " + BuildProfile.Description,
                Foreground = new SolidColorBrush(Color.FromRgb(140, 140, 140)),
                FontSize = 10,
                Margin = new Thickness(0, 10, 0, 0)
            });

            border.Child = stack;
            Content = border;
        }

        public void SetNitroVisible(bool visible)
        {
            _nitroButton.Visibility = (visible || _settings.NitroUnlocked)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public void SetNitroAudioActive(bool active)
        {
            _nitroButton.Background = new SolidColorBrush(active
                ? Color.FromRgb(225, 0, 35)
                : Color.FromRgb(12, 12, 12));
            _nitroButton.Foreground = active ? Brushes.Black : Brushes.White;
            _nitroButton.ToolTip = active
                ? "NITRO audio processing is ON for all media - click to turn off"
                : "Toggle NITRO audio processing for all songs and videos";
        }

        public void ShowNear(Window owner)
        {
            Show();
            Left = owner.Left + (owner.ActualWidth - ActualWidth) / 2;
            Top = owner.Top + 60;
        }

        private static CheckBox CreateCheckBox(string text, string tooltip, bool isChecked, Action<bool> onChanged)
        {
            var checkBox = new CheckBox
            {
                Content = text,
                ToolTip = tooltip,
                IsChecked = isChecked,
                Foreground = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
                Margin = new Thickness(0, 0, 0, 10),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            checkBox.Checked += (s, e) => onChanged(true);
            checkBox.Unchecked += (s, e) => onChanged(false);
            return checkBox;
        }
    }
}
