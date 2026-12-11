using System.Drawing;

namespace GLMSwitchApp;

internal sealed class MainForm : Form
{
    internal sealed record Draft(string? Key, ModelProfile Profile, string KeyName, string Secret, int Tab, Rectangle Bounds, FormWindowState WindowState);
    public event Action<string>? LanguageRequested;
    private static readonly Color Ink = Color.FromArgb(27, 38, 55);
    private static readonly Color Muted = Color.FromArgb(83, 98, 119);
    private static readonly Color Accent = Color.FromArgb(38, 83, 220);
    private readonly SettingsSwitcher _switcher = new();
    private readonly ZaiClient _client = new();
    private readonly ModelCatalog _catalog;
    private readonly Label _catalogStatus = Copy("Список моделей будет обновлён при запуске.", 9);
    private readonly ComboBox _keys = Select();
    private readonly ComboBox _language = Select("Русский", "English");
    private readonly ComboBox _preset = Select("Проектная работа — рекомендован", "Экономный — Flash", "Сложная задача — больше мощности", "Большой контекст — выше расход", "Свой профиль");
    private readonly ComboBox _sonnet = Models();
    private readonly ComboBox _opus = Models();
    private readonly ComboBox _haiku = Models();
    private readonly ComboBox _subagent = Models(true);
    private readonly ComboBox _effort = Select("Быстрее · low", "Продуманно · high", "Максимум · max");
    private readonly ComboBox _context = Select("Обычный · 200 тыс.", "Расширенный · 400 тыс.", "Максимальный · 1 млн");
    private readonly NumericUpDown _compact = new() { Minimum = 100000, Maximum = 1000000, Increment = 50000, ThousandsSeparator = true, Dock = DockStyle.Fill };
    private readonly CheckBox _force = new() { Text = "Использовать эту модель для всех помощников", AutoSize = true };
    private readonly TextBox _name = new() { Dock = DockStyle.Fill, PlaceholderText = "Например, личный" };
    private readonly TextBox _secret = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = true, PlaceholderText = "Ключ Personal Coding Plan" };
    private readonly Label _currentTitle = Copy("Состояние ещё не прочитано", 17, true);
    private readonly Label _currentDetails = Copy("");
    private readonly Label _connection = Copy("Подключение ещё не проверено.");
    private readonly Label _profileSummary = Copy("");
    private readonly Label _notice = new() { Dock = DockStyle.Fill, ForeColor = Muted, Padding = new Padding(3, 10, 3, 0), AutoSize = false };
    private readonly TextBox _quota = new() { Multiline = true, ReadOnly = true, WordWrap = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _usageSummary = new() { Multiline = true, ReadOnly = true, WordWrap = true, BorderStyle = BorderStyle.None, BackColor = Color.White, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    private readonly DataGridView _usageTable = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AllowUserToResizeRows = false };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Padding = new Point(15, 8) };
    private readonly List<Button> _buttons = [];
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 60000 };
    private Control _advanced = null!;
    private bool _loading;
    private bool _busy;
    private readonly bool _refreshOnStart;

    public MainForm(Draft? draft = null, SettingsSwitcher? switcher = null, ModelCatalog? catalog = null)
    {
        if (switcher is not null) _switcher = switcher;
        _catalog = catalog ?? new ModelCatalog();
        _refreshOnStart = switcher is null || catalog is not null;
        ModelCatalog.Current = _catalog.ReadCache();
        Text = "GLM Switch 0.3.0";
        Font = new Font("Segoe UI", 10F); ForeColor = Ink; BackColor = Color.FromArgb(244, 246, 249);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(800, 750); MinimumSize = new Size(740, 680);
        StartPosition = FormStartPosition.CenterScreen;
        using var icon = typeof(MainForm).Assembly.GetManifestResourceStream("GLMSwitchApp.glm-switch.ico");
        if (icon is not null) Icon = new Icon(icon);
        var root = Column(); root.Dock = DockStyle.Fill; root.AutoSize = false; root.Padding = new Padding(22); root.RowCount = 5;
        root.RowStyles.Add(new(SizeType.Absolute, 55)); root.RowStyles.Add(new(SizeType.Absolute, 45));
        root.RowStyles.Add(new(SizeType.Percent, 100)); root.RowStyles.Add(new(SizeType.Absolute, 70)); root.RowStyles.Add(new(SizeType.Absolute, 30)); Controls.Add(root);
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        header.ColumnStyles.Add(new(SizeType.Percent, 100)); header.ColumnStyles.Add(new(SizeType.Absolute, 145));
        var title = Copy("GLM Switch", 23, true); title.Margin = Padding.Empty; header.Controls.Add(title, 0, 0);
        _language.Name = "Language"; _keys.Name = "SavedKeys"; _name.Name = "KeyNameInput"; _secret.Name = "SecretInput";
        _language.AccessibleName = "Language / Язык"; _language.Anchor = AnchorStyles.Right; _language.Dock = DockStyle.None; _language.Width = 135;
        _language.SelectedIndex = UiText.Language == "en" ? 1 : 0; header.Controls.Add(_language, 1, 0); root.Controls.Add(header, 0, 0);
        var keyRow = Grid(130); Row(keyRow, "Ключ Z.AI", _keys); root.Controls.Add(keyRow, 0, 1);
        root.Controls.Add(_tabs, 0, 2); root.Controls.Add(_notice, 0, 3);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        AddLink(footer, "© 2026 Кибертум", "https://kibertum.ru"); AddLink(footer, "GitHub ↗", "https://github.com/Kibertum/glm-switch"); root.Controls.Add(footer, 0, 4);
        BuildHome(); BuildUsage(); BuildSettings(); BuildKeys();
        _keys.SelectedIndexChanged += async (_, _) => { if (!_loading) { LoadProfile(); RefreshStatus(); await RefreshCatalog(); if (_tabs.SelectedIndex == 1) await RefreshUsage(); } };
        _preset.SelectedIndexChanged += (_, _) => { if (!_loading && _preset.SelectedIndex >= 0 && _preset.SelectedIndex < ModelProfile.Presets.Length) SetProfile(ModelProfile.Presets[_preset.SelectedIndex]); };
        foreach (var box in new[] { _sonnet, _opus, _haiku, _subagent, _effort, _context }) box.SelectedIndexChanged += (_, _) => Changed();
        _force.CheckedChanged += (_, _) => Changed(); _compact.ValueChanged += (_, _) => Changed();
        _tabs.SelectedIndexChanged += async (_, _) => { if (_tabs.SelectedIndex == 1) await RefreshUsage(); };
        _timer.Tick += async (_, _) => { if (_tabs.SelectedIndex == 1 && !_busy) await RefreshUsage(); };
        FormClosed += (_, _) => { _timer.Dispose(); _client.Dispose(); _catalog.Dispose(); };
        try
        {
            ReloadKeys(draft?.Key); LoadProfile(); RefreshStatus();
            if (draft is not null) { SetProfile(draft.Profile); _name.Text = draft.KeyName; _secret.Text = draft.Secret; StartPosition = FormStartPosition.Manual; Bounds = draft.Bounds; WindowState = draft.WindowState; _tabs.SelectedIndex = draft.Tab; }
            Localize();
        }
        catch (Exception ex) { ShowError(ex); }
        _language.SelectedIndexChanged += (_, _) => { if (!_busy && _language.SelectedIndex >= 0) LanguageRequested?.Invoke(_language.SelectedIndex == 1 ? "en" : "ru"); };
        if (switcher is null) _timer.Start();
    }
    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_refreshOnStart) await RefreshCatalog();
    }
    public Draft CaptureDraft() => new(_keys.SelectedItem as string, CurrentProfile(), _name.Text, _secret.Text, _tabs.SelectedIndex, WindowState == FormWindowState.Normal ? Bounds : RestoreBounds, WindowState);
    private static void AddLink(Control parent, string label, string url)
    {
        var link = new LinkLabel { Text = label, AutoSize = true, LinkColor = Muted, ActiveLinkColor = Accent, Margin = new Padding(0, 0, 20, 0) };
        link.Links.Add(0, label.Length, url);
        link.LinkClicked += (_, _) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); parent.Controls.Add(link);
    }
    private void Localize()
    {
        void Visit(Control control)
        {
            if (control == _keys) { control.AccessibleName = UiText.T("Ключ Z.AI"); return; }
            if (control == _language || control == _name || control == _secret) return;
            if (control is not ComboBox) control.Text = UiText.T(control.Text);
            if (control.AccessibleName is not null) control.AccessibleName = UiText.T(control.AccessibleName);
            if (control is ComboBox box)
            {
                var i = box.SelectedIndex;
                for (var n = 0; n < box.Items.Count; n++) box.Items[n] = UiText.T(box.Items[n]?.ToString() ?? "");
                box.SelectedIndex = -1; box.SelectedIndex = i;
            }
            foreach (Control child in control.Controls) Visit(child);
        }
        var previous = _loading; _loading = true; Visit(this);
        _name.PlaceholderText = UiText.T("Например, личный"); _secret.PlaceholderText = UiText.T("Ключ Personal Coding Plan");
        foreach (DataGridViewColumn column in _usageTable.Columns) column.HeaderText = UiText.T(column.HeaderText);
        _loading = previous;
    }
    private void BuildHome()
    {
        var stack = Page("Главная");
        var current = Card(); Add(current, Copy("СЕЙЧАС В CLAUDE CODE", 9, true)); Add(current, _currentTitle); Add(current, _currentDetails); Add(current, _connection); Add(current, _catalogStatus); stack.Controls.Add(current);
        var recommended = Card();
        Add(recommended, Copy("Разработка больших проектов", 17, true));
        Add(recommended, Copy("GLM-5.4 для основной работы; Flash для быстрых задач."));
        var benefits = Copy("Размышления High; окно автосжатия 200 тыс. токенов.\r\nFlash для помощников по умолчанию, без принудительного ограничения.\r\nЭкономный режим доступен отдельно в настройках.");
        benefits.Margin = new Padding(0, 12, 0, 14); Add(recommended, benefits);
        var actions = Actions();
        AddButton(actions, "Настроить по умолчанию", async () =>
        {
            if (_keys.SelectedItem is not string key) { _tabs.SelectedIndex = 3; _notice.Text = "Сначала добавьте ключ Personal Coding Plan на вкладке «Ключи»."; return; }
            SetProfile(ModelProfile.Recommended);
            _switcher.SwitchToGlm(key, null, null, ModelProfile.Recommended); RefreshStatus();
            _notice.Text = UiText.T("Проектный режим настроен. Проверяем подключение…");
            try
            {
                await _client.VerifyAsync(_switcher.GetApiKey(key), ModelProfile.Recommended);
                _connection.Text = $"Подключение к GLM-5.4 и Flash проверено · {DateTime.Now:HH:mm}.";
                _notice.Text = "Готово. Модели отвечают. Откройте новый чат Claude Code; /model покажет доступный выбор.";
            }
            catch (Exception ex)
            {
                _connection.Text = "Профиль сохранён; подключение пока не подтверждено.";
                _notice.Text = "Настройки сохранены. " + ex.Message;
            }
        }, true);
        AddButton(actions, "Вернуть Claude", async () => { var result = _switcher.SwitchToClaude(); RefreshStatus(); _notice.Text = result; await Task.CompletedTask; });
        Add(recommended, actions); stack.Controls.Add(recommended);

    }
    private void BuildSettings()
    {
        var stack = Page("Настройки"); var card = Card();
        Add(card, Copy("Выберите режим работы", 17, true)); Add(card, _preset); Add(card, _profileSummary);
        var toggle = new CheckBox { Text = "Показать дополнительные параметры", AutoSize = true, Margin = new Padding(0, 16, 0, 10) }; Add(card, toggle);
        var grid = Grid(240); _advanced = grid; grid.Visible = false;
        Row(grid, "Основной чат · Sonnet", _sonnet); Row(grid, "Сложные задачи · Opus", _opus); Row(grid, "Быстрые запросы · Haiku", _haiku);
        Row(grid, "Модель помощников", _subagent); Row(grid, "Все помощники", _force);
        Row(grid, "Глубина размышлений", _effort); Row(grid, "Размер контекста", _context); Row(grid, "Сжимать историю у границы", _compact); Add(card, grid);
        toggle.CheckedChanged += (_, _) => grid.Visible = toggle.Checked;
        var actions = Actions();
        AddButton(actions, "Применить этот режим", async () => { var result = _switcher.SwitchToGlm(_keys.SelectedItem as string, null, null, CurrentProfile()); RefreshStatus(); _notice.Text = result; await Task.CompletedTask; }, true);
        AddButton(actions, "Проверить подключение", async () =>
        {
            var results = await _client.VerifyAsync(_switcher.GetApiKey(_keys.SelectedItem as string), CurrentProfile());
            _notice.Text = string.Join("; ", results); _connection.Text = $"Доступность выбранных моделей проверена · {DateTime.Now:HH:mm}.";
        });
        Add(card, actions);
        var details = Actions(); AddButton(details, "Посмотреть изменения", async () => { ShowPreview(); await Task.CompletedTask; }); Add(card, details);
        var refresh = Actions(); AddButton(refresh, "Обновить список моделей", RefreshCatalogCore); Add(card, refresh);
        Add(card, Copy("Sonnet, Opus и Haiku — названия ролей в Claude Code. Здесь им назначаются реальные модели GLM. Проверка подключения делает короткий запрос и расходует немного квоты.", 9)); stack.Controls.Add(card);
    }
    private void BuildUsage()
    {
        var page = new TabPage("Расход") { BackColor = Color.White, Padding = new Padding(18) }; _tabs.TabPages.Add(page);
        var layout = Column(); layout.AutoSize = false; layout.Dock = DockStyle.Fill; layout.RowCount = 5;
        layout.RowStyles.Add(new(SizeType.Absolute, 115)); layout.RowStyles.Add(new(SizeType.Absolute, 30)); layout.RowStyles.Add(new(SizeType.Percent, 100)); layout.RowStyles.Add(new(SizeType.Absolute, 145)); layout.RowStyles.Add(new(SizeType.AutoSize)); page.Controls.Add(layout);
        _quota.Text = "Остаток ещё не запрошен у Z.AI."; layout.Controls.Add(_quota, 0, 0); layout.Controls.Add(Copy("Сегодня на этом компьютере", 12, true), 0, 1);
        foreach (var (name, weight) in new[] { ("Модель", 160), ("Ответы", 65), ("Вход", 100), ("Кэш", 100), ("Выход", 95), ("Кредиты ≈", 90) }) _usageTable.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        _usageTable.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(238, 242, 248); _usageTable.EnableHeadersVisualStyles = false;
        _usageTable.DefaultCellStyle.SelectionBackColor = Color.FromArgb(225, 233, 255); _usageTable.DefaultCellStyle.SelectionForeColor = Ink;
        layout.Controls.Add(_usageTable, 0, 2); layout.Controls.Add(_usageSummary, 0, 3);
        var actions = Actions(); AddButton(actions, "Обновить", RefreshUsageCore); layout.Controls.Add(actions, 0, 4);
    }
    private void BuildKeys()
    {
        var stack = Page("Ключи"); var card = Card(); Add(card, Copy("Добавить ключ Z.AI", 17, true));
        Add(card, Copy("Нужен ключ со вкладки Personal Coding Plan на z.ai. Ключ Standard API использует другой биллинг."));
        var grid = Grid(130); Row(grid, "Название", _name); Row(grid, "API-ключ", _secret); Add(card, grid);
        var actions = Actions();
        AddButton(actions, "Сохранить ключ", async () => { _switcher.SaveKey(_name.Text, _secret.Text); var name = _name.Text.Trim(); _secret.Clear(); ReloadKeys(name); LoadProfile(); RefreshStatus(); _tabs.SelectedIndex = 0; await RefreshCatalogCore(); _notice.Text = "Ключ сохранён. Нажмите «Настроить по умолчанию» на главном экране."; }, true);
        AddButton(actions, "Удалить выбранный", async () =>
        {
            if (_keys.SelectedItem is not string key) throw new InvalidOperationException("Выберите ключ.");
            if (MessageBox.Show(this, UiText.T($"Удалить сохранённый ключ «{key}»? Активный ключ останется в Claude Code до переключения."), UiText.T("Удаление ключа"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _switcher.RemoveKey(key); ReloadKeys(); LoadProfile(); RefreshStatus(); await Task.CompletedTask;
        });
        Add(card, actions); stack.Controls.Add(card);
        var info = Card(); Add(info, Copy("Как хранится ключ", 12, true)); Add(info, Copy("Сохранённые ключи зашифрованы Windows DPAPI. Активный ключ находится открыто в settings.json — это требуется Claude Code. Резервные копии также могут содержать ключи: не публикуйте их.", 9)); stack.Controls.Add(info);
    }
    private static TableLayoutPanel Column() { var c = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty }; c.ColumnStyles.Add(new(SizeType.Percent, 100)); return c; }
    private static TableLayoutPanel Card() { var c = Column(); c.BackColor = Color.White; c.Padding = new Padding(18); c.Margin = new Padding(0, 0, 0, 12); return c; }
    private static Label Copy(string text, float size = 10, bool bold = false) => new() { Text = text, AutoSize = true, Dock = DockStyle.Fill, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = bold ? Ink : Muted, Margin = new Padding(0, 0, 0, 8), MaximumSize = new Size(640, 0) };
    private static void Add(TableLayoutPanel panel, Control control) { var row = panel.RowCount++; panel.RowStyles.Add(new(SizeType.AutoSize)); panel.Controls.Add(control, 0, row); if (control is Label l) { panel.SizeChanged += (_, _) => l.MaximumSize = new Size(Math.Max(100, panel.ClientSize.Width - panel.Padding.Horizontal), 0); } }
    private FlowLayoutPanel Page(string name)
    {
        var page = new TabPage(name) { BackColor = BackColor }; _tabs.TabPages.Add(page);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(12) }; page.Controls.Add(flow);
        void Fit()
        {
            var width = Math.Max(200, flow.ClientSize.Width - flow.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
            foreach (Control child in flow.Controls) { child.MaximumSize = new Size(width, 0); child.MinimumSize = new Size(width, 0); child.Width = width; }
        }
        flow.ClientSizeChanged += (_, _) => Fit(); flow.ControlAdded += (_, _) => Fit(); return flow;
    }
    private static TableLayoutPanel Grid(int labelWidth)
    {
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 8, 0, 8) };
        grid.ColumnStyles.Add(new(SizeType.Absolute, labelWidth)); grid.ColumnStyles.Add(new(SizeType.Percent, 100)); return grid;
    }
    private static void Row(TableLayoutPanel grid, string label, Control control)
    {
        var i = grid.RowCount++; grid.RowStyles.Add(new(SizeType.AutoSize)); var caption = Copy(label); caption.Anchor = AnchorStyles.Left; caption.Dock = DockStyle.None; caption.MaximumSize = new Size((int)grid.ColumnStyles[0].Width - 10, 0); caption.Margin = new Padding(0, 7, 10, 7); grid.Controls.Add(caption, 0, i);
        control.Margin = new Padding(0, 4, 0, 4); control.AccessibleName = label; grid.Controls.Add(control, 1, i);
    }
    private static ComboBox Select(params string[] values) { var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, IntegralHeight = true, DropDownHeight = 200 }; box.Items.AddRange(values); return box; }
    private static ComboBox Models(bool inherit = false) => Select((inherit ? new[] { "inherit" } : Array.Empty<string>()).Concat(ModelCatalog.Current.Models).ToArray());
    private static FlowLayoutPanel Actions() => new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 6) };
    private void AddButton(FlowLayoutPanel row, string text, Func<Task> action, bool primary = false)
    {
        var b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(0, 42), Padding = new Padding(14, 6, 14, 6), Margin = new Padding(0, 0, 10, 8), FlatStyle = FlatStyle.Flat, BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(204, 213, 226);
        b.Click += async (_, _) => await Run(action); row.Controls.Add(b); _buttons.Add(b);
    }
    private void Changed()
    {
        if (_loading) return; _loading = true; _preset.SelectedIndex = ModelProfile.Presets.Length; _loading = false; UpdateSummary();
    }
    private ModelProfile CurrentProfile() => new(_preset.SelectedIndex >= 0 && _preset.SelectedIndex < ModelProfile.Presets.Length ? ModelProfile.Presets[_preset.SelectedIndex].Name : "Свой профиль", _sonnet.Text, _opus.Text, _haiku.Text, _subagent.Text, _force.Checked, new[] { "low", "high", "max" }[Math.Max(0, _effort.SelectedIndex)], new[] { 200000, 400000, 1000000 }[Math.Max(0, _context.SelectedIndex)], (int)_compact.Value);
    private void SetProfile(ModelProfile p)
    {
        p.Validate(false); _loading = true;
        foreach (var (box, id) in new[] { (_sonnet, p.Sonnet), (_opus, p.Opus), (_haiku, p.Haiku), (_subagent, p.Subagent) })
            if (!box.Items.Contains(id)) box.Items.Add(id);
        _sonnet.SelectedItem = p.Sonnet; _opus.SelectedItem = p.Opus; _haiku.SelectedItem = p.Haiku; _subagent.SelectedItem = p.Subagent;
        _force.Checked = p.ForceSubagents; _effort.SelectedIndex = Array.IndexOf(new[] { "low", "high", "max" }, p.Effort); _context.SelectedIndex = Array.IndexOf(new[] { 200000, 400000, 1000000 }, p.ContextTokens); _compact.Value = p.CompactTokens;
        var i = Array.FindIndex(ModelProfile.Presets, preset => preset == p); _preset.SelectedIndex = i >= 0 ? i : ModelProfile.Presets.Length;
        _loading = false; UpdateSummary();
    }
    private void UpdateSummary()
    {
        var p = CurrentProfile();
        _profileSummary.Text = _preset.SelectedIndex switch
        {
            0 => "GLM-5.4 для основной работы, High вместо Max. Flash для быстрых запросов и помощников по умолчанию; явный выбор модели помощника сохраняется. Контекст 400K, окно сжатия 200K.",
            1 => "Flash для чата и всех помощников. Экономный режим для ограниченных задач; качество на больших проектах нужно оценивать отдельно.",
            2 => "GLM-5.4 с Max для архитектуры и сложной отладки. Расход выше проектного режима.",
            3 => "GLM-5.4 с историей до миллиона токенов. Для задач, которым действительно нужен большой контекст; длинные сессии расходуют заметно больше квоты.",
            _ => $"Основная модель: {p.Sonnet}. Помощники: {p.Subagent}. Контекст {p.ContextTokens:N0}, сжатие {p.CompactTokens:N0}."
        };
        Localize();
    }
    private void ShowPreview()
    {
        var preview = UiText.T(_switcher.Preview(CurrentProfile()));
        using var dialog = new Form { Text = UiText.T("Изменения настроек · ключи скрыты"), StartPosition = FormStartPosition.CenterParent, Size = new Size(760, 580), MinimumSize = new Size(600, 400) };
        dialog.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = preview, Font = new Font("Consolas", 10F) }); dialog.ShowDialog(this);
    }
    private void LoadProfile() => SetProfile(_switcher.LoadProfile(_keys.SelectedItem as string));
    private void ReloadKeys(string? selected = null)
    {
        _loading = true; _keys.Items.Clear(); _keys.Items.AddRange(_switcher.GetKeyNames().ToArray()); _keys.SelectedItem = selected ?? _switcher.GetActiveKeyName(); if (_keys.SelectedIndex < 0 && _keys.Items.Count > 0) _keys.SelectedIndex = 0; _loading = false;
    }
    private void RefreshStatus()
    {
        var status = _switcher.GetStatus(); var config = status.Configuration;
        _currentTitle.Text = status.Mode.StartsWith("GLM") ? "Настроен GLM" : status.Mode;
        var model = config.GetValueOrDefault("ANTHROPIC_DEFAULT_SONNET_MODEL");
        _currentDetails.Text = status.Mode.StartsWith("GLM") ? $"Основная модель: {model ?? "не определена"}.\r\n" + (config.GetValueOrDefault("CLAUDE_CODE_AUTO_COMPACT_WINDOW") == "1000000" ? "Большая история до 1 млн токенов — повышенный расход." : $"Окно сжатия истории: {config.GetValueOrDefault("CLAUDE_CODE_AUTO_COMPACT_WINDOW") ?? "автоматически"} токенов.") : "Можно включить рекомендуемый режим GLM или продолжить работу с текущим провайдером.";
        _connection.Text = "Это настройки новых чатов. Текущую модель работающего чата показывает /status.";
        _notice.Text = status.Warnings.Any(w => w.Contains("каталог")) ? "Обнаружена неподходящая модель в старых настройках. Кнопка «Настроить по умолчанию» исправит профиль." : "После смены провайдера откройте новый чат Claude Code. Другие настройки проекта могут иметь приоритет.";
        Localize();
    }
    private async Task RefreshCatalog() { if (!_busy) await Run(RefreshCatalogCore); }

    private async Task RefreshCatalogCore()
    {
        _catalogStatus.Text = UiText.T("Обновляем список моделей из API Z.AI и Coding Plan…");
        ModelCatalogSnapshot snapshot;
        try { snapshot = await _catalog.RefreshAsync(_switcher.GetApiKey(_keys.SelectedItem as string)); }
        catch (InvalidOperationException)
        {
            snapshot = _catalog.ReadCache() with { Error = "Для обновления списка моделей добавьте ключ Personal Coding Plan." };
        }
        if (IsDisposed) return;
        ModelCatalog.Current = snapshot;
        var wasLoading = _loading; _loading = true;
        foreach (var box in new[] { _sonnet, _opus, _haiku, _subagent })
        {
            var selected = box.SelectedItem as string;
            box.Items.Clear();
            if (box == _subagent) box.Items.Add("inherit");
            box.Items.AddRange(snapshot.Models);
            // A catalog refresh must not silently change a pinned draft, even if a model disappeared.
            if (selected is not null && !box.Items.Contains(selected)) box.Items.Add(selected);
            box.SelectedItem = selected;
        }
        _loading = wasLoading;
        _catalogStatus.Text = UiText.T(snapshot.Describe());
        if (snapshot.Error is not null) _notice.Text = UiText.T(snapshot.Error);
        Localize();
    }
    private async Task RefreshUsage() { if (!_busy) await Run(RefreshUsageCore); }
    private async Task RefreshUsageCore()
    {
        var name = _keys.SelectedItem as string; _quota.Text = UiText.T("Получаем остаток подписки у Z.AI…");
        var local = Task.Run(() => UsageService.ReadLocal(ClaudePaths.Projects));
        try { _quota.Text = (await _client.GetQuotaAsync(_switcher.GetApiKey(name))).Describe(); }
        catch (Exception ex) { _quota.Text = $"Квота недоступна · {DateTime.Now:HH:mm}\r\n" + ex.Message + "\r\nОстаток неизвестен; оценка по журналам его не заменяет."; }
        var usage = await local; _usageTable.Rows.Clear();
        foreach (var m in usage.Today) _usageTable.Rows.Add(m.Model, m.Responses.ToString("N0"), m.Input.ToString("N0"), m.Cached.ToString("N0"), m.Output.ToString("N0"), m.EstimatedCredits.ToString("N1"));
        var input = usage.Today.Sum(m => m.Input); var cached = usage.Today.Sum(m => m.Cached);
        _usageSummary.Text = $"Все проекты: {usage.Files} файлов с ответами, из них {usage.SubagentFiles} помощников.\r\nЗа последние 5 часов: ≈{usage.LastFiveHours.Sum(m => m.EstimatedCredits):N1} кредитов. За 15 минут: ≈{usage.Last15MinutesCredits:N1}.\r\n" +
            (input + cached > 0 ? $"Доля кэша: {(decimal)cached / (input + cached):P1}; кэш тоже расходует квоту.\r\n" : "Сегодня ответов пока нет.\r\n") +
            (usage.Last15MinutesCredits >= 3000 ? "Высокий темп расхода — проверьте параллельные чаты и помощников.\r\n" : "") +
            $"Квота — для выбранного ключа. Оценка — для всех локальных журналов, без MCP и других устройств. Обновлено {usage.UpdatedAt:HH:mm}.\r\n" +
            $"Тарифы проверены 11.12.2026; учтены пик UTC+8 и акция Flash до 24.12. Пропущено: {usage.SkippedFiles} файлов, {usage.InvalidLines} строк; без тарифа: {usage.UnknownPriceResponses} ответов.\r\nАвтообновление раз в минуту на этой вкладке. Предупреждения не останавливают запросы.";
        Localize();
    }
    private async Task Run(Func<Task> action)
    {
        if (_busy) return; _busy = true; UseWaitCursor = true; foreach (var button in _buttons) button.Enabled = false;
        _keys.Enabled = false; _language.Enabled = false; _preset.Enabled = false; _advanced.Enabled = false;
        try { await action(); } catch (Exception ex) { ShowError(ex); }
        finally { _busy = false; UseWaitCursor = false; _keys.Enabled = true; _language.Enabled = true; _preset.Enabled = true; _advanced.Enabled = true; foreach (var button in _buttons) button.Enabled = true; Localize(); }
    }
    private void ShowError(Exception ex) => _notice.Text = UiText.T(ex is System.Text.Json.JsonException ? "Не удалось прочитать настройки: некорректный JSON. Файл не изменён." : ex.Message);
}
