using System.Diagnostics;
using System.Runtime.InteropServices;
using GVAKey.App.Interop;
using GVAKey.Core.Engines;
using GVAKey.Core.Models;

namespace GVAKey.App.Services;

public sealed class KeyboardHookService : IDisposable
{
    private readonly InputSessionCoordinator _coordinator;
    private readonly NativeMethods.LowLevelHookProc _kbProc;
    private readonly NativeMethods.LowLevelHookProc _mouseProc;

    private nint _kbHook;
    private nint _mouseHook;
    private bool _disposed;

    private bool _ctrlDown;
    private bool _shiftDown;
    private bool _leftAltDown;
    private bool _rightAltDown;
    private bool _winDown;
    private bool _ctrlShiftArmed;

    private nint _lastForegroundHwnd;
    private InputMode? _modeBeforeExclusion;
    private bool _currentlyExcluded;

    public InputSessionCoordinator Coordinator => _coordinator;
    public GvaSettings Settings => _coordinator.Settings;

    public event Action<InputMode>? ModeChanged;
    public event Action<char>? KeycapTriggered;
    public event Action? QuickLookupRequested;
    public event Action? CharBarToggleRequested;

    public KeyboardHookService(GvaSettings settings)
    {
        _coordinator = new InputSessionCoordinator(settings);
        _kbProc = KeyboardCallback;
        _mouseProc = MouseCallback;
    }

