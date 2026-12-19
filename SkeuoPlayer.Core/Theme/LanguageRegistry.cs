using System.Collections.Generic;
using System.Linq;
using SkeuoPlayer.Core.Model;

namespace SkeuoPlayer.Core.Theme;

public sealed class LanguageEntry
{
    public string Code { get; }
    public string NativeName { get; }
    public AppLanguage Fallback { get; }

    public LanguageEntry(string code, string nativeName, AppLanguage fallback)
    {
        Code = code;
        NativeName = nativeName;
        Fallback = fallback;
    }
}

public static class LanguageRegistry
{
    public const string SystemCode = "system";

    private static readonly List<LanguageEntry> _all = new()
    {
        new("ko", "한국어", AppLanguage.EnUs),
        new("zh-TW", "繁體中文", AppLanguage.ZhCn),
        new("zh-CN", "简体中文", AppLanguage.ZhCn),
        new("cs", "Čeština", AppLanguage.EnUs),
        new("da", "Dansk", AppLanguage.EnUs),
        new("de", "Deutsch", AppLanguage.EnUs),
        new("et", "Eesti", AppLanguage.EnUs),
        new("en", "English", AppLanguage.EnUs),
        new("es", "Español", AppLanguage.EnUs),
        new("fr", "Français", AppLanguage.EnUs),
        new("hr", "Hrvatski", AppLanguage.EnUs),
        new("it", "Italiano", AppLanguage.EnUs),
        new("lv", "Latviešu", AppLanguage.EnUs),
        new("lt", "Lietuvių", AppLanguage.EnUs),
        new("hu", "Magyar", AppLanguage.EnUs),
        new("ms", "Melayu", AppLanguage.EnUs),
        new("nl", "Nederlands", AppLanguage.EnUs),
        new("no", "Norsk bokmål", AppLanguage.EnUs),
        new("pl", "Polski", AppLanguage.EnUs),
        new("pt", "Português", AppLanguage.EnUs),
        new("ro", "Română", AppLanguage.EnUs),
        new("sk", "Slovenčina", AppLanguage.EnUs),
        new("sl", "Slovenščina", AppLanguage.EnUs),
        new("fi", "Suomi", AppLanguage.EnUs),
        new("sv", "Svenska", AppLanguage.EnUs),
        new("vi", "Tiếng Việt", AppLanguage.EnUs),
        new("tr", "Türkçe", AppLanguage.EnUs),
        new("el", "Ελληνικά", AppLanguage.EnUs),
        new("bg", "Български", AppLanguage.EnUs),
        new("kk", "Қазақ тілі", AppLanguage.EnUs),
        new("ru", "Русский", AppLanguage.EnUs),
        new("ja", "日本語", AppLanguage.JaJp),
    };

    public static IReadOnlyList<LanguageEntry> All => _all;

    public static LanguageEntry Find(string code) =>
        string.IsNullOrWhiteSpace(code) ? null! : _all.FirstOrDefault(e => e.Code == code);

    public static AppLanguage FallbackOf(string code) => Find(code)?.Fallback ?? AppLanguage.EnUs;

    public static string Detect(string localeTag)
    {
        if (string.IsNullOrWhiteSpace(localeTag)) return "en";
        string tag = localeTag.Replace('_', '-').Trim().ToLowerInvariant();
        var exact = _all.FirstOrDefault(e => e.Code.ToLowerInvariant() == tag);
        if (exact != null) return exact.Code;

        string lang = tag.Split('-')[0];
        var prefix = _all.FirstOrDefault(e => e.Code.Split('-')[0] == lang);
        return prefix?.Code ?? "en";
    }
}
