using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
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

    private sealed class KeycapVisual(Border card, ScaleTransform scale, SolidColorBrush bg, SolidColorBrush border)
    {
        public Border Card { get; } = card;
        public ScaleTransform Scale { get; } = scale;
        public SolidColorBrush Bg { get; } = bg;
        public SolidColorBrush Border { get; } = border;
        public int Gen { get; set; }
        public DispatcherTimer? Timer { get; set; }
    }

    private static readonly MediaColor KeycapIdleBg = MediaColor.FromRgb(0x25, 0x26, 0x2B);
    private static readonly MediaColor KeycapIdleBorder = MediaColor.FromRgb(0x3A, 0x3C, 0x44);
    private static readonly MediaColor KeycapActiveBg = MediaColor.FromRgb(0x2E, 0x29, 0x21);
    private static readonly MediaColor KeycapActiveBorder = MediaColor.FromRgb(0xD8, 0x92, 0x32);

    private readonly Dictionary<char, KeycapVisual> _liveKeycaps = new();
    private string _activeSection = "typing";
    private string _currentWallpaperKey = string.Empty;
    private int _wallpaperAnimGen;
    private string _dictFilter = "all";
    private bool _allowClose;
    private bool _initializing = true;

    private static readonly (string Id, string Label, string Uri)[] BuiltInWallpapers =
    [
        ("01-braun-studio", "Braun Studio", "pack://application:,,,/Assets/Wallpapers/01-braun-studio.jpg"),
        ("02-berlin-dusk", "Berlin Dusk", "pack://application:,,,/Assets/Wallpapers/02-berlin-dusk.jpg"),
        ("03-typist-rain", "Typist Rain", "pack://application:,,,/Assets/Wallpapers/03-typist-rain.jpg"),
        ("none", "Pure Graphite", "")
    ];

    public MainWindow(
        GvaSettings settings,
        KeyboardHookService hook,
        GermanDictionaryService dictionary,
        TtsService tts,
        CharBarWindow charBar,
        QuickLookupWindow quickLookup,
        Action exitApp)
    {
        InitializeComponent();
        _settings = settings;
        _hook = hook;
        _dictionary = dictionary;
        _tts = tts;
        _charBar = charBar;
        _quickLookup = quickLookup;
        _exitApp = exitApp;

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

        DictSubtitle.Text = $"{_dictionary.Count} danh từ Goethe A1–B2 offline · tra theo từ Đức, ae/oe/ue/ss, tiếng Việt hoặc Anh";

        LoadSettingsIntoUi();
        BuildKeycapLegend();
        BuildWallpaperThumbnails();
        ApplyWallpaper();
        RenderDictionary();
        RenderMacros();

        _initializing = false;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.ApplyDarkWindowChrome(hwnd);
    }

    public void ForceClose()
    {
        _allowClose = true;
        Close();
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

        PageSubtitle.Text = section switch
        {
            "typing" => "Bộ gõ 3-trong-1 trên bàn phím US QWERTY",
            "dictionary" => "Kho danh từ der / die / das offline kèm phát âm",
            "macros" => "Bảng gõ tắt cụm từ tiếng Đức & email",
            "appearance" => "Tùy biến hình nền, độ tối lớp phủ và độ mờ",
            "settings" => "Phím tắt chuyển đổi, loại trừ IDE và khởi động",
            _ => "GVAKey"
        };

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
            InputMode.German => ("DE · Deutsch", MediaColor.FromRgb(0xD8, 0x92, 0x32)),
            InputMode.Vietnamese => ("VI · Tiếng Việt", MediaColor.FromRgb(0xC8, 0x5A, 0x4B)),
            _ => ("EN · English", MediaColor.FromRgb(0x85, 0x85, 0x8B))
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
        char key = char.ToLowerInvariant(ch);
        if (!_liveKeycaps.TryGetValue(key, out var visual))
            return;

        int gen = ++visual.Gen;
        if (!MotionHelper.IsReducedMotion)
            MotionHelper.AnimateScale(visual.Scale, 0.97, 90);
        MotionHelper.AnimateBrushColor(visual.Border, KeycapActiveBorder, 90);
        MotionHelper.AnimateBrushColor(visual.Bg, KeycapActiveBg, 90);

        visual.Timer?.Stop();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (gen != visual.Gen)
                return;

            if (!MotionHelper.IsReducedMotion)
                MotionHelper.AnimateScale(visual.Scale, 1.0, 140);
            MotionHelper.AnimateBrushColor(visual.Border, KeycapIdleBorder, 160);
            MotionHelper.AnimateBrushColor(visual.Bg, KeycapIdleBg, 160);
        };
        visual.Timer = timer;
        timer.Start();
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

        HotkeyCtrlShift.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.CtrlShift;
        HotkeyAltZ.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.AltZ;
        HotkeyCtrlAltG.IsChecked = _settings.SwitchHotkey == SwitchHotkeyMode.CtrlAltG;
        UpdateHotkeyBadge();

        OptShowOsd.IsChecked = _settings.ShowOsdOnSwitch;
        OptPerAppExclusion.IsChecked = _settings.PerAppExclusionEnabled;
        OptRunAtStartup.IsChecked = _settings.RunAtStartup;
        OptStartMinimized.IsChecked = _settings.StartMinimizedToTray;
        ExcludedAppsBox.Text = string.Join(", ", _settings.ExcludedApps);

        ScrimSlider.Value = _settings.WallpaperScrimOpacity;
        BlurSlider.Value = _settings.WallpaperBlurRadius;
        ScrimValueText.Text = $"{(int)Math.Round(_settings.WallpaperScrimOpacity * 100)}%";
        BlurValueText.Text = $"{(int)Math.Round(_settings.WallpaperBlurRadius)} px";

        CustomWallpaperPathText.Text = string.IsNullOrWhiteSpace(_settings.CustomWallpaperPath)
            ? "Chưa chọn ảnh riêng"
            : Path.GetFileName(_settings.CustomWallpaperPath);
    }

    private void BuildKeycapLegend()
    {
        foreach (var visual in _liveKeycaps.Values)
            visual.Timer?.Stop();

        KeycapLegendPanel.Children.Clear();
        _liveKeycaps.Clear();

        (string keys, string outChar, char liveKey)[] pairs = _settings.GermanLayout switch
        {
            GermanLayoutMode.GermanKeymapUsSafe =>
            [
                ("[", "ü", '['),
                (";", "ö", ';'),
                ("'", "ä", '\''),
                ("-", "ß", '-'),
                ("Shift+-", "ẞ", '_'),
                ("RAlt+-", "- (gốc)", '-'),
                ("RAlt+e", "€", 'e'),
                ("RAlt+,", "„", ',')
            ],
            GermanLayoutMode.VietTelex =>
            [
                ("a + w", "ä", 'w'),
                ("o + w", "ö", 'w'),
                ("u + w", "ü", 'w'),
                ("s + z", "ß", 'z'),
                ("RAlt+a", "ä", 'a'),
                ("RAlt+o", "ö", 'o'),
                ("RAlt+e", "€", 'e'),
                ("RAlt+,", "„", ',')
            ],
            _ =>
            [
                ("a + e", "ä", 'e'),
                ("o + e", "ö", 'e'),
                ("u + e", "ü", 'e'),
                ("s + z", "ß", 'z'),
                ("S + Z", "ẞ", 'z'),
                ("RAlt+e", "€", 'e'),
                ("RAlt+,", "„", ','),
                ("RAlt+.", "“", '.')
            ]
        };

        foreach (var (keys, outChar, liveKey) in pairs)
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
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 8, 8),
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = scale
            };

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
            row.Children.Add(new TextBlock
            {
                Text = keys,
                FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                FontSize = 11.5,
                Foreground = (SolidColorBrush)FindResource("BrushTextSecondary"),
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = "→",
                FontSize = 11.5,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = outChar,
                FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                FontSize = 12.5,
                FontWeight = FontWeights.Medium,
                Foreground = (SolidColorBrush)FindResource("BrushTextPrimary"),
                VerticalAlignment = VerticalAlignment.Center
            });

            cap.Child = row;
            KeycapLegendPanel.Children.Add(cap);
            _liveKeycaps.TryAdd(liveKey, new KeycapVisual(cap, scale, bgBrush, borderBrush));
        }
    }

    private void BuildWallpaperThumbnails()
    {
        WallpaperGrid.Children.Clear();

        foreach (var (id, label, uri) in BuiltInWallpapers)
        {
            bool selected = string.Equals(_settings.SelectedWallpaper, id, StringComparison.OrdinalIgnoreCase);

            var card = new Border
            {
                Background = new SolidColorBrush(MediaColor.FromRgb(0x1E, 0x1F, 0x24)),
                BorderBrush = new SolidColorBrush(selected
                    ? MediaColor.FromRgb(0xD8, 0x92, 0x32)
                    : MediaColor.FromArgb(0x1E, 0xED, 0xED, 0xED)),
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(4),
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel();
            var preview = new Border
            {
                Height = 80,
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(MediaColor.FromRgb(0x14, 0x14, 0x15)),
                ClipToBounds = true
            };

            if (!string.IsNullOrEmpty(uri))
            {
                preview.Child = new System.Windows.Controls.Image
                {
                    Source = new BitmapImage(new Uri(uri)),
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
                FontSize = 12,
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

    private void UpdateWallpaperAdjustments()
    {
        WallpaperScrim.Opacity = Math.Clamp(_settings.WallpaperScrimOpacity, 0.30, 0.95);
        WallpaperBlur.Radius = Math.Clamp(_settings.WallpaperBlurRadius, 0.0, 24.0);
        ScrimValueText.Text = $"{(int)Math.Round(WallpaperScrim.Opacity * 100)}%";
        BlurValueText.Text = $"{(int)Math.Round(WallpaperBlur.Radius)} px";
    }

    private (ImageSource? Source, string Key) ResolveWallpaper()
    {
        if (_settings.SelectedWallpaper == "none")
            return (null, "none");

        if (_settings.SelectedWallpaper == "custom" &&
            !string.IsNullOrWhiteSpace(_settings.CustomWallpaperPath) &&
            File.Exists(_settings.CustomWallpaperPath))
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(_settings.CustomWallpaperPath);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                return (bmp, "custom:" + _settings.CustomWallpaperPath);
            }
            catch
            {
                // Fallback to built-in studio wallpaper.
            }
        }

        var match = BuiltInWallpapers.FirstOrDefault(w =>
            string.Equals(w.Id, _settings.SelectedWallpaper, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(match.Uri))
            return (new BitmapImage(new Uri(match.Uri)), match.Id);

        return (new BitmapImage(new Uri(BuiltInWallpapers[0].Uri)), BuiltInWallpapers[0].Id);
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
        var hits = _dictionary.Search(query, maxResults: 80);

        if (_dictFilter != "all")
            hits = hits.Where(h => string.Equals(h.Article, _dictFilter, StringComparison.OrdinalIgnoreCase)).ToList();

        var shown = hits.Take(36).ToList();
        DictStatusText.Text = string.IsNullOrWhiteSpace(query)
            ? $"Hiển thị {shown.Count} / {_dictionary.Count} danh từ"
            : $"Tìm thấy {hits.Count} kết quả (hiển thị {shown.Count})";

        foreach (var entry in shown)
            DictResultsPanel.Children.Add(BuildDictRow(entry));
    }

    private UIElement BuildDictRow(GermanDictEntry entry)
    {
        MediaColor artColor = entry.Article switch
        {
            "der" => MediaColor.FromRgb(0x5B, 0x9B, 0xD5),
            "die" => MediaColor.FromRgb(0xD9, 0x6B, 0x6B),
            _ => MediaColor.FromRgb(0x63, 0xB3, 0x83)
        };

        var rowCard = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromArgb(0xDC, 0x19, 0x19, 0x1B)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(0x16, 0xED, 0xED, 0xED)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        // Article pill
        var pill = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromArgb(0x28, artColor.R, artColor.G, artColor.B)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(0x64, artColor.R, artColor.G, artColor.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Height = 24,
            Width = 40,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
            Child = new TextBlock
            {
                Text = entry.Article,
                FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(artColor),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        Grid.SetColumn(pill, 0);
        grid.Children.Add(pill);

        // Info column
        var info = new StackPanel();
        var topLine = new StackPanel { Orientation = Orientation.Horizontal };
        topLine.Children.Add(new TextBlock
        {
            Text = entry.Word,
            FontSize = 14.5,
            FontWeight = FontWeights.Medium,
            Foreground = (SolidColorBrush)FindResource("BrushTextPrimary")
        });
        if (!string.IsNullOrWhiteSpace(entry.Plural) && entry.Plural != "-")
        {
            topLine.Children.Add(new TextBlock
            {
                Text = $"· {entry.Plural}",
                FontSize = 12,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(8, 2, 0, 0)
            });
        }
        topLine.Children.Add(new TextBlock
        {
            Text = entry.Level,
            FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
            FontSize = 10.5,
            Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
            Margin = new Thickness(10, 3, 0, 0)
        });
        info.Children.Add(topLine);

        info.Children.Add(new TextBlock
        {
            Text = $"{entry.MeaningVi}  —  {entry.MeaningEn}",
            FontSize = 12.5,
            Foreground = (SolidColorBrush)FindResource("BrushTextSecondary"),
            Margin = new Thickness(0, 3, 0, 0)
        });

        if (!string.IsNullOrWhiteSpace(entry.Example))
        {
            info.Children.Add(new TextBlock
            {
                Text = entry.Example,
                FontSize = 11.5,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(0, 2, 0, 0)
            });
        }

        Grid.SetColumn(info, 1);
        grid.Children.Add(info);

        // TTS button
        var speakBtn = new Button
        {
            Style = (Style)FindResource("SecondaryButtonStyle"),
            Width = 32,
            Height = 32,
            Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = $"Nghe: {entry.Article} {entry.Word}",
            Content = new WpfPath
            {
                Data = Geometry.Parse("M 3,6 L 6,6 L 10,3 L 10,13 L 6,10 L 3,10 Z M 12.5,5.5 C 13.5,6.8 13.5,9.2 12.5,10.5"),
                Stroke = new SolidColorBrush(MediaColor.FromRgb(0xA1, 0xA1, 0xA6)),
                StrokeThickness = 1.4,
                Fill = MediaBrushes.Transparent,
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform
            }
        };
        speakBtn.Click += (_, _) =>
        {
            _tts.SpeakGerman($"{entry.Article} {entry.Word}", out string? note);
            if (!string.IsNullOrEmpty(note))
                DictStatusText.Text = note;
        };
        Grid.SetColumn(speakBtn, 2);
        grid.Children.Add(speakBtn);

        rowCard.Child = grid;
        return rowCard;
    }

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
                Content = "Xóa",
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0)
            };
            delBtn.Click += (_, _) =>
            {
                _settings.Macros.Remove(macro);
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
            _hook.Coordinator.ResetWord();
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
            _hook.Coordinator.ResetWord();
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
        _settings.ShowOsdOnSwitch = OptShowOsd.IsChecked == true;
        _settings.PerAppExclusionEnabled = OptPerAppExclusion.IsChecked == true;
        _settings.StartMinimizedToTray = OptStartMinimized.IsChecked == true;

        SettingsStore.Save(_settings);
    }

    private void StartupToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_initializing)
            return;

        bool enabled = OptRunAtStartup.IsChecked == true;
        _settings.RunAtStartup = enabled;
        StartupAndElevationService.SetRunAtStartup(enabled);
        SettingsStore.Save(_settings);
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

        _settings.Macros.RemoveAll(m => string.Equals(m.Trigger, trigger, StringComparison.OrdinalIgnoreCase));
        _settings.Macros.Insert(0, new MacroEntry
        {
            Trigger = trigger,
            Replacement = replacement,
            CaseSensitive = MacroCaseCheck.IsChecked == true,
            Enabled = true
        });
        MacroTriggerBox.Clear();
        MacroReplaceBox.Clear();
        SettingsStore.Save(_settings);
        RenderMacros();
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
            Title = "Chọn hình nền cho GVAKey",
            Filter = "Hình ảnh (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dialog.ShowDialog() == true)
        {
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
        SettingsStore.Save(_settings);
    }

    private void SaveExcludedApps_Click(object sender, RoutedEventArgs e)
    {
        _settings.ExcludedApps = ExcludedAppsBox.Text
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        SettingsStore.Save(_settings);
    }

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        if (StartupAndElevationService.RestartAsAdministrator())
            _exitApp();
    }
}
