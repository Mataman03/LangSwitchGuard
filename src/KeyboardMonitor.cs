using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace LangSwitchGuard
{
    public sealed class KeyboardMonitor : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        private const int VK_BACK = 0x08;
        private const int VK_RETURN = 0x0D;
        private const int VK_SPACE = 0x20;
        private const int VK_LSHIFT = 0xA0;
        private const int VK_RSHIFT = 0xA1;
        private const int VK_LCONTROL = 0xA2;
        private const int VK_RCONTROL = 0xA3;
        private const int VK_LMENU = 0xA4;
        private const int VK_RMENU = 0xA5;
        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;

        private const int MaxHoldDurationMs = 1500;
        private const int NearMissGapMs = 160;
        private const int MaxSoloTapDurationMs = 350;
        private const int EarlyTypingMaxComboAgeMs = 250;
        private const int TypingWatchWindowMs = 2500;
        private const int EarlyTypingFollowupWindowMs = 600;
        private const int SettleDelayMs = 90;
        private const int AlertCooldownMs = 1200;
        private const int BufferInactivityTimeoutMs = 3000;
        private const int GWL_STYLE = -16;
        private const int ES_PASSWORD = 0x0020;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hWndParent, IntPtr hWndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        private readonly LowLevelKeyboardProc _proc;
        private IntPtr _hookId = IntPtr.Zero;

        private bool _lAltDown, _rAltDown;
        private bool _lShiftDown, _rShiftDown;
        private bool _lCtrlDown, _rCtrlDown;
        private bool _lWinDown, _rWinDown;

        private bool _comboArmed;
        private bool _comboDirty;
        private int _gestureStartTick;
        private int _comboArmedTick;
        private IntPtr _layoutBefore;
        private IntPtr _fgBefore;
        private int _firstSoloMod;

        private int _lastSoloMod;
        private int _lastSoloUpTick;
        private IntPtr _lastSoloLayoutBefore;
        private IntPtr _lastSoloFgBefore;

        private bool _watchActive;
        private int _watchArmedTick;
        private int _watchExpiresTick;
        private IntPtr _watchLayoutBefore;
        private IntPtr _watchFgBefore;

        private readonly Timer _settleTimer;
        private readonly Timer _bufferClearTimer;
        private IntPtr _pendingLayoutBefore;
        private IntPtr _pendingFgBefore;

        private readonly List<int> _wordVks = new List<int>(32);
        private bool _wordPoisoned;
        private bool _wordAlerted;
        private IntPtr _wordFg;

        private int _lastAlertTick;
        private bool _enabled = true;
        private bool _paused;

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                _enabled = value;
                if (!value) ResetWordBuffer();
            }
        }

        public bool Paused
        {
            get { return _paused; }
            set
            {
                _paused = value;
                if (value) ResetWordBuffer();
            }
        }

        public bool AltShiftAlertEnabled { get; set; }
        public bool GibberishAlertEnabled { get; set; }

        public event Action SwitchFailed;
        public event Action<IntPtr> LayoutChanged;

        public KeyboardMonitor()
        {
            _enabled = true;
            AltShiftAlertEnabled = true;
            GibberishAlertEnabled = true;
            _lastAlertTick = unchecked(Environment.TickCount - AlertCooldownMs);

            _proc = HookCallback;
            _settleTimer = new Timer();
            _settleTimer.Interval = SettleDelayMs;
            _settleTimer.Tick += SettleTimer_Tick;

            _bufferClearTimer = new Timer();
            _bufferClearTimer.Interval = BufferInactivityTimeoutMs;
            _bufferClearTimer.Tick += (s, e) =>
            {
                _bufferClearTimer.Stop();
                ResetWordBuffer();
            };
        }

        public void Start()
        {
            if (_hookId != IntPtr.Zero) return;
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        public void Stop()
        {
            _settleTimer.Stop();
            _watchActive = false;
            ResetWordBuffer();
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        public static IntPtr GetActiveKeyboardLayout()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return GetKeyboardLayout(0);

            var guiInfo = new GUITHREADINFO();
            guiInfo.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
            uint fgPid;
            uint fgThread = GetWindowThreadProcessId(fg, out fgPid);

            if (GetGUIThreadInfo(fgThread, ref guiInfo) && guiInfo.hwndFocus != IntPtr.Zero)
            {
                uint focusPid;
                uint focusThread = GetWindowThreadProcessId(guiInfo.hwndFocus, out focusPid);
                if (focusThread != 0)
                {
                    IntPtr hkl = GetKeyboardLayout(focusThread);
                    if (hkl != IntPtr.Zero) return hkl;
                }
            }

            var cls = new StringBuilder(64);
            GetClassName(fg, cls, cls.Capacity);
            if (cls.ToString() == "ApplicationFrameWindow")
            {
                IntPtr coreWnd = FindWindowEx(fg, IntPtr.Zero, "Windows.UI.Core.CoreWindow", null);
                if (coreWnd != IntPtr.Zero)
                {
                    uint corePid;
                    uint coreThread = GetWindowThreadProcessId(coreWnd, out corePid);
                    if (coreThread != 0)
                    {
                        IntPtr hkl = GetKeyboardLayout(coreThread);
                        if (hkl != IntPtr.Zero) return hkl;
                    }
                }
            }

            return GetKeyboardLayout(fgThread);
        }

        public static string GetShortLanguageCode(IntPtr hkl)
        {
            try
            {
                int langId = unchecked((int)(long)hkl) & 0xFFFF;
                if (langId == 0) return "??";
                var ci = new CultureInfo(langId);
                return ci.TwoLetterISOLanguageName.ToUpperInvariant();
            }
            catch
            {
                return "??";
            }
        }

        public static string GetDisplayLanguageName(IntPtr hkl)
        {
            try
            {
                int langId = unchecked((int)(long)hkl) & 0xFFFF;
                if (langId == 0) return "לא ידוע";
                var ci = new CultureInfo(langId);
                string code = ci.TwoLetterISOLanguageName.ToUpperInvariant();
                if (code == "HE") return "עברית (HE)";
                if (code == "EN") return "English (EN)";
                return string.Format("{0} ({1})", ci.NativeName, code);
            }
            catch
            {
                return "לא ידוע";
            }
        }

        private bool IsAltDown { get { return _lAltDown || _rAltDown; } }
        private bool IsShiftDown { get { return _lShiftDown || _rShiftDown; } }
        private bool IsCtrlDown { get { return _lCtrlDown || _rCtrlDown; } }
        private bool IsWinDown { get { return _lWinDown || _rWinDown; } }

        private static bool IsTypingKey(int vk)
        {
            if (vk >= 0x41 && vk <= 0x5A) return true;
            if (vk >= 0x30 && vk <= 0x39) return true;
            switch (vk)
            {
                case 0xBA: case 0xBC: case 0xBE: case 0xBF: case 0xDE: case 0xDB: case 0xDD:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsOemKey(int vk)
        {
            return vk == 0xBA || vk == 0xBC || vk == 0xBE || vk == 0xBF || vk == 0xDE;
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _enabled && !_paused)
            {
                int msg = wParam.ToInt32();
                bool isDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
                bool isUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);

                if (isDown || isUp)
                {
                    var kb = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                    int vk = (int)kb.vkCode;
                    bool isInjected = (kb.flags & 0x10) != 0;
                    if (!isInjected)
                    {
                        ProcessKeyEvent(vk, isDown);
                    }
                }
            }

            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private void ProcessKeyEvent(int vk, bool isDown)
        {
            int now = Environment.TickCount;
            bool wasAltOrShift = IsAltDown || IsShiftDown;

            switch (vk)
            {
                case VK_LMENU: _lAltDown = isDown; break;
                case VK_RMENU: _rAltDown = isDown; break;
                case VK_LSHIFT: _lShiftDown = isDown; break;
                case VK_RSHIFT: _rShiftDown = isDown; break;
                case VK_LCONTROL: _lCtrlDown = isDown; break;
                case VK_RCONTROL: _rCtrlDown = isDown; break;
                case VK_LWIN: _lWinDown = isDown; break;
                case VK_RWIN: _rWinDown = isDown; break;
                default:
                    if (isDown) HandleNonModifierKeyDown(vk, now);
                    return;
            }

            if (IsCtrlDown || IsWinDown)
            {
                _comboDirty = true;
                _comboArmed = false;
                _lastSoloMod = 0;
                _watchActive = false;
                ResetWordBuffer();
                return;
            }

            bool nowAltOrShift = IsAltDown || IsShiftDown;

            if (!wasAltOrShift && nowAltOrShift)
            {
                _comboDirty = false;
                _comboArmed = false;
                _layoutBefore = GetActiveKeyboardLayout();
                _fgBefore = GetForegroundWindow();
                _gestureStartTick = now;
                _firstSoloMod = IsAltDown ? 1 : 2;
            }

            if (isDown && IsAltDown && IsShiftDown && !_comboDirty && !_comboArmed)
            {
                _comboArmed = true;
                _comboArmedTick = now;
                _firstSoloMod = 0;
                _lastSoloMod = 0;
                ResetWordBuffer();
            }

            if (!isDown && _comboArmed && (!IsAltDown || !IsShiftDown))
            {
                _comboArmed = false;
                int holdElapsed = unchecked(now - _comboArmedTick);
                if (AltShiftAlertEnabled && !_comboDirty && holdElapsed <= MaxHoldDurationMs)
                {
                    ArmTypingWatch(_layoutBefore, _fgBefore, now, TypingWatchWindowMs);
                }
            }

            if (!nowAltOrShift)
            {
                if (!_comboDirty && _firstSoloMod != 0)
                {
                    int tapDuration = unchecked(now - _gestureStartTick);
                    if (tapDuration <= MaxSoloTapDurationMs)
                    {
                        int gapFromPrev = unchecked(_gestureStartTick - _lastSoloUpTick);
                        if (_lastSoloMod != 0 && _lastSoloMod != _firstSoloMod && gapFromPrev >= 0 && gapFromPrev <= NearMissGapMs)
                        {
                            if (AltShiftAlertEnabled)
                            {
                                ArmTypingWatch(_lastSoloLayoutBefore, _lastSoloFgBefore, now, TypingWatchWindowMs);
                            }
                            _lastSoloMod = 0;
                        }
                        else
                        {
                            _lastSoloMod = _firstSoloMod;
                            _lastSoloUpTick = now;
                            _lastSoloLayoutBefore = _layoutBefore;
                            _lastSoloFgBefore = _fgBefore;
                        }
                    }
                    else
                    {
                        _lastSoloMod = 0;
                    }
                }

                _comboDirty = false;
                _comboArmed = false;
                _firstSoloMod = 0;
            }
        }

        private void HandleNonModifierKeyDown(int vk, int now)
        {
            if (_comboArmed && !_comboDirty)
            {
                int comboAge = unchecked(now - _comboArmedTick);
                _comboDirty = true;
                _comboArmed = false;
                _lastSoloMod = 0;
                ResetWordBuffer();

                if (AltShiftAlertEnabled && IsTypingKey(vk) && comboAge <= EarlyTypingMaxComboAgeMs)
                {
                    ArmTypingWatch(_layoutBefore, _fgBefore, now, EarlyTypingFollowupWindowMs);
                }
                return;
            }

            if (IsAltDown || IsCtrlDown || IsWinDown)
            {
                _comboDirty = true;
                _lastSoloMod = 0;
                ResetWordBuffer();
                return;
            }

            if (IsShiftDown)
            {
                _comboDirty = true;
                _lastSoloMod = 0;
            }
            else
            {
                _lastSoloMod = 0;
            }

            if (_watchActive)
            {
                if (unchecked(now - _watchExpiresTick) > 0)
                {
                    _watchActive = false;
                }
                else if (IsTypingKey(vk))
                {
                    CheckTypingWatchOnKey(now);
                }
                else
                {
                    _watchActive = false;
                }
            }

            UpdateGibberishBuffer(vk, now);
        }

        private void UpdateGibberishBuffer(int vk, int now)
        {
            if (!GibberishAlertEnabled)
            {
                ResetWordBuffer();
                return;
            }

            IntPtr fg = GetForegroundWindow();
            if (fg != _wordFg)
            {
                ResetWordBuffer();
                _wordFg = fg;
            }

            if (vk == VK_BACK)
            {
                if (_wordVks.Count > 0) _wordVks.RemoveAt(_wordVks.Count - 1);
                if (_wordVks.Count == 0) { _wordPoisoned = false; _wordAlerted = false; }
                return;
            }

            if (vk == VK_SPACE || vk == VK_RETURN)
            {
                if (!_wordPoisoned && !_wordAlerted && _wordVks.Count >= 2)
                {
                    string lang = GetShortLanguageCode(GetActiveKeyboardLayout());
                    if (GibberishDetector.IsWrongLayoutGibberish(_wordVks, lang, true))
                    {
                        _wordAlerted = true;
                        TriggerAlert(now);
                    }
                }
                ResetWordBuffer();
                return;
            }

            if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x60 && vk <= 0x69) ||
                vk == 0xBD || vk == 0xBB || vk == 0xDC)
            {
                _wordPoisoned = true;
                return;
            }

            if (IsShiftDown && IsOemKey(vk))
            {
                _wordPoisoned = true;
                return;
            }

            if (IsFocusedControlPasswordBox())
            {
                ResetWordBuffer();
                return;
            }

            if (GibberishDetector.IsMappedKey(vk))
            {
                if (_wordVks.Count < 32) _wordVks.Add(vk);
                _bufferClearTimer.Stop();
                _bufferClearTimer.Start();

                if (!_wordPoisoned && !_wordAlerted && _wordVks.Count >= 4)
                {
                    string lang = GetShortLanguageCode(GetActiveKeyboardLayout());
                    if (GibberishDetector.IsWrongLayoutGibberish(_wordVks, lang, false))
                    {
                        _wordAlerted = true;
                        TriggerAlert(now);
                    }
                }
                return;
            }

            ResetWordBuffer();
        }

        private static bool IsFocusedControlPasswordBox()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                uint fgThread = GetWindowThreadProcessId(fg, out pid);
                var guiInfo = new GUITHREADINFO();
                guiInfo.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
                if (!GetGUIThreadInfo(fgThread, ref guiInfo) || guiInfo.hwndFocus == IntPtr.Zero) return false;

                var cls = new StringBuilder(32);
                GetClassName(guiInfo.hwndFocus, cls, cls.Capacity);
                string clsName = cls.ToString();
                if (string.Equals(clsName, "Edit", StringComparison.OrdinalIgnoreCase) ||
                    clsName.IndexOf("EDIT", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    int style = GetWindowLong(guiInfo.hwndFocus, GWL_STYLE);
                    return (style & ES_PASSWORD) != 0;
                }
            }
            catch { }
            return false;
        }

        private void ResetWordBuffer()
        {
            _bufferClearTimer.Stop();
            _wordVks.Clear();
            _wordPoisoned = false;
            _wordAlerted = false;
        }

        private void ArmTypingWatch(IntPtr layoutBefore, IntPtr fgBefore, int now, int windowMs)
        {
            _watchActive = true;
            _watchArmedTick = now;
            _watchExpiresTick = unchecked(now + windowMs);
            _watchLayoutBefore = layoutBefore;
            _watchFgBefore = fgBefore;
        }

        private void CheckTypingWatchOnKey(int now)
        {
            _watchActive = false;
            IntPtr currentFg = GetForegroundWindow();
            if (currentFg != _watchFgBefore) return;

            IntPtr currentLayout = GetActiveKeyboardLayout();
            if (currentLayout != _watchLayoutBefore)
            {
                Action<IntPtr> changed = LayoutChanged;
                if (changed != null) changed(currentLayout);
                return;
            }

            int sinceArmed = unchecked(now - _watchArmedTick);
            if (sinceArmed < SettleDelayMs)
            {
                _settleTimer.Stop();
                _pendingLayoutBefore = _watchLayoutBefore;
                _pendingFgBefore = _watchFgBefore;
                _settleTimer.Start();
            }
            else
            {
                _wordAlerted = true;
                TriggerAlert(now);
            }
        }

        private void SettleTimer_Tick(object sender, EventArgs e)
        {
            _settleTimer.Stop();
            IntPtr currentFg = GetForegroundWindow();
            if (currentFg != _pendingFgBefore) return;

            IntPtr currentLayout = GetActiveKeyboardLayout();
            if (currentLayout != _pendingLayoutBefore)
            {
                Action<IntPtr> changed = LayoutChanged;
                if (changed != null) changed(currentLayout);
                return;
            }

            _wordAlerted = true;
            TriggerAlert(Environment.TickCount);
        }

        private void TriggerAlert(int now)
        {
            if (unchecked(now - _lastAlertTick) < AlertCooldownMs) return;
            _lastAlertTick = now;

            Action failed = SwitchFailed;
            if (failed != null) failed();
        }

        public void Dispose()
        {
            Stop();
            _settleTimer.Dispose();
            _bufferClearTimer.Dispose();
        }
    }
}
