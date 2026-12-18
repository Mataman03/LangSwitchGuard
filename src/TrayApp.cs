using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using WinFormsTimer = System.Windows.Forms.Timer;

namespace LangSwitchGuard
{
    public sealed class TrayApp : ApplicationContext
    {
        private const string AppName = "LangSwitchGuard";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SettingsRegPath = @"Software\LangSwitchGuard";

        private readonly NotifyIcon _trayIcon;
        private readonly KeyboardMonitor _monitor;
        private readonly WinFormsTimer _uiRefreshTimer;
        private readonly EventWaitHandle _showEvent;
        private readonly Control _uiInvoker;
        private volatile bool _exiting;

        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _enabledItem;
        private readonly ToolStripMenuItem _gibberishItem;
        private readonly ToolStripMenuItem _altShiftItem;
        private readonly ToolStripMenuItem _visualToastItem;
        private readonly ToolStripMenuItem _muteMenu;
        private readonly ToolStripMenuItem _unmuteItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _soundSoftItem;
        private readonly ToolStripMenuItem _soundWinItem;
        private readonly ToolStripMenuItem _soundBuzzItem;
        private readonly ToolStripMenuItem _soundCustomItem;

        private AlertSoundType _soundType;
        private string _customSingleFile = "";
        private int _volumePercent = 80;
        private bool _gibberishEnabled = true;
        private bool _altShiftEnabled = true;
        private bool _visualToastEnabled = true;
        private DateTime? _mutedUntil;
        private int _lastMutedMinutes = -1;
        private string _lastIconCode = "";
        private bool _lastIconEnabled = true;
        private Icon _currentIcon;
        private SettingsForm _settingsForm;
        private ToastForm _toastForm;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public TrayApp(bool startMinimized, EventWaitHandle showEvent)
        {
            _showEvent = showEvent;
            _uiInvoker = new Control();
            IntPtr invokerHandle = _uiInvoker.Handle; // Force handle creation on UI thread
            if (invokerHandle == IntPtr.Zero) { }

            SoundEngine.EnsureDefaultSoundsInstalled();
            LoadSettings();

            _monitor = new KeyboardMonitor();
            _monitor.Enabled = true;
            _monitor.GibberishAlertEnabled = _gibberishEnabled;
            _monitor.AltShiftAlertEnabled = _altShiftEnabled;
            _monitor.SwitchFailed += OnSwitchFailed;
            _monitor.LayoutChanged += _ => RefreshIndicator();

            var menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;

            _statusItem = new ToolStripMenuItem("שפה נוכחית: ...") { Enabled = false };
            _enabledItem = new ToolStripMenuItem("פעיל", null, OnToggleEnabled) { Checked = true };
            _gibberishItem = new ToolStripMenuItem("זיהוי ג'יבריש אוטומטי (עברית/אנגלית)", null, OnToggleGibberish) { Checked = _gibberishEnabled };
            _altShiftItem = new ToolStripMenuItem("התראה על כשל ב-Alt+Shift", null, OnToggleAltShift) { Checked = _altShiftEnabled };
            _visualToastItem = new ToolStripMenuItem("חיווי ויזואלי עדין ליד השעון", null, OnToggleVisualToast) { Checked = _visualToastEnabled };

            _muteMenu = new ToolStripMenuItem("השהה זמנית");
            var mute15Item = new ToolStripMenuItem("השהה ל-15 דקות", null, (s, e) => MuteForMinutes(15));
            var mute30Item = new ToolStripMenuItem("השהה ל-30 דקות", null, (s, e) => MuteForMinutes(30));
            var mute60Item = new ToolStripMenuItem("השהה לשעה", null, (s, e) => MuteForMinutes(60));
            var mute120Item = new ToolStripMenuItem("השהה לשעתיים", null, (s, e) => MuteForMinutes(120));
            _unmuteItem = new ToolStripMenuItem("חדש ניטור עכשיו", null, (s, e) => CancelMute()) { Enabled = false };
            _muteMenu.DropDownOpening += (s, e) => UpdateMuteMenuText();
            _muteMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                mute15Item,
                mute30Item,
                mute60Item,
                mute120Item,
                new ToolStripSeparator(),
                _unmuteItem
            });

