using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using GVAKey.Core.Services;

namespace GVAKey.Core.Tests;

public sealed class MacroPackServiceTests
{
    [Fact]
    public void Import_AddsNewMacrosAndKeepsExistingMacros()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "name": "Test pack",
              "description": "Test",
              "macros": [
                { "trigger": "gvdanke", "replacement": "Vielen Dank", "enabled": true },
                { "trigger": "GVEMAIL", "replacement": "Neue E-Mail", "enabled": false }
              ]
            }
            """;
        var existing = new[]
        {
            new MacroEntry { Trigger = "gvemail", Replacement = "My existing text", CaseSensitive = true }
        };

        var result = MacroPackService.Import(json, existing);

        Assert.Equal("Test pack", result.PackName);
        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal("My existing text", result.Macros[0].Replacement);
        Assert.Equal("gvdanke", result.Macros[1].Trigger);
        Assert.Single(existing);
    }

    [Fact]
    public void Import_SkipsDuplicateTriggersWithinPackCaseInsensitively()
    {
        const string json = """
            {
              "schemaVersion": 1,
              "name": "Duplicates",
              "macros": [
                { "trigger": "gvtest", "replacement": "First" },
                { "trigger": "GVTEST", "replacement": "Second" }
              ]
            }
            """;

        var result = MacroPackService.Import(json, []);

        Assert.Equal(1, result.AddedCount);
        Assert.Equal(1, result.DuplicateCount);
        Assert.Equal("First", result.Macros[0].Replacement);
    }

    [Theory]
    [InlineData("""{"name":"Missing version","macros":[{"trigger":"abc","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":2,"name":"Bad","macros":[{"trigger":"abc","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"","macros":[{"trigger":"abc","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","macros":[{"trigger":"has space","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","macros":[{"trigger":"gv1","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","macros":[{"trigger":"grüß","replacement":"x"}]}""")]
    [InlineData("""{"schemaVersion":1,"name":"Bad","macros":[{"trigger":"abc","replacement":"  "}]}""")]
    public void Import_RejectsUnsupportedOrMalformedPacks(string json)
    {
        Assert.Throws<InvalidDataException>(() => MacroPackService.Import(json, []));
    }

    [Fact]
    public void Import_RejectsInvalidJson()
    {
        Assert.Throws<InvalidDataException>(() => MacroPackService.Import("{", []));
    }

    [Fact]
    public void Import_RejectsOversizedJson()
    {
        string json = new(' ', MacroPackService.MaxJsonCharacters + 1);

        Assert.Throws<InvalidDataException>(() => MacroPackService.Import(json, []));
    }

    [Fact]
    public void BundledMacroPacks_AreImportableAndContainUniqueTriggers()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "MacroPacks");
        string[] files = Directory.GetFiles(directory, "*.json");

        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            string json = File.ReadAllText(file);
            var result = MacroPackService.Import(json, []);

            Assert.Equal(6, result.AddedCount);
            Assert.Equal(0, result.DuplicateCount);

            var settings = new GvaSettings
            {
                ActiveMode = InputMode.German,
                MacrosEnabled = true,
                Macros = result.Macros.ToList()
            };
            var coord = new InputSessionCoordinator(settings);
            foreach (var macro in result.Macros)
            {
                Assert.Equal(
                    macro.Replacement + " ",
                    TestTypingHarness.TypePhrase(coord, macro.Trigger + " "));
            }
        }
    }

    [Theory]
    [InlineData("mfg", true)]
    [InlineData("GvTest", true)]
    [InlineData("gv1", false)]
    [InlineData("grüß", false)]
    [InlineData("has space", false)]
    [InlineData("", false)]
    public void IsValidTrigger_AllowsOnlyAsciiLetters(string trigger, bool expected)
    {
        Assert.Equal(expected, MacroPackService.IsValidTrigger(trigger));
    }
}
