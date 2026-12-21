using System.IO;
using System.Text.Json;

namespace YTMusicPopup
{
    public class AppSettings
    {
        public bool ShortcutsWhenActive { get; set; } = true;

        public bool ShortcutsInStandby { get; set; } = false;

        public bool AlwaysOnTop { get; set; } = true;

        // Auto = use GPU if available, Disabled = software rendering, Forced = ignore GPU blocklist
        public string GraphicsAcceleration { get; set; } = "Auto";

        public bool UseAlbumArtAsWallpaper { get; set; } = false;

        public string OriginalWallpaperPath { get; set; } = "";

        public string OriginalWallpaperStyle { get; set; } = "10";

        public string OriginalTileWallpaper { get; set; } = "0";

        public bool LastKnownLoggedIn { get; set; }

        private static string SettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YTMusicPopup",
            "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return new AppSettings();

                string json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public void Save()
        {
            try
            {
                string? directory = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
            }
            catch
            {
            }
        }
    }
}