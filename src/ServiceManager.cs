using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Broken
{
    public sealed class StrategyScanResult
    {
        public string PresetName { get; set; }
        public bool Success { get; set; }
        public long LatencyMs { get; set; }
    }

    public sealed class RepoUpdateReport
    {
        public bool AnyUpdated { get; set; }
        public bool AllUpToDate { get; set; }
        public string SummaryText { get; set; }
        public string DetailsText { get; set; }
    }
    public enum ServiceState
    {
        Stopped,
        Downloading,
        Starting,
        Running,
        Error
    }

    public sealed class ServiceManager : IDisposable
    {
        private const string ZapretApiUrl = "https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest";
        private const string TgProxyApiUrl = "https://api.github.com/repos/valnesfjord/tg-ws-proxy-rs/releases/latest";

        private readonly string _baseDir;
        private readonly string _zapretDir;
        private readonly string _tgDir;
        private readonly ProcessJob _job = new ProcessJob();

        private Process _zapretProcess;
        private Process _tgProcess;
        private bool _disposed;

        public ServiceState ZapretState { get; private set; }
        public ServiceState TgProxyState { get; private set; }
        public string ZapretStatusText { get; private set; }
        public string TgProxyStatusText { get; private set; }
        public string ZapretVersion { get; private set; }
        public string TgProxyVersion { get; private set; }
        public bool IsUpdating { get; private set; }

        public event Action StateChanged;

        public ServiceManager()
        {
            ZapretState = ServiceState.Stopped;
            TgProxyState = ServiceState.Stopped;
            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _zapretDir = Path.Combine(_baseDir, "bin", "zapret");
            _tgDir = Path.Combine(_baseDir, "bin", "tg-ws-proxy");

            ZapretVersion = ReadVersion(_zapretDir);
            TgProxyVersion = ReadVersion(_tgDir);

            RefreshStatusTexts();
        }

        private static string ReadVersion(string dir)
        {
            try
            {
                string p = Path.Combine(dir, ".version");
                if (File.Exists(p))
                    return File.ReadAllText(p, Encoding.UTF8).Trim();
            }
            catch { }
            return null;
        }

        private static void WriteVersion(string dir, string version)
        {
            try
            {
                if (!string.IsNullOrEmpty(version))
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, ".version"), version.Trim(), Encoding.UTF8);
                }
            }
            catch { }
        }

        public bool IsZapretInstalled
        {
            get
            {
                return File.Exists(Path.Combine(_zapretDir, "bin", "winws2.exe")) ||
                       File.Exists(Path.Combine(_zapretDir, "bin", "winws.exe"));
            }
        }

        public bool IsTgProxyInstalled
        {
            get { return File.Exists(Path.Combine(_tgDir, "tg-ws-proxy.exe")); }
        }

        public static string GetTelegramProxyUrl(string secret)
        {
            return "tg://proxy?server=127.0.0.1&port=1443&secret=dd" + secret;
        }

        public string ZapretFolder { get { return _zapretDir; } }
        public string TgProxyFolder { get { return _tgDir; } }

        public List<string> GetZapretPresets()
        {
            var result = new List<string>();
            if (Directory.Exists(_zapretDir))
            {
                var files = Directory.GetFiles(_zapretDir, "general*.bat")
                    .Select(Path.GetFileName)
                    .OrderBy(n => n.Equals("general.bat", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                    .ThenBy(n => n, StringComparer.OrdinalIgnoreCase);
                result.AddRange(files);
            }
            if (result.Count == 0)
                result.Add("general.bat");
            return result;
        }

        public void RefreshStatusTexts()
        {
            if (ZapretState == ServiceState.Stopped)
            {
                string ver = string.IsNullOrEmpty(ZapretVersion) ? "" : " · " + ZapretVersion;
                ZapretStatusText = IsZapretInstalled ? "Готов к запуску" + ver : "Не установлен";
            }
            if (TgProxyState == ServiceState.Stopped)
            {
                string ver = string.IsNullOrEmpty(TgProxyVersion) ? "" : " · " + TgProxyVersion;
                TgProxyStatusText = IsTgProxyInstalled ? "Готов · 127.0.0.1:1443" + ver : "Не установлен";
            }
        }

        public async Task<RepoUpdateReport> CheckAndUpdateRepositoriesAsync()
        {
            if (IsUpdating)
                return new RepoUpdateReport { SummaryText = "Обновление уже выполняется..." };

            IsUpdating = true;
            Notify();

            try
            {
                var zTask = UpdateZapretIfNeededAsync();
                var tTask = UpdateTgProxyIfNeededAsync();
                await Task.WhenAll(zTask, tTask).ConfigureAwait(false);

                string zNote = zTask.Result;
                string tNote = tTask.Result;

                bool anyUpdated = !string.IsNullOrEmpty(zNote) || !string.IsNullOrEmpty(tNote);
                if (anyUpdated)
                {
                    var sb = new StringBuilder();
                    if (!string.IsNullOrEmpty(zNote)) sb.AppendLine(zNote);
                    if (!string.IsNullOrEmpty(tNote)) sb.AppendLine(tNote);
                    return new RepoUpdateReport
                    {
                        AnyUpdated = true,
                        SummaryText = "Модули обновлены",
                        DetailsText = sb.ToString().Trim()
                    };
                }

                return new RepoUpdateReport
                {
                    AllUpToDate = true,
                    SummaryText = "Установлены актуальные версии"
                };
            }
            finally
            {
                IsUpdating = false;
                RefreshStatusTexts();
                Notify();
            }
        }

        private async Task<string> UpdateZapretIfNeededAsync()
        {
            if (ZapretState != ServiceState.Stopped)
                return null;

            try
            {
                ZapretState = ServiceState.Downloading;
                ZapretStatusText = "Проверка обновлений...";
                Notify();

                string json = await FetchStringAsync(ZapretApiUrl).ConfigureAwait(false);
                string tag = FindTagName(json);
                string url = FindAssetUrl(json, @"""browser_download_url""\s*:\s*""(https://[^""]+zapret-discord-youtube[^""]*\.zip)""");

                bool needDownload = !IsZapretInstalled || (!string.IsNullOrEmpty(tag) && !string.Equals(ZapretVersion, tag, StringComparison.OrdinalIgnoreCase));
                if (needDownload && !string.IsNullOrEmpty(url))
                {
                    await DownloadZapretFromUrlAsync(url, tag).ConfigureAwait(false);
                    string notes = FindReleaseNotes(json);
                    return "Zapret " + tag + (string.IsNullOrEmpty(notes) ? "" : ":\n" + notes);
                }

                ZapretState = ServiceState.Stopped;
                RefreshStatusTexts();
                Notify();
                return null;
            }
            catch
            {
                ZapretState = ServiceState.Stopped;
                if (IsZapretInstalled)
                    RefreshStatusTexts();
                else
                    ZapretStatusText = "Нет связи с GitHub";
                Notify();
                return null;
            }
        }

        private async Task<string> UpdateTgProxyIfNeededAsync()
        {
            if (TgProxyState != ServiceState.Stopped)
                return null;

            try
            {
                TgProxyState = ServiceState.Downloading;
                TgProxyStatusText = "Проверка обновлений...";
                Notify();

                string json = await FetchStringAsync(TgProxyApiUrl).ConfigureAwait(false);
                string tag = FindTagName(json);
                string url = FindAssetUrl(json, @"""browser_download_url""\s*:\s*""(https://[^""]+tg-ws-proxy-x86_64-pc-windows-gnu\.zip)""");

                bool needDownload = !IsTgProxyInstalled || (!string.IsNullOrEmpty(tag) && !string.Equals(TgProxyVersion, tag, StringComparison.OrdinalIgnoreCase));
                if (needDownload && !string.IsNullOrEmpty(url))
                {
                    await DownloadTgProxyFromUrlAsync(url, tag).ConfigureAwait(false);
                    string notes = FindReleaseNotes(json);
                    return "TG-WS-PROXY " + tag + (string.IsNullOrEmpty(notes) ? "" : ":\n" + notes);
                }

                TgProxyState = ServiceState.Stopped;
                RefreshStatusTexts();
                Notify();
                return null;
            }
            catch
            {
                TgProxyState = ServiceState.Stopped;
                if (IsTgProxyInstalled)
                    RefreshStatusTexts();
                else
                    TgProxyStatusText = "Нет связи с GitHub";
                Notify();
                return null;
            }
        }

        private static string FindReleaseNotes(string json)
        {
            var m = Regex.Match(json, @"""body""\s*:\s*""((?:\\.|[^""\\])*)""");
            if (!m.Success) return "";
            string raw = m.Groups[1].Value
                .Replace("\\r\\n", "\n")
                .Replace("\\n", "\n")
                .Replace("\\\"", "\"")
                .Replace("\\\\", "\\")
                .Trim();
            return raw.Length > 500 ? raw.Substring(0, 500) + "..." : raw;
        }

        private void Notify()
        {
            var handler = StateChanged;
            if (handler != null)
                handler();
        }

        public async Task StartZapretAsync(string presetName)
        {
            if (ZapretState == ServiceState.Running || ZapretState == ServiceState.Starting || ZapretState == ServiceState.Downloading)
                return;

            try
            {
                if (!IsZapretInstalled)
                {
                    ZapretState = ServiceState.Downloading;
                    ZapretStatusText = "Скачивание zapret-discord-youtube...";
                    Notify();
                    await DownloadZapretAsync().ConfigureAwait(false);
                }

                ZapretState = ServiceState.Starting;
                ZapretStatusText = "Запуск winws2...";
                Notify();

                string batName = string.IsNullOrWhiteSpace(presetName) ? "general.bat" : presetName;
                string batPath = Path.Combine(_zapretDir, batName);
                if (!File.Exists(batPath))
                {
                    var fallback = GetZapretPresets().FirstOrDefault();
                    if (fallback != null)
                        batPath = Path.Combine(_zapretDir, fallback);
                }

                if (!File.Exists(batPath))
                    throw new FileNotFoundException("Не найден файл стратегии Zapret", batPath);

                string exePath;
                string args;
                ParseZapretBat(batPath, _zapretDir, out exePath, out args);

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? _zapretDir,
                    UseShellExecute = false,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                var errBuf = new StringBuilder();
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data) && errBuf.Length < 400)
                        errBuf.AppendLine(e.Data);
                };
                proc.Exited += (s, e) =>
                {
                    if (_zapretProcess == proc)
                    {
                        _zapretProcess = null;
                        if (ZapretState == ServiceState.Running)
                        {
                            ZapretState = ServiceState.Stopped;
                            RefreshStatusTexts();
                            Notify();
                        }
                    }
                };

                if (!proc.Start())
                    throw new InvalidOperationException("Не удалось запустить процесс Zapret.");

                _job.AddProcess(proc);
                proc.BeginErrorReadLine();
                await Task.Delay(350).ConfigureAwait(false);
                if (proc.HasExited)
                {
                    string err = errBuf.ToString().Trim();
                    throw new InvalidOperationException(string.IsNullOrEmpty(err) ? "winws2 завершился с кодом " + proc.ExitCode : err);
                }

                _zapretProcess = proc;
                ZapretState = ServiceState.Running;
                ZapretStatusText = "Активен · " + Path.GetFileNameWithoutExtension(batPath);
                Notify();
            }
            catch (Exception ex)
            {
                ZapretState = ServiceState.Error;
                ZapretStatusText = "Ошибка: " + ShortError(ex.Message);
                Notify();
            }
        }

        public string GetGameFilterMode()
        {
            try
            {
                string path = Path.Combine(_zapretDir, "utils", "game_filter.enabled");
                if (!File.Exists(path)) return "disabled";
                string raw = File.ReadAllText(path, Encoding.UTF8);
                if (raw.IndexOf("mode=all", StringComparison.OrdinalIgnoreCase) >= 0) return "all";
                if (raw.IndexOf("mode=tcp", StringComparison.OrdinalIgnoreCase) >= 0) return "tcp";
                if (raw.IndexOf("mode=udp", StringComparison.OrdinalIgnoreCase) >= 0) return "udp";
                return "all";
            }
            catch { return "disabled"; }
        }

        public void SetGameFilterMode(string mode)
        {
            try
            {
                string utilsDir = Path.Combine(_zapretDir, "utils");
                string path = Path.Combine(utilsDir, "game_filter.enabled");
                if (mode == "disabled")
                {
                    if (File.Exists(path)) File.Delete(path);
                }
                else
                {
                    Directory.CreateDirectory(utilsDir);
                    File.WriteAllText(path, "mode=" + mode + "\r\ntcp=1024-65535\r\nudp=1024-65535\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }

        public string GetIpsetMode()
        {
            try
            {
                string ipsetPath = Path.Combine(_zapretDir, "lists", "ipset-all.txt");
                if (!File.Exists(ipsetPath)) return "none";
                string txt = File.ReadAllText(ipsetPath, Encoding.UTF8).Trim();
                if (txt.Length == 0) return "any";
                if (txt == "203.0.113.113/32") return "none";
                return "loaded";
            }
            catch { return "none"; }
        }

        public void SetIpsetMode(string mode)
        {
            try
            {
                string listsDir = Path.Combine(_zapretDir, "lists");
                Directory.CreateDirectory(listsDir);
                string ipsetPath = Path.Combine(listsDir, "ipset-all.txt");
                string backupPath = Path.Combine(listsDir, "ipset-all.txt.backup");

                if (mode == "loaded")
                {
                    if (File.Exists(backupPath))
                        File.Copy(backupPath, ipsetPath, true);
                }
                else if (mode == "any")
                {
                    if (File.Exists(ipsetPath) && new FileInfo(ipsetPath).Length > 100 && !File.Exists(backupPath))
                        File.Copy(ipsetPath, backupPath, true);
                    File.WriteAllText(ipsetPath, "", Encoding.UTF8);
                }
                else
                {
                    if (File.Exists(ipsetPath) && new FileInfo(ipsetPath).Length > 100 && !File.Exists(backupPath))
                        File.Copy(ipsetPath, backupPath, true);
                    File.WriteAllText(ipsetPath, "203.0.113.113/32\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }

        public string GetYoutubeWsMode()
        {
            try
            {
                string path = Path.Combine(_zapretDir, "utils", "youtube_ws.enabled");
                if (!File.Exists(path)) return "ws-disorder";
                var m = Regex.Match(File.ReadAllText(path, Encoding.UTF8), @"mode=([a-z0-9-]+)", RegexOptions.IgnoreCase);
                return m.Success ? m.Groups[1].Value : "ws-disorder";
            }
            catch { return "ws-disorder"; }
        }

        public void SetYoutubeWsMode(string mode)
        {
            try
            {
                string utilsDir = Path.Combine(_zapretDir, "utils");
                Directory.CreateDirectory(utilsDir);
                File.WriteAllText(Path.Combine(utilsDir, "youtube_ws.enabled"), "mode=" + mode + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public async Task<bool> UpdateIpsetListAsync()
        {
            try
            {
                string url = "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/ipset-service.txt";
                string data = await FetchStringAsync(url).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(data)) return false;

                string listsDir = Path.Combine(_zapretDir, "lists");
                Directory.CreateDirectory(listsDir);
                File.WriteAllText(Path.Combine(listsDir, "ipset-all.txt"), data, Encoding.UTF8);
                File.WriteAllText(Path.Combine(listsDir, "ipset-all.txt.backup"), data, Encoding.UTF8);
                return true;
            }
            catch { return false; }
        }

        public async Task<string> UpdateHostsFileAsync()
        {
            try
            {
                string url = "https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/hosts";
                string remote = await FetchStringAsync(url).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(remote)) return "Ошибка загрузки";

                string hostsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");
                string existing = File.Exists(hostsPath) ? File.ReadAllText(hostsPath, Encoding.UTF8) : "";
                int added = 0;
                var sb = new StringBuilder(existing);
                if (sb.Length > 0 && !existing.EndsWith("\n"))
                    sb.AppendLine();

                foreach (var rawLine in remote.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;
                    if (existing.IndexOf(line, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        sb.AppendLine(line);
                        added++;
                    }
                }

                if (added > 0)
                    File.WriteAllText(hostsPath, sb.ToString(), Encoding.UTF8);

                return added > 0 ? ("Добавлено записей: " + added) : "Актуально";
            }
            catch { return "Ошибка записи hosts"; }
        }

        public void OpenServiceBat()
        {
            try
            {
                string bat = Path.Combine(_zapretDir, "service.bat");
                if (File.Exists(bat))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = bat,
                        WorkingDirectory = _zapretDir,
                        UseShellExecute = true
                    });
                }
            }
            catch { }
        }

        public bool IsZapretProcessAlive()
        {
            try
            {
                return _zapretProcess != null && !_zapretProcess.HasExited;
            }
            catch { return false; }
        }

        public async Task<string> CheckZapretHealthAsync()
        {
            if (!IsZapretProcessAlive())
                return "Отключён (winws2 не запущен)";

            var sw = Stopwatch.StartNew();
            bool discordOk = await ProbeUrlAsync("https://discord.com").ConfigureAwait(false);
            sw.Stop();

            if (discordOk)
                return "Подключён · Discord " + sw.ElapsedMilliseconds + " мс";
            return "Процесс активен · Discord не отвечает";
        }

        public bool IsFullIpsetEnabled()
        {
            return GetIpsetMode() == "loaded";
        }

        public void SetFullIpsetEnabled(bool enable)
        {
            SetIpsetMode(enable ? "loaded" : "none");
        }

        public async Task ScanAllZapretPresetsAsync(Action<int, int, string> onProgress, Action<StrategyScanResult> onResult, CancellationToken ct)
        {
            var presets = GetZapretPresets();
            if (presets.Count == 0)
                return;

            for (int i = 0; i < presets.Count; i++)
            {
                if (ct.IsCancellationRequested)
                    break;

                string preset = presets[i];
                if (onProgress != null)
                    onProgress(i + 1, presets.Count, preset);

                StopZapret();
                await StartZapretAsync(preset).ConfigureAwait(false);
                if (ZapretState != ServiceState.Running)
                {
                    if (onResult != null)
                        onResult(new StrategyScanResult { PresetName = preset, Success = false, LatencyMs = -1 });
                    continue;
                }

                ZapretStatusText = "Скан: " + Path.GetFileNameWithoutExtension(preset) + "...";
                Notify();

                await Task.Delay(350, ct).ConfigureAwait(false);
                var sw = Stopwatch.StartNew();
                bool ok = await ProbeUrlAsync("https://discord.com").ConfigureAwait(false);
                sw.Stop();

                if (onResult != null)
                {
                    onResult(new StrategyScanResult
                    {
                        PresetName = preset,
                        Success = ok,
                        LatencyMs = ok ? sw.ElapsedMilliseconds : -1
                    });
                }
            }

            StopZapret();
        }

        public async Task<string> AutoSelectZapretPresetAsync()
        {
            var presets = GetZapretPresets();
            if (presets.Count == 0)
                return null;

            bool wasRunning = ZapretState == ServiceState.Running;
            foreach (var preset in presets)
            {
                StopZapret();
                await StartZapretAsync(preset).ConfigureAwait(false);
                if (ZapretState != ServiceState.Running)
                    continue;

                ZapretStatusText = "Тест: " + Path.GetFileNameWithoutExtension(preset) + "...";
                Notify();

                await Task.Delay(350).ConfigureAwait(false);
                bool ok = await ProbeUrlAsync("https://discord.com").ConfigureAwait(false);
                if (ok)
                {
                    return preset;
                }
            }

            if (!wasRunning)
                StopZapret();
            return null;
        }

        private static async Task<bool> ProbeUrlAsync(string url)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "HEAD";
                req.AllowAutoRedirect = false;
                req.Timeout = 2500;
                req.ReadWriteTimeout = 2500;
                req.UserAgent = "Mozilla/5.0";
                using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                {
                    return (int)resp.StatusCode > 0;
                }
            }
            catch (WebException wex)
            {
                if (wex.Response != null)
                {
                    wex.Response.Close();
                    return true; // TLS + HTTP succeeded
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        public void StopZapret()
        {
            try
            {
                if (_zapretProcess != null)
                {
                    var proc = _zapretProcess;
                    _zapretProcess = null;
                    if (!proc.HasExited)
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                    proc.Dispose();
                }

                // Ensure no stray winws2/winws processes from our folder remain.
                KillProcessesInDirectory(_zapretDir, "winws2");
                KillProcessesInDirectory(_zapretDir, "winws");
            }
            catch
            {
                // Best-effort cleanup.
            }
            finally
            {
                ZapretState = ServiceState.Stopped;
                RefreshStatusTexts();
                Notify();
            }
        }

        public async Task StartTgProxyAsync(string secret)
        {
            if (TgProxyState == ServiceState.Running || TgProxyState == ServiceState.Starting || TgProxyState == ServiceState.Downloading)
                return;

            try
            {
                // Ensure legacy tray-based TgWsProxy_windows.exe is not running
                KillProcessesInDirectory(_tgDir, "TgWsProxy_windows");

                if (!IsTgProxyInstalled)
                {
                    TgProxyState = ServiceState.Downloading;
                    TgProxyStatusText = "Скачивание TG-WS-PROXY...";
                    Notify();
                    await DownloadTgProxyAsync().ConfigureAwait(false);
                }

                TgProxyState = ServiceState.Starting;
                TgProxyStatusText = "Запуск прокси...";
                Notify();

                string exePath = Path.Combine(_tgDir, "tg-ws-proxy.exe");
                if (!File.Exists(exePath))
                    throw new FileNotFoundException("Не найден tg-ws-proxy.exe", exePath);

                string logFile = Path.Combine(_tgDir, "proxy.log");
                string args = "--host 127.0.0.1 --port 1443 --secret " + secret +
                    " --dc-ip 2:149.154.167.220 --dc-ip 4:149.154.167.220" +
                    " --default-domains --fronting-domain sprinthost.ru" +
                    " --log-file \"" + logFile + "\"";

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args,
                    WorkingDirectory = _tgDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
                proc.Exited += (s, e) =>
                {
                    if (_tgProcess == proc)
                    {
                        _tgProcess = null;
                        if (TgProxyState == ServiceState.Running)
                        {
                            TgProxyState = ServiceState.Stopped;
                            RefreshStatusTexts();
                            Notify();
                        }
                    }
                };

                if (!proc.Start())
                    throw new InvalidOperationException("Не удалось запустить TG-WS-PROXY.");

                _job.AddProcess(proc);
                _tgProcess = proc;
                TgProxyState = ServiceState.Running;
                TgProxyStatusText = "Активен · 127.0.0.1:1443";
                Notify();
            }
            catch (Exception ex)
            {
                TgProxyState = ServiceState.Error;
                TgProxyStatusText = "Ошибка: " + ShortError(ex.Message);
                Notify();
            }
        }

        public void StopTgProxy()
        {
            try
            {
                if (_tgProcess != null)
                {
                    var proc = _tgProcess;
                    _tgProcess = null;
                    if (!proc.HasExited)
                    {
                        proc.Kill();
                        proc.WaitForExit(2000);
                    }
                    proc.Dispose();
                }

                KillProcessesInDirectory(_tgDir, "tg-ws-proxy");
                KillProcessesInDirectory(_tgDir, "TgWsProxy_windows");
            }
            catch
            {
                // Best-effort cleanup.
            }
            finally
            {
                TgProxyState = ServiceState.Stopped;
                RefreshStatusTexts();
                Notify();
            }
        }

        public void StopAll()
        {
            StopZapret();
            StopTgProxy();
        }

        private async Task DownloadZapretAsync()
        {
            string json = await FetchStringAsync(ZapretApiUrl).ConfigureAwait(false);
            string tag = FindTagName(json);
            string url = FindAssetUrl(json, @"""browser_download_url""\s*:\s*""(https://[^""]+zapret-discord-youtube[^""]*\.zip)""");
            if (string.IsNullOrEmpty(url))
                throw new InvalidOperationException("Не найден .zip архив zapret-discord-youtube в последнем релизе.");

            await DownloadZapretFromUrlAsync(url, tag).ConfigureAwait(false);
        }

        private async Task DownloadZapretFromUrlAsync(string url, string tag)
        {
            Directory.CreateDirectory(_zapretDir);
            string tempZip = Path.Combine(Path.GetTempPath(), "broken_zapret_" + Guid.NewGuid().ToString("N") + ".zip");

            try
            {
                await DownloadFileWithProgressAsync(url, tempZip, pct =>
                {
                    ZapretStatusText = "Обновление Zapret" + (string.IsNullOrEmpty(tag) ? "" : " " + tag) + "... " + pct + "%";
                    Notify();
                }).ConfigureAwait(false);

                ZapretStatusText = "Распаковка Zapret...";
                Notify();

                string extractTemp = Path.Combine(Path.GetTempPath(), "broken_zapret_ext_" + Guid.NewGuid().ToString("N"));
                ZipFile.ExtractToDirectory(tempZip, extractTemp);

                string sourceRoot = extractTemp;
                var subDirs = Directory.GetDirectories(extractTemp);
                if (subDirs.Length == 1 && Directory.GetFiles(extractTemp).Length == 0)
                    sourceRoot = subDirs[0];

                CopyDirectory(sourceRoot, _zapretDir);
                if (!string.IsNullOrEmpty(tag))
                {
                    ZapretVersion = tag;
                    WriteVersion(_zapretDir, tag);
                }

                try { Directory.Delete(extractTemp, true); } catch { }
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }

        private async Task DownloadTgProxyAsync()
        {
            string json = await FetchStringAsync(TgProxyApiUrl).ConfigureAwait(false);
            string tag = FindTagName(json);
            string url = FindAssetUrl(json, @"""browser_download_url""\s*:\s*""(https://[^""]+tg-ws-proxy-x86_64-pc-windows-gnu\.zip)""");
            if (string.IsNullOrEmpty(url))
                throw new InvalidOperationException("Не найден архив tg-ws-proxy-rs в последнем релизе.");

            await DownloadTgProxyFromUrlAsync(url, tag).ConfigureAwait(false);
        }

        private async Task DownloadTgProxyFromUrlAsync(string url, string tag)
        {
            Directory.CreateDirectory(_tgDir);
            string tempZip = Path.Combine(Path.GetTempPath(), "broken_tgproxy_" + Guid.NewGuid().ToString("N") + ".zip");

            try
            {
                await DownloadFileWithProgressAsync(url, tempZip, pct =>
                {
                    TgProxyStatusText = "Обновление TG-WS-PROXY" + (string.IsNullOrEmpty(tag) ? "" : " " + tag) + "... " + pct + "%";
                    Notify();
                }).ConfigureAwait(false);

                string extractTemp = Path.Combine(Path.GetTempPath(), "broken_tgproxy_ext_" + Guid.NewGuid().ToString("N"));
                ZipFile.ExtractToDirectory(tempZip, extractTemp);

                string[] exes = Directory.GetFiles(extractTemp, "tg-ws-proxy.exe", SearchOption.AllDirectories);
                if (exes.Length == 0)
                    throw new FileNotFoundException("tg-ws-proxy.exe не найден в архиве.");

                string targetExe = Path.Combine(_tgDir, "tg-ws-proxy.exe");
                if (File.Exists(targetExe))
                    File.Delete(targetExe);
                File.Move(exes[0], targetExe);

                if (!string.IsNullOrEmpty(tag))
                {
                    TgProxyVersion = tag;
                    WriteVersion(_tgDir, tag);
                }

                try { Directory.Delete(extractTemp, true); } catch { }
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }

        private static string FindTagName(string json)
        {
            var m = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static async Task<string> FetchStringAsync(string url)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Broken-App/1.0";
            req.Timeout = 20000;
            using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
            using (var stream = resp.GetResponseStream())
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                return await reader.ReadToEndAsync().ConfigureAwait(false);
            }
        }

        private static async Task DownloadFileWithProgressAsync(string url, string destinationPath, Action<int> onProgress)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Broken-App/1.0";
            req.Timeout = 60000;
            using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
            using (var input = resp.GetResponseStream())
            using (var output = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                long total = resp.ContentLength;
                byte[] buffer = new byte[81920];
                long readTotal = 0;
                int lastPct = -1;
                int read;
                while ((read = await input.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                    readTotal += read;
                    if (total > 0)
                    {
                        int pct = (int)((readTotal * 100L) / total);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            onProgress(pct);
                        }
                    }
                }
            }
        }

        private static string FindAssetUrl(string json, string pattern)
        {
            var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        private static void ParseZapretBat(string batPath, string rootDir, out string exePath, out string arguments)
        {
            string raw = File.ReadAllText(batPath, Encoding.UTF8);
            // Join caret-continued lines (`^` at end of line)
            string joined = Regex.Replace(raw, @"\^\s*\r?\n", " ");

            string binDir = Path.Combine(rootDir, "bin") + Path.DirectorySeparatorChar;
            string listsDir = Path.Combine(rootDir, "lists") + Path.DirectorySeparatorChar;
            string luaDir = Path.Combine(rootDir, "lua") + Path.DirectorySeparatorChar;

            // Locate the line that launches winws2.exe or winws.exe
            string targetLine = null;
            foreach (var line in joined.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.IndexOf("winws2.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("winws.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    targetLine = line;
                    break;
                }
            }

            if (targetLine == null)
                throw new InvalidOperationException("Не удалось разобрать параметры запуска в " + Path.GetFileName(batPath));

            bool isWinws2 = targetLine.IndexOf("winws2.exe", StringComparison.OrdinalIgnoreCase) >= 0;
            string exeName = isWinws2 ? "winws2.exe" : "winws.exe";
            exePath = Path.Combine(binDir, exeName);
            if (!File.Exists(exePath))
                exePath = Path.Combine(binDir, isWinws2 ? "winws.exe" : "winws2.exe");

            int exeIdx = targetLine.IndexOf(exeName, StringComparison.OrdinalIgnoreCase);
            string afterExe = targetLine.Substring(exeIdx + exeName.Length).Trim();
            if (afterExe.StartsWith("\""))
                afterExe = afterExe.Substring(1).Trim();

            // Check optional game filter / youtube ws flags (matching service.bat)
            string gameFilterTcp = "12";
            string gameFilterUdp = "12";
            string gameFlagPath = Path.Combine(rootDir, "utils", "game_filter.enabled");
            if (File.Exists(gameFlagPath))
            {
                string gfRaw = File.ReadAllText(gameFlagPath, Encoding.UTF8);
                if (gfRaw.IndexOf("mode=all", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    gameFilterTcp = "1024-65535";
                    gameFilterUdp = "1024-65535";
                }
                else if (gfRaw.IndexOf("mode=tcp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    gameFilterTcp = "1024-65535";
                }
                else if (gfRaw.IndexOf("mode=udp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    gameFilterUdp = "1024-65535";
                }
            }

            // Youtube WS mode from utils\youtube_ws.enabled (matching service.bat)
            string ytWsMode = "ws-disorder";
            string ytWsFlag = Path.Combine(rootDir, "utils", "youtube_ws.enabled");
            if (File.Exists(ytWsFlag))
            {
                var mYt = Regex.Match(File.ReadAllText(ytWsFlag, Encoding.UTF8), @"mode=([a-z0-9-]+)", RegexOptions.IgnoreCase);
                if (mYt.Success) ytWsMode = mYt.Groups[1].Value.ToLowerInvariant();
            }

            string ytWsOptions = "";
            string ytWsProfile = "";
            string ytWsComp = Path.Combine(luaDir, "wssize-compensate.lua");
            string ytWsRetry = Path.Combine(luaDir, "wssize-retry.lua");
            if (ytWsMode != "disabled" && File.Exists(ytWsComp) && File.Exists(ytWsRetry))
            {
                string ytActions = "--lua-desync=multidisorder:pos=1,midsld-1:ip_id=zero";
                string ytExtra = "";
                if (ytWsMode == "ws-disorder2")
                    ytActions = "--lua-desync=multidisorder:pos=1,sld+2,midsld+2,endhost-3:ip_id=zero";
                else if (ytWsMode == "ws-fake")
                {
                    ytActions = "--lua-desync=fake:blob=gz:tcp_seq=-10000:tcp_ack=-66000:ip_id=zero:repeats=5 --lua-desync=multidisorder:pos=1,midsld:ip_id=zero";
                    ytExtra = " --blob=gz:0x00000000";
                }

                ytWsOptions = "--wf-tcp-empty=1 --ipcache-hostname=1 --lua-init=@\"" + ytWsComp + "\" --lua-init=@\"" + ytWsRetry + "\"" + ytExtra;
                ytWsProfile = "--name=GooglevideoWS --filter-tcp=443 --hostlist-domains=googlevideo.com --payload=all --in-range=-s1 --lua-desync=wssize_first_retry --lua-desync=wssize_compensate --in-range=x --lua-desync=wssize:wsize=1:scale=1 --payload=tls_client_hello " + ytActions + " --new";
            }

            afterExe = afterExe
                .Replace("%BIN%", binDir)
                .Replace("%LISTS%", listsDir)
                .Replace("%LUA%", luaDir)
                .Replace("%~dp0", rootDir + Path.DirectorySeparatorChar)
                .Replace("%GameFilterTCP%", gameFilterTcp)
                .Replace("%GameFilterUDP%", gameFilterUdp)
                .Replace("%GameFilter%", gameFilterTcp != "12" ? gameFilterTcp : gameFilterUdp)
                .Replace("%YoutubeWSOptions%", ytWsOptions)
                .Replace("%YoutubeWSProfile%", ytWsProfile);

            // Ensure user list files exist if referenced, so winws2 doesn't fail on missing empty user files
            EnsureUserListFiles(listsDir);

            // Clean up any doubled spaces
            arguments = Regex.Replace(afterExe, @"\s{2,}", " ").Trim();
        }

        private static void EnsureUserListFiles(string listsDir)
        {
            if (!Directory.Exists(listsDir))
                return;
            string[] userFiles =
            {
                "ipset-exclude-user.txt",
                "list-exclude-user.txt",
                "list-general-user.txt"
            };
            foreach (var f in userFiles)
            {
                string p = Path.Combine(listsDir, f);
                if (!File.Exists(p))
                {
                    try { File.WriteAllText(p, "", Encoding.UTF8); } catch { }
                }
            }
        }

        private static void CopyDirectory(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string destFile = Path.Combine(destDir, Path.GetFileName(file));
                File.Copy(file, destFile, true);
            }
            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                string destSub = Path.Combine(destDir, Path.GetFileName(dir));
                CopyDirectory(dir, destSub);
            }
        }

        private static void KillProcessesInDirectory(string dir, string processName)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(processName))
                {
                    try
                    {
                        string path = p.MainModule != null ? p.MainModule.FileName : null;
                        if (path != null && path.StartsWith(dir, StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
        }

        private static string ShortError(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg))
                return "неизвестная ошибка";
            return msg.Length > 60 ? msg.Substring(0, 60) + "..." : msg;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            StopAll();
            _job.Dispose();
        }
    }
}
