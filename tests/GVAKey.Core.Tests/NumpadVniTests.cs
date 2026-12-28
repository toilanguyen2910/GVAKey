using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class NumpadVniTests
{
    private static GvaSettings VniSettings() => new()
    {
        ActiveMode = InputMode.Vietnamese,
        VietnameseMethod = VietnameseInputMethod.Vni,
        ModernTonePlacement = true,
        MacrosEnabled = false
    };

    [Theory]
    [InlineData(0x60, '0')]
    [InlineData(0x61, '1')]
    [InlineData(0x62, '2')]
    [InlineData(0x63, '3')]
    [InlineData(0x64, '4')]
    [InlineData(0x65, '5')]
    [InlineData(0x66, '6')]
    [InlineData(0x67, '7')]
    [InlineData(0x68, '8')]
    [InlineData(0x69, '9')]
    public void Numpad_DigitVkWithNumLockOn_MapsToDigit(uint vk, char expected)
    {
        Assert.True(NumpadVniMap.TryMapDigit(vk, numLockOn: true, out char digit));
        Assert.Equal(expected, digit);
    }

    [Theory]
    [InlineData(0x60)]
    [InlineData(0x61)]
    [InlineData(0x62)]
    [InlineData(0x63)]
    [InlineData(0x64)]
    [InlineData(0x65)]
    [InlineData(0x66)]
    [InlineData(0x67)]
    [InlineData(0x68)]
    [InlineData(0x69)]
    public void Numpad_DigitVkWithNumLockOff_DoesNotMap(uint vk)
    {
        Assert.False(NumpadVniMap.TryMapDigit(vk, numLockOn: false, out char digit));
        Assert.Equal('\0', digit);
    }

    // Navigation keys that the numpad sends when NumLock is off.
    [Theory]
    [InlineData(0x2D)] // Insert (NumPad0)
    [InlineData(0x23)] // End (NumPad1)
    [InlineData(0x28)] // Down (NumPad2)
    [InlineData(0x22)] // PageDown (NumPad3)
    [InlineData(0x25)] // Left (NumPad4)
    [InlineData(0x0C)] // Clear (NumPad5)
    [InlineData(0x27)] // Right (NumPad6)
    [InlineData(0x24)] // Home (NumPad7)
    [InlineData(0x26)] // Up (NumPad8)
    [InlineData(0x21)] // PageUp (NumPad9)
    public void Numpad_NavigationVk_NeverMapsToDigit(uint vk)
    {
        Assert.False(NumpadVniMap.TryMapDigit(vk, numLockOn: true, out _));
        Assert.False(NumpadVniMap.TryMapDigit(vk, numLockOn: false, out _));
    }

    [Theory]
    [InlineData(0x35)] // top-row '5'
    [InlineData(0x5A)] // 'Z'
    [InlineData(0x6A)] // VK_MULTIPLY
    [InlineData(0x6F)] // VK_DIVIDE
    public void Numpad_NonDigitVk_NeverMaps(uint vk)
    {
        Assert.False(NumpadVniMap.TryMapDigit(vk, numLockOn: true, out _));
        Assert.False(NumpadVniMap.TryMapDigit(vk, numLockOn: false, out _));
    }

    [Theory]
    [InlineData("tie6ng1 Vie6t5", "tiếng Việt")]
    [InlineData("tru7o7ng2", "trường")]
    [InlineData("d9u7o7c5", "được")]
    public void Vni_WithNumpadDigitsAndNumLockOn_ProducesVietnamese(string physicalKeys, string expected)
    {
        string mapped = MapNumpadDigits(physicalKeys, numLockOn: true);
        Assert.Equal(expected, TestTypingHarness.TypePhrase(mapped, VniSettings()));
    }

    [Fact]
    public void Vni_WithNumLockOn_NumpadDigitsMatchTopRowDigits()
    {
        var settings = VniSettings();
        foreach (string typed in new[] { "tie6ng1 Vie6t5", "tru7o7ng2", "d9u7o7c5", "hoan2" })
        {
            string mapped = MapNumpadDigits(typed, numLockOn: true);
            Assert.Equal(
                TestTypingHarness.TypePhrase(typed, settings),
                TestTypingHarness.TypePhrase(mapped, settings));
        }
    }

    [Fact]
    public void Vni_WithNumLockOff_NumpadKeysAreIgnoredAndResetWord()
    {
        var coord = new InputSessionCoordinator(VniSettings());
        var buffer = new List<char>();
        foreach (char key in "tie6ng1")
        {
            if (key is >= '0' and <= '9')
            {
                uint vk = NumpadVniMap.VkNumPad0 + (uint)(key - '0');
                if (NumpadVniMap.TryMapDigit(vk, numLockOn: false, out char digit))
                {
                    TestTypingHarness.ApplyResult(buffer, digit, coord.ProcessChar(digit, false));
                }
                else
                {
                    // With NumLock off the hook receives a navigation key: no character,
                    // and the hook resets the current word.
                    coord.ResetWord();
                }
                continue;
            }

            TestTypingHarness.ApplyResult(buffer, key, coord.ProcessChar(key, false));
        }

        Assert.Equal("tieng", new string(buffer.ToArray()));
    }

    private static string MapNumpadDigits(string keys, bool numLockOn)
    {
        var chars = new char[keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            char key = keys[i];
            if (key is >= '0' and <= '9')
            {
                uint vk = NumpadVniMap.VkNumPad0 + (uint)(key - '0');
                if (!NumpadVniMap.TryMapDigit(vk, numLockOn, out char mapped))
                    throw new InvalidOperationException($"NumPad key {key} does not map with NumLock off.");
                chars[i] = mapped;
            }
            else
            {
                chars[i] = key;
            }
        }
        return new string(chars);
    }
}
