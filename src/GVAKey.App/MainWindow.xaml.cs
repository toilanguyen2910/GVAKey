using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GVAKey.App.Interop;
using GVAKey.App.Services;
using GVAKey.App.Views;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Cursors = System.Windows.Input.Cursors;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;
using MessageBoxResult = System.Windows.MessageBoxResult;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Orientation = System.Windows.Controls.Orientation;
using RadioButton = System.Windows.Controls.RadioButton;
using WpfPath = System.Windows.Shapes.Path;

namespace GVAKey.App;

public partial class MainWindow : Window
{
    private readonly GvaSettings _settings;
    private readonly KeyboardHookService _hook;
    private readonly GermanDictionaryService _dictionary;
    private readonly TtsService _tts;
    private readonly CharBarWindow _charBar;
    private readonly QuickLookupWindow _quickLookup;
    private readonly Action _exitApp;
    private readonly Func<bool>? _restartElevated;
    private readonly DispatcherTimer _wallpaperSaveTimer;
    private bool _hasPendingWallpaperSave;
    private volatile bool _canHighlightKeycaps;

    private const long MaxCustomWallpaperBytes = 25L * 1024 * 1024;
    private static readonly Dictionary<string, ImageSource> ThumbnailCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ImageSource> BuiltInWallpaperCache = new(StringComparer.OrdinalIgnoreCase);

    private sealed class KeycapVisual
    {
        public Border Card { get; }
        public ScaleTransform Scale { get; }
        public SolidColorBrush Bg { get; }
        public SolidColorBrush Border { get; }
        public DispatcherTimer Timer { get; }

        public KeycapVisual(Border card, ScaleTransform scale, SolidColorBrush bg, SolidColorBrush border)
        {
            Card = card;
            Scale = scale;
            Bg = bg;
            Border = border;
            Timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
            Timer.Tick += (_, _) =>
            {
                Timer.Stop();
                if (!MotionHelper.IsReducedMotion)
                    MotionHelper.AnimateScale(Scale, 1.0, 140);
                MotionHelper.AnimateBrushColor(Border, KeycapIdleBorder, 160);
                MotionHelper.AnimateBrushColor(Bg, KeycapIdleBg, 160);
            };
        }
    }

    private static readonly MediaColor KeycapIdleBg = MediaColor.FromRgb(0x25, 0x26, 0x2B);
    private static readonly MediaColor KeycapIdleBorder = MediaColor.FromRgb(0x3A, 0x3C, 0x44);
    private static readonly MediaColor KeycapActiveBg = MediaColor.FromRgb(0x2E, 0x29, 0x21);
    private static readonly MediaColor KeycapActiveBorder = MediaColor.FromRgb(0xD8, 0x92, 0x32);

    private readonly Dictionary<char, List<KeycapVisual>> _liveKeycaps = new();
    private string _activeSection = "typing";
    private string _currentWallpaperKey = string.Empty;
    private int _wallpaperAnimGen;
    private int _newYear2027AnimGen;
    private string _dictFilter = "all";
    private bool _allowClose;
    private bool _initializing = true;

    private readonly UpdateService _updateService = new();
    private DispatcherTimer? _updateTimer;
    private CancellationTokenSource? _updateDownloadCts;
    private ReleaseInfo? _availableUpdate;
    private UpdateUi _updateUiState = UpdateUi.Idle;
    private string? _updateUiDetail;
    private bool _updateBusy;

    private bool _imeBannerDismissedForSession;
    private bool _imeCheckInFlight;
    private DateTime _lastImeCheckUtc = DateTime.MinValue;

    private enum UpdateUi
    {
        Idle,
        Checking,
        UpToDate,
        Available,
        Downloading,
        Applying,
        Error
    }

    public bool CanHighlightKeycaps => _canHighlightKeycaps;

    private static readonly (string Id, string Label, string Uri)[] BuiltInWallpapers =
    [
        ("01-braun-studio", "Braun Studio", "pack://application:,,,/Assets/Wallpapers/01-braun-studio.jpg"),
        ("02-berlin-dusk", "Berlin Dusk", "pack://application:,,,/Assets/Wallpapers/02-berlin-dusk.jpg"),
        ("03-typist-rain", "Typist Rain", "pack://application:,,,/Assets/Wallpapers/03-typist-rain.jpg"),
        ("04-newyear-2027", "Midnight 2027", "pack://application:,,,/Assets/Wallpapers/04-newyear-2027.jpg"),
        ("none", "Pure Graphite", "")
    ];

    public MainWindow(
        GvaSettings settings,
        KeyboardHookService hook,
        GermanDictionaryService dictionary,
        TtsService tts,
        CharBarWindow charBar,
        QuickLookupWindow quickLookup,
        Action exitApp,
        Func<bool>? restartElevated = null)
    {
        InitializeComponent();
        _settings = settings;
        _hook = hook;
        _dictionary = dictionary;
        _tts = tts;
        _charBar = charBar;
        _quickLookup = quickLookup;
        _exitApp = exitApp;
        _restartElevated = restartElevated;

        _wallpaperSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _wallpaperSaveTimer.Tick += (_, _) =>
        {
            _wallpaperSaveTimer.Stop();
            if (_hasPendingWallpaperSave)
            {
                _hasPendingWallpaperSave = false;
                SettingsStore.Save(_settings);
            }
        };

        IsVisibleChanged += (_, _) =>
        {
            UpdateKeycapHighlightEligibility();
            if (!IsVisible)
                StopNewYear2027Intro();
        };
        StateChanged += (_, _) =>
        {
            UpdateKeycapHighlightEligibility();
            if (WindowState == WindowState.Minimized)
                StopNewYear2027Intro();
        };

        Closing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };

        PrivilegeBadge.Text = StartupAndElevationService.IsRunningAsAdministrator() ? "Admin" : "Standard";
        if (StartupAndElevationService.IsRunningAsAdministrator())
            ElevateBtn.IsEnabled = false;

        DictSubtitle.Text = LocalizationService.Format("Str_Dict_SubtitleFmt", _dictionary.Count);

        LoadSettingsIntoUi();
        BuildKeycapLegend();
        BuildWallpaperThumbnails();
        BuildNewYear2027BurstGeometry();
        ApplyWallpaper();
        RenderDictionary();
        RenderMacros();

        _initializing = false;

        VersionText.Text = $"v{_updateService.CurrentVersionText}";
        SetUpdateUi(UpdateUi.Idle);
        LocalizationService.LanguageChanged += RefreshLocalizedCodeBehind;
        Loaded += (_, _) => TryAutoPlayNewYear2027Intro();
        if (!MotionHelper.DisableForScreenshotQa)
        {
            Activated += (_, _) => _ = RefreshImeConflictBannerAsync(force: false);
            if (_settings.AutoCheckUpdates)
                StartUpdateTimer(triggerInitialCheck: true);
            _ = RefreshImeConflictBannerAsync(force: true);
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyDarkWindowChrome(hwnd);
    }

    public void FlushPendingSaves()
    {
        _wallpaperSaveTimer.Stop();
        if (_hasPendingWallpaperSave)
        {
            _hasPendingWallpaperSave = false;
            SettingsStore.Save(_settings);
        }
    }

