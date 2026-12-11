namespace GLMSwitchApp;

internal static class ClaudePaths
{
    public static string DirectoryPath => Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } path
        ? Path.GetFullPath(path) : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
    public static string Settings => Path.Combine(DirectoryPath, "settings.json");
    public static string Projects => Path.Combine(DirectoryPath, "projects");
    public static string AppData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GLM Switch");
}

internal sealed record ModelInfo(string Id, string Purpose, decimal InputRate, decimal CacheRate, decimal OutputRate)
{
    // Coding Plan catalog verified on 2026-12-11. Never infer plan access from the Standard API catalog.
    public static readonly ModelInfo[] Catalog =
    [
        new("glm-5.3-flash", "Экономия и быстрые задачи", 2.3m, .56m, 8m),
        new("glm-5.4", "Сложные задачи", 4.6m, 1.1m, 16m),
        new("glm-5.3", "Предыдущая основная модель", 6.9m, 1.7m, 24m)
    ];
    public static ModelInfo Get(string id) => Catalog.FirstOrDefault(m => m.Id == id)
        ?? throw new InvalidOperationException("Модель не входит в каталог Coding Plan. FlashX и Legal не поддерживаются.");
    public static string StripSuffix(string id) => id.EndsWith("[1m]", StringComparison.OrdinalIgnoreCase) ? id[..^4] : id;
    public decimal Estimate(long input, long cached, long output, DateTimeOffset timestamp)
    {
        var singapore = timestamp.ToOffset(TimeSpan.FromHours(8));
        var peak = singapore.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday && singapore.Hour is >= 14 and < 18;
        var promo = Id == "glm-5.3-flash" && singapore.Date >= new DateTime(2026, 11, 24) && singapore.Date < new DateTime(2026, 12, 25);
        return (input * InputRate + cached * CacheRate + output * OutputRate) / 10000m * (peak ? 1m : .5m) * (promo ? .5m : 1m);
    }
}

internal sealed record ModelProfile(string Name, string Sonnet, string Opus, string Haiku, string Subagent,
    bool ForceSubagents, string Effort, int ContextTokens, int CompactTokens)
{
    public static ModelProfile Recommended => new("Проектная работа", "glm-5.4", "glm-5.4", "glm-5.3-flash", "glm-5.3-flash", false, "high", 400000, 200000);
    public static ModelProfile Everyday => new("Экономный", "glm-5.3-flash", "glm-5.3-flash", "glm-5.3-flash", "glm-5.3-flash", true, "high", 200000, 150000);
    public static ModelProfile Complex => new("Сложная задача", "glm-5.4", "glm-5.4", "glm-5.3-flash", "glm-5.3-flash", false, "max", 400000, 200000);
    public static ModelProfile Large => new("Большой контекст", "glm-5.4", "glm-5.4", "glm-5.3-flash", "glm-5.3-flash", false, "max", 1000000, 1000000);
    public static ModelProfile[] Presets => [Recommended, Everyday, Complex, Large];
    public void Validate(bool requireAvailability = true)
    {
        var ids = new[] { Sonnet, Opus, Haiku }.Concat(Subagent == "inherit" ? [] : new[] { Subagent });
        foreach (var id in ids)
        {
            if (string.IsNullOrWhiteSpace(id) || !System.Text.RegularExpressions.Regex.IsMatch(id, @"^glm-\d+(?:\.\d+)*(?:-[a-z][a-z0-9]*)*$")) throw new InvalidOperationException("Выберите модель.");
            if (requireAvailability) ModelCatalog.ValidateChoice(id);
            if (requireAvailability && ContextTokens > 200000 && !ModelInfo.Catalog.Any(m => m.Id == id)) throw new InvalidOperationException("Для новой модели большой контекст ещё не подтверждён. Выберите 200K и проверьте API.");
        }
        if (ForceSubagents && Subagent == "inherit") throw new InvalidOperationException("Выберите конкретную модель субагентов.");
        if (Effort is not ("low" or "high" or "max")) throw new InvalidOperationException("Выберите low, high или max.");
        if (ContextTokens is not (200000 or 400000 or 1000000) || CompactTokens < 100000 || CompactTokens > ContextTokens)
            throw new InvalidOperationException("Окно сжатия должно быть от 100 000 токенов до размера контекста.");
    }
    public string ModelId(string id) => ContextTokens == 1000000 ? id + "[1m]" : id;
    public Dictionary<string, string> EnvironmentValues(string key) => new()
    {
        ["ANTHROPIC_AUTH_TOKEN"] = key,
        ["ANTHROPIC_API_KEY"] = "",
        ["ANTHROPIC_BASE_URL"] = SettingsSwitcher.BaseUrl,
        ["ANTHROPIC_MODEL"] = "sonnet",
        ["ANTHROPIC_SMALL_FAST_MODEL"] = ModelId(Haiku),
        ["ANTHROPIC_DEFAULT_SONNET_MODEL"] = ModelId(Sonnet),
        ["ANTHROPIC_DEFAULT_OPUS_MODEL"] = ModelId(Opus),
        ["ANTHROPIC_DEFAULT_HAIKU_MODEL"] = ModelId(Haiku),
        ["CLAUDE_CODE_SUBAGENT_MODEL"] = Subagent == "inherit" ? "inherit" : ModelId(Subagent),
        ["CLAUDE_CODE_SUBAGENT_MODEL_FORCE"] = ForceSubagents ? "1" : "0",
        ["CLAUDE_CODE_SUBAGENT_EFFORT"] = Effort,
        ["CLAUDE_CODE_EFFORT_LEVEL"] = Effort,
        ["CLAUDE_CODE_MAX_CONTEXT_TOKENS"] = ContextTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["CLAUDE_CODE_DISABLE_1M_CONTEXT"] = ContextTokens == 200000 ? "1" : "0",
        ["CLAUDE_CODE_AUTO_COMPACT_WINDOW"] = CompactTokens.ToString(System.Globalization.CultureInfo.InvariantCulture),
        ["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"] = "1",
        ["API_TIMEOUT_MS"] = "300000"
    };
    public string Describe() => $"{Name}\r\nSonnet → {Sonnet}\r\nOpus → {Opus}\r\nHaiku → {Haiku}\r\nСубагенты → {Subagent} ({(ForceSubagents ? "принудительно" : "по умолчанию; явный выбор агента имеет приоритет")})\r\nReasoning: {Effort}\r\nКонтекст: {ContextTokens:N0}; окно автосжатия: {CompactTokens:N0}\r\nМодели закреплены; автоматического обновления нет.";
}
