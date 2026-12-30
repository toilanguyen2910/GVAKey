using GVAKey.App.Interop;
using GVAKey.App.Services;
using GVAKey.Core.Models;

namespace GVAKey.App.Tests;

public sealed class HookAndNativeMethodsWave1Tests
{
    // -------------------------------------------------------------------------
    // H-03: Global hotkey !ShiftDown, AltGr+Z exclusion, SendCtrlC modifier state
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(SwitchHotkeyMode.AltZ, 'D', true, true, true, false, false)]
    [InlineData(SwitchHotkeyMode.AltZ, 'K', true, true, true, false, false)]
    [InlineData(SwitchHotkeyMode.CtrlAltG, 'G', true, true, true, false, false)]
    [InlineData(SwitchHotkeyMode.AltZ, 'Z', false, true, true, false, false)]
    public void H03_MatchGlobalHotkey_RejectsShiftModifiedChords(
        SwitchHotkeyMode mode,
        char vkChar,
        bool ctrlDown,
        bool shiftDown,
        bool leftAltDown,
        bool rightAltDown,
        bool winDown)
    {
        var action = KeyboardHookService.MatchGlobalHotkey(
            mode,
            vkChar,
            ctrlDown,
            shiftDown,
            leftAltDown,
            rightAltDown,
            winDown);

        Assert.Equal(GlobalHotkeyAction.None, action);
    }

    [Fact]
    public void H03_MatchGlobalHotkey_ExcludesAltGrZ_AndMatchesValidChords()
    {
        // AltGr+Z: rightAltDown=true, leftAltDown=false, ctrlDown=false -> must NOT trigger Alt+Z switch
        Assert.Equal(
            GlobalHotkeyAction.None,
            KeyboardHookService.MatchGlobalHotkey(
                SwitchHotkeyMode.AltZ,
                'Z',
                ctrlDown: false,
                shiftDown: false,
                leftAltDown: false,
                rightAltDown: true,
                winDown: false));

        // Left Alt+Z -> SwitchMode
        Assert.Equal(
            GlobalHotkeyAction.SwitchMode,
            KeyboardHookService.MatchGlobalHotkey(
                SwitchHotkeyMode.AltZ,
                'Z',
                ctrlDown: false,
                shiftDown: false,
                leftAltDown: true,
                rightAltDown: false,
                winDown: false));

        // Ctrl+Alt+G -> SwitchMode
        Assert.Equal(
            GlobalHotkeyAction.SwitchMode,
            KeyboardHookService.MatchGlobalHotkey(
                SwitchHotkeyMode.CtrlAltG,
                'G',
                ctrlDown: true,
                shiftDown: false,
                leftAltDown: true,
                rightAltDown: false,
                winDown: false));

        // Ctrl+Alt+D -> QuickLookup; Ctrl+Alt+K -> CharBar
        Assert.Equal(
            GlobalHotkeyAction.QuickLookup,
            KeyboardHookService.MatchGlobalHotkey(
                SwitchHotkeyMode.CtrlShift,
                'D',
                ctrlDown: true,
                shiftDown: false,
                leftAltDown: true,
                rightAltDown: false,
                winDown: false));

        Assert.Equal(
            GlobalHotkeyAction.CharBar,
            KeyboardHookService.MatchGlobalHotkey(
                SwitchHotkeyMode.CtrlShift,
                'K',
                ctrlDown: true,
                shiftDown: false,
                leftAltDown: false,
                rightAltDown: true,
                winDown: false));
    }

    [Fact]
    public void H03_SendCtrlC_PreservesAndRestoresModifiers_AndChecksSendInputCount()
    {
        NativeMethods.INPUT[]? captured = null;

        // 1. Ctrl+Alt held (LCONTROL + LMENU): must release LMENU, send C, restore LMENU, keep LCONTROL down
        bool ok1 = NativeMethods.SendCtrlC(
            vk => vk is NativeMethods.VK_LCONTROL or NativeMethods.VK_LMENU,
            inputs =>
            {
                captured = inputs;
                return (uint)inputs.Length;
            });

        Assert.True(ok1);
        Assert.NotNull(captured);
        Assert.Equal(4, captured!.Length);
        Assert.Equal(((ushort)NativeMethods.VK_LMENU, NativeMethods.KEYEVENTF_KEYUP), (captured[0].U.ki.wVk, captured[0].U.ki.dwFlags));
        Assert.Equal(((ushort)'C', 0u), (captured[1].U.ki.wVk, captured[1].U.ki.dwFlags));
        Assert.Equal(((ushort)'C', NativeMethods.KEYEVENTF_KEYUP), (captured[2].U.ki.wVk, captured[2].U.ki.dwFlags));
        Assert.Equal(((ushort)NativeMethods.VK_LMENU, 0u), (captured[3].U.ki.wVk, captured[3].U.ki.dwFlags));

        // 2. Only LMENU held (synthetic Ctrl needed) + RSHIFT held: synthetic Ctrl pressed BEFORE Alt release, restored AFTER Alt restore
        bool ok2 = NativeMethods.SendCtrlC(
            vk => vk is NativeMethods.VK_LMENU or NativeMethods.VK_RSHIFT,
            inputs =>
            {
                captured = inputs;
                return (uint)inputs.Length;
            });

        Assert.True(ok2);
        Assert.Equal(8, captured!.Length);
        Assert.Equal(((ushort)NativeMethods.VK_LCONTROL, 0u), (captured[0].U.ki.wVk, captured[0].U.ki.dwFlags));
        Assert.Equal(((ushort)NativeMethods.VK_LMENU, NativeMethods.KEYEVENTF_KEYUP), (captured[1].U.ki.wVk, captured[1].U.ki.dwFlags));
        Assert.Equal(((ushort)NativeMethods.VK_RSHIFT, NativeMethods.KEYEVENTF_KEYUP), (captured[2].U.ki.wVk, captured[2].U.ki.dwFlags));
        Assert.Equal((ushort)'C', captured[3].U.ki.wVk);
        Assert.Equal((ushort)'C', captured[4].U.ki.wVk);
        Assert.Equal(((ushort)NativeMethods.VK_LMENU, 0u), (captured[5].U.ki.wVk, captured[5].U.ki.dwFlags));
        Assert.Equal(((ushort)NativeMethods.VK_RSHIFT, 0u), (captured[6].U.ki.wVk, captured[6].U.ki.dwFlags));
        Assert.Equal(((ushort)NativeMethods.VK_LCONTROL, NativeMethods.KEYEVENTF_KEYUP), (captured[7].U.ki.wVk, captured[7].U.ki.dwFlags));

        // 3. UIPI blocked (0 returned) or partial injection returns false
        Assert.False(NativeMethods.SendCtrlC(_ => false, _ => 0u));
        Assert.False(NativeMethods.SendCtrlC(_ => false, inputs => (uint)inputs.Length - 1));
    }

    // -------------------------------------------------------------------------
    // H-04: VkToUsChar numpad operators + VK_OEM_102 + ResetWord on null mapping
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(0x6Au, '*')]
    [InlineData(0x6Bu, '+')]
    [InlineData(0x6Cu, ',')]
    [InlineData(0x6Du, '-')]
    [InlineData(0x6Eu, '.')]
    [InlineData(0x6Fu, '/')]
    public void H04_VkToUsChar_MapsNumpadOperatorsRegardlessOfLockOrShift(uint vk, char expected)
    {
        Assert.Equal(expected, NativeMethods.VkToUsChar(vk, shift: false, capsLock: false, numLock: false));
        Assert.Equal(expected, NativeMethods.VkToUsChar(vk, shift: true, capsLock: false, numLock: true));
    }

    [Fact]
    public void H04_VkToUsChar_MapsOem102()
    {
        Assert.Equal('\\', NativeMethods.VkToUsChar(0xE2, shift: false, capsLock: false));
        Assert.Equal('|', NativeMethods.VkToUsChar(0xE2, shift: true, capsLock: false));
    }

    [Fact]
    public void H04_KeyboardHookService_NumpadOperatorsAndUnmappedVkResetWordBuffer()
    {
        // 1. Vietnamese: tieeng + Numpad '.' (0x6E) + s -> "tiêng.s" (not "tiếng")
        using (var viHook = new KeyboardHookService(new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableEnglishRestore = true,
            MacrosEnabled = false
        }))
        {
            string outVi = SimulateVks(viHook, ['T', 'I', 'E', 'E', 'N', 'G', 0x6Eu, 'S']);
            Assert.Equal("tiêng.s", outVi);
        }

        // 2. Vietnamese: tieeng + VK_F1 (0x70, unmapped) + s -> "tiêngs" (ResetWord fired on null)
        using (var viF1Hook = new KeyboardHookService(new GvaSettings
        {
            ActiveMode = InputMode.Vietnamese,
            VietnameseMethod = VietnameseInputMethod.Telex,
            EnableEnglishRestore = true,
            MacrosEnabled = false
        }))
        {
            string outF1 = SimulateVks(viF1Hook, ['T', 'I', 'E', 'E', 'N', 'G', 0x70u, 'S']);
            Assert.Equal("tiêngs", outF1);
        }

        // 3. German: a + Numpad '+' (0x6B) + e -> "a+e" (not "ä")
        using (var deHook = new KeyboardHookService(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            MacrosEnabled = false
        }))
        {
            string outDe = SimulateVks(deHook, ['A', 0x6Bu, 'E']);
            Assert.Equal("a+e", outDe);
        }

        // 4. German macro: mfg + Numpad '+' (0x6B) -> "Mit freundlichen Grüßen+"
        using (var macroHook = new KeyboardHookService(new GvaSettings
        {
            ActiveMode = InputMode.German,
            GermanLayout = GermanLayoutMode.SmartTelex,
            MacrosEnabled = true
        }))
        {
            string outMacro = SimulateVks(macroHook, ['M', 'F', 'G', 0x6Bu]);
            Assert.Equal("Mit freundlichen Grüßen+", outMacro);
        }
    }

    private static string SimulateVks(KeyboardHookService hook, uint[] vks)
    {
        var buffer = new List<char>(vks.Length);
        foreach (uint vk in vks)
        {
            char? ch = NativeMethods.VkToUsChar(vk, shift: false, capsLock: false, numLock: true);
            var res = hook.ProcessCharacterVkForTest(vk, shift: false, capsLock: false, numLock: true);
            if (!res.Handled)
            {
                if (ch is not null)
                    buffer.Add(ch.Value);
                continue;
            }

            int removeCount = Math.Min(res.Backspaces, buffer.Count);
            if (removeCount > 0)
                buffer.RemoveRange(buffer.Count - removeCount, removeCount);
            buffer.AddRange(res.OutputText);
        }
        return new string(buffer.ToArray());
    }
}
