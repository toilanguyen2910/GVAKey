using GVAKey.Core.Engines;
using GVAKey.Core.Models;

namespace GVAKey.Core.Tests;

internal static class TestTypingHarness
{
    public static string TypeGerman(
        string sequence,
        GvaSettings? settings = null,
        bool rightAlt = false)
    {
        var engine = new GermanEngine();
        return TypeGerman(engine, sequence, settings ?? new GvaSettings { GermanLayout = GermanLayoutMode.SmartTelex }, rightAlt);
    }

    public static string TypeGerman(
        GermanEngine engine,
        string sequence,
        GvaSettings settings,
        bool rightAlt = false)
    {
        var buffer = new List<char>(sequence.Length);
        foreach (char ch in sequence)
        {
            if (ch == '\b')
            {
                if (buffer.Count > 0)
                    buffer.RemoveAt(buffer.Count - 1);
                engine.HandleBackspace();
                continue;
            }

            ApplyResult(buffer, ch, engine.ProcessChar(ch, settings, rightAlt));
        }

        return new string(buffer.ToArray());
    }

    public static string TypePhrase(string phrase, GvaSettings settings)
    {
        var coord = new InputSessionCoordinator(settings);
        return TypePhrase(coord, phrase);
    }

    public static string TypePhrase(InputSessionCoordinator coord, string phrase)
    {
        var buffer = new List<char>(phrase.Length);
        foreach (char ch in phrase)
        {
            if (ch == '\b')
            {
                var bsRes = coord.HandleBackspaceWithResult();
                if (!bsRes.Handled)
                {
                    if (buffer.Count > 0)
                        buffer.RemoveAt(buffer.Count - 1);
                }
                else
                {
                    ApplyResult(buffer, ch, bsRes);
                }
                continue;
            }

            ApplyResult(buffer, ch, coord.ProcessChar(ch, rightAltHeld: false));
        }

        return new string(buffer.ToArray());
    }

    public static string TypeSteps(
        InputSessionCoordinator coord,
        params (char Ch, bool RightAlt)[] steps)
    {
        var buffer = new List<char>(steps.Length);
        foreach (var (ch, rightAlt) in steps)
        {
            if (ch == '\b')
            {
                var bsRes = coord.HandleBackspaceWithResult();
                if (!bsRes.Handled)
                {
                    if (buffer.Count > 0)
                        buffer.RemoveAt(buffer.Count - 1);
                }
                else
                {
                    ApplyResult(buffer, ch, bsRes);
                }
                continue;
            }

            ApplyResult(buffer, ch, coord.ProcessChar(ch, rightAlt));
        }

        return new string(buffer.ToArray());
    }

    public static void ApplyResult(List<char> buffer, char rawChar, KeyStrokeResult result)
    {
        if (!result.Handled)
        {
            buffer.Add(rawChar);
            return;
        }

        int removeCount = Math.Min(result.Backspaces, buffer.Count);
        if (removeCount > 0)
            buffer.RemoveRange(buffer.Count - removeCount, removeCount);
        buffer.AddRange(result.OutputText);
    }
}
