using System;
using System.Diagnostics;
using System.Net;
using System.Threading;
using System.Threading.Tasks;

namespace Broken
{
    public sealed class SpeedTestProgress
    {
        public string Phase { get; set; }
        public long PingMs { get; set; }
        public double DownloadMbps { get; set; }
        public double UploadMbps { get; set; }
        public double SampleMbps { get; set; }
        public bool IsDownloadSample { get; set; }
        public bool IsUploadSample { get; set; }
    }

    public static class SpeedTester
    {
        private const int MinPhaseDurationMs = 10000; // 10 seconds minimum per phase
        private const int SampleIntervalMs = 250;
        private const string BrowserUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36";

        private static HttpWebRequest CreateCfRequest(string url, string method)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.UserAgent = BrowserUa;
            req.Referer = "https://speed.cloudflare.com/";
            req.Headers.Add("Origin", "https://speed.cloudflare.com");
            req.Timeout = 12000;
            req.ReadWriteTimeout = 12000;
            return req;
        }

        public static async Task RunAsync(Action<SpeedTestProgress> onProgress, CancellationToken ct)
        {
            var prog = new SpeedTestProgress { Phase = "Измерение пинга...", PingMs = -1 };
            if (onProgress != null) onProgress(prog);

            // 1. Ping (5 probes, average)
            long pingSum = 0;
            int pingOk = 0;
            for (int i = 0; i < 5; i++)
            {
                ct.ThrowIfCancellationRequested();
                var sw = Stopwatch.StartNew();
                try
                {
                    var req = CreateCfRequest("https://speed.cloudflare.com/__down?bytes=0", "GET");
                    req.Timeout = 4000;
                    using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                    {
                        sw.Stop();
                        pingSum += sw.ElapsedMilliseconds;
                        pingOk++;
                    }
                }
                catch { }
            }
            prog.PingMs = pingOk > 0 ? (pingSum / pingOk) : -1;

            // 2. Download test (runs for at least 10 seconds)
            prog.Phase = "Тест загрузки (10 с)...";
            prog.IsDownloadSample = false;
            prog.IsUploadSample = false;
            if (onProgress != null) onProgress(prog);

            prog.DownloadMbps = await MeasureDownloadAsync((avgMbps, sampleMbps, secLeft) =>
            {
                prog.Phase = "Тест загрузки (" + secLeft + " с)...";
                prog.DownloadMbps = avgMbps;
                prog.SampleMbps = sampleMbps;
                prog.IsDownloadSample = true;
                prog.IsUploadSample = false;
                if (onProgress != null) onProgress(prog);
            }, ct).ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();

            // 3. Upload test (runs for at least 10 seconds)
            prog.Phase = "Тест отдачи (10 с)...";
            prog.IsDownloadSample = false;
            prog.IsUploadSample = false;
            if (onProgress != null) onProgress(prog);

            prog.UploadMbps = await MeasureUploadAsync((avgMbps, sampleMbps, secLeft) =>
            {
                prog.Phase = "Тест отдачи (" + secLeft + " с)...";
                prog.UploadMbps = avgMbps;
                prog.SampleMbps = sampleMbps;
                prog.IsDownloadSample = false;
                prog.IsUploadSample = true;
                if (onProgress != null) onProgress(prog);
            }, ct).ConfigureAwait(false);

            prog.Phase = "Тест завершён (среднее за 10 с)";
            prog.IsDownloadSample = false;
            prog.IsUploadSample = false;
            if (onProgress != null) onProgress(prog);
        }

