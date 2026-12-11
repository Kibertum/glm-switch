# Development and release

## Requirements

- Windows x64, .NET 8 SDK and Windows Desktop Runtime.
- Git. GitHub CLI is needed only for the release maintainer.
- No real API key is needed for self-tests. Network integration checks are separate and optional.

## Build and validate

```powershell
dotnet build .\GLMSwitchApp.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
dotnet '.\bin\Release\net8.0-windows\GLM Switch.dll' --self-test
if ($LASTEXITCODE -ne 0) { throw 'Self-test failed' }
dotnet publish .\GLMSwitchApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .\artifacts\publish
```

The application targets WinForms and publishes a framework-dependent single-file EXE. The English JSON resource is embedded with `WithCulture="false"` and an explicit logical name so it remains available inside the single-file build.

The executable has a GUI subsystem. To reliably capture its command-line output from PowerShell, wait for the process and redirect its streams:

```powershell
$test = Start-Process -FilePath '.\artifacts\publish\GLM Switch.exe' -ArgumentList '--self-test' -Wait -PassThru -RedirectStandardOutput .\artifacts\self-test.json -RedirectStandardError .\artifacts\self-test-error.txt
Get-Content .\artifacts\self-test.json
if ($test.ExitCode -ne 0) { throw 'Self-test failed' }
```

## Source map

| File | Responsibility |
|---|---|
| `Program.cs` | GUI/CLI entry point and exit status |
| `MainForm.cs` | Home, usage, optional advanced settings, keys and startup refresh |
| `ModelProfiles.cs` | Presets, managed environment values and known tariff coefficients |
| `ModelCatalog.cs` | Authenticated discovery, official plan intersection and stale cache fallback |
| `SettingsSwitcher.cs` | DPAPI key store, snapshots, backups, preview, atomic settings writes and restore |
| `UsageService.cs` | Deduplicated JSONL statistics, quota parsing and short API availability probes |
| `UiText.cs`, `Strings.en.json` | Language persistence and UI translation |
| `SelfTests.cs` | Offline tests with temporary settings, fake HTTP and form layout/copy checks |
| `Install.ps1` | SHA256-checked per-user installation, shortcuts and optional profile activation |

## Test coverage and limits

Self-tests cover profile validation, original settings and `modelPicker` restoration, v0.2 migration, DPAPI storage, unknown providers, malformed settings, catalog parsing and startup callback, offline caching, preservation of pinned choices, new model discovery, credential separation, quota schemas, duplicate JSONL records, tariff/promotion boundaries, API failures, English copy, Russian defaults, links and layout widths.

They do not prove model quality, quota savings on a large project or the effective configuration of an existing Claude Code chat. Inspect rendered UI for layout changes. For network checks with an already saved key:

```powershell
dotnet '.\bin\Release\net8.0-windows\GLM Switch.dll' --catalog
dotnet '.\bin\Release\net8.0-windows\GLM Switch.dll' --quota
dotnet '.\bin\Release\net8.0-windows\GLM Switch.dll' --verify
```

`--verify` makes short generation requests and consumes quota. `--catalog` updates the catalog cache; it does not apply a profile. `--activate-recommended`, `--activate-everyday` and `--restore-claude` change real user settings and should only be used intentionally.

## Release procedure

1. Update `GLMSwitchApp.csproj`, the installer version, `CHANGELOG.md` and `RELEASE_NOTES.md`. Update the README and configuration docs when behavior changes.
2. Run local validation, review the final diff and confirm no settings, keys, `.dat` files or local artifacts are included.
3. Push the commit to GitHub. The Windows build runs for `main` and pull requests.
4. Push a matching `v*` tag. The tag build validates the version, publishes the EXE, runs its self-tests and creates a draft GitHub Release.
5. Download the draft EXE, installer and `SHA256SUMS.txt`; verify the hashes and run the downloaded EXE's self-tests. Check installation using the release artifacts.
6. Publish the release as latest after validation. Confirm the public release points to the tested tag and has all three assets.

Actions also uploads build artifacts and test logs. A tag does not automatically make a release public: the draft stage allows validation of the actual GitHub-built binary.

## Dependencies on provider documentation

Catalog refresh reads only the `Supported Models` section of the official Coding Plan Markdown page. A changed schema or a partial paginated API response causes a clearly marked fallback, not an empty fresh catalog or silent model replacement. Known model capabilities and tariff coefficients still require a reviewed application update. Unknown tariffs must remain visibly unpriced.

References: [Z.AI Coding Plan](https://docs.z.ai/devpack/overview), [Claude model configuration](https://code.claude.com/docs/en/model-config), [Claude modelPicker](https://code.claude.com/docs/en/settings-reference#modelpicker).
