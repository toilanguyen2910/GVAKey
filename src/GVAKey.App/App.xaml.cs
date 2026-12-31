using System.Buffers.Binary;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GVAKey.App.Interop;
using GVAKey.App.Services;
using GVAKey.App.Views;
using GVAKey.Core.Models;
using GVAKey.Core.Services;
using Microsoft.Win32.SafeHandles;
using Application = System.Windows.Application;
using Clipboard = System.Windows.Clipboard;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using MessageBox = System.Windows.MessageBox;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBoxImage = System.Windows.MessageBoxImage;

namespace GVAKey.App;

internal enum ClipboardReadStatus
{
    Locked,
    HasText,
    NoText
}

internal readonly record struct ClipboardCaptureOutcome(
    string? Text,
    uint? SentinelSeq,
    uint? ObservedSeq,
    bool ShouldRestore);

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
            TrySignalExistingInstance(ShowEventName);
            Shutdown(0);
            return;
        }

        _showEvent = CreateShowWindowEvent(ShowEventName);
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

    internal static string BuildSharedUserMediumIlSddl()
    {
        string userSid = WindowsIdentity.GetCurrent().User?.Value ?? "AU";
        return $"D:(A;;GA;;;{userSid})S:(ML;;NW;;;ME)";
    }

    internal static Mutex? CreateSharedSingleInstanceMutex(string mutexName, out bool accessDenied)
    {
        accessDenied = false;
        string sddl = BuildSharedUserMediumIlSddl();
        if (!NativeMethods.ConvertStringSecurityDescriptorToSecurityDescriptorW(
                sddl,
                NativeMethods.SDDL_REVISION_1,
                out nint pSd,
                out _))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        try
        {
            var sa = new NativeMethods.SECURITY_ATTRIBUTES
            {
                nLength = Marshal.SizeOf<NativeMethods.SECURITY_ATTRIBUTES>(),
                lpSecurityDescriptor = pSd,
                bInheritHandle = false
            };

            nint handle = NativeMethods.CreateMutexW(ref sa, bInitialOwner: false, mutexName);
            if (handle == nint.Zero || handle == new nint(-1))
            {
                int err = Marshal.GetLastWin32Error();
                if (err == NativeMethods.ERROR_ACCESS_DENIED)
                {
                    accessDenied = true;
                    return null;
                }
                throw new Win32Exception(err);
            }

            var safeHandle = new SafeWaitHandle(handle, ownsHandle: true);
            try
            {
                var mutex = new Mutex(initiallyOwned: false);
                mutex.SafeWaitHandle.Dispose();
                mutex.SafeWaitHandle = safeHandle;
                return mutex;
            }
            catch
            {
                safeHandle.Dispose();
                throw;
            }
        }
        finally
        {
            if (pSd != nint.Zero)
                NativeMethods.LocalFree(pSd);
        }
    }

    internal static EventWaitHandle CreateShowWindowEvent(string eventName)
    {
        string sddl = BuildSharedUserMediumIlSddl();
        if (!NativeMethods.ConvertStringSecurityDescriptorToSecurityDescriptorW(
                sddl,
                NativeMethods.SDDL_REVISION_1,
                out nint pSd,
                out _))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        try
        {
            var sa = new NativeMethods.SECURITY_ATTRIBUTES
            {
                nLength = Marshal.SizeOf<NativeMethods.SECURITY_ATTRIBUTES>(),
                lpSecurityDescriptor = pSd,
                bInheritHandle = false
            };

            nint handle = NativeMethods.CreateEventW(ref sa, bManualReset: false, bInitialState: false, eventName);
            if (handle == nint.Zero || handle == new nint(-1))
                throw new Win32Exception(Marshal.GetLastWin32Error());

            var safeHandle = new SafeWaitHandle(handle, ownsHandle: true);
            try
            {
                var ev = new EventWaitHandle(initialState: false, EventResetMode.AutoReset);
                ev.SafeWaitHandle.Dispose();
                ev.SafeWaitHandle = safeHandle;
                return ev;
            }
            catch
            {
                safeHandle.Dispose();
                throw;
            }
        }
        finally
        {
            if (pSd != nint.Zero)
                NativeMethods.LocalFree(pSd);
        }
    }

    internal static bool TryAcquireSingleInstanceMutex(
        string mutexName,
        bool isElevatedRelaunch,
        Func<Mutex?>? createMutex,
        out Mutex? acquiredMutex,
        out bool ownsMutex)
    {
        acquiredMutex = null;
        ownsMutex = false;

        Mutex? mutex;
        try
        {
            mutex = createMutex is not null
                ? createMutex()
                : CreateSharedSingleInstanceMutex(mutexName, out _);
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }

        if (mutex is null)
            return false;

        int maxAttempts = isElevatedRelaunch ? 25 : 2;
        int waitMs = isElevatedRelaunch ? 100 : 50;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            try
            {
                if (mutex.WaitOne(attempt == 0 && !isElevatedRelaunch ? 0 : waitMs, exitContext: false))
                {
                    acquiredMutex = mutex;
                    ownsMutex = true;
                    return true;
                }
            }
            catch (AbandonedMutexException)
            {
                acquiredMutex = mutex;
                ownsMutex = true;
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                mutex.Dispose();
                return false;
            }
        }

        mutex.Dispose();
        return false;
    }

    internal static bool TrySignalExistingInstance(string eventName, Func<EventWaitHandle>? openExisting = null)
    {
        try
        {
            using var existing = openExisting is not null
                ? openExisting()
                : EventWaitHandle.OpenExisting(eventName);
            existing.Set();
            return true;
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool TryAcquireSingleInstanceMutex(bool isElevatedRelaunch)
    {
        if (TryAcquireSingleInstanceMutex(
                MutexName,
                isElevatedRelaunch,
                createMutex: null,
                out Mutex? acquired,
                out bool owns))
        {
            _instanceMutex = acquired;
            _ownsMutex = owns;
            return true;
        }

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

    internal const int QuickLookupClipboardNoChangeTimeoutMs = 450;
    internal const int QuickLookupClipboardTimeoutMs = 1000;
    internal const int QuickLookupClipboardEmptyGraceMs = 180;
    internal const int QuickLookupClipboardPollMs = 15;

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
        ClipboardCaptureOutcome outcome = default;

        try
        {
            try
            {
                // Back up all cloneable clipboard formats so the temporary sentinel + Ctrl+C
                // never destroys what the user already had (and leaves privacy/OLE clipboards untouched).
                if (!TryCaptureClipboardBackup(out clipboardBackup, out bool skipCapture) || skipCapture)
                {
                    if (!_isShuttingDown)
                        _quickLookup.OpenWithQuery(string.Empty);
                    return;
                }

                string sentinel = $"__GVAKEY_SENTINEL_{Guid.NewGuid():N}__";
                outcome = await CaptureSelectionViaClipboardAsync(
                    sentinel,
                    NativeMethods.GetClipboardSequenceNumber,
                    SetClipboardTextNoHistory,
                    static () =>
                    {
                        var status = TryReadClipboardState(out string text, out bool hasAnyFormat);
                        return (status, text, hasAnyFormat);
                    },
                    NativeMethods.SendCtrlC,
                    static () => Environment.TickCount64,
                    static ms => Task.Delay(ms),
                    () => _isShuttingDown);
                captured = outcome.Text;
            }
            catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException)
            {
                // Clipboard temporarily locked by another process — open empty popup safely.
                captured = null;
            }
            finally
            {
                if (outcome.ShouldRestore)
                    await RestoreClipboardIfUnchangedAsync(clipboardBackup, outcome.SentinelSeq, outcome.ObservedSeq);
            }

            if (!_isShuttingDown)
                _quickLookup.OpenWithQuery(captured ?? string.Empty);
        }
        finally
        {
            _quickLookupCapturing = false;
        }
    }

    internal static async Task<ClipboardCaptureOutcome> CaptureSelectionViaClipboardAsync(
        string sentinel,
        Func<uint> getSequenceNumber,
        Action<string> writeSentinel,
        Func<(ClipboardReadStatus Status, string Text, bool HasAnyFormat)> readClipboardState,
        Func<bool> sendCtrlC,
        Func<long> getTickCount64,
        Func<int, Task> delayAsync,
        Func<bool> isShuttingDown)
    {
        // Step 1: Verified sentinel write with transient-lock retry.
        uint seqBefore = getSequenceNumber();
        writeSentinel(sentinel);
        uint sentinelSeq = getSequenceNumber();
        if (sentinelSeq == seqBefore)
            return new ClipboardCaptureOutcome(null, null, null, ShouldRestore: false);

        var (verifyStatus, verifyText, _) = readClipboardState();
        uint seqAfterVerify = getSequenceNumber();

        for (int retry = 0; retry < 3 && seqAfterVerify == sentinelSeq && verifyStatus == ClipboardReadStatus.Locked; retry++)
        {
            await delayAsync(QuickLookupClipboardPollMs);
            (verifyStatus, verifyText, _) = readClipboardState();
            seqAfterVerify = getSequenceNumber();
        }

        if (seqAfterVerify != sentinelSeq)
            return new ClipboardCaptureOutcome(null, null, null, ShouldRestore: false);

        if (verifyStatus == ClipboardReadStatus.Locked)
            return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: true);

        if (verifyStatus != ClipboardReadStatus.HasText || !string.Equals(verifyText, sentinel, StringComparison.Ordinal))
            return new ClipboardCaptureOutcome(null, null, null, ShouldRestore: false);

        // Step 2: Pre-SendCtrlC race check & UIPI fast-fail.
        if (getSequenceNumber() != sentinelSeq)
            return new ClipboardCaptureOutcome(null, null, null, ShouldRestore: false);

        if (!sendCtrlC())
            return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);

        // Step 3: Poll Win32 clipboard sequence number after SendCtrlC.
        long start = getTickCount64();
        long noChangeDeadline = start + QuickLookupClipboardNoChangeTimeoutMs;
        long lockedDeadline = start + QuickLookupClipboardTimeoutMs;
        long emptySeenAt = 0;

        while (!isShuttingDown())
        {
            uint currentSeq = getSequenceNumber();
            long now = getTickCount64();

            if (currentSeq != sentinelSeq)
            {
                var (status, text, hasAnyFormat) = readClipboardState();
                if (status == ClipboardReadStatus.HasText)
                {
                    emptySeenAt = 0;
                    if (!string.Equals(text, sentinel, StringComparison.Ordinal))
                        return new ClipboardCaptureOutcome(text, sentinelSeq, currentSeq, ShouldRestore: true);
                    if (now >= noChangeDeadline)
                        return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);
                }
                else if (status == ClipboardReadStatus.NoText)
                {
                    if (hasAnyFormat)
                        return new ClipboardCaptureOutcome(null, sentinelSeq, currentSeq, ShouldRestore: true);

                    if (emptySeenAt == 0)
                        emptySeenAt = now;
                    else if (now - emptySeenAt >= QuickLookupClipboardEmptyGraceMs)
                        return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);
                }
                else
                {
                    emptySeenAt = 0;
                    if (now >= lockedDeadline)
                        return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);
                }
            }
            else
            {
                emptySeenAt = 0;
                if (now >= noChangeDeadline)
                    return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);
            }

            await delayAsync(QuickLookupClipboardPollMs);
        }

        return new ClipboardCaptureOutcome(null, sentinelSeq, null, ShouldRestore: getSequenceNumber() == sentinelSeq);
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
    /// Restores the backup while the clipboard sequence still matches our sentinel or the
    /// SendCtrlC copy (including non-text copies). Leaves newer third-party copies untouched.
    /// </summary>
    private static Task RestoreClipboardIfUnchangedAsync(DataObject? backup, uint? sentinelSeq, uint? observedSeq) =>
        RestoreClipboardIfUnchangedAsync(
            backup,
            sentinelSeq,
            observedSeq,
            NativeMethods.GetClipboardSequenceNumber,
            RestoreClipboardAsync);

    internal static async Task RestoreClipboardIfUnchangedAsync(
        DataObject? backup,
        uint? sentinelSeq,
        uint? observedSeq,
        Func<uint> getSequenceNumber,
        Func<DataObject?, Func<bool>, Task> restoreAction)
    {
        bool IsUnchanged()
        {
            uint seq = getSequenceNumber();
            return (sentinelSeq.HasValue && seq == sentinelSeq.Value) ||
                   (observedSeq.HasValue && seq == observedSeq.Value);
        }

        if (!IsUnchanged())
            return;

        await restoreAction(backup, IsUnchanged);
    }

    private static bool TryParseClipboardDword(object? data, out uint value)
    {
        switch (data)
        {
            case int i:
                value = unchecked((uint)i);
                return true;
            case uint u:
                value = u;
                return true;
            case byte[] bytes:
                if (bytes.Length >= 4)
                {
                    value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
                    return true;
                }
                value = 0;
                return false;
            case Stream s:
            {
                long? savedPos = s.CanSeek ? s.Position : null;
                try
                {
                    if (s.CanSeek)
                        s.Position = 0;

                    Span<byte> buf = stackalloc byte[4];
                    int totalRead = 0;
                    while (totalRead < 4)
                    {
                        int read = s.Read(buf[totalRead..]);
                        if (read == 0)
                            break;
                        totalRead += read;
                    }

                    if (totalRead < 4)
                    {
                        value = 0;
                        return false;
                    }

                    value = BinaryPrimitives.ReadUInt32LittleEndian(buf);
                    return true;
                }
                finally
                {
                    if (savedPos.HasValue)
                        s.Position = savedPos.Value;
                }
            }
            default:
                value = 0;
                return false;
        }
    }

    private static bool TryCaptureClipboardBackup(out DataObject? backup, out bool skipCapture) =>
        TryCaptureClipboardBackup(Clipboard.GetDataObject(), out backup, out skipCapture);

    /// <summary>
    /// Copies clipboard data into an in-memory DataObject. Returns false when the clipboard cannot
    /// be read (so the caller leaves it untouched). Sets <paramref name="skipCapture"/> when the
    /// clipboard holds privacy flags or uncloneable/COM formats so it is left untouched.
    /// </summary>
    internal static bool TryCaptureClipboardBackup(
        System.Windows.IDataObject? current,
        out DataObject? backup,
        out bool skipCapture)
    {
        backup = null;
        skipCapture = false;
        try
        {
            if (current is null)
                return true; // Empty clipboard: safe to restore by clearing.

            string[] formats = current.GetFormats(autoConvert: false);
            if (formats.Length == 0)
                return true; // Empty clipboard: safe to restore by clearing.

            foreach (string format in formats)
            {
                if (string.Equals(format, "ExcludeClipboardContentFromMonitorProcessing", StringComparison.OrdinalIgnoreCase))
                {
                    skipCapture = true;
                    return true;
                }
            }

            var captured = new DataObject();
            foreach (string format in formats)
            {
                object? data;
                try
                {
                    data = current.GetData(format, autoConvert: false);
                }
                catch (Exception ex) when (ex is ExternalException or NotSupportedException or InvalidOperationException or ArgumentException or COMException)
                {
                    skipCapture = true;
                    return true;
                }

                if (data is null || Marshal.IsComObject(data))
                {
                    skipCapture = true;
                    return true;
                }

                object clonedData;
                try
                {
                    clonedData = data switch
                    {
                        Stream s => CloneStream(s),
                        byte[] bytes => (byte[])bytes.Clone(),
                        string[] arr => (string[])arr.Clone(),
                        _ => data
                    };

                    if (string.Equals(format, "CanIncludeInClipboardHistory", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(format, "CanUploadToCloudClipboard", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryParseClipboardDword(clonedData, out uint dwordValue) || dwordValue == 0)
                        {
                            skipCapture = true;
                            return true;
                        }
                    }

                    captured.SetData(format, clonedData, autoConvert: false);
                }
                catch (Exception ex) when (ex is ExternalException or NotSupportedException or InvalidOperationException or ArgumentException or COMException)
                {
                    skipCapture = true;
                    return true;
                }
            }

            backup = captured;
            return true;
        }
        catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException)
        {
            return false;
        }
    }

    private static MemoryStream CloneStream(Stream source)
    {
        long? savedPos = source.CanSeek ? source.Position : null;
        try
        {
            if (source.CanSeek)
                source.Position = 0;

            var clone = new MemoryStream();
            source.CopyTo(clone);
            clone.Position = 0;
            return clone;
        }
        finally
        {
            if (savedPos.HasValue)
                source.Position = savedPos.Value;
        }
    }

    private static void RewindBackupStreams(DataObject backup)
    {
        foreach (string format in backup.GetFormats(autoConvert: false))
        {
            try
            {
                if (backup.GetData(format, autoConvert: false) is MemoryStream stream && stream.CanSeek)
                    stream.Position = 0;
            }
            catch (Exception ex) when (ex is ExternalException or COMException or InvalidOperationException or NotSupportedException or ArgumentException)
            {
            }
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
                RewindBackupStreams(backup);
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

            _mainWindow.SelectWallpaper("04-newyear-2027", save: false);
            _mainWindow.SwitchSection("appearance");
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "appearance-wallpaper.png"));

            _mainWindow.SwitchSection("typing");
            _mainWindow.ShowNewYear2027PreviewForQa(true);
            FlushDispatcher();
            RenderElementToPng(_mainWindow, Path.Combine(outputDir, "newyear-2027-intro.png"));
            _mainWindow.ShowNewYear2027PreviewForQa(false);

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
