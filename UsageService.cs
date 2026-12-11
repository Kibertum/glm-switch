using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GLMSwitchApp;

internal sealed record ModelUsage(string Model, int Responses, long Input, long Cached, long Output, long MaxContext, decimal EstimatedCredits);
internal sealed record LocalUsage(DateTimeOffset UpdatedAt, int Files, int SubagentFiles, int SkippedFiles, int InvalidLines,
    ModelUsage[] Today, ModelUsage[] LastFiveHours, decimal Last15MinutesCredits, int UnknownPriceResponses)
{
    public string Describe()
    {
        var lines = new List<string> { $"Локальные журналы · обновлено {UpdatedAt.ToLocalTime():dd.MM HH:mm:ss}",
            $"Сегодня: {Files} файлов с ответами, из них {SubagentFiles} субагентов. Общий расход всех проектов.",
            "Модель                  Ответы       Вход          Кэш        Выход     Кредиты ≈" };
        foreach (var m in Today) lines.Add($"{m.Model,-23} {m.Responses,6:N0} {m.Input,12:N0} {m.Cached,12:N0} {m.Output,11:N0} {m.EstimatedCredits,11:N1}");
        if (Today.Length == 0) lines.Add("Сегодня модельных ответов не найдено.");
        lines.Add($"Оценка за последние 5 часов: {LastFiveHours.Sum(m => m.EstimatedCredits):N1} кредитов.");
        lines.Add($"Последние 15 минут: ≈{Last15MinutesCredits:N1} кредитов (≈{Last15MinutesCredits * 4:N0}/час, если темп сохранится).");
        if (Last15MinutesCredits >= 3000) lines.Add("Высокий темп расхода: проверьте параллельные чаты, субагентов и размер контекста.");
        var input = Today.Sum(m => m.Input); var cached = Today.Sum(m => m.Cached);
        if (input + cached > 0) lines.Add($"Доля кэша во входе: {(decimal)cached / (input + cached):P1}. Кэш тоже расходует кредиты.");
        lines.Add("Это оценка по журналам, не остаток подписки. MCP и другие устройства не включены.");
        lines.Add("Коэффициенты Z.AI проверены 11.12.2026; учтены пик UTC+8 и акция Flash 24.11–24.12.2026.");
        if (UnknownPriceResponses > 0) lines.Add($"Ответов без известного тарифа: {UnknownPriceResponses}; их стоимость не включена.");
        if (SkippedFiles + InvalidLines > 0) lines.Add($"Неполные данные: пропущено файлов {SkippedFiles}, строк {InvalidLines}.");
        return string.Join("\r\n", lines);
    }
}

