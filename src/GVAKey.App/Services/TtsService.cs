using System.Runtime.InteropServices;

namespace GVAKey.App.Services;

public sealed class TtsService : IDisposable
{
    private const int SVSFlagsAsync = 1;
    private const int SVSFPurgeBeforeSpeak = 2;

    public bool HasGermanVoice { get; private set; }
    public string ActiveVoiceName { get; private set; } = string.Empty;

    private object? _voice;
    private bool _initialized;
    private bool _disposed;

    public bool SpeakGerman(string text, out string? statusNote)
    {
        statusNote = null;
        if (_disposed || string.IsNullOrWhiteSpace(text))
            return false;

        try
        {
            EnsureInitialized();
            if (_voice is null)
            {
                statusNote = "Windows Speech không khả dụng trên máy này";
                return false;
            }

            dynamic spVoice = _voice;
            spVoice.Speak(text, SVSFlagsAsync | SVSFPurgeBeforeSpeak);

            if (!HasGermanVoice)
            {
                statusNote = "Chưa cài giọng Deutsch — Settings > Time & language > Speech > Add voices";
            }
            return true;
        }
        catch (COMException)
        {
            statusNote = "Không thể phát âm — hãy kiểm tra Windows Speech";
            return false;
        }
        catch (InvalidOperationException)
        {
            statusNote = "Không thể phát âm — hãy kiểm tra Windows Speech";
            return false;
        }
    }

    private void EnsureInitialized()
    {
        if (_initialized || _disposed)
            return;
        _initialized = true;

        Type? sapiType = Type.GetTypeFromProgID("SAPI.SpVoice");
        if (sapiType is null)
            return;

        _voice = Activator.CreateInstance(sapiType);
        if (_voice is null)
            return;

        object? voicesObj = null;
        try
        {
            dynamic spVoice = _voice;
            voicesObj = spVoice.GetVoices();
            if (voicesObj is null)
                return;

            dynamic voices = voicesObj;
            int count = (int)voices.Count;
            for (int i = 0; i < count; i++)
            {
                object? tokenObj = voices.Item(i);
                if (tokenObj is null)
                    continue;

                try
                {
                    dynamic token = tokenObj;
                    string desc = (string)token.GetDescription();
                    string lang = string.Empty;
                    try
                    {
                        lang = (string)token.GetAttribute("Language");
                    }
                    catch (COMException)
                    {
                        // Token has no Language attribute.
                    }

                    bool isGerman =
                        string.Equals(lang, "407", StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains("German", StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains("Deutsch", StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains("Hedda", StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains("Katja", StringComparison.OrdinalIgnoreCase) ||
                        desc.Contains("Stefan", StringComparison.OrdinalIgnoreCase);

                    if (isGerman)
                    {
                        spVoice.Voice = tokenObj;
                        HasGermanVoice = true;
                        ActiveVoiceName = desc;
                        break;
                    }
                }
                finally
                {
                    ReleaseComSafe(tokenObj);
                }
            }
        }
        catch (COMException)
        {
            // Keep default system voice fallback.
        }
        finally
        {
            ReleaseComSafe(voicesObj);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        object? voice = _voice;
        _voice = null;
        if (voice is null)
            return;

        try
        {
            dynamic spVoice = voice;
            spVoice.Speak(string.Empty, SVSFlagsAsync | SVSFPurgeBeforeSpeak);
        }
        catch (COMException)
        {
            // Best-effort purge during shutdown.
        }
        finally
        {
            ReleaseComSafe(voice);
        }
    }

    private static void ReleaseComSafe(object? comObj)
    {
        if (comObj is not null && Marshal.IsComObject(comObj))
        {
            try
            {
                Marshal.ReleaseComObject(comObj);
            }
            catch (COMException)
            {
            }
        }
    }
}
