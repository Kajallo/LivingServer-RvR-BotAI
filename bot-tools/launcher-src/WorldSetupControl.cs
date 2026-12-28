using System.Globalization;
using System.Text;
using DAoCLivingServer.Shared;

namespace DAoCLivingServer.Launcher;

/// <summary>The "New world" page (owner 2026-12-28): the guilds and bots of the next world, before it is created. Every change is saved at once.</summary>
internal sealed class WorldSetupControl : UserControl
{
    private readonly string _file;
    private readonly Func<string, bool> _rejected;
    private WorldSetup _setup = new();
    private Dictionary<object, string> _problems = new();
    private List<SetupGuild> _guildRows = [];
    private List<SetupBot> _botRows = [];
    private Dictionary<string, int> _members = new(StringComparer.OrdinalIgnoreCase);
    private SetupGuild? _guild;
    private SetupBot? _bot;
    private bool _showing, _broken;
    private string _saveNote = "";
    private readonly System.Windows.Forms.Timer _saveLater = new() { Interval = 600 };

    private readonly Label _summary = Line(DaocTheme.Muted);
    private readonly DaocTabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly NumericUpDown _perRealm = new() { Minimum = 50, Maximum = WorldSetup.MaxPerRealm, Increment = 50, Width = 80, AccessibleName = "Bots per realm" };

    private readonly DataGridView _guildGrid = new(), _botGrid = new();
    private readonly ComboBox _guildRealmFilter = Combo("Realm filter", 120), _botRealmFilter = Combo("Realm filter", 100), _botGuildFilter = Combo("Guild filter", 180);
    private readonly TextBox _guildSearch = Box("Search guilds", 190), _botSearch = Box("Search bots", 120);
    private readonly CheckBox _guildProblems = Check("To fix only"), _botProblems = Check("To fix only"), _botMine = Check("Mine only");

    private readonly TextBox _guildName = Box("Guild name", 0);
    private readonly ComboBox _guildRealm = Combo("Guild realm", 0), _guildKind = Combo("Guild type", 0), _guildFrom = Combo("Plays from", 0), _guildTo = Combo("Plays until", 0);
    private readonly NumericUpDown _guildSize = new() { AccessibleName = "Members", Minimum = 3, Maximum = 120 };
    private readonly Label _guildProblem = Line(DaocTheme.Danger), _guildHint = Line(DaocTheme.Muted);
    private readonly Control _guildEditor, _botEditor;

    private readonly TextBox _botName = Box("Bot name", 0);
    private readonly ComboBox _botRealm = Combo("Bot realm", 0), _botGender = Combo("Gender", 0), _botClass = Combo("Class", 0), _botRace = Combo("Race", 0), _botBuild = Combo("Spec", 0),
        _botGuild = Combo("Bot guild", 0), _botStyle = Combo("Player type", 0);
    private readonly Label _botProblem = Line(DaocTheme.Danger), _botSpecs = Line(DaocTheme.Muted);

    private sealed record Item(string Label, string Id = "", int Number = 0) { public override string ToString() => Label; }

    public WorldSetupControl(string dataFolder, string invalidNames)
    {
        _file = Path.Combine(dataFolder, WorldSetup.FileName);
        _rejected = EraBotNames.LoadRejected(invalidNames);
        Dock = DockStyle.Fill;
        BackColor = DaocTheme.Void;
        ForeColor = DaocTheme.Text;
        Font = new Font("Segoe UI", 9.5f);

        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(24, 18, 24, 18), BackColor = DaocTheme.Void };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(new Label { Text = "New world", AutoSize = true, Font = new Font("Palatino Linotype", 18f, FontStyle.Bold), ForeColor = DaocTheme.GoldLight, Margin = Padding.Empty }, 0, 0);
        page.Controls.Add(new Label
        {
            Text = "This page prepares a new database. The world you play now stays as it is: its characters, guilds and bots are never changed from here.\r\n" +
                   "1. Add the guilds and bots you want.   2. Press Fill the rest to complete every realm.   3. Create the world (not in this version yet).",
            AutoSize = true, BackColor = DaocTheme.PanelAlt, ForeColor = DaocTheme.Text, Font = new Font("Segoe UI", 9.5f), Padding = new Padding(12, 9, 12, 9), Margin = new Padding(0, 8, 0, 8),
        }, 0, 1);
        _summary.Margin = new Padding(2, 0, 0, 8);
        page.Controls.Add(_summary, 0, 2);

        FlowLayoutPanel tools = Row();
        tools.Margin = new Padding(0, 0, 0, 10);
        tools.Controls.Add(new Label { Text = "Bots per realm", AutoSize = true, ForeColor = DaocTheme.Muted, Margin = new Padding(2, 8, 6, 0) });
        DaocTheme.StyleNumber(_perRealm);
        _perRealm.Margin = new Padding(0, 4, 10, 0);
        tools.Controls.Add(_perRealm);
        tools.Controls.Add(Tool("Fill the rest", 110, FillRest, DaocTheme.Gold));
        tools.Controls.Add(Tool("Clear generated", 124, ClearGenerated));
        tools.Controls.Add(Tool("Paste a list…", 112, PasteList));
        tools.Controls.Add(Tool("Import…", 86, Import));
        tools.Controls.Add(Tool("Export…", 86, Export));
        page.Controls.Add(tools, 0, 3);