            var soundMenu = new ToolStripMenuItem("צליל התראה");
            _soundSoftItem = new ToolStripMenuItem("צליל כפול עדין (מומלץ)", null, (s, e) => SetSound(AlertSoundType.SoftDoubleTone));
            _soundWinItem = new ToolStripMenuItem("צליל שגיאה של Windows", null, (s, e) => SetSound(AlertSoundType.WindowsError));
            _soundBuzzItem = new ToolStripMenuItem("ביפ קצר וחד", null, (s, e) => SetSound(AlertSoundType.ShortLowBuzz));
            _soundCustomItem = new ToolStripMenuItem("קבצי שמע מותאמים (רנדומלי)", null, OnSelectCustomRandom);
            var addSoundsItem = new ToolStripMenuItem("הוסף קבצי שמע (MP3 / WAV)...", null, OnAddCustomSounds);
            var openSoundsFolderItem = new ToolStripMenuItem("פתח תיקיית קבצי שמע", null, OnOpenSoundsFolder);
            var testSoundItem = new ToolStripMenuItem("בדוק צליל עכשיו", null, (s, e) => SoundEngine.Play(_soundType, _customSingleFile));
            soundMenu.DropDownOpening += (s, e) => UpdateSoundChecks();
            soundMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _soundSoftItem,
                _soundWinItem,
                _soundBuzzItem,
                _soundCustomItem,
                new ToolStripSeparator(),
                addSoundsItem,
                openSoundsFolderItem,
                new ToolStripSeparator(),
                testSoundItem
            });

            _startupItem = new ToolStripMenuItem("הפעל אוטומטית עם Windows", null, OnToggleStartup)
            {
                Checked = IsStartupEnabled()
            };

            var exitItem = new ToolStripMenuItem("יציאה", null, OnExit);

            var openSettingsItem = new ToolStripMenuItem("הגדרות וקבצי שמע...", null, (s, e) => ShowSettingsWindow());
            openSettingsItem.Font = new Font(openSettingsItem.Font, FontStyle.Bold);

            menu.Items.AddRange(new ToolStripItem[]
            {
                openSettingsItem,
                _statusItem,
                new ToolStripSeparator(),
                _enabledItem,
                _gibberishItem,
                _altShiftItem,
                _visualToastItem,
                new ToolStripSeparator(),
                soundMenu,
                _muteMenu,
                _startupItem,
                new ToolStripSeparator(),
                exitItem
            });

            _trayIcon = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Visible = true,
                Text = "LangSwitchGuard - התראה על כשל בהחלפת שפה"
            };
            _trayIcon.DoubleClick += (s, e) => ShowSettingsWindow();

            UpdateSoundChecks();
            RefreshIndicator();

            _uiRefreshTimer = new WinFormsTimer { Interval = 600 };
            _uiRefreshTimer.Tick += (s, e) => RefreshIndicator();
            _uiRefreshTimer.Start();

            _monitor.Start();
            StartWakeListener();

            if (!startMinimized)
            {
                ShowSettingsWindow();
            }
        }

        private void StartWakeListener()
        {
            if (_showEvent == null) return;
            var t = new Thread(() =>
            {
                while (!_exiting)
                {
                    try
                    {
                        if (_showEvent.WaitOne(500) && !_exiting)
                        {
                            _uiInvoker.BeginInvoke(new Action(ShowSettingsWindow));
                        }
                    }
                    catch
                    {
                        break;
                    }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        public void ShowSettingsWindow()
        {
            if (_settingsForm == null || _settingsForm.IsDisposed)
            {
                _settingsForm = new SettingsForm(this);
            }
            SyncSettingsWindow();
            if (!_settingsForm.Visible)
            {
                _settingsForm.Show();
            }
            if (_settingsForm.WindowState == FormWindowState.Minimized)
            {
                _settingsForm.WindowState = FormWindowState.Normal;
            }
            _settingsForm.Activate();
        }

        private int GetMutedMinutesLeft()
        {
            if (!_mutedUntil.HasValue) return 0;
            TimeSpan rem = _mutedUntil.Value - DateTime.Now;
            if (rem.TotalSeconds <= 0)
            {
                _mutedUntil = null;
                return 0;
            }
            return (int)Math.Ceiling(rem.TotalMinutes);
        }

        private void MuteForMinutes(int minutes)
        {
            _mutedUntil = DateTime.Now.AddMinutes(minutes);
            _monitor.Paused = true;
            UpdateMuteMenuText();
            RefreshIndicator();
            SyncSettingsWindow();
        }

        private void CancelMute()
        {
            _mutedUntil = null;
            _monitor.Paused = false;
            UpdateMuteMenuText();
            RefreshIndicator();
            SyncSettingsWindow();
        }

        private void UpdateMuteMenuText()
        {
            int mins = GetMutedMinutesLeft();
            if (mins > 0)
            {
                _muteMenu.Text = string.Format("מושתק (נשארו {0} דק')", mins);
                _unmuteItem.Enabled = true;
                _unmuteItem.Text = string.Format("בטל השתקה ({0} דק')", mins);
            }
            else
            {
                _muteMenu.Text = "השתק זמנית (מצב פגישה)";
                _unmuteItem.Enabled = false;
                _unmuteItem.Text = "בטל השתקה";
            }
        }

        private void SyncSettingsWindow()
        {
            if (_settingsForm == null || _settingsForm.IsDisposed) return;
            _settingsForm.SyncFromApp(
                _monitor.Enabled,
                _gibberishEnabled,
                _altShiftEnabled,
                _visualToastEnabled,
                IsStartupEnabled(),
                _soundType,
                _customSingleFile,
                _volumePercent,
                GetMutedMinutesLeft(),
                string.IsNullOrEmpty(_lastIconCode) ? "HE" : _lastIconCode);
        }

        public void SetVisualToastFromUi(bool enabled)
        {
            _visualToastEnabled = enabled;
            _visualToastItem.Checked = enabled;
            SaveSettings();
        }

        public void SetVolumeFromUi(int volumePercent)
        {
            _volumePercent = Math.Max(0, Math.Min(100, volumePercent));
            SoundEngine.VolumePercent = _volumePercent;
            SaveSettings();
        }

        public void MuteForMinutesFromUi(int minutes)
        {
            MuteForMinutes(minutes);
        }

        public void CancelMuteFromUi()
        {
            CancelMute();
        }

        public void TestAlertWithToast()
        {
            SoundEngine.Play(_soundType, _customSingleFile);
            if (_visualToastEnabled)
            {
                ShowVisualToast();
            }
        }

        public void SetEnabledFromUi(bool enabled)
        {
            _monitor.Enabled = enabled;
            _enabledItem.Checked = enabled;
            RefreshIndicator();
            SyncSettingsWindow();
        }

        public void SetGibberishFromUi(bool enabled)
        {
            _gibberishEnabled = enabled;
            _monitor.GibberishAlertEnabled = enabled;
            _gibberishItem.Checked = enabled;
            SaveSettings();
        }

        public void SetAltShiftFromUi(bool enabled)
        {
            _altShiftEnabled = enabled;
            _monitor.AltShiftAlertEnabled = enabled;
            _altShiftItem.Checked = enabled;
            SaveSettings();
        }

        public void SetStartupFromUi(bool enabled)
        {
            SetStartupEnabled(enabled);
            _startupItem.Checked = IsStartupEnabled();
        }

        public void SetSoundFromUi(AlertSoundType type, string singleFileName, bool playPreview)
        {
            _soundType = type;
            if (singleFileName != null) _customSingleFile = singleFileName;
            SaveSettings();
            UpdateSoundChecks();
            if (playPreview)
            {
                SoundEngine.Play(_soundType, _customSingleFile);
            }
        }

        public void TestCurrentSound()
        {
            SoundEngine.Play(_soundType, _customSingleFile);
        }

        public void NotifySoundFilesChanged()
        {
            UpdateSoundChecks();
        }

        private void OnSwitchFailed()
        {
            if (GetMutedMinutesLeft() > 0)
            {
                return;
            }

            SoundEngine.Play(_soundType, _customSingleFile);

            if (_visualToastEnabled)
            {
                ShowVisualToast();
            }
        }

        private void ShowVisualToast()
        {
            try
            {
                if (_toastForm == null || _toastForm.IsDisposed)
                {
                    _toastForm = new ToastForm();
                }
                string code = KeyboardMonitor.GetShortLanguageCode(KeyboardMonitor.GetActiveKeyboardLayout());
                _toastForm.ShowLanguageAlert(code);
            }
            catch { }
        }

        private void OnToggleVisualToast(object sender, EventArgs e)
        {
            _visualToastEnabled = !_visualToastEnabled;
            _visualToastItem.Checked = _visualToastEnabled;
            SaveSettings();
            SyncSettingsWindow();
        }

        private void OnToggleEnabled(object sender, EventArgs e)
        {
            _monitor.Enabled = !_monitor.Enabled;
            _enabledItem.Checked = _monitor.Enabled;
            RefreshIndicator();
            SyncSettingsWindow();
        }

        private void OnToggleGibberish(object sender, EventArgs e)
        {
            _gibberishEnabled = !_gibberishEnabled;
            _monitor.GibberishAlertEnabled = _gibberishEnabled;
            _gibberishItem.Checked = _gibberishEnabled;
            SaveSettings();
            SyncSettingsWindow();
        }

        private void OnToggleAltShift(object sender, EventArgs e)
        {
            _altShiftEnabled = !_altShiftEnabled;
            _monitor.AltShiftAlertEnabled = _altShiftEnabled;
            _altShiftItem.Checked = _altShiftEnabled;
            SaveSettings();
            SyncSettingsWindow();
        }

        private void SetSound(AlertSoundType type)
        {
            _soundType = type;
            SaveSettings();
            UpdateSoundChecks();
            SyncSettingsWindow();
            SoundEngine.Play(_soundType, _customSingleFile);
        }

        private void UpdateSoundChecks()
        {
            _soundSoftItem.Checked = (_soundType == AlertSoundType.SoftDoubleTone);
            _soundWinItem.Checked = (_soundType == AlertSoundType.WindowsError);
            _soundBuzzItem.Checked = (_soundType == AlertSoundType.ShortLowBuzz);
            _soundCustomItem.Checked = (_soundType == AlertSoundType.CustomRandom);

            int activeCount = SoundEngine.GetActiveRandomSoundFiles().Length;
            _soundCustomItem.Text = activeCount > 0
                ? string.Format("קבצי שמע מותאמים (רנדומלי - {0} פעילים)", activeCount)
                : "קבצי שמע מותאמים (רנדומלי - אין פעילים)";
        }

        private void OnSelectCustomRandom(object sender, EventArgs e)
        {
            if (SoundEngine.GetCustomSoundFiles().Length == 0)
            {
                OnAddCustomSounds(sender, e);
                return;
            }
            SetSound(AlertSoundType.CustomRandom);
        }

        private void OnAddCustomSounds(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "בחר קבצי שמע להתראה רנדומלית";
                dlg.Filter = "קבצי שמע (*.mp3;*.wav;*.m4a;*.wma)|*.mp3;*.wav;*.m4a;*.wma|כל הקבצים (*.*)|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog() == DialogResult.OK && dlg.FileNames.Length > 0)
                {
                    int added = SoundEngine.AddCustomSoundFiles(dlg.FileNames);
                    if (added > 0)
                    {
                        SetSound(AlertSoundType.CustomRandom);
                    }
                }
            }
        }

        private void OnOpenSoundsFolder(object sender, EventArgs e)
        {
            try
            {
                string dir = SoundEngine.CustomSoundsFolder;
                if (System.IO.Directory.Exists(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true });
                }
            }
            catch { }
        }

        private void OnToggleStartup(object sender, EventArgs e)
        {
            bool target = !_startupItem.Checked;
            SetStartupEnabled(target);
            _startupItem.Checked = IsStartupEnabled();
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegPath, false))
                {
                    return key != null && key.GetValue(AppName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --minimized");
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "לא ניתן היה לעדכן הפעלה אוטומטית:\n" + ex.Message,
                    AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void LoadSettings()
        {
            _soundType = SoundEngine.GetActiveRandomSoundFiles().Length > 0
                ? AlertSoundType.CustomRandom
                : AlertSoundType.SoftDoubleTone;
            _customSingleFile = "";
            _volumePercent = 80;
            _gibberishEnabled = true;
            _altShiftEnabled = true;
            _visualToastEnabled = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SoundType");
                        if (val is int)
                        {
                            int intVal = (int)val;
                            if (Enum.IsDefined(typeof(AlertSoundType), intVal))
                            {
                                _soundType = (AlertSoundType)intVal;
                            }
                        }

                        object singleVal = key.GetValue("CustomSingleFile");
                        if (singleVal is string) _customSingleFile = (string)singleVal;

                        object volVal = key.GetValue("VolumePercent");
                        if (volVal is int) _volumePercent = Math.Max(0, Math.Min(100, (int)volVal));

                        object gibVal = key.GetValue("GibberishEnabled");
                        if (gibVal is int) _gibberishEnabled = ((int)gibVal) != 0;

                        object altVal = key.GetValue("AltShiftEnabled");
                        if (altVal is int) _altShiftEnabled = ((int)altVal) != 0;

                        object toastVal = key.GetValue("VisualToastEnabled");
                        if (toastVal is int) _visualToastEnabled = ((int)toastVal) != 0;
                    }
                }
            }
            catch { }
            SoundEngine.VolumePercent = _volumePercent;
        }

        private void SaveSettings()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue("SoundType", (int)_soundType, RegistryValueKind.DWord);
                        key.SetValue("CustomSingleFile", _customSingleFile ?? "", RegistryValueKind.String);
                        key.SetValue("VolumePercent", _volumePercent, RegistryValueKind.DWord);
                        key.SetValue("GibberishEnabled", _gibberishEnabled ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue("AltShiftEnabled", _altShiftEnabled ? 1 : 0, RegistryValueKind.DWord);
                        key.SetValue("VisualToastEnabled", _visualToastEnabled ? 1 : 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private void RefreshIndicator()
        {
            IntPtr hkl = KeyboardMonitor.GetActiveKeyboardLayout();
            string code = KeyboardMonitor.GetShortLanguageCode(hkl);
            string display = KeyboardMonitor.GetDisplayLanguageName(hkl);

            _statusItem.Text = "שפה נוכחית: " + display;

            int mutedMins = GetMutedMinutesLeft();
            _monitor.Paused = (mutedMins > 0);
            if (mutedMins != _lastMutedMinutes)
            {
                _lastMutedMinutes = mutedMins;
                UpdateMuteMenuText();
                if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
                {
                    _settingsForm.UpdateMuteState(mutedMins);
                }
            }

            string stateText = !_monitor.Enabled ? "מושהה" : (mutedMins > 0 ? string.Format("מושתק ({0} דק')", mutedMins) : "פעיל");
            string tooltip = string.Format("LangSwitchGuard ({0}) - {1}", stateText, code);
            if (tooltip.Length > 63) tooltip = tooltip.Substring(0, 63);
            _trayIcon.Text = tooltip;

            if (code != _lastIconCode || _monitor.Enabled != _lastIconEnabled)
            {
                _lastIconCode = code;
                _lastIconEnabled = _monitor.Enabled;
                UpdateTrayIcon(code, _monitor.Enabled);
                if (_settingsForm != null && !_settingsForm.IsDisposed && _settingsForm.Visible)
                {
                    _settingsForm.UpdateLangBadge(code, _monitor.Enabled);
                }
            }
        }

        private void UpdateTrayIcon(string code, bool enabled)
        {
            Color bgColor;
            if (!enabled)
            {
                bgColor = Color.FromArgb(110, 110, 115);
            }
            else if (code == "HE")
            {
                bgColor = Color.FromArgb(24, 119, 242);
            }
            else if (code == "EN")
            {
                bgColor = Color.FromArgb(30, 142, 62);
            }
            else
            {
                bgColor = Color.FromArgb(100, 80, 180);
            }

            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (var path = CreateRoundedRect(new Rectangle(1, 1, 30, 30), 7))
                using (var brush = new SolidBrush(bgColor))
                {
                    g.FillPath(brush, path);
                }

                string label = code.Length > 2 ? code.Substring(0, 2) : code;
                using (var font = new Font("Segoe UI", 12f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(label, font, Brushes.White, new RectangleF(0, 1, 32, 31), sf);
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon newIcon = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);

                Icon oldIcon = _currentIcon;
                _currentIcon = newIcon;
                _trayIcon.Icon = _currentIcon;
                if (oldIcon != null) oldIcon.Dispose();
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void OnExit(object sender, EventArgs e)
        {
            _exiting = true;
            _uiRefreshTimer.Stop();
            _monitor.Dispose();
            SoundEngine.StopCustomPlayback();
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
                _settingsForm.Dispose();
            }
            if (_toastForm != null && !_toastForm.IsDisposed)
            {
                _toastForm.Close();
                _toastForm.Dispose();
            }
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            if (_currentIcon != null) _currentIcon.Dispose();
            _uiInvoker.Dispose();
            ExitThread();
        }
    }
}
