namespace GVAKey.Core.Services;

public static class NewYear2027EffectPolicy
{
    public static readonly DateOnly StartDate = new(2026, 12, 31);
    public static readonly DateOnly EndDate = new(2027, 1, 15);

    public static bool IsActiveWindow(DateTime localNow)
    {
        var today = DateOnly.FromDateTime(localNow);
        return today >= StartDate && today <= EndDate;
    }

    public static bool ShouldShowBadge(bool featureEnabled, DateTime localNow) =>
        featureEnabled && IsActiveWindow(localNow);

    public static bool ShouldPlayIntro(
        bool featureEnabled,
        bool alreadySeen,
        bool reducedMotion,
        DateTime localNow) =>
        featureEnabled && !alreadySeen && !reducedMotion && IsActiveWindow(localNow);
}
