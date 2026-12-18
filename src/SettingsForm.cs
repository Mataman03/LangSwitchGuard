using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LangSwitchGuard
{
    public sealed class SettingsForm : Form
    {
        private static readonly Color BgDark = Color.FromArgb(24, 24, 28);
        private static readonly Color CardBg = Color.FromArgb(36, 36, 42);
        private static readonly Color CardBorder = Color.FromArgb(56, 56, 66);
        private static readonly Color InputBg = Color.FromArgb(46, 46, 54);
        private static readonly Color TextPrimary = Color.FromArgb(240, 242, 246);
        private static readonly Color TextMuted = Color.FromArgb(156, 163, 175);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentBlueHover = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessGreen = Color.FromArgb(22, 163, 74);
        private static readonly Color WarningAmber = Color.FromArgb(217, 119, 6);
        private static readonly Color DangerRed = Color.FromArgb(185, 55, 55);
        private static readonly Color NeutralBtn = Color.FromArgb(58, 58, 68);

        private const int LibraryCollapsedHeight = 56;
        private const int LibraryExpandedHeight = 266;
        private const int FooterTopOffset = 12;
        private const int FooterHeight = 46;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly TrayApp _app;
        private bool _suppressEvents;
        private bool _masterEnabled = true;
        private int _mutedMinutesLeft;

        // Header
        private readonly Label _langBadge;

        // Hero Master Power Card
        private readonly Panel _heroCard;
        private Color _heroBorderColor = SuccessGreen;
        private readonly Label _lblPowerIcon;
        private readonly Label _lblPowerTitle;
        private readonly Label _lblPowerSubtitle;
        private readonly Button _btnMasterToggle;
        private readonly Label _lblPauseStrip;
        private readonly Panel _pnlPauseChips;
        private readonly Button _btnResumeNow;

        // Alert mechanisms card
        private readonly CheckBox _chkGibberish;
        private readonly CheckBox _chkAltShift;
        private readonly CheckBox _chkVisualToast;

        // Sound & Volume card
        private readonly ComboBox _cmbSound;
        private readonly TrackBar _trkVolume;
        private readonly Label _lblVolumeVal;

        // Collapsible Audio Library card
        private readonly Panel _libraryCard;
        private readonly Label _lblLibraryCount;
        private readonly Button _btnToggleLibrary;
        private readonly Panel _libraryBody;
        private readonly Label _lblDropHint;
        private readonly CheckedListBox _lstSounds;
        private readonly Button _btnUseSingle;
        private readonly Button _btnToggleHide;
        private readonly Button _btnPlaySelected;
        private readonly Button _btnDeleteSelected;

        // Footer
        private readonly Panel _footerPanel;
        private readonly CheckBox _chkStartup;

        // Smooth expand/collapse animation
        private readonly Timer _animTimer;
        private bool _libraryExpanded;
        private int _libraryCurrentHeight = LibraryCollapsedHeight;
        private int _libraryTargetHeight = LibraryCollapsedHeight;

        private string[] _soundFilePaths = new string[0];
        private AlertSoundType _currentSoundType = AlertSoundType.CustomRandom;
        private string _currentSingleFile = "";

        public SettingsForm(TrayApp app)
        {
            _app = app;

            Text = "LangSwitchGuard - הגדרות וקבצי שמע";
            ClientSize = new Size(504, 594);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            BackColor = BgDark;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            DoubleBuffered = true;
            AllowDrop = true;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            DragEnter += OnFilesDragEnter;
            DragDrop += OnFilesDragDrop;

            // Header
            var lblTitle = new Label
            {
                Text = "LangSwitchGuard",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(20, 14)
            };

            _langBadge = new Label
            {
                Text = "עברית (HE)",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = AccentBlue,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(106, 26),
                Location = new Point(378, 16)
            };

            Controls.Add(lblTitle);
            Controls.Add(_langBadge);

            // HERO MASTER POWER CARD
            _heroCard = new Panel
            {
                Location = new Point(20, 52),
                Size = new Size(464, 120),
                BackColor = CardBg
            };
            _heroCard.Paint += (s, e) =>
            {
                using (var pen = new Pen(_heroBorderColor, 2))
                {
                    e.Graphics.DrawRectangle(pen, 1, 1, _heroCard.Width - 2, _heroCard.Height - 2);
                }
                using (var divPen = new Pen(CardBorder, 1))
                {
                    e.Graphics.DrawLine(divPen, 12, 74, _heroCard.Width - 12, 74);
                }
            };

            _lblPowerIcon = new Label
            {
                Text = "✓",
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = SuccessGreen,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(44, 44),
                Location = new Point(14, 15)
            };

            _lblPowerTitle = new Label
            {
                Text = "הניטור פעיל",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(68, 15)
            };

            _lblPowerSubtitle = new Label
            {
                Text = "מאזין לשפת המקלדת ומתריע על הקלדה שגויה",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(68, 41)
            };

            _btnMasterToggle = CreateButton("פעיל  ●", 356, 21, 94, 34, SuccessGreen);
            _btnMasterToggle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnMasterToggle.Click += OnMasterToggleClick;

            _lblPauseStrip = new Label
            {
                Text = "השהה זמנית:",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(14, 88)
            };

            _pnlPauseChips = new Panel
            {
                Location = new Point(108, 82),
                Size = new Size(342, 30),
                BackColor = CardBg
            };
            var btnP15 = CreatePauseChip("15 דק'", 0, 15);
            var btnP30 = CreatePauseChip("30 דק'", 82, 30);
            var btnP60 = CreatePauseChip("שעה", 164, 60);
            var btnP120 = CreatePauseChip("שעתיים", 246, 120);
            _pnlPauseChips.Controls.AddRange(new Control[] { btnP15, btnP30, btnP60, btnP120 });

            _btnResumeNow = CreateButton("▶ חדש ניטור עכשיו", 312, 82, 138, 28, SuccessGreen);
            _btnResumeNow.Visible = false;
            _btnResumeNow.Click += (s, e) => _app.CancelMuteFromUi();

            _heroCard.Controls.Add(_lblPowerIcon);
            _heroCard.Controls.Add(_lblPowerTitle);
            _heroCard.Controls.Add(_lblPowerSubtitle);
            _heroCard.Controls.Add(_btnMasterToggle);
            _heroCard.Controls.Add(_lblPauseStrip);
            _heroCard.Controls.Add(_pnlPauseChips);
            _heroCard.Controls.Add(_btnResumeNow);
            Controls.Add(_heroCard);

            // CARD 1: Alert Mechanisms (Icon + Title + Subtitle)
            var card1 = CreateCard(20, 184, 464, 174);
            card1.Controls.Add(CreateSectionTitle("מנגנוני התראה", 14, 10));

            _chkGibberish = AddMechanismRow(card1, 38, "אA", AccentBlue, "זיהוי ג'יבריש אוטומטי", "מזהה עברית/אנגלית הפוכה גם בלי Alt+Shift");
            _chkGibberish.CheckedChanged += (s, e) => { if (!_suppressEvents) _app.SetGibberishFromUi(_chkGibberish.Checked); };

            _chkAltShift = AddMechanismRow(card1, 82, "⇄", Color.FromArgb(124, 58, 237), "כשל בהחלפת Alt+Shift", "מתריע כשהשפה לא התחלפה או בפספוס חפיפה");
            _chkAltShift.CheckedChanged += (s, e) => { if (!_suppressEvents) _app.SetAltShiftFromUi(_chkAltShift.Checked); };

            _chkVisualToast = AddMechanismRow(card1, 126, "💬", Color.FromArgb(14, 116, 144), "חיווי ויזואלי ליד השעון", "בועה עדינה שנעלמת תוך שנייה בלי לגנוב פוקוס");
            _chkVisualToast.CheckedChanged += (s, e) => { if (!_suppressEvents) _app.SetVisualToastFromUi(_chkVisualToast.Checked); };

            Controls.Add(card1);

            // CARD 2: Alert Sound & Volume
            var card2 = CreateCard(20, 370, 464, 118);
            card2.Controls.Add(CreateSectionTitle("🔊 צליל התראה ועוצמת שמע", 14, 10));

            _cmbSound = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = InputBg,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(14, 38),
                Size = new Size(310, 28)
            };
            _cmbSound.SelectedIndexChanged += OnSoundModeChanged;

            var btnTestSound = CreateButton("▶ בדוק התראה", 334, 36, 116, 30, AccentBlue);
            btnTestSound.Click += (s, e) => _app.TestAlertWithToast();

            var lblVol = new Label
            {
                Text = "עוצמה:",
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(14, 80)
            };

            _trkVolume = new TrackBar
            {
                Minimum = 0,
                Maximum = 100,
                TickFrequency = 10,
                SmallChange = 5,
                LargeChange = 10,
                Value = 80,
                BackColor = CardBg,
                AutoSize = false,
                Location = new Point(74, 72),
                Size = new Size(320, 34)
            };
            _trkVolume.ValueChanged += (s, e) =>
            {
                _lblVolumeVal.Text = _trkVolume.Value + "%";
                if (!_suppressEvents) _app.SetVolumeFromUi(_trkVolume.Value);
            };

            _lblVolumeVal = new Label
            {
                Text = "80%",
                ForeColor = TextPrimary,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(400, 78),
                Size = new Size(50, 22)
            };

            card2.Controls.Add(_cmbSound);
            card2.Controls.Add(btnTestSound);
            card2.Controls.Add(lblVol);
            card2.Controls.Add(_trkVolume);
            card2.Controls.Add(_lblVolumeVal);
            Controls.Add(card2);

            // CARD 3: Collapsible Custom Audio Library (starts collapsed, animates smoothly)
            _libraryCard = CreateCard(20, 500, 464, LibraryCollapsedHeight);

            var lblLibTitle = new Label
            {
                Text = "♪  ספריית קבצי השמע שלי",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(14, 10),
                Cursor = Cursors.Hand
            };
            lblLibTitle.Click += (s, e) => ToggleLibraryExpand();

            _lblLibraryCount = new Label
            {
                Text = "7 קבצים פעילים ברנדומלי",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(14, 32),
                Cursor = Cursors.Hand
            };
            _lblLibraryCount.Click += (s, e) => ToggleLibraryExpand();

            _btnToggleLibrary = CreateButton("▾ הרחב", 368, 13, 82, 30, NeutralBtn);
            _btnToggleLibrary.Click += (s, e) => ToggleLibraryExpand();

            _libraryBody = new Panel
            {
                Location = new Point(0, LibraryCollapsedHeight),
                Size = new Size(464, LibraryExpandedHeight - LibraryCollapsedHeight),
                BackColor = CardBg
            };
            _libraryBody.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                {
                    e.Graphics.DrawLine(pen, 12, 0, _libraryBody.Width - 12, 0);
                }
            };

            _lblDropHint = new Label
            {
                Text = "בטל ✓ או לחץ 'הסתר' כדי להוציא קובץ מהרנדומלי בלי למחוק",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(14, 10)
            };

            _lstSounds = new CheckedListBox
            {
                BackColor = InputBg,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Location = new Point(14, 34),
                Size = new Size(436, 124),
                IntegralHeight = false,
                CheckOnClick = false,
                AllowDrop = true
            };
            _lstSounds.DragEnter += OnFilesDragEnter;
            _lstSounds.DragDrop += OnFilesDragDrop;
            _lstSounds.SelectedIndexChanged += (s, e) => UpdateSoundButtonsState();
            _lstSounds.DoubleClick += (s, e) => PlaySelectedCustomSound();
            _lstSounds.ItemCheck += OnSoundItemCheck;

            var btnAdd = CreateButton("+ הוסף", 14, 168, 70, 30, AccentBlue);
            btnAdd.Click += OnAddFilesClick;

            _btnUseSingle = CreateButton("✓ קבוע", 90, 168, 74, 30, SuccessGreen);
            _btnUseSingle.Click += OnUseSelectedAsSingleClick;

            _btnToggleHide = CreateButton("הסתר", 170, 168, 78, 30, NeutralBtn);
            _btnToggleHide.Click += OnToggleHideSelectedClick;

            _btnPlaySelected = CreateButton("▶ השמע", 254, 168, 68, 30, NeutralBtn);
            _btnPlaySelected.Click += (s, e) => PlaySelectedCustomSound();

            _btnDeleteSelected = CreateButton("מחק", 328, 168, 56, 30, DangerRed);
            _btnDeleteSelected.Click += OnDeleteSelectedClick;

            var btnOpenFolder = CreateButton("תיקייה", 390, 168, 60, 30, NeutralBtn);
            btnOpenFolder.Click += OnOpenFolderClick;

            _libraryBody.Controls.Add(_lblDropHint);
            _libraryBody.Controls.Add(_lstSounds);
            _libraryBody.Controls.Add(btnAdd);
            _libraryBody.Controls.Add(_btnUseSingle);
            _libraryBody.Controls.Add(_btnToggleHide);
            _libraryBody.Controls.Add(_btnPlaySelected);
            _libraryBody.Controls.Add(_btnDeleteSelected);
            _libraryBody.Controls.Add(btnOpenFolder);

            _libraryCard.Controls.Add(lblLibTitle);
            _libraryCard.Controls.Add(_lblLibraryCount);
            _libraryCard.Controls.Add(_btnToggleLibrary);
            _libraryCard.Controls.Add(_libraryBody);
            Controls.Add(_libraryCard);

            // Footer
            _footerPanel = new Panel
            {
                Location = new Point(20, _libraryCard.Bottom + FooterTopOffset),
                Size = new Size(464, FooterHeight),
                BackColor = BgDark
            };

            _chkStartup = new CheckBox
            {
                Text = "הפעל אוטומטית עם Windows",
                Location = new Point(0, 10),
                Size = new Size(218, 24),
                ForeColor = TextMuted,
                BackColor = BgDark
            };
            _chkStartup.CheckedChanged += (s, e) => { if (!_suppressEvents) _app.SetStartupFromUi(_chkStartup.Checked); };

            var ver = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            var lblVersion = new Label
            {
                Text = string.Format("v{0}.{1}.{2}", ver.Major, ver.Minor, ver.Build),
                Font = new Font("Segoe UI", 8f),
                ForeColor = Color.FromArgb(115, 122, 134),
                AutoSize = true,
                Location = new Point(312, 14)
            };

            var btnClose = CreateButton("סגור לרקע", 364, 6, 100, 30, NeutralBtn);
            btnClose.Click += (s, e) => Hide();

            _footerPanel.Controls.Add(_chkStartup);
            _footerPanel.Controls.Add(lblVersion);
            _footerPanel.Controls.Add(btnClose);
            Controls.Add(_footerPanel);

            ClientSize = new Size(504, _footerPanel.Bottom + 8);

            _animTimer = new Timer { Interval = 16 };
            _animTimer.Tick += AnimTimer_Tick;

            FormClosing += OnFormClosing;
            HandleCreated += (s, e) => ApplyDarkTitleBar();
        }

        private Button CreatePauseChip(string text, int x, int minutes)
        {
            var btn = CreateButton(text, x, 0, 76, 26, InputBg);
            btn.Font = new Font("Segoe UI", 8.5f);
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = CardBorder;
            btn.Click += (s, e) => _app.MuteForMinutesFromUi(minutes);
            return btn;
        }

        private CheckBox AddMechanismRow(Panel parent, int y, string iconText, Color iconBg, string title, string subtitle)
        {
            var iconLbl = new Label
            {
                Text = iconText,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = iconBg,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(30, 30),
                Location = new Point(14, y + 4)
            };

            var titleLbl = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(54, y)
            };

            var subLbl = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(54, y + 20)
            };

            var chk = new CheckBox
            {
                Text = "",
                Location = new Point(428, y + 8),
                Size = new Size(20, 20),
                BackColor = CardBg
            };

            titleLbl.Cursor = Cursors.Hand;
            subLbl.Cursor = Cursors.Hand;
            titleLbl.Click += (s, e) => chk.Checked = !chk.Checked;
            subLbl.Click += (s, e) => chk.Checked = !chk.Checked;

            parent.Controls.Add(iconLbl);
            parent.Controls.Add(titleLbl);
            parent.Controls.Add(subLbl);
            parent.Controls.Add(chk);
            return chk;
        }

        private void ToggleLibraryExpand()
        {
            _libraryExpanded = !_libraryExpanded;
            _libraryTargetHeight = _libraryExpanded ? LibraryExpandedHeight : LibraryCollapsedHeight;
            _btnToggleLibrary.Text = _libraryExpanded ? "▴ כווץ" : "▾ הרחב";
            _animTimer.Start();
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            int diff = _libraryTargetHeight - _libraryCurrentHeight;
            if (Math.Abs(diff) <= 3)
            {
                _libraryCurrentHeight = _libraryTargetHeight;
                _animTimer.Stop();
            }
            else
            {
                int step = (int)Math.Ceiling(Math.Abs(diff) * 0.28);
                _libraryCurrentHeight += (diff > 0 ? step : -step);
            }

            SuspendLayout();
            _libraryCard.Height = _libraryCurrentHeight;
            _footerPanel.Top = _libraryCard.Bottom + FooterTopOffset;
            ClientSize = new Size(504, _footerPanel.Bottom + 8);
            ResumeLayout(true);
            _libraryCard.Invalidate();
        }

        private void OnMasterToggleClick(object sender, EventArgs e)
        {
            if (_mutedMinutesLeft > 0)
            {
                _app.CancelMuteFromUi();
                return;
            }
            _app.SetEnabledFromUi(!_masterEnabled);
        }

        private void ApplyDarkTitleBar()
        {
            try
            {
                int useDark = 1;
                DwmSetWindowAttribute(Handle, 20, ref useDark, sizeof(int));
            }
            catch { }
        }

        private static Panel CreateCard(int x, int y, int width, int height)
        {
            var panel = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = CardBg
            };
            panel.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
                }
            };
            return panel;
        }

        private static Label CreateSectionTitle(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                AutoSize = true,
                Location = new Point(x, y)
            };
        }

        private static Button CreateButton(string text, int x, int y, int width, int height, Color bg)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            if (bg == AccentBlue)
            {
                btn.FlatAppearance.MouseOverBackColor = AccentBlueHover;
            }
            return btn;
        }

        public void SyncFromApp(
            bool enabled,
            bool gibberishEnabled,
            bool altShiftEnabled,
            bool visualToastEnabled,
            bool startupEnabled,
            AlertSoundType soundType,
            string singleFileName,
            int volumePercent,
            int mutedMinutesLeft,
            string currentLangCode)
        {
            _suppressEvents = true;
            try
            {
                _masterEnabled = enabled;
                _mutedMinutesLeft = mutedMinutesLeft;
                _chkGibberish.Checked = gibberishEnabled;
                _chkAltShift.Checked = altShiftEnabled;
                _chkVisualToast.Checked = visualToastEnabled;
                _chkStartup.Checked = startupEnabled;

                int clampedVol = Math.Max(0, Math.Min(100, volumePercent));
                _trkVolume.Value = clampedVol;
                _lblVolumeVal.Text = clampedVol + "%";

                _currentSoundType = soundType;
                _currentSingleFile = singleFileName ?? "";

                UpdateHeroPowerVisuals();
                UpdateLangBadge(currentLangCode, enabled);
                RefreshSoundListAndDropdown();
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        public void UpdateMuteState(int mutedMinutesLeft)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => UpdateMuteState(mutedMinutesLeft)));
                return;
            }
            _mutedMinutesLeft = mutedMinutesLeft;
            UpdateHeroPowerVisuals();
        }

        private void UpdateHeroPowerVisuals()
        {
            if (_mutedMinutesLeft > 0)
            {
                _heroBorderColor = WarningAmber;
                _lblPowerIcon.Text = "⏱";
                _lblPowerIcon.BackColor = WarningAmber;
                _lblPowerTitle.Text = string.Format("מושהה זמנית ({0} דק')", _mutedMinutesLeft);
                _lblPowerSubtitle.Text = "ההתראות יחזרו לפעול אוטומטית כשהזמן יסתיים";
                _btnMasterToggle.Text = "מושהה";
                _btnMasterToggle.BackColor = WarningAmber;
                _pnlPauseChips.Visible = false;
                _btnResumeNow.Visible = true;
                _lblPauseStrip.Text = string.Format("נשארו {0} דקות להשהיה", _mutedMinutesLeft);
            }
            else if (_masterEnabled)
            {
                _heroBorderColor = SuccessGreen;
                _lblPowerIcon.Text = "✓";
                _lblPowerIcon.BackColor = SuccessGreen;
                _lblPowerTitle.Text = "הניטור פעיל";
                _lblPowerSubtitle.Text = "מאזין לשפת המקלדת ומתריע על הקלדה שגויה";
                _btnMasterToggle.Text = "פעיל  ●";
                _btnMasterToggle.BackColor = SuccessGreen;
                _pnlPauseChips.Visible = true;
                _btnResumeNow.Visible = false;
                _lblPauseStrip.Text = "השהה זמנית:";
            }
            else
            {
                _heroBorderColor = CardBorder;
                _lblPowerIcon.Text = "⏸";
                _lblPowerIcon.BackColor = Color.FromArgb(95, 95, 105);
                _lblPowerTitle.Text = "הניטור כבוי";
                _lblPowerSubtitle.Text = "לחץ על הכפתור כדי להפעיל מחדש את ההתראות";
                _btnMasterToggle.Text = "כבוי  ○";
                _btnMasterToggle.BackColor = Color.FromArgb(95, 95, 105);
                _pnlPauseChips.Visible = false;
                _btnResumeNow.Visible = false;
                _lblPauseStrip.Text = "הניטור כבוי ידנית";
            }
            _heroCard.Invalidate();
        }

        public void UpdateLangBadge(string code, bool enabled)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => UpdateLangBadge(code, enabled)));
                return;
            }

            if (!enabled)
            {
                _langBadge.Text = "כבוי";
                _langBadge.BackColor = Color.FromArgb(100, 100, 108);
            }
            else if (_mutedMinutesLeft > 0)
            {
                _langBadge.Text = string.Format("מושהה ({0} דק')", _mutedMinutesLeft);
                _langBadge.BackColor = WarningAmber;
            }
            else if (code == "HE")
            {
                _langBadge.Text = "עברית (HE)";
                _langBadge.BackColor = Color.FromArgb(24, 119, 242);
            }
            else if (code == "EN")
            {
                _langBadge.Text = "English (EN)";
                _langBadge.BackColor = Color.FromArgb(30, 142, 62);
            }
            else
            {
                _langBadge.Text = code;
                _langBadge.BackColor = Color.FromArgb(100, 80, 180);
            }
        }

        public void RefreshSoundListAndDropdown()
        {
            string prevSelected = GetSelectedSoundPath();
            _soundFilePaths = SoundEngine.GetCustomSoundFiles();
            int activeCount = SoundEngine.GetActiveRandomSoundFiles().Length;
            int hiddenCount = _soundFilePaths.Length - activeCount;

            bool prevSuppress = _suppressEvents;
            _suppressEvents = true;
            try
            {
                _cmbSound.BeginUpdate();
                _cmbSound.Items.Clear();
                _cmbSound.Items.Add("צליל כפול עדין (מומלץ)");
                _cmbSound.Items.Add("צליל שגיאה של Windows");
                _cmbSound.Items.Add("ביפ קצר וחד");
                _cmbSound.Items.Add(activeCount > 0
                    ? string.Format("רנדומלי מהקבצים הפעילים ({0} פעילים)", activeCount)
                    : "רנדומלי מהקבצים הפעילים (אין פעילים)");

                int selectedComboIdx = (int)_currentSoundType;
                if (_currentSoundType == AlertSoundType.CustomSingle)
                {
                    selectedComboIdx = activeCount > 0 ? 3 : 0;
                }

                for (int i = 0; i < _soundFilePaths.Length; i++)
                {
                    string name = Path.GetFileName(_soundFilePaths[i]);
                    _cmbSound.Items.Add("♪ קבוע: " + name);
                    if (_currentSoundType == AlertSoundType.CustomSingle &&
                        string.Equals(name, _currentSingleFile, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedComboIdx = 4 + i;
                    }
                }

                if (selectedComboIdx >= 0 && selectedComboIdx < _cmbSound.Items.Count)
                {
                    _cmbSound.SelectedIndex = selectedComboIdx;
                }
                _cmbSound.EndUpdate();

                _lstSounds.BeginUpdate();
                _lstSounds.Items.Clear();
                int restoreIndex = -1;
                for (int i = 0; i < _soundFilePaths.Length; i++)
                {
                    string name = Path.GetFileName(_soundFilePaths[i]);
                    bool isDisabled = SoundEngine.IsSoundDisabled(name);
                    bool isActiveSingle = (_currentSoundType == AlertSoundType.CustomSingle &&
                        string.Equals(name, _currentSingleFile, StringComparison.OrdinalIgnoreCase));

                    string label = name;
                    if (isActiveSingle) label = "★ " + name + "  (קבוע פעיל)";
                    else if (isDisabled) label = name + "  (מוסתר מהרנדומלי)";

                    _lstSounds.Items.Add(label, !isDisabled);
                    if (prevSelected != null && string.Equals(_soundFilePaths[i], prevSelected, StringComparison.OrdinalIgnoreCase))
                    {
                        restoreIndex = i;
                    }
                }
                if (restoreIndex >= 0)
                {
                    _lstSounds.SelectedIndex = restoreIndex;
                }
                _lstSounds.EndUpdate();
            }
            finally
            {
                _suppressEvents = prevSuppress;
            }

            _lblLibraryCount.Text = hiddenCount > 0
                ? string.Format("{0} פעילים ברנדומלי, {1} מוסתרים", activeCount, hiddenCount)
                : string.Format("{0} קבצים פעילים ברנדומלי", activeCount);

            _lblDropHint.Text = _soundFilePaths.Length == 0
                ? "אין עדיין קבצים — גרור לכאן MP3 / WAV או לחץ '+ הוסף'"
                : "בטל ✓ או לחץ 'הסתר' כדי להוציא קובץ מהרנדומלי בלי למחוק (לחיצה כפולה להשמעה)";

            UpdateSoundButtonsState();
        }

        private string GetSelectedSoundPath()
        {
            int idx = _lstSounds.SelectedIndex;
            if (idx >= 0 && idx < _soundFilePaths.Length)
            {
                return _soundFilePaths[idx];
            }
            return null;
        }

        private void UpdateSoundButtonsState()
        {
            int idx = _lstSounds.SelectedIndex;
            bool hasSelection = (idx >= 0 && idx < _soundFilePaths.Length);
            _btnUseSingle.Enabled = hasSelection;
            _btnToggleHide.Enabled = hasSelection;
            _btnPlaySelected.Enabled = hasSelection;
            _btnDeleteSelected.Enabled = hasSelection;

            if (hasSelection)
            {
                string name = Path.GetFileName(_soundFilePaths[idx]);
                _btnToggleHide.Text = SoundEngine.IsSoundDisabled(name) ? "הצג" : "הסתר";
            }
            else
            {
                _btnToggleHide.Text = "הסתר";
            }
        }

        private void OnSoundItemCheck(object sender, ItemCheckEventArgs e)
        {
            if (_suppressEvents) return;
            if (e.Index < 0 || e.Index >= _soundFilePaths.Length) return;

            string name = Path.GetFileName(_soundFilePaths[e.Index]);
            bool willBeDisabled = (e.NewValue != CheckState.Checked);
            SoundEngine.SetSoundDisabled(name, willBeDisabled);

            BeginInvoke(new Action(() =>
            {
                RefreshSoundListAndDropdown();
                _app.NotifySoundFilesChanged();
            }));
        }

        private void OnToggleHideSelectedClick(object sender, EventArgs e)
        {
            string path = GetSelectedSoundPath();
            if (path == null) return;
            string name = Path.GetFileName(path);
            bool currentlyDisabled = SoundEngine.IsSoundDisabled(name);
            SoundEngine.SetSoundDisabled(name, !currentlyDisabled);
            RefreshSoundListAndDropdown();
            _app.NotifySoundFilesChanged();
        }

        private void OnSoundModeChanged(object sender, EventArgs e)
        {
            if (_suppressEvents) return;
            int idx = _cmbSound.SelectedIndex;
            if (idx < 0) return;

            if (idx <= 2)
            {
                _currentSoundType = (AlertSoundType)idx;
                _app.SetSoundFromUi(_currentSoundType, "", true);
                RefreshSoundListAndDropdown();
                return;
            }

            if (idx == 3)
            {
                _currentSoundType = AlertSoundType.CustomRandom;
                if (_soundFilePaths.Length == 0)
                {
                    _app.SetSoundFromUi(AlertSoundType.CustomRandom, "", false);
                    OnAddFilesClick(this, EventArgs.Empty);
                    return;
                }
                _app.SetSoundFromUi(AlertSoundType.CustomRandom, "", true);
                RefreshSoundListAndDropdown();
                return;
            }

            int fileIdx = idx - 4;
            if (fileIdx >= 0 && fileIdx < _soundFilePaths.Length)
            {
                _currentSoundType = AlertSoundType.CustomSingle;
                _currentSingleFile = Path.GetFileName(_soundFilePaths[fileIdx]);
                _app.SetSoundFromUi(AlertSoundType.CustomSingle, _currentSingleFile, true);
                RefreshSoundListAndDropdown();
            }
        }

        private void OnUseSelectedAsSingleClick(object sender, EventArgs e)
        {
            string path = GetSelectedSoundPath();
            if (path == null) return;
            _currentSoundType = AlertSoundType.CustomSingle;
            _currentSingleFile = Path.GetFileName(path);
            _app.SetSoundFromUi(AlertSoundType.CustomSingle, _currentSingleFile, true);
            RefreshSoundListAndDropdown();
        }

        private void OnAddFilesClick(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "בחר קבצי שמע להתראה";
                dlg.Filter = "קבצי שמע (*.mp3;*.wav;*.m4a;*.wma)|*.mp3;*.wav;*.m4a;*.wma|כל הקבצים (*.*)|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.FileNames.Length > 0)
                {
                    ImportSoundFiles(dlg.FileNames);
                }
            }
        }

        private void OnFilesDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void OnFilesDragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (dropped == null || dropped.Length == 0) return;

            var valid = new List<string>();
            for (int i = 0; i < dropped.Length; i++)
            {
                string ext = Path.GetExtension(dropped[i]);
                if (string.Equals(ext, ".mp3", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".wav", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".m4a", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ext, ".wma", StringComparison.OrdinalIgnoreCase))
                {
                    valid.Add(dropped[i]);
                }
            }

            if (valid.Count > 0)
            {
                ImportSoundFiles(valid.ToArray());
            }
        }

        private void ImportSoundFiles(string[] files)
        {
            int added = SoundEngine.AddCustomSoundFiles(files);
            if (added > 0)
            {
                if (!_libraryExpanded) ToggleLibraryExpand();
                if (files.Length == 1)
                {
                    _currentSoundType = AlertSoundType.CustomSingle;
                    _currentSingleFile = Path.GetFileName(files[0]);
                    _app.SetSoundFromUi(AlertSoundType.CustomSingle, _currentSingleFile, true);
                }
                else
                {
                    _currentSoundType = AlertSoundType.CustomRandom;
                    _currentSingleFile = "";
                    _app.SetSoundFromUi(AlertSoundType.CustomRandom, "", true);
                }
                RefreshSoundListAndDropdown();
            }
        }

        private void PlaySelectedCustomSound()
        {
            string path = GetSelectedSoundPath();
            if (path != null)
            {
                SoundEngine.PlaySpecificFile(path);
            }
        }

        private void OnDeleteSelectedClick(object sender, EventArgs e)
        {
            string path = GetSelectedSoundPath();
            if (path == null) return;

            if (SoundEngine.DeleteCustomSoundFile(path))
            {
                RefreshSoundListAndDropdown();
                _app.NotifySoundFilesChanged();
            }
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            try
            {
                string dir = SoundEngine.CustomSoundsFolder;
                if (Directory.Exists(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
                }
            }
            catch { }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _animTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
