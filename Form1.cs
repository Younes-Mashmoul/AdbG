using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace adbG
{
    public partial class Form1 : Form
    {
        private List<CustomButton> customButtons = new();
        private string configPath = "config.json";
        private AppConfig config = new();
        private bool isConnected = false;
        private string adbPath = "adb";

        // UI Controls
        private TextBox txtIp, txtPort;
        private RichTextBox txtOutput;
        private Button btnConnect, btnDisconnect, btnAddButton;
        private Panel panelCustomButtons, panelTop;
        private Label lblStatus, lblDeviceInfo, lblAdbPath;
        private ComboBox cmbHistory;
        private ProgressBar progressBar;
        private StatusStrip statusStrip;
        private ToolStripStatusLabel statusLabel;
        private FlowLayoutPanel flowButtons;

        // ── مقیاس DPI ──
        private float _dpiScale = 1f;

        public Form1()
        {
            InitializeComponent();
            DetectDpiScale();
            BuildUI();
            LoadConfig();
            AddDefaultBuiltinButtons();
        }

        // ════════════════════════════════════════════════════════
        //  تشخیص DPI برای مقیاس‌بندی صحیح
        // ════════════════════════════════════════════════════════
        private void DetectDpiScale()
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            _dpiScale = g.DpiX / 96f;
        }

        private int S(int px) => (int)(px * _dpiScale);

        // ════════════════════════════════════════════════════════
        //  دکمه‌های پیش‌فرض
        // ════════════════════════════════════════════════════════
        private void AddDefaultBuiltinButtons()
        {
            var defs = new[]
            {
                new CustomButton { Label="📺 میرور",  Command="__MIRROR__",
                    Color=Color.FromArgb(20,80,120), IsShellCommand=false, Tag="builtin_mirror" },
                new CustomButton { Label="📦 لیست پکیج‌ها", Command="pm list packages",
                    Color=Color.FromArgb(40,100,160), IsShellCommand=true,  Tag="builtin_packages" },
                new CustomButton { Label="📲 نصب برنامه",   Command="__INSTALL_APK__",
                    Color=Color.FromArgb(130,80,0),   IsShellCommand=false, Tag="builtin_install"  },
                new CustomButton { Label="📷 اسکرین‌شات",   Command="__SCREENSHOT__",
                    Color=Color.FromArgb(100,50,130), IsShellCommand=false, Tag="builtin_screenshot"}
            };
            foreach (var d in defs) { customButtons.Add(d); AddCustomButtonToUI(d); }
        }

        // ════════════════════════════════════════════════════════
        //  BuildUI  –  تمام layout با Dock / TableLayoutPanel
        // ════════════════════════════════════════════════════════
        private void BuildUI()
        {
            this.Text = "ADB Manager Pro";
            this.Size = new Size(S(960), S(720));
            this.MinimumSize = new Size(S(760), S(560));
            this.BackColor = Color.FromArgb(30, 30, 30);
            this.ForeColor = Color.White;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Font = new Font("Segoe UI", 9.5f);
            this.AutoScaleMode = AutoScaleMode.Dpi;

            // ── Status Strip (پایین) ──
            statusStrip = new StatusStrip { BackColor = Color.FromArgb(20, 20, 20) };
            statusLabel = new ToolStripStatusLabel("آماده اتصال...")
            {
                ForeColor = Color.LightGray,
                Spring = true,
                TextAlign = System.Drawing.ContentAlignment.MiddleLeft
            };
            statusStrip.Items.Add(statusLabel);

            // ── ProgressBar ──
            progressBar = new ProgressBar
            {
                Dock = DockStyle.Bottom,
                Height = S(4),
                Style = ProgressBarStyle.Marquee,
                Visible = false,
                MarqueeAnimationSpeed = 30
            };

            // ══════════════════════════════════════════════════
            //  panelTop  –  ارتفاع خودکار از محتوا
            // ══════════════════════════════════════════════════
            panelTop = new Panel
            {
                Dock = DockStyle.Top,
                BackColor = Color.FromArgb(40, 40, 40),
                Padding = new Padding(S(10), S(8), S(10), S(8))
            };

            // TableLayoutPanel اصلی داخل panelTop
            var tblTop = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.Transparent,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            tblTop.RowStyles.Add(new RowStyle(SizeType.Absolute, S(32)));  // ردیف ۰: عنوان
            tblTop.RowStyles.Add(new RowStyle(SizeType.Absolute, S(52)));  // ردیف ۱: ورودی‌ها
            tblTop.RowStyles.Add(new RowStyle(SizeType.Absolute, S(22)));  // ردیف ۲: device info
            tblTop.RowStyles.Add(new RowStyle(SizeType.Absolute, S(30)));  // ردیف ۳: ADB path
            tblTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            // ── ردیف ۰: عنوان + وضعیت ──
            var rowTitle = MakeTlp(2, 1);
            rowTitle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            rowTitle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));

            var lblTitle = new Label
            {
                Text = "ADB Manager Pro",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 200, 150),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            lblStatus = new Label
            {
                Text = "● قطع",
                ForeColor = Color.OrangeRed,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            rowTitle.Controls.Add(lblTitle, 0, 0);
            rowTitle.Controls.Add(lblStatus, 1, 0);

            // ── ردیف ۱: IP | Port | History | Connect | Disconnect ──
            var rowInputs = MakeTlp(5, 2);
            rowInputs.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
            rowInputs.RowStyles.Add(new RowStyle(SizeType.Absolute, S(30)));
            rowInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24f));
            rowInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 11f));
            rowInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23f));
            rowInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21f));
            rowInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 21f));

            rowInputs.Controls.Add(SmallLabel("آدرس IP:"), 0, 0);
            rowInputs.Controls.Add(SmallLabel("پورت:"), 1, 0);
            rowInputs.Controls.Add(SmallLabel("تاریخچه:"), 2, 0);

            txtIp = MakeTxt("192.168.1.");
            txtPort = MakeTxt("5555");

            cmbHistory = new ComboBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(55, 55, 55),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 0, S(5), 0)
            };
            cmbHistory.SelectedIndexChanged += (s, e) =>
            {
                if (cmbHistory.SelectedItem is string ip && ip.Contains(":"))
                { var p = ip.Split(':'); txtIp.Text = p[0]; txtPort.Text = p[1]; }
            };

            btnConnect = DockBtn("🔗 اتصال", Color.FromArgb(0, 150, 100));
            btnDisconnect = DockBtn("⛔ قطع اتصال", Color.FromArgb(180, 50, 50));
            btnDisconnect.Enabled = false;
            btnConnect.Click += BtnConnect_Click;
            btnDisconnect.Click += BtnDisconnect_Click;

            rowInputs.Controls.Add(txtIp, 0, 1);
            rowInputs.Controls.Add(txtPort, 1, 1);
            rowInputs.Controls.Add(cmbHistory, 2, 1);
            rowInputs.Controls.Add(btnConnect, 3, 1);
            rowInputs.Controls.Add(btnDisconnect, 4, 1);

            // ── ردیف ۲: اطلاعات دستگاه ──
            lblDeviceInfo = new Label
            {
                Text = "",
                ForeColor = Color.LightBlue,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8f),
                AutoEllipsis = true
            };

            // ── ردیف ۳: مسیر ADB ──
            var rowAdb = MakeTlp(4, 1);
            rowAdb.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(72)));
            rowAdb.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rowAdb.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(155)));
            rowAdb.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(95)));

            rowAdb.Controls.Add(SmallLabel("مسیر ADB:"), 0, 0);
            lblAdbPath = new Label
            {
                Text = "adb (از PATH سیستم)",
                ForeColor = Color.FromArgb(150, 220, 255),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Consolas", 8f),
                AutoEllipsis = true
            };
            rowAdb.Controls.Add(lblAdbPath, 1, 0);

            var btnSetAdb = DockBtn("⚙ انتخاب مسیر ADB", Color.FromArgb(60, 80, 120));
            btnSetAdb.Click += BtnSetAdbPath_Click;
            var btnTestAdb = DockBtn("🔍 تست ADB", Color.FromArgb(60, 100, 60));
            btnTestAdb.Click += async (s, e) =>
            {
                var r = await RunAdbAsync("version");
                AppendOutput($"[تست ADB] {r}");
            };
            rowAdb.Controls.Add(btnSetAdb, 2, 0);
            rowAdb.Controls.Add(btnTestAdb, 3, 0);

            // ── اضافه کردن ردیف‌ها به tblTop ──
            tblTop.Controls.Add(rowTitle, 0, 0);
            tblTop.Controls.Add(rowInputs, 0, 1);
            tblTop.Controls.Add(lblDeviceInfo, 0, 2);
            tblTop.Controls.Add(rowAdb, 0, 3);

            // ارتفاع panelTop = مجموع ردیف‌ها + padding
            panelTop.Height = S(32 + 52 + 22 + 30) + S(8) * 2;
            panelTop.Controls.Add(tblTop);

            // ══════════════════════════════════════════════════
            //  Header دکمه‌های سفارشی
            // ══════════════════════════════════════════════════
            var panelBtnHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(44),
                BackColor = Color.FromArgb(35, 35, 35),
                Padding = new Padding(S(8), S(4), S(8), S(4))
            };

            var tblBtnHdr = MakeTlp(3, 1);
            tblBtnHdr.Dock = DockStyle.Fill;
            tblBtnHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblBtnHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(128)));
            tblBtnHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(148)));

            var lblBtns = new Label
            {
                Text = "دکمه‌های سفارشی:",
                ForeColor = Color.FromArgb(0, 200, 150),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            btnAddButton = DockBtn("＋ دکمه جدید", Color.FromArgb(70, 70, 180));
            btnAddButton.Click += BtnAddButton_Click;

            var btnClearAll = DockBtn("🗑 پاک کردن همه", Color.FromArgb(100, 50, 50));
            btnClearAll.Click += (s, e) =>
            {
                if (MessageBox.Show("آیا مطمئنید؟\n(دکمه‌های سیستمی حذف نمیشن)",
                    "تأیید", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    var user = customButtons
                        .Where(b => string.IsNullOrEmpty(b.Tag) || !b.Tag.StartsWith("builtin_"))
                        .ToList();
                    foreach (var u in user) customButtons.Remove(u);
                    flowButtons.Controls.Clear();
                    foreach (var bb in customButtons.ToList()) AddCustomButtonToUI(bb);
                    SaveConfig();
                }
            };

            tblBtnHdr.Controls.Add(lblBtns, 0, 0);
            tblBtnHdr.Controls.Add(btnAddButton, 1, 0);
            tblBtnHdr.Controls.Add(btnClearAll, 2, 0);
            panelBtnHeader.Controls.Add(tblBtnHdr);

            // ══════════════════════════════════════════════════
            //  پنل دکمه‌های سفارشی
            // ══════════════════════════════════════════════════
            panelCustomButtons = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(110),
                BackColor = Color.FromArgb(35, 35, 35),
                Padding = new Padding(S(5))
            };

            flowButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoScroll = true,
                BackColor = Color.Transparent
            };
            panelCustomButtons.Controls.Add(flowButtons);

            // ══════════════════════════════════════════════════
            //  پنل خروجی  (Fill)
            // ══════════════════════════════════════════════════
            var panelOutput = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(20, 20, 20),
                Padding = new Padding(S(5), 0, S(5), S(5))
            };

            // header خروجی
            var outputHdr = new Panel
            {
                Dock = DockStyle.Top,
                Height = S(38),
                BackColor = Color.FromArgb(30, 30, 30),
                Padding = new Padding(S(5), S(4), S(5), S(4))
            };

            var tblOutHdr = MakeTlp(5, 1);
            tblOutHdr.Dock = DockStyle.Fill;
            tblOutHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tblOutHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(68)));
            tblOutHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(100)));
            tblOutHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(72)));
            tblOutHdr.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(90)));

            tblOutHdr.Controls.Add(new Label
            {
                Text = "خروجی ADB:",
                ForeColor = Color.FromArgb(0, 200, 150),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var bClear = DockBtn("🧹 پاک", Color.FromArgb(60, 60, 60));
            var bSave = DockBtn("💾 ذخیره", Color.FromArgb(60, 90, 60));
            var bBottom = DockBtn("↓ آخر", Color.FromArgb(50, 70, 90));
            var bCopy = DockBtn("📋 کپی", Color.FromArgb(60, 70, 100));

            bClear.Click += (s, e) => txtOutput.Clear();
            bSave.Click += BtnSaveLog_Click;
            bBottom.Click += (s, e) =>
            {
                txtOutput.SelectionStart = txtOutput.Text.Length;
                txtOutput.ScrollToCaret();
            };
            bCopy.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(txtOutput.Text))
                    Clipboard.SetText(txtOutput.Text);
            };

            tblOutHdr.Controls.Add(bClear, 1, 0);
            tblOutHdr.Controls.Add(bSave, 2, 0);
            tblOutHdr.Controls.Add(bBottom, 3, 0);
            tblOutHdr.Controls.Add(bCopy, 4, 0);
            outputHdr.Controls.Add(tblOutHdr);

            txtOutput = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(15, 15, 15),
                ForeColor = Color.LightGreen,
                Font = new Font("Consolas", 9.5f),
                ReadOnly = true,
                WordWrap = false,
                ScrollBars = RichTextBoxScrollBars.Both,
                DetectUrls = false,
                BorderStyle = BorderStyle.None
            };

            panelOutput.Controls.Add(txtOutput);
            panelOutput.Controls.Add(outputHdr);

            // ── ترتیب اضافه‌کردن به Form ──
            this.Controls.Add(panelOutput);
            this.Controls.Add(progressBar);
            this.Controls.Add(statusStrip);
            this.Controls.Add(panelCustomButtons);
            this.Controls.Add(panelBtnHeader);
            this.Controls.Add(panelTop);
        }

        // ════════════════════════════════════════════════════════
        //  Helper ها
        // ════════════════════════════════════════════════════════
        private TableLayoutPanel MakeTlp(int cols, int rows)
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = cols,
                RowCount = rows,
                BackColor = Color.Transparent,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
        }

        private Button DockBtn(string text, Color back)
        {
            return new Button
            {
                Text = text,
                BackColor = back,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                Margin = new Padding(S(2)),
                Cursor = Cursors.Hand,
                FlatAppearance = { BorderSize = 0 },
                Font = new Font("Segoe UI", 8.5f),
                UseVisualStyleBackColor = false
            };
        }

        private Label SmallLabel(string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = Color.LightGray,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.BottomLeft,
                Font = new Font("Segoe UI", 8.5f),
                Margin = new Padding(0)
            };
        }

        private TextBox MakeTxt(string text)
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(55, 55, 55),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Text = text,
                Margin = new Padding(0, 0, S(5), 0)
            };
        }

        // ════════════════════════════════════════════════════════
        //  دکمه‌های سفارشی UI
        // ════════════════════════════════════════════════════════
        private void AddCustomButtonToUI(CustomButton cb)
        {
            bool isBuiltin = !string.IsNullOrEmpty(cb.Tag) && cb.Tag.StartsWith("builtin_");

            var card = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 2,
                Width = S(145),
                Height = S(78),
                Margin = new Padding(S(4)),
                BackColor = Color.FromArgb(45, 45, 45)
            };
            card.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            card.RowStyles.Add(new RowStyle(SizeType.Absolute, S(28)));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var btn = new Button
            {
                Text = cb.Label,
                BackColor = cb.Color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                Cursor = Cursors.Hand,
                FlatAppearance = { BorderSize = 0 },
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                UseVisualStyleBackColor = false,
                Margin = new Padding(0)
            };
            btn.Click += async (s, e) => await ExecuteCustomCommand(cb);

            var miniTbl = MakeTlp(2, 1);
            miniTbl.BackColor = Color.FromArgb(35, 35, 35);
            miniTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            miniTbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));

            var bEdit = new Button
            {
                Text = "✏ ویرایش",
                FlatStyle = FlatStyle.Flat,
                BackColor = isBuiltin ? Color.FromArgb(45, 45, 45) : Color.FromArgb(70, 70, 70),
                ForeColor = isBuiltin ? Color.FromArgb(90, 90, 90) : Color.White,
                Dock = DockStyle.Fill,
                Cursor = isBuiltin ? Cursors.No : Cursors.Hand,
                Enabled = !isBuiltin,
                FlatAppearance = { BorderSize = 0 },
                Font = new Font("Segoe UI", 7.5f),
                Margin = new Padding(0),
                UseVisualStyleBackColor = false
            };
            bEdit.Click += (s, e) =>
            {
                using var d = new AddButtonDialog(cb);
                if (d.ShowDialog() == DialogResult.OK)
                {
                    cb.Label = d.ButtonLabel; cb.Command = d.ButtonCommand;
                    cb.Color = d.ButtonColor; cb.IsShellCommand = d.IsShellCommand;
                    btn.Text = cb.Label; btn.BackColor = cb.Color; SaveConfig();
                }
            };

            var bDel = new Button
            {
                Text = isBuiltin ? "🔒" : "🗑 حذف",
                FlatStyle = FlatStyle.Flat,
                BackColor = isBuiltin ? Color.FromArgb(45, 45, 45) : Color.FromArgb(120, 40, 40),
                ForeColor = isBuiltin ? Color.FromArgb(90, 90, 90) : Color.White,
                Dock = DockStyle.Fill,
                Cursor = isBuiltin ? Cursors.No : Cursors.Hand,
                Enabled = !isBuiltin,
                FlatAppearance = { BorderSize = 0 },
                Font = new Font("Segoe UI", 7.5f),
                Margin = new Padding(0),
                UseVisualStyleBackColor = false
            };
            bDel.Click += (s, e) =>
            {
                customButtons.Remove(cb);
                flowButtons.Controls.Remove(card);
                SaveConfig();
            };

            miniTbl.Controls.Add(bEdit, 0, 0);
            miniTbl.Controls.Add(bDel, 1, 0);

            card.Controls.Add(btn, 0, 0);
            card.Controls.Add(miniTbl, 0, 1);
            flowButtons.Controls.Add(card);
        }

        // ════════════════════════════════════════════════════════
        //  BtnSetAdbPath
        // ════════════════════════════════════════════════════════
        private void BtnSetAdbPath_Click(object sender, EventArgs e)
        {
            using var dlg = new Form
            {
                Text = "تنظیم مسیر ADB",
                Size = new Size(S(600), S(210)),
                MinimumSize = new Size(S(480), S(195)),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(40, 40, 40),
                ForeColor = Color.White,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(S(14)),
                BackColor = Color.Transparent
            };
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, S(26)));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, S(34)));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            tbl.Controls.Add(new Label
            {
                Text = "مسیر کامل adb.exe را وارد کنید یا Browse کنید:",
                ForeColor = Color.LightGray,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, 0);

            var rowPath = MakeTlp(2, 1);
            rowPath.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rowPath.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(100)));

            var txtPath = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(55, 55, 55),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Text = adbPath,
                Font = new Font("Consolas", 9f),
                Margin = new Padding(0, 0, S(4), 0)
            };

            var bBrowse = DockBtn("📂 Browse", Color.FromArgb(70, 70, 120));
            bBrowse.Click += (s, e2) =>
            {
                using var ofd = new OpenFileDialog
                {
                    Title = "انتخاب adb.exe",
                    Filter = "ADB|adb.exe|*.exe|*.exe",
                    FileName = "adb.exe"
                };
                string init = @"C:\platform-tools";
                if (!Directory.Exists(init)) init = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                ofd.InitialDirectory = init;
                if (ofd.ShowDialog() == DialogResult.OK) txtPath.Text = ofd.FileName;
            };
            rowPath.Controls.Add(txtPath, 0, 0);
            rowPath.Controls.Add(bBrowse, 1, 0);
            tbl.Controls.Add(rowPath, 0, 1);

            tbl.Controls.Add(new Label
            {
                Text = "💡 خالی = از PATH سیستم استفاده می‌شود.",
                ForeColor = Color.FromArgb(150, 200, 150),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 8.5f)
            }, 0, 2);

            var rowBtns = MakeTlp(3, 1);
            rowBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            rowBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(88)));
            rowBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(88)));

            var bOk = DockBtn("✔ تأیید", Color.FromArgb(0, 130, 90));
            bOk.DialogResult = DialogResult.OK;
            var bCan = DockBtn("✖ انصراف", Color.FromArgb(100, 40, 40));
            bCan.DialogResult = DialogResult.Cancel;

            rowBtns.Controls.Add(new Label(), 0, 0);
            rowBtns.Controls.Add(bOk, 1, 0);
            rowBtns.Controls.Add(bCan, 2, 0);
            tbl.Controls.Add(rowBtns, 0, 3);

            dlg.Controls.Add(tbl);
            dlg.AcceptButton = bOk; dlg.CancelButton = bCan;

            if (dlg.ShowDialog() == DialogResult.OK)
            {
                string np = txtPath.Text.Trim();
                if (string.IsNullOrEmpty(np))
                {
                    adbPath = "adb"; lblAdbPath.Text = "adb (از PATH سیستم)";
                    lblAdbPath.ForeColor = Color.Orange;
                }
                else
                {
                    if (!File.Exists(np))
                    {
                        MessageBox.Show($"فایل پیدا نشد:\n{np}", "خطا",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    adbPath = np; lblAdbPath.Text = np;
                    lblAdbPath.ForeColor = Color.LightGray;
                }
                AppendOutput($"[تنظیمات] مسیر ADB: {adbPath}");
                SaveConfig();
            }
        }

        // ════════════════════════════════════════════════════════
        //  اتصال / قطع
        // ════════════════════════════════════════════════════════
        private async void BtnConnect_Click(object sender, EventArgs e) => await ConnectAsync();

        private async Task ConnectAsync()
        {
            if (string.IsNullOrWhiteSpace(txtIp.Text)) return;
            string address = $"{txtIp.Text.Trim()}:{txtPort.Text.Trim()}";
            SetLoading(true);
            AppendOutput($"[{DateTime.Now:HH:mm:ss}] در حال اتصال به {address}...");
            string result = await RunAdbAsync($"connect {address}");
            AppendOutput(result);
            if (result.Contains("connected"))
            {
                isConnected = true; UpdateConnectionStatus(true);
                AddToHistory(address); await LoadDeviceInfoAsync(); SaveConfig();
            }
            else { isConnected = false; UpdateConnectionStatus(false); }
            SetLoading(false);
        }

        private async void BtnDisconnect_Click(object sender, EventArgs e)
        {
            string address = $"{txtIp.Text.Trim()}:{txtPort.Text.Trim()}";
            SetLoading(true);
            string result = await RunAdbAsync($"disconnect {address}");
            AppendOutput($"[{DateTime.Now:HH:mm:ss}] {result}");
            isConnected = false; UpdateConnectionStatus(false);
            lblDeviceInfo.Text = ""; SetLoading(false);
        }

        private async Task LoadDeviceInfoAsync()
        {
            string model = await RunAdbShellAsync("getprop ro.product.model");
            string android = await RunAdbShellAsync("getprop ro.build.version.release");
            string battery = await RunAdbShellAsync("dumpsys battery | grep level");

            // روش‌های مختلف برای دریافت MAC
            string macAddress = "";

            // روش 1: از طریق settings (نیاز به root ندارد)
            macAddress = await RunAdbShellAsync("settings get secure android_id");
            if (!string.IsNullOrWhiteSpace(macAddress))
            {
                macAddress = "ID: " + macAddress.Trim();
            }

            // روش 2: اگه روت هست
            if (string.IsNullOrWhiteSpace(macAddress))
            {
                macAddress = await RunAdbShellAsync("su -c 'cat /sys/class/net/wlan0/address'");
            }

            // روش 3: از طریق ip command (ممکنه کار کنه)
            if (string.IsNullOrWhiteSpace(macAddress))
            {
                macAddress = await RunAdbShellAsync("ip addr show wlan0 | grep 'link/ether'");
                if (!string.IsNullOrWhiteSpace(macAddress))
                {
                    // استخراج MAC از خروجی
                    var parts = macAddress.Split(' ');
                    macAddress = parts.Length > 1 ? parts[1] : macAddress;
                }
            }

            // روش 4: WiFi MAC از dumpsys
            if (string.IsNullOrWhiteSpace(macAddress))
            {
                macAddress = await RunAdbShellAsync("dumpsys wifi | grep 'mInterfaceName\\|mac='");
            }

            string macInfo = string.IsNullOrWhiteSpace(macAddress) ? "" : $"  |  🔗 {macAddress.Trim()}";

            lblDeviceInfo.Text =
                $"📱 {model.Trim()}  |  🤖 Android {android.Trim()}  |  🔋 {battery.Trim()}{macInfo}";
        }







        // ════════════════════════════════════════════════════════
        //  ADB Runner
        // ════════════════════════════════════════════════════════
        private async Task<string> RunAdbAsync(string args)
        {
            return await Task.Run(() =>
            {
                try
                {
                    string exe = ResolveAdbPath();
                    var psi = new ProcessStartInfo(exe, args)
                    {
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    using var p = Process.Start(psi)!;
                    string o = p.StandardOutput.ReadToEnd();
                    string er = p.StandardError.ReadToEnd();
                    p.WaitForExit();
                    return string.IsNullOrWhiteSpace(o) ? er : o;
                }
                catch (Exception ex) { return $"خطا: {ex.Message}"; }
            });
        }

        private string ResolveAdbPath()
        {
            if (!string.IsNullOrWhiteSpace(adbPath) && adbPath != "adb" && File.Exists(adbPath))
                return adbPath;
            string app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adb.exe");
            if (File.Exists(app)) return app;
            foreach (var p in new[]{
                @"C:\platform-tools\adb.exe",
                @"C:\Android\platform-tools\adb.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    @"Android\Sdk\platform-tools\adb.exe")})
                if (File.Exists(p)) return p;
            return "adb";
        }

        private async Task<string> RunAdbShellAsync(string cmd)
            => await RunAdbAsync($"shell {cmd}");

        // ════════════════════════════════════════════════════════
        //  دستورات سفارشی
        // ════════════════════════════════════════════════════════
        private async Task ExecuteCustomCommand(CustomButton cb)
        {
            if (!isConnected) { AppendOutput("❌ ابتدا متصل شوید!"); return; }
            if (cb.Command == "__INSTALL_APK__") { await ExecuteInstallApk(); return; }
            if (cb.Command == "__MIRROR__") { OpenMirror(); return; }
            if (cb.Command == "__SCREENSHOT__") { await ExecuteScreenshot(); return; }
            AppendOutput($"[{DateTime.Now:HH:mm:ss}] اجرا: {cb.Command}");
            string result = cb.IsShellCommand
                ? await RunAdbShellAsync(cb.Command)
                : await RunAdbAsync(cb.Command.TrimStart("adb ".ToCharArray()));
            AppendOutput(result);
        }

        private async Task ExecuteInstallApk()
        {
            using var ofd = new OpenFileDialog
            { Title = "انتخاب APK", Filter = "Android Package|*.apk|All|*.*" };
            if (ofd.ShowDialog() != DialogResult.OK) { AppendOutput("[نصب] لغو شد."); return; }
            string apk = ofd.FileName;
            AppendOutput($"[{DateTime.Now:HH:mm:ss}] 📲 نصب: {Path.GetFileName(apk)}");
            SetLoading(true);
            string r = await RunAdbAsync($"install \"{apk}\"");
            SetLoading(false);
            if (r.Contains("Success")) AppendOutput($"✅ نصب موفق");
            else AppendOutput($"❌ {r}");
        }

        private async Task ExecuteScreenshot()
        {
            AppendOutput($"[{DateTime.Now:HH:mm:ss}] 📷 گرفتن اسکرین‌شات...");
            SetLoading(true);
            string fn = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            await RunAdbShellAsync("screencap -p /sdcard/ss_tmp.png");
            await RunAdbAsync($"pull /sdcard/ss_tmp.png \"{fn}\"");
            await RunAdbShellAsync("rm /sdcard/ss_tmp.png");
            SetLoading(false);
            if (File.Exists(fn)) { AppendOutput($"✅ ذخیره: {fn}"); ShowScreenshotViewer(fn); }
            else AppendOutput("❌ دریافت نشد.");
        }

        private void OpenMirror()
        {
            string serial = $"{txtIp.Text.Trim()}:{txtPort.Text.Trim()}";
            var mirror = new MirrorForm(ResolveAdbPath(), serial);
            mirror.Show(this);
        }


        private void ShowScreenshotViewer(string path)
        {
            var v = new Form
            {
                Text = $"📷 {Path.GetFileName(path)}",
                Size = new Size(S(500), S(600)),
                MinimumSize = new Size(S(300), S(400)),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = Color.FromArgb(20, 20, 20)
            };
            var pb = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(20, 20, 20)
            };
            try
            {
                using var s = new FileStream(path, FileMode.Open, FileAccess.Read);
                pb.Image = Image.FromStream(s);
            }
            catch { v.Dispose(); return; }

            var bPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = S(44),
                BackColor = Color.FromArgb(35, 35, 35),
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(S(4))
            };
            bPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(150)));
            bPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(120)));
            bPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(75)));

            var lInfo = new Label
            {
                Text = $"📁 {path}",
                ForeColor = Color.Gray,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 7.5f),
                AutoEllipsis = true
            };
            var bSave = DockBtn("💾 ذخیره در...", Color.FromArgb(40, 100, 60));
            bSave.Click += (s, e) => {
                using var sfd = new SaveFileDialog { Filter = "PNG|*.png|JPG|*.jpg", FileName = Path.GetFileName(path) };
                if (sfd.ShowDialog() == DialogResult.OK) File.Copy(path, sfd.FileName, true);
            };
            var bOpen = DockBtn("📂 باز کردن", Color.FromArgb(60, 70, 100));
            bOpen.Click += (s, e) => Process.Start("explorer.exe", $"/select,\"{path}\"");
            var bClose = DockBtn("✖ بستن", Color.FromArgb(100, 40, 40));
            bClose.Click += (s, e) => v.Close();

            bPanel.Controls.Add(lInfo, 0, 0);
            bPanel.Controls.Add(bSave, 1, 0);
            bPanel.Controls.Add(bOpen, 2, 0);
            bPanel.Controls.Add(bClose, 3, 0);

            v.Controls.Add(pb); v.Controls.Add(bPanel);
            v.FormClosed += (s, e) => pb.Image?.Dispose();
            v.Show(this);
        }

        // ════════════════════════════════════════════════════════
        //  کمکی‌ها
        // ════════════════════════════════════════════════════════
        private void AppendOutput(string text)
        {
            if (txtOutput.InvokeRequired) { txtOutput.Invoke(() => AppendOutput(text)); return; }
            bool bot = IsAtBottom();
            txtOutput.AppendText(text.TrimEnd() + Environment.NewLine);
            if (bot) { txtOutput.SelectionStart = txtOutput.Text.Length; txtOutput.ScrollToCaret(); }
        }

        private bool IsAtBottom()
        {
            if (txtOutput.Text.Length == 0) return true;
            var pt = new Point(txtOutput.ClientSize.Width - 1, txtOutput.ClientSize.Height - 1);
            int last = txtOutput.GetCharIndexFromPosition(pt);
            return last >= txtOutput.Text.Length - (txtOutput.Lines.LastOrDefault()?.Length ?? 0) - 5;
        }

        private void UpdateConnectionStatus(bool connected)
        {
            lblStatus.Text = connected ? "● متصل" : "● قطع";
            lblStatus.ForeColor = connected ? Color.LimeGreen : Color.OrangeRed;
            btnConnect.Enabled = !connected;
            btnDisconnect.Enabled = connected;
            statusLabel.Text = connected
                ? $"✅ متصل به {txtIp.Text}:{txtPort.Text}" : "⛔ قطع شده";
        }

        private void SetLoading(bool on)
        {
            progressBar.Visible = on;
            btnConnect.Enabled = !on && !isConnected;
        }

        private void AddToHistory(string addr)
        {
            if (!config.History.Contains(addr))
            {
                config.History.Insert(0, addr);
                if (config.History.Count > 10) config.History.RemoveAt(10);
                cmbHistory.Items.Insert(0, addr);
            }
        }

        private void BtnAddButton_Click(object sender, EventArgs e)
        {
            using var d = new AddButtonDialog();
            if (d.ShowDialog() == DialogResult.OK)
            {
                var cb = new CustomButton
                {
                    Label = d.ButtonLabel,
                    Command = d.ButtonCommand,
                    Color = d.ButtonColor,
                    IsShellCommand = d.IsShellCommand
                };
                customButtons.Add(cb); AddCustomButtonToUI(cb); SaveConfig();
            }
        }

        private void BtnSaveLog_Click(object sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "Log|*.log|Text|*.txt",
                FileName = $"adb_{DateTime.Now:yyyyMMdd_HHmm}.log"
            };
            if (sfd.ShowDialog() == DialogResult.OK)
                File.WriteAllText(sfd.FileName, txtOutput.Text);
        }

        private void SaveConfig()
        {
            config.LastIp = txtIp?.Text ?? "";
            config.LastPort = txtPort?.Text ?? "";
            config.AdbPath = adbPath;
            config.CustomButtons = customButtons
                .Where(b => string.IsNullOrEmpty(b.Tag) || !b.Tag.StartsWith("builtin_"))
                .ToList();
            File.WriteAllText(configPath,
                JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true }));
        }

        private void LoadConfig()
        {
            if (!File.Exists(configPath)) return;
            try
            {
                config = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(configPath)) ?? new();
                txtIp.Text = config.LastIp; txtPort.Text = config.LastPort;

                string appAdb = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "adb.exe");

                if (!string.IsNullOrEmpty(config.AdbPath))
                {
                    adbPath = config.AdbPath;
                    if (adbPath == "adb")
                    { lblAdbPath.Text = "adb (از PATH سیستم)"; lblAdbPath.ForeColor = Color.Orange; }
                    else if (File.Exists(adbPath))
                    { lblAdbPath.Text = adbPath; lblAdbPath.ForeColor = Color.LightGray; }
                    else
                    {
                        lblAdbPath.Text = File.Exists(appAdb) ? $"[پیش‌فرض] {appAdb}" : "⚠ یافت نشد";
                        lblAdbPath.ForeColor = File.Exists(appAdb) ? Color.LightGreen : Color.Orange;
                    }
                }
                else
                {
                    lblAdbPath.Text = File.Exists(appAdb) ? $"[پیش‌فرض] {appAdb}" : "⚠ adb.exe یافت نشد";
                    lblAdbPath.ForeColor = File.Exists(appAdb) ? Color.LightGreen : Color.Orange;
                }

                foreach (var h in config.History) cmbHistory.Items.Add(h);
                foreach (var cb in config.CustomButtons)
                {
                    if (!string.IsNullOrEmpty(cb.Tag) && cb.Tag.StartsWith("builtin_")) continue;
                    customButtons.Add(cb); AddCustomButtonToUI(cb);
                }
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        { SaveConfig(); base.OnFormClosing(e); }

        private void Form1_Load(object sender, EventArgs e) { }
    }
}
