using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;
using MediaPen = System.Windows.Media.Pen;
using MediaPoint = System.Windows.Point;

namespace GVAKey.App.Views;

/// <summary>
/// Lightweight UI-thread firework particle layer using DrawingContext.
/// Hooks CompositionTarget.Rendering only while bursts are active (0% idle CPU).
/// </summary>
public sealed class NewYear2027FireworkLayer : FrameworkElement
{
    private readonly struct TrailPoint(double x, double y)
    {
        public readonly double X = x;
        public readonly double Y = y;
    }

    private sealed class Spark
    {
        public double X;
        public double Y;
        public double Vx;
        public double Vy;
        public double Life;
        public double MaxLife;
        public double Size;
        public double TwinklePhase;
        public int ColorIndex;
        public readonly List<TrailPoint> Trail = new(6);
    }

    private sealed class BurstFlash
    {
        public double X;
        public double Y;
        public double Life;
        public double MaxLife;
        public double MaxRadius;
    }

    private sealed class ScheduledBurst(double delaySeconds, double normX, double normY, int count, int seedOffset)
    {
        public readonly double DelaySeconds = delaySeconds;
        public readonly double NormX = normX;
        public readonly double NormY = normY;
        public readonly int Count = count;
        public readonly int SeedOffset = seedOffset;
        public bool Fired;
    }

    private static readonly MediaColor[] Palette =
    [
        MediaColor.FromRgb(0xD8, 0x92, 0x32), // Braun amber
        MediaColor.FromRgb(0xE2, 0xA1, 0x45), // Warm amber
        MediaColor.FromRgb(0xF1, 0xC7, 0x7D), // Champagne gold
        MediaColor.FromRgb(0xFF, 0xEE, 0xC7), // Soft ivory glow
        MediaColor.FromRgb(0xED, 0xED, 0xED)  // Crisp graphite-white spark
    ];

    private static readonly SolidColorBrush[] CoreBrushes = CreateFrozenBrushes(Palette);
    private static readonly MediaBrush FlashBrush = CreateFlashBrush();

    private readonly List<Spark> _sparks = [];
    private readonly List<BurstFlash> _flashes = [];
    private readonly List<ScheduledBurst> _schedule = [];

    private bool _renderingHooked;
    private double _elapsed;
    private long _lastTicks;
    private int _runSeed;
    private Action? _onAllFinished;