        private static async Task<double> MeasureDownloadAsync(Action<double, double, int> onSample, CancellationToken ct)
        {
            byte[] buf = new byte[65536];
            long totalBytes = 0;
            long windowBytes = 0;
            var sw = Stopwatch.StartNew();
            long lastReportMs = 0;

            string[] urls =
            {
                "https://speed.cloudflare.com/__down?bytes=100000000",
                "https://speedtest.selectel.ru/100MB"
            };
            int urlIdx = 0;

            while (sw.ElapsedMilliseconds < MinPhaseDurationMs)
            {
                ct.ThrowIfCancellationRequested();
                string url = urls[urlIdx % urls.Length];
                var req = url.Contains("cloudflare.com")
                    ? CreateCfRequest(url, "GET")
                    : (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.UserAgent = BrowserUa;
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                try
                {
                    using (ct.Register(() => { try { req.Abort(); } catch { } }))
                    using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false))
                    using (var stream = resp.GetResponseStream())
                    {
                        while (sw.ElapsedMilliseconds < MinPhaseDurationMs)
                        {
                            ct.ThrowIfCancellationRequested();
                            int read = await stream.ReadAsync(buf, 0, buf.Length, ct).ConfigureAwait(false);
                            if (read <= 0) break;

                            totalBytes += read;
                            windowBytes += read;

                            long ms = sw.ElapsedMilliseconds;
                            long deltaMs = ms - lastReportMs;
                            if (deltaMs >= SampleIntervalMs && ms > 0)
                            {
                                lastReportMs = ms;
                                double avgMbps = (totalBytes * 8.0) / (ms / 1000.0) / 1000000.0;
                                double sampleMbps = (windowBytes * 8.0) / (deltaMs / 1000.0) / 1000000.0;
                                windowBytes = 0;
                                int secLeft = Math.Max(0, (int)Math.Ceiling((MinPhaseDurationMs - ms) / 1000.0));
                                onSample(avgMbps, sampleMbps, secLeft);
                            }
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (WebException)
                {
                    if (ct.IsCancellationRequested)
                        throw new OperationCanceledException(ct);
                    urlIdx++;
                    if (urlIdx >= urls.Length && totalBytes == 0)
                        throw;
                }
            }

            sw.Stop();
            double elapsedSec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
            return (totalBytes * 8.0) / elapsedSec / 1000000.0;
        }

        private static async Task<double> MeasureUploadAsync(Action<double, double, int> onSample, CancellationToken ct)
        {
            const int chunkSize = 65536;
            byte[] chunk = new byte[chunkSize];
            new Random(42).NextBytes(chunk);

            long totalSent = 0;
            long windowSent = 0;
            var sw = Stopwatch.StartNew();
            long lastReportMs = 0;

            var req = CreateCfRequest("https://speed.cloudflare.com/__up", "POST");
            req.SendChunked = true;
            req.ContentType = "application/octet-stream";
            req.Timeout = 15000;
            req.ReadWriteTimeout = 15000;
            req.AllowWriteStreamBuffering = false;

            using (ct.Register(() => { try { req.Abort(); } catch { } }))
            {
                try
                {
                    using (var reqStream = await req.GetRequestStreamAsync().ConfigureAwait(false))
                    {
                        while (sw.ElapsedMilliseconds < MinPhaseDurationMs)
                        {
                            ct.ThrowIfCancellationRequested();
                            await reqStream.WriteAsync(chunk, 0, chunkSize, ct).ConfigureAwait(false);
                            totalSent += chunkSize;
                            windowSent += chunkSize;

                            long ms = sw.ElapsedMilliseconds;
                            long deltaMs = ms - lastReportMs;
                            if (deltaMs >= SampleIntervalMs && ms > 0)
                            {
                                lastReportMs = ms;
                                double avgMbps = (totalSent * 8.0) / (ms / 1000.0) / 1000000.0;
                                double sampleMbps = (windowSent * 8.0) / (deltaMs / 1000.0) / 1000000.0;
                                windowSent = 0;
                                int secLeft = Math.Max(0, (int)Math.Ceiling((MinPhaseDurationMs - ms) / 1000.0));
                                onSample(avgMbps, sampleMbps, secLeft);
                            }
                        }
                    }

                    using (var resp = (HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false)) { }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (WebException)
                {
                    if (ct.IsCancellationRequested)
                        throw new OperationCanceledException(ct);
                    if (totalSent == 0)
                        throw;
                }
            }

            sw.Stop();
            double elapsedSec = Math.Max(0.1, sw.Elapsed.TotalSeconds);
            return (totalSent * 8.0) / elapsedSec / 1000000.0;
        }
    }
}
