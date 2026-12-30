using System.Buffers.Binary;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Principal;
using GVAKey.App.Interop;
using Microsoft.Win32.SafeHandles;
using DataFormats = System.Windows.DataFormats;
using DataObject = System.Windows.DataObject;
using IDataObject = System.Windows.IDataObject;

namespace GVAKey.App.Tests;

public sealed class ClipboardAndStartupWave1Tests
{
    private static void RunOnSta(Action action)
    {
        ExceptionDispatchInfo? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ExceptionDispatchInfo.Capture(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        captured?.Throw();
    }

    private static MemoryStream MakeDwordStream(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return new MemoryStream(bytes);
    }

    [DllImport("advapi32.dll", EntryPoint = "GetSecurityInfo", SetLastError = true)]
    private static extern uint NativeGetSecurityInfo(
        nint handle,
        uint objectType,
        uint securityInfo,
        out nint ppsidOwner,
        out nint ppsidGroup,
        out nint ppDacl,
        out nint ppSacl,
        out nint ppSecurityDescriptor);

    [DllImport("advapi32.dll", EntryPoint = "ConvertSecurityDescriptorToStringSecurityDescriptorW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool NativeConvertSecurityDescriptorToStringSecurityDescriptorW(
        nint securityDescriptor,
        uint requestedStringSDRevision,
        uint securityInformation,
        out nint stringSecurityDescriptor,
        out uint stringSecurityDescriptorLen);

    [DllImport("kernel32.dll", EntryPoint = "LocalFree", SetLastError = true)]
    private static extern nint NativeLocalFree(nint hMem);

    // -------------------------------------------------------------------------
    // H-01: Clipboard backup privacy flags, DropEffect, and full-format cloning
    // -------------------------------------------------------------------------

    [Fact]
    public void H01_TryCaptureClipboardBackup_SkipsPrivacyProtectedSecretFormats()
    {
        RunOnSta(() =>
        {
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, "super-secret-password", autoConvert: false);
            data.SetData("CanIncludeInClipboardHistory", MakeDwordStream(0), autoConvert: false);
            data.SetData("CanUploadToCloudClipboard", MakeDwordStream(0), autoConvert: false);

            bool ok = App.TryCaptureClipboardBackup(data, out DataObject? backup, out bool skipCapture);
            Assert.True(ok);
            Assert.True(skipCapture);
            Assert.Null(backup);
        });
    }

    [Fact]
    public void H01_TryCaptureClipboardBackup_SkipsExcludeMonitorProcessingOrMalformedPrivacyFlag()
    {
        RunOnSta(() =>
        {
            var monitorExcluded = new DataObject();
            monitorExcluded.SetData(DataFormats.UnicodeText, "secret", autoConvert: false);
            monitorExcluded.SetData("ExcludeClipboardContentFromMonitorProcessing", new byte[] { 1 }, autoConvert: false);

            Assert.True(App.TryCaptureClipboardBackup(monitorExcluded, out DataObject? backup1, out bool skip1));
            Assert.True(skip1);
            Assert.Null(backup1);

            var shortFlag = new DataObject();
            shortFlag.SetData(DataFormats.UnicodeText, "secret", autoConvert: false);
            shortFlag.SetData("CanIncludeInClipboardHistory", new byte[] { 1, 0 }, autoConvert: false);

            Assert.True(App.TryCaptureClipboardBackup(shortFlag, out DataObject? backup2, out bool skip2));
            Assert.True(skip2);
            Assert.Null(backup2);
        });
    }

    [Fact]
    public void H01_TryCaptureClipboardBackup_PreservesCutDropEffectAndAllCustomFormats()
    {
        RunOnSta(() =>
        {
            var source = new DataObject();
            source.SetData(DataFormats.FileDrop, new[] { @"C:\Temp\sample.txt" }, autoConvert: false);
            source.SetData("Preferred DropEffect", MakeDwordStream(2), autoConvert: false);
            source.SetData("Shell IDList Array", new byte[] { 1, 2, 3, 4, 5 }, autoConvert: false);

            bool ok = App.TryCaptureClipboardBackup(source, out DataObject? backup, out bool skipCapture);
            Assert.True(ok);
            Assert.False(skipCapture);
            Assert.NotNull(backup);

            string[] formats = backup!.GetFormats(autoConvert: false);
            Assert.Contains(DataFormats.FileDrop, formats);
            Assert.Contains("Preferred DropEffect", formats);
            Assert.Contains("Shell IDList Array", formats);

            var dropStream = Assert.IsType<MemoryStream>(backup.GetData("Preferred DropEffect", autoConvert: false));
            Assert.Equal(0, dropStream.Position);
            Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(dropStream.ToArray()));

            var shellBytes = Assert.IsType<byte[]>(backup.GetData("Shell IDList Array", autoConvert: false));
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, shellBytes);
        });
    }

    [Fact]
    public void H01_TryCaptureClipboardBackup_PreservesAppMetadataAndSkipsWhenFormatThrows()
    {
        RunOnSta(() =>
        {
            var appData = new DataObject();
            appData.SetData(DataFormats.UnicodeText, "const x = 1;", autoConvert: false);
            var vsCodeMeta = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"mode\":\"csharp\"}"));
            appData.SetData("vscode-editor-data", vsCodeMeta, autoConvert: false);
            appData.SetData("Biff12", new byte[] { 0xAA, 0xBB }, autoConvert: false);

            Assert.True(App.TryCaptureClipboardBackup(appData, out DataObject? backup, out bool skipCapture));
            Assert.False(skipCapture);
            Assert.NotNull(backup);
            Assert.Contains("vscode-editor-data", backup!.GetFormats(autoConvert: false));
            Assert.Contains("Biff12", backup.GetFormats(autoConvert: false));

            var clonedStream = Assert.IsType<MemoryStream>(backup.GetData("vscode-editor-data", autoConvert: false));
            Assert.Equal(0, clonedStream.Position);
            Assert.Equal("{\"mode\":\"csharp\"}", System.Text.Encoding.UTF8.GetString(clonedStream.ToArray()));

            var failing = new ThrowingFormatDataObject();
            Assert.True(App.TryCaptureClipboardBackup(failing, out DataObject? failBackup, out bool failSkip));
            Assert.True(failSkip);
            Assert.Null(failBackup);
        });
    }

    [Fact]
    public void H01_TryCaptureClipboardBackup_NonSeekableAllowedPrivacyStream_PreservesStreamBytes()
    {
        RunOnSta(() =>
        {
            var nonSeekAllowed = new NonSeekableReadOnceStream(BitConverter.GetBytes(1u));
            var source = new CustomFormatDataObject(
                (DataFormats.UnicodeText, "normal clipboard"),
                ("CanIncludeInClipboardHistory", nonSeekAllowed));

            Assert.True(App.TryCaptureClipboardBackup(source, out DataObject? backup, out bool skipCapture));
            Assert.False(skipCapture);
            Assert.NotNull(backup);

            var cloned = Assert.IsType<MemoryStream>(backup!.GetData("CanIncludeInClipboardHistory", autoConvert: false));
            Assert.Equal(4, cloned.Length);
            Assert.Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(cloned.ToArray()));
        });
    }

    private sealed class NonSeekableReadOnceStream : Stream
    {
        private readonly MemoryStream _inner;
        public NonSeekableReadOnceStream(byte[] data) => _inner = new MemoryStream(data);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class CustomFormatDataObject : IDataObject
    {
        private readonly (string Format, object Data)[] _entries;
        public CustomFormatDataObject(params (string Format, object Data)[] entries) => _entries = entries;
        public object? GetData(string format) => GetData(format, true);
        public object? GetData(Type format) => null;
        public object? GetData(string format, bool autoConvert)
        {
            foreach (var (f, d) in _entries)
                if (string.Equals(f, format, StringComparison.OrdinalIgnoreCase))
                    return d;
            return null;
        }
        public bool GetDataPresent(string format) => GetData(format, false) is not null;
        public bool GetDataPresent(Type format) => false;
        public bool GetDataPresent(string format, bool autoConvert) => GetDataPresent(format);
        public string[] GetFormats() => GetFormats(true);
        public string[] GetFormats(bool autoConvert) => _entries.Select(e => e.Format).ToArray();
        public void SetData(object data) { }
        public void SetData(string format, object data) { }
        public void SetData(Type format, object data) { }
        public void SetData(string format, object data, bool autoConvert) { }
    }

    private sealed class ThrowingFormatDataObject : IDataObject
    {
        public object? GetData(string format) => GetData(format, true);
        public object? GetData(Type format) => null;
        public object? GetData(string format, bool autoConvert) =>
            format == DataFormats.UnicodeText
                ? "hello"
                : throw new ExternalException("OLE object cannot be read");
        public bool GetDataPresent(string format) => true;
        public bool GetDataPresent(Type format) => false;
        public bool GetDataPresent(string format, bool autoConvert) => true;
        public string[] GetFormats() => GetFormats(true);
        public string[] GetFormats(bool autoConvert) => [DataFormats.UnicodeText, "Embed Source"];
        public void SetData(object data) { }
        public void SetData(string format, object data) { }
        public void SetData(Type format, object data) { }
        public void SetData(string format, object data, bool autoConvert) { }
    }

    // -------------------------------------------------------------------------
    // H-02: Shared user + Medium-IL DACL/SACL on Mutex and EventWaitHandle
    // -------------------------------------------------------------------------

    [Fact]
    public void H02_CreateSharedHandles_HaveCurrentUserFullAccessAndMediumIntegrityLabel()
    {
        string userSid = WindowsIdentity.GetCurrent().User?.Value ?? "AU";
        string expectedSddl = $"D:(A;;GA;;;{userSid})S:(ML;;NW;;;ME)";
        Assert.Equal(expectedSddl, App.BuildSharedUserMediumIlSddl());

        string suffix = Guid.NewGuid().ToString("N");
        string mutexName = $@"Local\GVAKey_Test_Mutex_{suffix}";
        string eventName = $@"Local\GVAKey_Test_Event_{suffix}";

        using Mutex? mutex = App.CreateSharedSingleInstanceMutex(mutexName, out bool accessDenied);
        Assert.False(accessDenied);
        Assert.NotNull(mutex);

        using EventWaitHandle showEvent = App.CreateShowWindowEvent(eventName);

        string mutexSddl = ReadKernelSddl(mutex!.SafeWaitHandle);
        string eventSddl = ReadKernelSddl(showEvent.SafeWaitHandle);

        // Windows maps GENERIC_ALL (GA) to object-specific full access masks on creation
        // (MUTEX_ALL_ACCESS = 0x1f0001, EVENT_ALL_ACCESS = 0x1f0003) and canonicalizes
        // well-known SIDs (e.g. built-in Admin RID -500 -> "LA", LocalSystem -> "SY") in SDDL output.
        string[] acceptedTrustees = userSid.EndsWith("-500", StringComparison.Ordinal)
            ? [userSid, "LA"]
            : userSid == "S-1-5-18"
                ? [userSid, "SY"]
                : [userSid];

        Assert.True(
            acceptedTrustees.Any(t =>
                mutexSddl.Contains($"A;;0x1f0001;;;{t}", StringComparison.OrdinalIgnoreCase) ||
                mutexSddl.Contains($"A;;GA;;;{t}", StringComparison.Ordinal)),
            $"Unexpected mutex SDDL (userSid={userSid}): {mutexSddl}");
        Assert.Contains("(ML;;NW;;;ME)", mutexSddl, StringComparison.Ordinal);

        Assert.True(
            acceptedTrustees.Any(t =>
                eventSddl.Contains($"A;;0x1f0003;;;{t}", StringComparison.OrdinalIgnoreCase) ||
                eventSddl.Contains($"A;;GA;;;{t}", StringComparison.Ordinal)),
            $"Unexpected event SDDL (userSid={userSid}): {eventSddl}");
        Assert.Contains("(ML;;NW;;;ME)", eventSddl, StringComparison.Ordinal);
    }

    private static string ReadKernelSddl(SafeWaitHandle handle)
    {
        const uint seKernelObject = 6;
        const uint info = 0x4 | 0x10; // DACL_SECURITY_INFORMATION | LABEL_SECURITY_INFORMATION
        const uint sddlRevision1 = 1;

        nint pSd = nint.Zero;
        nint pStringSd = nint.Zero;
        bool addedRef = false;
        try
        {
            handle.DangerousAddRef(ref addedRef);
            uint err = NativeGetSecurityInfo(
                handle.DangerousGetHandle(),
                seKernelObject,
                info,
                out _,
                out _,
                out _,
                out _,
                out pSd);
            Assert.Equal(0u, err);
            Assert.NotEqual(nint.Zero, pSd);

            bool ok = NativeConvertSecurityDescriptorToStringSecurityDescriptorW(
                pSd,
                sddlRevision1,
                info,
                out pStringSd,
                out _);
            Assert.True(ok, $"ConvertSecurityDescriptorToStringSecurityDescriptorW failed: {Marshal.GetLastWin32Error()}");
            return Marshal.PtrToStringUni(pStringSd) ?? string.Empty;
        }
        finally
        {
            if (pStringSd != nint.Zero)
                NativeLocalFree(pStringSd);
            if (pSd != nint.Zero)
                NativeLocalFree(pSd);
            if (addedRef)
                handle.DangerousRelease();
        }
    }

    [Fact]
    public void H02_TryAcquireAndTrySignal_WorkLiveAndHandleUnauthorizedAccessCleanly()
    {
        string suffix = Guid.NewGuid().ToString("N");
        string mutexName = $@"Local\GVAKey_Test_Acquire_{suffix}";
        string eventName = $@"Local\GVAKey_Test_Signal_{suffix}";

        Mutex? acquired = null;
        try
        {
            bool ok = App.TryAcquireSingleInstanceMutex(
                mutexName,
                isElevatedRelaunch: false,
                createMutex: null,
                out acquired,
                out bool ownsMutex);
            Assert.True(ok);
            Assert.True(ownsMutex);
            Assert.NotNull(acquired);

            using EventWaitHandle showEvent = App.CreateShowWindowEvent(eventName);
            bool signaled = App.TrySignalExistingInstance(eventName);
            Assert.True(signaled);
            Assert.True(showEvent.WaitOne(TimeSpan.FromSeconds(1)));
        }
        finally
        {
            if (acquired is not null)
            {
                try { acquired.ReleaseMutex(); } catch (ApplicationException) { }
                acquired.Dispose();
            }
        }

        // UnauthorizedAccessException resilience (must return false cleanly, never crash)
        bool deniedResult = App.TryAcquireSingleInstanceMutex(
            mutexName,
            isElevatedRelaunch: false,
            createMutex: () => throw new UnauthorizedAccessException("Simulated High-IL mutex"),
            out Mutex? deniedMutex,
            out bool deniedOwns);
        Assert.False(deniedResult);
        Assert.Null(deniedMutex);
        Assert.False(deniedOwns);

        Assert.False(App.TrySignalExistingInstance(
            eventName,
            openExisting: () => throw new UnauthorizedAccessException("Simulated High-IL event")));
    }

    // -------------------------------------------------------------------------
    // H-05 (+ H-03 UIPI fast-fail): Sentinel race, seq ownership, and timeouts
    // -------------------------------------------------------------------------

    [Fact]
    public void H05_TimingConstantsCoverElectronDelayedCopyAndEmptyTransitions()
    {
        Assert.True(App.QuickLookupClipboardNoChangeTimeoutMs >= 450);
        Assert.True(App.QuickLookupClipboardTimeoutMs >= 1000);
        Assert.True(App.QuickLookupClipboardEmptyGraceMs >= 180);
    }

    [Fact]
    public async Task H05_ThirdPartyWriteDuringSentinelCapture_AbortsWithoutSendCtrlCOrRestore()
    {
        const string sentinel = "__GVAKEY_SENTINEL__";
        uint seq = 10;
        long tick = 1000;
        bool sendCtrlCCalled = false;
        bool restoreCalled = false;

        var outcome = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () => seq,
            writeSentinel: _ =>
            {
                seq = 11; // our sentinel write
                seq = 12; // third-party write immediately after sentinel write
            },
            readClipboardState: () => (ClipboardReadStatus.HasText, "third-party copy", true),
            sendCtrlC: () =>
            {
                sendCtrlCCalled = true;
                return true;
            },
            getTickCount64: () => tick,
            delayAsync: ms => { tick += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Null(outcome.Text);
        Assert.False(outcome.ShouldRestore);
        Assert.False(sendCtrlCCalled);

        await App.RestoreClipboardIfUnchangedAsync(
            backup: null,
            outcome.SentinelSeq,
            outcome.ObservedSeq,
            getSequenceNumber: () => seq,
            restoreAction: (_, _) =>
            {
                restoreCalled = true;
                return Task.CompletedTask;
            });
        Assert.False(restoreCalled);
    }

    [Fact]
    public async Task H05_TransientLockedDuringSentinelVerify_RecoversOrRestoresWithoutStrandingSentinel()
    {
        const string sentinel = "__GVAKEY_SENTINEL__";

        // Case A: brief lock (2 polls) then sentinel verified -> succeeds
        uint seqA = 20;
        long tickA = 0;
        int verifyCallsA = 0;
        bool sentA = false;
        var outcomeA = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () => seqA,
            writeSentinel: _ => seqA = 21,
            readClipboardState: () =>
            {
                verifyCallsA++;
                if (verifyCallsA <= 2)
                    return (ClipboardReadStatus.Locked, string.Empty, false);
                if (!sentA)
                    return (ClipboardReadStatus.HasText, sentinel, true);
                return (ClipboardReadStatus.HasText, "hello", true);
            },
            sendCtrlC: () =>
            {
                sentA = true;
                seqA = 22;
                return true;
            },
            getTickCount64: () => tickA,
            delayAsync: ms => { tickA += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Equal("hello", outcomeA.Text);
        Assert.True(outcomeA.ShouldRestore);

        // Case B: still locked at sentinelSeq -> ShouldRestore == true so sentinel is never stranded
        uint seqB = 30;
        long tickB = 0;
        var outcomeB = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () => seqB,
            writeSentinel: _ => seqB = 31,
            readClipboardState: () => (ClipboardReadStatus.Locked, string.Empty, false),
            sendCtrlC: () => true,
            getTickCount64: () => tickB,
            delayAsync: ms => { tickB += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Null(outcomeB.Text);
        Assert.Equal(31u, outcomeB.SentinelSeq);
        Assert.Null(outcomeB.ObservedSeq);
        Assert.True(outcomeB.ShouldRestore);
    }

    [Fact]
    public async Task H05_ThirdPartyWriteBeforeSendCtrlCOrOnTimeout_NeverOverwritesThirdPartyClipboard()
    {
        const string sentinel = "__GVAKEY_SENTINEL__";
        uint seq = 40;
        long tick = 0;
        int seqReads = 0;
        bool ctrlCCalled = false;

        var outcomePreCtrlC = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () =>
            {
                seqReads++;
                // Read 1 (before), Read 2 (sentinelSeq), Read 3 (verify): 41; Read 4 (pre-SendCtrlC): 42
                if (seqReads >= 4)
                    seq = 42;
                return seq;
            },
            writeSentinel: _ => seq = 41,
            readClipboardState: () => (ClipboardReadStatus.HasText, sentinel, true),
            sendCtrlC: () => { ctrlCCalled = true; return true; },
            getTickCount64: () => tick,
            delayAsync: ms => { tick += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.False(ctrlCCalled);
        Assert.False(outcomePreCtrlC.ShouldRestore);

        // Timeout when third-party changed seq and wrote sentinel text / locked -> ObservedSeq must be null, ShouldRestore false
        uint seq2 = 50;
        long tick2 = 0;
        bool restoreInvoked = false;
        var outcomeTimeout = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () => seq2,
            writeSentinel: _ => seq2 = 51,
            readClipboardState: () => seq2 == 51
                ? (ClipboardReadStatus.HasText, sentinel, true)
                : (ClipboardReadStatus.Locked, string.Empty, false),
            sendCtrlC: () =>
            {
                seq2 = 52; // e.g. third-party empty/lock sequence
                return true;
            },
            getTickCount64: () => tick2,
            delayAsync: ms => { tick2 += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Null(outcomeTimeout.Text);
        Assert.Null(outcomeTimeout.ObservedSeq);
        Assert.False(outcomeTimeout.ShouldRestore);

        await App.RestoreClipboardIfUnchangedAsync(
            backup: null,
            outcomeTimeout.SentinelSeq,
            outcomeTimeout.ObservedSeq,
            getSequenceNumber: () => seq2,
            restoreAction: (_, _) => { restoreInvoked = true; return Task.CompletedTask; });
        Assert.False(restoreInvoked);
    }

    [Fact]
    public async Task H05_DelayedCopy260Ms_AndEmptyToWrite80Ms_BothSucceed()
    {
        const string sentinel = "__GVAKEY_SENTINEL__";

        // 260ms delayed copy
        uint seq1 = 100;
        long tick1 = 0;
        var delayedOutcome = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () =>
            {
                if (tick1 >= 260)
                    seq1 = 102;
                return seq1;
            },
            writeSentinel: _ => seq1 = 101,
            readClipboardState: () => tick1 >= 260
                ? (ClipboardReadStatus.HasText, "delayed selection", true)
                : (ClipboardReadStatus.HasText, sentinel, true),
            sendCtrlC: () => true,
            getTickCount64: () => tick1,
            delayAsync: ms => { tick1 += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Equal("delayed selection", delayedOutcome.Text);
        Assert.Equal(102u, delayedOutcome.ObservedSeq);
        Assert.True(delayedOutcome.ShouldRestore);

        // 80ms EmptyClipboard() -> write transition
        uint seq2 = 200;
        long tick2 = 0;
        bool ctrlCSent = false;
        var emptyTransitionOutcome = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () =>
            {
                if (ctrlCSent && tick2 >= 80)
                    seq2 = 203;
                return seq2;
            },
            writeSentinel: _ => seq2 = 201,
            readClipboardState: () =>
            {
                if (!ctrlCSent)
                    return (ClipboardReadStatus.HasText, sentinel, true);
                if (tick2 < 80)
                    return (ClipboardReadStatus.NoText, string.Empty, false);
                return (ClipboardReadStatus.HasText, "electron copy", true);
            },
            sendCtrlC: () =>
            {
                ctrlCSent = true;
                seq2 = 202; // EmptyClipboard bumped seq
                return true;
            },
            getTickCount64: () => tick2,
            delayAsync: ms => { tick2 += ms; return Task.CompletedTask; },
            isShuttingDown: () => false);

        Assert.Equal("electron copy", emptyTransitionOutcome.Text);
        Assert.Equal(203u, emptyTransitionOutcome.ObservedSeq);
        Assert.True(emptyTransitionOutcome.ShouldRestore);
    }

    [Fact]
    public async Task H03_SendCtrlCUipiBlocked_FailsFastWithoutPollingDelay()
    {
        const string sentinel = "__GVAKEY_SENTINEL__";
        uint seq = 300;
        long tick = 0;
        int pollDelaysAfterCtrlC = 0;
        bool ctrlCAttempted = false;

        var outcome = await App.CaptureSelectionViaClipboardAsync(
            sentinel,
            getSequenceNumber: () => seq,
            writeSentinel: _ => seq = 301,
            readClipboardState: () => (ClipboardReadStatus.HasText, sentinel, true),
            sendCtrlC: () =>
            {
                ctrlCAttempted = true;
                return false;
            },
            getTickCount64: () => tick,
            delayAsync: ms =>
            {
                if (ctrlCAttempted)
                    pollDelaysAfterCtrlC++;
                tick += ms;
                return Task.CompletedTask;
            },
            isShuttingDown: () => false);

        Assert.True(ctrlCAttempted);
        Assert.Equal(0, pollDelaysAfterCtrlC);
        Assert.Null(outcome.Text);
        Assert.Equal(301u, outcome.SentinelSeq);
        Assert.True(outcome.ShouldRestore);
    }
}
