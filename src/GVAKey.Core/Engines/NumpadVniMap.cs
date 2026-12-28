namespace GVAKey.Core.Engines;

/// <summary>
/// Maps physical NumPad digit keys to '0'..'9' for VNI input.
/// Windows sends VK_NUMPAD0..VK_NUMPAD9 only while NumLock is on. With NumLock off the same
/// keys send navigation virtual keys (Insert, End, Down, ...), so they never become digits here.
/// </summary>
public static class NumpadVniMap
{
    public const uint VkNumPad0 = 0x60;
    public const uint VkNumPad9 = 0x69;

    public static bool TryMapDigit(uint vkCode, bool numLockOn, out char digit)
    {
        if (numLockOn && vkCode >= VkNumPad0 && vkCode <= VkNumPad9)
        {
            digit = (char)('0' + (vkCode - VkNumPad0));
            return true;
        }

        digit = '\0';
        return false;
    }
}
