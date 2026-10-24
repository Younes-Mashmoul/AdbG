using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace adbG
{
    public class MirrorForm : Form
    {
        private readonly string _adbPath;
        private readonly string _serial;

        private PictureBox? _screen;
        private RichTextBox? _logBox;
        private Label? _lblStatus;
        private Button? _btnBack, _btnHome, _btnRecents, _btnStop, _btnToggleLog, _btnCopyLog;
        private Panel? _toolbar;
        private SplitContainer? _split;

        private ScrcpyManager? _scrcpy;
        private FfmpegDecoder? _decoder;
        private ControlChannel? _control;
        private CancellationTokenSource _cts = new();

        private Bitmap? _currentFrame;
        private bool _mouseDown = false;
        private bool _logVisible = true;

        public MirrorForm(string adbPath, string serial)
        {
            _adbPath = adbPath;
            _serial = serial;
            BuildUI();
        }

        private void BuildUI()
        {
            this.Text = $"Mirror - {_serial}";
            this.Size = new Size(520, 950);
            this.MinimumSize = new Size(320, 500);
            this.BackColor = Color.FromArgb(20, 20, 20);
            this.StartPosition = FormStartPosition.CenterScreen;

            _toolbar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 50,
                BackColor = Color.FromArgb(35, 35, 35)
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(4)
            };
            for (int i = 0; i < 7; i++)
                tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7));

            _btnBack = MakeBtn("◀ Back", Color.FromArgb(60, 60, 80));
            _btnHome = MakeBtn("⬤ Home", Color.FromArgb(60, 80, 60));
            _btnRecents = MakeBtn("▣ Recents", Color.FromArgb(60, 70, 80));
            _btnToggleLog = MakeBtn("📋 Log", Color.FromArgb(70, 70, 40));
            _btnCopyLog = MakeBtn("📄 Copy", Color.FromArgb(70, 70, 90));
            _btnStop = MakeBtn("⏹ Stop", Color.FromArgb(120, 40, 40));

            _lblStatus = new Label
            {
                Text = "...",
                ForeColor = Color.Orange,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 7.5f)
            };

            _btnBack.Click += (s, e) => _control?.SendBack();
            _btnHome.Click += (s, e) => _control?.SendHome();
            _btnRecents.Click += (s, e) => _control?.SendRecents();
            _btnStop.Click += (s, e) => Close();
            _btnToggleLog.Click += (s, e) => ToggleLog();
            _btnCopyLog.Click += (s, e) =>
            {
                if (_logBox != null && _logBox.TextLength > 0)
                {
                    Clipboard.SetText(_logBox.Text);
                    Log("📋 لاگ کپی شد", Color.LightGreen);
                }
            };

            tbl.Controls.Add(_btnBack, 0, 0);
            tbl.Controls.Add(_btnHome, 1, 0);
            tbl.Controls.Add(_btnRecents, 2, 0);
            tbl.Controls.Add(_lblStatus, 3, 0);
            tbl.Controls.Add(_btnToggleLog, 4, 0);
            tbl.Controls.Add(_btnCopyLog, 5, 0);
            tbl.Controls.Add(_btnStop, 6, 0);
            _toolbar.Controls.Add(tbl);

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 650,
                BackColor = Color.FromArgb(20, 20, 20),
                Panel1MinSize = 200,
                Panel2MinSize = 80
            };

            _screen = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Cross
            };

            _logBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 15, 15),
                ForeColor = Color.LightGray,
                Font = new Font("Consolas", 8.5f),
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BorderStyle = BorderStyle.None,
                WordWrap = false
            };

            _screen.MouseDown += (s, e) => { _mouseDown = true; SendTouch(TouchAction.Down, e.X, e.Y); };
            _screen.MouseMove += (s, e) => { if (_mouseDown) SendTouch(TouchAction.Move, e.X, e.Y); };
            _screen.MouseUp += (s, e) => { _mouseDown = false; SendTouch(TouchAction.Up, e.X, e.Y); };

            _split.Panel1.Controls.Add(_screen);
            _split.Panel2.Controls.Add(_logBox);

            this.Controls.Add(_split);
            this.Controls.Add(_toolbar);

            this.FormClosing += OnFormClosing;
        }

        private void ToggleLog()
        {
            if (_split == null) return;
            _logVisible = !_logVisible;
            _split.Panel2Collapsed = !_logVisible;
        }

        private void SendTouch(TouchAction action, int x, int y)
        {
            if (_control == null) return;
            var (rx, ry) = GetRealCoords(x, y);
            _control.SendTouch(action, rx, ry, _control.DeviceWidth, _control.DeviceHeight);
        }

        private (float x, float y) GetRealCoords(int px, int py)
        {
            if (_control == null || _control.DeviceWidth == 0 || _screen == null)
                return (px, py);

            float scaleX = (float)_screen.Width / _control.DeviceWidth;
            float scaleY = (float)_screen.Height / _control.DeviceHeight;
            float scale = Math.Min(scaleX, scaleY);

            float imgW = _control.DeviceWidth * scale;
            float imgH = _control.DeviceHeight * scale;
            float offX = (_screen.Width - imgW) / 2f;
            float offY = (_screen.Height - imgH) / 2f;

            float rx = (px - offX) / scale;
            float ry = (py - offY) / scale;
            return (Math.Clamp(rx, 0, _control.DeviceWidth),
                    Math.Clamp(ry, 0, _control.DeviceHeight));
        }

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            await StartMirrorAsync();
        }

        private async Task StartMirrorAsync()
        {
            try
            {
                Log("🚀 شروع راه‌اندازی Mirror...", Color.Yellow);
                Log($"   ADB: {_adbPath}", Color.Gray);
                Log($"   Device: {_serial}", Color.Gray);
                SetStatus("راه‌اندازی...", Color.Orange);

                _scrcpy = new ScrcpyManager(_adbPath, _serial);
                _scrcpy.LogMessage += msg => Log($"[Scrcpy] {msg}", Color.LightBlue);

                Log("📤 در حال push و اجرای scrcpy-server...", Color.Cyan);
                await _scrcpy.StartAsync(_cts.Token);
                Log("✅ scrcpy-server اجرا شد", Color.LimeGreen);

                var ctrlStream = _scrcpy.GetControlStream();
                if (ctrlStream != null)
                {
                    _control = new ControlChannel(ctrlStream);
                    Log("✅ Control channel آماده شد", Color.LimeGreen);
                }
                else
                {
                    Log("⚠️ Control stream null است", Color.Orange);
                }

                int proxyPort = _scrcpy.GetProxyPort();
                Log($"🎬 در حال راه‌اندازی FFmpeg روی پورت {proxyPort}...", Color.Cyan);

                _decoder = new FfmpegDecoder();
                _decoder.LogMessage += msg => Log($"[FFmpeg] {msg}", Color.LightYellow);
                _decoder.FrameReady += OnFrameReady;

                await _decoder.StartWithTcpAsync(port: proxyPort);
                Log("✅ FFmpeg decoder شروع به کار کرد", Color.LimeGreen);

                SetStatus("✅ متصل", Color.LimeGreen);
            }
            catch (OperationCanceledException)
            {
                Log("🛑 عملیات لغو شد", Color.Gray);
            }
            catch (Exception ex)
            {
                Log($"❌ خطا: {ex.GetType().Name}", Color.OrangeRed);
                Log($"   {ex.Message}", Color.OrangeRed);
                if (ex.InnerException != null)
                    Log($"   Inner: {ex.InnerException.Message}", Color.OrangeRed);
                SetStatus("❌ خطا", Color.OrangeRed);
            }
        }

        private void OnFrameReady(Bitmap frame)
        {
            if (_control != null && _control.DeviceWidth == 0)
            {
                _control.DeviceWidth = frame.Width;
                _control.DeviceHeight = frame.Height;
                Log($"📐 رزولوشن دستگاه: {frame.Width}x{frame.Height}", Color.LightGreen);
            }

            _screen?.Invoke(() =>
            {
                _currentFrame?.Dispose();  // ✅ اول فریم قبلی رو dispose کن
                _currentFrame = frame;      // ✅ سپس فریم جدید رو ست کن
                if (_screen != null) _screen.Image = frame;
            });
        }

        private void Log(string msg, Color color)
        {
            if (_logBox == null) return;
            if (_logBox.IsDisposed) return;
            if (_logBox.InvokeRequired)
            {
                _logBox.Invoke(() => Log(msg, color));
                return;
            }
            _logBox.SelectionStart = _logBox.TextLength;
            _logBox.SelectionLength = 0;
            _logBox.SelectionColor = color;
            _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
            _logBox.SelectionColor = _logBox.ForeColor;
            _logBox.ScrollToCaret();
        }

        private void SetStatus(string msg, Color color)
        {
            if (_lblStatus == null) return;
            if (_lblStatus.IsDisposed) return;
            if (_lblStatus.InvokeRequired)
                _lblStatus.Invoke(() => SetStatus(msg, color));
            else
            {
                _lblStatus.Text = msg;
                _lblStatus.ForeColor = color;
            }
        }

        private void OnFormClosing(object? sender, FormClosingEventArgs e)
        {
            _cts.Cancel();
            _decoder?.Dispose();
            _control?.Dispose();
            _scrcpy?.Dispose();
            _currentFrame?.Dispose();
        }

        private static Button MakeBtn(string text, Color back) => new()
        {
            Text = text,
            BackColor = back,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Dock = DockStyle.Fill,
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderSize = 0 },
            Font = new Font("Segoe UI", 8f),
            UseVisualStyleBackColor = false,
            Margin = new Padding(2)
        };
    }
}
