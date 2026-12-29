using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GVAKey.App.Services;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Key = System.Windows.Input.Key;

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

    private UIElement BuildEntryCard(GermanDictEntry entry) =>
        DictionaryEntryCardFactory.Create(this, entry, compact: true, e =>
        {
            string spoken = $"{e.Article} {e.Word}";
            _tts.SpeakGerman(spoken, out string? note);
            StatusText.Text = string.IsNullOrEmpty(note)
                ? LocalizationService.Format("Str_Lookup_SpeakingFmt", spoken)
                : note;
        });
}
