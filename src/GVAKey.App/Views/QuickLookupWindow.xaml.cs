using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GVAKey.App.Services;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Button = System.Windows.Controls.Button;
using Cursors = System.Windows.Input.Cursors;
using Key = System.Windows.Input.Key;
using MediaColor = System.Windows.Media.Color;
using MediaBrushes = System.Windows.Media.Brushes;
using Orientation = System.Windows.Controls.Orientation;
using WpfPath = System.Windows.Shapes.Path;

namespace GVAKey.App.Views;

public partial class QuickLookupWindow : Window
{
    private readonly GermanDictionaryService _dictionary;
    private readonly TtsService _tts;
    private bool _qaMode;
    private int _animGen;
    private bool _isClosing;

    public QuickLookupWindow(GermanDictionaryService dictionary, TtsService tts)
    {
        InitializeComponent();
        _dictionary = dictionary;
        _tts = tts;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
                DismissAnimated();
        };

        Deactivated += (_, _) =>
        {
            if (!_qaMode)
                DismissAnimated();
        };

        LocalizationService.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => LocalizationService.LanguageChanged -= OnLanguageChanged;

        RenderResults(string.Empty);
    }

    private void OnLanguageChanged()
    {
        StatusText.Text = LocalizationService.Get("Str_Lookup_DefaultHint");
        RenderResults(SearchBox.Text);
    }

    public void OpenWithQuery(string? query, bool qaMode = false)
    {
        _animGen++;
        _isClosing = false;
        _qaMode = qaMode;
        StatusText.Text = LocalizationService.Get("Str_Lookup_DefaultHint");
        SearchBox.Text = query?.Trim() ?? string.Empty;
        RenderResults(SearchBox.Text);

        if (qaMode)
        {
            RootCard.BeginAnimation(OpacityProperty, null);
            PopupScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            PopupScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            PopupTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            RootCard.Opacity = 1.0;
            PopupScale.ScaleX = 1.0;
            PopupScale.ScaleY = 1.0;
            PopupTranslate.Y = 0.0;
            return;
        }

        bool wasVisible = IsVisible;
        if (!wasVisible)
        {
            RootCard.Opacity = 0.0;
            PopupScale.ScaleX = 0.97;
            PopupScale.ScaleY = 0.97;
            PopupTranslate.Y = 8.0;
            Show();
        }
        Activate();
        SearchBox.Focus();
        SearchBox.SelectAll();

        if (!wasVisible)
        {
            MotionHelper.AnimatePopupEnter(RootCard, PopupTranslate, PopupScale, 8.0, 0.97, 180);
        }
        else
        {
            MotionHelper.AnimateOpacity(RootCard, 1.0, 150);
            MotionHelper.AnimateTranslateY(PopupTranslate, 0.0, 150);
            MotionHelper.AnimateScale(PopupScale, 1.0, 150);
        }
    }

    private void DismissAnimated()
    {
        if (!IsVisible || _isClosing)
            return;

        _isClosing = true;
        int gen = _animGen;
        MotionHelper.AnimatePopupExit(RootCard, PopupTranslate, PopupScale, 5.0, 0.98, 130, () =>
        {
            if (gen == _animGen)
            {
                _isClosing = false;
                Hide();
            }
        });
    }

    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DismissAnimated();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RenderResults(SearchBox.Text);

    private void RenderResults(string query)
    {
        ResultsPanel.Children.Clear();
        var hits = _dictionary.Search(query, maxResults: 8);
        if (hits.Count == 0)
        {
            ResultsPanel.Children.Add(new TextBlock
            {
                Text = LocalizationService.Get("Str_Lookup_NoMatch"),
                FontSize = 13,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(4, 16, 4, 4),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            });
            return;
        }

        foreach (var entry in hits)
            ResultsPanel.Children.Add(BuildEntryCard(entry));
    }

    private UIElement BuildEntryCard(GermanDictEntry entry)
    {
        MediaColor artColor = entry.Article switch
        {
            "der" => MediaColor.FromRgb(0x5B, 0x9B, 0xD5),
            "die" => MediaColor.FromRgb(0xD9, 0x6B, 0x6B),
            _ => MediaColor.FromRgb(0x63, 0xB3, 0x83)
        };

        var card = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromRgb(0x21, 0x22, 0x26)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(0x18, 0xED, 0xED, 0xED)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var stack = new StackPanel();
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var pill = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromArgb(0x29, artColor.R, artColor.G, artColor.B)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(0x66, artColor.R, artColor.G, artColor.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(0, 0, 8, 0),
            Child = new TextBlock
            {
                Text = entry.Article,
                FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(artColor)
            }
        };
        titleRow.Children.Add(pill);

        titleRow.Children.Add(new TextBlock
        {
            Text = entry.Word,
            FontSize = 14.5,
            FontWeight = FontWeights.Medium,
            Foreground = (SolidColorBrush)FindResource("BrushTextPrimary"),
            VerticalAlignment = VerticalAlignment.Center
        });

        if (entry.Plural != "-" && !string.IsNullOrWhiteSpace(entry.Plural))
        {
            titleRow.Children.Add(new TextBlock
            {
                Text = $"· {entry.Plural}",
                FontSize = 12,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        stack.Children.Add(titleRow);

        stack.Children.Add(new TextBlock
        {
            Text = LocalizationService.IsEnglish
                ? $"{entry.MeaningEn}  —  {entry.MeaningVi}"
                : $"{entry.MeaningVi}  —  {entry.MeaningEn}",
            FontSize = 12.5,
            Foreground = (SolidColorBrush)FindResource("BrushTextSecondary"),
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap
        });

        if (!string.IsNullOrWhiteSpace(entry.Example))
        {
            stack.Children.Add(new TextBlock
            {
                Text = entry.Example,
                FontSize = 11.5,
                Foreground = (SolidColorBrush)FindResource("BrushTextMuted"),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }

        Grid.SetColumn(stack, 0);
        grid.Children.Add(stack);

        // TTS speaker button
        var speakBtn = new Button
        {
            Width = 30,
            Height = 30,
            VerticalAlignment = VerticalAlignment.Top,
            Style = (Style)FindResource("SecondaryButtonStyle"),
            Padding = new Thickness(0),
            Cursor = Cursors.Hand,
            ToolTip = LocalizationService.Get("Str_Lookup_SpeakTooltip"),
            Content = new WpfPath
            {
                Data = Geometry.Parse("M 3,6 L 6,6 L 10,3 L 10,13 L 6,10 L 3,10 Z M 12.5,5.5 C 13.5,6.8 13.5,9.2 12.5,10.5"),
                Stroke = new SolidColorBrush(MediaColor.FromRgb(0xA1, 0xA1, 0xA6)),
                StrokeThickness = 1.4,
                Fill = MediaBrushes.Transparent,
                Width = 16,
                Height = 16,
                Stretch = Stretch.Uniform
            }
        };
        speakBtn.Click += (_, _) =>
        {
            string spoken = $"{entry.Article} {entry.Word}";
            _tts.SpeakGerman(spoken, out string? note);
            StatusText.Text = string.IsNullOrEmpty(note)
                ? LocalizationService.Format("Str_Lookup_SpeakingFmt", spoken)
                : note;
        };
        Grid.SetColumn(speakBtn, 1);
        grid.Children.Add(speakBtn);

        card.Child = grid;
        return card;
    }
}