internal static class UsageService
{
    private sealed record Entry(string Model, DateTimeOffset Timestamp, string File, long Input, long Cached, long Output, long Created);
    public static LocalUsage ReadLocal(string projectsPath, DateTimeOffset? clock = null)
    {
        var now = clock ?? DateTimeOffset.Now;
        var since = now.AddHours(-5);
        var today = new DateTimeOffset(now.Date, now.Offset);
        var earliest = since < today ? since : today;
        var entries = new Dictionary<string, Entry>(); int skipped = 0, invalid = 0;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        if (Directory.Exists(projectsPath))
        foreach (var file in Directory.EnumerateFiles(projectsPath, "*.jsonl", options))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < earliest.UtcDateTime) continue;
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                while (reader.ReadLine() is { } line)
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(line); var d = doc.RootElement;
                        if (Text(d, "type") != "assistant" || !d.TryGetProperty("message", out var m) || m.ValueKind != JsonValueKind.Object) continue;
                        if (!DateTimeOffset.TryParse(Text(d, "timestamp"), out var ts) || ts < earliest || ts > now) continue;
                        var model = ModelInfo.StripSuffix(Text(m, "model") ?? "unknown");
                        if (model == "<synthetic>" || !m.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object) continue;
                        var id = Text(m, "id") ?? Text(d, "uuid");
                        if (string.IsNullOrEmpty(id)) { invalid++; continue; }
                        var key = model + ":" + id;
                        var entry = new Entry(model, ts, file, Number(u, "input_tokens"), Number(u, "cache_read_input_tokens"), Number(u, "output_tokens"), Number(u, "cache_creation_input_tokens"));
                        if (entries.TryGetValue(key, out var previous)) entry = entry with
                        {
                            Input = Math.Max(entry.Input, previous.Input), Cached = Math.Max(entry.Cached, previous.Cached),
                            Output = Math.Max(entry.Output, previous.Output), Created = Math.Max(entry.Created, previous.Created),
                            Timestamp = previous.Timestamp, File = previous.File
                        };
                        entries[key] = entry;
                    }
                    catch (JsonException) { invalid++; }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { skipped++; }
        }
        var all = entries.Values.ToArray(); var current = all.Where(e => e.Timestamp >= today).ToArray();
        var files = current.Select(e => e.File).Distinct().ToArray();
        return new(now, files.Length, files.Count(f => Path.GetFileName(f).StartsWith("agent-", StringComparison.OrdinalIgnoreCase)), skipped, invalid,
            Aggregate(current), Aggregate(all.Where(e => e.Timestamp >= since)),
            all.Where(e => e.Timestamp >= now.AddMinutes(-15)).Sum(Cost), all.Count(e => !ModelInfo.Catalog.Any(m => m.Id == e.Model)));
    }
    private static decimal Cost(Entry e) => ModelInfo.Catalog.FirstOrDefault(m => m.Id == e.Model)?.Estimate(e.Input + e.Created, e.Cached, e.Output, e.Timestamp) ?? 0;
    private static ModelUsage[] Aggregate(IEnumerable<Entry> entries) => entries.GroupBy(e => e.Model).Select(g => new ModelUsage(g.Key, g.Count(), g.Sum(e => e.Input + e.Created), g.Sum(e => e.Cached), g.Sum(e => e.Output), g.Max(e => e.Input + e.Created + e.Cached), g.Sum(Cost))).OrderByDescending(m => m.EstimatedCredits).ToArray();
    internal static string? Text(JsonElement d, string key) => d.ValueKind == JsonValueKind.Object && d.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    internal static long Number(JsonElement d, string key) => d.ValueKind == JsonValueKind.Object && d.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? Math.Max(0, n) : 0;
}

internal sealed record QuotaLimit(string Period, decimal Percentage, decimal? Used, decimal? Total, decimal? Remaining, DateTimeOffset? ResetAt);
internal sealed record QuotaSnapshot(DateTimeOffset UpdatedAt, string Plan, QuotaLimit[] Limits)
{
    public string Describe() => $"Z.AI · тариф {Plan} · обновлено {UpdatedAt.ToLocalTime():dd.MM HH:mm:ss}\r\n" +
        string.Join("\r\n", Limits.Select(l => $"{l.Period}: использовано {l.Percentage:N0}%" +
            (l.Used is not null && l.Total is not null ? $" ({l.Used:N0} / {l.Total:N0})" : "") +
            (l.Remaining is not null ? $"; остаток {l.Remaining:N0}" : "") +
            (l.ResetAt is not null ? $"; следующее обновление {l.ResetAt.Value.ToLocalTime():dd.MM HH:mm}" : "") +
            (l.Percentage >= 80 ? " · ВНИМАНИЕ: мало квоты" : "")));
}

