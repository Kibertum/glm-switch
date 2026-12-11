using System.Text.Json;

namespace GLMSwitchApp;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0)
            {
                var switcher = new SettingsSwitcher();
                object result = args[0] switch
                {
                    "--self-test" => SelfTests.Run(),
                    "--status" => switcher.GetStatus(),
                    "--usage" => UsageService.ReadLocal(ClaudePaths.Projects),
                    "--quota" => new ZaiClient().GetQuotaAsync(switcher.GetApiKey(null)).GetAwaiter().GetResult(),
                    "--verify" => new ZaiClient().VerifyAsync(switcher.GetApiKey(null), switcher.LoadProfile()).GetAwaiter().GetResult(),
                    "--activate-everyday" => switcher.SwitchToGlm(switcher.GetActiveKeyName() ?? switcher.GetKeyNames().FirstOrDefault(), null, null, ModelProfile.Everyday),
                    "--activate-recommended" => switcher.SwitchToGlm(switcher.GetActiveKeyName() ?? switcher.GetKeyNames().FirstOrDefault(), null, null, ModelProfile.Recommended),
                    "--catalog" => new ModelCatalog().RefreshAsync(switcher.GetApiKey(null)).GetAwaiter().GetResult(),
                    "--restore-claude" => switcher.SwitchToClaude(),
                    _ => throw new InvalidOperationException("Use --status, --usage, --quota, --verify, --catalog, --activate-recommended, --activate-everyday, --restore-claude or --self-test.")
                };
                Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
                return 0;
            }
            ApplicationConfiguration.Initialize();
            Application.Run(new SwitchApplicationContext());
            return 0;
        }
        catch (Exception ex)
        {
            // Never print HTTP response bodies or credentials.
            Console.Error.WriteLine(ex is JsonException ? "Некорректный JSON; настройки не изменены." : ex.Message);
            return 1;
        }
    }
}
