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
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace GVAKey.App;

public partial class App : Application
{
    private const string MutexName = @"Local\GVAKey_SingleInstance_Mutex";
    private const string ShowEventName = @"Local\GVAKey_ShowWindow_Event";
    private const string ElevatedRelaunchArg = "--elevated-relaunch";

    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _showWaitHandle;
    private bool _isShuttingDown;
    private bool _cleanupDone;
    private bool _isQaMode;
    private bool _quickLookupCapturing;

    private GvaSettings _settings = new();
    private GermanDictionaryService? _dictionary;
    private TtsService? _tts;
    private KeyboardHookService? _hook;
    private TrayIconService? _tray;
    private OsdWindow? _osd;
    private CharBarWindow? _charBar;
    private QuickLookupWindow? _quickLookup;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        RegisterCrashHandlers();

        // Automated visual QA screenshot mode — skips global hooks, tray, and single-instance lock.
        if (e.Args.Length >= 2 && string.Equals(e.Args[0], "--screenshot-qa", StringComparison.OrdinalIgnoreCase))
        {
            _isQaMode = true;
            UiLanguageMode qaLang = UiLanguageMode.Auto;
            for (int i = 2; i < e.Args.Length - 1; i++)
            {
                if (string.Equals(e.Args[i], "--lang", StringComparison.OrdinalIgnoreCase))
                {
                    qaLang = e.Args[i + 1].Trim().ToLowerInvariant() switch
                    {
                        "en" or "english" => UiLanguageMode.English,
                        "vi" or "vietnamese" => UiLanguageMode.Vietnamese,
                        _ => UiLanguageMode.Auto
                    };
                    break;
                }
            }
            RunScreenshotQa(e.Args[1], qaLang);
            return;
        }

        bool isElevatedRelaunch = e.Args.Any(
            a => string.Equals(a, ElevatedRelaunchArg, StringComparison.OrdinalIgnoreCase));

