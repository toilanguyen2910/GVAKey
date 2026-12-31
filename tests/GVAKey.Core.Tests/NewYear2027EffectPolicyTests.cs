using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class NewYear2027EffectPolicyTests
{
    [Theory]
    [InlineData(2026, 12, 30, false)]
    [InlineData(2026, 12, 31, true)]
    [InlineData(2027, 1, 1, true)]
    [InlineData(2027, 1, 15, true)]
    [InlineData(2027, 1, 16, false)]
    public void IsActiveWindow_MatchesExpectedDateRange(int year, int month, int day, bool expected)
    {
        var date = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Local);
        Assert.Equal(expected, NewYear2027EffectPolicy.IsActiveWindow(date));
    }

    [Theory]
    [InlineData(true, 2027, 1, 1, true)]
    [InlineData(false, 2027, 1, 1, false)]
    [InlineData(true, 2027, 1, 16, false)]
    [InlineData(true, 2026, 12, 30, false)]
    public void ShouldShowBadge_RespectsToggleAndWindow(bool enabled, int year, int month, int day, bool expected)
    {
        var date = new DateTime(year, month, day, 0, 30, 0, DateTimeKind.Local);
        Assert.Equal(expected, NewYear2027EffectPolicy.ShouldShowBadge(enabled, date));
    }

    [Theory]
    [InlineData(true, false, false, 2027, 1, 1, true)]
    [InlineData(false, false, false, 2027, 1, 1, false)]
    [InlineData(true, true, false, 2027, 1, 1, false)]
    [InlineData(true, false, true, 2027, 1, 1, false)]
    [InlineData(true, false, false, 2027, 1, 16, false)]
    public void ShouldPlayIntro_RespectsAllGuards(
        bool enabled,
        bool alreadySeen,
        bool reducedMotion,
        int year,
        int month,
        int day,
        bool expected)
    {
        var date = new DateTime(year, month, day, 0, 30, 0, DateTimeKind.Local);
        Assert.Equal(expected, NewYear2027EffectPolicy.ShouldPlayIntro(enabled, alreadySeen, reducedMotion, date));
    }

    [Fact]
    public void SettingsStore_DefaultsAndPersistsNewYear2027Flags()
    {
        var defaults = new GvaSettings();
        Assert.True(defaults.EnableNewYear2027Effect);
        Assert.False(defaults.HasSeenNewYear2027Intro);

        string dir = Path.Combine(Path.GetTempPath(), $"gvakey_ny2027_{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "settings.json");
        try
        {
            Directory.CreateDirectory(dir);

            // Legacy settings JSON without the new properties must stay enabled and unseen.
            File.WriteAllText(path, """{"ActiveMode": 1}""");
            var legacy = SettingsStore.Load(path);
            Assert.True(legacy.EnableNewYear2027Effect);
            Assert.False(legacy.HasSeenNewYear2027Intro);

            var updated = new GvaSettings
            {
                EnableNewYear2027Effect = false,
                HasSeenNewYear2027Intro = true
            };
            Assert.True(SettingsStore.TrySave(updated, path));

            var reloaded = SettingsStore.Load(path);
            Assert.False(reloaded.EnableNewYear2027Effect);
            Assert.True(reloaded.HasSeenNewYear2027Intro);
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
        }
    }
}
