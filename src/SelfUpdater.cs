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
        public const string CurrentVersion = "1.1.1";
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

            if (onBeforeExit != null)
                onBeforeExit();

            int pid = Process.GetCurrentProcess().Id;
            string script = string.Format(
                "/c :loop & tasklist /FI \"PID eq {0}\" 2>nul | find \"{0}\" >nul & if not errorlevel 1 (timeout /t 1 /nobreak >nul & goto loop) & move /y \"{1}\" \"{2}\" >nul & start \"\" \"{2}\"",
                pid, newExe, currentExe);

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = script,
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
