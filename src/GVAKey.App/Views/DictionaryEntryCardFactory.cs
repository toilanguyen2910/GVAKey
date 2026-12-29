using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GVAKey.App.Services;
using GVAKey.Core.Models;
using Button = System.Windows.Controls.Button;
using Cursors = System.Windows.Input.Cursors;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using Orientation = System.Windows.Controls.Orientation;
using WpfPath = System.Windows.Shapes.Path;

namespace GVAKey.App.Views;

internal static class DictionaryEntryCardFactory
{
    private const string SpeakerGeometryData =
        "M 3,6 L 6,6 L 10,3 L 10,13 L 6,10 L 3,10 Z M 12.5,5.5 C 13.5,6.8 13.5,9.2 12.5,10.5";

    public static UIElement Create(
        FrameworkElement host,
        GermanDictEntry entry,
        bool compact,
        Action<GermanDictEntry> onSpeak)
    {
        MediaColor artColor = entry.Article switch
        {
            "der" => MediaColor.FromRgb(0x5B, 0x9B, 0xD5),
            "die" => MediaColor.FromRgb(0xD9, 0x6B, 0x6B),
            _ => MediaColor.FromRgb(0x63, 0xB3, 0x83)
        };

        var fontMono = (System.Windows.Media.FontFamily)host.FindResource("FontMono");
        var textPrimary = (SolidColorBrush)host.FindResource("BrushTextPrimary");
        var textSecondary = (SolidColorBrush)host.FindResource("BrushTextSecondary");
        var textMuted = (SolidColorBrush)host.FindResource("BrushTextMuted");

        var card = new Border
        {
            Background = new SolidColorBrush(compact
                ? MediaColor.FromRgb(0x21, 0x22, 0x26)
                : MediaColor.FromArgb(0xDC, 0x19, 0x19, 0x1B)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(compact ? (byte)0x18 : (byte)0x16, 0xED, 0xED, 0xED)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = compact ? new Thickness(12, 10, 12, 10) : new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 8)
        };

        var pill = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromArgb(compact ? (byte)0x29 : (byte)0x28, artColor.R, artColor.G, artColor.B)),
            BorderBrush = new SolidColorBrush(MediaColor.FromArgb(compact ? (byte)0x66 : (byte)0x64, artColor.R, artColor.G, artColor.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(5),
            Child = new TextBlock
            {
                Text = entry.Article,
                FontFamily = fontMono,
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(artColor),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var info = new StackPanel();
        var titleRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = compact ? VerticalAlignment.Center : VerticalAlignment.Top
        };

        if (compact)
        {
            pill.Padding = new Thickness(6, 1, 6, 1);
            pill.Margin = new Thickness(0, 0, 8, 0);
            titleRow.Children.Add(pill);
        }
        else
        {
            pill.Height = 24;
            pill.Width = 40;
            pill.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
            pill.VerticalAlignment = VerticalAlignment.Top;
            pill.Margin = new Thickness(0, 2, 0, 0);
        }

        titleRow.Children.Add(new TextBlock
        {
            Text = entry.Word,
            FontSize = 14.5,
            FontWeight = FontWeights.Medium,
            Foreground = textPrimary,
            VerticalAlignment = VerticalAlignment.Center
        });

        if (!string.IsNullOrWhiteSpace(entry.Plural) && entry.Plural != "-")
        {
            titleRow.Children.Add(new TextBlock
            {
                Text = $"· {entry.Plural}",
                FontSize = 12,
                Foreground = textMuted,
                Margin = new Thickness(8, compact ? 1 : 2, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        if (!compact)
        {
            titleRow.Children.Add(new TextBlock
            {
                Text = entry.Level,
                FontFamily = fontMono,
                FontSize = 10.5,
                Foreground = textMuted,
                Margin = new Thickness(10, 3, 0, 0)
            });
        }

        info.Children.Add(titleRow);

        var meaning = new TextBlock
        {
            Text = LocalizationService.IsEnglish
                ? $"{entry.MeaningEn}  —  {entry.MeaningVi}"
                : $"{entry.MeaningVi}  —  {entry.MeaningEn}",
            FontSize = 12.5,
            Foreground = textSecondary,
            Margin = new Thickness(0, compact ? 4 : 3, 0, 0)
        };
        if (compact)
            meaning.TextWrapping = TextWrapping.Wrap;
        info.Children.Add(meaning);

        if (!string.IsNullOrWhiteSpace(entry.Example))
        {
            var example = new TextBlock
            {
                Text = entry.Example,
                FontSize = 11.5,
                Foreground = textMuted,
                Margin = new Thickness(0, 2, 0, 0)
            };
            if (compact)
                example.TextTrimming = TextTrimming.CharacterEllipsis;
            info.Children.Add(example);
        }

        var speakBtn = new Button
        {
            Style = (Style)host.FindResource("SecondaryButtonStyle"),
            Width = compact ? 30 : 32,
            Height = compact ? 30 : 32,
            Padding = new Thickness(0),
            VerticalAlignment = compact ? VerticalAlignment.Top : VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            ToolTip = compact
                ? LocalizationService.Get("Str_Lookup_SpeakTooltip")
                : LocalizationService.Format("Str_Dict_SpeakTooltipFmt", $"{entry.Article} {entry.Word}"),
            Content = new WpfPath
            {
                Data = Geometry.Parse(SpeakerGeometryData),
                Stroke = new SolidColorBrush(MediaColor.FromRgb(0xA1, 0xA1, 0xA6)),
                StrokeThickness = 1.4,
                Fill = MediaBrushes.Transparent,
                Width = compact ? 16 : 15,
                Height = compact ? 16 : 15,
                Stretch = Stretch.Uniform
            }
        };
        speakBtn.Click += (_, _) => onSpeak(entry);

        var grid = new Grid();
        if (compact)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(info, 0);
            Grid.SetColumn(speakBtn, 1);
            grid.Children.Add(info);
            grid.Children.Add(speakBtn);
        }
        else
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(pill, 0);
            Grid.SetColumn(info, 1);
            Grid.SetColumn(speakBtn, 2);
            grid.Children.Add(pill);
            grid.Children.Add(info);
            grid.Children.Add(speakBtn);
        }

        card.Child = grid;
        return card;
    }
}
