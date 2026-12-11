## Русский

GLM Switch 0.3.0 делает выбор моделей явным и добавляет контроль расхода GLM Coding Plan.

- Новый главный экран с кнопкой **Настроить по умолчанию**: GLM-5.4 для основной работы, Flash для быстрых задач и помощников по умолчанию без принуждения, контекст 400K, окно автосжатия 200K, reasoning high и проверка подключения.
- Проектный режим по умолчанию; отдельно экономный Flash, сложные задачи и большой контекст. Ручные параметры скрыты до раскрытия дополнительных настроек.
- Исправлен выбор неподходящих FlashX/Legal из Standard API. Автоматический выбор самой новой модели и скрытое включение 1M удалены.
- Каталог обновляется при запуске: API сверяется с текущим Coding Plan, выбранные модели сохраняются; есть кэш, время обновления и реальные названия в `/model` Claude Code.
- Прямые пятичасовые и недельные квоты Z.AI; локальная статистика всех сессий и помощников с учётом кэша и исключением повторных записей. Оценки отделены от остатка подписки.
- Русский / English с сохранением выбора и черновика формы при переключении.
- Предпросмотр без ключей, резервные копии, миграция состояния 0.2 и сохранение исходной точки возврата на Claude.
- © Кибертум со ссылкой на kibertum.ru и ссылка на GitHub.
- Установка без администратора с проверкой SHA256 и ярлыками.

**Установка:** скачайте EXE, `Install.ps1` и `SHA256SUMS.txt` в одну папку; выполните `& .\Install.ps1 -Launch` в PowerShell. EXE также работает без установки. Нужен **.NET 8 Desktop Runtime x64**.

После применения режима откройте новый чат Claude Code и проверьте `/status`. Предупреждения о расходе не останавливают запросы. Локальная стоимость — оценка по тарифам на 11.12.2026, без MCP и других устройств. Акция Flash автоматически перестаёт учитываться после 24.12.2026.

## English

GLM Switch 0.3.0 adds explicit model choices, recommended one-click defaults and GLM Coding Plan usage visibility.

- A simpler Home screen with **Set up recommended defaults**: GLM-5.4 for core work, Flash as the non-forced subagent default, 400K context, 200K compaction, high reasoning and a connection check.
- Pinned Project work, Economy, Complex tasks and Long context presets, with optional advanced settings.
- No automatic upgrades, accidental FlashX/Legal selection or hidden 1M context.
- Live Z.AI five-hour and weekly quota, plus deduplicated local session and subagent usage estimates with cache accounting.
- Startup catalog refresh intersects live API discovery with the current Coding Plan list, preserves pinned choices and exposes real model names in Claude Code’s picker.
- Persistent Russian / English, preserving the draft form when switching languages.
- Redacted previews, backups, v0.2 snapshot migration and reliable restoration of original settings.
- Kibertum website and GitHub links; per-user installation with checksums and shortcuts.

Download the EXE, `Install.ps1` and `SHA256SUMS.txt` together, then run `& .\Install.ps1 -Launch` in PowerShell, or run the EXE as a portable app. Requires **.NET 8 Desktop Runtime x64**. Start a new Claude Code chat after applying settings. Quota warnings do not stop requests; local costs are estimates, not your remaining subscription balance.
