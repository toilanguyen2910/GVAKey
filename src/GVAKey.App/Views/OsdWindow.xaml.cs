using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GVAKey.App.Interop;
using GVAKey.App.Services;
using GVAKey.Core.Models;
using MediaColor = System.Windows.Media.Color;

namespace GVAKey.App.Views;

public partial class OsdWindow : Window
{
    private readonly DispatcherTimer _hideTimer;
    private int _animGen;

    public OsdWindow()
    {
        InitializeComponent();
        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1150) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            int gen = _animGen;
            MotionHelper.AnimatePopupExit(RootBorder, OsdTranslate, null, 6.0, 1.0, 150, () =>
            {
                if (gen == _animGen)
                    Hide();
            });
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.MakeNoActivateToolWindow(hwnd);
    }

    public void ShowMode(InputMode mode, GvaSettings settings)
    {
        (string code, string label, MediaColor led) = mode switch
        {
            InputMode.German => ("DE", settings.GermanLayout switch
            {
                GermanLayoutMode.SmartTelex => "Smart Telex",
                GermanLayoutMode.GermanKeymapUsSafe => "US-Safe Keymap",
                _ => "Viet-Telex DE"
            }, MediaColor.FromRgb(0xD8, 0x92, 0x32)),
            InputMode.Vietnamese => ("VI", settings.VietnameseMethod == VietnameseInputMethod.Telex ? "Telex" : "VNI",
                MediaColor.FromRgb(0xC8, 0x5A, 0x4B)),
            _ => ("EN", "English", MediaColor.FromRgb(0x85, 0x85, 0x8B))
        };

        ModeCodeText.Text = code;
        PresetText.Text = label;
        _animGen++;
        MotionHelper.AnimateBrushColor(LedBrush, led, 140);

        // SystemParameters.WorkArea is already expressed in WPF 96-DPI DIPs (matches Window.Left/Top).
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - 20;
        Top = wa.Bottom - Height - 20;

        if (!IsVisible)
        {
            Opacity = 1.0;
            RootBorder.Opacity = 0.0;
            OsdTranslate.Y = 8.0;
            Show();
            MotionHelper.AnimatePopupEnter(RootBorder, OsdTranslate, null, 8.0, 1.0, 180);
        }
        else
        {
            MotionHelper.AnimateOpacity(RootBorder, 1.0, 150);
            MotionHelper.AnimateTranslateY(OsdTranslate, 0.0, 150);
        }

        _hideTimer.Stop();
        _hideTimer.Start();
    }
}
