using System.Globalization;
using System.Text.Json;

namespace GLMSwitchApp;

internal static class UiText
{
    private static readonly Dictionary<string, string> English = ReadEnglish();
    private static readonly KeyValuePair<string, string>[] Replacements = English.OrderByDescending(p => p.Key.Length).ToArray();
    public static string Language { get; private set; } = LoadLanguage();
    private static string LoadLanguage()
    {
        try
        {
            var file = Path.Combine(ClaudePaths.AppData, "preferences.json");
            if (File.Exists(file) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))?.GetValueOrDefault("language") == "en") return "en";
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return "ru";
    }
    private static Dictionary<string, string> ReadEnglish()
    {
        using var stream = typeof(UiText).Assembly.GetManifestResourceStream("GLMSwitchApp.Strings.en.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
    public static void Use(string language)
    {
        Language = language == "en" ? "en" : "ru";
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(Language == "en" ? "en-US" : "ru-RU");
    }
    public static void Save(string language)
    {
        SettingsSwitcher.AtomicWrite(Path.Combine(ClaudePaths.AppData, "preferences.json"), JsonSerializer.Serialize(new { language }));
        Use(language);
    }
    public static string T(string text)
    {
        if (Language != "en") return text;
        if (English.TryGetValue(text, out var exact)) return exact;
        foreach (var pair in Replacements) text = text.Replace(pair.Key, pair.Value, StringComparison.Ordinal);
        return text;
    }
}

internal sealed class SwitchApplicationContext : ApplicationContext
{
    public SwitchApplicationContext() { UiText.Use(UiText.Language); Open(null); }
    private void Open(MainForm? previous)
    {
        var next = new MainForm(previous?.CaptureDraft());
        next.LanguageRequested += language =>
        {
            try { UiText.Save(language); Open(next); }
            catch (Exception) { MessageBox.Show(UiText.T("Не удалось сохранить язык. Проверьте доступ к папке приложения."), "GLM Switch"); }
        };
        MainForm = next;
        previous?.Close();
        next.Show();
    }
}
