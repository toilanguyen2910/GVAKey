using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using GVAKey.App.Interop;
using GVAKey.Core.Engines;
using GVAKey.Core.Models;

namespace GVAKey.App.Services;

internal enum GlobalHotkeyAction
{
    None = 0,
    SwitchMode = 1,
    QuickLookup = 2,
    CharBar = 3
}

/// <summary>
/// Owns the global low-level keyboard/mouse hooks. The hooks run on a dedicated background
/// thread with its own Dispatcher (message pump), so WPF UI work can never delay the hook
/// callback and cause Windows to drop it. Events are raised on that hook thread; subscribers
/// must marshal to the UI thread themselves (App does this with Dispatcher.BeginInvoke).
/// </summary>
public sealed class KeyboardHookService : IDisposable
{
    private readonly InputSessionCoordinator _coordinator;
    private readonly NativeMethods.LowLevelHookProc _kbProc;
    private readonly NativeMethods.LowLevelHookProc _mouseProc;
    private readonly NativeMethods.WinEventDelegate _winEventProc;
    private readonly ManualResetEventSlim _started = new(false);
    private static readonly TimeSpan HookInvokeTimeout = TimeSpan.FromSeconds(1);

    private Thread? _hookThread;
    private Dispatcher? _hookDispatcher;
    private volatile bool _startedOk;
    private volatile bool _disposed;
    private string? _startError;

    // Touched only on the hook thread after Start().
    private nint _kbHook;
    private nint _mouseHook;
    private nint _winEventHook;
    private nint _desktopSwitchHook;

    private bool _leftCtrlDown;
    private bool _rightCtrlDown;
    private bool _leftShiftDown;
    private bool _rightShiftDown;
    private bool _leftAltDown;
    private bool _rightAltDown;
    private bool _leftWinDown;
    private bool _rightWinDown;
    private bool _altGrFakeCtrlDown;
    private bool _ctrlShiftArmed;
    private bool _rightAltChordConsumed;

    // Trigger keys of the global hotkeys that are still held down. Touched only on the hook
    // thread. Used to swallow auto-repeat keydown events while the user keeps a hotkey pressed.
    private readonly HotkeyRepeatLatch _hotkeyLatch = new();
    private static readonly Func<uint, bool> IsKeyAsyncDownDelegate = static vk => IsKeyAsyncDown((int)vk);

    private nint _lastForegroundHwnd;
    private nint _lastKeystrokeHwnd;
    private volatile bool _excludedOverride;

    private bool CtrlDown => _leftCtrlDown || _rightCtrlDown;
    private bool ShiftDown => _leftShiftDown || _rightShiftDown;
    private bool WinDown => _leftWinDown || _rightWinDown;
    private bool AnyAltDown => _leftAltDown || _rightAltDown;

    private GvaSettings Settings => _coordinator.Settings;

    /// <summary>Human-readable reason when <see cref="Start"/> returns false.</summary>
    public string? StartError => _startError;

    public event Action<InputMode>? ModeChanged;
    public event Action<char>? KeycapTriggered;
    public event Action? QuickLookupRequested;
    public event Action? CharBarToggleRequested;

    public KeyboardHookService(GvaSettings settings)
    {
        _coordinator = new InputSessionCoordinator(settings);
        _kbProc = KeyboardCallback;
        _mouseProc = MouseCallback;
        _winEventProc = WinEventCallback;
    }

    /// <summary>
    /// Starts the dedicated hook thread and installs the low-level hooks. Returns false if the
    /// keyboard hook could not be installed; the reason is available in <see cref="StartError"/>.
    /// </summary>
    public bool Start()
    {
        if (_disposed)
            return false;
        if (_hookThread is not null)
            return _startedOk;

        _started.Reset();
        _startedOk = false;
        _startError = null;

        _hookThread = new Thread(HookThreadMain)
        {
            IsBackground = true,
            Name = "GVAKey keyboard hook"
        };
        _hookThread.Start();

        if (!_started.Wait(TimeSpan.FromSeconds(3)))
        {
            _startError = LocalizationService.Get("Str_Hook_ThreadTimeout");
            Trace.TraceError("GVAKey: " + _startError);
            return false;
        }

        return _startedOk;
    }

