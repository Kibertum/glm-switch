# Changelog

## [0.3.0] — 2026-12-11

### Added

- A simpler Home screen with **Настроить по умолчанию / Set up recommended defaults**.
- **Project work** as the recommended setup: GLM-5.4 for Sonnet/Opus, GLM-5.3-Flash for Haiku and default subagent work, High reasoning, 400K context and a 200K compaction window. Explicit subagent model choices remain respected.
- Separate Economy, Complex tasks and Long context presets, plus optional advanced controls for each role, subagent policy, reasoning and context.
- Startup and manual model catalog refresh from Z.AI's authenticated model endpoint, intersected with the current official Coding Plan list. Cached and built-in fallback data are clearly marked; pinned choices are preserved.
- Actual GLM model names in Claude Code's `/model` picker through `modelPicker`, with restoration of the previous picker configuration.
- Live five-hour and weekly Coding Plan quota, refresh timestamps and provider reset information when available.
- Local usage across projects and subagents: input, cached input, output, estimated credits, recent usage and warnings. Streamed or copied responses are deduplicated.
- Persistent Russian and English interfaces; language changes preserve the draft form.
- Redacted configuration preview, backups before settings changes, per-user installation, Desktop/Start menu shortcuts and SHA256 checksums.
- © 2026 Кибертум linking to [kibertum.ru](https://kibertum.ru), and a project GitHub link.
- Configuration, troubleshooting, development and release documentation; Windows GitHub Actions build and self-tests.

### Fixed

- Removed newest-model guessing by version/name, which could select FlashX/Legal outside the documented Coding Plan lineup.
- Removed unconditional `[1m]` suffixes and the hidden 1M compaction default. The 1M profile now requires an explicit selection.
- Made reasoning and subagent routing visible instead of silently inheriting expensive settings.
- Preserved original managed values across repeated profile changes and migration from version 0.2, including unrelated `env` values added later.
- Prevented restore snapshots from being applied to a different Claude configuration directory.
- Distinguished other providers from Claude and saved configuration from verified API availability.
- Fixed horizontal layout overflow and English resource packaging/selected-item translations.

### Notes

Flash is an economy option, not an A/B-proven optimum for large projects. Quota warnings do not stop requests. Local costs are estimates based on rates checked on December 11, 2026; they exclude MCP and other devices. The Flash promotion is only applied through December 24, 2026. Start a new Claude Code chat after applying settings.

## [0.2.0] — 2026-11-24

- Added named API key profiles encrypted with Windows DPAPI.
- Added model discovery and role mapping. Version 0.3 replaces automatic selection with an explicitly chosen profile and verified catalog.
- Added the GitHub mirror and automated Windows release builds.

## [0.1.0] — 2026-11-24

- Initial Windows utility for switching Claude Code between Claude and Z.AI GLM.
- Backups and restoration of managed Claude Code settings.

[0.3.0]: https://github.com/Kibertum/glm-switch/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/Kibertum/glm-switch/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/Kibertum/glm-switch/releases/tag/v0.1.0
