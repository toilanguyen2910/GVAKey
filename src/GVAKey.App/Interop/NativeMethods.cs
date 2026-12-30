using System.IO;
using System.Runtime.InteropServices;
using GVAKey.Core.Engines;

namespace GVAKey.App.Interop;

internal static class NativeMethods
{
    internal const int WH_KEYBOARD_LL = 13;
    internal const int WH_MOUSE_LL = 14;

    internal const int WM_KEYDOWN = 0x0100;
    internal const int WM_KEYUP = 0x0101;
    internal const int WM_SYSKEYDOWN = 0x0104;
    internal const int WM_SYSKEYUP = 0x0105;
    internal const int WM_LBUTTONDOWN = 0x0201;
    internal const int WM_RBUTTONDOWN = 0x0204;
    internal const int WM_MBUTTONDOWN = 0x0207;

    internal const uint LLKHF_LOWER_IL_INJECTED = 0x02;
    internal const uint LLKHF_INJECTED = 0x10;
    internal const uint ALTGR_FAKE_CTRL_SCANCODE = 0x21D;

    internal const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    internal const uint EVENT_SYSTEM_DESKTOPSWITCH = 0x0020;
    internal const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    internal const int VK_BACK = 0x08;
    internal const int VK_TAB = 0x09;
    internal const int VK_CLEAR = 0x0C;
    internal const int VK_RETURN = 0x0D;
    internal const int VK_SHIFT = 0x10;
    internal const int VK_CONTROL = 0x11;
    internal const int VK_MENU = 0x12;
    internal const int VK_CAPITAL = 0x14;
    internal const int VK_ESCAPE = 0x1B;
    internal const int VK_SPACE = 0x20;
    internal const int VK_PRIOR = 0x21;
    internal const int VK_NEXT = 0x22;
    internal const int VK_END = 0x23;
    internal const int VK_HOME = 0x24;
    internal const int VK_LEFT = 0x25;
    internal const int VK_UP = 0x26;
    internal const int VK_RIGHT = 0x27;
    internal const int VK_DOWN = 0x28;
    internal const int VK_INSERT = 0x2D;
    internal const int VK_DELETE = 0x2E;
    internal const int VK_LWIN = 0x5B;
    internal const int VK_RWIN = 0x5C;
    internal const int VK_LSHIFT = 0xA0;
    internal const int VK_RSHIFT = 0xA1;
    internal const int VK_LCONTROL = 0xA2;
    internal const int VK_RCONTROL = 0xA3;
    internal const int VK_LMENU = 0xA4;
    internal const int VK_RMENU = 0xA5;
    internal const int VK_NUMLOCK = 0x90;
    internal const ushort VK_MENU_MASK = 0xFF;

    internal const uint INPUT_KEYBOARD = 1;
    internal const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    internal const uint KEYEVENTF_KEYUP = 0x0002;
    internal const uint KEYEVENTF_UNICODE = 0x0004;

    internal const uint SDDL_REVISION_1 = 1;
    internal const uint SE_KERNEL_OBJECT = 6;
    internal const uint DACL_SECURITY_INFORMATION = 0x00000004;
    internal const uint LABEL_SECURITY_INFORMATION = 0x00000010;
    internal const int ERROR_ACCESS_DENIED = 5;
    internal const int ERROR_ALREADY_EXISTS = 183;

    internal const int GWL_EXSTYLE = -20;
    internal const int WS_EX_TOOLWINDOW = 0x00000080;
    internal const int WS_EX_NOACTIVATE = 0x08000000;

    internal const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    internal const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    internal const int DWMWCP_ROUND = 2;

    internal delegate nint LowLevelHookProc(int nCode, nint wParam, nint lParam);

    internal delegate void WinEventDelegate(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime);

