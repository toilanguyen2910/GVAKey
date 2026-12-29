using GVAKey.Core.Engines;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class HotkeyRepeatLatchTests
{
    private const uint VkD = 'D';
    private const uint VkK = 'K';
    private const uint VkZ = 'Z';
    private const uint VkLShift = 0xA0;

    [Fact]
    public void HeldHotkey_SuppressesContinuousAutoRepeatEvenAcrossLongHoldAndFocusChange()
    {
        var latch = new HotkeyRepeatLatch();
        var downKeys = new HashSet<uint> { VkD };

        latch.Latch(VkD, tickMs: 1_000);

        // Quick Lookup calls Activate() while user still holds D -> foreground prune keeps latch.
        latch.PruneReleased(downKeys.Contains);
        Assert.True(latch.IsLatched(VkD));

        // Initial Windows repeat delay (e.g. 500 ms), then 30 Hz typematic repeats for 6 full seconds.
        long tick = 1_500;
        Assert.True(latch.ShouldSuppressKeyDown(VkD, tick, downKeys.Contains));

        for (int i = 0; i < 180; i++)
        {
            tick += 33;
            Assert.True(latch.ShouldSuppressKeyDown(VkD, tick, downKeys.Contains));
        }

        // Normal key-up releases immediately; fresh press 25 ms later is NOT suppressed.
        downKeys.Remove(VkD);
        latch.OnKeyUp(VkD);
        Assert.False(latch.IsLatched(VkD));

        downKeys.Add(VkD);
        Assert.False(latch.ShouldSuppressKeyDown(VkD, tick + 25, downKeys.Contains));
    }

    [Fact]
    public void MissedKeyUp_PrunedOnModifierOrOtherKeyTransitionBeforeSameKeyPressedAgain()
    {
        var latch = new HotkeyRepeatLatch();
        var downKeys = new HashSet<uint> { VkD };

        latch.Latch(VkD, tickMs: 1_000);

        // Key-up for D was swallowed by an elevated window / UAC.
        downKeys.Clear();

        // User presses Shift (or Ctrl/Alt) before pressing D again within 400 ms:
        // KeyboardCallback runs PruneReleased(excludeVk: VkLShift) on modifier keydown.
        downKeys.Add(VkLShift);
        latch.PruneReleased(downKeys.Contains, excludeVk: VkLShift);
        Assert.False(latch.IsLatched(VkD));

        // Subsequent D press goes through cleanly instead of getting eaten.
        downKeys.Add(VkD);
        Assert.False(latch.ShouldSuppressKeyDown(VkD, tickMs: 1_400, downKeys.Contains));
    }

    [Fact]
    public void MissedKeyUp_PrunedOnDesktopSwitchForegroundChangeOrMouseClick()
    {
        var latch = new HotkeyRepeatLatch();
        var downKeys = new HashSet<uint> { VkK };

        latch.Latch(VkK, tickMs: 2_000);

        // UAC secure desktop / Win+L / click back occurs after user released K.
        downKeys.Clear();
        latch.PruneReleased(downKeys.Contains);

        Assert.Equal(0, latch.Count);

        // User presses K 150 ms later -> not suppressed.
        downKeys.Add(VkK);
        Assert.False(latch.ShouldSuppressKeyDown(VkK, tickMs: 2_150, downKeys.Contains));
    }

    [Fact]
    public void MissedKeyUp_WithZeroIntermediateEvents_ExpiresAfterMaxAutoRepeatGap()
    {
        var latch = new HotkeyRepeatLatch();
        var downKeys = new HashSet<uint> { VkZ };

        latch.Latch(VkZ, tickMs: 5_000);

        // Key-up for Z was missed and no mouse/modifier/focus event arrived in between;
        // user presses Z directly after MaxAutoRepeatGapMs.
        long freshPressTick = 5_000 + HotkeyRepeatLatch.MaxAutoRepeatGapMs + 1;
        Assert.False(latch.ShouldSuppressKeyDown(VkZ, freshPressTick, downKeys.Contains));
        Assert.False(latch.IsLatched(VkZ));
    }

    [Fact]
    public void ShouldSuppressKeyDown_DropsLatchWhenOsReportsTriggerKeyIsNotDown()
    {
        var latch = new HotkeyRepeatLatch();
        latch.Latch(VkD, tickMs: 1_000);

        // Synthetic / IME / non-held keydown where GetAsyncKeyState reports key is up.
        Assert.False(latch.ShouldSuppressKeyDown(VkD, tickMs: 1_100, _ => false));
        Assert.False(latch.IsLatched(VkD));
    }

    [Fact]
    public void PruneReleased_HandlesMultipleAndOverflowLatchedKeysIndependently()
    {
        var latch = new HotkeyRepeatLatch();
        var downKeys = new HashSet<uint> { 101u, 111u };

        for (uint vk = 100; vk < 114; vk++)
            latch.Latch(vk, tickMs: 1_000);

        Assert.Equal(14, latch.Count);

        latch.PruneReleased(downKeys.Contains, excludeVk: 105u);

        // Only keys physically down (101, 111) plus the excluded active keydown (105) remain.
        Assert.Equal(3, latch.Count);
        Assert.True(latch.IsLatched(101u));
        Assert.True(latch.IsLatched(105u));
        Assert.True(latch.IsLatched(111u));
    }
}