    public void ForceClose()
    {
        _allowClose = true;
        LocalizationService.LanguageChanged -= RefreshLocalizedCodeBehind;
        _updateTimer?.Stop();
        var downloadCts = _updateDownloadCts;
        _updateDownloadCts = null;
        try
        {
            downloadCts?.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
        FlushPendingSaves();
        StopAllKeycapTimers();
        StopNewYear2027Intro();
        _canHighlightKeycaps = false;
        Close();
    }

    private void UpdateKeycapHighlightEligibility() =>
        _canHighlightKeycaps = IsVisible && WindowState != WindowState.Minimized && !_allowClose;

    private void StopAllKeycapTimers()
    {
        foreach (var visuals in _liveKeycaps.Values)
        {
            foreach (var visual in visuals)
                visual.Timer.Stop();
        }
    }

    public void ScrollSectionToEnd()
    {
        SectionScrollViewer.ScrollToVerticalOffset(SectionScrollViewer.ScrollableHeight);
    }

    public void SwitchSection(string section)
    {
        bool changed = !string.Equals(_activeSection, section, StringComparison.OrdinalIgnoreCase);
        _activeSection = section;

        SectionTyping.Visibility = section == "typing" ? Visibility.Visible : Visibility.Collapsed;
        SectionDictionary.Visibility = section == "dictionary" ? Visibility.Visible : Visibility.Collapsed;
        SectionMacros.Visibility = section == "macros" ? Visibility.Visible : Visibility.Collapsed;
        SectionAppearance.Visibility = section == "appearance" ? Visibility.Visible : Visibility.Collapsed;
        SectionSettings.Visibility = section == "settings" ? Visibility.Visible : Visibility.Collapsed;

        NavTyping.IsChecked = section == "typing";
        NavDictionary.IsChecked = section == "dictionary";
        NavMacros.IsChecked = section == "macros";
        NavAppearance.IsChecked = section == "appearance";
        NavSettings.IsChecked = section == "settings";

        PageSubtitle.Text = GetSectionSubtitle(section);

        if (changed && !_initializing)
            SectionScrollViewer.ScrollToVerticalOffset(0);

        (StackPanel targetPanel, TranslateTransform targetTranslate) = section switch
        {
            "dictionary" => (SectionDictionary, DictTranslate),
            "macros" => (SectionMacros, MacrosTranslate),
            "appearance" => (SectionAppearance, AppearTranslate),
            "settings" => (SectionSettings, SettingsTranslate),
            _ => (SectionTyping, TypingTranslate)
        };

        if (_initializing || MotionHelper.DisableForScreenshotQa)
        {
            targetPanel.BeginAnimation(OpacityProperty, null);
            targetTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            targetPanel.Opacity = 1.0;
            targetTranslate.Y = 0.0;
        }
        else if (changed)
        {
            MotionHelper.AnimateSectionEnter(targetPanel, targetTranslate, 7.0, 180);
        }
    }

    private static string GetSectionSubtitle(string section) => section switch
    {
        "typing" => LocalizationService.Get("Str_Sub_Typing"),
        "dictionary" => LocalizationService.Get("Str_Sub_Dictionary"),
        "macros" => LocalizationService.Get("Str_Sub_Macros"),
        "appearance" => LocalizationService.Get("Str_Sub_Appearance"),
        "settings" => LocalizationService.Get("Str_Sub_Settings"),
        _ => "GVAKey"
    };

    private void RefreshLocalizedCodeBehind()
    {
        if (_allowClose)
            return;

        PageSubtitle.Text = GetSectionSubtitle(_activeSection);
        DictSubtitle.Text = LocalizationService.Format("Str_Dict_SubtitleFmt", _dictionary.Count);
        SyncModeUi(_settings.ActiveMode);
        RenderDictionary();
        RenderMacros();
        CustomWallpaperPathText.Text = IsSafeLocalWallpaperPath(_settings.CustomWallpaperPath)
            ? Path.GetFileName(_settings.CustomWallpaperPath)
            : LocalizationService.Get("Str_Appear_NoCustom");
        CopyDiagnosticsBtn.Content = LocalizationService.Get("Str_Diag_CopyBtn");
        DiagnosticsHintText.Text = LocalizationService.Get("Str_Diag_Desc");
        SetUpdateUi(_updateUiState, _updateUiDetail);

        if (ImeConflictBanner.Visibility == Visibility.Visible)
            _ = RefreshImeConflictBannerAsync(force: true);
    }

    public void SetDictionaryQuery(string query) => DictSearchBox.Text = query;

    public void SelectWallpaper(string id, bool save = true)
    {
        _settings.SelectedWallpaper = id;
        ApplyWallpaper();
        BuildWallpaperThumbnails();
        if (save)
            SettingsStore.Save(_settings);
    }

    public void SyncModeUi(InputMode mode)
    {
        bool wasInitializing = _initializing;
        _initializing = true;
        ModeBtnDe.IsChecked = mode == InputMode.German;
        ModeBtnVi.IsChecked = mode == InputMode.Vietnamese;
        ModeBtnEn.IsChecked = mode == InputMode.English;

        (string label, MediaColor color) = mode switch
        {
            InputMode.German => (LocalizationService.Get("Str_Mode_De"), MediaColor.FromRgb(0xD8, 0x92, 0x32)),
            InputMode.Vietnamese => (LocalizationService.Get("Str_Mode_Vi"), MediaColor.FromRgb(0xC8, 0x5A, 0x4B)),
            _ => (LocalizationService.Get("Str_Mode_En"), MediaColor.FromRgb(0x85, 0x85, 0x8B))
        };

        RailModeText.Text = label;
        if (wasInitializing || MotionHelper.DisableForScreenshotQa)
        {
            RailLedBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            RailLedBrush.Color = color;
        }
        else
        {
            MotionHelper.AnimateBrushColor(RailLedBrush, color, 140);
        }

        _initializing = wasInitializing;
    }

    public void HighlightKeycap(char ch)
    {
        if (!IsVisible || WindowState == WindowState.Minimized || _allowClose)
            return;

        char key = char.ToLowerInvariant(ch);
        if (!_liveKeycaps.TryGetValue(key, out var visuals))
            return;

        foreach (var visual in visuals)
        {
            if (!MotionHelper.IsReducedMotion)
                MotionHelper.AnimateScale(visual.Scale, 0.97, 90);
            MotionHelper.AnimateBrushColor(visual.Border, KeycapActiveBorder, 90);
            MotionHelper.AnimateBrushColor(visual.Bg, KeycapActiveBg, 90);

            visual.Timer.Stop();
            visual.Timer.Start();
        }
    }

    private void LoadSettingsIntoUi()
    {
        SyncModeUi(_settings.ActiveMode);

        PresetSmartTelex.IsChecked = _settings.GermanLayout == GermanLayoutMode.SmartTelex;
        PresetGermanKeymap.IsChecked = _settings.GermanLayout == GermanLayoutMode.GermanKeymapUsSafe;
        PresetVietTelex.IsChecked = _settings.GermanLayout == GermanLayoutMode.VietTelex;

        OptRightAltGlobal.IsChecked = _settings.EnableRightAltGlobal;
        OptSsToEszett.IsChecked = _settings.EnableSsToEszett;
        OptSwapYZ.IsChecked = _settings.SwapYZInGermanKeymap;
        OptModernTone.IsChecked = _settings.ModernTonePlacement;
        OptEnglishRestore.IsChecked = _settings.EnableEnglishRestore;

        ViTelexBtn.IsChecked = _settings.VietnameseMethod == VietnameseInputMethod.Telex;
        ViVniBtn.IsChecked = _settings.VietnameseMethod == VietnameseInputMethod.Vni;

        OptMacrosEnabled.IsChecked = _settings.MacrosEnabled;
        OptMacrosInVi.IsChecked = _settings.MacrosInVietnamese;

        UiLangAuto.IsChecked = _settings.UiLanguage == UiLanguageMode.Auto;
        UiLangEn.IsChecked = _settings.UiLanguage == UiLanguageMode.English;
        UiLangVi.IsChecked = _settings.UiLanguage == UiLanguageMode.Vietnamese;

        HotkeyCtrlShift.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.CtrlShift;
        HotkeyAltZ.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.AltZ;
        HotkeyCtrlAltG.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.CtrlAltG;
        UpdateHotkeyBadge();

        OptShowOsd.IsChecked = _settings.ShowOsdOnSwitch;
        OptPerAppExclusion.IsChecked = _settings.PerAppExclusionEnabled;
        OptRunAtStartup.IsChecked = _settings.RunAtStartup;
        OptStartMinimized.IsChecked = _settings.StartMinimizedToTray;
        OptAutoCheckUpdates.IsChecked = _settings.AutoCheckUpdates;
        OptNewYear2027Effect.IsChecked = _settings.EnableNewYear2027Effect;
        UpdateNewYear2027BadgeVisibility();
        ExcludedAppsBox.Text = string.Join(", ", _settings.ExcludedApps);

        ScrimSlider.Value = _settings.WallpaperScrimOpacity;
        BlurSlider.Value = _settings.WallpaperBlurRadius;
        ScrimValueText.Text = $"{(int)Math.Round(_settings.WallpaperScrimOpacity * 100)}%";
        BlurValueText.Text = $"{(int)Math.Round(_settings.WallpaperBlurRadius)} px";

        CustomWallpaperPathText.Text = IsSafeLocalWallpaperPath(_settings.CustomWallpaperPath)
            ? Path.GetFileName(_settings.CustomWallpaperPath)
            : LocalizationService.Get("Str_Appear_NoCustom");
    }

    private void BuildKeycapLegend()
    {
        StopAllKeycapTimers();
        KeycapLegendPanel.Children.Clear();
        _liveKeycaps.Clear();

        (string keys, string outChar, char liveKey, string? secondary)[] pairs = _settings.GermanLayout switch
        {
            GermanLayoutMode.GermanKeymapUsSafe =>
            [
                ("[", "ü", '[', "RAlt+[ → ["),
                (";", "ö", ';', "RAlt+; → ;"),
                ("'", "ä", '\'', "RAlt+' → '"),
                ("-", "ß", '-', "RAlt+- → -"),
                ("Shift+-", "ẞ", '_', null),
                ("RAlt+e", "€", 'e', null),
                ("RAlt+,", "„", ',', null),
                ("RAlt+.", "“", '.', null)
            ],
            GermanLayoutMode.VietTelex =>
            [
                ("a + w", "ä", 'w', null),
                ("o + w", "ö", 'w', null),
                ("u + w", "ü", 'w', null),
                ("s + z", "ß", 'z', null),
                ("RAlt+a", "ä", 'a', null),
                ("RAlt+o", "ö", 'o', null),
                ("RAlt+e", "€", 'e', null),
                ("RAlt+,", "„", ',', null)
            ],
            _ =>
            [
                ("a + e", "ä", 'e', null),
                ("o + e", "ö", 'e', null),
                ("u + e", "ü", 'e', null),
                ("s + z", "ß", 'z', null),
                ("S + Z", "ẞ", 'z', null),
                ("RAlt+e", "€", 'e', null),
                ("RAlt+,", "„", ',', null),
                ("RAlt+.", "“", '.', null)
            ]
        };

        var fontMono = (System.Windows.Media.FontFamily)FindResource("FontMono");
        var brushPrimary = (SolidColorBrush)FindResource("BrushTextPrimary");
        var brushSecondary = (SolidColorBrush)FindResource("BrushTextSecondary");
        var brushMuted = (SolidColorBrush)FindResource("BrushTextMuted");

        foreach (var (keys, outChar, liveKey, secondary) in pairs)
        {
            var bgBrush = new SolidColorBrush(KeycapIdleBg);
            var borderBrush = new SolidColorBrush(KeycapIdleBorder);
            var scale = new ScaleTransform(1.0, 1.0);
            var cap = new Border
            {
                Background = bgBrush,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 8, 8),
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = scale
            };

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };
            row.Children.Add(new TextBlock
            {
                Text = keys,
                FontFamily = fontMono,
                FontSize = 11.5,
                Foreground = brushSecondary,
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = "→",
                FontSize = 11.5,
                Foreground = brushMuted,
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = outChar,
                FontFamily = fontMono,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = brushPrimary,
                VerticalAlignment = VerticalAlignment.Center
            });

            if (secondary is not null)
            {
                var contentStack = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                };
                contentStack.Children.Add(row);
                contentStack.Children.Add(new TextBlock
                {
                    Text = secondary,
                    FontFamily = fontMono,
                    FontSize = 9.5,
                    Foreground = brushMuted,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    Margin = new Thickness(0, 3, 0, 0)
                });
                cap.Child = contentStack;
            }
            else
            {
                cap.Child = row;
            }

