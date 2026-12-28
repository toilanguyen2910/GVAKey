using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class GermanEngineTortureTests
{
    private static GvaSettings SmartTelexSettings(bool ssToEszett = false) => new()
    {
        ActiveMode = InputMode.German,
        GermanLayout = GermanLayoutMode.SmartTelex,
        EnableSsToEszett = ssToEszett,
        EnableRightAltGlobal = true,
        MacrosEnabled = true
    };

    private static GvaSettings VietTelexGermanSettings() => new()
    {
        ActiveMode = InputMode.German,
        GermanLayout = GermanLayoutMode.VietTelex,
        EnableRightAltGlobal = true,
        MacrosEnabled = true
    };

    private static GvaSettings UsSafeKeymapSettings(bool swapYZ = false) => new()
    {
        ActiveMode = InputMode.German,
        GermanLayout = GermanLayoutMode.GermanKeymapUsSafe,
        SwapYZInGermanKeymap = swapYZ,
        EnableRightAltGlobal = true,
        MacrosEnabled = true
    };

    // 1. Smart Telex-DE: Basic umlauts, TitleCase, ALLCAPS, real eszett (65 cases)
    [Theory]
    [InlineData("ae", "ä")]
    [InlineData("oe", "ö")]
    [InlineData("ue", "ü")]
    [InlineData("Ae", "Ä")]
    [InlineData("Oe", "Ö")]
    [InlineData("Ue", "Ü")]
    [InlineData("AE", "Ä")]
    [InlineData("OE", "Ö")]
    [InlineData("UE", "Ü")]
    [InlineData("sz", "ß")]
    [InlineData("SZ", "ẞ")]
    [InlineData("Aepfel", "Äpfel")]
    [InlineData("Aerger", "Ärger")]
    [InlineData("Aenderung", "Änderung")]
    [InlineData("Aerzte", "Ärzte")]
    [InlineData("Oel", "Öl")]
    [InlineData("Oesterreich", "Österreich")]
    [InlineData("Oeffnung", "Öffnung")]
    [InlineData("Ueber", "Über")]
    [InlineData("Uebung", "Übung")]
    [InlineData("Uebersetzung", "Übersetzung")]
    [InlineData("AEGER", "ÄGER")]
    [InlineData("OEL", "ÖL")]
    [InlineData("UEBUNG", "ÜBUNG")]
    [InlineData("MUENCHEN", "MÜNCHEN")]
    [InlineData("KOELN", "KÖLN")]
    [InlineData("DUESSELDORF", "DÜSSELDORF")]
    [InlineData("ZUERICH", "ZÜRICH")]
    [InlineData("NUERNBERG", "NÜRNBERG")]
    [InlineData("GOETTINGEN", "GÖTTINGEN")]
    [InlineData("Baecker", "Bäcker")]
    [InlineData("Baeume", "Bäume")]
    [InlineData("Buecher", "Bücher")]
    [InlineData("Haeuser", "Häuser")]
    [InlineData("Haende", "Hände")]
    [InlineData("Maenner", "Männer")]
    [InlineData("Staedte", "Städte")]
    [InlineData("Stuehle", "Stühle")]
    [InlineData("Koepfe", "Köpfe")]
    [InlineData("Laender", "Länder")]
    [InlineData("Tuer", "Tür")]
    [InlineData("Schluessel", "Schlüssel")]
    [InlineData("Fruehling", "Frühling")]
    [InlineData("Pruefung", "Prüfung")]
    [InlineData("Kueche", "Küche")]
    [InlineData("moechte", "möchte")]
    [InlineData("koennen", "können")]
    [InlineData("muessen", "müssen")]
    [InlineData("duerfen", "dürfen")]
    [InlineData("wuenschen", "wünschen")]
    [InlineData("Strasze", "Straße")]
    [InlineData("STRASZE", "STRAẞE")]
    [InlineData("GROSZ", "GROẞ")]
    [InlineData("grosz", "groß")]
    [InlineData("grosze", "große")]
    [InlineData("Groesze", "Größe")]
    [InlineData("weisz", "weiß")]
    [InlineData("Fusz", "Fuß")]
    [InlineData("Fuesze", "Füße")]
    [InlineData("suesz", "süß")]
    [InlineData("Grusz", "Gruß")]
    [InlineData("Gruesze", "Grüße")]
    [InlineData("Fleisz", "Fleiß")]
    [InlineData("Spasz", "Spaß")]
    [InlineData("Masznahme", "Maßnahme")]
    public void SmartTelex_BasicUmlautsAndEszett(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings()));
    }

    // 2. Smart Telex-DE: Real ß words with aus-/äuß-/bloß-/Floß-/Kloß- prefixes (22 cases)
    [Theory]
    [InlineData("auszen", "außen")]
    [InlineData("auszer", "außer")]
    [InlineData("auszerhalb", "außerhalb")]
    [InlineData("auszerdem", "außerdem")]
    [InlineData("auszerordentlich", "außerordentlich")]
    [InlineData("auszergewoehnlich", "außergewöhnlich")]
    [InlineData("aeuszerst", "äußerst")]
    [InlineData("aeuszern", "äußern")]
    [InlineData("Aeuszere", "Äußere")]
    [InlineData("Aeuszerung", "Äußerung")]
    [InlineData("blosz", "bloß")]
    [InlineData("blosze", "bloße")]
    [InlineData("bloszen", "bloßen")]
    [InlineData("bloszer", "bloßer")]
    [InlineData("Flosz", "Floß")]
    [InlineData("Floesze", "Flöße")]
    [InlineData("Klosz", "Kloß")]
    [InlineData("Kloesze", "Klöße")]
    [InlineData("Gefaesz", "Gefäß")]
    [InlineData("Gesaesz", "Gesäß")]
    [InlineData("Schlieszfach", "Schließfach")]
    [InlineData("schlieszen", "schließen")]
    public void SmartTelex_RealEszettWordsWithPrefixNeighbors(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings()));
    }

    // 3. Smart Telex-DE: Repeat-key undo & continuation (24 cases)
    [Theory]
    [InlineData("aee", "ae")]
    [InlineData("oee", "oe")]
    [InlineData("uee", "ue")]
    [InlineData("szz", "sz")]
    [InlineData("Aee", "Ae")]
    [InlineData("Oee", "Oe")]
    [InlineData("Uee", "Ue")]
    [InlineData("AEe", "AE")]
    [InlineData("OEe", "OE")]
    [InlineData("UEe", "UE")]
    [InlineData("AEE", "AE")]
    [InlineData("OEE", "OE")]
    [InlineData("UEE", "UE")]
    [InlineData("SZZ", "SZ")]
    [InlineData("SZz", "SZ")]
    [InlineData("aeee", "aee")]
    [InlineData("oeee", "oee")]
    [InlineData("ueee", "uee")]
    [InlineData("szzz", "szz")]
    [InlineData("Goeethe", "Goethe")]
    [InlineData("Koeeln", "Koeln")]
    [InlineData("Mueenchen", "Muenchen")]
    [InlineData("Straszze", "Strasze")]
    [InlineData("aeer", "aer")]
    public void SmartTelex_RepeatKeyUndo(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings()));
    }

    // 4. Smart Telex-DE: Optional ss -> ß toggle OFF vs ON (24 cases)
    [Theory]
    [InlineData("Wasser", false, "Wasser")]
    [InlineData("dass", false, "dass")]
    [InlineData("Klasse", false, "Klasse")]
    [InlineData("Tasse", false, "Tasse")]
    [InlineData("Messer", false, "Messer")]
    [InlineData("essen", false, "essen")]
    [InlineData("vergessen", false, "vergessen")]
    [InlineData("Schluessel", false, "Schlüssel")]
    [InlineData("Adresse", false, "Adresse")]
    [InlineData("Interesse", false, "Interesse")]
    [InlineData("Prozess", false, "Prozess")]
    [InlineData("Ergebnis", false, "Ergebnis")]
    [InlineData("Strasse", true, "Straße")]
    [InlineData("grosse", true, "große")]
    [InlineData("heiss", true, "heiß")]
    [InlineData("weiss", true, "weiß")]
    [InlineData("Fuss", true, "Fuß")]
    [InlineData("Gruss", true, "Gruß")]
    [InlineData("suess", true, "süß")]
    [InlineData("STRASSE", true, "STRAẞE")]
    [InlineData("Wassser", true, "Wasser")]
    [InlineData("dasss", true, "dass")]
    [InlineData("Klassse", true, "Klasse")]
    [InlineData("esssen", true, "essen")]
    public void SmartTelex_SsToEszettToggle(string typed, bool enableSs, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings(ssToEszett: enableSs)));
    }

    // 5. Smart Telex-DE: Diphthongs au+e, eu+e, qu+e, äu+e (42 cases)
    [Theory]
    [InlineData("neue", "neue")]
    [InlineData("neuer", "neuer")]
    [InlineData("neues", "neues")]
    [InlineData("neuen", "neuen")]
    [InlineData("Feuer", "Feuer")]
    [InlineData("Feuerwehr", "Feuerwehr")]
    [InlineData("Steuer", "Steuer")]
    [InlineData("Steuerung", "Steuerung")]
    [InlineData("teuer", "teuer")]
    [InlineData("Abenteuer", "Abenteuer")]
    [InlineData("Museum", "Museum")]
    [InlineData("Museen", "Museen")]
    [InlineData("abenteuerlich", "abenteuerlich")]
    [InlineData("Ungeheuer", "Ungeheuer")]
    [InlineData("heuer", "heuer")]
    [InlineData("Scheuer", "Scheuer")]
    [InlineData("treuer", "treuer")]
    [InlineData("freuen", "freuen")]
    [InlineData("streuen", "streuen")]
    [InlineData("betreuen", "betreuen")]
    [InlineData("bereuen", "bereuen")]
    [InlineData("bauen", "bauen")]
    [InlineData("Mauer", "Mauer")]
    [InlineData("Pause", "Pause")]
    [InlineData("Dauer", "Dauer")]
    [InlineData("dauerhaft", "dauerhaft")]
    [InlineData("sauer", "sauer")]
    [InlineData("trauern", "trauern")]
    [InlineData("Schauer", "Schauer")]
    [InlineData("Vertrauen", "Vertrauen")]
    [InlineData("Frauen", "Frauen")]
    [InlineData("schauen", "schauen")]
    [InlineData("bequem", "bequem")]
    [InlineData("Quelle", "Quelle")]
    [InlineData("Quellen", "Quellen")]
    [InlineData("quer", "quer")]
    [InlineData("Sequenz", "Sequenz")]
    [InlineData("Frequenz", "Frequenz")]
    [InlineData("Konsequenz", "Konsequenz")]
    [InlineData("Baeuerin", "Bäuerin")]
    [InlineData("baeuerlich", "bäuerlich")]
    [InlineData("Saeuerung", "Säuerung")]
    [InlineData("saeuern", "säuern")]
    [InlineData("Gemaeuer", "Gemäuer")]
    [InlineData("Haeuer", "Häuer")]
    public void SmartTelex_DiphthongProtections(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings()));
    }

    // 6. Smart Telex-DE: Hiatus & multi-char retroactive exceptions from #18 (46 cases)
    [Theory]
    [InlineData("Koeffizient")]
    [InlineData("Koeffizienten")]
    [InlineData("zueinander")]
    [InlineData("zuerst")]
    [InlineData("zuerkennen")]
    [InlineData("zueignen")]
    [InlineData("Zueignung")]
    [InlineData("Maestro")]
    [InlineData("Aerodynamik")]
    [InlineData("Aerosol")]
    [InlineData("Aerobic")]
    [InlineData("Aeroport")]
    [InlineData("Duell")]
    [InlineData("Duett")]
    [InlineData("Statue")]
    [InlineData("Statuen")]
    [InlineData("Baguette")]
    [InlineData("aktuell")]
    [InlineData("manuell")]
    [InlineData("eventuell")]
    [InlineData("virtuell")]
    [InlineData("visuell")]
    [InlineData("rituell")]
    [InlineData("individuell")]
    [InlineData("intellektuell")]
    [InlineData("sexuell")]
    [InlineData("spirituell")]
    [InlineData("kontextuell")]
    [InlineData("konzeptuell")]
    [InlineData("graduell")]
    [InlineData("textuell")]
    [InlineData("punktuell")]
    [InlineData("prozentuell")]
    [InlineData("Influenza")]
    [InlineData("Influencer")]
    [InlineData("Kongruenz")]
    [InlineData("kongruent")]
    [InlineData("Silhouette")]
    [InlineData("Poet")]
    [InlineData("Poesie")]
    [InlineData("Koexistenz")]
    [InlineData("Koedukation")]
    [InlineData("Aloe")]
    [InlineData("Oboe")]
    [InlineData("Goethe")]
    [InlineData("soeben")]
    [InlineData("Paella")]
    [InlineData("Reggae")]
    [InlineData("Israel")]
    [InlineData("Michael")]
    [InlineData("Raphael")]
    public void SmartTelex_HiatusExceptionsPreserved(string word)
    {
        Assert.Equal(word, TestTypingHarness.TypeGerman(word, SmartTelexSettings()));
    }

    // 7. Smart Telex-DE: sz consonant, word-initial Sz, and morpheme/loanword protections (45 cases)
    [Theory]
    [InlineData("Arbeitszeit", "Arbeitszeit")]
    [InlineData("Oeffnungszeiten", "Öffnungszeiten")]
    [InlineData("Ankunftszeit", "Ankunftszeit")]
    [InlineData("Lebenszeit", "Lebenszeit")]
    [InlineData("Einkaufszentrum", "Einkaufszentrum")]
    [InlineData("Verkehrszeichen", "Verkehrszeichen")]
    [InlineData("obszoen", "obszön")]
    [InlineData("Transzendenz", "Transzendenz")]
    [InlineData("Abszess", "Abszess")]
    [InlineData("Forschungszentrum", "Forschungszentrum")]
    [InlineData("Ausbildungszeit", "Ausbildungszeit")]
    [InlineData("Wirtschaftszweig", "Wirtschaftszweig")]
    [InlineData("Volkszaehlung", "Volkszählung")]
    [InlineData("Nutzungszeit", "Nutzungszeit")]
    [InlineData("Dienstzeit", "Dienstzeit")]
    [InlineData("Kriegszeit", "Kriegszeit")]
    [InlineData("inszenieren", "inszenieren")]
    [InlineData("Szene", "Szene")]
    [InlineData("Szenario", "Szenario")]
    [InlineData("Sz", "Sz")]
    [InlineData("szenisch", "szenisch")]
    [InlineData("SZENE", "SZENE")]
    [InlineData("Disziplin", "Disziplin")]
    [InlineData("diszipliniert", "diszipliniert")]
    [InlineData("faszinierend", "faszinierend")]
    [InlineData("Faszination", "Faszination")]
    [InlineData("Oszillator", "Oszillator")]
    [InlineData("oszillieren", "oszillieren")]
    [InlineData("Fluoreszenz", "Fluoreszenz")]
    [InlineData("Lumineszenz", "Lumineszenz")]
    [InlineData("Adoleszenz", "Adoleszenz")]
    [InlineData("Eszett", "Eszett")]
    [InlineData("Auszug", "Auszug")]
    [InlineData("Auszeit", "Auszeit")]
    [InlineData("Auszahlung", "Auszahlung")]
    [InlineData("auszahlen", "auszahlen")]
    [InlineData("auszaehlen", "auszählen")]
    [InlineData("ausziehen", "ausziehen")]
    [InlineData("auszeichnen", "auszeichnen")]
    [InlineData("Auszeichnung", "Auszeichnung")]
    [InlineData("auszudruecken", "auszudrücken")]
    [InlineData("Hauszimmer", "Hauszimmer")]
    [InlineData("losziehen", "losziehen")]
    [InlineData("loszulassen", "loszulassen")]
    [InlineData("Jahreszeit", "Jahreszeit")]
    [InlineData("Tageszeit", "Tageszeit")]
    [InlineData("Tagesziel", "Tagesziel")]
    [InlineData("Landeszentrum", "Landeszentrum")]
    public void SmartTelex_SzFalsePositiveProtections(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, SmartTelexSettings()));
    }

    // 8. Viet-Telex DE: aw/ow/uw/sz + undo + same sz false-positive protection (34 cases)
    [Theory]
    [InlineData("aw", "ä")]
    [InlineData("ow", "ö")]
    [InlineData("uw", "ü")]
    [InlineData("Aw", "Ä")]
    [InlineData("Ow", "Ö")]
    [InlineData("Uw", "Ü")]
    [InlineData("AW", "Ä")]
    [InlineData("OW", "Ö")]
    [InlineData("UW", "Ü")]
    [InlineData("sz", "ß")]
    [InlineData("SZ", "ẞ")]
    [InlineData("aww", "aw")]
    [InlineData("oww", "ow")]
    [InlineData("uww", "uw")]
    [InlineData("szz", "sz")]
    [InlineData("SZZ", "SZ")]
    [InlineData("Strasze", "Straße")]
    [InlineData("STRASZE", "STRAẞE")]
    [InlineData("Muwnchen", "München")]
    [InlineData("Kowln", "Köln")]
    [InlineData("Awpfel", "Äpfel")]
    [InlineData("Arbeitszeit", "Arbeitszeit")]
    [InlineData("Owffnungszeiten", "Öffnungszeiten")]
    [InlineData("Szene", "Szene")]
    [InlineData("Szenario", "Szenario")]
    [InlineData("Disziplin", "Disziplin")]
    [InlineData("faszinierend", "faszinierend")]
    [InlineData("Oszillator", "Oszillator")]
    [InlineData("Fluoreszenz", "Fluoreszenz")]
    [InlineData("Eszett", "Eszett")]
    [InlineData("Auszug", "Auszug")]
    [InlineData("Auszeit", "Auszeit")]
    [InlineData("auszudruwcken", "auszudrücken")]
    [InlineData("Jahreszeit", "Jahreszeit")]
    public void VietTelexGerman_TransformsUndoAndSzProtection(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, VietTelexGermanSettings()));
    }

    // 9. US-Safe Keymap + QWERTZ Y/Z swap + Right Alt raw US punctuation (26 cases)
    [Theory]
    [InlineData("[", false, "ü")]
    [InlineData("{", false, "Ü")]
    [InlineData(";", false, "ö")]
    [InlineData(":", false, "Ö")]
    [InlineData("'", false, "ä")]
    [InlineData("\"", false, "Ä")]
    [InlineData("-", false, "ß")]
    [InlineData("_", false, "ẞ")]
    [InlineData("M[nchen", false, "München")]
    [InlineData("K;ln", false, "Köln")]
    [InlineData("\"pfel", false, "Äpfel")]
    [InlineData("Stra-e", false, "Straße")]
    [InlineData("GRO_", false, "GROẞ")]
    [InlineData("y", false, "y")]
    [InlineData("z", false, "z")]
    [InlineData("Y", false, "Y")]
    [InlineData("Z", false, "Z")]
    [InlineData("y", true, "z")]
    [InlineData("z", true, "y")]
    [InlineData("Y", true, "Z")]
    [InlineData("Z", true, "Y")]
    [InlineData("Yug", true, "Zug")]
    [InlineData("Tzp", true, "Typ")]
    [InlineData("zeit", true, "yeit")]
    [InlineData("ywei", true, "zwei")]
    [InlineData("[;'-{:\"_yzYZ", true, "üöäßÜÖÄẞzyZY")]
    public void UsSafeKeymap_MapsKeysAndOptionalSwapYZ(string typed, bool swapYZ, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypeGerman(typed, UsSafeKeymapSettings(swapYZ)));
    }

    [Theory]
    [InlineData('[', "[")]
    [InlineData('{', "{")]
    [InlineData(';', ";")]
    [InlineData(':', ":")]
    [InlineData('\'', "'")]
    [InlineData('"', "\"")]
    [InlineData('-', "-")]
    [InlineData('_', "_")]
    public void UsSafeKeymap_RightAltRecoversRawPunctuation(char key, string expected)
    {
        var engine = new GermanEngine();
        var res = engine.ProcessChar(key, UsSafeKeymapSettings(), rightAltHeld: true);
        Assert.True(res.Handled);
        Assert.Equal(0, res.Backspaces);
        Assert.Equal(expected, res.OutputText);
    }

    // 10. Global Right Alt chords across lower/upper + disabled flag (16 cases)
    [Theory]
    [InlineData('a', "ä")]
    [InlineData('A', "Ä")]
    [InlineData('o', "ö")]
    [InlineData('O', "Ö")]
    [InlineData('u', "ü")]
    [InlineData('U', "Ü")]
    [InlineData('s', "ß")]
    [InlineData('S', "ẞ")]
    [InlineData('e', "€")]
    [InlineData('E', "€")]
    [InlineData(',', "„")]
    [InlineData('.', "“")]
    public void GlobalRightAlt_ProducesExpectedGermanSymbols(char key, string expected)
    {
        var engine = new GermanEngine();
        var res = engine.ProcessChar(key, SmartTelexSettings(), rightAltHeld: true);
        Assert.True(res.Handled);
        Assert.Equal(expected, res.OutputText);
    }

    [Theory]
    [InlineData('a')]
    [InlineData('o')]
    [InlineData('u')]
    [InlineData('s')]
    public void GlobalRightAlt_WhenDisabled_PassesThrough(char key)
    {
        var settings = SmartTelexSettings();
        settings.EnableRightAltGlobal = false;
        var engine = new GermanEngine();
        var res = engine.ProcessChar(key, settings, rightAltHeld: true);
        Assert.False(res.Handled);
    }

    // 11. Backspace _rawWord sync torture tests (14 cases)
    [Theory]
    [InlineData("ue\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("Strasze\b\b\b\b\b\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("ae\b\blg ", "Liebe Grüße ")]
    [InlineData("Oel\b\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("ueber\b\b\b\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("sz\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("Muenchen\b\b\b\b\b\b\bmfg ", "Mit freundlichen Grüßen ")]
    [InlineData("Koeln\b\b\b\busw ", "und so weiter ")]
    [InlineData("STRASZE\b\b\b\b\b\bbzw ", "beziehungsweise ")]
    [InlineData("ueber\b\ber ", "über ")]
    [InlineData("Strasze\be ", "Straße ")]
    [InlineData("Baecker\b\b\b\b\b\b\b", "")]
    public void SmartTelex_BackspaceSyncsRawWordAndMacros(string sequence, string expected)
    {
        var coord = new InputSessionCoordinator(SmartTelexSettings());
        Assert.Equal(expected, TestTypingHarness.TypePhrase(coord, sequence));
    }

    [Fact]
    public void GermanEngine_BackspaceToEmpty_ClearsRawWordCompletely()
    {
        var settings = SmartTelexSettings();
        var engine = new GermanEngine();
        TestTypingHarness.TypeGerman(engine, "Strasze\b\b\b\b\b\b", settings);

        Assert.Equal(string.Empty, engine.DisplayedWord);
        Assert.Equal(string.Empty, engine.RawWord);
    }

    [Fact]
    public void GermanEngine_MidWordBackspace_KeepsRawWordAligned()
    {
        var settings = SmartTelexSettings();
        var engine = new GermanEngine();
        // "Strasze" displays "Straße" (6 chars); 2 backspaces leave "Stra" (4 chars)
        TestTypingHarness.TypeGerman(engine, "Strasze\b\b", settings);

        Assert.Equal("Stra", engine.DisplayedWord);
        Assert.Equal("Stra", engine.RawWord);
    }
}
