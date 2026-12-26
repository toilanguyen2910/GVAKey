using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GVAKey.App.Interop;
using GVAKey.App.Services;
using GVAKey.App.Views;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Application = System.Windows.Application;
using Clipboard = System.Windows.Clipboard;

namespace GVAKey.App;

public partial class App : Application
{
    private const string MutexName = @"Local\GVAKey_SingleInstance_Mutex";
    private const string ShowEventName = @"Local\GVAKey_ShowWindow_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _showWaitHandle;

    private GvaSettings _settings = new();
    private GermanDictionaryService _dictionary = null!;
    private TtsService _tts = null!;
    private KeyboardHookService _hook = null!;
    private TrayIconService _tray = null!;
    private OsdWindow _osd = null!;
    private CharBarWindow _charBar = null!;
    private QuickLookupWindow _quickLookup = null!;
    private MainWindow _mainWindow = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Automated visual QA screenshot mode — skips global hooks, tray, and single-instance lock.
        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--screenshot-qa", StringComparison.OrdinalIgnoreCase))
        {
            RunScreenshotQa(e.Args[1]);
            return;
        }

        _instanceMutex = new Mutex(true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                existing.Set();
            }
            catch { }
            Shutdown(0);
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _showWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => Dispatcher.BeginInvoke(ShowMainWindow),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        _settings = SettingsStore.Load();
        _dictionary = new GermanDictionaryService();
        _tts = new TtsService();
        _hook = new KeyboardHookService(_settings);
        _osd = new OsdWindow();
        _charBar = new CharBarWindow(text => _hook.SendCharacterDirect(text));
        _quickLookup = new QuickLookupWindow(_dictionary, _tts);
        _tray = new TrayIconService();

        _mainWindow = new MainWindow(_settings, _hook, _dictionary, _tts, _charBar, _quickLookup, ExitApplication);
        MainWindow = _mainWindow;

        _hook.ModeChanged += mode => Dispatcher.BeginInvoke(() => OnModeChanged(mode));
        _hook.KeycapTriggered += ch => Dispatcher.BeginInvoke(() => _mainWindow.HighlightKeycap(ch));
        _hook.QuickLookupRequested += () => Dispatcher.BeginInvoke(OpenQuickLookupWithSelection);
        _hook.CharBarToggleRequested += () => Dispatcher.BeginInvoke(ToggleCharBar);

        _tray.ModeSelected += mode => Dispatcher.BeginInvoke(() =>
        {
            _hook.SetMode(mode);
            SettingsStore.Save(_settings);
        });
        _tray.CycleRequested += () => Dispatcher.BeginInvoke(() =>
        {
            _hook.CycleMode();
            SettingsStore.Save(_settings);
        });
        _tray.OpenMainRequested += () => Dispatcher.BeginInvoke(ShowMainWindow);
        _tray.QuickLookupRequested += () => Dispatcher.BeginInvoke(OpenQuickLookupWithSelection);
        _tray.CharBarRequested += () => Dispatcher.BeginInvoke(ToggleCharBar);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(ExitApplication);

        _tray.UpdateMode(_settings.ActiveMode);
        _hook.Start();

        if (!_settings.StartMinimizedToTray)
            ShowMainWindow();
    }

    private void OnModeChanged(InputMode mode)
    {
        _tray.UpdateMode(mode);
        _mainWindow.SyncModeUi(mode);
        if (_settings.ShowOsdOnSwitch)
            _osd.ShowMode(mode, _settings);
    }

    private void ShowMainWindow()
    {
        if (!_mainWindow.IsVisible)
            _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ToggleCharBar()
    {
        if (_charBar.IsVisible)
            _charBar.HideAnimated();
        else
            _charBar.ShowAnimated();
    }

    private void OpenQuickLookupWithSelection()
    {
        string captured = string.Empty;
        try
        {
            bool hadText = Clipboard.ContainsText();
            string previousText = hadText ? Clipboard.GetText() : string.Empty;
            string sentinel = $"__GVAKEY_SENTINEL_{Guid.NewGuid():N}__";
            Clipboard.SetText(sentinel);
            NativeMethods.SendCtrlC();
            Thread.Sleep(75);
            string current = Clipboard.ContainsText() ? Clipboard.GetText() : string.Empty;
            if (!string.Equals(current, sentinel, StringComparison.Ordinal))
                captured = current;

            if (hadText)
                Clipboard.SetText(previousText);
            else
                Clipboard.Clear();
        }
        catch
        {
            // Clipboard temporarily locked by another process — open empty popup safely.
        }

        _quickLookup.OpenWithQuery(captured);
    }

    private void ExitApplication()
    {
        SettingsStore.Save(_settings);
        _showWaitHandle?.Unregister(null);
        _showEvent?.Dispose();
        _hook.Dispose();
        _tray.Dispose();
        _osd.Close();
        _charBar.Close();
        _quickLookup.Close();
        _mainWindow.ForceClose();
        _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        Shutdown(0);
    }

    private void RunScreenshotQa(string outputDir)
    {
        try
        {
            MotionHelper.DisableForScreenshotQa = true;
            Directory.CreateDirectory(outputDir);
            _settings = new GvaSettings
            {
                ActiveMode = InputMode.German,
                GermanLayout = GermanLayoutMode.SmartTelex,
                SelectedWallpaper = "01-braun-studio",
                WallpaperScrimOpacity = 0.72,
                WallpaperBlurRadius = 2.0,
                UiLanguage = "vi"
            };
            _dictionary = new GermanDictionaryService();
            _tts = new TtsService();
            _hook = new KeyboardHookService(_settings);
            _charBar = new CharBarWindow(_ => { });
            _quickLookup = new QuickLookupWindow(_dictionary, _tts);
            _mainWindow = new MainWindow(_settings, _hook, _dictionary, _tts, _charBar, _quickLookup, () => { });

            _mainWindow.Width = 960;
            _mainWindow.Height = 640;
            _mainWindow.WindowStartupLocation = WindowStartupLocation.Manual;
            _mainWindow.Left = -2000;
            _mainWindow.Top = -2000;
            _mainWindow.ShowInTaskbar = false;
            _mainWindow.Show();

            FlushDispatcher();
            _mainWindow.SwitchSection("typing");
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "main-typing.png"));

            _mainWindow.SwitchSection("dictionary");
            _mainWindow.SetDictionaryQuery("str");
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "dictionary-lookup.png"));

            _mainWindow.SelectWallpaper("02-berlin-dusk", save: false);
            _mainWindow.SwitchSection("appearance");
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "appearance-wallpaper.png"));

            _quickLookup.Left = -2000;
            _quickLookup.Top = -2000;
            _quickLookup.ShowInTaskbar = false;
            _quickLookup.Show();
            _quickLookup.OpenWithQuery("Straße", qaMode: true);
            FlushDispatcher();
            RenderElementToPng(_quickLookup, Path.Combine(outputDir, "popup-lookup.png"));

            _quickLookup.Close();
            _charBar.Close();
            _mainWindow.ForceClose();
            Shutdown(0);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            Shutdown(1);
        }
    }

    private void FlushDispatcher()
    {
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
        Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        Thread.Sleep(120);
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
    }

    private static void RenderElementToPng(FrameworkElement element, string filePath)
    {
        int width = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
        int height = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));

        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(element);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(filePath);
        encoder.Save(fs);
    }
}