    public void Start()
    {
        if (_kbHook != nint.Zero)
            return;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        nint modHandle = NativeMethods.GetModuleHandle(module?.ModuleName);

        _kbHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbProc, modHandle, 0);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, modHandle, 0);
    }

    public void SetMode(InputMode mode, bool notify = true)
    {
        _currentlyExcluded = false;
        _modeBeforeExclusion = null;
        _coordinator.SetMode(mode);
        if (notify)
            ModeChanged?.Invoke(mode);
    }

    public void CycleMode()
    {
        _currentlyExcluded = false;
        _modeBeforeExclusion = null;
        var next = _coordinator.CycleMode();
        ModeChanged?.Invoke(next);
    }

    public void SendCharacterDirect(string text)
    {
        _coordinator.ResetWord();
        NativeMethods.SendBackspacesAndUnicode(0, text);
    }

    private nint MouseCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            int msg = (int)wParam;
            if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN)
            {
                _coordinator.ResetWord();
            }
        }
        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private nint KeyboardCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode < 0)
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

        var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);

        // Ignore our own or lower-IL injected keystrokes to prevent recursion.
        if ((info.flags & NativeMethods.LLKHF_INJECTED) != 0 ||
            (info.flags & NativeMethods.LLKHF_LOWER_IL_INJECTED) != 0)
        {
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        int msg = (int)wParam;
        bool isKeyDown = msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;
        bool isKeyUp = msg is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP;
        uint vk = info.vkCode;

        UpdateModifierState(vk, isKeyDown, isKeyUp);

        // 1. Release-triggered Ctrl + Shift mode switch (cancels if any other key was pressed).
        if (Settings.SwitchHotkey == SwitchHotkeyMode.CtrlShift)
        {
            if (isKeyDown && vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT)
            {
                if (_ctrlDown && _shiftDown && !_leftAltDown && !_rightAltDown && !_winDown)
                    _ctrlShiftArmed = true;
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            if (isKeyUp && vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT)
            {
                if (_ctrlShiftArmed && (!_ctrlDown || !_shiftDown))
                {
                    _ctrlShiftArmed = false;
                    CycleMode();
                }
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            if (isKeyDown)
                _ctrlShiftArmed = false;
        }

        if (!isKeyDown)
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

        // 2. Alternative switch hotkeys (Alt+Z or Ctrl+Alt+G).
        if (Settings.SwitchHotkey == SwitchHotkeyMode.AltZ &&
            (_leftAltDown || _rightAltDown) && !_ctrlDown && !_winDown && vk == 'Z')
        {
            CycleMode();
            return 1;
        }

        if (Settings.SwitchHotkey == SwitchHotkeyMode.CtrlAltG &&
            _ctrlDown && (_leftAltDown || _rightAltDown) && !_winDown && vk == 'G')
        {
            CycleMode();
            return 1;
        }

        // 3. Global utility hotkeys: Ctrl + Alt + D (Quick lookup), Ctrl + Alt + K (Char bar).
        if (_ctrlDown && (_leftAltDown || _rightAltDown) && !_winDown)
        {
            if (vk == 'D')
            {
                QuickLookupRequested?.Invoke();
                return 1;
            }
            if (vk == 'K')
            {
                CharBarToggleRequested?.Invoke();
                return 1;
            }
        }

        // Track foreground window changes for buffer reset and smart per-app exclusion.
        CheckForegroundAppExclusion();

        // Navigation & editing keys reset buffer cleanly (except Backspace which pops one char).
        if (vk == NativeMethods.VK_BACK)
        {
            _coordinator.HandleBackspace();
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        if (vk is NativeMethods.VK_RETURN or NativeMethods.VK_TAB or NativeMethods.VK_ESCAPE or
            NativeMethods.VK_LEFT or NativeMethods.VK_RIGHT or NativeMethods.VK_UP or NativeMethods.VK_DOWN or
            NativeMethods.VK_HOME or NativeMethods.VK_END or NativeMethods.VK_PRIOR or NativeMethods.VK_NEXT or
            NativeMethods.VK_DELETE)
        {
            if (vk is NativeMethods.VK_TAB or NativeMethods.VK_RETURN)
            {
                char boundary = vk == NativeMethods.VK_TAB ? '\t' : '\n';
                var boundaryRes = _coordinator.ProcessChar(boundary, rightAltHeld: false);
                if (boundaryRes.Handled)
                {
                    // Replace displayed word + let replacement omit duplicate Enter/Tab (keep real key for Enter/Tab).
                    string textOnly = boundaryRes.OutputText.TrimEnd('\n', '\t');
                    NativeMethods.SendBackspacesAndUnicode(boundaryRes.Backspaces, textOnly);
                }
            }
            _coordinator.ResetWord();
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        // Do not interfere with standard Ctrl / Win / Left-Alt shortcuts (Ctrl+C/V/A/Z, Alt+Tab, etc.).
        if (_ctrlDown || _winDown || _leftAltDown)
        {
            _coordinator.ResetWord();
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        bool capsLock = (NativeMethods.GetKeyState(NativeMethods.VK_CAPITAL) & 0x0001) != 0;
        char? mappedChar = NativeMethods.VkToUsChar(vk, _shiftDown, capsLock);
        if (mappedChar is null)
        {
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        char ch = mappedChar.Value;
        KeycapTriggered?.Invoke(ch);

        var result = _coordinator.ProcessChar(ch, rightAltHeld: _rightAltDown);
        if (!result.Handled)
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

        NativeMethods.SendBackspacesAndUnicode(result.Backspaces, result.OutputText);
        return 1; // Suppress original raw keystroke
    }

    private void UpdateModifierState(uint vk, bool isDown, bool isUp)
    {
        if (!isDown && !isUp)
            return;

        switch (vk)
        {
            case NativeMethods.VK_LCONTROL:
            case NativeMethods.VK_RCONTROL:
                _ctrlDown = isDown;
                break;
            case NativeMethods.VK_LSHIFT:
            case NativeMethods.VK_RSHIFT:
                _shiftDown = isDown;
                break;
            case NativeMethods.VK_LMENU:
                _leftAltDown = isDown;
                break;
            case NativeMethods.VK_RMENU:
                _rightAltDown = isDown;
                break;
            case NativeMethods.VK_LWIN:
            case NativeMethods.VK_RWIN:
                _winDown = isDown;
                break;
        }
    }

    private void CheckForegroundAppExclusion()
    {
        nint hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == _lastForegroundHwnd || hwnd == nint.Zero)
            return;

        _lastForegroundHwnd = hwnd;
        _coordinator.ResetWord();

        if (!Settings.PerAppExclusionEnabled || Settings.ExcludedApps.Count == 0)
            return;

        try
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
                return;

            using var proc = Process.GetProcessById((int)pid);
            string exeName = proc.ProcessName + ".exe";
            bool isExcluded = Settings.ExcludedApps.Any(
                app => string.Equals(app.Trim(), exeName, StringComparison.OrdinalIgnoreCase));

            if (isExcluded && !_currentlyExcluded)
            {
                _modeBeforeExclusion = Settings.ActiveMode;
                _currentlyExcluded = true;
                if (Settings.ActiveMode != InputMode.English)
                {
                    _coordinator.SetMode(InputMode.English);
                    ModeChanged?.Invoke(InputMode.English);
                }
            }
            else if (!isExcluded && _currentlyExcluded)
            {
                _currentlyExcluded = false;
                if (_modeBeforeExclusion is { } restore)
                {
                    _modeBeforeExclusion = null;
                    if (Settings.ActiveMode != restore)
                    {
                        _coordinator.SetMode(restore);
                        ModeChanged?.Invoke(restore);
                    }
                }
            }
        }
        catch
        {
            // Protected system process — safely leave current mode untouched.
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_kbHook != nint.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_kbHook);
            _kbHook = nint.Zero;
        }
        if (_mouseHook != nint.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = nint.Zero;
        }
    }
}