    public NewYear2027FireworkLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
    }

    public bool IsActive => _sparks.Count > 0 || _flashes.Count > 0 || _schedule.Any(s => !s.Fired);

    public void StartVolley(Action? onAllFinished = null)
    {
        Stop();
        _onAllFinished = onAllFinished;
        _runSeed = Environment.TickCount;
        _elapsed = 0.0;
        _lastTicks = Stopwatch.GetTimestamp();

        _schedule.Add(new ScheduledBurst(0.00, 0.36, 0.28, 48, 11));
        _schedule.Add(new ScheduledBurst(0.26, 0.80, 0.24, 46, 29));
        _schedule.Add(new ScheduledBurst(0.54, 0.58, 0.19, 42, 53));
        _schedule.Add(new ScheduledBurst(0.88, 0.70, 0.40, 28, 71));

        FireDueBursts();
        HookRendering();
        InvalidateVisual();
    }

    /// <summary>
    /// Synchronously seeds and advances a deterministic volley frame for visual QA capture.
    /// </summary>
    public void SeedPreviewFrame(double advanceSeconds = 0.46)
    {
        Stop();
        _runSeed = 20270101;
        _elapsed = 0.0;

        _schedule.Add(new ScheduledBurst(0.00, 0.36, 0.28, 48, 11));
        _schedule.Add(new ScheduledBurst(0.14, 0.80, 0.24, 46, 29));
        _schedule.Add(new ScheduledBurst(0.28, 0.58, 0.19, 42, 53));

        const double step = 1.0 / 60.0;
        double remaining = Math.Max(0.0, advanceSeconds);
        while (remaining > 0.0)
        {
            double dt = Math.Min(step, remaining);
            _elapsed += dt;
            FireDueBursts();
            AdvanceParticles(dt);
            remaining -= dt;
        }

        InvalidateVisual();
    }

    public void Stop()
    {
        UnhookRendering();
        _sparks.Clear();
        _flashes.Clear();
        _schedule.Clear();
        _onAllFinished = null;
        _elapsed = 0.0;
        InvalidateVisual();
    }

    private void HookRendering()
    {
        if (_renderingHooked)
            return;

        _renderingHooked = true;
        CompositionTarget.Rendering += OnCompositionRendering;
    }

    private void UnhookRendering()
    {
        if (!_renderingHooked)
            return;

        _renderingHooked = false;
        CompositionTarget.Rendering -= OnCompositionRendering;
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        long nowTicks = Stopwatch.GetTimestamp();
        double rawDt = (nowTicks - _lastTicks) / (double)Stopwatch.Frequency;
        _lastTicks = nowTicks;

        double dt = Math.Clamp(rawDt, 0.004, 0.05);
        _elapsed += dt;

        FireDueBursts();
        AdvanceParticles(dt);
        InvalidateVisual();

        if (!IsActive)
        {
            var finishedCallback = _onAllFinished;
            Stop();
            finishedCallback?.Invoke();
        }
    }

    private void FireDueBursts()
    {
        double w = ActualWidth > 1.0 ? ActualWidth : 940.0;
        double h = ActualHeight > 1.0 ? ActualHeight : 620.0;

        foreach (var burst in _schedule)
        {
            if (burst.Fired || _elapsed < burst.DelaySeconds)
                continue;

            burst.Fired = true;
            SpawnBurst(w * burst.NormX, h * burst.NormY, burst.Count, _runSeed + burst.SeedOffset);
        }
    }

    private void SpawnBurst(double cx, double cy, int count, int seed)
    {
        var rng = new Random(seed);

        _flashes.Add(new BurstFlash
        {
            X = cx,
            Y = cy,
            Life = 0.0,
            MaxLife = 0.34,
            MaxRadius = 64.0 + rng.NextDouble() * 24.0
        });

        for (int i = 0; i < count; i++)
        {
            bool innerRing = i % 3 == 0;
            double angle = (Math.PI * 2.0 * i) / count + (rng.NextDouble() - 0.5) * 0.20;
            double speed = innerRing
                ? 54.0 + rng.NextDouble() * 82.0
                : 122.0 + rng.NextDouble() * 175.0;

            var spark = new Spark
            {
                X = cx,
                Y = cy,
                Vx = Math.Cos(angle) * speed,
                Vy = Math.Sin(angle) * speed - 24.0,
                Life = 0.0,
                MaxLife = (innerRing ? 0.95 : 1.40) + rng.NextDouble() * 0.55,
                Size = (innerRing ? 0.95 : 1.25) + rng.NextDouble() * 0.95,
                TwinklePhase = rng.NextDouble() * Math.PI * 2.0,
                ColorIndex = i % Palette.Length
            };
            spark.Trail.Add(new TrailPoint(cx, cy));
            _sparks.Add(spark);
        }
    }

    private void AdvanceParticles(double dt)
    {
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            var flash = _flashes[i];
            flash.Life += dt;
            if (flash.Life >= flash.MaxLife)
                _flashes.RemoveAt(i);
        }

        double dragX = Math.Pow(0.24, dt);
        double dragY = Math.Pow(0.30, dt);

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Life += dt;
            if (s.Life >= s.MaxLife)
            {
                _sparks.RemoveAt(i);
                continue;
            }

            s.Vx *= dragX;
            s.Vy = s.Vy * dragY + 62.0 * dt;
            s.X += s.Vx * dt;
            s.Y += s.Vy * dt;

            s.Trail.Add(new TrailPoint(s.X, s.Y));
            if (s.Trail.Count > 6)
                s.Trail.RemoveAt(0);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_flashes.Count == 0 && _sparks.Count == 0)
            return;

        // Soft radial bloom flash at each burst origin
        foreach (var flash in _flashes)
        {
            double t = flash.Life / flash.MaxLife;
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            double radius = 14.0 + flash.MaxRadius * eased;
            double alpha = (1.0 - t) * (1.0 - t) * 0.42;

            dc.PushOpacity(alpha);
            dc.DrawEllipse(FlashBrush, null, new MediaPoint(flash.X, flash.Y), radius, radius);
            dc.Pop();
        }

        // Tapered spark trails + bright ember heads + gentle twinkle near end of life
        foreach (var s in _sparks)
        {
            double progress = s.Life / s.MaxLife;
            double baseAlpha = Math.Pow(1.0 - progress, 1.35);
            if (progress > 0.62)
            {
                double twinkle = 0.72 + 0.28 * Math.Sin(s.Life * 26.0 + s.TwinklePhase);
                baseAlpha *= twinkle;
            }

            var baseColor = Palette[s.ColorIndex];
            var coreBrush = CoreBrushes[s.ColorIndex];

            if (s.Trail.Count >= 2)
            {
                int segCount = s.Trail.Count - 1;
                for (int k = 0; k < segCount; k++)
                {
                    double segRatio = (k + 1) / (double)segCount;
                    double segAlpha = baseAlpha * segRatio * 0.78;
                    if (segAlpha < 0.02)
                        continue;

                    var penColor = MediaColor.FromArgb(
                        (byte)Math.Clamp(segAlpha * 255.0, 0, 255),
                        baseColor.R,
                        baseColor.G,
                        baseColor.B);
                    var pen = new MediaPen(new SolidColorBrush(penColor), s.Size * (0.45 + 0.55 * segRatio))
                    {
                        StartLineCap = PenLineCap.Round,
                        EndLineCap = PenLineCap.Round
                    };

                    var p0 = new MediaPoint(s.Trail[k].X, s.Trail[k].Y);
                    var p1 = new MediaPoint(s.Trail[k + 1].X, s.Trail[k + 1].Y);
                    dc.DrawLine(pen, p0, p1);
                }
            }

            // Soft outer amber halo
            double haloAlpha = baseAlpha * 0.24;
            if (haloAlpha > 0.02)
            {
                dc.PushOpacity(haloAlpha);
                dc.DrawEllipse(coreBrush, null, new MediaPoint(s.X, s.Y), s.Size * 1.75, s.Size * 1.75);
                dc.Pop();
            }

            // Crisp glowing head
            dc.PushOpacity(Math.Clamp(baseAlpha * 1.05, 0.0, 1.0));
            dc.DrawEllipse(coreBrush, null, new MediaPoint(s.X, s.Y), s.Size * 0.78, s.Size * 0.78);
            dc.Pop();
        }
    }

    private static SolidColorBrush[] CreateFrozenBrushes(MediaColor[] colors)
    {
        var arr = new SolidColorBrush[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var b = new SolidColorBrush(colors[i]);
            b.Freeze();
            arr[i] = b;
        }
        return arr;
    }

    private static MediaBrush CreateFlashBrush()
    {
        var brush = new RadialGradientBrush(
            MediaColor.FromArgb(0xD8, 0xFF, 0xE6, 0xB3),
            MediaColor.FromArgb(0x00, 0xD8, 0x92, 0x32))
        {
            Center = new MediaPoint(0.5, 0.5),
            GradientOrigin = new MediaPoint(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        brush.Freeze();
        return brush;
    }
}
