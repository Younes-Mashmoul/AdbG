using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace adbG
{
    public class FfmpegDecoder : IDisposable
    {
        private Process? _ffmpeg;
        private CancellationTokenSource _cts = new();
        private int _width, _height;

        public event Action<Bitmap>? FrameReady;
        public event Action<string>? LogMessage;

        public async Task StartWithTcpAsync(string? ffmpegPath = null, int port = 27183)
        {
            ffmpegPath ??= ResolveFfmpeg();

            var psi = new ProcessStartInfo(ffmpegPath,
                $"-f h264 -i tcp://127.0.0.1:{port}?listen=0 " +
                "-vf \"scale=1080:608:flags=neighbor\" " +  // ← اضافه کردن scale filter
                "-f rawvideo -pix_fmt bgr24 pipe:1")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            _ffmpeg = Process.Start(psi)!;

            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            _ = Task.Run(() => ReadStderrLoop(_ffmpeg, ct), ct);
            _ = Task.Run(() => ReadFramesLoop(_ffmpeg.StandardOutput.BaseStream, ct), ct);
        }


        private string ResolveFfmpeg()
        {
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
            return File.Exists(local) ? local : "ffmpeg";
        }

        private void ReadStderrLoop(Process proc, CancellationToken ct)
        {
            while (!proc.StandardError.EndOfStream && !ct.IsCancellationRequested)
            {
                var line = proc.StandardError.ReadLine();
                if (line == null) continue;
                LogMessage?.Invoke($"[FFmpeg] {line}");
                ParseResolution(line);
            }
        }

        private void ParseResolution(string line)
        {
            if (_width != 0) return;

            if (line.Contains("Video:"))
            {
                var m = Regex.Match(line, @"(\d{2,5})x(\d{2,5})");
                if (m.Success)
                {
                    _width = int.Parse(m.Groups[1].Value);
                    _height = int.Parse(m.Groups[2].Value);
                    LogMessage?.Invoke($"✅ رزولوشن تشخیص داده شد: {_width}x{_height}");
                }
            }
        }

        private void ReadFramesLoop(Stream stdout, CancellationToken ct)
        {
            int waited = 0;
            while (_width == 0 && waited < 5000 && !ct.IsCancellationRequested)
            {
                Thread.Sleep(100);
                waited += 100;
            }

            if (_width == 0 || _height == 0)
            {
                LogMessage?.Invoke("❌ رزولوشن FFmpeg مشخص نشد - decode متوقف شد");
                return;
            }

            // stride FFmpeg (بدون padding)
            int srcStride = _width * 3;
            int frameSize = srcStride * _height;
            var buffer = new byte[frameSize];

            LogMessage?.Invoke($"🎬 شروع decode فریم‌ها ({_width}x{_height}, frameSize={frameSize})");

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    int read = 0;
                    while (read < frameSize && !ct.IsCancellationRequested)
                    {
                        int n = stdout.Read(buffer, read, frameSize - read);
                        if (n == 0) return;
                        read += n;
                    }

                    if (ct.IsCancellationRequested) break;

                    using (var bmp = new Bitmap(_width, _height, PixelFormat.Format24bppRgb))
                    {
                        var data = bmp.LockBits(
                            new Rectangle(0, 0, _width, _height),
                            ImageLockMode.WriteOnly,
                            PixelFormat.Format24bppRgb);

                        // کپی سطر به سطر با stride صحیح
                        for (int y = 0; y < _height; y++)
                        {
                            IntPtr destRow = data.Scan0 + y * data.Stride;
                            Marshal.Copy(buffer, y * srcStride, destRow, srcStride);
                        }

                        bmp.UnlockBits(data);
                        FrameReady?.Invoke((Bitmap)bmp.Clone());
                    }
                }
            }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    LogMessage?.Invoke($"❌ خطا در decode: {ex.Message}");
            }
        }


        public void Dispose()
        {
            _cts.Cancel();
            try { _ffmpeg?.Kill(); } catch { }
            _ffmpeg?.Dispose();
        }
    }
}
