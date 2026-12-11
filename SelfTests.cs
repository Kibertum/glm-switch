using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GLMSwitchApp;

internal static class SelfTests
{
    public static object Run()
    {
        ApplicationConfiguration.Initialize();
        var root = Path.Combine(Path.GetTempPath(), "glm-switch-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root); var passed = new List<string>();
        void Check(string name, bool value) { if (!value) throw new InvalidOperationException("Self-test failed: " + name); passed.Add(name); }
        void Reject(string name, Action action) { try { action(); } catch (InvalidOperationException) { passed.Add(name); return; } throw new InvalidOperationException("Self-test failed: " + name); }
        var path = Path.Combine(root, "settings.json"); var data = Path.Combine(root, "app");
        var s = new SettingsSwitcher(path, data);
        try
        {
            Check("embedded icon", typeof(MainForm).Assembly.GetManifestResourceNames().Contains("GLMSwitchApp.glm-switch.ico"));
            foreach (var p in ModelProfile.Presets) p.Validate();
            Reject("reject FlashX Legal", () => (ModelProfile.Everyday with { Haiku = "glm-5.3-flashx-legal" }).Validate());
            Reject("reject empty model", () => (ModelProfile.Everyday with { Sonnet = "" }).Validate());
            Reject("reject compact beyond context", () => (ModelProfile.Everyday with { CompactTokens = 400000 }).Validate());
            Reject("reject forced inherit", () => (ModelProfile.Everyday with { Subagent = "inherit" }).Validate());
            s.SaveKey("Личный", "first-test-key"); s.SaveKey("личный", "second-test-key");
            Check("key replacement is case insensitive", s.GetKeyNames().Count == 1 && s.GetApiKey("личный") == "second-test-key");
            var original = """{"model":"opus","effortLevel":"xhigh","modelPicker":{"options":[{"model":"previous-choice","label":"Keep me"}]},"hooks":{"SessionStart":[]},"env":{"ANTHROPIC_BASE_URL":"https://original.example","ANTHROPIC_MODEL":"custom-original","CLAUDE_CODE_EFFORT_LEVEL":"low","KEEP_ME":"unchanged"}}""";
            File.WriteAllText(path, original);
            Check("unknown provider is not Claude", s.GetStatus().Mode == "Другой провайдер");
            Check("preview redacts credentials", !s.Preview(ModelProfile.Everyday).Contains("second-test-key"));
            s.SwitchToGlm("личный", null, null, ModelProfile.Everyday);
            var enabled = JsonNode.Parse(File.ReadAllText(path))!;
            Check("economy mappings and context", enabled["env"]?["ANTHROPIC_DEFAULT_HAIKU_MODEL"]?.ToString() == "glm-5.3-flash" && enabled["env"]?["CLAUDE_CODE_AUTO_COMPACT_WINDOW"]?.ToString() == "150000" && enabled["env"]?["CLAUDE_CODE_SUBAGENT_MODEL_FORCE"]?.ToString() == "1");
            Check("effort overrides existing xhigh without destroying it", enabled["effortLevel"]?.ToString() == "xhigh" && enabled["env"]?["CLAUDE_CODE_EFFORT_LEVEL"]?.ToString() == "high");
            Check("preserve unrelated settings", enabled["hooks"]?["SessionStart"] is JsonArray && enabled["env"]?["KEEP_ME"]?.ToString() == "unchanged");
            Check("Claude Code picker lists actual supported models", enabled["modelPicker"]?["replaceBuiltInOptions"]?.GetValue<bool>() == true && enabled["modelPicker"]?["options"] is JsonArray picker && picker.Select(p => p?["model"]?.ToString()).SequenceEqual(ModelCatalog.Current.Models));
            Check("recommended model is distinct from economy", ModelProfile.Recommended.Sonnet == "glm-5.4" && ModelProfile.Recommended.Effort == "high" && !ModelProfile.Recommended.ForceSubagents && ModelProfile.Everyday.Sonnet == "glm-5.3-flash");
            Check("persist pinned profile", s.LoadProfile("личный") == ModelProfile.Everyday);
            Check("profile name matching is case insensitive", s.LoadProfile("Личный") == ModelProfile.Everyday);
            var other = new SettingsSwitcher(Path.Combine(root, "other-settings.json"), data);
            Reject("restoration cannot cross config directories", () => other.SwitchToClaude());
            Check("no plaintext secret in DPAPI store", !Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(data, "glm-keys.dat"))).Contains("second-test-key"));
            s.SwitchToGlm("личный", null, null, ModelProfile.Large);
            Check("1m only by explicit profile", JsonNode.Parse(File.ReadAllText(path))?["env"]?["ANTHROPIC_DEFAULT_SONNET_MODEL"]?.ToString() == "glm-5.4[1m]");
            s.SwitchToClaude();
            Check("repeat apply retains original restoration", JsonNode.DeepEquals(JsonNode.Parse(original), JsonNode.Parse(File.ReadAllText(path))));
            foreach (var initial in new[] { "{}", "{\"env\":null}" })
            {
                File.WriteAllText(path, initial); s.SwitchToGlm("личный", null, null, ModelProfile.Everyday);
                var modified = JsonNode.Parse(File.ReadAllText(path))!; modified["env"]!["ADDED_LATER"] = "keep"; File.WriteAllText(path, modified.ToJsonString());
                s.SwitchToClaude();
                Check("restore preserves unrelated env added after " + initial, JsonNode.Parse(File.ReadAllText(path))?["env"]?["ADDED_LATER"]?.ToString() == "keep");
            }
            // v0.2 encrypted state fixture, with no ManagedKeys member.
            File.WriteAllText(path, """{"env":{"ANTHROPIC_BASE_URL":"https://api.z.ai/api/anthropic","ANTHROPIC_DEFAULT_HAIKU_MODEL":"glm-5.3-flashx-legal[1m]","ANTHROPIC_MODEL":"before-migration"}}""");
            var oldState = """{"HadEnvProperty":true,"OriginalEnvWasNull":false,"OriginalValues":{"ANTHROPIC_BASE_URL":"\"https://original.example\"","KEEP_ME":"\"unused\""}}""";
            File.WriteAllBytes(Path.Combine(data, "active-state.dat"), ProtectedData.Protect(Encoding.UTF8.GetBytes(oldState), null, DataProtectionScope.CurrentUser));
            s.SwitchToGlm("личный", null, null, ModelProfile.Everyday); s.SwitchToClaude();
            var migrated = JsonNode.Parse(File.ReadAllText(path));
            Check("migrate v0.2 restoration", migrated?["env"]?["ANTHROPIC_BASE_URL"]?.ToString() == "https://original.example" && migrated?["env"]?["ANTHROPIC_MODEL"]?.ToString() == "before-migration" && migrated?["env"]?["CLAUDE_CODE_EFFORT_LEVEL"] is null);
            File.WriteAllText(path, "{broken");
            try { s.SwitchToGlm("личный", null, null, ModelProfile.Everyday); throw new Exception("invalid JSON accepted"); } catch (JsonException) { Check("invalid JSON unchanged", File.ReadAllText(path) == "{broken"); }
            File.WriteAllText(path, """{"env":{"ANTHROPIC_BASE_URL":"https://api.z.ai/api/anthropic"}}""");
            Reject("foreign GLM is not silently adopted", () => s.SwitchToGlm("личный", null, null, ModelProfile.Everyday));
            var now = new DateTimeOffset(2026, 12, 11, 11, 0, 0, TimeSpan.FromHours(3));
            var quota = ZaiClient.ParseQuota("""{"success":true,"data":{"level":"pro","limits":[{"type":"CREDIT_LIMIT","unit":3,"number":5,"usage":12000,"currentValue":12087,"remaining":0,"percentage":100,"nextResetTime":1796988908559},{"type":"CREDIT_LIMIT","unit":6,"number":1,"percentage":20}]}}""", now);
            Check("credit quota distinguishes week and 5h", quota.Plan == "pro" && quota.Limits[0].Period == "5 часов" && quota.Limits[1].Period == "Неделя" && quota.Limits[0].Remaining == 0 && quota.Limits[0].ResetAt is not null);
            Reject("invalid quota is never zero remaining", () => ZaiClient.ParseQuota("{}", now));
            var projects = Path.Combine(root, "projects"); Directory.CreateDirectory(Path.Combine(projects, "subagents"));
            string Record(string id, int output, string model = "glm-5.4") => JsonSerializer.Serialize(new { type = "assistant", timestamp = now.AddMinutes(-5), message = new { id, model, usage = new { input_tokens = 100, cache_read_input_tokens = 900, output_tokens = output } } });
            File.WriteAllLines(Path.Combine(projects, "parent.jsonl"), [Record("a", 10), Record("a", 20), "{unfinished", Record("synthetic", 100, "<synthetic>")]);
            File.WriteAllLines(Path.Combine(projects, "subagents", "agent-1.jsonl"), [Record("a", 20), Record("b", 30)]);
            var usage = UsageService.ReadLocal(projects, now);
            Check("usage deduplicates streamed and copied messages", usage.Today.Single().Responses == 2 && usage.Today.Single().Output == 50 && usage.Today.Single().Cached == 1800);
            Check("usage counts subagents and partial lines", usage.SubagentFiles == 1 && usage.InvalidLines == 1);
            Check("usage empty directory", UsageService.ReadLocal(Path.Combine(root, "absent"), now).Today.Length == 0);
            var flash = ModelInfo.Get("glm-5.3-flash");
            Check("Flash promotion at peak", flash.Estimate(10000, 0, 0, now) == 1.15m);
            Check("offpeak discount", flash.Estimate(10000, 0, 0, now.AddHours(8)) == .575m);
            Check("promotion expires", flash.Estimate(10000, 0, 0, new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero)) == 2.3m);
            var handler = new StubHandler(); var client = new ZaiClient(handler);
            var verified = client.VerifyAsync("test-not-a-real-key", ModelProfile.Everyday).GetAwaiter().GetResult();
            Check("API checks unique actual model", verified.Length == 1 && handler.Calls == 1 && handler.CorrectRequest);
            var errorClient = new ZaiClient(new StubHandler(true));
            Reject("429 stops without retry", () => errorClient.VerifyAsync("test-not-a-real-key", ModelProfile.Everyday).GetAwaiter().GetResult());
            Check("backups exist", Directory.GetFiles(root, "*.bak").Length >= 1);
            var savedCatalog = ModelCatalog.Current;
            try
            {
                Reject("partial API response cannot replace full catalog", () => ModelCatalog.ParseApi("""{"data":[{"id":"glm-5.4"}],"hasMore":true}"""));
                Check("plan parser ignores models outside supported section", ModelCatalog.ParsePlan("### Supported Models\nGLM-5.4, GLM-5.3-Flash.\n### Other APIs\nGLM-99\n").SequenceEqual(new[] { "glm-5.4", "glm-5.3-flash" }));
                var catalogHandler = new CatalogHandler(); var cache = Path.Combine(root, "catalog.json");
                using var catalog = new ModelCatalog(catalogHandler, cache);
                var fresh = catalog.RefreshAsync("fake-catalog-key").GetAwaiter().GetResult();
                Check("catalog uses API intersected with current plan", fresh.IsFresh && fresh.Models.Length == 4 && fresh.Discovered.Length == 6 && !fresh.Models.Any(id => id.Contains("flashx")));
                Check("new supported models arrive without a code release", fresh.Models.Contains("glm-5.5"));
                Check("catalog credentials never reach docs", catalogHandler.Calls == 2 && catalogHandler.CredentialsCorrect);
                using var offline = new ModelCatalog(new CatalogHandler(true), cache);
                var cached = offline.RefreshAsync("fake-catalog-key").GetAwaiter().GetResult();
                Check("offline catalog is marked stale and uses last verified list", !cached.IsFresh && cached.Error is not null && cached.Models.SequenceEqual(fresh.Models));
                Check("cached catalog does not become fresh at restart", !catalog.ReadCache().IsFresh);
                ModelCatalog.Current = fresh;
                (ModelProfile.Everyday with { Sonnet = "glm-5.5" }).Validate();
                Reject("unknown model cannot inherit unverified long context", () => (ModelProfile.Recommended with { Sonnet = "glm-5.5" }).Validate());
                using var startupForm = new MainForm(switcher: s, catalog: catalog);
                var before = File.ReadAllText(path); var draft = startupForm.CaptureDraft();
                typeof(MainForm).GetMethod("OnShown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(startupForm, [EventArgs.Empty]);
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while ((!ModelCatalog.Current.IsFresh || catalogHandler.Calls < 4) && DateTime.UtcNow < deadline) { Application.DoEvents(); Thread.Sleep(1); }
                Check("startup refresh reaches API and plan", catalogHandler.Calls == 4 && ModelCatalog.Current.IsFresh);
                Check("startup refresh preserves settings and chosen draft", File.ReadAllText(path) == before && startupForm.CaptureDraft().Profile == draft.Profile);
                Check("startup catalog adds new choice to dropdown", DescendantsOf(startupForm).OfType<ComboBox>().Any(b => b.Items.Contains("glm-5.5")));
                UiText.Use("en");
                Check("English online and offline catalog status", !HasRussian(UiText.T(fresh.Describe())) && !HasRussian(UiText.T(cached.Describe())));
                UiText.Use("ru");
            }
            finally { ModelCatalog.Current = savedCatalog; }
            var language = UiText.Language;
            try
            {
                UiText.Use("en");
                Check("English dynamic quota", !HasRussian(UiText.T(quota.Describe())));
                Check("English settings preview", !HasRussian(UiText.T(s.Preview(ModelProfile.Everyday))));
                using var form = new MainForm(switcher: s);
                static IEnumerable<Control> Descendants(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(Descendants(c)));
                var controls = Descendants(form).ToArray();
                var untranslated = controls.Where(c => c.Name is not ("SavedKeys" or "Language" or "KeyNameInput" or "SecretInput") && c is not LinkLabel && HasRussian(c.Text)).Select(c => c.GetType().Name + ": " + c.Text).ToArray();
                if (untranslated.Length > 0) throw new InvalidOperationException("English UI has untranslated text: " + string.Join(" | ", untranslated));
                Check("English UI copy including hidden advanced controls", untranslated.Length == 0);
                Check("one-click defaults are present", controls.OfType<Button>().Any(b => b.Text == "Set up recommended defaults"));
                Check("Kibertum copyright links to requested website", controls.OfType<LinkLabel>().Any(l => l.Text.Contains("Кибертум") && l.Links.Cast<LinkLabel.Link>().Any(k => k.LinkData?.ToString() == "https://kibertum.ru")));
                Check("GitHub link targets project", controls.OfType<LinkLabel>().Any(l => l.Links.Cast<LinkLabel.Link>().Any(k => k.LinkData?.ToString() == "https://github.com/Kibertum/glm-switch")));
                Check("two explicit languages", controls.OfType<ComboBox>().Single(c => c.Name == "Language").Items.Cast<string>().SequenceEqual(new[] { "Русский", "English" }));
                foreach (var size in new[] { new System.Drawing.Size(800, 750), new System.Drawing.Size(740, 680), new System.Drawing.Size(1100, 850) })
                {
                    form.ClientSize = size; form.PerformLayout();
                    var rootPanel = form.Controls.Cast<Control>().Single();
                    Check("root layout fits width " + size.Width, rootPanel.Right <= form.ClientSize.Width && rootPanel.Width > 0);
                    var keySelector = controls.OfType<ComboBox>().Single(c => c.Name == "SavedKeys");
                    Check("key dropdown fits width " + size.Width, keySelector.Right <= keySelector.Parent!.ClientSize.Width && keySelector.Width > 0);
                }
                UiText.Use("ru");
                using var russianForm = new MainForm(switcher: s);
                Check("Russian one-click defaults", Descendants(russianForm).OfType<Button>().Any(b => b.Text == "Настроить по умолчанию"));
            }
            finally { UiText.Use(language); }
            return new { Passed = passed.Count, Checks = passed };
        }
        finally { Directory.Delete(root, true); }
    }
    private static bool HasRussian(string text) => System.Text.RegularExpressions.Regex.IsMatch(text, "[А-Яа-яЁё]");
    private static IEnumerable<Control> DescendantsOf(Control parent) => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(DescendantsOf(c)));
    private sealed class CatalogHandler(bool offline = false) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool CredentialsCorrect { get; private set; } = true;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            if (offline) throw new HttpRequestException("offline");
            var api = request.RequestUri?.AbsoluteUri == ModelCatalog.ApiUrl;
            CredentialsCorrect &= api ? request.Headers.Contains("x-api-key") && request.Headers.Authorization?.Parameter == "fake-catalog-key" : request.Headers.Authorization is null && !request.Headers.Contains("x-api-key") && request.RequestUri?.AbsoluteUri == ModelCatalog.PlanUrl;
            var text = api
                ? """{"data":[{"id":"glm-5.4"},{"id":"glm-5.3-flash"},{"id":"glm-5.3"},{"id":"glm-5.3-flashx"},{"id":"glm-5.3-flashx-legal"},{"id":"glm-5.5"}],"hasMore":false}"""
                : "### Supported Models\nAll plans support GLM-5.4, GLM-5.3-Flash, GLM-5.3 and GLM-5.5.\n### Other Models\nGLM-5.3-FlashX\n";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) });
        }
    }
    private sealed class StubHandler(bool fail = false) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public bool CorrectRequest { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token));
            CorrectRequest = request.RequestUri?.AbsolutePath == "/api/anthropic/v1/messages" && request.Headers.Contains("x-api-key") && body?["model"]?.ToString() == "glm-5.3-flash" && body?["output_config"]?["effort"]?.ToString() == "high";
            return new(fail ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK) { Content = new StringContent("{\"model\":\"glm-5.3-flash\"}") };
        }
    }
}