internal sealed class ZaiClient : IDisposable
{
    private readonly HttpClient _http;
    public ZaiClient(HttpMessageHandler? handler = null) => _http = handler is null ? new HttpClient() : new HttpClient(handler);
    public void Dispose() => _http.Dispose();
    public async Task<QuotaSnapshot> GetQuotaAsync(string key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.z.ai/api/monitor/usage/quota/limit");
        request.Headers.TryAddWithoutValidation("Authorization", key);
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var response = await SendAsync(request, timeout.Token);
        if (!response.IsSuccessStatusCode) throw Failure(response.StatusCode);
        var text = await response.Content.ReadAsStringAsync(timeout.Token);
        return ParseQuota(text, DateTimeOffset.Now);
    }
    internal static QuotaSnapshot ParseQuota(string json, DateTimeOffset now)
    {
        var root = JsonNode.Parse(json) as JsonObject;
        if (root?["success"]?.ToString() == "false" || root?["data"] is not JsonObject data || data["limits"] is not JsonArray limits)
            throw new InvalidOperationException("Z.AI не вернул квоту. Данные не подменены локальной оценкой.");
        var result = new List<QuotaLimit>();
        foreach (var l in limits.OfType<JsonObject>())
        {
            decimal? Num(string name) => decimal.TryParse(l[name]?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : null;
            var type = l["type"]?.ToString(); var unit = Num("unit"); var number = Num("number");
            var period = (type, unit, number) switch
            {
                ("CREDIT_LIMIT", 3, 5) => "5 часов",
                ("CREDIT_LIMIT", 6, 1) => "Неделя",
                ("TOKENS_LIMIT", _, _) => "5 часов (старый формат)",
                ("TIME_LIMIT", _, _) => "MCP (старый формат)",
                _ => $"{type ?? "Лимит"} (единица {unit}, период {number})"
            };
            DateTimeOffset? reset = null;
            if (Num("nextResetTime") is { } stamp && stamp > 0 && stamp < 253402300800000m)
                reset = DateTimeOffset.FromUnixTimeMilliseconds((long)stamp);
            if (Num("percentage") is not { } percentage) continue;
            result.Add(new(period, percentage, Num("currentValue"), Num("usage"), Num("remaining"), reset));
        }
        if (result.Count == 0) throw new InvalidOperationException("Неизвестный формат квоты Z.AI. Остаток не определён.");
        return new(now, data["level"]?.ToString() ?? "не указан", result.ToArray());
    }
    public async Task<string[]> VerifyAsync(string key, ModelProfile profile)
    {
        profile.Validate(); var results = new List<string>();
        var ids = new[] { profile.Sonnet, profile.Opus, profile.Haiku, profile.Subagent }.Where(id => id != "inherit").Distinct();
        foreach (var id in ids)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, SettingsSwitcher.BaseUrl + "/v1/messages");
            request.Headers.TryAddWithoutValidation("x-api-key", key);
            request.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
            request.Content = JsonContent.Create(new { model = id, max_tokens = 128, messages = new[] { new { role = "user", content = "Reply with OK only." } }, thinking = new { type = "enabled" }, output_config = new { effort = profile.Effort } });
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            using var response = await SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode) throw Failure(response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            var actual = UsageService.Text(body.RootElement, "model");
            if (actual is null || ModelInfo.StripSuffix(actual) != id) throw new InvalidOperationException("Провайдер вернул другую модель или неполный ответ; проверка не пройдена.");
            results.Add(id + ": реальный ответ API получен");
        }
        return results.ToArray();
    }
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        try { return await _http.SendAsync(request, token); }
        catch (OperationCanceledException) { throw new InvalidOperationException("Z.AI не ответил вовремя. Повторите проверку позже."); }
        catch (HttpRequestException) { throw new InvalidOperationException("Не удалось связаться с Z.AI. Проверьте сеть и прокси."); }
    }
    private static InvalidOperationException Failure(System.Net.HttpStatusCode status) => new(status switch
    {
        System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden => "Z.AI отклонил ключ или доступ. Нужен ключ Personal Coding Plan.",
        System.Net.HttpStatusCode.TooManyRequests => "Z.AI вернул 429: исчерпана квота или действует ограничение частоты. Обновите квоту; автоматических повторов нет.",
        _ => $"Z.AI вернул HTTP {(int)status}. Проверка не пройдена; тело ответа не выводится."
    });
}