    private void HookThreadMain()
    {
        try
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            _hookDispatcher = dispatcher;
            dispatcher.BeginInvoke(InstallHooks);
            Dispatcher.Run();
        }
        catch (Exception ex)
        {
            _startError ??= ex.Message;
            Trace.TraceError($"GVAKey: hook thread failed: {ex}");
            _started.Set();
        }
    }

    private void InstallHooks()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            using var module = process.MainModule;
            nint modHandle = NativeMethods.GetModuleHandle(module?.ModuleName);

            _kbHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbProc, modHandle, 0);
            if (_kbHook == nint.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                _startError = LocalizationService.Format("Str_Hook_InstallFailedFmt", error);
                Trace.TraceError("GVAKey: " + _startError);
                return;
            }

            _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, modHandle, 0);
            if (_mouseHook == nint.Zero)
            {
                Trace.TraceWarning($"GVAKey: SetWindowsHookEx(WH_MOUSE_LL) failed with Win32 error {Marshal.GetLastWin32Error()}.");
            }

            _winEventHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                nint.Zero,
                _winEventProc,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);

            if (_winEventHook == nint.Zero)
            {
                Trace.TraceWarning($"GVAKey: SetWinEventHook(EVENT_SYSTEM_FOREGROUND) failed with Win32 error {Marshal.GetLastWin32Error()}.");
            }

            _desktopSwitchHook = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_DESKTOPSWITCH,
                NativeMethods.EVENT_SYSTEM_DESKTOPSWITCH,
                nint.Zero,
                _winEventProc,
                0,
                0,
                NativeMethods.WINEVENT_OUTOFCONTEXT);

            if (_desktopSwitchHook == nint.Zero)
            {
                Trace.TraceWarning($"GVAKey: SetWinEventHook(EVENT_SYSTEM_DESKTOPSWITCH) failed with Win32 error {Marshal.GetLastWin32Error()}.");
            }

            SyncModifiersFromOs();
            HandleForegroundChanged(NativeMethods.GetForegroundWindow());
            _startedOk = true;
        }
        catch (Exception ex)
        {
            _startError = ex.Message;
            Trace.TraceError($"GVAKey: hook installation failed: {ex}");
        }
        finally
        {
            if (!_startedOk)
            {
                UninstallHooks();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            _started.Set();
        }
    }

    private void RunOnHookThread(Action action)
    {
        if (_disposed)
            return;

        var dispatcher = _hookDispatcher;
        if (dispatcher is null)
            return;

        if (dispatcher.CheckAccess())
        {
            action();
            return;
        }

        try
        {
            dispatcher.Invoke(action, DispatcherPriority.Normal, CancellationToken.None, HookInvokeTimeout);
        }
        catch (OperationCanceledException)
        {
            // Hook dispatcher is shutting down.
        }
        catch (InvalidOperationException)
        {
            // Hook dispatcher already shut down.
        }
        catch (TimeoutException)
        {
            // Hook thread is busy; do not freeze the UI thread waiting for it.
        }
    }

    public void SetMode(InputMode mode, bool notify = true)
    {
        RunOnHookThread(() =>
        {
            _excludedOverride = false;
            _coordinator.SetMode(mode);
            if (notify)
                ModeChanged?.Invoke(mode);
        });
    }

    public void CycleMode()
    {
        RunOnHookThread(() =>
        {
            if (_excludedOverride)
            {
                _excludedOverride = false;
                _coordinator.SetMode(InputMode.English);
            }

            var next = _coordinator.CycleMode();
            ModeChanged?.Invoke(next);
        });
    }

    public void RefreshForegroundExclusion()
    {
        RunOnHookThread(() =>
        {
            _lastForegroundHwnd = nint.Zero;
            _lastKeystrokeHwnd = nint.Zero;
            HandleForegroundChanged(NativeMethods.GetForegroundWindow());
        });
    }

    public void ResetWord() => RunOnHookThread(() => _coordinator.ResetWord());

    public void SendCharacterDirect(string text)
    {
        RunOnHookThread(() =>
        {
            _coordinator.ResetWord();
            NativeMethods.SendBackspacesAndUnicode(0, text);
        });
    }

    private void WinEventCallback(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        try
        {
            if (eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND && hwnd != nint.Zero)
                HandleForegroundChanged(hwnd);
            else if (eventType == NativeMethods.EVENT_SYSTEM_DESKTOPSWITCH)
                HandleDesktopSwitch();
        }
        catch
        {
            // Never allow managed exceptions to cross native Win32 callback boundaries.
        }
    }

    private nint MouseCallback(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                int msg = (int)wParam;
                if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN)
                {
                    _ctrlShiftArmed = false;
                    if (_hotkeyLatch.Count > 0)
                        _hotkeyLatch.PruneReleased(IsKeyAsyncDownDelegate);
                    _coordinator.ResetWord();
                }
            }
        }
        catch
        {
            // Never allow managed exceptions to break the Win32 hook chain.
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private nint KeyboardCallback(int nCode, nint wParam, nint lParam)
    {
        try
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

            bool isModifierKey = IsModifierVk(vk);
            UpdateModifierState(vk, info.scanCode, isKeyDown, isKeyUp);

            if (isKeyUp && vk == NativeMethods.VK_RMENU)
                _rightAltChordConsumed = false;

            if (isKeyUp)
                _hotkeyLatch.OnKeyUp(vk);

            // Opportunistically drop stale latches on any key transition (including modifier
            // presses/releases that return early below) when OS async state shows the key is up.
            if (_hotkeyLatch.Count > 0 && (isKeyDown || isKeyUp))
                _hotkeyLatch.PruneReleased(IsKeyAsyncDownDelegate, excludeVk: isKeyDown ? vk : null);

            // 1. Release-triggered Ctrl + Shift mode switch (cancels if any other key was pressed).
            if (Settings.SwitchHotkey == SwitchHotkeyMode.CtrlShift)
            {
                if (isKeyDown && vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT)
                {
                    ClearStaleModifiersExcept(vk);
                    if (CtrlDown && ShiftDown && !AnyAltDown && !WinDown)
                        _ctrlShiftArmed = true;
                    return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                }

                if (isKeyUp && vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT)
                {
                    if (_ctrlShiftArmed && (!CtrlDown || !ShiftDown))
                    {
                        _ctrlShiftArmed = false;
                        CycleMode();
                    }
                    return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                }

                if (isKeyDown)
                    _ctrlShiftArmed = false;
            }

            if (!isKeyDown || isModifierKey)
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

            // Re-synchronize modifiers against OS async state on every non-modifier keydown so
            // missed key-ups across UAC, Win+L, elevated windows, or AltGr can never stick.
            SyncModifiersFromOs();

            long nowTick = Environment.TickCount64;

            // Drop latches for keys whose key-up we missed or whose repeat window expired, then
            // swallow auto-repeat keydown events for a hotkey trigger key that is still held down.
            if (_hotkeyLatch.ShouldSuppressKeyDown(vk, nowTick, IsKeyAsyncDownDelegate))
                return 1;

            // 2. Alternative switch hotkeys and global utility hotkeys.
            GlobalHotkeyAction hotkeyAction = MatchGlobalHotkey(
                Settings.SwitchHotkey,
                vk,
                CtrlDown,
                ShiftDown,
                _leftAltDown,
                _rightAltDown,
                WinDown);
            if (hotkeyAction != GlobalHotkeyAction.None)
            {
                _hotkeyLatch.Latch(vk, nowTick);
                NativeMethods.SendMenuMaskKey();
                switch (hotkeyAction)
                {
                    case GlobalHotkeyAction.SwitchMode:
                        CycleMode();
                        break;
                    case GlobalHotkeyAction.QuickLookup:
                        QuickLookupRequested?.Invoke();
                        break;
                    case GlobalHotkeyAction.CharBar:
                        CharBarToggleRequested?.Invoke();
                        break;
                }
                return 1;
            }

            // Cheap safety net if a focus switch beat the out-of-context WinEvent delivery.
            // Track separately from _lastForegroundHwnd so WinEventCallback still evaluates per-app exclusion.
            nint currentFg = NativeMethods.GetForegroundWindow();
            if (currentFg != nint.Zero && currentFg != _lastKeystrokeHwnd)
            {
                _lastKeystrokeHwnd = currentFg;
                _coordinator.ResetWord();
            }

            // Do not interfere with standard Ctrl / Win / Left-Alt shortcuts (Ctrl+C/V/A/Z, Alt+Tab, Ctrl+Enter, etc.).
            if (CtrlDown || WinDown || _leftAltDown)
            {
                _coordinator.ResetWord();
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            // Navigation & editing keys reset buffer cleanly (except Backspace which pops one char).
            if (vk == NativeMethods.VK_BACK)
            {
                if (!_excludedOverride)
                {
                    var bsResult = _coordinator.HandleBackspaceWithResult();
                    if (bsResult.Handled)
                    {
                        if (NativeMethods.SendBackspacesAndUnicode(bsResult.Backspaces, bsResult.OutputText))
                            return 1; // Suppress raw VK_BACK; replacement batch already erased and updated the word.

                        _coordinator.ResetWord();
                    }
                }
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            if (vk is NativeMethods.VK_RETURN or NativeMethods.VK_TAB or NativeMethods.VK_ESCAPE or
                NativeMethods.VK_LEFT or NativeMethods.VK_RIGHT or NativeMethods.VK_UP or NativeMethods.VK_DOWN or
                NativeMethods.VK_HOME or NativeMethods.VK_END or NativeMethods.VK_PRIOR or NativeMethods.VK_NEXT or
                NativeMethods.VK_INSERT or NativeMethods.VK_CLEAR or NativeMethods.VK_DELETE)
            {
                if (!_excludedOverride && vk is NativeMethods.VK_TAB or NativeMethods.VK_RETURN)
                {
                    char boundary = vk == NativeMethods.VK_TAB ? '\t' : '\n';
                    var boundaryRes = _coordinator.ProcessChar(boundary, rightAltHeld: false);
                    if (boundaryRes.Handled)
                    {
                        string textOnly = boundaryRes.OutputText.Length > 0 && boundaryRes.OutputText[^1] == boundary
                            ? boundaryRes.OutputText[..^1]
                            : boundaryRes.OutputText;
                        _coordinator.ResetWord();
                        if (NativeMethods.SendBackspacesAndUnicode(boundaryRes.Backspaces, textOnly, (ushort)vk))
                            return 1; // Suppress raw Enter/Tab since it was appended atomically after replacement.
                        return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
                    }
                }

                _coordinator.ResetWord();
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            bool capsLock = (NativeMethods.GetKeyState(NativeMethods.VK_CAPITAL) & 0x0001) != 0;
            bool numLock = (NativeMethods.GetKeyState(NativeMethods.VK_NUMLOCK) & 0x0001) != 0;
            char? mappedChar = NativeMethods.VkToUsChar(vk, ShiftDown, capsLock, numLock);
            if (mappedChar is null)
            {
                _coordinator.ResetWord();
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            char ch = mappedChar.Value;
            KeycapTriggered?.Invoke(ch);

            // While temporarily excluded (e.g. IDE/terminal), behave like English without mutating Settings.ActiveMode.
            if (_excludedOverride)
            {
                if (_rightAltDown && Settings.EnableRightAltGlobal &&
                    GermanEngine.TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
                {
                    _coordinator.ResetWord();
                    if (!NativeMethods.SendBackspacesAndUnicode(0, altOut))
                        return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

                    MaskRightAltMenuActivation();
                    return 1;
                }

                if (InputSessionCoordinator.IsWordBoundary(ch))
                    _coordinator.ResetWord();

                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            var result = _coordinator.ProcessChar(ch, rightAltHeld: _rightAltDown);
            if (!result.Handled)
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);

            bool releaseRightAlt = _rightAltDown && result.Backspaces > 0;
            if (releaseRightAlt)
                _rightAltChordConsumed = true;

            if (!NativeMethods.SendBackspacesAndUnicode(
                    result.Backspaces,
                    result.OutputText,
                    releaseRightAlt: releaseRightAlt,
                    releaseAltGrFakeCtrl: releaseRightAlt && _altGrFakeCtrlDown))
            {
                _coordinator.ResetWord();
                return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
            }

            if (_rightAltDown)
                MaskRightAltMenuActivation();

            return 1; // Suppress original raw keystroke
        }
        catch
        {
            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }
    }

    internal static GlobalHotkeyAction MatchGlobalHotkey(
        SwitchHotkeyMode switchHotkey,
        uint vk,
        bool ctrlDown,
        bool shiftDown,
        bool leftAltDown,
        bool rightAltDown,
        bool winDown)
    {
        if (shiftDown || winDown)
            return GlobalHotkeyAction.None;

        if (switchHotkey == SwitchHotkeyMode.AltZ &&
            leftAltDown && !rightAltDown && !ctrlDown && vk == 'Z')
        {
            return GlobalHotkeyAction.SwitchMode;
        }

        bool anyAltDown = leftAltDown || rightAltDown;
        if (ctrlDown && anyAltDown)
        {
            if (switchHotkey == SwitchHotkeyMode.CtrlAltG && vk == 'G')
                return GlobalHotkeyAction.SwitchMode;
            if (vk == 'D')
                return GlobalHotkeyAction.QuickLookup;
            if (vk == 'K')
                return GlobalHotkeyAction.CharBar;
        }

        return GlobalHotkeyAction.None;
    }

    internal KeyStrokeResult ProcessCharacterVkForTest(
        uint vk,
        bool shift,
        bool capsLock,
        bool numLock,
        bool rightAltHeld = false)
    {
        char? mappedChar = NativeMethods.VkToUsChar(vk, shift, capsLock, numLock);
        if (mappedChar is null)
        {
            _coordinator.ResetWord();
            return KeyStrokeResult.PassThrough;
        }

        char ch = mappedChar.Value;
        if (_excludedOverride)
        {
            if (rightAltHeld && Settings.EnableRightAltGlobal &&
                GermanEngine.TryGlobalRightAlt(ch, char.IsUpper(ch), out string altOut))
            {
                _coordinator.ResetWord();
                return KeyStrokeResult.Replace(0, altOut);
            }

            if (InputSessionCoordinator.IsWordBoundary(ch))
                _coordinator.ResetWord();

            return KeyStrokeResult.PassThrough;
        }

        return _coordinator.ProcessChar(ch, rightAltHeld: rightAltHeld);
    }

    private void MaskRightAltMenuActivation()
    {
        if (!_rightAltChordConsumed)
        {
            _rightAltChordConsumed = true;
            NativeMethods.SendMenuMaskKey();
        }
    }

    private static bool IsModifierVk(uint vk) =>
        vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or
            NativeMethods.VK_LSHIFT or NativeMethods.VK_RSHIFT or
            NativeMethods.VK_LMENU or NativeMethods.VK_RMENU or
            NativeMethods.VK_LWIN or NativeMethods.VK_RWIN;

    private static bool IsKeyAsyncDown(int vk) =>
        (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;

    private void UpdateModifierState(uint vk, uint scanCode, bool isDown, bool isUp)
    {
        if (!isDown && !isUp)
            return;

        switch (vk)
        {
            case NativeMethods.VK_LCONTROL:
                if (scanCode == NativeMethods.ALTGR_FAKE_CTRL_SCANCODE)
                    _altGrFakeCtrlDown = isDown;
                else
                    _leftCtrlDown = isDown;
                break;
            case NativeMethods.VK_RCONTROL:
                _rightCtrlDown = isDown;
                break;
            case NativeMethods.VK_LSHIFT:
                _leftShiftDown = isDown;
                break;
            case NativeMethods.VK_RSHIFT:
                _rightShiftDown = isDown;
                break;
            case NativeMethods.VK_LMENU:
                _leftAltDown = isDown;
                break;
            case NativeMethods.VK_RMENU:
                _rightAltDown = isDown;
                if (!isDown)
                    _altGrFakeCtrlDown = false;
                break;
            case NativeMethods.VK_LWIN:
                _leftWinDown = isDown;
                break;
            case NativeMethods.VK_RWIN:
                _rightWinDown = isDown;
                break;
        }
    }

    private void ClearStaleModifiersExcept(uint currentVk)
    {
        if (currentVk != NativeMethods.VK_LCONTROL && _leftCtrlDown && !IsKeyAsyncDown(NativeMethods.VK_LCONTROL))
            _leftCtrlDown = false;
        if (currentVk != NativeMethods.VK_RCONTROL && _rightCtrlDown && !IsKeyAsyncDown(NativeMethods.VK_RCONTROL))
            _rightCtrlDown = false;
        if (currentVk != NativeMethods.VK_LSHIFT && _leftShiftDown && !IsKeyAsyncDown(NativeMethods.VK_LSHIFT))
            _leftShiftDown = false;
        if (currentVk != NativeMethods.VK_RSHIFT && _rightShiftDown && !IsKeyAsyncDown(NativeMethods.VK_RSHIFT))
            _rightShiftDown = false;
        if (currentVk != NativeMethods.VK_LMENU && _leftAltDown && !IsKeyAsyncDown(NativeMethods.VK_LMENU))
            _leftAltDown = false;
        if (currentVk != NativeMethods.VK_RMENU && _rightAltDown && !IsKeyAsyncDown(NativeMethods.VK_RMENU))
        {
            _rightAltDown = false;
            _altGrFakeCtrlDown = false;
        }
        if (currentVk != NativeMethods.VK_LWIN && _leftWinDown && !IsKeyAsyncDown(NativeMethods.VK_LWIN))
            _leftWinDown = false;
        if (currentVk != NativeMethods.VK_RWIN && _rightWinDown && !IsKeyAsyncDown(NativeMethods.VK_RWIN))
            _rightWinDown = false;
    }

    private void SyncModifiersFromOs()
    {
        _rightAltDown = IsKeyAsyncDown(NativeMethods.VK_RMENU);
        if (!_rightAltDown)
        {
            _altGrFakeCtrlDown = false;
            _rightAltChordConsumed = false;
        }

        _leftCtrlDown = !_altGrFakeCtrlDown && IsKeyAsyncDown(NativeMethods.VK_LCONTROL);
        _rightCtrlDown = IsKeyAsyncDown(NativeMethods.VK_RCONTROL);
        _leftShiftDown = IsKeyAsyncDown(NativeMethods.VK_LSHIFT);
        _rightShiftDown = IsKeyAsyncDown(NativeMethods.VK_RSHIFT);
        _leftAltDown = IsKeyAsyncDown(NativeMethods.VK_LMENU);
        _leftWinDown = IsKeyAsyncDown(NativeMethods.VK_LWIN);
        _rightWinDown = IsKeyAsyncDown(NativeMethods.VK_RWIN);

        if (!CtrlDown || !ShiftDown)
            _ctrlShiftArmed = false;
    }

    private void HandleDesktopSwitch()
    {
        _hotkeyLatch.PruneReleased(IsKeyAsyncDownDelegate);
        _coordinator.ResetWord();
        SyncModifiersFromOs();
    }

    private void HandleForegroundChanged(nint hwnd)
    {
        if (hwnd == nint.Zero || hwnd == _lastForegroundHwnd)
            return;

        _lastForegroundHwnd = hwnd;
        _lastKeystrokeHwnd = hwnd;
        _hotkeyLatch.PruneReleased(IsKeyAsyncDownDelegate);
        _coordinator.ResetWord();
        SyncModifiersFromOs();

        bool shouldExclude = false;
        if (Settings.PerAppExclusionEnabled && Settings.ExcludedApps.Count > 0)
        {
            string? exeName = NativeMethods.TryGetProcessExecutableName(hwnd);
            if (!string.IsNullOrEmpty(exeName))
            {
                shouldExclude = Settings.ExcludedApps.Any(
                    app => app is not null && string.Equals(app.Trim(), exeName, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (shouldExclude && !_excludedOverride)
        {
            _excludedOverride = true;
            if (Settings.ActiveMode != InputMode.English)
                ModeChanged?.Invoke(InputMode.English);
        }
        else if (!shouldExclude && _excludedOverride)
        {
            _excludedOverride = false;
            if (Settings.ActiveMode != InputMode.English)
                ModeChanged?.Invoke(Settings.ActiveMode);
        }
    }

    private void UninstallHooks()
    {
        if (_desktopSwitchHook != nint.Zero)
        {
            NativeMethods.UnhookWinEvent(_desktopSwitchHook);
            _desktopSwitchHook = nint.Zero;
        }
        if (_winEventHook != nint.Zero)
        {
            NativeMethods.UnhookWinEvent(_winEventHook);
            _winEventHook = nint.Zero;
        }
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

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        var dispatcher = _hookDispatcher;
        var thread = _hookThread;

        if (dispatcher is not null)
        {
            try
            {
                dispatcher.Invoke(
                    () =>
                    {
                        UninstallHooks();
                        Dispatcher.CurrentDispatcher.InvokeShutdown();
                    },
                    DispatcherPriority.Normal,
                    CancellationToken.None,
                    HookInvokeTimeout);
            }
            catch (OperationCanceledException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            catch (TimeoutException)
            {
                // Fall through: an orphaned hook exit thread is harmless.
            }
        }

        if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
            thread.Join(1500);

        _hookThread = null;
        _hookDispatcher = null;
        if (thread is null || !thread.IsAlive)
            _started.Dispose();
    }
}
