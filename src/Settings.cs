using System;
using System.IO;
using System.Text;

namespace Broken
{
    public sealed class AppSettings
    {
        public bool EnableTgWsProxy { get; set; }
        public bool EnableZapret { get; set; }
        public string ZapretPreset { get; set; }
        public string TgProxySecret { get; set; }
        public string Theme { get; set; }
        public bool AutoUpdateOnStart { get; set; }
        public bool MinimizeToTray { get; set; }

        public AppSettings()
        {
            EnableTgWsProxy = true;
            EnableZapret = true;
            ZapretPreset = "general.bat";
            TgProxySecret = GenerateSecret();
            Theme = "oled";
            AutoUpdateOnStart = true;
            MinimizeToTray = true;
        }

        private static string GenerateSecret()
        {
            var bytes = new byte[16];
            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            var sb = new StringBuilder(32);
            for (int i = 0; i < bytes.Length; i++)
                sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }

        private static string SettingsPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.cfg"); }
        }

        public static AppSettings Load()
        {
            var settings = new AppSettings();
            try
            {
                if (!File.Exists(SettingsPath))
                    return settings;

                foreach (var rawLine in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    var line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#"))
                        continue;

                    int idx = line.IndexOf('=');
                    if (idx <= 0)
                        continue;

                    string key = line.Substring(0, idx).Trim();
                    string val = line.Substring(idx + 1).Trim();

                    bool tg;
                    bool zap;
                    bool autoUpd;
                    bool minTray;
                    if (key == "EnableTgWsProxy" && bool.TryParse(val, out tg))
                        settings.EnableTgWsProxy = tg;
                    else if (key == "EnableZapret" && bool.TryParse(val, out zap))
                        settings.EnableZapret = zap;
                    else if (key == "ZapretPreset" && !string.IsNullOrEmpty(val))
                        settings.ZapretPreset = val;
                    else if (key == "TgProxySecret" && val.Length == 32)
                        settings.TgProxySecret = val;
                    else if (key == "Theme" && !string.IsNullOrEmpty(val))
                        settings.Theme = val;
                    else if (key == "AutoUpdateOnStart" && bool.TryParse(val, out autoUpd))
                        settings.AutoUpdateOnStart = autoUpd;
                    else if (key == "MinimizeToTray" && bool.TryParse(val, out minTray))
                        settings.MinimizeToTray = minTray;
                }
            }
            catch
            {
                // Ignore corrupt settings and fall back to defaults.
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("EnableTgWsProxy=" + EnableTgWsProxy);
                sb.AppendLine("EnableZapret=" + EnableZapret);
                sb.AppendLine("ZapretPreset=" + (ZapretPreset ?? "general.bat"));
                sb.AppendLine("TgProxySecret=" + TgProxySecret);
                sb.AppendLine("Theme=" + (Theme ?? "dark"));
                sb.AppendLine("AutoUpdateOnStart=" + AutoUpdateOnStart);
                sb.AppendLine("MinimizeToTray=" + MinimizeToTray);
                File.WriteAllText(SettingsPath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
                // Ignore write errors.
            }
        }
    }
}
