using GVAKey.Core.Engines;
using GVAKey.Core.Models;
using Xunit;

namespace GVAKey.Core.Tests;

public sealed class VietnameseEngineTortureTests
{
    private static GvaSettings TelexSettings(
        bool modernTone = true,
        bool englishRestore = true,
        bool standaloneW = true,
        bool bracketsViet = false,
        bool macros = false) => new()
    {
        ActiveMode = InputMode.Vietnamese,
        VietnameseMethod = VietnameseInputMethod.Telex,
        ModernTonePlacement = modernTone,
        EnableEnglishRestore = englishRestore,
        EnableStandaloneW = standaloneW,
        EnableBracketsViet = bracketsViet,
        MacrosEnabled = macros,
        MacrosInVietnamese = macros
    };

    private static GvaSettings VniSettings(
        bool modernTone = true,
        bool englishRestore = true) => new()
    {
        ActiveMode = InputMode.Vietnamese,
        VietnameseMethod = VietnameseInputMethod.Vni,
        ModernTonePlacement = modernTone,
        EnableEnglishRestore = englishRestore,
        MacrosEnabled = false,
        MacrosInVietnamese = false
    };

    // 1. gi & qu clusters (30 cases)
    [Theory]
    [InlineData("gia ", "gia ")]
    [InlineData("giaf ", "già ")]
    [InlineData("gias ", "giá ")]
    [InlineData("giar ", "giả ")]
    [InlineData("giax ", "giã ")]
    [InlineData("giaj ", "giạ ")]
    [InlineData("ginf ", "gìn ")]
    [InlineData("gif ", "gì ")]
    [InlineData("giuwx ", "giữ ")]
    [InlineData("giwx ", "giữ ")]
    [InlineData("gieets ", "giết ")]
    [InlineData("gieengs ", "giếng ")]
    [InlineData("giuwowngf ", "giường ")]
    [InlineData("giuongwf ", "giường ")]
    [InlineData("giuwongf ", "giường ")]
    [InlineData("giuawx ", "giữa ")]
    [InlineData("giuwax ", "giữa ")]
    [InlineData("giowis ", "giới ")]
    [InlineData("giauf ", "giàu ")]
    [InlineData("qua ", "qua ")]
    [InlineData("quaf ", "quà ")]
    [InlineData("quas ", "quá ")]
    [InlineData("quar ", "quả ")]
    [InlineData("quys ", "quý ")]
    [InlineData("quoocs ", "quốc ")]
    [InlineData("quyeenf ", "quyền ")]
    [InlineData("queen ", "quên ")]
    [InlineData("quaanf ", "quần ")]
    [InlineData("quanr ", "quản ")]
    [InlineData("quyeets ", "quyết ")]
    [InlineData("quawng ", "quăng ")]
    [InlineData("quawm ", "quăm ")]
    [InlineData("quawtj ", "quặt ")]
    [InlineData("quow ", "quơ ")]
    public void Telex_GiAndQuClusters(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings()));
    }

    // 2. ua + w -> ưa vs qu + a + w -> quă (18 cases)
    [Theory]
    [InlineData("muaw ", "mưa ")]
    [InlineData("cuawr ", "cửa ")]
    [InlineData("cuarw ", "cửa ")]
    [InlineData("suawx ", "sữa ")]
    [InlineData("suaxw ", "sữa ")]
    [InlineData("chuaw ", "chưa ")]
    [InlineData("truaw ", "trưa ")]
    [InlineData("giuawx ", "giữa ")]
    [InlineData("luawr ", "lửa ")]
    [InlineData("duawf ", "dừa ")]
    [InlineData("nuawr ", "nửa ")]
    [InlineData("thuawf ", "thừa ")]
    [InlineData("xuaw ", "xưa ")]
    [InlineData("vuawf ", "vừa ")]
    [InlineData("nguawj ", "ngựa ")]
    [InlineData("buawx ", "bữa ")]
    [InlineData("ruawr ", "rửa ")]
    [InlineData("quawng ", "quăng ")]
    public void Telex_UaWProducesUaHornExceptQu(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings()));
    }

    // 3. uơ open vs ươ closed/glide + single-w/single-7 ưo auto-compound (36 cases)
    [Theory]
    [InlineData("thuow ", "thuơ ")]
    [InlineData("thuowr ", "thuở ")]
    [InlineData("huow ", "huơ ")]
    [InlineData("khuow ", "khuơ ")]
    [InlineData("thuowng ", "thương ")]
    [InlineData("thuowcs ", "thước ")]
    [InlineData("huowu ", "hươu ")]
    [InlineData("huowng ", "hương ")]
    [InlineData("khuowng ", "khương ")]
    [InlineData("truwongf ", "trường ")]
    [InlineData("dduwocj ", "được ")]
    [InlineData("nguwoif ", "người ")]
    [InlineData("dduwongf ", "đường ")]
    [InlineData("huwou ", "hươu ")]
    [InlineData("cuwoif ", "cười ")]
    [InlineData("tuwoi ", "tươi ")]
    [InlineData("muwoif ", "mười ")]
    [InlineData("nuwocs ", "nước ")]
    [InlineData("truwocs ", "trước ")]
    [InlineData("buwocs ", "bước ")]
    [InlineData("ruwouj ", "rượu ")]
    [InlineData("duwois ", "dưới ")]
    [InlineData("luwois ", "lưới ")]
    [InlineData("tuwois ", "tưới ")]
    [InlineData("cuwois ", "cưới ")]
    [InlineData("buwoir ", "bưởi ")]
    [InlineData("suwoir ", "sưởi ")]
    [InlineData("vuwonf ", "vườn ")]
    [InlineData("muwonj ", "mượn ")]
    [InlineData("luwonj ", "lượn ")]
    [InlineData("phuowng ", "phương ")]
    [InlineData("phuwong ", "phương ")]
    [InlineData("guwong ", "gương ")]
    [InlineData("luwongj ", "lượng ")]
    [InlineData("tuwongj ", "tượng ")]
    [InlineData("uwocs ", "ước ")]
    public void Telex_UoOpenVsClosedAndAutoCompound(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings()));
    }

    // 4. VNI: uơ open, ưo single-7 auto-compound, tones, modifiers (24 cases)
    [Theory]
    [InlineData("thuo73 ", "thuở ")]
    [InlineData("huo7 ", "huơ ")]
    [InlineData("khuo7 ", "khuơ ")]
    [InlineData("thuo7ng ", "thương ")]
    [InlineData("thuo7c1 ", "thước ")]
    [InlineData("huo7u ", "hươu ")]
    [InlineData("thu7ong2 ", "thường ")]
    [InlineData("nu7oc1 ", "nước ")]
    [InlineData("d9u7oc5 ", "được ")]
    [InlineData("ngu7oi2 ", "người ")]
    [InlineData("tru7ong2 ", "trường ")]
    [InlineData("d9u7ong2 ", "đường ")]
    [InlineData("cu7oi2 ", "cười ")]
    [InlineData("tu7oi ", "tươi ")]
    [InlineData("mu7oi2 ", "mười ")]
    [InlineData("tie6ng1 Vie6t5 ", "tiếng Việt ")]
    [InlineData("quo6c1 gia ", "quốc gia ")]
    [InlineData("hoat5 d9o6ng5 ", "hoạt động ")]
    [InlineData("nguye6n4 ", "nguyễn ")]
    [InlineData("chuye6n5 ", "chuyện ")]
    [InlineData("giu7a4 ", "giữa ")]
    [InlineData("mu7a ", "mưa ")]
    [InlineData("su7a4 ", "sữa ")]
    [InlineData("qua8ng ", "quăng ")]
    public void Vni_CoreSyllablesAndAutoCompound(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, VniSettings()));
    }

    // 5. oao / oeo triphthongs in Telex (10 cases)
    [Theory]
    [InlineData("ngoao ", "ngoao ")]
    [InlineData("ngoaof ", "ngoào ")]
    [InlineData("khoeof ", "khoèo ")]
    [InlineData("ngoeoj ", "ngoẹo ")]
    [InlineData("khoeo ", "khoeo ")]
    [InlineData("ngoeo ", "ngoeo ")]
    [InlineData("oeor ", "oẻo ")]
    [InlineData("ngoai ", "ngoai ")]
    [InlineData("ngoaif ", "ngoài ")]
    [InlineData("xoay ", "xoay ")]
    public void Telex_OaoAndOeoTriphthongs(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings()));
    }

    // 6. Modern vs traditional tone placement & dynamic repositioning (24 cases)
    [Theory]
    [InlineData("hoaf ", true, "hoà ")]
    [InlineData("hoaf ", false, "hòa ")]
    [InlineData("hoas ", true, "hoá ")]
    [InlineData("hoas ", false, "hóa ")]
    [InlineData("hoar ", true, "hoả ")]
    [InlineData("hoar ", false, "hỏa ")]
    [InlineData("hoaj ", true, "hoạ ")]
    [InlineData("hoaj ", false, "họa ")]
    [InlineData("khoer ", true, "khoẻ ")]
    [InlineData("khoer ", false, "khỏe ")]
    [InlineData("loef ", true, "loè ")]
    [InlineData("loef ", false, "lòe ")]
    [InlineData("xoef ", true, "xoè ")]
    [InlineData("xoef ", false, "xòe ")]
    [InlineData("thuys ", true, "thuý ")]
    [InlineData("thuys ", false, "thúy ")]
    [InlineData("thuyr ", true, "thuỷ ")]
    [InlineData("thuyr ", false, "thủy ")]
    [InlineData("quyf ", true, "quỳ ")]
    [InlineData("quyf ", false, "quỳ ")]
    [InlineData("hoanf ", true, "hoàn ")]
    [InlineData("hoanf ", false, "hoàn ")]
    [InlineData("tuyeenr ", true, "tuyển ")]
    [InlineData("chuyeenj ", false, "chuyện ")]
    [InlineData("nguyeenx ", true, "nguyễn ")]
    [InlineData("nguyeenx ", false, "nguyễn ")]
    public void Telex_ModernVsTraditionalTonePlacement(string typed, bool modern, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(modernTone: modern)));
    }

    [Fact]
    public void Telex_TraditionalMode_BackspaceRepositionsToneOnDisplayedWord()
    {
        var engine = new VietnameseEngine();
        var settings = TelexSettings(modernTone: false);
        foreach (char ch in "hoanf")
            engine.ProcessChar(ch, settings);
        Assert.Equal("hoàn", engine.DisplayedWord);

        engine.HandleBackspace();
        Assert.Equal("hòa", engine.DisplayedWord);
    }

    [Fact]
    public void Telex_TraditionalMode_BackspaceOnThuyn_RepositionsTone()
    {
        var engine = new VietnameseEngine();
        var settings = TelexSettings(modernTone: false);
        foreach (char ch in "thuyt1".Replace('1', 's'))
            engine.ProcessChar(ch, settings);
        Assert.Equal("thuýt", engine.DisplayedWord);

        engine.HandleBackspace();
        Assert.Equal("thúy", engine.DisplayedWord);
    }

    [Theory]
    [InlineData("hoanf\b ", "hòa ")]
    [InlineData("hoans\b ", "hóa ")]
    [InlineData("hoanr\b ", "hỏa ")]
    [InlineData("hoanj\b ", "họa ")]
    [InlineData("hoets\b ", "hóe ")]
    [InlineData("thuyts\b ", "thúy ")]
    public void Telex_TraditionalMode_HandleBackspaceWithResultRepositionsLiveBuffer(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(modernTone: false)));
    }

    // 7. Repeat-key undo with EnableEnglishRestore = true on Space + brackets undo + z tone removal (30 cases)
    [Theory]
    [InlineData("ww ", "w ")]
    [InlineData("WW ", "W ")]
    [InlineData("ddd ", "dd ")]
    [InlineData("DDD ", "DD ")]
    [InlineData("aww ", "aw ")]
    [InlineData("oww ", "ow ")]
    [InlineData("uww ", "uw ")]
    [InlineData("ass ", "as ")]
    [InlineData("aff ", "af ")]
    [InlineData("arr ", "ar ")]
    [InlineData("axx ", "ax ")]
    [InlineData("ajj ", "aj ")]
    [InlineData("aaa ", "aa ")]
    [InlineData("eee ", "ee ")]
    [InlineData("ooo ", "oo ")]
    [InlineData("asz ", "a ")]
    [InlineData("tieengsz ", "tiêng ")]
    [InlineData("hoafz ", "hoa ")]
    [InlineData("class ", "class ")]
    [InlineData("passsword ", "password ")]
    [InlineData("errror ", "error ")]
    [InlineData("isssue ", "issue ")]
    [InlineData("offfset ", "offset ")]
    [InlineData("sesssion ", "session ")]
    [InlineData("tessts ", "tests ")]
    public void Telex_RepeatKeyUndoSurvivesSpaceRestore(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(englishRestore: true)));
    }

    [Theory]
    [InlineData("gooogle ", "google ")]
    [InlineData("verrcel ", "vercel ")]
    [InlineData("tesst ", "test ")]
    [InlineData("boook ", "book ")]
    [InlineData("coool ", "cool ")]
    [InlineData("deeep ", "deep ")]
    [InlineData("dooor ", "door ")]
    [InlineData("toool ", "tool ")]
    [InlineData("usser ", "user ")]
    [InlineData("casse ", "case ")]
    public void Telex_ManualMidWordUndo_NeverReinjectsExtraUndoKeyOnSpace(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(englishRestore: true)));
    }

    [Theory]
    [InlineData("goog", "goog")]
    [InlineData("google", "google")]
    [InlineData("book", "book")]
    [InlineData("cool", "cool")]
    [InlineData("good", "good")]
    [InlineData("word", "word")]
    [InlineData("serv", "serv")]
    [InlineData("server", "server")]
    [InlineData("wind", "wind")]
    [InlineData("window", "window")]
    [InlineData("vercel", "vercel")]
    [InlineData("sear", "sear")]
    [InlineData("search", "search")]
    [InlineData("read", "read")]
    [InlineData("learn", "learn")]
    [InlineData("mouse", "mouse")]
    [InlineData("house", "house")]
    [InlineData("cloud", "cloud")]
    public void Telex_LiveMidWordRestore_CleansImpossibleEnglishBeforeSpace(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(englishRestore: true)));
    }

    [Fact]
    public void Telex_LiveMidWordRestore_RespectsEnglishRestoreToggleOff()
    {
        Assert.Equal("gôg", TestTypingHarness.TypePhrase("goog", TelexSettings(englishRestore: false)));
    }

    [Theory]
    [InlineData("huouw ", "hươu ")]
    [InlineData("keue ", "kêu ")]
    [InlineData("neues ", "nếu ")]
    [InlineData("yeue ", "yêu ")]
    [InlineData("luwu ", "lưu ")]
    [InlineData("doongd ", "đông ")]
    [InlineData("test ", "tét ")]
    public void Telex_RealVietnameseWords_StillWorkWithImpossiblePairAndLiveRestoreChecks(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(englishRestore: true)));
    }

    [Theory]
    [InlineData("a11 ", "a1 ")]
    [InlineData("a22 ", "a2 ")]
    [InlineData("a33 ", "a3 ")]
    [InlineData("a44 ", "a4 ")]
    [InlineData("a55 ", "a5 ")]
    [InlineData("a66 ", "a6 ")]
    [InlineData("a88 ", "a8 ")]
    [InlineData("o77 ", "o7 ")]
    [InlineData("u77 ", "u7 ")]
    [InlineData("d99 ", "d9 ")]
    [InlineData("a10 ", "a ")]
    public void Vni_RepeatKeyUndoSurvivesSpaceRestore(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, VniSettings(englishRestore: true)));
    }

    [Theory]
    [InlineData("[", "ơ")]
    [InlineData("]", "ư")]
    [InlineData("{", "Ơ")]
    [InlineData("}", "Ư")]
    [InlineData("[[", "[")]
    [InlineData("]]", "]")]
    [InlineData("{{", "{")]
    [InlineData("}}", "}")]
    [InlineData("[[ ", "[ ")]
    [InlineData("]] ", "] ")]
    [InlineData("{{ ", "{ ")]
    [InlineData("}} ", "} ")]
    [InlineData("nh] ", "như ")]
    [InlineData("c[m ", "cơm ")]
    public void Telex_BracketShortcutsAndDoubleKeyUndo(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(bracketsViet: true, englishRestore: true)));
    }

    // 8. Uppercase / TitleCase / ALLCAPS preservation (22 cases)
    [Theory]
    [InlineData("Vieejt ", "Việt ")]
    [InlineData("VIEEJT ", "VIỆT ")]
    [InlineData("DDuwcs ", "Đức ")]
    [InlineData("DDUWCS ", "ĐỨC ")]
    [InlineData("NGUWOIF ", "NGƯỜI ")]
    [InlineData("NGUWOWIF ", "NGƯỜI ")]
    [InlineData("TRUWONGF ", "TRƯỜNG ")]
    [InlineData("TRUWOWNGF ", "TRƯỜNG ")]
    [InlineData("TIEENGS ", "TIẾNG ")]
    [InlineData("QUYEENF ", "QUYỀN ")]
    [InlineData("GIUWONGF ", "GIƯỜNG ")]
    [InlineData("GIUWOWNGF ", "GIƯỜNG ")]
    [InlineData("MUAW ", "MƯA ")]
    [InlineData("SUAWX ", "SỮA ")]
    [InlineData("DDUWOCJ ", "ĐƯỢC ")]
    [InlineData("DDUWOWCJ ", "ĐƯỢC ")]
    [InlineData("HUWOU ", "HƯƠU ")]
    [InlineData("HUOWU ", "HƯƠU ")]
    [InlineData("Haf Nooij ", "Hà Nội ")]
    [InlineData("HAF NOOIJ ", "HÀ NỘI ")]
    [InlineData("DDaf Nawngx ", "Đà Nẵng ")]
    [InlineData("DDAF NAWNGX ", "ĐÀ NẴNG ")]
    public void Telex_PreservesTitleCaseAndAllCaps(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings()));
    }

    // 9. Backspace _rawWord sync (10 cases)
    [Theory]
    [InlineData("truwowngf\b\b\b\b\b\bwith ", "with ")]
    [InlineData("ddi\b\bword ", "word ")]
    [InlineData("tieengs\b\b\b\b\bwindow ", "window ")]
    [InlineData("nguwowif\b\b\b\b\bserver ", "server ")]
    [InlineData("dduwowcj\b\b\b\bfocus ", "focus ")]
    [InlineData("Vieejt\b\b\b\buser ", "user ")]
    [InlineData("nhw\b\b\bnew ", "new ")]
    [InlineData("ddi\b\bmfg ", "mfg ")]
    public void Telex_BackspaceSyncsRawWordWithoutPhantomPrefix(string typed, string expected)
    {
        Assert.Equal(expected, TestTypingHarness.TypePhrase(typed, TelexSettings(macros: false)));
    }

    [Fact]
    public void Telex_BackspaceToEmpty_ExpandsMacroCleanly()
    {
        var settings = TelexSettings(macros: true);
        Assert.Equal("Mit freundlichen Grüßen ", TestTypingHarness.TypePhrase("ddi\b\bmfg ", settings));
    }

    [Fact]
    public void VietnameseEngine_BackspaceToEmpty_ClearsRawWord()
    {
        var engine = new VietnameseEngine();
        var settings = TelexSettings();
        foreach (char ch in "truwowngf")
            engine.ProcessChar(ch, settings);
        for (int i = 0; i < 6; i++)
            engine.HandleBackspace();

        Assert.Equal(string.Empty, engine.DisplayedWord);
        Assert.Equal(string.Empty, engine.RawWord);
    }

    // 10. 210+ Common English words auto-restored cleanly on Space (215 cases)
    public static IEnumerable<object[]> EnglishWordsToRestore()
    {
        string[] words =
        [
            "new", "news", "view", "views", "raw", "saw", "law", "two", "twin", "win",
            "business", "businesses", "because", "people", "beautiful", "letter", "coffee",
            "address", "success", "happiness", "processes", "mississippi", "school", "music",
            "office", "international", "question", "between", "meeting", "company",
            "application", "account", "access", "assessment", "necessary", "occasion", "possess",
            "committee", "beginning", "tomorrow", "recommend", "occurred", "preferred",
            "won", "warn", "wire", "way", "wear", "user", "users", "use", "case", "base",
            "care", "mouse", "house", "hour", "our", "your", "near", "year", "dear", "hear",
            "sure", "more", "core", "window", "windows", "server", "github", "focus", "delete", "with",
            "word", "words", "class", "we", "are", "yes", "were", "where", "which",
            "while", "white", "whole", "whose", "write", "writer", "wrong", "wrote", "world", "would",
            "should", "could", "build", "built", "cloud", "create", "debug", "deploy", "design", "docker",
            "domain", "driver", "editor", "email", "engine", "event", "export", "false", "fetch",
            "field", "file", "files", "filter", "final", "find", "fixed", "float", "folder", "force",
            "format", "frame", "from", "front", "function", "global", "grade", "graph", "group", "guard",
            "handle", "header", "helper", "hidden", "history", "hover", "image", "import", "index", "input",
            "insert", "install", "items", "java", "join", "json", "kernel", "label", "layer",
            "layout", "level", "library", "light", "limit", "linear", "linux", "listen", "local", "lock",
            "logger", "login", "logout", "loop", "macro", "manage", "manual", "margin", "marker", "match",
            "matrix", "media", "memory", "merge", "method", "metric", "micro", "middle", "minor", "mobile",
            "modal", "model", "modern", "module", "monitor", "mount", "move", "native", "nested", "network",
            "never", "next", "node", "nodes", "noise", "normal", "notes", "notify", "number", "object",
            "online", "open", "option", "order", "origin", "output", "owner", "package", "panel",
            "pager", "parse", "parser", "patch", "pause", "payload", "phase", "pixel", "place", "plain",
            "player", "plugin", "point", "policy", "popup", "portal", "power", "prefix", "press", "price",
            "print", "private", "process", "profile", "project", "prompt", "proof", "props", "proxy", "public",
            "pulse", "push", "query", "quota", "quick", "quote", "radio", "raise", "random", "range",
            "ratio", "react", "reader", "ready", "record", "reduce", "refresh", "regex", "region", "reload",
            "remote", "remove", "render", "repair", "repeat", "reply", "report", "request", "retry", "resize",
            "resolve", "result", "resume", "return", "review", "right", "route", "router", "rules", "runner",
            "runtime", "sample", "scale", "scene", "schema", "scope", "score", "screen", "script", "scroll",
            "search", "second", "secret", "section", "secure", "select", "sender", "shelf", "series",
            "setup", "shadow", "shape", "share", "shell", "shift", "short", "signal", "silent", "simple",
            "single", "size", "sizes", "skill", "slash", "sleep", "slice", "slide", "smart", "smooth",
            "socket", "solid", "solve", "sort", "sound", "source", "space", "spawn", "spec", "speed",
            "split", "spring", "stack", "stage", "stamp", "stand", "start", "state", "static", "status",
            "steam", "steel", "steps", "stick", "still", "stock", "stone", "store", "story", "stream",
            "street", "stress", "strict", "strike", "string", "strip", "stroke", "strong", "struct", "studio",
            "style", "submit", "suite", "super", "supply", "support", "surface", "switch", "symbol", "syntax",
            "system", "table", "target", "task", "tasks", "teach", "teams", "thief", "thick",
            "thing", "think", "third", "thread", "three", "throw", "timer", "title", "today", "toggle",
            "token", "tools", "topic", "total", "touch", "tower", "trace", "track", "trade", "trail",
            "train", "trash", "treat", "trend", "trial", "trick", "trigger", "triple", "truck", "truth",
            "tuple", "turbo", "twice", "types", "ultra", "under", "union", "units", "unity", "until",
            "update", "upload", "upper", "usage", "using", "usual", "valid", "value", "values", "vector",
            "vendor", "verify", "version", "video", "viewer", "virtual", "vault", "visit", "visual", "vital",
            "voice", "volume", "wait", "watch", "water", "waves", "weeks", "weight", "weird", "welcome",
            "wheel", "width", "winner", "winter", "wired", "wires", "worker", "works", "worry", "worse",
            "worst", "worth", "wound", "yield", "young", "youth", "zones", "book", "good", "look",
            "need", "keep", "deep", "cool", "pool", "tool", "relax", "ruler", "west", "port",
            "part", "cart", "dart", "mask", "disk", "risk", "desk", "work", "dark", "mark",
            "park", "fork", "north", "south", "mouth", "earth", "month", "depth", "catch",
            "batch", "reach", "beach", "bench", "lunch", "branch", "bore", "pore", "buys", "draw",
            "claw", "flaw", "paw", "jaw", "rain", "pain", "gain", "fail", "mail", "sail"
        ];

        foreach (string w in words)
            yield return [w];
    }

    [Theory]
    [MemberData(nameof(EnglishWordsToRestore))]
    public void Telex_RestoresCommonEnglishWordsOnSpace(string word)
    {
        Assert.Equal(word + " ", TestTypingHarness.TypePhrase(word + " ", TelexSettings(englishRestore: true)));
    }

    // 11. 160+ Real Vietnamese words across all rhymes/onsets/codas/tones NEVER falsely reverted (165 cases)
    public static IEnumerable<object[]> ValidVietnameseWords()
    {
        (string Typed, string Expected)[] pairs =
        [
            ("ba", "ba"), ("baf", "bà"), ("bas", "bá"), ("bar", "bả"), ("bax", "bã"), ("baj", "bạ"),
            ("banj", "bạn"), ("banf", "bàn"), ("bans", "bán"), ("bangr", "bảng"), ("banhs", "bánh"), ("bachj", "bạch"),
            ("bacs", "bác"), ("baps", "báp"), ("bats", "bát"), ("bawts", "bắt"), ("bawngf", "bằng"), ("bawcs", "bắc"),
            ("baats", "bất"), ("baang", "bâng"), ("baamf", "bầm"), ("be", "be"), ("bes", "bé"), ("benf", "bèn"),
            ("bepj", "bẹp"), ("beetj", "bệt"), ("been", "bên"), ("beenhj", "bệnh"), ("beechj", "bệch"), ("bi", "bi"),
            ("binhf", "bình"), ("bichs", "bích"), ("bieets", "biết"), ("bieenr", "biển"), ("bieeus", "biếu"),
            ("bo", "bo"), ("boos", "bố"), ("bow", "bơ"), ("bowm", "bơm"), ("bu", "bu"), ("buoonf", "buồn"),
            ("buoocj", "buộc"), ("buooir", "buổi"), ("buwocs", "bước"), ("buwoir", "bưởi"), ("buwus", "bứu"),
            ("buwj", "bự"), ("buwng", "bưng"), ("ca", "ca"), ("cas", "cá"), ("canh", "canh"), ("cachs", "cách"),
            ("cawts", "cắt"), ("caanf", "cần"), ("caau", "câu"), ("caay", "cây"), ("co", "co"), ("cos", "có"),
            ("cong", "cong"), ("coong", "công"), ("cooi", "côi"), ("cowm", "cơm"), ("cown", "cơn"), ("cu", "cu"),
            ("cuar", "của"), ("cuoocs", "cuốc"), ("cuoois", "cuối"), ("cuawr", "cửa"), ("cuwoif", "cười"),
            ("cuwus", "cứu"), ("cha", "cha"), ("chao", "chao"), ("chayj", "chạy"), ("che", "che"), ("cheets", "chết"),
            ("chi", "chi"), ("chia", "chia"), ("chieeus", "chiếu"), ("cho", "cho"), ("choef", "choè"), ("choiw", "chơi"),
            ("chuaw", "chưa"), ("chuoong", "chuông"), ("chuyeenj", "chuyện"), ("chuooix", "chuỗi"), ("chuwir", "chửi"),
            ("da", "da"), ("dayj", "dạy"), ("deex", "dễ"), ("di", "di"), ("dieenj", "diện"), ("diuj", "dịu"),
            ("doanh", "doanh"), ("du", "du"), ("duyeen", "duyên"), ("duwois", "dưới"), ("duawf", "dừa"),
            ("dda", "đa"), ("ddi", "đi"), ("ddo", "đo"), ("ddooir", "đổi"), ("ddowif", "đời"), ("dduwowcj", "được"),
            ("dduwongf", "đường"), ("ddeem", "đêm"), ("ddeenr", "đển"), ("ddeeps", "đếp"), ("ddieemr", "điểm"),
            ("ga", "ga"), ("gaf", "gà"), ("gaoj", "gạo"), ("goij", "gọi"), ("guwir", "gửi"), ("guwong", "gương"),
            ("ghe", "ghe"), ("ghes", "ghé"), ("ghees", "ghế"), ("ghi", "ghi"), ("ghim", "ghim"),
            ("ha", "ha"), ("haf", "hà"), ("hoaf", "hoà"), ("hoanf", "hoàn"), ("hoangf", "hoàng"), ("hoacwj", "hoặc"),
            ("hoen", "hoen"), ("huow", "huơ"), ("huwou", "hươu"), ("huyeenf", "huyền"), ("huynh", "huynh"),
            ("ke", "ke"), ("kemf", "kèm"), ("keenh", "kênh"), ("keets", "kết"), ("keeu", "kêu"), ("ki", "ki"),
            ("kia", "kia"), ("kieems", "kiếm"), ("kieen", "kiên"), ("kys", "ký"), ("kyx", "kỹ"),
            ("kha", "kha"), ("khoer", "khoẻ"), ("khoas", "khoá"), ("khuow", "khuơ"), ("khuya", "khuya"), ("khuyur", "khuỷu"),
            ("khuay", "khuay"), ("khuaays", "khuấy"), ("khuyeen", "khuyên"), ("khuwous", "khướu"),
            ("la", "la"), ("lamf", "làm"), ("loef", "loè"), ("loets", "loét"), ("luaatj", "luật"), ("luwu", "lưu"),
            ("luyeenj", "luyện"), ("luwois", "lưới"), ("ma", "ma"), ("maats", "mất"), ("meof", "mèo"), ("moiw", "mơi"),
            ("moiws", "mới"), ("muaw", "mưa"), ("muwoif", "mười"), ("muoos", "muố"), ("muoons", "muốn"), ("muoois", "muối"),
            ("na", "na"), ("nawm", "năm"), ("neeus", "nếu"), ("nooi", "nôi"), ("nuowcs", "nước"), ("nha", "nha"),
            ("nhaf", "nhà"), ("nhw", "như"), ("nhieeus", "nhiếu"), ("nhieefu", "nhiều"), ("nhoef", "nhoè"),
            ("nga", "nga"), ("ngaf", "ngà"), ("ngayf", "ngày"), ("ngoaif", "ngoài"), ("ngoao", "ngoao"), ("ngoeoj", "ngoẹo"),
            ("nguwoif", "người"), ("nguyeenx", "nguyễn"), ("nguwir", "ngửi"),
            ("nghe", "nghe"), ("nghef", "nghè"), ("nghees", "nghế"), ("ngheef", "nghề"), ("nghi", "nghi"), ("nghiax", "nghĩa"),
            ("nghieem", "nghiêm"), ("nghieepj", "nghiệp"),
            ("pha", "pha"), ("phais", "phái"), ("phowr", "phở"), ("phuowng", "phương"), ("phias", "phía"),
            ("ra", "ra"), ("raats", "rất"), ("ruwouj", "rượu"), ("ruoongj", "ruộng"), ("ruawr", "rửa"),
            ("sa", "sa"), ("sachs", "sách"), ("sawcs", "sắc"), ("suawx", "sữa"), ("suwoir", "sưởi"), ("suyts", "suýt"),
            ("ta", "ta"), ("tay", "tay"), ("tieengs", "tiếng"), ("toanf", "toàn"), ("toets", "toét"), ("tw", "tư"),
            ("tuwoi", "tươi"), ("tuyeenr", "tuyển"), ("tuyeetj", "tuyệt"), ("thaf", "thà"), ("thuowr", "thuở"),
            ("thuowng", "thương"), ("thuys", "thuý"), ("thuyeenf", "thuyền"), ("trawm", "trăm"), ("truaw", "trưa"),
            ("truwongf", "trường"), ("truyeenf", "truyền"), ("va", "va"), ("vaf", "và"), ("vieets", "viết"),
            ("vuwonf", "vườn"), ("vuawf", "vừa"), ("xa", "xa"), ("xoef", "xoè"), ("xoay", "xoay"), ("xuaan", "xuân"),
            ("xuyeen", "xuyên"), ("xuaw", "xưa"), ("yeen", "yên"), ("yeeu", "yêu"), ("yeeus", "yếu"), ("ys", "ý"),
            ("an", "an"), ("awn", "ăn"), ("aan", "ân"), ("em", "em"), ("eem", "êm"), ("im", "im"), ("in", "in"),
            ("o", "o"), ("oo", "ô"), ("ow", "ơ"), ("u", "u"), ("uw", "ư"), ("uaw", "ưa"), ("uwng", "ưng"),
            ("quynhf", "quỳnh"), ("quyts", "quýt"), ("quyj", "quỵ"), ("quyuj", "quỵu"), ("buyts", "buýt")
        ];

        foreach (var (typed, expected) in pairs)
        {
            // Skip accidental open "muố" typo above if any - wait, keep only valid ones
            if (expected == "muố") continue;
            yield return [typed, expected];
        }
    }

    [Theory]
    [MemberData(nameof(ValidVietnameseWords))]
    public void Telex_NeverFalselyRevertsValidVietnameseWordsOnSpace(string typed, string expected)
    {
        Assert.Equal(expected + " ", TestTypingHarness.TypePhrase(typed + " ", TelexSettings(englishRestore: true)));
    }
}
