using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace adbG
{
    public class ScrcpyManager : IDisposable
    {
        private readonly string _adbPath;
        private readonly string _serial;
        private Process? _serverProcess;
        private TcpClient? _videoClient;
        private TcpClient? _controlClient;
        private TcpListener? _videoProxy;
        private int _proxyPort;

        private readonly TaskCompletionSource<bool> _proxyReady =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public const int VideoPort = 27183;

        public event Action<string>? LogMessage;

        public ScrcpyManager(string adbPath, string serial)
        {
            _adbPath = adbPath;
            _serial = serial;
        }

        private void Log(string msg) => LogMessage?.Invoke(msg);

        public async Task StartAsync(CancellationToken ct)
        {
            Log($"استفاده از adb: {_adbPath}");
            Log($"اتصال به دستگاه: {_serial}");

            // 1) push scrcpy-server
            string serverPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "scrcpy-server-v3.3.4");

            if (!File.Exists(serverPath))
                throw new FileNotFoundException("scrcpy-server پیدا نشد", serverPath);

            Log("در حال push scrcpy-server به دستگاه...");
            await RunAdb(
                $"-s {_serial} push \"{serverPath}\" /data/local/tmp/scrcpy-server", ct);
            Log("✅ scrcpy-server push شد");

            // 2) forward
            Log("تنظیم adb forward...");
            await RunAdb(
                $"-s {_serial} forward tcp:{VideoPort} localabstract:scrcpy", ct);
            Log($"✅ adb forward روی port {VideoPort}");

            // 3) اجرای scrcpy-server
            // ✅ send_device_meta=false - دیگر header ارسال نمی‌شود
            Log("در حال اجرای scrcpy-server...");
            _serverProcess = StartAdbShell(
                $"-s {_serial} shell CLASSPATH=/data/local/tmp/scrcpy-server " +
                "app_process / com.genymobile.scrcpy.Server 3.3.4 " +
                "tunnel_forward=true video_codec=h264 audio=false control=true " +
                "send_device_meta=false max_size=1080");

            // 4) readiness check
            var readyCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            readyCts.CancelAfter(TimeSpan.FromSeconds(15));

            var serverReady = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            _ = Task.Run(async () =>
            {
                try
                {
                    while (!_serverProcess!.HasExited && !readyCts.IsCancellationRequested)
                    {
                        string? line = await _serverProcess.StandardError.ReadLineAsync();
                        if (line == null) break;
                        Log($"[server-err] {line}");
                        if (!serverReady.Task.IsCompleted &&
                            (line.Contains("Device:") || line.Contains("Listening") ||
                             line.Contains("INFO:") || line.Contains("video codec")))
                            serverReady.TrySetResult(true);
                    }
                }
                catch (Exception ex)
                {
                    Log($"[server-err] reader خطا: {ex.Message}");
                }
            }, ct);

            _ = Task.Run(async () =>
            {
                try
                {
                    while (!_serverProcess!.HasExited && !readyCts.IsCancellationRequested)
                    {
                        string? line = await _serverProcess.StandardOutput.ReadLineAsync();
                        if (line == null) break;
                        Log($"[server-out] {line}");
                        if (!serverReady.Task.IsCompleted &&
                            (line.Contains("Device:") || line.Contains("Listening") ||
                             line.Contains("INFO:") || line.Contains("video codec")))
                            serverReady.TrySetResult(true);
                    }
                }
                catch (Exception ex)
                {
                    Log($"[server-out] reader خطا: {ex.Message}");
                }
            }, ct);

            Log("منتظر آماده شدن scrcpy-server...");
            using (readyCts)
            {
                await serverReady.Task.WaitAsync(readyCts.Token);
            }
            Log("✅ scrcpy-server آماده شد");

            // 6) سه اتصال متوالی روی یک پورت — پروتکل واقعی v3.3.4

            // اتصال 1: video
            Log("اتصال به video channel...");
            _videoClient = await ConnectWithRetryAsync(VideoPort, ct);
            Log("✅ video socket وصل شد");

            // اتصال 2: control (همون پورت!)
            Log("اتصال به control channel...");
            _controlClient = await ConnectWithRetryAsync(VideoPort, ct);
            Log("✅ control socket وصل شد");

            // اتصال 3: audio dummy
            Log("اتصال audio dummy...");
            var audioDummyClient = await ConnectWithRetryAsync(VideoPort, ct);
            Log("✅ audio dummy socket وصل شد");

            // فقط video dummy byte رو بخون
            var dummy = new byte[1];
            await _videoClient.GetStream().ReadAsync(dummy, 0, 1, ct);
            Log($"✅ video dummy byte: {dummy[0]:X2}");

            async Task TryReadDummy(TcpClient client, string name)
            {
                try
                {
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    timeoutCts.CancelAfter(1500);
                    var buf = new byte[1];
                    await client.GetStream().ReadAsync(buf, 0, 1, timeoutCts.Token);
                    Log($"✅ {name} dummy byte: {buf[0]:X2}");
                }
                catch (OperationCanceledException)
                {
                    Log($"⚠️ {name} dummy byte نیومد (timeout — عادیه)");
                }
                catch (Exception ex)
                {
                    Log($"⚠️ {name} dummy read خطا: {ex.Message}");
                }
            }

            await TryReadDummy(_controlClient, "control");
            await TryReadDummy(audioDummyClient, "audio");
            audioDummyClient.Dispose();
            Log("✅ audio dummy بسته شد — همه channel ها آماده");

            // 7) video proxy
            _proxyPort = FindFreePort();
            Log($"راه‌اندازی video proxy روی port {_proxyPort}...");
            _ = Task.Run(() => RunVideoProxy(ct), ct);
            await _proxyReady.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            Log($"✅ video proxy آماده روی port {_proxyPort}");
        }

        public int GetProxyPort() => _proxyPort;

        public NetworkStream? GetControlStream() => _controlClient?.GetStream();

        private async Task RunVideoProxy(CancellationToken ct)
        {
            try
            {
                _videoProxy = new TcpListener(IPAddress.Loopback, _proxyPort);
                _videoProxy.Start();
                Log($"[proxy] listening روی {_proxyPort}");
                _proxyReady.TrySetResult(true);

                var src = _videoClient!.GetStream();

                // ✅ با send_device_meta=false دیگر header نداریم
                // مستقیماً H.264 stream به FFmpeg ارسال می‌شود
                // FFmpeg خودش رزولوشن را از SPS/PPS تشخیص می‌دهد

                Log("[proxy] منتظر اتصال FFmpeg...");
                using var ffmpegClient = await _videoProxy.AcceptTcpClientAsync(ct);
                Log("[proxy] FFmpeg وصل شد - شروع pipe کردن H264 stream...");

                var dst = ffmpegClient.GetStream();
                await src.CopyToAsync(dst, ct);
            }
            catch (OperationCanceledException)
            {
                Log("[proxy] لغو شد");
            }
            catch (Exception ex)
            {
                Log($"[proxy] خطا: {ex.Message}");
            }
            finally
            {
                try { _videoProxy?.Stop(); } catch { }
                Log("[proxy] متوقف شد");
            }
        }

        private async Task<TcpClient> ConnectWithRetryAsync(int port, CancellationToken ct)
        {
            for (int i = 0; i < 15; i++)
            {
                try
                {
                    var client = new TcpClient();
                    await client.ConnectAsync("127.0.0.1", port, ct);
                    return client;
                }
                catch
                {
                    if (i == 14) throw;
                    Log($"retry {i + 1}/15 port {port}...");
                    await Task.Delay(500, ct);
                }
            }
            throw new Exception($"نمیشه به port {port} وصل شد");
        }

        private async Task RunAdb(string args, CancellationToken ct)
        {
            await Task.Run(() =>
            {
                var psi = new ProcessStartInfo(_adbPath, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using var proc = Process.Start(psi)!;
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit();
                if (!string.IsNullOrWhiteSpace(stdout))
                    Log($"adb: {stdout.Trim()}");
                if (!string.IsNullOrWhiteSpace(stderr))
                    Log($"adb err: {stderr.Trim()}");
            }, ct);
        }

        private Process StartAdbShell(string args)
        {
            var psi = new ProcessStartInfo(_adbPath, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            return Process.Start(psi)!;
        }

        private static int FindFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        public void Dispose()
        {
            try
            {
                RunAdb($"-s {_serial} forward --remove tcp:{VideoPort}",
                    CancellationToken.None).Wait(2000);
            }
            catch { }

            _videoClient?.Dispose();
            _controlClient?.Dispose();

            try { _videoProxy?.Stop(); } catch { }

            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill();
                    _serverProcess.Dispose();
                }
            }
            catch { }
        }
    }
}
