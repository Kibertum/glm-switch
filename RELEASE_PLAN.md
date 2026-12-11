# GLM Switch 0.3.0 release plan

Scope approved: model selection and project-quality defaults with a separate economy mode; context/reasoning/subagents; quota and local usage; usable Windows UI; Russian/English; Kibertum and GitHub links; GitHub release; installation and activation on this computer.

1. Fetch and verify the current Coding Plan catalog at startup, preserve pinned model choices, expose presets and advanced controls. Remove automatic model upgrades and silent fallback.
2. Preserve encrypted keys and original settings across repeated switches and migration from 0.2. Preview redacts secrets; writes create backups.
3. Read provider quota separately from deduplicated local session/subagent usage. Show freshness, unknown states and limits of estimates.
4. Build a simple Home screen with one-click recommended defaults; retain optional manual controls. Add persistent bilingual UI and requested links.
5. Validate core configuration, migration, JSONL usage, tariff boundaries, quota parsing, API failures, translations, layout and links. Inspect both rendered languages and usage. Review changes and resolve defects before tagging.
6. Push source and v0.3.0 to GitHub. Wait for successful Windows build/self-tests; inspect draft release assets, download them and verify SHA256.
7. Install the downloaded release to a stable per-user path with shortcuts, activate the recommended Project work profile, verify installed version and model response through Claude Code.
8. Publish the release as latest, confirm public assets and clean repository, and report the installed active profile.

Acceptance evidence: local/CI self-test outputs, rendered app checks, GitHub workflow and release URLs, release-asset checksums, installed EXE version/hash, safe configuration output and Claude Code modelUsage. A green build alone is insufficient.
