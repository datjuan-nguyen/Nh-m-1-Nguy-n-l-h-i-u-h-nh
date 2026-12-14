using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Windows.Forms;

namespace task
{
    public class AboutDialog : Form
    {
        private static readonly string PrefFilePath = Path.Combine(AppContext.BaseDirectory, "about_pref.cfg");

        private readonly CheckBox _chkDontShowAgain;
        private readonly RoundedContainer _infoCard;
        private readonly Label _lblName;
        private readonly Label _lblVersion;
        private readonly Label _lblDetails;
        private readonly ApplePillButton _btnClose;

        public AboutDialog(bool showDontShowCheckbox = true)
        {
            Text = "About TASk";
            Size = new Size(468, 418);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = GoogleFonts.Sans(9.5f);

            Panel iconBox = new Panel { Size = new Size(68, 68), Location = new Point((Width - 68) / 2 - 8, 22) };
            iconBox.Paint += (s, e) => AppBrandLogo.DrawLogo(e.Graphics, new Rectangle(0, 0, 68, 68));

            _lblName = new Label
            {
                Text = "TASk",
                Font = GoogleFonts.Sans(15f, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(428, 30),
                Location = new Point(12, 96),
                TextAlign = ContentAlignment.MiddleCenter
            };

            _lblVersion = new Label
            {
                Text = "Phiên bản 1.0.0  •  .NET 8.0 x64 Hardware & Process Telemetry",
                Font = GoogleFonts.Mono(8.5f),
                AutoSize = false,
                Size = new Size(428, 20),
                Location = new Point(12, 128),
                TextAlign = ContentAlignment.MiddleCenter
            };

            _infoCard = new RoundedContainer
            {
                Size = new Size(404, 132),
                Location = new Point(24, 158),
                Radius = 11,
                Padding = new Padding(14, 10, 14, 10)
            };

            _lblDetails = new Label
            {
                Dock = DockStyle.Fill,
                Font = GoogleFonts.Sans(9f),
                Text = "Công cụ giám sát cảm biến phần cứng thời gian thực (CPU, GPU, RAM, SSD, Network), biểu đồ hiệu năng và quản lý tiến trình hệ thống.\n\n" +
                       "• By: Nhóm 1 " +
                       "(K65 CNTT-B - ĐH Tây Bắc)\n" +
                       "• Nhân đọc cảm biến: LibreHardwareMonitorLib & Win32 API"
            };
            _infoCard.Controls.Add(_lblDetails);

            _chkDontShowAgain = new CheckBox
            {
                Text = "Không hiển thị lại hộp thoại này khi mở ứng dụng",
                Font = GoogleFonts.Sans(9f),
                AutoSize = true,
                Location = new Point(26, 304),
                Visible = showDontShowCheckbox,
                Checked = IsHiddenOnStartup()
            };

            _btnClose = new ApplePillButton
            {
                Text = "Bắt đầu sử dụng",
                Width = 148,
                Height = 35,
                Radius = 9,
                TextColor = Color.White,
                Font = GoogleFonts.Sans(9.5f, FontStyle.Bold),
                Location = new Point(Width - 186, 332)
            };
            _btnClose.Click += (s, e) =>
            {
                if (showDontShowCheckbox)
                    SetHiddenOnStartup(_chkDontShowAgain.Checked);
                Close();
            };

            Controls.AddRange(new Control[] { iconBox, _lblName, _lblVersion, _infoCard, _chkDontShowAgain, _btnClose });

            ApplyThemeColors();
            HandleCreated += (s, e) => ThemeManager.ApplyTitleBar(this, ThemeManager.CurrentPalette.IsDark);
            ThemeManager.ThemeChanged += OnThemeChanged;
            FormClosed += (s, e) => ThemeManager.ThemeChanged -= OnThemeChanged;
        }

        private void OnThemeChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(ApplyThemeColors); return; }
            ApplyThemeColors();
        }

        private void ApplyThemeColors()
        {
            var p = ThemeManager.CurrentPalette;
            ThemeManager.ApplyTitleBar(this, p.IsDark);

            Color dlgBg = p.IsDark ? Color.FromArgb(26, 28, 34) : p.BgBase;
            Color cardBg = p.IsDark ? Color.FromArgb(34, 37, 46) : p.BgCard;
            Color borderCol = p.IsDark ? Color.FromArgb(54, 58, 70) : p.StrokeColor;

            BackColor = dlgBg;
            ForeColor = p.TextMain;

            _lblName.ForeColor = p.TextMain;
            _lblVersion.ForeColor = p.AccentBlue;

            _infoCard.FillColor = cardBg;
            _infoCard.BorderColor = borderCol;
            _infoCard.Invalidate();

            _lblDetails.ForeColor = p.TextMain;
            _chkDontShowAgain.ForeColor = p.TextMain;

            _btnClose.NormalColor = p.AccentBlue;
            _btnClose.HoverColor = p.AccentBlueHover;
            _btnClose.Invalidate();

            Invalidate(true);
        }

        public static bool IsHiddenOnStartup()
        {
            try { return File.Exists(PrefFilePath) && File.ReadAllText(PrefFilePath).Trim() == "hide=1"; }
            catch { return false; }
        }

        public static void SetHiddenOnStartup(bool hide)
        {
            try { File.WriteAllText(PrefFilePath, hide ? "hide=1" : "hide=0"); }
            catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            base.OnPaint(e);
        }
    }
}