    [StructLayout(LayoutKind.Sequential)]
    internal struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SECURITY_ATTRIBUTES
    {
        public int nLength;
        public nint lpSecurityDescriptor;
        [MarshalAs(UnmanagedType.Bool)]
        public bool bInheritHandle;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    internal static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint SetWinEventHook(
        uint eventMin,
        uint eventMax,
        nint hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc,
        uint idProcess,
        uint idThread,
        uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWinEvent(nint hWinEventHook);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint OpenProcess(
        uint dwDesiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle,
        uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(nint hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint LocalFree(nint hMem);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    internal static extern nint CreateMutexW(
        ref SECURITY_ATTRIBUTES lpMutexAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bInitialOwner,
        string? lpName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    internal static extern nint CreateEventW(
        ref SECURITY_ATTRIBUTES lpEventAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool bManualReset,
        [MarshalAs(UnmanagedType.Bool)] bool bInitialState,
        string? lpName);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string stringSecurityDescriptor,
        uint stringSDRevision,
        out nint securityDescriptor,
        out uint securityDescriptorSize);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool ConvertSecurityDescriptorToStringSecurityDescriptorW(
        nint securityDescriptor,
        uint requestedStringSDRevision,
        uint securityInformation,
        out nint stringSecurityDescriptor,
        out uint stringSecurityDescriptorLen);

    [DllImport("advapi32.dll", ExactSpelling = true)]
    internal static extern uint GetSecurityInfo(
        SafeHandle handle,
        uint objectType,
        uint securityInfo,
        out nint ppsidOwner,
        out nint ppsidGroup,
        out nint ppDacl,
        out nint ppSacl,
        out nint ppSecurityDescriptor);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool QueryFullProcessImageName(
        nint hProcess,
        uint dwFlags,
        char[] lpExeName,
        ref uint lpdwSize);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    internal static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    internal static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    internal static void ApplyDarkWindowChrome(nint hwnd)
    {
        try
        {
            int dark = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            int round = DWMWCP_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Ignore on older Windows builds without DWM dark/corner attributes.
        }
    }

    internal static void MakeNoActivateToolWindow(nint hwnd)
    {
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW);
    }

    internal static string? TryGetProcessExecutableName(nint hwnd)
    {
        if (hwnd == nint.Zero)
            return null;

        _ = GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0)
            return null;

        nint hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProcess == nint.Zero)
            return null;

        try
        {
            var buffer = new char[1024];
            uint size = (uint)buffer.Length;
            if (!QueryFullProcessImageName(hProcess, 0, buffer, ref size) || size == 0)
                return null;

            string fullPath = new(buffer, 0, (int)size);
            return Path.GetFileName(fullPath);
        }
        finally
        {
            CloseHandle(hProcess);
        }
    }

    internal static char? VkToUsChar(uint vkCode, bool shift, bool capsLock, bool numLock = false)
    {
        if (NumpadVniMap.TryMapDigit(vkCode, numLock, out char numpadDigit))
            return numpadDigit;

        if (vkCode is >= 0x41 and <= 0x5A) // A..Z
        {
            bool upper = shift ^ capsLock;
            char baseChar = (char)vkCode;
            return upper ? baseChar : char.ToLowerInvariant(baseChar);
        }

        if (vkCode is >= 0x30 and <= 0x39) // 0..9
        {
            return shift
                ? ")!@#$%^&*("[ (int)(vkCode - 0x30) ]
                : (char)vkCode;
        }

        return vkCode switch
        {
            0x20 => ' ',
            0x6A => '*',
            0x6B => '+',
            0x6C => ',',
            0x6D => '-',
            0x6E => '.',
            0x6F => '/',
            0xBA => shift ? ':' : ';',
            0xBB => shift ? '+' : '=',
            0xBC => shift ? '<' : ',',
            0xBD => shift ? '_' : '-',
            0xBE => shift ? '>' : '.',
            0xBF => shift ? '?' : '/',
            0xC0 => shift ? '~' : '`',
            0xDB => shift ? '{' : '[',
            0xDC => shift ? '|' : '\\',
            0xDD => shift ? '}' : ']',
            0xDE => shift ? '"' : '\'',
            0xE2 => shift ? '|' : '\\',
            _ => null
        };
    }

    internal static bool SendBackspacesAndUnicode(
        int backspaces,
        string text,
        ushort trailingVk = 0,
        bool releaseRightAlt = false,
        bool releaseAltGrFakeCtrl = false)
    {
        int bsCount = Math.Max(0, backspaces);
        if (bsCount == 0 && string.IsNullOrEmpty(text) && trailingVk == 0)
            return true;

        int altReleaseCount = releaseRightAlt ? (releaseAltGrFakeCtrl ? 4 : 3) : 0;
        int capacity = altReleaseCount + bsCount * 2 + text.Length * 2 + (trailingVk != 0 ? 2 : 0);
        var inputs = new INPUT[capacity];
        int idx = 0;

        if (releaseRightAlt)
        {
            // Mask menu-bar activation and release Right Alt before VK_BACK so target apps do not run Alt+Backspace (Undo).
            inputs[idx++] = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_MENU_MASK } } };
            inputs[idx++] = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_MENU_MASK, dwFlags = KEYEVENTF_KEYUP } } };
            inputs[idx++] = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_RMENU, dwFlags = KEYEVENTF_KEYUP | KEYEVENTF_EXTENDEDKEY } } };
            if (releaseAltGrFakeCtrl)
                inputs[idx++] = new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LCONTROL, dwFlags = KEYEVENTF_KEYUP } } };
        }

        for (int i = 0; i < bsCount; i++)
        {
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_BACK } }
            };
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_BACK, dwFlags = KEYEVENTF_KEYUP } }
            };
        }

        foreach (char unit in text)
        {
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = unit,
                        dwFlags = KEYEVENTF_UNICODE
                    }
                }
            };
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = unit,
                        dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP
                    }
                }
            };
        }

        if (trailingVk != 0)
        {
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = trailingVk } }
            };
            inputs[idx++] = new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion { ki = new KEYBDINPUT { wVk = trailingVk, dwFlags = KEYEVENTF_KEYUP } }
            };
        }

        uint sent = SendInput((uint)idx, inputs, Marshal.SizeOf<INPUT>());
        return sent == (uint)idx;
    }

    internal static void SendMenuMaskKey()
    {
        var inputs = new INPUT[2];
        inputs[0] = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_MENU_MASK } }
        };
        inputs[1] = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_MENU_MASK, dwFlags = KEYEVENTF_KEYUP } }
        };
        SendInput(2, inputs, Marshal.SizeOf<INPUT>());
    }

    internal static bool SendCtrlC() =>
        SendCtrlC(
            static vk => (GetAsyncKeyState(vk) & 0x8000) != 0,
            static inputs => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()));

    internal static bool SendCtrlC(Func<int, bool> isKeyDown, Func<INPUT[], uint> sendInput)
    {
        // Hold Ctrl before releasing physically-held modifiers (from Ctrl+Alt+D) so target apps
        // never activate menu bars and always receive Ctrl+C; then restore physically-held modifiers.
        bool lCtrl = isKeyDown(VK_LCONTROL);
        bool rCtrl = isKeyDown(VK_RCONTROL);
        bool lAlt = isKeyDown(VK_LMENU);
        bool rAlt = isKeyDown(VK_RMENU);
        bool lShift = isKeyDown(VK_LSHIFT);
        bool rShift = isKeyDown(VK_RSHIFT);

        var inputs = new List<INPUT>(12);
        bool pressedSyntheticCtrl = !lCtrl && !rCtrl;
        if (pressedSyntheticCtrl)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LCONTROL } } });

        if (lAlt)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LMENU, dwFlags = KEYEVENTF_KEYUP } } });
        if (rAlt)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_RMENU, dwFlags = KEYEVENTF_KEYUP | KEYEVENTF_EXTENDEDKEY } } });
        if (lShift)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LSHIFT, dwFlags = KEYEVENTF_KEYUP } } });
        if (rShift)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_RSHIFT, dwFlags = KEYEVENTF_KEYUP } } });

        inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = 'C' } } });
        inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = 'C', dwFlags = KEYEVENTF_KEYUP } } });

        if (lAlt)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LMENU } } });
        if (rAlt)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_RMENU, dwFlags = KEYEVENTF_EXTENDEDKEY } } });
        if (lShift)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LSHIFT } } });
        if (rShift)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_RSHIFT } } });

        if (pressedSyntheticCtrl)
            inputs.Add(new INPUT { type = INPUT_KEYBOARD, U = new InputUnion { ki = new KEYBDINPUT { wVk = VK_LCONTROL, dwFlags = KEYEVENTF_KEYUP } } });

        INPUT[] array = inputs.ToArray();
        uint sent = sendInput(array);
        return sent == (uint)array.Length;
    }
}
