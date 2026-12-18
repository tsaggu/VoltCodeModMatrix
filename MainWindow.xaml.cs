using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Brushes = System.Windows.Media.Brushes;

namespace VoltCode.ModMatrix
{
    public class ModMatrixConfig
    {
        public string ActionLabel { get; set; } = "DELETE";
        public string ActionHotKeyString { get; set; } = "Delete";
        public uint ActionModifiers { get; set; } = 0;
        public uint ActionVirtualKey { get; set; } = 0x2E; // VK_DELETE default
        public string ActionInsertText { get; set; } = string.Empty;
        public bool HoldLockOverride { get; set; } = false;
        public bool SoundEffectsEnabled { get; set; } = true;

        // Backward-compatibility properties for existing config files
        public string DeleteLabel { set { if (!string.IsNullOrEmpty(value)) ActionLabel = value; } }
        public string DeleteHotKeyString { set { if (!string.IsNullOrEmpty(value)) ActionHotKeyString = value; } }
        public uint DeleteModifiers { set { ActionModifiers = value; } }
        public uint DeleteVirtualKey { set { if (value != 0) ActionVirtualKey = value; } }
    }

    public partial class MainWindow : Window
    {
        // ==========================================
        // WIN32 CONSTANTS & IMPORTS
        // ==========================================
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_APPWINDOW = 0x00040000;

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;

        [DllImport("user32.dll")]
        private static extern IntPtr SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string? lpModuleName);

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const uint KEYEVENTF_UNICODE = 0x0004;
        private static readonly IntPtr MODMATRIX_MARKER = new IntPtr(0x564F4C54); // "VOLT"

        // Virtual Key Codes
        private const ushort VK_LCONTROL = 0xA2;
        private const ushort VK_RCONTROL = 0xA3;
        private const ushort VK_CONTROL = 0x11;

        private const ushort VK_LSHIFT = 0xA0;
        private const ushort VK_RSHIFT = 0xA1;
        private const ushort VK_SHIFT = 0x10;

        private const ushort VK_LMENU = 0xA4;
        private const ushort VK_RMENU = 0xA5;
        private const ushort VK_MENU = 0x12;

        private const ushort VK_LWIN = 0x5B;
        private const ushort VK_RWIN = 0x5C;

        private const ushort VK_BACK = 0x08;
        private const ushort VK_RETURN = 0x0D;
        private const ushort VK_ESCAPE = 0x1B;
        private const ushort VK_SPACE = 0x20;
        private const ushort VK_PRIOR = 0x21; // Page Up
        private const ushort VK_NEXT = 0x22;  // Page Down
        private const ushort VK_END = 0x23;
        private const ushort VK_HOME = 0x24;
        private const ushort VK_RIGHT = 0x27;
        private const ushort VK_SNAPSHOT = 0x2C;
        private const ushort VK_DELETE = 0x2E;

        private const ushort VK_A = 0x41;
        private const ushort VK_C = 0x43;
        private const ushort VK_S = 0x53;
        private const ushort VK_V = 0x56;
        private const ushort VK_X = 0x58;
        private const ushort VK_Y = 0x59;
        private const ushort VK_Z = 0x5A;

        // ==========================================
        // STATE TRACKING & CONFIGURATION
        // ==========================================
        private IntPtr _windowHandle;
        private IntPtr _keyboardHookId = IntPtr.Zero;
        private readonly LowLevelKeyboardProc _keyboardProc;

        private ModMatrixConfig _config = new ModMatrixConfig();
        private string _configPath = string.Empty;
        private uint _tempModifiers;
        private uint _tempVirtualKey;
        private string _tempHotKeyString = string.Empty;

        // Unified hold-to-repeat timer (Backspace, Delete, Action, Enter, Page Up, Page Down, Space)
        private readonly DispatcherTimer _repeatTimer;
        private bool _isRepeatInitialDelay = true;
        private Action? _activeRepeatAction;

        private readonly Dictionary<string, bool> _latchedState = new()
        {
            { "CTRL", false },
            { "SHIFT", false },
            { "ALT", false },
            { "WIN", false }
        };

        private readonly Dictionary<string, ushort> _keyMap = new()
        {
            { "CTRL", VK_LCONTROL },
            { "SHIFT", VK_LSHIFT },
            { "ALT", VK_LMENU },
            { "WIN", VK_LWIN }
        };

        private readonly Dictionary<string, string> _displayLabels = new()
        {
            { "CTRL", "CONTROL\nKEY" },
            { "SHIFT", "SHIFT\nKEY" },
            { "ALT", "ALTERNATE\nKEY" },
            { "WIN", "WINDOWS\nKEY" }
        };

        private readonly Dictionary<string, string> _defaultColors = new()
        {
            { "CTRL", "#1976D2" },
            { "SHIFT", "#E65100" },
            { "ALT", "#43A047" },
            { "WIN", "#7B1FA2" }
        };

