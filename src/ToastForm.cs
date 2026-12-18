using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LangSwitchGuard
{
    public sealed class ToastForm : Form
    {
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TOOLWINDOW = 0x00000080;

        private readonly Label _lblText;
        private readonly Panel _accentBar;
        private readonly Timer _holdTimer;
        private readonly Timer _fadeTimer;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOPMOST | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public ToastForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            Size = new Size(210, 44);
            BackColor = Color.FromArgb(28, 28, 34);
            RightToLeft = RightToLeft.Yes;
            DoubleBuffered = true;

            _accentBar = new Panel
            {
                Dock = DockStyle.Right,
                Width = 6,
                BackColor = Color.FromArgb(59, 130, 246)
            };

            _lblText = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(242, 244, 248),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "שפה: עברית (HE)"
            };

            Controls.Add(_lblText);
            Controls.Add(_accentBar);

            Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(72, 72, 84), 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                }
            };

            _holdTimer = new Timer { Interval = 1300 };
            _holdTimer.Tick += (s, e) =>
            {
                _holdTimer.Stop();
                _fadeTimer.Start();
            };

            _fadeTimer = new Timer { Interval = 35 };
            _fadeTimer.Tick += (s, e) =>
            {
                if (Opacity > 0.08)
                {
                    Opacity -= 0.12;
                }
                else
                {
                    _fadeTimer.Stop();
                    Hide();
                    Opacity = 0.94;
                }
            };
        }

        public void ShowLanguageAlert(string langCode)
        {
            _holdTimer.Stop();
            _fadeTimer.Stop();

            if (langCode == "HE")
            {
                _accentBar.BackColor = Color.FromArgb(37, 99, 235);
                _lblText.Text = "⚠ מקלדת על עברית (HE)";
            }
            else if (langCode == "EN")
            {
                _accentBar.BackColor = Color.FromArgb(22, 163, 74);
                _lblText.Text = "⚠ מקלדת על English (EN)";
            }
            else
            {
                _accentBar.BackColor = Color.FromArgb(234, 179, 8);
                _lblText.Text = "⚠ שפה נוכחית: " + langCode;
            }

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);

            Opacity = 0.94;
            if (!Visible)
            {
                Show();
            }
            _holdTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _holdTimer.Dispose();
                _fadeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