        _guildEditor = GuildEditor();
        _botEditor = BotEditor();
        _tabs.TabPages.Add(Tab("Guilds", GuildFilters(), _guildGrid, _guildEditor, ("Name", 34), ("Realm", 15), ("Type", 14), ("Bots", 13), ("Hours", 16), ("", 26)));
        _tabs.TabPages.Add(Tab("Bots", BotFilters(), _botGrid, _botEditor, ("Name", 20), ("Realm", 13), ("Class", 15), ("Race", 14), ("Spec", 30), ("Guild", 28), ("", 22)));
        page.Controls.Add(_tabs, 0, 4);
        Controls.Add(page);
        Wire();
        _saveLater.Tick += (_, _) => SaveNow();
        Reload();
    }

    // ---- building

    private static Label Line(Color color) => new() { AutoSize = true, ForeColor = color, Font = new Font("Segoe UI", 9.5f), Margin = new Padding(0, 4, 0, 0) };

    private static ComboBox Combo(string name, int width)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = name, Font = new Font("Segoe UI", 9.5f), MaxDropDownItems = 16 };
        if (width > 0) combo.Width = width; else combo.Dock = DockStyle.Fill;
        DaocTheme.StyleCombo(combo);
        return combo;
    }

    private static TextBox Box(string name, int width)
    {
        var box = new TextBox { AccessibleName = name, BackColor = DaocTheme.Input, ForeColor = DaocTheme.Text, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.5f) };
        if (width > 0) { box.Width = width; box.PlaceholderText = name; } else box.Dock = DockStyle.Fill;
        return box;
    }

    private static CheckBox Check(string text) => new() { Text = text, AutoSize = true, ForeColor = DaocTheme.Text, Margin = new Padding(4, 6, 8, 0) };

    private static FlowLayoutPanel Row() => new() { Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = Color.Transparent, Margin = Padding.Empty };

    private static RuneButton Tool(string text, int width, Action action, Color? accent = null)
    {
        var button = new RuneButton { Text = text, Accent = accent ?? DaocTheme.Iron, Size = new Size(width, 30), Margin = new Padding(0, 2, 8, 0) };
        button.Click += (_, _) => action();
        return button;
    }

    private static TabPage Tab(string name, Control filters, DataGridView grid, Control editor, params (string Header, int Weight)[] columns)
    {
        var page = new TabPage(name) { BackColor = DaocTheme.StoneDark, ForeColor = DaocTheme.Text, Padding = new Padding(0, 10, 0, 0) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = DaocTheme.StoneDark };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 292));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.VirtualMode = true;
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor = DaocTheme.Panel;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.GridColor = DaocTheme.StoneLight;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = DaocTheme.Panel, ForeColor = DaocTheme.Muted, SelectionBackColor = DaocTheme.Panel, SelectionForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 9f) };
        grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = DaocTheme.Panel, ForeColor = DaocTheme.Text, SelectionBackColor = DaocTheme.StoneLight, SelectionForeColor = Color.White, Font = new Font("Segoe UI", 9.5f) };
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 28;
        grid.RowTemplate.Height = 28;
        grid.Margin = new Padding(0, 8, 12, 0);
        grid.AccessibleName = name;
        foreach (var (header, weight) in columns)
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
        filters.Margin = new Padding(0, 0, 12, 0);
        layout.Controls.Add(filters, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        // with nothing chosen the form gives way to one line of help
        var side = new Panel { Dock = DockStyle.Fill, BackColor = DaocTheme.Panel, Margin = Padding.Empty };
        side.Controls.Add(editor);
        side.Controls.Add(new Label { Text = $"Choose one of the {name.ToLowerInvariant()} in the list to change it, or add a new one.", Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 0), ForeColor = DaocTheme.Muted });
        layout.Controls.Add(side, 1, 0);
        layout.SetRowSpan(side, 2);
        page.Controls.Add(layout);
        return page;
    }

    private Control GuildFilters()
    {
        FlowLayoutPanel row = Row();
        row.Controls.AddRange([_guildRealmFilter, _guildSearch, _guildProblems, Tool("New guild", 92, AddGuild)]);
        return row;
    }

    private Control BotFilters()
    {
        FlowLayoutPanel row = Row();
        row.Controls.AddRange([_botRealmFilter, _botGuildFilter, _botSearch, _botMine, _botProblems, Tool("New bot", 82, AddBot)]);
        return row;
    }

    private static TableLayoutPanel Form(params (string Label, Control Field)[] fields)
    {
        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = DaocTheme.Panel, Padding = new Padding(14, 10, 14, 10), Margin = Padding.Empty, AutoScroll = true };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82));
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        int row = -1;
        foreach (var (label, field) in fields)
        {
            row++;
            form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (label.Length > 0)
            {
                form.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = DaocTheme.Muted, Margin = new Padding(0, 9, 6, 0) }, 0, row);
                field.Margin = new Padding(0, 5, 0, 3);
                form.Controls.Add(field, 1, row);
            }
            else
            {
                if (field is Label text) text.MaximumSize = new Size(250, 0);
                form.Controls.Add(field, 0, row);
                form.SetColumnSpan(field, 2);
            }
        }
        form.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        form.RowCount = row + 2;
        return form;
    }

    private Control GuildEditor()
    {
        DaocTheme.StyleNumber(_guildSize);
        _guildSize.Dock = DockStyle.Fill;
        FlowLayoutPanel buttons = Row();
        buttons.Margin = new Padding(0, 10, 0, 0);
        buttons.Controls.Add(Tool("Show its bots", 112, () => { if (_guild != null) ShowBotsOf(_guild.Name); }));
        buttons.Controls.Add(Tool("Delete", 80, DeleteGuild, DaocTheme.Danger));
        return Form(("Name", _guildName), ("Realm", _guildRealm), ("Type", _guildKind), ("Members", _guildSize), ("Plays from", _guildFrom), ("until", _guildTo), ("", _guildHint), ("", _guildProblem), ("", buttons));
    }

    private Control BotEditor()
    {
        FlowLayoutPanel buttons = Row();
        buttons.Margin = new Padding(0, 10, 0, 0);
        buttons.Controls.Add(Tool("Random name", 112, RandomName));
        buttons.Controls.Add(Tool("Delete", 80, DeleteBot, DaocTheme.Danger));
        return Form(("Name", _botName), ("Realm", _botRealm), ("Class", _botClass), ("Race", _botRace), ("Gender", _botGender), ("Spec", _botBuild), ("", _botSpecs), ("Guild", _botGuild), ("Player", _botStyle),
            ("", _botProblem), ("", buttons));
    }

    private static void Items(ComboBox combo, IEnumerable<Item> items, Predicate<Item> chosen)
    {
        combo.BeginUpdate();
        combo.Items.Clear();
        int at = -1;
        foreach (Item item in items)
        {
            combo.Items.Add(item);
            if (at < 0 && chosen(item)) at = combo.Items.Count - 1;
        }
        combo.SelectedIndex = at;
        combo.EndUpdate();
    }

    private static Item Chosen(ComboBox combo) => combo.SelectedItem as Item ?? new Item("");
    private static readonly Item[] Realms = [new("Albion", "", 1), new("Midgard", "", 2), new("Hibernia", "", 3)];

    private void Wire()
    {
        foreach (ComboBox filter in new[] { _guildRealmFilter, _botRealmFilter })
            Items(filter, Realms.Prepend(new Item("All realms")), i => i.Number == 0);
        _perRealm.ValueChanged += (_, _) => { if (!_showing) { _setup.BotsPerRealm = (int)_perRealm.Value; Changed(); } };

        void Guilds(object? s, EventArgs e) { if (!_showing) ShowGuilds(); }
        void Bots(object? s, EventArgs e) { if (!_showing) ShowBots(); }
        _guildRealmFilter.SelectedIndexChanged += Guilds;
        _guildSearch.TextChanged += Guilds;
        _guildProblems.CheckedChanged += Guilds;
        _botRealmFilter.SelectedIndexChanged += (s, e) => { if (_showing) return; ShowGuildFilter(); ShowBots(); };
        _botGuildFilter.SelectedIndexChanged += Bots;
        _botSearch.TextChanged += Bots;
        _botProblems.CheckedChanged += Bots;
        _botMine.CheckedChanged += Bots;

        _guildGrid.CellValueNeeded += (_, e) => { if (e.RowIndex < _guildRows.Count) e.Value = GuildCell(_guildRows[e.RowIndex], e.ColumnIndex); };
        _botGrid.CellValueNeeded += (_, e) => { if (e.RowIndex < _botRows.Count) e.Value = BotCell(_botRows[e.RowIndex], e.ColumnIndex); };
        _guildGrid.CellFormatting += Colours;
        _botGrid.CellFormatting += Colours;
        _guildGrid.SelectionChanged += (_, _) => { if (!_showing) SelectGuild(_guildGrid.CurrentRow is { Index: >= 0 } r && r.Index < _guildRows.Count ? _guildRows[r.Index] : null); };
        _botGrid.SelectionChanged += (_, _) => { if (!_showing) SelectBot(_botGrid.CurrentRow is { Index: >= 0 } r && r.Index < _botRows.Count ? _botRows[r.Index] : null); };
        _guildGrid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.RowIndex < _guildRows.Count) ShowBotsOf(_guildRows[e.RowIndex].Name); };

        void Guild(Action<SetupGuild> edit) { if (_showing || _guild == null) return; edit(_guild); Changed(); }
        _guildName.TextChanged += (_, _) => Guild(g => _setup.RenameGuild(g, _guildName.Text.Trim()));
        _guildRealm.SelectedIndexChanged += (_, _) => Guild(g => g.Realm = Chosen(_guildRealm).Number);
        _guildKind.SelectedIndexChanged += (_, _) => Guild(g =>
        {
            g.Kind = Chosen(_guildKind).Id;
            g.Size = WorldSetup.Kind(g.Kind).Size;
        });
        _guildSize.ValueChanged += (_, _) => Guild(g => g.Size = (int)_guildSize.Value);
        _guildFrom.SelectedIndexChanged += (_, _) => Guild(g =>
        {
            g.From = Chosen(_guildFrom).Number;
            g.To = g.From < 0 ? -1 : g.To < 0 ? (g.From + 4) % 24 : g.To;
        });
        _guildTo.SelectedIndexChanged += (_, _) => Guild(g => g.To = Chosen(_guildTo).Number);

        void Bot(Action<SetupBot> edit) { if (_showing || _bot == null) return; edit(_bot); _bot.Mine = true; Changed(); }
        _botName.TextChanged += (_, _) => Bot(b => b.Name = WorldSetup.NiceName(_botName.Text));
        _botRealm.SelectedIndexChanged += (_, _) => Bot(b =>
        {
            b.Realm = Chosen(_botRealm).Number;
            if (_setup.Guild(b.Guild)?.Realm != b.Realm) b.Guild = "";
            WorldSetup.Settle(b, Random.Shared);
        });
        _botClass.SelectedIndexChanged += (_, _) => Bot(b => { b.ClassId = Chosen(_botClass).Number; WorldSetup.Settle(b, Random.Shared); });
        _botRace.SelectedIndexChanged += (_, _) => Bot(b => b.RaceId = Chosen(_botRace).Number);
        _botGender.SelectedIndexChanged += (_, _) => Bot(b => b.Gender = Chosen(_botGender).Number);
        _botBuild.SelectedIndexChanged += (_, _) => Bot(b => b.Build = Chosen(_botBuild).Id);
        _botGuild.SelectedIndexChanged += (_, _) => Bot(b => b.Guild = Chosen(_botGuild).Id);
        _botStyle.SelectedIndexChanged += (_, _) => Bot(b => b.Style = Chosen(_botStyle).Id);
    }

    private static void Colours(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.CellStyle == null) return;
        Color? realm = (e.Value as string) switch { "Albion" => Color.FromArgb(225, 116, 105), "Midgard" => Color.FromArgb(124, 161, 215), "Hibernia" => Color.FromArgb(112, 178, 112), _ => null };
        if (realm is { } color) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = color;
        else if (sender is DataGridView grid && e.ColumnIndex == grid.ColumnCount - 1) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = DaocTheme.Danger;
    }

    // ---- showing

    private object GuildCell(SetupGuild g, int column) => column switch
    {
        0 => g.Name, 1 => WorldSetup.RealmName(g.Realm), 2 => WorldSetup.Kind(g.Kind).Label.Split(' ')[0], 3 => $"{_members.GetValueOrDefault(g.Name)} of {g.Size}",
        4 => g.From < 0 ? "Automatic" : $"{g.From:00}:00 to {g.To:00}:00", _ => _problems.GetValueOrDefault(g, ""),
    };

    private object BotCell(SetupBot b, int column) => column switch
    {
        0 => b.Name, 1 => WorldSetup.RealmName(b.Realm), 2 => WorldSetupRules.Class(b.Realm, b.ClassId)?.ClassName ?? "", 3 => WorldSetupRules.RaceName(b.RaceId),
        4 => b.Build.Length == 0 ? "Automatic" : EraBuildCatalog.Default.GetBuild(b.Build)?.Label ?? b.Build, 5 => b.Guild, _ => _problems.GetValueOrDefault(b, ""),
    };

    /// <summary>Reads the file again (when the page opens for the first time, or after an import).</summary>
    private void Reload()
    {
        try { _setup = WorldSetup.Load(_file); _broken = false; _saveNote = ""; }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            // the unreadable file stays as it is until the person changes something; then it is kept beside the new one
            _setup = new WorldSetup();
            _broken = true;
            _saveNote = "The saved setup could not be read: " + ex.Message;
        }
        (_guild, _bot) = (null, null);
        ShowAll();
    }

    /// <summary>Shows a change at once and saves it as soon as the typing pauses.</summary>
    private void Changed()
    {
        _saveLater.Stop();
        _saveLater.Start();
        ShowAll();
    }

    private void SaveNow()
    {
        if (!_saveLater.Enabled) return;
        _saveLater.Stop();
        try
        {
            if (_broken && File.Exists(_file)) File.Move(_file, _file + ".unreadable", true);
            _broken = false;
            _setup.Save(_file);
            _saveNote = "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { _saveNote = "Not saved: " + ex.Message; }
        if (!IsDisposed && !Disposing) ShowSummary();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        SaveNow(); // closing the launcher right after a change
        base.OnHandleDestroyed(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _saveLater.Dispose();
        base.Dispose(disposing);
    }

    private void ShowAll()
    {
        _problems = _setup.Problems();
        _members = _setup.Bots.Where(b => b.Guild.Length > 0).GroupBy(b => b.Guild, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        bool was = _showing;
        _showing = true;
        _perRealm.Value = _setup.BotsPerRealm;
        ShowGuildFilter();
        _showing = was;
        ShowGuilds();
        ShowBots();
        ShowSummary();
    }

    private void ShowSummary()
    {
        string saved = _saveLater.Enabled ? "Saving" : "Saved";
        string realms = string.Join(", ", Realms.Select(r => $"{r.Label} {_setup.Bots.Count(b => b.Realm == r.Number):N0} of {_setup.BotsPerRealm:N0}"));
        _summary.Text = _saveNote.Length > 0 ? _saveNote : _setup.Guilds.Count + _setup.Bots.Count == 0
            ? "The new world is still empty."
            : $"New world: {_setup.Guilds.Count:N0} guilds. Bots: {realms}. " + (_problems.Count == 0 ? saved + "." : _problems.Count == 1 ? saved + ", 1 entry to fix." : $"{saved}, {_problems.Count:N0} entries to fix.");
        _summary.ForeColor = _saveNote.Length > 0 ? DaocTheme.Danger : DaocTheme.Muted;
    }

    private void ShowGuildFilter()
    {
        bool was = _showing;
        _showing = true;
        Item now = Chosen(_botGuildFilter);
        int realm = Chosen(_botRealmFilter).Number;
        Items(_botGuildFilter, _setup.Guilds.Where(g => realm == 0 || g.Realm == realm).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Select(g => new Item(g.Name, g.Name))
            .Prepend(new Item("No guild", "", -1)).Prepend(new Item("All guilds")), i => i == now);
        if (_botGuildFilter.SelectedIndex < 0) _botGuildFilter.SelectedIndex = 0;
        _showing = was;
    }

    private static void Rows(DataGridView grid, int count, int selected)
    {
        int top = grid.FirstDisplayedScrollingRowIndex;
        if (grid.RowCount != count) grid.RowCount = count;
        if (selected >= 0 && selected < count) grid.CurrentCell = grid[0, selected];
        else { grid.CurrentCell = null; grid.ClearSelection(); }
        if (top >= 0 && top < count && (selected < 0 || selected >= top && selected < top + Math.Max(1, grid.DisplayedRowCount(false)))) grid.FirstDisplayedScrollingRowIndex = top;
        grid.Invalidate();
    }

    private void ShowGuilds()
    {
        int realm = Chosen(_guildRealmFilter).Number;
        string text = _guildSearch.Text.Trim();
        // the guild being edited stays in the list even when the change takes it out of the filter
        _guildRows = _setup.Guilds.Where(g => g == _guild || (realm == 0 || g.Realm == realm) && g.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) && (!_guildProblems.Checked || _problems.ContainsKey(g)))
            .OrderBy(g => g.Realm).ThenBy(g => Array.FindIndex(WorldSetup.Kinds, k => k.Id == g.Kind)).ToList();
        _showing = true;
        Rows(_guildGrid, _guildRows.Count, _guild == null ? -1 : _guildRows.IndexOf(_guild));
        _showing = false;
        SelectGuild(_guild);
    }

    private void ShowBots()
    {
        int realm = Chosen(_botRealmFilter).Number;
        Item guild = Chosen(_botGuildFilter);
        string text = _botSearch.Text.Trim();
        _botRows = _setup.Bots.Where(b => b == _bot || (realm == 0 || b.Realm == realm) && (guild.Number == -1 ? b.Guild.Length == 0 : guild.Id.Length == 0 || WorldSetup.Same(b.Guild, guild.Id)) &&
            (text.Length == 0 || b.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) || (WorldSetupRules.Class(b.Realm, b.ClassId)?.ClassName ?? "").StartsWith(text, StringComparison.CurrentCultureIgnoreCase)) &&
            (!_botMine.Checked || b.Mine) && (!_botProblems.Checked || _problems.ContainsKey(b))).ToList();
        _showing = true;
        Rows(_botGrid, _botRows.Count, _bot == null ? -1 : _botRows.IndexOf(_bot));
        _showing = false;
        SelectBot(_bot);
    }

    private void ShowBotsOf(string guild)
    {
        _bot = null;
        _showing = true;
        _botRealmFilter.SelectedIndex = 0;
        _botSearch.Text = "";
        _botMine.Checked = _botProblems.Checked = false;
        ShowGuildFilter();
        _botGuildFilter.SelectedIndex = Math.Max(0, _botGuildFilter.Items.Cast<Item>().ToList().FindIndex(i => i.Id == guild));
        _showing = false;
        ShowBots();
        _tabs.SelectedIndex = 1;
    }

    private static readonly Item[] Hours = Enumerable.Range(0, 24).Select(h => new Item($"{h:00}:00", "", h)).ToArray();

    private void SelectGuild(SetupGuild? guild)
    {
        bool other = guild != _guild;
        _guild = guild;
        _showing = true;
        _guildEditor.Visible = guild != null;
        SetupGuild g = guild ?? new SetupGuild();
        if (other || _guildName.Text.Trim() != g.Name) _guildName.Text = g.Name;
        Items(_guildRealm, Realms, i => i.Number == g.Realm);
        Items(_guildKind, WorldSetup.Kinds.Select(k => new Item(k.Label, k.Id)), i => i.Id == g.Kind);
        var kind = WorldSetup.Kind(g.Kind);
        _guildSize.Minimum = 1;
        _guildSize.Maximum = kind.Max;
        _guildSize.Value = Math.Clamp(g.Size, kind.Min, kind.Max);
        _guildSize.Minimum = kind.Min;
        _guildSize.Enabled = kind.Min != kind.Max;
        Items(_guildFrom, Hours.Prepend(new Item("Automatic", "", -1)), i => i.Number == g.From);
        Items(_guildTo, Hours, i => i.Number == g.To);
        _guildTo.Enabled = g.From >= 0;
        _guildHint.Text = g.Kind switch
        {
            "gank" => "Eight players with a fixed setup, always in RvR.", "big" => "Raids and sieges with its own zerg.", "medium" => "Usually one full group at a time.", _ => "A few friends in small groups.",
        };
        _guildProblem.Text = guild == null ? "" : _problems.GetValueOrDefault(guild, "");
        _showing = false;
    }

    private void SelectBot(SetupBot? bot)
    {
        bool other = bot != _bot;
        _bot = bot;
        _showing = true;
        _botEditor.Visible = bot != null;
        SetupBot b = bot ?? new SetupBot { ClassId = 2, RaceId = 1 };
        if (other || WorldSetup.NiceName(_botName.Text) != b.Name) _botName.Text = b.Name;
        BotCharacterGenerator.Choice? choice = WorldSetupRules.Class(b.Realm, b.ClassId);
        Items(_botRealm, Realms, i => i.Number == b.Realm);
        Items(_botClass, WorldSetupRules.Classes(b.Realm).OrderBy(c => c.ClassName).Select(c => new Item(c.ClassName, "", c.ClassId)), i => i.Number == b.ClassId);
        Items(_botRace, (choice?.Races ?? []).Select(r => new Item(r.Name, "", r.Id)), i => i.Number == b.RaceId);
        Items(_botGender, [new Item("Male", "", 1), new Item("Female", "", 2)], i => i.Number == b.Gender);
        IReadOnlyList<EraBuild> builds = EraBuildCatalog.Default.GetClass(b.ClassId)?.Builds ?? [];
        Items(_botBuild, builds.Select(x => new Item(x.Label, x.Id)).Prepend(new Item("Automatic")), i => i.Id == b.Build);
        _botSpecs.Text = EraBuildCatalog.Default.GetBuild(b.Build) is { } build ? string.Join(", ", build.Specs.Select(s => $"{s.Value} {s.Key}")) : "Chosen when the world is created.";
        Items(_botGuild, _setup.Guilds.Where(g => g.Realm == b.Realm).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Select(g => new Item(g.Name, g.Name)).Prepend(new Item("No guild")), i => WorldSetup.Same(i.Id, b.Guild));
        bool gank = _setup.Guild(b.Guild)?.Kind == "gank";
        Items(_botStyle, WorldSetup.Styles.Select(s => new Item(s.Id.Length == 0 && gank ? "Pro (gank guild)" : s.Label, s.Id)), i => i.Id == b.Style);
        _botStyle.Enabled = !gank;
        _botProblem.Text = bot == null ? "" : _problems.GetValueOrDefault(bot, "");
        _showing = false;
    }

    // ---- actions

    private void AddGuild()
    {
        int realm = Math.Max(1, Chosen(_guildRealmFilter).Number);
        string name = "New guild";
        for (int n = 0; _setup.Guild(name) != null; n++) name = "New guild " + (char)('A' + n % 26) + (n >= 26 ? (char)('a' + n / 26 % 26) : "");
        _guild = new SetupGuild { Name = name, Realm = realm };
        _setup.Guilds.Add(_guild);
        _guildSearch.Text = "";
        Changed();
        _guildName.Focus();
        _guildName.SelectAll();
    }

    private void DeleteGuild()
    {
        if (_guild is not { } guild) return;
        int mine = _setup.Bots.Count(b => b.Mine && WorldSetup.Same(b.Guild, guild.Name)), made = _members.GetValueOrDefault(guild.Name) - mine;
        if (mine + made > 0 && !Ask($"Delete {guild.Name}?", (made > 0 ? $"Its {made} generated bots are deleted too. " : "") + (mine > 0 ? $"Your {mine} bots stay, without a guild." : ""))) return;
        _setup.RemoveGuild(guild);
        _guild = null;
        if (_bot != null && !_setup.Bots.Contains(_bot)) _bot = null;
        Changed();
    }

    private HashSet<string> Taken() => new(_setup.Bots.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);

    private void AddBot()
    {
        SetupGuild? guild = _setup.Guild(Chosen(_botGuildFilter).Id);
        _bot = WorldSetup.NewBot(guild?.Realm ?? Math.Max(1, Chosen(_botRealmFilter).Number), guild?.Name ?? "", 0, "", Taken(), Random.Shared, _rejected);
        _bot.Mine = true;
        _setup.Bots.Add(_bot);
        _botSearch.Text = "";
        Changed();
        _botName.Focus();
        _botName.SelectAll();
    }

    private void RandomName()
    {
        if (_bot is not { } bot) return;
        bot.Name = WorldSetup.NewBot(bot.Realm, "", bot.ClassId, bot.Build, Taken(), Random.Shared, _rejected).Name;
        bot.Mine = true;
        Changed();
    }

    private void DeleteBot()
    {
        if (_bot is not { } bot) return;
        int at = _botRows.IndexOf(bot);
        _setup.Bots.Remove(bot);
        _bot = at + 1 < _botRows.Count ? _botRows[at + 1] : at > 0 ? _botRows[at - 1] : null;
        Changed();
    }

    private void FillRest()
    {
        UseWaitCursor = true;
        try { _setup.Fill(Random.Shared, _rejected); }
        finally { UseWaitCursor = false; }
        Changed();
    }

    private void ClearGenerated()
    {
        int made = _setup.Bots.Count(b => !b.Mine);
        if (made == 0 || !Ask($"Delete the {made:N0} generated bots?", "Guilds and the bots you wrote or changed stay.")) return;
        _setup.ClearGenerated();
        if (_bot != null && !_setup.Bots.Contains(_bot)) _bot = null;
        Changed();
    }

    private bool Ask(string title, string text) => MessageBox.Show(this, text.Trim(), title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;

    private void Import()
    {
        using var open = new OpenFileDialog { Title = "Import guilds and bots", Filter = "World setup or sheet (*.json;*.csv;*.txt)|*.json;*.csv;*.txt" };
        if (open.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (Path.GetExtension(open.FileName).Equals(".json", StringComparison.OrdinalIgnoreCase))
            {
                WorldSetup next = WorldSetup.Parse(File.ReadAllText(open.FileName));
                if (_setup.Guilds.Count + _setup.Bots.Count > 0 && !Ask("Replace the setup?", $"The file has {next.Guilds.Count:N0} guilds and {next.Bots.Count:N0} bots. They take the place of the ones here.")) return;
                _setup = next;
                (_guild, _bot) = (null, null);
                Changed();
                return;
            }
            var (added, updated, skipped) = _setup.AddCsv(File.ReadAllText(open.FileName), Random.Shared);
            Changed();
            MessageBox.Show(this, $"{added:N0} bots added, {updated:N0} updated." + (skipped > 0 ? $" {skipped:N0} rows were left out: no valid name, or a class of another realm." : ""), "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            MessageBox.Show(this, ex.Message, "The file could not be imported", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Export()
    {
        using var save = new SaveFileDialog { Title = "Export guilds and bots", FileName = "world-setup", Filter = "World setup (*.json)|*.json|Sheet of the bots, for Excel (*.csv)|*.csv" };
        if (save.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            bool sheet = Path.GetExtension(save.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);
            File.WriteAllText(save.FileName, sheet ? _setup.ToCsv() : _setup.ToJson(), new UTF8Encoding(sheet));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MessageBox.Show(this, ex.Message, "The file could not be written", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void PasteList()
    {
        using var form = new PasteListForm(_setup);
        if (form.ShowDialog(this) != DialogResult.OK) return;
        var (added, updated, other) = _setup.AddPasted(form.Players, form.Realm, form.GuildName, form.Kind, Random.Shared);
        _guild = _setup.Guild(form.GuildName);
        Changed();
        if (other > 0)
            MessageBox.Show(this, $"{added:N0} bots added, {updated:N0} updated. {other:N0} were left out: their class is of another realm.", "Paste a list", MessageBoxButtons.OK, MessageBoxIcon.Information);
        if (form.GuildName.Length > 0) ShowBotsOf(form.GuildName);
    }
}

/// <summary>
/// The question of the first start (owner 2026-12-28): play the world that is already here, or prepare a new one. Asked once; the marker stays beside
/// the database.
/// </summary>
internal sealed class FirstStartForm : Form
{
    private const string Marker = "first-start-done.txt";

    /// <summary>True when the player wants to prepare a new world.</summary>
    internal static bool Ask(IWin32Window owner, string dataFolder)
    {
        string marker = Path.Combine(dataFolder, Marker);
        if (!Directory.Exists(dataFolder) || File.Exists(marker)) return false;
        using var form = new FirstStartForm();
        bool prepare = form.ShowDialog(owner) == DialogResult.Yes;
        try { File.WriteAllText(marker, "The launcher asked which world to play. Delete this file to be asked again." + Environment.NewLine); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return prepare;
    }

    private FirstStartForm()
    {
        Text = "Welcome";
        Font = new Font("Segoe UI", 9.5f);
        (BackColor, ForeColor) = (DaocTheme.Panel, DaocTheme.Text);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(500, 272);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(24, 18, 24, 18) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        void Choice(string text, string help, DialogResult result, Color accent, int row)
        {
            layout.Controls.Add(new RuneButton { Text = text, Accent = accent, Size = new Size(240, 36), DialogResult = result, Margin = new Padding(0, 0, 0, 4) }, 0, row);
            layout.Controls.Add(new Label { Text = help, AutoSize = true, MaximumSize = new Size(450, 0), ForeColor = DaocTheme.Muted, Margin = new Padding(2, 0, 0, 18) }, 0, row + 1);
        }
        layout.Controls.Add(new Label { Text = "Which world do you want to play?", AutoSize = true, Font = new Font("Palatino Linotype", 16f, FontStyle.Bold), ForeColor = DaocTheme.GoldLight, Margin = new Padding(0, 0, 0, 16) }, 0, 0);
        Choice("Play the world already here", "Guilds and bots are ready. You can start at once.", DialogResult.No, DaocTheme.Gold, 1);
        Choice("Prepare a new world", "Choose the guilds and bots yourself. It will be a new database: the world already here is not changed.", DialogResult.Yes, DaocTheme.Iron, 3);
        layout.Controls.Add(new Label { Text = "You can prepare a new world later too, from the New world page.", AutoSize = true, ForeColor = DaocTheme.Muted, Margin = new Padding(2, 4, 0, 0) }, 0, 5);
        Controls.Add(layout);
        DarkControls.Attach(this);
    }
}

/// <summary>Players pasted as text into one guild.</summary>
internal sealed class PasteListForm : Form
{
    private readonly TextBox _text = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, AcceptsReturn = true, AcceptsTab = true, MaxLength = 0, AccessibleName = "Pasted list" };
    private readonly ComboBox _guild = new() { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill, AccessibleName = "Guild" };
    private readonly ComboBox _realm = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "Realm" };
    private readonly ComboBox _kind = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "Guild type" };
    private readonly Label _found = new() { AutoSize = true, ForeColor = DaocTheme.Muted, MaximumSize = new Size(500, 0), Margin = new Padding(0, 8, 0, 8) };
    private readonly RuneButton _ok = new() { Text = "Add", Accent = DaocTheme.Gold, Size = new Size(120, 32), Enabled = false };
    private readonly WorldSetup _setup;
    private bool _realmChosen;

    internal List<WorldSetup.Pasted> Players { get; private set; } = [];
    internal int Realm => _realm.SelectedIndex + 1;
    internal string GuildName => _guild.Text.Trim();
    internal string Kind => WorldSetup.Kinds[Math.Max(0, _kind.SelectedIndex)].Id;

    public PasteListForm(WorldSetup setup)
    {
        _setup = setup;
        Text = "Paste a list of players";
        Font = new Font("Segoe UI", 9.5f);
        (BackColor, ForeColor) = (DaocTheme.Panel, DaocTheme.Text);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(540, 520);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = new Padding(18, 14, 18, 14) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++) layout.RowStyles.Add(i == 1 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        var help = new Label { Text = "Paste names, one player per line. Class and race are read when they are there; the rest of the text is ignored.", AutoSize = true, MaximumSize = new Size(500, 0), ForeColor = DaocTheme.Muted, Margin = new Padding(0, 0, 0, 8) };
        void Wide(Control c, int row) { layout.Controls.Add(c, 0, row); layout.SetColumnSpan(c, 2); }
        void Field(string label, Control c, int row)
        {
            layout.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = DaocTheme.Muted, Margin = new Padding(0, 8, 0, 0) }, 0, row);
            c.Margin = new Padding(0, 4, 0, 4);
            layout.Controls.Add(c, 1, row);
        }
        (_text.BackColor, _text.ForeColor, _text.BorderStyle) = (DaocTheme.Input, DaocTheme.Text, BorderStyle.FixedSingle);
        Wide(help, 0);
        Wide(_text, 1);
        Wide(_found, 2);
        foreach (ComboBox combo in new[] { _realm, _kind }) DaocTheme.StyleCombo(combo);
        (_guild.BackColor, _guild.ForeColor, _guild.FlatStyle) = (DaocTheme.Input, DaocTheme.Text, FlatStyle.Flat);
        _realm.Items.AddRange(["Albion", "Midgard", "Hibernia"]);
        _realm.SelectedIndex = 0;
        _kind.Items.AddRange(WorldSetup.Kinds.Select(k => (object)k.Label).ToArray());
        _kind.SelectedIndex = 3;
        _guild.Items.AddRange(setup.Guilds.OrderBy(g => g.Name).Select(g => (object)g.Name).ToArray());
        Field("Guild", _guild, 3);
        Field("Realm", _realm, 4);
        Field("Type", _kind, 5);
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
        var cancel = new RuneButton { Text = "Cancel", Accent = DaocTheme.Iron, Size = new Size(96, 32), DialogResult = DialogResult.Cancel };
        _ok.DialogResult = DialogResult.OK;
        buttons.Controls.Add(_ok);
        buttons.Controls.Add(cancel);
        Wide(buttons, 6);
        Controls.Add(layout);
        CancelButton = cancel;
        _text.TextChanged += (_, _) =>
        {
            Players = WorldSetup.ReadPaste(_text.Text);
            var realms = Players.Where(p => p.Realm > 0).GroupBy(p => p.Realm).OrderByDescending(g => g.Count()).ToList();
            if (realms.Count > 0 && !_realmChosen && _setup.Guild(GuildName) == null) _realm.SelectedIndex = realms[0].Key - 1;
            Check();
        };
        _realm.SelectionChangeCommitted += (_, _) => _realmChosen = true;
        _realm.SelectedIndexChanged += (_, _) => Check();
        _guild.TextChanged += (_, _) => Check();
        Check();
        DarkControls.Attach(this);
    }

    private void Check()
    {
        SetupGuild? here = _setup.Guild(GuildName);
        if (here != null)
        {
            _realm.SelectedIndex = here.Realm - 1;
            _kind.SelectedIndex = Array.FindIndex(WorldSetup.Kinds, k => k.Id == here.Kind);
        }
        _realm.Enabled = _kind.Enabled = here == null;
        int known = Players.Count(p => p.ClassId > 0), other = Players.Count(p => p.Realm > 0 && p.Realm != Realm);
        string? bad = GuildName.Length == 0 ? null : WorldSetup.GuildNameProblem(GuildName);
        _found.Text = bad != null ? "Guild: " + bad : Players.Count == 0 ? "No players found yet." :
            $"{Players.Count:N0} players found, {known:N0} with their class: {string.Join(", ", Players.Take(4).Select(p => p.Name))}{(Players.Count > 4 ? "…" : "")}" +
            (other > 0 ? $" {other:N0} are of another realm and stay out." : "");
        _found.ForeColor = bad != null ? DaocTheme.Danger : DaocTheme.Muted;
        _ok.Enabled = bad == null && Players.Count > other;
    }
}
