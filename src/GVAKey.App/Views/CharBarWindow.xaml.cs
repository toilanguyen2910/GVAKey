using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using GVAKey.App.Interop;
using GVAKey.App.Services;
using Button = System.Windows.Controls.Button;

namespace GVAKey.App.Views;

public partial class CharBarWindow : Window
{
    private static readonly string[] GermanChars = ["ä", "ö", "ü", "Ä", "Ö", "Ü", "ß", "ẞ", "€", "„", "“", "§"];
    private readonly Action<string> _injectText;
    private int _animGen;

    public CharBarWindow(Action<string> injectText)
    {
        InitializeComponent();
        _injectText = injectText;

        var keyStyle = (Style)FindResource("KeycapButtonStyle");
        foreach (string ch in GermanChars)
        {
            string captured = ch;
            var btn = new Button
            {
                Content = ch,
                Style = keyStyle,
                Width = 34,
                Height = 34,
                Margin = new Thickness(2, 0, 2, 0),
                Padding = new Thickness(0),
                Focusable = false
            };
            btn.Click += (_, _) => _injectText(captured);
            KeyGrid.Children.Add(btn);
        }

        // SystemParameters.WorkArea is already expressed in WPF 96-DPI DIPs (matches Window.Left/Top).
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - Width) / 2.0;
        Top = wa.Bottom - Height - 36;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.MakeNoActivateToolWindow(hwnd);
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    public void ShowAnimated()
    {
        _animGen++;
        if (!IsVisible)
        {
            BarRoot.Opacity = 0.0;
            BarTranslate.Y = 8.0;
            Show();
            MotionHelper.AnimatePopupEnter(BarRoot, BarTranslate, null, 8.0, 1.0, 180);
        }
        else
        {
            MotionHelper.AnimateOpacity(BarRoot, 1.0, 150);
            MotionHelper.AnimateTranslateY(BarTranslate, 0.0, 150);
        }
    }

    public void HideAnimated()
    {
        if (!IsVisible)
            return;

        int gen = ++_animGen;
        MotionHelper.AnimatePopupExit(BarRoot, BarTranslate, null, 6.0, 1.0, 130, () =>
        {
            if (gen == _animGen)
                Hide();
        });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => HideAnimated();
}
