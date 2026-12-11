using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GLMSwitchApp;

internal sealed record ModelCatalogSnapshot(DateTimeOffset CheckedAt, string[] Models, string[] Discovered,
    string[] PlanModels, string Source, bool IsFresh, string? Error = null)
{
    public string Describe() => IsFresh
        ? $"Каталог обновлён {CheckedAt.ToLocalTime():dd.MM HH:mm}: моделей Coding Plan — {Models.Length}, найдено в API — {Discovered.Length}."
        : $"Каталог из {Source}, проверен {CheckedAt.ToLocalTime():dd.MM HH:mm}. Обновить онлайн не удалось; выбранные модели сохранены.";
}

internal sealed class ModelCatalog : IDisposable
{
    internal const string ApiUrl = "https://api.z.ai/api/anthropic/v1/models";
    internal const string PlanUrl = "https://docs.z.ai/devpack/overview.md";
    private readonly HttpClient _http;
    private readonly string _cache;
    public static ModelCatalogSnapshot Current { get; internal set; } = Seed();
    public static ModelCatalogSnapshot Seed() => new(new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero),
        ["glm-5.4", "glm-5.3-flash", "glm-5.3"], [], ["glm-5.4", "glm-5.3-flash", "glm-5.3"], "встроенного списка", false);
    public ModelCatalog(HttpMessageHandler? handler = null, string? cachePath = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _cache = cachePath ?? Path.Combine(ClaudePaths.AppData, "model-catalog.json");
    }
    public ModelCatalogSnapshot ReadCache()
    {
        try
        {
            if (File.Exists(_cache))
            {
                var cached = JsonSerializer.Deserialize<ModelCatalogSnapshot>(File.ReadAllText(_cache));
                if (cached is not null && cached.Models.Length > 0 && cached.Models.All(IsCodingCandidate) && cached.CheckedAt <= DateTimeOffset.Now.AddMinutes(5)
                    && cached.Models.All(id => cached.Discovered.Contains(id) && cached.PlanModels.Contains(id)))
                    return cached with { IsFresh = false, Source = "кэша", Error = null };
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or NullReferenceException) { }
        return Seed();
    }
    public async Task<ModelCatalogSnapshot> RefreshAsync(string key, CancellationToken cancellationToken = default)
    {
        var fallback = ReadCache();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            // Catalog presence alone is not Coding Plan entitlement: the live endpoint includes FlashX/Legal.
            using var request = new HttpRequestMessage(HttpMethod.Get, ApiUrl);
            request.Headers.TryAddWithoutValidation("x-api-key", key);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            request.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            using var api = await _http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            using var plan = await _http.GetAsync(PlanUrl, timeout.Token).ConfigureAwait(false); // No credential is sent to documentation.
            if (!api.IsSuccessStatusCode || !plan.IsSuccessStatusCode) throw new InvalidOperationException("Не удалось подтвердить каталог API и Coding Plan.");
            var discovered = ParseApi(await api.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
            var supported = ParsePlan(await plan.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false));
            var models = discovered.Intersect(supported, StringComparer.OrdinalIgnoreCase)
                .OrderBy(id => id == "glm-5.4" ? 0 : id == "glm-5.3-flash" ? 1 : 2).ThenByDescending(VersionOf).ToArray();
            if (models.Length == 0) throw new InvalidOperationException("API и список Coding Plan не содержат общих моделей.");
            var snapshot = new ModelCatalogSnapshot(DateTimeOffset.Now, models, discovered, supported, "API Z.AI + Coding Plan", true);
            try { SettingsSwitcher.AtomicWrite(_cache, JsonSerializer.Serialize(snapshot)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { snapshot = snapshot with { Error = "Каталог получен, но кэш сохранить не удалось." }; }
            return snapshot;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException)
        { return fallback with { Error = "Онлайн-каталог недоступен. Используется последний подтверждённый список." }; }
    }
    internal static string[] ParseApi(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Неизвестный формат каталога моделей.");
        // Never treat a partial paginated response as a complete list.
        if (doc.RootElement.TryGetProperty("hasMore", out var more) && more.ValueKind == JsonValueKind.True
            || doc.RootElement.TryGetProperty("has_more", out more) && more.ValueKind == JsonValueKind.True)
            throw new InvalidOperationException("API вернул неполный каталог моделей.");
        return data.EnumerateArray().Select(m => UsageService.Text(m, "id")).OfType<string>().Select(id => id.ToLowerInvariant())
            .Where(IsModelId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string[] ParsePlan(string markdown)
    {
        var section = Regex.Match(markdown, @"(?ims)^###\s+Supported Models\s*\r?\n(?<body>.*?)(?=^#{1,3}\s|\z)");
        if (!section.Success) throw new InvalidOperationException("Не найден список поддерживаемых моделей Coding Plan.");
        // Only model identifiers in this specific section are data. Other page text is never interpreted.
        return Regex.Matches(section.Groups["body"].Value, @"(?i)\bglm-\d+(?:\.\d+)*(?:-[a-z][a-z0-9]*)*\b")
            .Select(m => m.Value.ToLowerInvariant()).Where(IsCodingCandidate).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    private static bool IsModelId(string id) => Regex.IsMatch(id, @"^glm-\d+(?:\.\d+)*(?:-[a-z][a-z0-9]*)*$", RegexOptions.CultureInvariant);
    private static bool IsCodingCandidate(string id) => IsModelId(id) && !Regex.IsMatch(id, "embedding|rerank|image|video|legal", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static Version VersionOf(string id) => Version.TryParse(Regex.Match(id, @"\d+(?:\.\d+)*").Value is var v && v.Contains('.') ? v : v + ".0", out var version) ? version : new Version(0, 0);
    public static void ValidateChoice(string id)
    {
        if (!Current.Models.Contains(id, StringComparer.Ordinal)) throw new InvalidOperationException("Модель не подтверждена текущим каталогом Coding Plan. Обновите список или выберите другую модель.");
    }
    public void Dispose() => _http.Dispose();
}