        if (!TryAcquireSingleInstanceMutex(isElevatedRelaunch))
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            Shutdown(0);
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _showWaitHandle = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) =>
            {
                if (!_isShuttingDown)
                    Dispatcher.BeginInvoke(ShowMainWindow);
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        _settings = SettingsStore.Load();
        LocalizationService.Apply(_settings.UiLanguage);
        _dictionary = new GermanDictionaryService();
        _tts = new TtsService();
        _hook = new KeyboardHookService(_settings);
        _osd = new OsdWindow();
        _charBar = new CharBarWindow(text => _hook.SendCharacterDirect(text));
        _quickLookup = new QuickLookupWindow(_dictionary, _tts);
        _tray = new TrayIconService();

        _mainWindow = new MainWindow(
            _settings,
            _hook,
            _dictionary,
            _tts,
            _charBar,
            _quickLookup,
            ExitApplication,
            RestartAsAdministrator);
        MainWindow = _mainWindow;

        _hook.ModeChanged += mode =>
        {
            if (!_isShuttingDown)
                Dispatcher.BeginInvoke(() => OnModeChanged(mode));
        };
        _hook.KeycapTriggered += ch =>
        {
            if (!_isShuttingDown && _mainWindow is { CanHighlightKeycaps: true } mw)
                Dispatcher.BeginInvoke(() => mw.HighlightKeycap(ch));
        };
        _hook.QuickLookupRequested += () =>
        {
            if (!_isShuttingDown)
                Dispatcher.BeginInvoke(() => _ = OpenQuickLookupAsync(captureSelection: true));
        };
        _hook.CharBarToggleRequested += () =>
        {
            if (!_isShuttingDown)
                Dispatcher.BeginInvoke(ToggleCharBar);
        };

        _tray.ModeSelected += mode => Dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown || _hook is null)
                return;
            _hook.SetMode(mode);
            SettingsStore.Save(_settings);
        });
        _tray.CycleRequested += () => Dispatcher.BeginInvoke(() =>
        {
            if (_isShuttingDown || _hook is null)
                return;
            _hook.CycleMode();
            SettingsStore.Save(_settings);
        });
        _tray.OpenMainRequested += () => Dispatcher.BeginInvoke(ShowMainWindow);
        _tray.QuickLookupRequested += () => Dispatcher.BeginInvoke(() => _ = OpenQuickLookupAsync(captureSelection: false));
        _tray.CharBarRequested += () => Dispatcher.BeginInvoke(ToggleCharBar);
        _tray.ExitRequested += () => Dispatcher.BeginInvoke(ExitApplication);

        _tray.UpdateMode(_settings.ActiveMode);
        bool hookStarted = _hook.Start();

        if (!_settings.StartMinimizedToTray)
            ShowMainWindow();

        if (!hookStarted)
        {
            ShowMainWindow();
            MessageBox.Show(
                LocalizationService.Format(
                    "Str_Hook_StartupDialogBodyFmt",
                    _hook.StartError ?? LocalizationService.Get("Str_Hook_UnknownError")),
                LocalizationService.Get("Str_Hook_StartupDialogTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        CleanupResources();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        CleanupResources();
        base.OnExit(e);
    }

    private bool TryAcquireSingleInstanceMutex(bool isElevatedRelaunch)
    {
        var mutex = new Mutex(initiallyOwned: false, MutexName);
        int maxAttempts = isElevatedRelaunch ? 25 : 2;
        int waitMs = isElevatedRelaunch ? 100 : 50;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                if (mutex.WaitOne(attempt == 0 && !isElevatedRelaunch ? 0 : waitMs, exitContext: false))
                {
                    _instanceMutex = mutex;
                    _ownsMutex = true;
                    return true;
                }
            }
            catch (AbandonedMutexException)
            {
                _instanceMutex = mutex;
                _ownsMutex = true;
                return true;
            }
        }

        mutex.Dispose();
        return false;
    }

    private bool RestartAsAdministrator()
    {
        if (_isShuttingDown)
            return false;

        _mainWindow?.FlushPendingSaves();
        SettingsStore.Save(_settings);

        // Release mutex ownership before spawning the elevated instance so it can acquire immediately.
        if (_instanceMutex is not null && _ownsMutex)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
                _ownsMutex = false;
            }
            catch (ApplicationException)
            {
            }
        }

        if (StartupAndElevationService.RestartAsAdministrator(ElevatedRelaunchArg))
        {
            ExitApplication();
            return true;
        }

        // User cancelled UAC or launch failed — re-acquire mutex to preserve single-instance guard.
        if (_instanceMutex is not null && !_ownsMutex)
        {
            try
            {
                _ownsMutex = _instanceMutex.WaitOne(0, exitContext: false);
            }
            catch (AbandonedMutexException)
            {
                _ownsMutex = true;
            }
        }

        return false;
    }

    private void OnModeChanged(InputMode mode)
    {
        if (_isShuttingDown)
            return;

        _tray?.UpdateMode(mode);
        _mainWindow?.SyncModeUi(mode);
        if (_settings.ShowOsdOnSwitch)
            _osd?.ShowMode(mode, _settings);
    }

    private void ShowMainWindow()
    {
        if (_isShuttingDown || _mainWindow is null)
            return;

        if (!_mainWindow.IsVisible)
            _mainWindow.Show();
        if (_mainWindow.WindowState == WindowState.Minimized)
            _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ToggleCharBar()
    {
        if (_isShuttingDown || _charBar is null)
            return;

        if (_charBar.IsVisible)
            _charBar.HideAnimated();
        else
            _charBar.ShowAnimated();
    }

    private const int QuickLookupClipboardNoChangeTimeoutMs = 220;
    private const int QuickLookupClipboardTimeoutMs = 700;
    private const int QuickLookupClipboardEmptyGraceMs = 60;
    private const int QuickLookupClipboardPollMs = 15;

    private enum ClipboardReadStatus
    {
        Locked,
        HasText,
        NoText
    }

    private async Task OpenQuickLookupAsync(bool captureSelection)
    {
        if (_isShuttingDown || _quickLookup is null)
            return;

        if (!captureSelection)
        {
            _quickLookup.OpenWithQuery(string.Empty);
            return;
        }

        if (_quickLookupCapturing)
            return;

        _quickLookupCapturing = true;
        string? captured = null;
        DataObject? clipboardBackup = null;
        uint sentinelSeq = 0;
        uint? capturedSeq = null;
        bool sentinelWritten = false;

        try
        {
            try
            {
                // Back up common clipboard formats (text, rich text, HTML, images, files) so the
                // temporary sentinel + Ctrl+C never destroys what the user already had.
                if (!TryCaptureClipboardBackup(out clipboardBackup, out bool skipCapture) || skipCapture)
                {
                    // Clipboard locked or holds only unsupported custom formats — leave it untouched.
                    if (!_isShuttingDown)
                        _quickLookup.OpenWithQuery(string.Empty);
                    return;
                }

                string sentinel = $"__GVAKEY_SENTINEL_{Guid.NewGuid():N}__";
                SetClipboardTextNoHistory(sentinel);
                sentinelSeq = NativeMethods.GetClipboardSequenceNumber();
                sentinelWritten = true;

                NativeMethods.SendCtrlC();
                (captured, capturedSeq) = await WaitForClipboardChangeAsync(sentinel, sentinelSeq);
            }
            catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException)
            {
                // Clipboard temporarily locked by another process — open empty popup safely.
                captured = null;
            }
            finally
            {
                if (sentinelWritten)
                    await RestoreClipboardIfUnchangedAsync(clipboardBackup, sentinelSeq, capturedSeq);
            }

            if (!_isShuttingDown)
                _quickLookup.OpenWithQuery(captured ?? string.Empty);
        }
        finally
        {
            _quickLookupCapturing = false;
        }
    }

    private static ClipboardReadStatus TryReadClipboardState(out string text, out bool hasAnyFormat)
    {
        text = string.Empty;
        hasAnyFormat = false;
        try
        {
            if (Clipboard.ContainsText())
            {
                text = Clipboard.GetText() ?? string.Empty;
                hasAnyFormat = true;
                return ClipboardReadStatus.HasText;
            }

            var data = Clipboard.GetDataObject();
            hasAnyFormat = data is not null && data.GetFormats(autoConvert: false).Length > 0;
            return ClipboardReadStatus.NoText;
        }
        catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException)
        {
            return ClipboardReadStatus.Locked;
        }
    }

    /// <summary>
    /// Polls Win32 clipboard sequence number after SendCtrlC. Exits early when non-text data
    /// (e.g. Explorer files or images) is copied, or once the no-change window expires.
    /// </summary>
    private async Task<(string? Text, uint? ObservedSeq)> WaitForClipboardChangeAsync(string sentinel, uint sentinelSeq)
    {
        long now = Environment.TickCount64;
        long noChangeDeadline = now + QuickLookupClipboardNoChangeTimeoutMs;
        long lockedDeadline = now + QuickLookupClipboardTimeoutMs;
        long emptySeenAt = 0;

        while (!_isShuttingDown)
        {
            uint currentSeq = NativeMethods.GetClipboardSequenceNumber();
            now = Environment.TickCount64;

            if (currentSeq != sentinelSeq)
            {
                var status = TryReadClipboardState(out string text, out bool hasAnyFormat);
                if (status == ClipboardReadStatus.HasText)
                {
                    if (!string.Equals(text, sentinel, StringComparison.Ordinal))
                        return (text, currentSeq);
                    if (now >= noChangeDeadline)
                        return (null, currentSeq);
                }
                else if (status == ClipboardReadStatus.NoText)
                {
                    if (hasAnyFormat)
                        return (null, currentSeq);

                    if (emptySeenAt == 0)
                        emptySeenAt = now;
                    else if (now - emptySeenAt >= QuickLookupClipboardEmptyGraceMs)
                        return (null, currentSeq);
                }
                else if (now >= lockedDeadline)
                {
                    return (null, currentSeq);
                }
            }
            else if (now >= noChangeDeadline)
            {
                return (null, sentinelSeq);
            }

            await Task.Delay(QuickLookupClipboardPollMs);
        }

        uint finalSeq = NativeMethods.GetClipboardSequenceNumber();
        return (null, finalSeq == sentinelSeq ? sentinelSeq : null);
    }

    /// <summary>
    /// Restores the backup while the clipboard sequence still matches our sentinel or the
    /// SendCtrlC copy (including non-text copies). Leaves newer third-party copies untouched.
    /// </summary>
    private static async Task RestoreClipboardIfUnchangedAsync(DataObject? backup, uint sentinelSeq, uint? capturedSeq)
    {
        bool IsUnchanged()
        {
            uint seq = NativeMethods.GetClipboardSequenceNumber();
            return seq == sentinelSeq || (capturedSeq.HasValue && seq == capturedSeq.Value);
        }

        if (!IsUnchanged())
            return;

        await RestoreClipboardAsync(backup, IsUnchanged);
    }

    private static readonly string[] ClipboardBackupFormats =
    [
        DataFormats.UnicodeText,
        DataFormats.Text,
        DataFormats.Rtf,
        DataFormats.Html,
        DataFormats.FileDrop,
        DataFormats.Bitmap,
        DataFormats.Dib,
        "PNG"
    ];

    /// <summary>
    /// Copies clipboard data into an in-memory DataObject. Returns false when the clipboard cannot
    /// be read (so the caller leaves it untouched). Sets <paramref name="skipCapture"/> when the
    /// clipboard only holds formats outside the supported backup set, so they are not wiped.
    /// </summary>
    private static bool TryCaptureClipboardBackup(out DataObject? backup, out bool skipCapture)
    {
        backup = null;
        skipCapture = false;
        try
        {
            var current = Clipboard.GetDataObject();
            if (current is null || current.GetFormats(autoConvert: false).Length == 0)
                return true; // Empty clipboard: safe to restore by clearing.

            var captured = new DataObject();
            foreach (string format in ClipboardBackupFormats)
            {
                try
                {
                    if (!current.GetDataPresent(format, autoConvert: false))
                        continue;

                    object? data = current.GetData(format, autoConvert: false);
                    if (data is not null)
                        captured.SetData(format, data, autoConvert: false);
                }
                catch (Exception ex) when (ex is ExternalException or NotSupportedException or InvalidOperationException or ArgumentException or COMException)
                {
                    // One format could not be cloned — keep the other formats.
                }
            }

            if (captured.GetFormats(autoConvert: false).Length == 0)
            {
                skipCapture = true;
                return true;
            }

            backup = captured;
            return true;
        }
        catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException)
        {
            return false;
        }
    }

    private static async Task RestoreClipboardAsync(DataObject? backup, Func<bool> canStillRestore)
    {
        if (backup is null)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (!canStillRestore())
                    return;
                try
                {
                    Clipboard.Clear();
                    return;
                }
                catch (Exception ex) when (ex is ExternalException or COMException)
                {
                    if (attempt == 3)
                        return;
                    await Task.Delay(25);
                }
            }
            return;
        }

        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (!canStillRestore())
                return;
            try
            {
                Clipboard.SetDataObject(backup, copy: true);
                return;
            }
            catch (Exception ex) when (ex is ExternalException or COMException)
            {
                if (attempt == 3)
                    break;
                await Task.Delay(25);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException)
            {
                break;
            }
        }

        // Full restore failed — at least put the plain text back if clipboard is still ours.
        if (!canStillRestore())
            return;
        try
        {
            if (backup.GetDataPresent(DataFormats.UnicodeText, autoConvert: false) &&
                backup.GetData(DataFormats.UnicodeText, autoConvert: false) is string text)
            {
                SetClipboardTextNoHistory(text);
            }
        }
        catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException or NotSupportedException)
        {
        }
    }

    private static void SetClipboardTextNoHistory(string text)
    {
        using var noHistory = new MemoryStream(BitConverter.GetBytes(0));
        using var noCloud = new MemoryStream(BitConverter.GetBytes(0));
        var data = new DataObject();
        data.SetText(text);
        data.SetData("CanIncludeInClipboardHistory", noHistory);
        data.SetData("CanUploadToCloudClipboard", noCloud);
        Clipboard.SetDataObject(data, copy: true);
    }

    private void RegisterCrashHandlers()
    {
        string version = UpdateVersion.Format(UpdateVersion.Normalize(typeof(App).Assembly.GetName().Version ?? new Version(1, 0, 0)));

        DispatcherUnhandledException += (_, args) =>
        {
            CrashLogService.TryLogException("DispatcherUnhandledException", args.Exception, version);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            CrashLogService.TryLogException("AppDomain.UnhandledException", args.ExceptionObject as Exception, version);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLogService.TryLogException("TaskScheduler.UnobservedTaskException", args.Exception, version);
        };
    }

    private void ExitApplication()
    {
        CleanupResources();
        Shutdown(0);
    }

    private void CleanupResources()
    {
        if (_cleanupDone)
            return;
        _cleanupDone = true;
        _isShuttingDown = true;

        if (!_isQaMode)
        {
            _mainWindow?.FlushPendingSaves();
            SettingsStore.Save(_settings);
        }

        if (_showWaitHandle is not null)
        {
            using var unregistered = new ManualResetEvent(false);
            if (_showWaitHandle.Unregister(unregistered))
                unregistered.WaitOne(500);
            _showWaitHandle = null;
        }

        _showEvent?.Dispose();
        _showEvent = null;

        _hook?.Dispose();
        _hook = null;

        _tray?.Dispose();
        _tray = null;

        _tts?.Dispose();
        _tts = null;

        _osd?.Close();
        _osd = null;

        _charBar?.Close();
        _charBar = null;

        _quickLookup?.Close();
        _quickLookup = null;

        _mainWindow?.ForceClose();
        _mainWindow = null;

        if (_instanceMutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                }
                _ownsMutex = false;
            }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
    }

    private void RunScreenshotQa(string outputDir, UiLanguageMode qaLanguage = UiLanguageMode.Auto)
    {
        try
        {
            MotionHelper.DisableForScreenshotQa = true;
            Directory.CreateDirectory(outputDir);
            _settings = new GvaSettings
            {
                ActiveMode = InputMode.German,
                GermanLayout = GermanLayoutMode.SmartTelex,
                UiLanguage = qaLanguage,
                SelectedWallpaper = "01-braun-studio",
                WallpaperScrimOpacity = 0.72,
                WallpaperBlurRadius = 2.0
            };
            LocalizationService.Apply(_settings.UiLanguage);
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

            _mainWindow.SwitchSection("settings");
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "settings.png"));
            _mainWindow.ScrollSectionToEnd();
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "settings-diagnostics.png"));

            _quickLookup.Left = -2000;
            _quickLookup.Top = -2000;
            _quickLookup.ShowInTaskbar = false;
            _quickLookup.Show();
            _quickLookup.OpenWithQuery("Straße", qaMode: true);
            FlushDispatcher();
            RenderElementToPng(_quickLookup, Path.Combine(outputDir, "popup-lookup.png"));

            CleanupResources();
            Shutdown(0);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            CleanupResources();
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
