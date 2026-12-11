# GLM Switch

[Русский](#русский) · [English](#english) · [Releases](https://github.com/Kibertum/glm-switch/releases) · [Кибертум](https://kibertum.ru)

[Changelog](CHANGELOG.md) · [Настройки и диагностика / Configuration](docs/CONFIGURATION.md) · [Development and release](docs/DEVELOPMENT.md)

## Русский

Приложение Windows для понятной настройки GLM в Claude Code, включая официальное расширение VS Code. Сохраните ключ Z.AI и нажмите **Настроить по умолчанию**: приложение закрепит GLM-5.4 для основной работы с reasoning High, Flash для быстрых задач и помощников по умолчанию, настроит сжатие истории и проверит подключение.

### Установка и первый запуск

Нужны Windows x64, [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) и Claude Code. Для управления моделями и субагентами используйте актуальную версию Claude Code (рекомендуется 2.1.339 или новее).

1. Скачайте `GLM-Switch-v0.3.0.exe` из [релиза](https://github.com/Kibertum/glm-switch/releases/latest). Его можно запускать без установки.
2. Для установки с ярлыками скачайте рядом `Install.ps1` и `SHA256SUMS.txt`, затем выполните в PowerShell `& .\Install.ps1 -Launch`. Установщик проверит SHA256, скопирует приложение в `%LOCALAPPDATA%\Programs\GLM Switch` и создаст ярлыки на рабочем столе и в меню «Пуск». Права администратора не нужны.
3. На вкладке **Ключи** сохраните ключ [Personal Coding Plan](https://z.ai/manage-apikey/apikey-list). Ключи Standard API используют другой биллинг.
4. На главной нажмите **Настроить по умолчанию**. Дождитесь результата проверки подключения. Если сеть или квота недоступны, приложение явно сообщит, что профиль сохранён, но API не проверен.
5. Откройте **новый чат** Claude Code и проверьте `/status`. Работающие чаты автоматически не перезапускаются.

Язык **Русский / English** выбирается в правом верхнем углу и сохраняется. Переключение языка сохраняет выбранный режим и введённые данные формы без применения настроек Claude Code.

### Режимы работы

| Режим | Основной чат (Sonnet / Opus) | Haiku | Помощники | Контекст / окно автосжатия |
|---|---|---|---|---|
| Проектная работа (по умолчанию) | GLM-5.4 | Flash | Flash по умолчанию, без принуждения | 400 000 / 200 000 |
| Экономный | GLM-5.3-Flash | Flash | Flash, принудительно | 200 000 / 150 000 |
| Сложная задача | GLM-5.4 | Flash | Flash по умолчанию | 400 000 / 200 000 |
| Большой контекст | GLM-5.4 | Flash | Flash по умолчанию | 1 000 000 / 1 000 000 |

В проектном и экономном режимах reasoning установлен в `high`; для сложной задачи и большого контекста — `max`. Глубина reasoning закрепляется переменной окружения: менять её нужно в приложении, поскольку она имеет приоритет над `/effort`. Ручная настройка доступна на вкладке **Настройки → Показать дополнительные параметры**: модели трёх ролей, помощники, принудительное назначение, reasoning `low/high/max`, размер контекста и окно автосжатия. При назначении модели помощников только по умолчанию явный выбор в определении или запуске агента имеет приоритет.

При каждом запуске приложение асинхронно запрашивает `/api/anthropic/v1/models` с выбранным ключом и сверяет список с разделом Supported Models официальной документации Coding Plan. Новые подтверждённые модели появляются без обновления приложения, но выбранные модели не меняются автоматически. Вне сети используется последний подтверждённый кэш с пометкой о неактуальности; при отсутствии кэша — встроенный список, проверенный 11.12.2026. Список можно обновить вручную в настройках. Ответ каталога API сам по себе не подтверждает доступ по подписке: при проверке 11.12.2026 он содержал 13 моделей, включая FlashX/Legal, а страница Coding Plan подтверждала три: GLM-5.4, GLM-5.3-Flash, GLM-5.3.

При применении режима в Claude Code записывается `modelPicker` с реальными названиями моделей. Для новой модели с неизвестными характеристиками доступен консервативный режим 200K; её тариф не выдумывается. В профилях с большим контекстом такие модели в `/model` не добавляются до подтверждения характеристик. Суффикс `[1m]` добавляется только при явном выборе 1M. Тарифные коэффициенты пока обновляются вместе с приложением.

Для больших проектов GLM-5.4 + High выбран как исходный компромисс качества и расхода. Это инженерная рекомендация, а не результат A/B-теста на ваших проектах. Flash не считается универсально оптимальной моделью; она вынесена в экономный режим. По опубликованным коэффициентам GLM-5.3 дороже GLM-5.4 при одинаковом количестве токенов, поэтому оставлена как альтернативная предыдущая модель. [GLM-5.4](https://docs.z.ai/guides/llm/glm-5.4), [Flash](https://docs.z.ai/guides/vlm/glm-5.3-flash), [рекомендации по reasoning](https://zcode.z.ai/en/docs/qa#4-glm-54-thinks-for-a-long-time-and-uses-quota-quickly-what-can-i-do).

**Посмотреть изменения** показывает параметры до применения и скрывает ключи. **Вернуть Claude** восстанавливает прежние значения управляемых переменных, сохраняя остальные настройки. Состояние восстановления 0.2 мигрируется при первом применении нового режима. Даже после перехода между режимами сохраняется исходная точка возврата.

### Квота и расход

Вкладка **Расход** показывает два разных источника:

- **Квота Z.AI:** пятичасовой и недельный остатки для выбранного ключа, время получения данных и следующее обновление, если провайдер его сообщил. Ошибка сети означает «остаток неизвестен», а не нулевой расход.
- **Локальная оценка:** ответы всех проектов и помощников на компьютере, обычный вход, кэш, выход и примерный расход кредитов. Повторяющиеся записи одного ответа исключаются. Это не остаток подписки: MCP, другие устройства и отсутствующие журналы сюда не входят.

Данные обновляются раз в минуту, пока открыта вкладка. Приложение предупреждает при использовании от 80% квоты или высоком темпе расхода; оно **не останавливает запросы**. Локальные тарифные коэффициенты проверены по [документации Z.AI](https://docs.z.ai/devpack/overview) 11.12.2026. Учитываются пиковые часы UTC+8, непиковая скидка и временная акция Flash 24.11–24.12.2026. После изменения условий провайдера оценка может отличаться от биллинга.

### Настройки и ключи

Используется `settings.json` в `%USERPROFILE%\.claude` либо в `CLAUDE_CONFIG_DIR`, если переменная установлена. Профили ключей, параметры режимов и язык находятся в `%LOCALAPPDATA%\GLM Switch`. Ключи и состояние восстановления зашифрованы Windows DPAPI для текущей учётной записи.

Активный ключ в `settings.json` хранится открыто — он нужен Claude Code. Перед изменениями создаётся резервная копия рядом с файлом; она также может содержать секреты. **Не публикуйте настройки и резервные копии.**

Приложение записывает пользовательские настройки. Настройки проекта, организации, параметры запуска и выбор модели внутри чата могут иметь приоритет. Проверка API подтверждает доступность моделей у Z.AI; фактическая модель конкретного чата проверяется отдельно через `/status` или журналы. Endpoint: `https://api.z.ai/api/anthropic`.

### Сборка и проверки

```powershell
dotnet build .\GLMSwitchApp.csproj -c Release
dotnet '.\bin\Release\net8.0-windows\GLM Switch.dll' --self-test
dotnet publish .\GLMSwitchApp.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o .\artifacts\publish
```

CLI: `--status`, `--usage`, `--quota`, `--verify`, `--catalog`, `--activate-recommended`, `--activate-everyday`, `--restore-claude`, `--self-test`. `--verify` делает короткие реальные запросы к моделям текущего сохранённого профиля; `--status` не выводит ключи. Для сбора вывода EXE из PowerShell используйте `Start-Process -Wait -PassThru -RedirectStandardOutput`.

GitHub Actions собирает и проверяет Windows-приложение при отправке `main` и в pull request. По тегу `v*` дополнительно сверяет версию и создаёт **черновик** релиза с установщиком и SHA256. Черновик публикуется после проверки скачанных артефактов и установки. Подробности — в [инструкции по выпуску](docs/DEVELOPMENT.md#release-procedure).

## English

A Windows app for predictable GLM configuration in Claude Code and its official VS Code extension. Save your Z.AI **Personal Coding Plan** key, then select **Set up recommended defaults** on Home. The default pins GLM-5.4 for core work with High reasoning, uses Flash for quick requests and as the subagent default, and checks the connection. Explicit subagent model choices remain respected.

### Install and use

Requires Windows x64, [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) and current Claude Code (2.1.339 or newer recommended).

Download the EXE from [Releases](https://github.com/Kibertum/glm-switch/releases/latest) and run it directly. For installation, download `Install.ps1` and `SHA256SUMS.txt` beside the EXE, then run `& .\Install.ps1 -Launch` in PowerShell. The installer verifies SHA256, installs under `%LOCALAPPDATA%\Programs\GLM Switch`, and creates Desktop and Start menu shortcuts without administrator rights.

Choose **Русский / English** at the top right. Language choice persists; switching preserves the draft form. After applying a setup, start a **new Claude Code chat** and check `/status`. Running chats are not restarted automatically.

### Setups

| Setup | Main chat | Subagents | Context / compaction window | Reasoning |
|---|---|---|---|---|
| Project work (default) | GLM-5.4 | Flash by default | 400K / 200K | high |
| Economy | GLM-5.3-Flash | Flash, enforced | 200K / 150K | high |
| Complex tasks | GLM-5.4 | Flash by default | 400K / 200K | max |
| Long context | GLM-5.4 | Flash by default | 1M / 1M | max |

Haiku maps to Flash in all presets. Advanced settings expose the three model roles, subagent policy, reasoning and context controls. Explicit agent model choices can override the default subagent model unless enforcement is enabled. The catalog refreshes asynchronously at every startup from the authenticated Anthropic-compatible model API, intersected with the current official Coding Plan list. New confirmed models appear without an app update; pinned choices are never changed automatically. Offline results use a clearly marked cache or built-in fallback. Applying a profile writes real model choices to Claude Code’s `modelPicker`. Unknown model capabilities are restricted to a conservative 200K setup, and unknown rates are reported as unpriced. FlashX/Legal are not selected from the wider API catalog without plan confirmation. The `[1m]` suffix is only added for an explicitly selected 1M context.

GLM-5.4 + High is the starting recommendation for substantial project work, not an A/B-proven optimum. Flash remains the economy option. Reasoning is set through an environment override, which takes precedence over `/effort`; change it in this app.

**Preview changes** hides keys. **Restore Claude** restores the original managed environment variables while preserving other settings. Version 0.2 restore snapshots migrate on first application of a new setup.

### Usage and privacy

**Usage** separates provider quota for the selected key from estimates across all local Claude Code logs, including subagents. It shows input, cached input, output and estimated credits without double-counting streamed or copied responses. Missing quota is reported as unknown. Local estimates exclude MCP and other devices and are not a subscription balance.

The tab refreshes every minute while open, with warnings for low quota and high recent usage. Warnings do not stop requests. Rate coefficients were checked against [Z.AI documentation](https://docs.z.ai/devpack/overview) on December 11, 2026; peak hours and the Flash promotion through December 24 are included. Estimates may become stale when provider terms change.

Keys and restore snapshots are encrypted with Windows DPAPI. The active key must be stored in plain text in Claude Code's `settings.json`; backups can contain keys too. Never publish those files. The app respects `CLAUDE_CONFIG_DIR`. Project, organization, launch and in-session choices can override user settings. API verification checks model availability, not the model of an existing chat.

Build and CLI commands are listed above. Tagged GitHub Actions builds produce a draft release with the EXE, installer and checksums for validation before publication.

---

© 2026 [Кибертум](https://kibertum.ru) · [GitHub](https://github.com/Kibertum/glm-switch) · MIT License
