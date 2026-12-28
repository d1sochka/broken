using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Broken
{
    public sealed class SelfUpdateResult
    {
        public bool HasUpdate { get; set; }
        public string LatestVersion { get; set; }
        public string ReleaseNotes { get; set; }
        public string DownloadUrl { get; set; }
        public string Message { get; set; }
    }

    public static class SelfUpdater
    {
        public const string CurrentVersion = "1.1.2";
        private const string RepoApiUrl = "https://api.github.com/repos/d1sochka/broken/releases/latest";

        public static async Task<SelfUpdateResult> CheckForUpdateAsync()
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(RepoApiUrl);
                req.UserAgent = "Broken-App/" + CurrentVersion;
                req.Timeout = 12000;

                string json;
                using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                using (var stream = resp.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    json = await reader.ReadToEndAsync().ConfigureAwait(false);
                }

                var tagM = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
                if (!tagM.Success)
                    return new SelfUpdateResult { Message = "Не удалось определить версию на GitHub" };

                string tag = tagM.Groups[1].Value.Trim();
                string cleanRemote = tag.TrimStart('v', 'V');

                var exeM = Regex.Match(json, @"""browser_download_url""\s*:\s*""(https://[^""]+/Broken\.exe)""", RegexOptions.IgnoreCase);
                string url = exeM.Success ? exeM.Groups[1].Value : null;

                var bodyM = Regex.Match(json, @"""body""\s*:\s*""((?:\\.|[^""\\])*)""");
                string notes = bodyM.Success ? UnescapeJsonString(bodyM.Groups[1].Value) : "";

                Version vLocal, vRemote;
                if (Version.TryParse(CurrentVersion, out vLocal) && Version.TryParse(cleanRemote, out vRemote))
                {
                    if (vRemote > vLocal && !string.IsNullOrEmpty(url))
                    {
                        return new SelfUpdateResult
                        {
                            HasUpdate = true,
                            LatestVersion = tag,
                            ReleaseNotes = notes,
                            DownloadUrl = url,
                            Message = "Доступна версия " + tag
                        };
                    }
                }

                return new SelfUpdateResult
                {
                    HasUpdate = false,
                    LatestVersion = tag,
                    Message = "Установлена актуальная версия (v" + CurrentVersion + ")"
                };
            }
            catch
            {
                return new SelfUpdateResult { Message = "Не удалось проверить обновления GitHub" };
            }
        }

        public static async Task<bool> DownloadAndApplyUpdateAsync(string downloadUrl, Action onBeforeExit)
        {
            if (string.IsNullOrEmpty(downloadUrl))
                return false;

            string currentExe = Assembly.GetExecutingAssembly().Location;
            string newExe = currentExe + ".new";

            var req = (HttpWebRequest)WebRequest.Create(downloadUrl);
            req.UserAgent = "Broken-App/" + CurrentVersion;
            req.Timeout = 60000;

            using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
            using (var input = resp.GetResponseStream())
            using (var output = new FileStream(newExe, FileMode.Create, FileAccess.Write))
            {
                await input.CopyToAsync(output).ConfigureAwait(false);
            }

            var fi = new FileInfo(newExe);
            if (!fi.Exists || fi.Length < 50000)
                throw new InvalidOperationException("Скачанный файл обновления повреждён.");

            if (onBeforeExit != null)
                onBeforeExit();

            int pid = Process.GetCurrentProcess().Id;
            string batPath = Path.Combine(Path.GetTempPath(), "broken_upd_" + Guid.NewGuid().ToString("N") + ".cmd");
            string batContent =
                "@echo off\r\n" +
                "chcp 65001 >nul\r\n" +
                ":wait\r\n" +
                "tasklist /FI \"PID eq " + pid + "\" 2>nul | find \"" + pid + "\" >nul\r\n" +
                "if not errorlevel 1 (\r\n" +
                "    ping 127.0.0.1 -n 2 >nul\r\n" +
                "    goto wait\r\n" +
                ")\r\n" +
                "ping 127.0.0.1 -n 2 >nul\r\n" +
                "move /y \"" + newExe + "\" \"" + currentExe + "\" >nul\r\n" +
                "start \"\" \"" + currentExe + "\"\r\n" +
                "del \"%~f0\" >nul 2>&1\r\n";

            File.WriteAllText(batPath, batContent, new UTF8Encoding(false));

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"" + batPath + "\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            return true;
        }

        private static string UnescapeJsonString(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\r\\n", "\n").Replace("\\n", "\n").Replace("\\\"", "\"").Replace("\\\\", "\\").Trim();
        }
    }
}
