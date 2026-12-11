using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GLMSwitchApp;

internal sealed record SwitchStatus(string Mode, int SavedKeyCount, string SettingsPath, string? ActiveKey,
    Dictionary<string, string?> Configuration, string[] Warnings);

internal sealed class SettingsSwitcher
{
    public const string BaseUrl = "https://api.z.ai/api/anthropic";
    private readonly string _settingsPath;
    private readonly string _appDataDirectory;
    private string StatePath => Path.Combine(_appDataDirectory, "active-state.dat");
    private string KeysPath => Path.Combine(_appDataDirectory, "glm-keys.dat");
    private string ProfilesPath => Path.Combine(_appDataDirectory, "model-profiles.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    internal static readonly string[] ManagedKeys = ModelProfile.Everyday.EnvironmentValues("").Keys.ToArray();
    internal static readonly string[] LegacyManaged = ["ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL", "ANTHROPIC_DEFAULT_HAIKU_MODEL", "ANTHROPIC_DEFAULT_SONNET_MODEL", "ANTHROPIC_DEFAULT_OPUS_MODEL", "CLAUDE_CODE_AUTO_COMPACT_WINDOW", "CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC", "API_TIMEOUT_MS"];
    public SettingsSwitcher(string? settingsPath = null, string? appDataDirectory = null)
    {
        _settingsPath = settingsPath ?? ClaudePaths.Settings;
        _appDataDirectory = appDataDirectory ?? ClaudePaths.AppData;
    }
    private static JsonObject Parse(string text) => JsonNode.Parse(text) as JsonObject
        ?? throw new InvalidOperationException("Корень settings.json должен быть JSON-объектом.");
    private string ReadText() => File.Exists(_settingsPath) ? File.ReadAllText(_settingsPath) : "{}";
    private static JsonObject? Env(JsonObject settings) => settings["env"] switch
    {
        null => null,
        JsonObject obj => obj,
        _ => throw new InvalidOperationException("Поле env должно быть объектом; настройки не изменены.")
    };
    private FileStream Lock()
    {
        Directory.CreateDirectory(_appDataDirectory);
        try { return new FileStream(Path.Combine(_appDataDirectory, "operation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new InvalidOperationException("Другая копия GLM Switch изменяет настройки. Повторите действие."); }
    }
    public List<string> GetKeyNames() => LoadKeys().Select(k => k.Name).Order(StringComparer.OrdinalIgnoreCase).ToList();
    public string? GetActiveKeyName()
    {
        var token = Env(Parse(ReadText()))?["ANTHROPIC_AUTH_TOKEN"]?.GetValue<string>();
        return LoadKeys().FirstOrDefault(k => k.Key == token)?.Name;
    }
    public string GetApiKey(string? name) => LoadKeys().FirstOrDefault(k => string.Equals(k.Name, name ?? GetActiveKeyName(), StringComparison.OrdinalIgnoreCase))?.Key
        ?? throw new InvalidOperationException("Выберите сохранённый ключ Personal Coding Plan.");
    public void SaveKey(string? name, string? key)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 64) throw new InvalidOperationException("Укажите имя ключа от 1 до 64 символов.");
        if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsControl)) throw new InvalidOperationException("Введите корректный API-ключ.");
        using var gate = Lock();
        var keys = LoadKeys();
        keys.RemoveAll(k => string.Equals(k.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
        keys.Add(new(name.Trim(), key.Trim()));
        SaveEncrypted(KeysPath, JsonSerializer.Serialize(keys));
    }
    public void RemoveKey(string name)
    {
        using var gate = Lock();
        var keys = LoadKeys();
        keys.RemoveAll(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));
        SaveEncrypted(KeysPath, JsonSerializer.Serialize(keys));
    }
    private List<SavedKey> LoadKeys()
    {
        if (File.Exists(KeysPath)) return JsonSerializer.Deserialize<List<SavedKey>>(LoadEncrypted(KeysPath)) ?? [];
        var legacy = Path.Combine(_appDataDirectory, "glm-key.dat");
        return File.Exists(legacy) ? [new("Ключ 1", LoadEncrypted(legacy))] : [];
    }
    public ModelProfile LoadProfile(string? keyName = null) => ReadProfiles().GetValueOrDefault(keyName ?? GetActiveKeyName() ?? "") ?? ModelProfile.Recommended;
    private Dictionary<string, ModelProfile> ReadProfiles() => new(File.Exists(ProfilesPath)
        ? JsonSerializer.Deserialize<Dictionary<string, ModelProfile>>(File.ReadAllText(ProfilesPath)) ?? new() : new(), StringComparer.OrdinalIgnoreCase);
    public void SaveProfile(string keyName, ModelProfile profile)
    {
        profile.Validate();
        using var gate = Lock();
        var profiles = ReadProfiles(); profiles[keyName] = profile;
        AtomicWrite(ProfilesPath, JsonSerializer.Serialize(profiles, JsonOptions));
    }
    public SwitchStatus GetStatus()
    {
        var settings = Parse(ReadText()); var env = Env(settings);
        var url = env?["ANTHROPIC_BASE_URL"]?.GetValue<string>();
        var mode = IsZai(url) ? "GLM (записано в настройках)" : string.IsNullOrEmpty(url) || url.TrimEnd('/') == "https://api.anthropic.com" ? "Claude" : "Другой провайдер";
        var config = ManagedKeys.Where(k => k is not ("ANTHROPIC_AUTH_TOKEN" or "ANTHROPIC_API_KEY"))
            .ToDictionary(k => k, k => env?[k]?.ToString());
        var warnings = new List<string>();
        if (IsZai(url))
        {
            foreach (var k in new[] { "ANTHROPIC_DEFAULT_HAIKU_MODEL", "ANTHROPIC_DEFAULT_SONNET_MODEL", "ANTHROPIC_DEFAULT_OPUS_MODEL" })
                if (config[k] is not { Length: > 0 } id || !ModelInfo.Catalog.Any(m => m.Id == ModelInfo.StripSuffix(id))) warnings.Add($"{k}: модель не входит в каталог Coding Plan.");
            if (config["CLAUDE_CODE_AUTO_COMPACT_WINDOW"] == "1000000") warnings.Add("Окно 1M повышает расход длинных сессий.");
            if (config["CLAUDE_CODE_EFFORT_LEVEL"] is null && settings["effortLevel"]?.ToString() is "xhigh" or "max") warnings.Add("Сохранён высокий reasoning; переключатель 0.2 его не контролировал.");
        }
        if (File.Exists(Path.Combine(ClaudePaths.DirectoryPath, "managed-settings.json"))) warnings.Add("Есть managed-settings.json: политика организации может переопределять профиль.");
        warnings.Add("Работающий чат не проверен. Начните новый чат и проверьте /status. Настройки проекта и параметры запуска могут иметь приоритет.");
        return new(mode, GetKeyNames().Count, _settingsPath, GetActiveKeyName(), config, warnings.ToArray());
    }
    private static bool IsZai(string? url) => string.Equals(url?.TrimEnd('/'), BaseUrl, StringComparison.OrdinalIgnoreCase);
    public string Preview(ModelProfile profile)
    {
        profile.Validate();
        var env = Env(Parse(ReadText())); var changes = new StringBuilder(profile.Describe());
        changes.AppendLine().AppendLine().AppendLine("Изменения settings.json:");
        foreach (var (key, value) in profile.EnvironmentValues(""))
        {
            if (key is "ANTHROPIC_AUTH_TOKEN" or "ANTHROPIC_API_KEY") { changes.AppendLine($"{key}: [скрыто]"); continue; }
            changes.AppendLine($"{key}: {env?[key]?.ToString() ?? "(нет)"} → {value}");
        }
        changes.AppendLine("Остальные настройки сохраняются. Резервная копия создаётся перед изменением.");
        changes.AppendLine("Выбор /model в Claude Code: " + string.Join(", ", ModelCatalog.Current.Models));
        return changes.ToString();
    }
    public string SwitchToGlm(string? selectedName, string? newKeyName, string? newKey, ModelProfile profile)
    {
        profile.Validate();
        if (!string.IsNullOrWhiteSpace(newKey)) { SaveKey(newKeyName, newKey); selectedName = newKeyName?.Trim(); }
        if (string.IsNullOrWhiteSpace(selectedName)) throw new InvalidOperationException("Выберите ключ или сохраните новый.");
        var apiKey = GetApiKey(selectedName);
        SaveProfile(selectedName, profile);
        using var gate = Lock();
        var originalText = ReadText(); var settings = Parse(originalText); var env = Env(settings);
        SwitchState state;
        if (File.Exists(StatePath))
        {
            state = JsonSerializer.Deserialize<SwitchState>(LoadEncrypted(StatePath)) ?? throw new InvalidOperationException("Не удалось прочитать состояние восстановления.");
            CheckStatePath(state);
            // v0.2 snapshots only eight fields. Capture newly owned fields before touching them.
            foreach (var k in ManagedKeys.Except(state.ManagedKeys ?? LegacyManaged))
                if (env?.ContainsKey(k) == true) state.OriginalValues[k] = env[k]?.ToJsonString() ?? "null";
            state = state with { ManagedKeys = ManagedKeys, SettingsPath = Path.GetFullPath(_settingsPath) };
        }
        else
        {
            if (IsZai(env?["ANTHROPIC_BASE_URL"]?.GetValue<string>())) throw new InvalidOperationException("GLM настроен вне переключателя; нет исходного состояния для возврата. Настройки не изменены.");
            state = new(settings.ContainsKey("env"), settings.ContainsKey("env") && env is null,
                ManagedKeys.Where(k => env?.ContainsKey(k) == true).ToDictionary(k => k, k => env![k]?.ToJsonString() ?? "null"), ManagedKeys, Path.GetFullPath(_settingsPath));
        }
        if (env is null) settings["env"] = env = new JsonObject();
        // Own only this top-level picker field and preserve its previous value, including v0.2 migration.
        if (state.HadModelPicker is null) state = state with
        {
            HadModelPicker = settings.ContainsKey("modelPicker"),
            OriginalModelPicker = settings["modelPicker"]?.ToJsonString() ?? "null"
        };
        foreach (var (k, v) in profile.EnvironmentValues(apiKey)) env[k] = v;
        settings["modelPicker"] = BuildModelPicker(profile);
        EnsureUnchanged(originalText); Backup();
        SaveEncrypted(StatePath, JsonSerializer.Serialize(state));
        WriteSettings(settings, originalText);
        return "Профиль записан: " + profile.Name + ". Начните новый чат Claude Code и проверьте /status.";
    }
    public string SwitchToClaude()
    {
        using var gate = Lock();
        if (!File.Exists(StatePath)) throw new InvalidOperationException("Нет сохранённого состояния восстановления. Настройки не изменены.");
        var state = JsonSerializer.Deserialize<SwitchState>(LoadEncrypted(StatePath)) ?? throw new InvalidOperationException("Повреждено состояние восстановления.");
        CheckStatePath(state);
        var text = ReadText(); var settings = Parse(text); var env = Env(settings) ?? new JsonObject();
        foreach (var key in state.ManagedKeys ?? LegacyManaged)
        {
            if (state.OriginalValues.TryGetValue(key, out var value)) env[key] = JsonNode.Parse(value);
            else env.Remove(key);
        }
        if (env.Count > 0 || state.HadEnvProperty && !state.OriginalEnvWasNull) settings["env"] = env.DeepClone();
        else if (state.OriginalEnvWasNull) settings["env"] = null;
        else settings.Remove("env");
        if (state.HadModelPicker == true) settings["modelPicker"] = JsonNode.Parse(state.OriginalModelPicker ?? "null");
        else if (state.HadModelPicker == false) settings.Remove("modelPicker");
        EnsureUnchanged(text); Backup(); WriteSettings(settings, text); File.Delete(StatePath);
        return "Исходные настройки восстановлены. Начните новый чат Claude Code.";
    }
    private void EnsureUnchanged(string expected)
    {
        if (ReadText() != expected) throw new InvalidOperationException("settings.json изменён другим приложением. Повторите действие; чужие изменения сохранены.");
    }
    internal static JsonObject BuildModelPicker(ModelProfile profile) => new()
    {
        ["replaceBuiltInOptions"] = true,
        ["options"] = new JsonArray(ModelCatalog.Current.Models.Where(id => profile.ContextTokens <= 200000 || ModelInfo.Catalog.Any(m => m.Id == id)).Select(id => (JsonNode)new JsonObject
        {
            ["model"] = profile.ModelId(id),
            ["label"] = id.ToUpperInvariant().Replace("FLASH", "Flash"),
            ["description"] = UiText.T(id == "glm-5.4" ? "Основная модель для проектов" : id == "glm-5.3-flash" ? "Экономия и быстрые задачи" : id == "glm-5.3" ? "Предыдущая модель; расход выше GLM-5.4" : "Новая модель Coding Plan; качество и тариф ещё не оценены")
        }).ToArray())
    };
    private void CheckStatePath(SwitchState state)
    {
        if (state.SettingsPath is not null && !string.Equals(Path.GetFullPath(_settingsPath), state.SettingsPath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Состояние восстановления относится к другому каталогу Claude Code. Используйте исходный CLAUDE_CONFIG_DIR.");
    }
    private void WriteSettings(JsonObject settings, string expected) { EnsureUnchanged(expected); AtomicWrite(_settingsPath, settings.ToJsonString(JsonOptions)); }
    private void Backup()
    {
        if (File.Exists(_settingsPath)) File.Copy(_settingsPath, _settingsPath + ".before-glm-switch-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") + "-" + Guid.NewGuid().ToString("N")[..6] + ".bak");
    }
    internal static void AtomicWrite(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllText(temp, value, new UTF8Encoding(false)); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    private void SaveEncrypted(string path, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        try
        {
            Directory.CreateDirectory(_appDataDirectory);
            var encrypted = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
            var temp = path + ".tmp";
            try { File.WriteAllBytes(temp, encrypted); File.Move(temp, path, true); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    private static string LoadEncrypted(string path)
    {
        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    private sealed record SavedKey(string Name, string Key);
    private sealed record SwitchState(bool HadEnvProperty, bool OriginalEnvWasNull, Dictionary<string, string> OriginalValues, string[]? ManagedKeys = null, string? SettingsPath = null, bool? HadModelPicker = null, string? OriginalModelPicker = null);
}