        public MainWindow()
        {
            InitializeComponent();
            this.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            this.Opacity = 1.00;

            _keyboardProc = HookCallback;

            _repeatTimer = new DispatcherTimer();
            _repeatTimer.Tick += RepeatTimer_Tick;

            InitConfigPath();
            LoadConfig();
            UpdateActionButtonLabel();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _windowHandle = new WindowInteropHelper(this).Handle;

            // WS_EX_NOACTIVATE (no focus stealing) + WS_EX_APPWINDOW (keeps taskbar icon visible)
            int exStyle = GetWindowLong(_windowHandle, GWL_EXSTYLE);
            int newExStyle = (exStyle | WS_EX_NOACTIVATE | WS_EX_APPWINDOW) & ~0x00000080;
            SetWindowLong(_windowHandle, GWL_EXSTYLE, newExStyle);

            _keyboardHookId = SetHook(_keyboardProc);

            this.Opacity = 1.00;
            ApplyStartupMonitorRouting();

            UpdateNextDisplayButtonState();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
        }

        // ==========================================
        // CONFIGURATION PERSISTENCE (JSON)
        // ==========================================
        private void InitConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string folder = Path.Combine(appData, "VoltModMatrix");
            Directory.CreateDirectory(folder);
            _configPath = Path.Combine(folder, "config.json");
        }

        private void LoadConfig()
        {
            if (File.Exists(_configPath))
            {
                try
                {
                    string json = File.ReadAllText(_configPath);
                    _config = JsonSerializer.Deserialize<ModMatrixConfig>(json) ?? new ModMatrixConfig();
                }
                catch
                {
                    _config = new ModMatrixConfig();
                }
            }

            if (string.IsNullOrWhiteSpace(_config.ActionLabel))
            {
                _config.ActionLabel = "DELETE";
            }

            ChkHoldLockOverride.IsChecked = _config.HoldLockOverride;
            ChkSoundEffects.IsChecked = _config.SoundEffectsEnabled;
        }

        private void SaveConfig()
        {
            try
            {
                string json = JsonSerializer.Serialize(_config, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_configPath, json);
            }
            catch
            {
                // Ignore transient file lock exceptions
            }
        }

        private void UpdateActionButtonLabel()
        {
            if (!string.IsNullOrEmpty(_config.ActionInsertText))
            {
                BtnAction.Content = $"{_config.ActionLabel}  [TEXT]";
            }
            else if (string.IsNullOrWhiteSpace(_config.ActionHotKeyString) ||
                _config.ActionLabel.Equals(_config.ActionHotKeyString, StringComparison.OrdinalIgnoreCase))
            {
                BtnAction.Content = _config.ActionLabel;
            }
            else
            {
                BtnAction.Content = $"{_config.ActionLabel}  [{_config.ActionHotKeyString}]";
            }
        }

        // ==========================================
        // LOW-LEVEL KEYBOARD HOOK (OSK AUTO-UNLATCH & SOFTWARE-ARMED WIN)
        // ==========================================
        private IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            return SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                // KBDLLHOOKSTRUCT.dwExtraInfo is at byte offset 16 on both 32-bit and 64-bit Windows
                IntPtr extraInfo = Marshal.ReadIntPtr(lParam, 16);
                bool isFromSelf = extraInfo == MODMATRIX_MARKER;

                // Software-armed WINDOWS KEY: intercept next non-modifier keydown (unless sent by ModMatrix itself)
                if (!isFromSelf &&
                    (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN) &&
                    _latchedState["WIN"] &&
                    !IsModifierVirtualKey((ushort)vkCode))
                {
                    ushort targetVk = (ushort)vkCode;
                    Dispatcher.BeginInvoke(new Action(async () =>
                    {
                        await SendWinComboAsync(targetVk);
                        if (!_config.HoldLockOverride)
                        {
                            ReleaseAllLatchedKeys();
                        }
                    }));
                    return (IntPtr)1; // Suppress raw unmodified keypress
                }

                // Auto-unlatch modifiers on keyup when Hold Lock Override is off
                if (!isFromSelf &&
                    (wParam == (IntPtr)WM_KEYUP || wParam == (IntPtr)WM_SYSKEYUP) &&
                    !IsModifierVirtualKey((ushort)vkCode))
                {
                    if (_latchedState.Values.Any(v => v) && !_config.HoldLockOverride)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            ReleaseAllLatchedKeys();
                        }));
                    }
                }
            }

            return CallNextHookEx(_keyboardHookId, nCode, wParam, lParam);
        }

        private async Task SendWinComboAsync(ushort targetVk)
        {
            // Press Win Down + Target Key Down
            INPUT[] downInputs = new INPUT[2];
            downInputs[0] = CreateKeyInput(VK_LWIN, false);
            downInputs[1] = CreateKeyInput(targetVk, false);
            SendInput((uint)downInputs.Length, downInputs, Marshal.SizeOf(typeof(INPUT)));

            // Brief pause so the Windows shell registers the chord cleanly
            await Task.Delay(30);

            // Release Target Key Up + Win Up
            INPUT[] upInputs = new INPUT[2];
            upInputs[0] = CreateKeyInput(targetVk, true);
            upInputs[1] = CreateKeyInput(VK_LWIN, true);
            SendInput((uint)upInputs.Length, upInputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static bool IsModifierVirtualKey(ushort vk)
        {
            return vk == VK_LCONTROL || vk == VK_RCONTROL || vk == VK_CONTROL ||
                   vk == VK_LSHIFT || vk == VK_RSHIFT || vk == VK_SHIFT ||
                   vk == VK_LMENU || vk == VK_RMENU || vk == VK_MENU ||
                   vk == VK_LWIN || vk == VK_RWIN;
        }

        // ==========================================
        // LATCH & HOLD MODIFIER ENGINE
        // ==========================================
        private void ModifierButton_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();

            if (sender is System.Windows.Controls.Button btn && btn.Tag is string keyName)
            {
                bool currentlyLatched = _latchedState[keyName];
                ushort vk = _keyMap[keyName];

                if (!currentlyLatched)
                {
                    // Arm WIN in software only so Windows never sees a stuck Win key during mouse movement
                    if (keyName != "WIN")
                    {
                        SendModifierKeyState(vk, isKeyUp: false);
                    }
                    _latchedState[keyName] = true;
                    UpdateButtonVisual(btn, keyName, isLatched: true);
                }
                else
                {
                    if (keyName != "WIN")
                    {
                        SendModifierKeyState(vk, isKeyUp: true);
                    }
                    _latchedState[keyName] = false;
                    UpdateButtonVisual(btn, keyName, isLatched: false);
                }

                PlayConfirmationChime();
            }
        }

        private void SendModifierKeyState(ushort virtualKey, bool isKeyUp)
        {
            uint flags = 0;

            if (virtualKey == VK_LWIN || IsExtendedKey(virtualKey))
            {
                flags |= KEYEVENTF_EXTENDEDKEY;
            }

            if (isKeyUp)
            {
                flags |= KEYEVENTF_KEYUP;
            }

            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].u.ki.wVk = virtualKey;
            inputs[0].u.ki.wScan = (ushort)MapVirtualKey(virtualKey, 0);
            inputs[0].u.ki.dwFlags = flags;
            inputs[0].u.ki.dwExtraInfo = MODMATRIX_MARKER;

            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private void UpdateButtonVisual(System.Windows.Controls.Button btn, string keyName, bool isLatched)
        {
            string displayLabel = _displayLabels.TryGetValue(keyName, out string? label) ? label : keyName;

            var textBlock = new System.Windows.Controls.TextBlock
            {
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (isLatched)
            {
                string modeTag = _config.HoldLockOverride ? "[HOLD LOCKED]" : "[LATCHED]";
                textBlock.Text = $"{displayLabel}\n{modeTag}";
                btn.Content = textBlock;
                btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFD700"));
                btn.Foreground = Brushes.Black;
                btn.BorderBrush = Brushes.White;
                btn.BorderThickness = new Thickness(3);
            }
            else
            {
                textBlock.Text = displayLabel;
                btn.Content = textBlock;
                btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_defaultColors[keyName]));
                btn.Foreground = Brushes.White;
                btn.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#55FFFFFF"));
                btn.BorderThickness = new Thickness(1.5);
            }
        }

        private void RefreshAllLatchedButtonLabels()
        {
            if (_latchedState["CTRL"]) UpdateButtonVisual(BtnCtrl, "CTRL", true);
            if (_latchedState["SHIFT"]) UpdateButtonVisual(BtnShift, "SHIFT", true);
            if (_latchedState["ALT"]) UpdateButtonVisual(BtnAlt, "ALT", true);
            if (_latchedState["WIN"]) UpdateButtonVisual(BtnWin, "WIN", true);
        }

        private void ReleaseAllLatchedKeys()
        {
            foreach (var kvp in _latchedState.ToList())
            {
                if (kvp.Value)
                {
                    if (kvp.Key != "WIN")
                    {
                        SendModifierKeyState(_keyMap[kvp.Key], isKeyUp: true);
                    }
                    _latchedState[kvp.Key] = false;
                }
            }

            UpdateButtonVisual(BtnCtrl, "CTRL", false);
            UpdateButtonVisual(BtnShift, "SHIFT", false);
            UpdateButtonVisual(BtnAlt, "ALT", false);
            UpdateButtonVisual(BtnWin, "WIN", false);
        }

        private void MenuUnlatchAll_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            ReleaseAllLatchedKeys();
        }

        private void PlayConfirmationChime()
        {
            if (_config.SoundEffectsEnabled)
            {
                Task.Run(() => SystemSounds.Asterisk.Play());
            }
        }

        // ==========================================
        // UNIFIED HOLD-TO-REPEAT ENGINE (BACKSPACE, DELETE, ACTION, ENTER, PAGE UP, PAGE DOWN, SPACE)
        // ==========================================
        private void StartRepeat(Action action)
        {
            PlayConfirmationChime();
            action();

            _activeRepeatAction = action;
            _isRepeatInitialDelay = true;
            _repeatTimer.Interval = TimeSpan.FromMilliseconds(400);
            _repeatTimer.Start();
        }

        private void StopRepeatTimer()
        {
            if (_repeatTimer.IsEnabled)
            {
                _repeatTimer.Stop();
            }
            _activeRepeatAction = null;
            _isRepeatInitialDelay = true;
        }

        private void RepeatTimer_Tick(object? sender, EventArgs e)
        {
            if (_activeRepeatAction == null)
            {
                StopRepeatTimer();
                return;
            }

            if (_isRepeatInitialDelay)
            {
                _isRepeatInitialDelay = false;
                _repeatTimer.Interval = TimeSpan.FromMilliseconds(45);
            }

            _activeRepeatAction();
        }

        private void RepeatableButton_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            StopRepeatTimer();
        }

        private void RepeatableButton_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            StopRepeatTimer();
        }

        private void Window_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            StopRepeatTimer();
        }

        // ==========================================
        // QUICK UTILITY, EDIT & NAVIGATION STRIP DISPATCHERS
        // ==========================================
        private void SendQuickChord(ushort vk, bool withCtrl = false, bool withShift = false, bool playSound = true)
        {
            if (_latchedState.Values.Any(v => v) && !_config.HoldLockOverride)
            {
                ReleaseAllLatchedKeys();
            }

            List<INPUT> inputs = new List<INPUT>();

            if (withCtrl) inputs.Add(CreateKeyInput(VK_LCONTROL, false));
            if (withShift) inputs.Add(CreateKeyInput(VK_LSHIFT, false));

            inputs.Add(CreateKeyInput(vk, false));
            inputs.Add(CreateKeyInput(vk, true));

            if (withShift) inputs.Add(CreateKeyInput(VK_LSHIFT, true));
            if (withCtrl) inputs.Add(CreateKeyInput(VK_LCONTROL, true));

            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            if (playSound)
            {
                PlayConfirmationChime();
            }
        }

        // Row 4: 7-Button Quick Edit Strip
        private void BtnSelectAll_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_A, withCtrl: true);
        private void BtnCut_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_X, withCtrl: true);
        private void BtnCopy_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_C, withCtrl: true);
        private void BtnPaste_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_V, withCtrl: true);
        private void BtnPastePlain_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_V, withCtrl: true, withShift: true);

        private void BtnEnter_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_RETURN, playSound: false));
        }

        // Row 5: 7-Button Utility Strip
        private void BtnUndo_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_Z, withCtrl: true);
        private void BtnRedo_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_Y, withCtrl: true);
        private void BtnSave_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_S, withCtrl: true);
        private void BtnHome_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_HOME);
        private void BtnEnd_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_END);

        private void BtnDelete_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_DELETE, playSound: false));
        }

        private void BtnBackspace_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_BACK, playSound: false));
        }

        // Row 6: 7-Button Navigation Strip (DESELECT ALL / START / SAVE ALL / PAGE UP / PAGE DOWN / SPACE / ESCAPE)
        private void BtnDeselectAll_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_RIGHT);

        private void BtnStart_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            SendQuickChord(VK_LWIN, playSound: true);
        }

        private void BtnSaveAll_Click(object sender, RoutedEventArgs e) => SendQuickChord(VK_S, withCtrl: true, withShift: true);

        private void BtnPageUp_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_PRIOR, playSound: false));
        }

        private void BtnPageDown_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_NEXT, playSound: false));
        }

        private void BtnSpace_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(() => SendQuickChord(VK_SPACE, playSound: false));
        }

        private void BtnEscape_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            SendQuickChord(VK_ESCAPE, playSound: true);
        }

        private async void BtnPrintScreen_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();

            if (_latchedState.Values.Any(v => v) && !_config.HoldLockOverride)
            {
                ReleaseAllLatchedKeys();
            }

            double previousOpacity = this.Opacity;
            try
            {
                this.Opacity = 0;
                await Task.Delay(90);

                INPUT[] inputs = new INPUT[2];
                inputs[0] = CreateKeyInput(VK_SNAPSHOT, false);
                inputs[1] = CreateKeyInput(VK_SNAPSHOT, true);
                SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));

                await Task.Delay(60);
            }
            finally
            {
                this.Opacity = previousOpacity;
            }

            PlayConfirmationChime();
        }

        // ==========================================
        // FULLY DYNAMIC ACTION KEY EXECUTION (DELETE / CUSTOM / INSERT TEXT)
        // ==========================================
        private void ActionButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            StartRepeat(ExecuteDynamicAction);
        }

        private void ExecuteDynamicAction()
        {
            if (_latchedState.Values.Any(v => v) && !_config.HoldLockOverride)
            {
                ReleaseAllLatchedKeys();
            }

            // Mutual exclusivity: if INSERT TEXT is filled, type the text and skip the shortcut
            if (!string.IsNullOrEmpty(_config.ActionInsertText))
            {
                SendUnicodeText(_config.ActionInsertText);
                return;
            }

            uint modifiers = _config.ActionModifiers;
            ushort vk = (ushort)_config.ActionVirtualKey;

            if (vk == 0 && modifiers == 0) return;

            List<INPUT> inputs = new List<INPUT>();

            if ((modifiers & 0x0008) != 0) inputs.Add(CreateKeyInput(VK_LWIN, false));
            if ((modifiers & 0x0002) != 0) inputs.Add(CreateKeyInput(VK_LCONTROL, false));
            if ((modifiers & 0x0001) != 0) inputs.Add(CreateKeyInput(VK_LMENU, false));
            if ((modifiers & 0x0004) != 0) inputs.Add(CreateKeyInput(VK_LSHIFT, false));

            if (vk != 0)
            {
                inputs.Add(CreateKeyInput(vk, false));
                inputs.Add(CreateKeyInput(vk, true));
            }

            if ((modifiers & 0x0004) != 0) inputs.Add(CreateKeyInput(VK_LSHIFT, true));
            if ((modifiers & 0x0001) != 0) inputs.Add(CreateKeyInput(VK_LMENU, true));
            if ((modifiers & 0x0002) != 0) inputs.Add(CreateKeyInput(VK_LCONTROL, true));
            if ((modifiers & 0x0008) != 0) inputs.Add(CreateKeyInput(VK_LWIN, true));

            SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
        }

        private void SendUnicodeText(string text)
        {
            List<INPUT> inputs = new List<INPUT>(text.Length * 2);

            foreach (char ch in text)
            {
                INPUT down = new INPUT { type = INPUT_KEYBOARD };
                down.u.ki.wVk = 0;
                down.u.ki.wScan = ch;
                down.u.ki.dwFlags = KEYEVENTF_UNICODE;
                down.u.ki.dwExtraInfo = MODMATRIX_MARKER;
                inputs.Add(down);

                INPUT up = new INPUT { type = INPUT_KEYBOARD };
                up.u.ki.wVk = 0;
                up.u.ki.wScan = ch;
                up.u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;
                up.u.ki.dwExtraInfo = MODMATRIX_MARKER;
                inputs.Add(up);
            }

            if (inputs.Count > 0)
            {
                SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
            }
        }

        private INPUT CreateKeyInput(ushort vk, bool isKeyUp)
        {
            INPUT input = new INPUT { type = INPUT_KEYBOARD };
            input.u.ki.wVk = vk;
            input.u.ki.wScan = (ushort)MapVirtualKey(vk, 0);
            input.u.ki.dwExtraInfo = MODMATRIX_MARKER;

            uint flags = 0;
            if (isKeyUp) flags |= KEYEVENTF_KEYUP;
            if (IsExtendedKey(vk)) flags |= KEYEVENTF_EXTENDEDKEY;

            input.u.ki.dwFlags = flags;
            return input;
        }

        private static bool IsExtendedKey(ushort vk)
        {
            return vk == VK_LWIN || vk == VK_RWIN ||
                   vk == VK_DELETE || vk == 0x2D ||
                   vk == VK_HOME || vk == VK_END ||
                   vk == VK_PRIOR || vk == VK_NEXT ||
                   vk == 0x25 || vk == 0x26 ||
                   vk == VK_RIGHT || vk == 0x28;
        }

        // ==========================================
        // ON-THE-FLY CONFIGURATION DRAWER
        // ==========================================
        private void EnableWindowActivation()
        {
            if (_windowHandle == IntPtr.Zero) return;
            int exStyle = GetWindowLong(_windowHandle, GWL_EXSTYLE);
            SetWindowLong(_windowHandle, GWL_EXSTYLE, exStyle & ~WS_EX_NOACTIVATE);
        }

        private void DisableWindowActivation()
        {
            if (_windowHandle == IntPtr.Zero) return;
            int exStyle = GetWindowLong(_windowHandle, GWL_EXSTYLE);
            SetWindowLong(_windowHandle, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE);
        }

        private void EditActionHotkey_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            EnableWindowActivation();

            TxtEditLabel.Text = _config.ActionLabel;
            TxtEditHotkey.Text = _config.ActionHotKeyString;
            TxtEditInsertText.Text = _config.ActionInsertText;

            _tempModifiers = _config.ActionModifiers;
            _tempVirtualKey = _config.ActionVirtualKey;
            _tempHotKeyString = _config.ActionHotKeyString;

            EditPanel.Visibility = Visibility.Visible;
            TxtEditLabel.Focus();
            TxtEditLabel.SelectAll();
        }

        private void ClearShortcut_Click(object sender, RoutedEventArgs e)
        {
            TxtEditHotkey.Text = string.Empty;
            _tempModifiers = 0;
            _tempVirtualKey = 0;
            _tempHotKeyString = string.Empty;
        }

        private void TxtEditHotkey_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            e.Handled = true;

            if (e.Key == Key.Back)
            {
                TxtEditHotkey.Text = string.Empty;
                _tempModifiers = 0;
                _tempVirtualKey = 0;
                _tempHotKeyString = string.Empty;
                return;
            }

            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                e.Key == Key.LWin || e.Key == Key.RWin ||
                (e.Key == Key.System && Keyboard.Modifiers == ModifierKeys.None))
            {
                return;
            }

            uint modifiers = 0;
            string display = "";

            bool winDown = Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin);
            bool ctrlDown = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            bool altDown = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
            bool shiftDown = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;

            if (winDown) { modifiers |= 0x0008; display += "Win+"; }
            if (ctrlDown) { modifiers |= 0x0002; display += "Ctrl+"; }
            if (altDown) { modifiers |= 0x0001; display += "Alt+"; }
            if (shiftDown) { modifiers |= 0x0004; display += "Shift+"; }

            Key targetKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            int vk = KeyInterop.VirtualKeyFromKey(targetKey);

            string keyName = targetKey.ToString();
            if (keyName.StartsWith("D") && keyName.Length == 2 && char.IsDigit(keyName[1]))
            {
                keyName = keyName.Substring(1);
            }

            display += keyName;
            TxtEditHotkey.Text = display;

            _tempModifiers = modifiers;
            _tempVirtualKey = (uint)vk;
            _tempHotKeyString = display;
        }

        private void SaveEdit_Click(object sender, RoutedEventArgs e)
        {
            string trimmedLabel = TxtEditLabel.Text.Trim();
            string insertText = TxtEditInsertText.Text;

            if (string.IsNullOrWhiteSpace(trimmedLabel))
            {
                trimmedLabel = !string.IsNullOrEmpty(insertText)
                    ? insertText
                    : (string.IsNullOrWhiteSpace(_tempHotKeyString) ? "ACTION" : _tempHotKeyString);
            }

            _config.ActionLabel = trimmedLabel;
            _config.ActionInsertText = insertText;
            _config.ActionModifiers = _tempModifiers;
            _config.ActionVirtualKey = _tempVirtualKey;
            _config.ActionHotKeyString = _tempHotKeyString;

            SaveConfig();
            UpdateActionButtonLabel();

            EditPanel.Visibility = Visibility.Collapsed;
            DisableWindowActivation();
        }

        private void CancelEdit_Click(object sender, RoutedEventArgs e)
        {
            EditPanel.Visibility = Visibility.Collapsed;
            DisableWindowActivation();
        }

        private void ResetActionDefault_Click(object sender, RoutedEventArgs e)
        {
            _config.ActionLabel = "DELETE";
            _config.ActionInsertText = string.Empty;
            _config.ActionModifiers = 0;
            _config.ActionVirtualKey = VK_DELETE;
            _config.ActionHotKeyString = "Delete";

            SaveConfig();
            UpdateActionButtonLabel();

            EditPanel.Visibility = Visibility.Collapsed;
            DisableWindowActivation();
        }

        // ==========================================
        // WINDOW DRAGGING, TOPMOST & CHECKBOX HANDLERS
        // ==========================================
        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }

        private void ChkTopmost_Changed(object sender, RoutedEventArgs e)
        {
            if (ChkTopmost != null)
            {
                this.Topmost = ChkTopmost.IsChecked == true;
            }
        }

        private void ChkSoundEffects_Changed(object sender, RoutedEventArgs e)
        {
            if (ChkSoundEffects != null)
            {
                _config.SoundEffectsEnabled = ChkSoundEffects.IsChecked == true;
                SaveConfig();
            }
        }

        private void ChkHoldLockOverride_Changed(object sender, RoutedEventArgs e)
        {
            if (ChkHoldLockOverride != null)
            {
                _config.HoldLockOverride = ChkHoldLockOverride.IsChecked == true;
                RefreshAllLatchedButtonLabels();
                SaveConfig();
            }
        }

        private void MenuAbout_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            var aboutDialog = new AboutWindow
            {
                Owner = this
            };
            aboutDialog.ShowDialog();
        }

        // ==========================================
        // BOTTOM RESIZE GRIPS (LEFT, CENTER, RIGHT)
        // ==========================================
        private void ResizeGripRight_DragDelta(object sender, DragDeltaEventArgs e)
        {
            double newWidth = this.Width + e.HorizontalChange;
            double newHeight = this.Height + e.VerticalChange;

            if (newWidth >= 260) this.Width = newWidth;
            if (newHeight >= 320) this.Height = newHeight;
        }

        private void ResizeGripBottom_DragDelta(object sender, DragDeltaEventArgs e)
        {
            double newHeight = this.Height + e.VerticalChange;
            if (newHeight >= 320)
            {
                this.Height = newHeight;
            }
        }

        private void ResizeGripLeft_DragDelta(object sender, DragDeltaEventArgs e)
        {
            double newWidth = this.Width - e.HorizontalChange;
            double newHeight = this.Height + e.VerticalChange;

            if (newWidth >= 260)
            {
                this.Left += e.HorizontalChange;
                this.Width = newWidth;
            }
            if (newHeight >= 320)
            {
                this.Height = newHeight;
            }
        }

        // ==========================================
        // MULTI-MONITOR NEXT DISPLAY, DUPLICATE & ROUTING ENGINE
        // ==========================================
        private Screen GetCurrentScreen()
        {
            return Screen.FromHandle(_windowHandle);
        }

        private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateNextDisplayButtonState));
        }

        private void UpdateNextDisplayButtonState()
        {
            if (BtnNextDisplay == null) return;

            int screenCount = Screen.AllScreens.Length;
            BtnNextDisplay.IsEnabled = screenCount > 1;
            BtnNextDisplay.ToolTip = screenCount > 1
                ? $"Move to the next connected display ({screenCount} detected)"
                : "No additional displays connected";
        }

        private void BtnNextDisplay_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();

            Screen[] allScreens = Screen.AllScreens
                .OrderByDescending(s => s.Primary)
                .ThenBy(s => s.DeviceName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (allScreens.Length <= 1)
            {
                UpdateNextDisplayButtonState();
                return;
            }

            Screen currentScreen = GetCurrentScreen();
            int currentIndex = Array.FindIndex(allScreens, s =>
                s.DeviceName.Equals(currentScreen.DeviceName, StringComparison.OrdinalIgnoreCase));

            int nextIndex = (currentIndex + 1) % allScreens.Length;
            CenterOnScreen(allScreens[nextIndex]);
            PlayConfirmationChime();
        }

        private void ApplyStartupMonitorRouting()
        {
            string[] args = Environment.GetCommandLineArgs();
            string? targetDevice = args.FirstOrDefault(a => a.StartsWith("--target-device=", StringComparison.OrdinalIgnoreCase))
                                       ?.Substring("--target-device=".Length)
                                       ?.Trim('"');

            if (!string.IsNullOrEmpty(targetDevice))
            {
                var targetScreen = Screen.AllScreens.FirstOrDefault(s =>
                    s.DeviceName.Equals(targetDevice, StringComparison.OrdinalIgnoreCase));

                if (targetScreen != null)
                {
                    CenterOnScreen(targetScreen);
                }
            }
        }

        private void CenterOnScreen(Screen screen)
        {
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

            double workLeft = screen.WorkingArea.Left / dpiX;
            double workTop = screen.WorkingArea.Top / dpiY;
            double workWidth = screen.WorkingArea.Width / dpiX;
            double workHeight = screen.WorkingArea.Height / dpiY;

            this.Left = workLeft + (workWidth - this.Width) / 2;
            this.Top = workTop + (workHeight - this.Height) / 2;
        }

        private void BtnDuplicate_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            try
            {
                Screen[] allScreens = Screen.AllScreens;
                string currentProcessName = Process.GetCurrentProcess().ProcessName;
                Process[] runningProcesses = Process.GetProcessesByName(currentProcessName);

                if (runningProcesses.Length >= allScreens.Length)
                {
                    System.Windows.MessageBox.Show(
                        $"Maximum limit reached ({allScreens.Length} of {allScreens.Length} displays occupied).",
                        "VoltCode ModMatrix",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                HashSet<string> occupiedDevices = new(StringComparer.OrdinalIgnoreCase);
                uint[] processIds = runningProcesses.Select(p => (uint)p.Id).ToArray();

                EnumWindows((hWnd, lParam) =>
                {
                    if (IsWindowVisible(hWnd))
                    {
                        GetWindowThreadProcessId(hWnd, out uint pid);
                        if (processIds.Contains(pid))
                        {
                            Screen scr = Screen.FromHandle(hWnd);
                            occupiedDevices.Add(scr.DeviceName);
                        }
                    }
                    return true;
                }, IntPtr.Zero);

                Screen? nextAvailableScreen = allScreens.FirstOrDefault(s => !occupiedDevices.Contains(s.DeviceName));

                if (nextAvailableScreen == null)
                {
                    System.Windows.MessageBox.Show(
                        "All connected displays already have an active instance running.",
                        "VoltCode ModMatrix",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                string? exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = exePath,
                        Arguments = $"--target-device=\"{nextAvailableScreen.DeviceName}\"",
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"Failed to launch duplicate instance: {ex.Message}",
                    "VoltCode ModMatrix",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ==========================================
        // MINIMIZE, KILL ALL & EXIT HANDLERS
        // ==========================================
        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            this.WindowState = WindowState.Minimized;
        }

        private void BtnKillAll_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            ReleaseAllLatchedKeys();

            try
            {
                Process currentProcess = Process.GetCurrentProcess();
                Process[] allInstances = Process.GetProcessesByName(currentProcess.ProcessName);

                foreach (Process proc in allInstances)
                {
                    if (proc.Id != currentProcess.Id)
                    {
                        try
                        {
                            proc.Kill();
                        }
                        catch
                        {
                            // Ignore processes that have already exited
                        }
                    }
                }
            }
            catch
            {
                // Ensure current instance still shuts down cleanly
            }

            System.Windows.Application.Current.Shutdown();
        }

        private void BtnExitInstance_Click(object sender, RoutedEventArgs e)
        {
            StopRepeatTimer();
            this.Close();
        }

        // ==========================================
        // 8-BUTTON QUICK DOCKING & MENU PRESETS
        // ==========================================
        private void GetActiveWorkArea(out double left, out double top, out double width, out double height)
        {
            Screen scr = GetCurrentScreen();
            var source = PresentationSource.FromVisual(this);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

            left = scr.WorkingArea.Left / dpiX;
            top = scr.WorkingArea.Top / dpiY;
            width = scr.WorkingArea.Width / dpiX;
            height = scr.WorkingArea.Height / dpiY;
        }

        private void MenuLayoutVertical_Click(object sender, RoutedEventArgs e)
        {
            ModifierGrid.Columns = 1;
            ModifierGrid.Rows = 4;

            GetActiveWorkArea(out double left, out double top, out double width, out double height);
            this.Width = 280;
            this.Height = Math.Min(900, height - 40);
            this.Left = left + width - this.Width - 10;
            this.Top = top + 20;
        }

        private void MenuLayoutHorizontal_Click(object sender, RoutedEventArgs e)
        {
            ModifierGrid.Columns = 4;
            ModifierGrid.Rows = 1;

            GetActiveWorkArea(out double left, out double top, out double width, out double height);
            this.Width = Math.Min(820, width - 40);
            this.Height = 520;
            this.Left = left + (width - this.Width) / 2;
            this.Top = top + height - this.Height - 10;
        }

        private void MenuLayoutFloating_Click(object sender, RoutedEventArgs e)
        {
            ModifierGrid.Columns = 2;
            ModifierGrid.Rows = 2;

            this.Width = 500;
            this.Height = 842;
            MenuCenterScreen_Click(sender, e);
        }

        private void MenuDockTopLeft_Click(object sender, RoutedEventArgs e)
        {
            GetActiveWorkArea(out double left, out double top, out _, out _);
            this.Left = left + 10;
            this.Top = top + 10;
        }

        private void MenuDockTopRight_Click(object sender, RoutedEventArgs e)
        {
            GetActiveWorkArea(out double left, out double top, out double width, out _);
            this.Left = left + width - this.Width - 10;
            this.Top = top + 10;
        }

        private void MenuDockBottomLeft_Click(object sender, RoutedEventArgs e)
        {
            GetActiveWorkArea(out double left, out double top, out _, out double height);
            this.Left = left + 10;
            this.Top = top + height - this.Height - 10;
        }

        private void MenuDockBottomRight_Click(object sender, RoutedEventArgs e)
        {
            GetActiveWorkArea(out double left, out double top, out double width, out double height);
            this.Left = left + width - this.Width - 10;
            this.Top = top + height - this.Height - 10;
        }

        private void MenuCenterScreen_Click(object sender, RoutedEventArgs e)
        {
            CenterOnScreen(GetCurrentScreen());
        }

        // ==========================================
        // CLEANUP ON EXIT
        // ==========================================
        protected override void OnClosed(EventArgs e)
        {
            StopRepeatTimer();
            ReleaseAllLatchedKeys();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;

            if (_keyboardHookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_keyboardHookId);
                _keyboardHookId = IntPtr.Zero;
            }

            base.OnClosed(e);
        }
    }
}