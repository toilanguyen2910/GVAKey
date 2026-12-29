namespace GVAKey.Core.Engines;

/// <summary>
/// Tracks held global-hotkey trigger keys so typematic auto-repeat keydowns are suppressed
/// while the key remains physically held, without getting stuck when Win32 WH_KEYBOARD_LL
/// misses a key-up across UAC, Win+L, elevated windows, or Remote Desktop transitions.
/// </summary>
public sealed class HotkeyRepeatLatch
{
    // Slowest Windows Ease-of-Access RepeatKeys delay/rate is 2,000 ms; any gap past 2,500 ms
    // without an intervening repeat keydown is guaranteed to be a fresh key press after a missed key-up.
    public const long MaxAutoRepeatGapMs = 2500;

    private readonly Dictionary<uint, long> _latchedLastSeenTick = new();

    public int Count => _latchedLastSeenTick.Count;

    public bool IsLatched(uint vk) => _latchedLastSeenTick.ContainsKey(vk);

    public void Latch(uint vk, long tickMs)
    {
        _latchedLastSeenTick[vk] = tickMs;
    }

    public void OnKeyUp(uint vk)
    {
        _latchedLastSeenTick.Remove(vk);
    }

    public void Clear()
    {
        _latchedLastSeenTick.Clear();
    }

    /// <summary>
    /// Drops any latched key (optionally excluding a key whose keydown is currently arriving)
    /// when the OS reports that the key is no longer physically held down.
    /// </summary>
    public void PruneReleased(Func<uint, bool> isKeyDown, uint? excludeVk = null)
    {
        ArgumentNullException.ThrowIfNull(isKeyDown);

        if (_latchedLastSeenTick.Count == 0)
            return;

        // Fast zero-allocation path for the 4 global hotkeys ('D', 'K', 'Z', 'G').
        Span<uint> smallBuffer = stackalloc uint[8];
        int smallCount = 0;
        List<uint>? overflow = null;

        foreach (uint key in _latchedLastSeenTick.Keys)
        {
            if (excludeVk.HasValue && key == excludeVk.Value)
                continue;

            if (!isKeyDown(key))
            {
                if (smallCount < smallBuffer.Length)
                {
                    smallBuffer[smallCount++] = key;
                }
                else
                {
                    overflow ??= new List<uint>();
                    overflow.Add(key);
                }
            }
        }

        for (int i = 0; i < smallCount; i++)
            _latchedLastSeenTick.Remove(smallBuffer[i]);

        if (overflow is not null)
        {
            foreach (uint key in overflow)
                _latchedLastSeenTick.Remove(key);
        }
    }

    /// <summary>
    /// Evaluates a non-modifier keydown for <paramref name="vk"/>. Prunes released keys, expires
    /// stale latches whose auto-repeat window elapsed or whose OS key state is up, and returns
    /// true when this keydown is a held typematic repeat that should be swallowed.
    /// </summary>
    public bool ShouldSuppressKeyDown(uint vk, long tickMs, Func<uint, bool> isKeyDown)
    {
        ArgumentNullException.ThrowIfNull(isKeyDown);

        if (_latchedLastSeenTick.Count == 0)
            return false;

        PruneReleased(isKeyDown, excludeVk: vk);

        if (!_latchedLastSeenTick.TryGetValue(vk, out long lastTick))
            return false;

        long elapsed = tickMs - lastTick;
        if (elapsed > MaxAutoRepeatGapMs || elapsed < 0 || !isKeyDown(vk))
        {
            _latchedLastSeenTick.Remove(vk);
            return false;
        }

        _latchedLastSeenTick[vk] = tickMs;
        return true;
    }
}
