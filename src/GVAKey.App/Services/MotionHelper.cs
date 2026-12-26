using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GVAKey.App.Services;

public static class MotionHelper
{
    public static bool DisableForScreenshotQa { get; set; }

    public static bool IsReducedMotion => DisableForScreenshotQa || !SystemParameters.ClientAreaAnimation;

    public static KeySpline CreateEaseOutSpline() => new(0.23, 1.0, 0.32, 1.0);

    public static KeySpline CreateEaseInOutSpline() => new(0.77, 0.0, 0.175, 1.0);

    public static void AnimateOpacity(UIElement target, double to, int durationMs, double? from = null, Action? onCompleted = null)
    {
        if (DisableForScreenshotQa || durationMs <= 0)
        {
            target.BeginAnimation(UIElement.OpacityProperty, null);
            target.Opacity = to;
            onCompleted?.Invoke();
            return;
        }

        var effectiveMs = IsReducedMotion ? Math.Min(durationMs, 140) : durationMs;
        var animation = CreateEaseOutKeyFrames(to, effectiveMs, from);
        if (onCompleted is not null)
        {
            animation.Completed += (_, _) => onCompleted();
        }

        target.BeginAnimation(UIElement.OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateTranslateY(TranslateTransform transform, double to, int durationMs, double? from = null, Action? onCompleted = null)
    {
        if (DisableForScreenshotQa || durationMs <= 0)
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = to;
            onCompleted?.Invoke();
            return;
        }

        if (IsReducedMotion)
        {
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            transform.Y = 0.0;
            onCompleted?.Invoke();
            return;
        }

        var animation = CreateEaseOutKeyFrames(to, durationMs, from);
        if (onCompleted is not null)
        {
            animation.Completed += (_, _) => onCompleted();
        }

        transform.BeginAnimation(TranslateTransform.YProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateScale(ScaleTransform transform, double to, int durationMs, double? from = null)
    {
        if (DisableForScreenshotQa || durationMs <= 0)
        {
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            transform.ScaleX = to;
            transform.ScaleY = to;
            return;
        }

        if (IsReducedMotion)
        {
            transform.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            transform.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            transform.ScaleX = 1.0;
            transform.ScaleY = 1.0;
            return;
        }

        var animationX = CreateEaseOutKeyFrames(to, durationMs, from);
        var animationY = CreateEaseOutKeyFrames(to, durationMs, from);
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, animationX, HandoffBehavior.SnapshotAndReplace);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, animationY, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateBrushColor(SolidColorBrush brush, System.Windows.Media.Color to, int durationMs)
    {
        if (brush.IsFrozen)
        {
            return;
        }

        if (DisableForScreenshotQa || durationMs <= 0)
        {
            brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            brush.Color = to;
            return;
        }

        var effectiveMs = IsReducedMotion ? Math.Min(durationMs, 140) : durationMs;
        var animation = new ColorAnimation
        {
            To = to,
            Duration = new Duration(TimeSpan.FromMilliseconds(effectiveMs)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    public static void AnimateSectionEnter(FrameworkElement section, TranslateTransform translate, double offsetY = 7.0, int durationMs = 180)
    {
        if (DisableForScreenshotQa)
        {
            section.BeginAnimation(UIElement.OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            section.Opacity = 1.0;
            translate.Y = 0.0;
            return;
        }

        if (IsReducedMotion)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = 0.0;
            var opacityFrom = section.Opacity is > 0.01 and < 0.99 ? null : (double?)0.0;
            AnimateOpacity(section, 1.0, Math.Min(durationMs, 140), opacityFrom);
            return;
        }

        var isMidFade = section.Opacity is > 0.01 and < 0.99;
        var isMidSlide = Math.Abs(translate.Y) > 0.1 && Math.Abs(translate.Y) < Math.Abs(offsetY);

        AnimateOpacity(section, 1.0, durationMs, isMidFade ? null : 0.0);
        AnimateTranslateY(translate, 0.0, durationMs, isMidSlide ? null : offsetY);
    }

    public static void AnimatePopupEnter(FrameworkElement root, TranslateTransform translate, ScaleTransform? scale, double offsetY = 8.0, double startScale = 0.97, int durationMs = 180)
    {
        if (DisableForScreenshotQa)
        {
            root.BeginAnimation(UIElement.OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            root.Opacity = 1.0;
            translate.Y = 0.0;
            if (scale is not null)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1.0;
                scale.ScaleY = 1.0;
            }
            return;
        }

        if (IsReducedMotion)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = 0.0;
            if (scale is not null)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1.0;
                scale.ScaleY = 1.0;
            }
            var opacityFrom = root.Opacity is > 0.01 and < 0.99 ? null : (double?)0.0;
            AnimateOpacity(root, 1.0, Math.Min(durationMs, 140), opacityFrom);
            return;
        }

        var isMidTransition = root.Opacity is > 0.01 and < 0.99;
        AnimateOpacity(root, 1.0, durationMs, isMidTransition ? null : 0.0);
        AnimateTranslateY(translate, 0.0, durationMs, isMidTransition ? null : offsetY);
        if (scale is not null)
        {
            AnimateScale(scale, 1.0, durationMs, isMidTransition ? null : startScale);
        }
    }

    public static void AnimatePopupExit(FrameworkElement root, TranslateTransform translate, ScaleTransform? scale, double offsetY = 6.0, double endScale = 0.98, int durationMs = 135, Action? onCompleted = null)
    {
        if (DisableForScreenshotQa)
        {
            root.BeginAnimation(UIElement.OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            root.Opacity = 0.0;
            translate.Y = offsetY;
            if (scale is not null)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = endScale;
                scale.ScaleY = endScale;
            }
            onCompleted?.Invoke();
            return;
        }

        if (IsReducedMotion)
        {
            translate.BeginAnimation(TranslateTransform.YProperty, null);
            translate.Y = 0.0;
            if (scale is not null)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                scale.ScaleX = 1.0;
                scale.ScaleY = 1.0;
            }
            AnimateOpacity(root, 0.0, Math.Min(durationMs, 140), onCompleted: onCompleted);
            return;
        }

        AnimateOpacity(root, 0.0, durationMs, onCompleted: onCompleted);
        AnimateTranslateY(translate, offsetY, durationMs);
        if (scale is not null)
        {
            AnimateScale(scale, endScale, durationMs);
        }
    }

    private static DoubleAnimationUsingKeyFrames CreateEaseOutKeyFrames(double to, int durationMs, double? from)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        if (from.HasValue)
        {
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(from.Value, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        }

        animation.KeyFrames.Add(new SplineDoubleKeyFrame(
            to,
            KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(durationMs)),
            CreateEaseOutSpline()));

        return animation;
    }
}