            KeycapLegendPanel.Children.Add(cap);
            if (!_liveKeycaps.TryGetValue(liveKey, out var list))
            {
                list = [];
                _liveKeycaps[liveKey] = list;
            }
            list.Add(new KeycapVisual(cap, scale, bgBrush, borderBrush));
        }
    }

    private void BuildWallpaperThumbnails()
    {
        WallpaperGrid.Children.Clear();

        for (int i = 0; i < BuiltInWallpapers.Length; i++)
        {
            var (id, label, uri) = BuiltInWallpapers[i];
            bool selected = string.Equals(_settings.SelectedWallpaper, id, StringComparison.OrdinalIgnoreCase);

            var card = new Border
            {
                Background = new SolidColorBrush(MediaColor.FromRgb(0x1E, 0x1F, 0x24)),
                BorderBrush = new SolidColorBrush(selected
                    ? MediaColor.FromRgb(0xD8, 0x92, 0x32)
                    : MediaColor.FromArgb(0x1E, 0xED, 0xED, 0xED)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, i < BuiltInWallpapers.Length - 1 ? 6 : 0, 0),
                Padding = new Thickness(4),
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel();
            var preview = new Border
            {
                Height = 74,
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(MediaColor.FromRgb(0x14, 0x14, 0x15)),
                ClipToBounds = true
            };

            if (!string.IsNullOrEmpty(uri))
            {
                preview.Child = new System.Windows.Controls.Image
                {
                    Source = GetCachedBuiltInBitmap(ThumbnailCache, uri, decodePixelWidth: 240),
                    Stretch = Stretch.UniformToFill
                };
            }
            else
            {
                preview.Child = new TextBlock
                {
                    Text = "#141415",
                    FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                    FontSize = 11.5,
                    Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            stack.Children.Add(preview);
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = new SolidColorBrush(selected
                    ? MediaColor.FromRgb(0xED, 0xED, 0xED)
                    : MediaColor.FromRgb(0xA1, 0xA1, 0xA6)),
                Margin = new Thickness(4, 6, 4, 2)
            });

            card.Child = stack;
            string capturedId = id;
            card.MouseLeftButtonDown += (_, _) => SelectWallpaper(capturedId);
            WallpaperGrid.Children.Add(card);
        }
    }

    private void BuildNewYear2027BurstGeometry()
    {
        NewYear2027BurstCanvas.Children.Clear();
        const double cx = 180.0;
        const double cy = 180.0;
        const int rayCount = 16;

        for (int i = 0; i < rayCount; i++)
        {
            double angle = i * (2.0 * Math.PI / rayCount);
            bool primary = i % 2 == 0;
            double inner = primary ? 114.0 : 124.0;
            double outer = primary ? 162.0 : 146.0;
            var strokeColor = primary
                ? MediaColor.FromRgb(0xE2, 0xA1, 0x45)
                : MediaColor.FromArgb(0xB8, 0xF1, 0xC7, 0x7D);

            var ray = new System.Windows.Shapes.Line
            {
                X1 = cx + Math.Cos(angle) * inner,
                Y1 = cy + Math.Sin(angle) * inner,
                X2 = cx + Math.Cos(angle) * outer,
                Y2 = cy + Math.Sin(angle) * outer,
                Stroke = new SolidColorBrush(strokeColor),
                StrokeThickness = primary ? 1.5 : 1.0,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            NewYear2027BurstCanvas.Children.Add(ray);

            if (primary)
            {
                double dotR = outer + 7.0;
                var spark = new System.Windows.Shapes.Ellipse
                {
                    Width = 3.2,
                    Height = 3.2,
                    Fill = new SolidColorBrush(MediaColor.FromRgb(0xF1, 0xC7, 0x7D))
                };
                Canvas.SetLeft(spark, cx + Math.Cos(angle) * dotR - 1.6);
                Canvas.SetTop(spark, cy + Math.Sin(angle) * dotR - 1.6);
                NewYear2027BurstCanvas.Children.Add(spark);
            }
        }
    }

    private void UpdateNewYear2027BadgeVisibility()
    {
        bool show = NewYear2027EffectPolicy.ShouldShowBadge(_settings.EnableNewYear2027Effect, DateTime.Now);
        NewYear2027Badge.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void TryAutoPlayNewYear2027Intro()
    {
        UpdateNewYear2027BadgeVisibility();
        if (MotionHelper.DisableForScreenshotQa || !IsVisible || WindowState == WindowState.Minimized)
            return;

        if (!NewYear2027EffectPolicy.ShouldPlayIntro(
                _settings.EnableNewYear2027Effect,
                _settings.HasSeenNewYear2027Intro,
                MotionHelper.IsReducedMotion,
                DateTime.Now))
        {
            return;
        }

        _settings.HasSeenNewYear2027Intro = true;
        SettingsStore.Save(_settings);
        PlayNewYear2027Intro();
    }

    private void ReplayNewYear2027Intro_Click(object sender, RoutedEventArgs e)
    {
        if (!_settings.EnableNewYear2027Effect)
            return;

        PlayNewYear2027Intro();
    }

    public void ShowNewYear2027PreviewForQa(bool visible = true)
    {
        StopNewYear2027Intro();
        if (!visible)
            return;

        NewYear2027Badge.Visibility = Visibility.Visible;
        NewYear2027Overlay.Visibility = Visibility.Visible;
        NewYear2027Overlay.Opacity = 1.0;
        NewYear2027Glow.Opacity = 0.85;
        NewYear2027BurstCanvas.Opacity = 0.92;
        NewYear2027BurstScale.ScaleX = 1.08;
        NewYear2027BurstScale.ScaleY = 1.08;
        NewYear2027CardScale.ScaleX = 1.0;
        NewYear2027CardScale.ScaleY = 1.0;
        NewYear2027CardTranslate.Y = 0.0;
    }

    private void PlayNewYear2027Intro()
    {
        if (_allowClose)
            return;

        StopNewYear2027Intro();
        int gen = ++_newYear2027AnimGen;
        bool reduced = MotionHelper.IsReducedMotion;

        NewYear2027Overlay.Visibility = Visibility.Visible;
        NewYear2027Overlay.Opacity = 1.0;

        var overlayAnim = new DoubleAnimationUsingKeyFrames();
        overlayAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        overlayAnim.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(220)), MotionHelper.CreateEaseOutSpline()));
        overlayAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1350))));
        overlayAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1900)), MotionHelper.CreateEaseOutSpline()));
        overlayAnim.Completed += (_, _) =>
        {
            if (gen == _newYear2027AnimGen)
                StopNewYear2027Intro();
        };
        NewYear2027Overlay.BeginAnimation(OpacityProperty, overlayAnim, HandoffBehavior.SnapshotAndReplace);

        if (reduced)
        {
            NewYear2027Glow.Opacity = 0.0;
            NewYear2027BurstCanvas.Opacity = 0.0;
            NewYear2027CardScale.ScaleX = 1.0;
            NewYear2027CardScale.ScaleY = 1.0;
            NewYear2027CardTranslate.Y = 0.0;
            return;
        }

        var glowAnim = new DoubleAnimationUsingKeyFrames();
        glowAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        glowAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(420)), MotionHelper.CreateEaseOutSpline()));
        glowAnim.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1550)), MotionHelper.CreateEaseOutSpline()));
        NewYear2027Glow.BeginAnimation(OpacityProperty, glowAnim, HandoffBehavior.SnapshotAndReplace);

        var burstOpacity = new DoubleAnimationUsingKeyFrames();
        burstOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        burstOpacity.KeyFrames.Add(new SplineDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(260)), MotionHelper.CreateEaseOutSpline()));
        burstOpacity.KeyFrames.Add(new LinearDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));
        burstOpacity.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1550)), MotionHelper.CreateEaseOutSpline()));
        NewYear2027BurstCanvas.BeginAnimation(OpacityProperty, burstOpacity, HandoffBehavior.SnapshotAndReplace);

        var burstScale = new DoubleAnimationUsingKeyFrames();
        burstScale.KeyFrames.Add(new LinearDoubleKeyFrame(0.72, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        burstScale.KeyFrames.Add(new SplineDoubleKeyFrame(1.16, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1450)), MotionHelper.CreateEaseOutSpline()));
        NewYear2027BurstScale.BeginAnimation(ScaleTransform.ScaleXProperty, burstScale, HandoffBehavior.SnapshotAndReplace);
        NewYear2027BurstScale.BeginAnimation(ScaleTransform.ScaleYProperty, burstScale.Clone(), HandoffBehavior.SnapshotAndReplace);

        var cardScale = new DoubleAnimationUsingKeyFrames();
        cardScale.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        cardScale.KeyFrames.Add(new SplineDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)), MotionHelper.CreateEaseOutSpline()));
        NewYear2027CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, cardScale, HandoffBehavior.SnapshotAndReplace);
        NewYear2027CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, cardScale.Clone(), HandoffBehavior.SnapshotAndReplace);

        var cardY = new DoubleAnimationUsingKeyFrames();
        cardY.KeyFrames.Add(new LinearDoubleKeyFrame(10.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        cardY.KeyFrames.Add(new SplineDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)), MotionHelper.CreateEaseOutSpline()));
        NewYear2027CardTranslate.BeginAnimation(TranslateTransform.YProperty, cardY, HandoffBehavior.SnapshotAndReplace);
    }

    private void StopNewYear2027Intro()
    {
        ++_newYear2027AnimGen;
        NewYear2027Overlay.BeginAnimation(OpacityProperty, null);
        NewYear2027Glow.BeginAnimation(OpacityProperty, null);
        NewYear2027BurstCanvas.BeginAnimation(OpacityProperty, null);
        NewYear2027BurstScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        NewYear2027BurstScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        NewYear2027CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        NewYear2027CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        NewYear2027CardTranslate.BeginAnimation(TranslateTransform.YProperty, null);
        NewYear2027Overlay.Opacity = 0.0;
        NewYear2027Glow.Opacity = 0.0;
        NewYear2027BurstCanvas.Opacity = 0.0;
        NewYear2027BurstScale.ScaleX = 0.6;
        NewYear2027BurstScale.ScaleY = 0.6;
        NewYear2027CardScale.ScaleX = 0.96;
        NewYear2027CardScale.ScaleY = 0.96;
        NewYear2027CardTranslate.Y = 8.0;
        NewYear2027Overlay.Visibility = Visibility.Collapsed;
    }

    private void UpdateWallpaperAdjustments()
    {
        WallpaperScrim.Opacity = Math.Clamp(_settings.WallpaperScrimOpacity, 0.30, 0.95);
        WallpaperBlur.Radius = Math.Clamp(_settings.WallpaperBlurRadius, 0.0, 24.0);
        ScrimValueText.Text = $"{(int)Math.Round(WallpaperScrim.Opacity * 100)}%";
        BlurValueText.Text = $"{(int)Math.Round(WallpaperBlur.Radius)} px";
    }

    private static bool IsSafeLocalWallpaperPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        if (!Path.IsPathFullyQualified(path))
            return false;

        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            return false;

        if (!Uri.TryCreate(path, UriKind.Absolute, out var uri) || !uri.IsFile || uri.IsUnc)
            return false;

        return true;
    }

    private static ImageSource GetCachedBuiltInBitmap(
        Dictionary<string, ImageSource> cache,
        string packUri,
        int decodePixelWidth)
    {
        if (cache.TryGetValue(packUri, out var cached))
            return cached;

        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(packUri, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.DecodePixelWidth = decodePixelWidth;
        bmp.EndInit();
        bmp.Freeze();
        cache[packUri] = bmp;
        return bmp;
    }

    private static BitmapImage? TryLoadCustomWallpaper(string? path)
    {
        if (!IsSafeLocalWallpaperPath(path) || !File.Exists(path))
            return null;

        try
        {
            var info = new FileInfo(path!);
            if (info.Length <= 0 || info.Length > MaxCustomWallpaperBytes)
                return null;

            using var fs = new FileStream(path!, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = fs;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 1920;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException or FileFormatException)
        {
            return null;
        }
    }

    private (ImageSource? Source, string Key) ResolveWallpaper()
    {
        if (_settings.SelectedWallpaper == "none")
            return (null, "none");

        if (_settings.SelectedWallpaper == "custom")
        {
            var customBmp = TryLoadCustomWallpaper(_settings.CustomWallpaperPath);
            if (customBmp is not null)
                return (customBmp, "custom:" + _settings.CustomWallpaperPath);
        }

        var match = BuiltInWallpapers.FirstOrDefault(w =>
            string.Equals(w.Id, _settings.SelectedWallpaper, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(match.Uri))
            return (GetCachedBuiltInBitmap(BuiltInWallpaperCache, match.Uri, decodePixelWidth: 1920), match.Id);

        return (GetCachedBuiltInBitmap(BuiltInWallpaperCache, BuiltInWallpapers[0].Uri, decodePixelWidth: 1920), BuiltInWallpapers[0].Id);
    }

    private void ApplyWallpaper()
    {
        UpdateWallpaperAdjustments();

        var (nextSource, nextKey) = ResolveWallpaper();
        if (_initializing ||
            MotionHelper.DisableForScreenshotQa ||
            string.IsNullOrEmpty(_currentWallpaperKey) ||
            string.Equals(_currentWallpaperKey, nextKey, StringComparison.OrdinalIgnoreCase))
        {
            ++_wallpaperAnimGen;
            WallpaperImageBack.BeginAnimation(OpacityProperty, null);
            WallpaperImageFront.BeginAnimation(OpacityProperty, null);
            WallpaperImageBack.Source = null;
            WallpaperImageBack.Opacity = 1.0;
            WallpaperImageFront.Source = nextSource;
            WallpaperImageFront.Opacity = nextSource is null ? 0.0 : 1.0;
            _currentWallpaperKey = nextKey;
            return;
        }

        int gen = ++_wallpaperAnimGen;
        var previousSource = WallpaperImageFront.Source;
        _currentWallpaperKey = nextKey;

        WallpaperImageBack.BeginAnimation(OpacityProperty, null);
        WallpaperImageFront.BeginAnimation(OpacityProperty, null);

        WallpaperImageBack.Source = previousSource;
        WallpaperImageBack.Opacity = 1.0;
        WallpaperImageFront.Source = nextSource;

        if (nextSource is not null)
        {
            WallpaperImageFront.Opacity = 0.0;
            MotionHelper.AnimateOpacity(WallpaperImageFront, 1.0, 240, from: 0.0, onCompleted: () =>
            {
                if (gen == _wallpaperAnimGen)
                    WallpaperImageBack.Source = null;
            });
        }
        else
        {
            WallpaperImageFront.Opacity = 0.0;
            if (previousSource is not null)
            {
                MotionHelper.AnimateOpacity(WallpaperImageBack, 0.0, 240, from: 1.0, onCompleted: () =>
                {
                    if (gen == _wallpaperAnimGen)
                        WallpaperImageBack.Source = null;
                });
            }
            else
            {
                WallpaperImageBack.Source = null;
            }
        }
    }

    private void RenderDictionary()
    {
        DictResultsPanel.Children.Clear();
        string query = DictSearchBox.Text;
        var page = _dictionary.SearchPage(query, maxResults: 36, article: _dictFilter);
        var shown = page.Entries;
        DictStatusText.Text = string.IsNullOrWhiteSpace(query)
            ? LocalizationService.Format("Str_Dict_StatusDefaultFmt", shown.Count, page.TotalMatches)
            : LocalizationService.Format("Str_Dict_StatusSearchFmt", page.TotalMatches, shown.Count);

        foreach (var entry in shown)
            DictResultsPanel.Children.Add(BuildDictRow(entry));
    }

    private UIElement BuildDictRow(GermanDictEntry entry) =>
        DictionaryEntryCardFactory.Create(this, entry, compact: false, e =>
        {
            _tts.SpeakGerman($"{e.Article} {e.Word}", out string? note);
            if (!string.IsNullOrEmpty(note))
                DictStatusText.Text = note;
        });

    private void RenderMacros()
    {
        MacrosListPanel.Children.Clear();
        foreach (var macro in _settings.Macros.ToList())
        {
            var card = new Border
            {
                Background = new SolidColorBrush(MediaColor.FromArgb(0xDC, 0x19, 0x19, 0x1B)),
                BorderBrush = new SolidColorBrush(MediaColor.FromArgb(0x16, 0xED, 0xED, 0xED)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var trigCap = new Border
            {
                Background = new SolidColorBrush(MediaColor.FromRgb(0x25, 0x26, 0x2B)),
                BorderBrush = new SolidColorBrush(MediaColor.FromRgb(0x3A, 0x3C, 0x44)),
                BorderThickness = new Thickness(1, 1, 1, 2),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(8, 3, 8, 3),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = macro.Trigger,
                    FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                    FontSize = 12,
                    Foreground = (SolidColorBrush)FindResource("BrushAmber")
                }
            };
            Grid.SetColumn(trigCap, 0);
            grid.Children.Add(trigCap);

            var replText = new TextBlock
            {
                Text = macro.Replacement + (macro.CaseSensitive ? "  (Aa)" : ""),
                FontSize = 13,
                Foreground = (SolidColorBrush)FindResource("BrushTextPrimary"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(8, 0, 12, 0)
            };
            Grid.SetColumn(replText, 1);
            grid.Children.Add(replText);

            var toggle = new CheckBox
            {
                Style = (Style)FindResource("BraunSwitchStyle"),
                IsChecked = macro.Enabled,
                Margin = new Thickness(0, 0, 12, 0)
            };
            toggle.Click += (_, _) =>
            {
                macro.Enabled = toggle.IsChecked == true;
                SettingsStore.Save(_settings);
            };
            Grid.SetColumn(toggle, 2);
            grid.Children.Add(toggle);

            var delBtn = new Button
            {
                Style = (Style)FindResource("SecondaryButtonStyle"),
                Content = LocalizationService.Get("Str_Btn_Delete"),
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0)
            };
            delBtn.Click += (_, _) =>
            {
                // Copy-on-write so the hook thread never enumerates a list being mutated on the UI thread.
                _settings.Macros = _settings.Macros.Where(m => !ReferenceEquals(m, macro)).ToList();
                SettingsStore.Save(_settings);
                RenderMacros();
            };
            Grid.SetColumn(delBtn, 3);
            grid.Children.Add(delBtn);

            card.Child = grid;
            MacrosListPanel.Children.Add(card);
        }
    }

    private void UpdateHotkeyBadge()
    {
        RailHotkeyText.Text = _settings.SwitchHotkey switch
        {
            SwitchHotkeyMode.CtrlShift => "^⇧",
            SwitchHotkeyMode.AltZ => "Alt+Z",
            _ => "^Alt+G"
        };
    }

    // Event handlers
    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string tag)
            SwitchSection(tag);
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void HideToTray_Click(object sender, RoutedEventArgs e) => Hide();

    private void ModeSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing || sender is not RadioButton rb || rb.Tag is not string tag)
            return;

        if (Enum.TryParse<InputMode>(tag, out var mode))
        {
            _hook.SetMode(mode);
            SettingsStore.Save(_settings);
        }
    }

    private void DePreset_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing || sender is not RadioButton rb || rb.Tag is not string tag)
            return;

        if (Enum.TryParse<GermanLayoutMode>(tag, out var preset))
        {
            _settings.GermanLayout = preset;
            _hook.ResetWord();
            BuildKeycapLegend();
            SettingsStore.Save(_settings);
        }
    }

    private void ViMethod_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing || sender is not RadioButton rb || rb.Tag is not string tag)
            return;

        if (Enum.TryParse<VietnameseInputMethod>(tag, out var method))
        {
            _settings.VietnameseMethod = method;
            _hook.ResetWord();
            SettingsStore.Save(_settings);
        }
    }

    private void OptionToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing)
            return;

        _settings.EnableRightAltGlobal = OptRightAltGlobal.IsChecked == true;
        _settings.EnableSsToEszett = OptSsToEszett.IsChecked == true;
        _settings.SwapYZInGermanKeymap = OptSwapYZ.IsChecked == true;
        _settings.ModernTonePlacement = OptModernTone.IsChecked == true;
        _settings.EnableEnglishRestore = OptEnglishRestore.IsChecked == true;
        _settings.MacrosEnabled = OptMacrosEnabled.IsChecked == true;
        _settings.MacrosInVietnamese = OptMacrosInVi.IsChecked == true;
        bool autoUpdateChanged = _settings.AutoCheckUpdates != (OptAutoCheckUpdates.IsChecked == true);
        _settings.ShowOsdOnSwitch = OptShowOsd.IsChecked == true;
        _settings.PerAppExclusionEnabled = OptPerAppExclusion.IsChecked == true;
        _settings.StartMinimizedToTray = OptStartMinimized.IsChecked == true;
        _settings.AutoCheckUpdates = OptAutoCheckUpdates.IsChecked == true;
        _settings.EnableNewYear2027Effect = OptNewYear2027Effect.IsChecked == true;
        UpdateNewYear2027BadgeVisibility();
        if (!_settings.EnableNewYear2027Effect)
            StopNewYear2027Intro();

        if (autoUpdateChanged)
            SyncUpdateTimerState();

        _hook.RefreshForegroundExclusion();
        SettingsStore.Save(_settings);
    }

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing)
            return;

        bool enabled = OptRunAtStartup.IsChecked == true;
        if (!StartupAndElevationService.SetRunAtStartup(enabled))
        {
            _initializing = true;
            OptRunAtStartup.IsChecked = !enabled;
            _initializing = false;
            return;
        }

        _settings.RunAtStartup = enabled;
        SettingsStore.Save(_settings);
    }

    private void UiLanguage_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing || sender is not RadioButton rb || rb.Tag is not string tag)
            return;

        if (Enum.TryParse<UiLanguageMode>(tag, out var langMode))
        {
            _settings.UiLanguage = langMode;
            LocalizationService.Apply(langMode);
            SettingsStore.Save(_settings);
        }
    }

    private void Hotkey_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing || sender is not RadioButton rb || rb.Tag is not string tag)
            return;

        if (Enum.TryParse<SwitchHotkeyMode>(tag, out var hk))
        {
            _settings.SwitchHotkey = hk;
            UpdateHotkeyBadge();
            SettingsStore.Save(_settings);
        }
    }

    private void ClearTest_Click(object sender, RoutedEventArgs e)
    {
        TestInputBox.Clear();
        TestInputBox.Focus();
    }

    private void DictSearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RenderDictionary();

    private void ArtFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton rb && rb.Tag is string tag)
        {
            _dictFilter = tag;
            RenderDictionary();
        }
    }

    private void OpenPopup_Click(object sender, RoutedEventArgs e) =>
        _quickLookup.OpenWithQuery(DictSearchBox.Text);

    private void ToggleCharBar_Click(object sender, RoutedEventArgs e)
    {
        if (_charBar.IsVisible)
            _charBar.HideAnimated();
        else
            _charBar.ShowAnimated();
    }

    private void AddMacro_Click(object sender, RoutedEventArgs e)
    {
        string trigger = MacroTriggerBox.Text.Trim();
        string replacement = MacroReplaceBox.Text.Trim();
        if (string.IsNullOrEmpty(trigger) || string.IsNullOrEmpty(replacement))
            return;

        if (!MacroPackService.IsValidTrigger(trigger))
        {
            MessageBox.Show(
                this,
                LocalizationService.Get("Str_Macros_InvalidTrigger"),
                LocalizationService.Get("Str_Macros_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            MacroTriggerBox.Focus();
            MacroTriggerBox.SelectAll();
            return;
        }

        // Copy-on-write so the hook thread never enumerates a list being mutated on the UI thread.
        var nextMacros = _settings.Macros
            .Where(m => !string.Equals(m.Trigger, trigger, StringComparison.OrdinalIgnoreCase))
            .ToList();
        nextMacros.Insert(0, new MacroEntry
        {
            Trigger = trigger,
            Replacement = replacement,
            CaseSensitive = MacroCaseCheck.IsChecked == true,
            Enabled = true
        });
        _settings.Macros = nextMacros;
        MacroTriggerBox.Clear();
        MacroReplaceBox.Clear();
        SettingsStore.Save(_settings);
        RenderMacros();
    }

    private void ImportMacros_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Get("Str_Macros_Import"),
            Filter = "GVAKey macro packs (*.json)|*.json|JSON files (*.json)|*.json",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            if (new FileInfo(dialog.FileName).Length > MacroPackService.MaxJsonCharacters * 4L)
                throw new InvalidDataException("Macro pack file is too large.");

            string json = File.ReadAllText(dialog.FileName);
            var result = MacroPackService.Import(json, _settings.Macros);
            var previousMacros = _settings.Macros;
            _settings.Macros = result.Macros.ToList();
            if (!SettingsStore.TrySave(_settings))
            {
                _settings.Macros = previousMacros;
                MessageBox.Show(
                    this,
                    LocalizationService.Get("Str_Macros_SaveFailed"),
                    LocalizationService.Get("Str_Macros_Title"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            RenderMacros();

            MessageBox.Show(
                this,
                LocalizationService.Format(
                    "Str_Macros_ImportResultFmt",
                    result.PackName,
                    result.AddedCount,
                    result.DuplicateCount),
                LocalizationService.Get("Str_Macros_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            MessageBox.Show(
                this,
                LocalizationService.Format("Str_Macros_ImportErrorFmt", ex.Message),
                LocalizationService.Get("Str_Macros_Title"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ResetMacros_Click(object sender, RoutedEventArgs e)
    {
        _settings.Macros = GvaSettings.CreateDefaultMacros();
        SettingsStore.Save(_settings);
        RenderMacros();
    }

    private void BrowseWallpaper_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationService.Get("Str_Appear_DialogTitle"),
            Filter = LocalizationService.Get("Str_Appear_DialogFilter")
        };
        if (dialog.ShowDialog() == true)
        {
            if (TryLoadCustomWallpaper(dialog.FileName) is null)
            {
                CustomWallpaperPathText.Text = LocalizationService.Get("Str_Appear_InvalidCustom");
                return;
            }

            _settings.CustomWallpaperPath = dialog.FileName;
            _settings.SelectedWallpaper = "custom";
            CustomWallpaperPathText.Text = Path.GetFileName(dialog.FileName);
            ApplyWallpaper();
            BuildWallpaperThumbnails();
            SettingsStore.Save(_settings);
        }
    }

    private void WallpaperSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing)
            return;

        _settings.WallpaperScrimOpacity = Math.Clamp(ScrimSlider.Value, 0.30, 0.95);
        _settings.WallpaperBlurRadius = Math.Clamp(BlurSlider.Value, 0.0, 24.0);
        UpdateWallpaperAdjustments();

        _hasPendingWallpaperSave = true;
        _wallpaperSaveTimer.Stop();
        _wallpaperSaveTimer.Start();
    }

    private void SaveExcludedApps_Click(object sender, RoutedEventArgs e)
    {
        _settings.ExcludedApps = ExcludedAppsBox.Text
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _hook.RefreshForegroundExclusion();
        SettingsStore.Save(_settings);
    }

    private async Task RefreshImeConflictBannerAsync(bool force)
    {
        if (_allowClose || _imeBannerDismissedForSession || _settings.DismissedImeConflictWarning || _imeCheckInFlight)
            return;

        if (!force && (DateTime.UtcNow - _lastImeCheckUtc) < TimeSpan.FromSeconds(5))
            return;

        _imeCheckInFlight = true;
        _lastImeCheckUtc = DateTime.UtcNow;
        try
        {
            bool useEnglish = LocalizationService.IsEnglish;
            var (detected, layoutName) = await Task.Run(() =>
            {
                var imes = ConflictingImeDetector.DetectRunning();
                string? layout = ConflictingImeDetector.GetConflictingLayoutName(
                    ConflictingImeDetector.GetActiveWindowsLangId(),
                    english: useEnglish);
                return (imes, layout);
            });
            if (_allowClose || _imeBannerDismissedForSession || _settings.DismissedImeConflictWarning)
                return;

            string msg = ConflictingImeDetector.FormatBannerMessage(detected, layoutName, english: useEnglish);
            if (msg.Length > 0)
            {
                ImeConflictText.Text = msg;
                ImeConflictBanner.Visibility = Visibility.Visible;
            }
            else
            {
                ImeConflictBanner.Visibility = Visibility.Collapsed;
            }
        }
        finally
        {
            _imeCheckInFlight = false;
        }
    }

    private void DismissImeBannerSession_Click(object sender, RoutedEventArgs e)
    {
        _imeBannerDismissedForSession = true;
        ImeConflictBanner.Visibility = Visibility.Collapsed;
    }

    private void DismissImeBannerForever_Click(object sender, RoutedEventArgs e)
    {
        _imeBannerDismissedForSession = true;
        _settings.DismissedImeConflictWarning = true;
        ImeConflictBanner.Visibility = Visibility.Collapsed;
        SettingsStore.Save(_settings);
    }

    private void StartUpdateTimer(bool triggerInitialCheck)
    {
        if (_updateTimer is null)
        {
            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            _updateTimer.Tick += async (_, _) =>
            {
                if (!_allowClose && _settings.AutoCheckUpdates)
                    await CheckForUpdatesAsync(manual: false);
            };
        }

        if (!_updateTimer.IsEnabled)
            _updateTimer.Start();

        if (triggerInitialCheck)
            _ = CheckForUpdatesAfterStartupAsync();
    }

    private void SyncUpdateTimerState()
    {
        if (_settings.AutoCheckUpdates)
        {
            StartUpdateTimer(triggerInitialCheck: false);
            if (!_updateBusy && _availableUpdate is null)
                _ = CheckForUpdatesAsync(manual: false);
        }
        else
        {
            _updateTimer?.Stop();
        }
    }

    private async Task CheckForUpdatesAfterStartupAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(3));
        if (!_allowClose && _settings.AutoCheckUpdates)
            await CheckForUpdatesAsync(manual: false);
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy)
            return;

        if (_availableUpdate is not null)
        {
            await PromptAndApplyUpdateAsync(_availableUpdate);
            return;
        }

        await CheckForUpdatesAsync(manual: true);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (_updateBusy)
            return;

        _updateBusy = true;
        SetUpdateUi(UpdateUi.Checking);
        try
        {
            UpdateCheckResult result;
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12)))
                result = await _updateService.CheckAsync(cts.Token);

            if (_allowClose)
                return;

            if (result.Status == UpdateCheckStatus.Available && result.Release is not null)
            {
                _availableUpdate = result.Release;
                SetUpdateUi(UpdateUi.Available);
            }
            else if (result.Status == UpdateCheckStatus.UpToDate)
            {
                _availableUpdate = null;
                SetUpdateUi(UpdateUi.UpToDate);
            }
            else
            {
                _availableUpdate = null;
                // Silent background checks stay neutral when offline; a manual click shows the error.
                SetUpdateUi(manual ? UpdateUi.Error : UpdateUi.Idle, result.Error);
            }

            if (!manual)
                return;

            if (result.Status == UpdateCheckStatus.UpToDate)
            {
                MessageBox.Show(this,
                    LocalizationService.Format("Str_Update_UpToDateMsgFmt", _updateService.CurrentVersionText),
                    LocalizationService.Get("Str_Update_DialogTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else if (result.Status == UpdateCheckStatus.Available && result.Release is not null)
            {
                await PromptAndApplyUpdateAsync(result.Release);
            }
            else
            {
                MessageBox.Show(this,
                    LocalizationService.Format("Str_Update_CheckFailedMsgFmt", result.Error ?? LocalizationService.Get("Str_Update_ErrorDefault")),
                    LocalizationService.Get("Str_Update_DialogTitle"), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        finally
        {
            _updateBusy = false;
        }
    }

    private async Task PromptAndApplyUpdateAsync(ReleaseInfo release)
    {
        _availableUpdate = release;
        _updateBusy = true;
        try
        {
            MessageBoxResult answer = MessageBox.Show(this,
                LocalizationService.Format("Str_Update_ConfirmMsgFmt", release.VersionText),
                LocalizationService.Get("Str_Update_DialogTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (_allowClose || answer != MessageBoxResult.Yes)
                return;

            SetUpdateUi(UpdateUi.Downloading, "0");
            var progress = new Progress<int>(percent =>
            {
                if (!_allowClose)
                    SetUpdateUi(UpdateUi.Downloading, percent.ToString());
            });

            using var downloadCts = new CancellationTokenSource();
            _updateDownloadCts = downloadCts;
            try
            {
                await _updateService.DownloadAndApplyAsync(release, progress, downloadCts.Token);
            }
            finally
            {
                if (ReferenceEquals(_updateDownloadCts, downloadCts))
                    _updateDownloadCts = null;
            }

            if (_allowClose)
                return;

            _availableUpdate = null;
            SetUpdateUi(UpdateUi.Applying);
            _exitApp();
        }
        catch (OperationCanceledException) when (_allowClose)
        {
            // App is closing during update download.
        }
        catch (Exception ex)
        {
            if (_allowClose)
                return;
            SetUpdateUi(UpdateUi.Error, ex.Message);
            MessageBoxResult openPage = MessageBox.Show(this,
                LocalizationService.Format("Str_Update_ApplyFailedMsgFmt", ex.Message),
                LocalizationService.Get("Str_Update_DialogTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (openPage == MessageBoxResult.Yes)
                OpenReleasePage(release.ReleaseUrl);
        }
        finally
        {
            _updateBusy = false;
        }
    }

    private void SetUpdateUi(UpdateUi state, string? detail = null)
    {
        _updateUiState = state;
        _updateUiDetail = detail;

        string styleKey = state is UpdateUi.Available or UpdateUi.Downloading or UpdateUi.Applying
            ? "PrimaryButtonStyle"
            : "SecondaryButtonStyle";
        if (FindResource(styleKey) is Style style)
            UpdateButton.Style = style;

        switch (state)
        {
            case UpdateUi.Idle:
                UpdateButton.Content = LocalizationService.Get("Str_Update_Idle");
                UpdateButton.IsEnabled = true;
                UpdateButton.ToolTip = LocalizationService.Get("Str_Update_IdleTooltip");
                break;
            case UpdateUi.Checking:
                UpdateButton.Content = LocalizationService.Get("Str_Update_Checking");
                UpdateButton.IsEnabled = false;
                UpdateButton.ToolTip = LocalizationService.Get("Str_Update_IdleTooltip");
                break;
            case UpdateUi.UpToDate:
                UpdateButton.Content = LocalizationService.Format("Str_Update_UpToDateFmt", _updateService.CurrentVersionText);
                UpdateButton.IsEnabled = true;
                UpdateButton.ToolTip = LocalizationService.Get("Str_Update_UpToDateTooltip");
                break;
            case UpdateUi.Available:
                UpdateButton.Content = LocalizationService.Format("Str_Update_AvailableFmt", _availableUpdate?.VersionText ?? string.Empty);
                UpdateButton.IsEnabled = true;
                UpdateButton.ToolTip = LocalizationService.Format("Str_Update_AvailableTooltipFmt", _availableUpdate?.VersionText ?? string.Empty);
                break;
            case UpdateUi.Downloading:
                UpdateButton.Content = detail is null
                    ? LocalizationService.Get("Str_Update_Downloading")
                    : LocalizationService.Format("Str_Update_DownloadingFmt", detail);
                UpdateButton.IsEnabled = false;
                UpdateButton.ToolTip = LocalizationService.Get("Str_Update_DownloadingTooltip");
                break;
            case UpdateUi.Applying:
                UpdateButton.Content = LocalizationService.Get("Str_Update_Applying");
                UpdateButton.IsEnabled = false;
                UpdateButton.ToolTip = LocalizationService.Get("Str_Update_ApplyingTooltip");
                break;
            case UpdateUi.Error:
                UpdateButton.Content = LocalizationService.Get("Str_Update_Error");
                UpdateButton.IsEnabled = true;
                UpdateButton.ToolTip = string.IsNullOrWhiteSpace(detail)
                    ? LocalizationService.Get("Str_Update_ErrorDefault")
                    : detail;
                break;
        }
    }

    private static void OpenReleasePage(string url)
    {
        if (!GitHubReleaseParser.IsSafeHttpsUrl(url))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
        }
    }

    private async void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var (langId, imes) = await Task.Run(() =>
            {
                int id = ConflictingImeDetector.GetActiveWindowsLangId();
                var names = ConflictingImeDetector.DetectRunning();
                return (id, names);
            });
            if (_allowClose)
                return;

            string report = CrashLogService.BuildDiagnosticsReport(
                _updateService.CurrentVersionText,
                _settings.ActiveMode.ToString(),
                _settings.GermanLayout.ToString(),
                _settings.VietnameseMethod.ToString(),
                StartupAndElevationService.IsRunningAsAdministrator(),
                langId,
                imes,
                _settings.ExcludedApps.Count,
                _settings.AutoCheckUpdates);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    System.Windows.Clipboard.SetText(report);
                    break;
                }
                catch (ExternalException) when (attempt < 2)
                {
                    await Task.Delay(25);
                    if (_allowClose)
                        return;
                }
            }

            CopyDiagnosticsBtn.Content = LocalizationService.Get("Str_Diag_CopiedBtn");
            DiagnosticsHintText.Text = LocalizationService.Get("Str_Diag_CopiedHint");
        }
        catch
        {
            if (!_allowClose)
                CopyDiagnosticsBtn.Content = LocalizationService.Get("Str_Diag_CopyFailedBtn");
        }
    }

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        if (_restartElevated is not null)
        {
            _restartElevated();
        }
        else if (StartupAndElevationService.RestartAsAdministrator("--elevated-relaunch"))
        {
            _exitApp();
        }
    }
}
