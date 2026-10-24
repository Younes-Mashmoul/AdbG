using System.Drawing;
using System.Windows.Forms;

namespace adbG
{
    public class AddButtonDialog : Form
    {
        public string ButtonLabel { get; private set; } = "";
        public string ButtonCommand { get; private set; } = "";
        public Color ButtonColor { get; private set; } = Color.FromArgb(70, 130, 180);
        public bool IsShellCommand { get; private set; } = true;

        private TextBox txtLabel, txtCommand;
        private CheckBox chkShell;
        private Panel colorPreview;
        private Color selectedColor;

        public AddButtonDialog(CustomButton? existing = null)
        {
            this.Text = existing == null ? "افزودن دکمه جدید" : "ویرایش دکمه";
            this.Size = new Size(420, 320);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(40, 40, 40);
            this.ForeColor = Color.White;

            selectedColor = existing?.Color ?? Color.FromArgb(70, 130, 180);

            int y = 20;

            AddLabel("نام دکمه:", 15, y);
            txtLabel = AddTextBox(15, y + 20, 370);
            if (existing != null) txtLabel.Text = existing.Label;
            y += 60;

            AddLabel("دستور ADB:", 15, y);
            txtCommand = AddTextBox(15, y + 20, 370);
            txtCommand.Height = 60;
            txtCommand.Multiline = true;
            if (existing != null) txtCommand.Text = existing.Command;
            y += 90;

            chkShell = new CheckBox
            {
                Text = "دستور shell (adb shell ...)",
                ForeColor = Color.LightGray,
                Location = new Point(15, y),
                AutoSize = true,
                Checked = existing?.IsShellCommand ?? true
            };
            this.Controls.Add(chkShell);
            y += 30;

            AddLabel("رنگ دکمه:", 15, y);

            colorPreview = new Panel
            {
                Location = new Point(15, y + 20),
                Size = new Size(50, 28),
                BackColor = selectedColor,
                BorderStyle = BorderStyle.FixedSingle,
                Cursor = Cursors.Hand
            };
            colorPreview.Click += (s, e) =>
            {
                using var cd = new ColorDialog { Color = selectedColor };
                if (cd.ShowDialog() == DialogResult.OK)
                {
                    selectedColor = cd.Color;
                    colorPreview.BackColor = selectedColor;
                }
            };
            this.Controls.Add(colorPreview);

            var btnOk = new Button
            {
                Text = "✅ تأیید",
                Location = new Point(200, y + 18),
                Width = 85,
                Height = 30,
                BackColor = Color.FromArgb(0, 150, 100),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.OK
            };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += (s, e) =>
            {
                ButtonLabel = txtLabel.Text.Trim();
                ButtonCommand = txtCommand.Text.Trim();
                ButtonColor = selectedColor;
                IsShellCommand = chkShell.Checked;
                if (string.IsNullOrEmpty(ButtonLabel) || string.IsNullOrEmpty(ButtonCommand))
                {
                    MessageBox.Show("لطفاً نام و دستور را وارد کنید.", "خطا",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                }
            };

            var btnCancel = new Button
            {
                Text = "❌ انصراف",
                Location = new Point(295, y + 18),
                Width = 85,
                Height = 30,
                BackColor = Color.FromArgb(100, 40, 40),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            this.Controls.AddRange(new Control[] { btnOk, btnCancel });
        }

        private void AddLabel(string text, int x, int y)
        {
            this.Controls.Add(new Label
            {
                Text = text,
                ForeColor = Color.FromArgb(0, 200, 150),
                Location = new Point(x, y),
                AutoSize = true
            });
        }

        private TextBox AddTextBox(int x, int y, int width)
        {
            var tb = new TextBox
            {
                Location = new Point(x, y),
                Width = width,
                BackColor = Color.FromArgb(55, 55, 55),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            this.Controls.Add(tb);
            return tb;
        }
    }
}
