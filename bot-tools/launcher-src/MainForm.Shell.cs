using System.Data.SQLite;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.Json;

namespace DAoCLivingServer.Launcher;

/// <summary>One entry of the navigation at the left. Not a Button: the dashboard refresh disables every button for a moment.</summary>
internal sealed class NavItem : Control
{
    private bool _selected, _hovered;

    public NavItem(string text)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        Text = text;
        AccessibleName = text;
        AccessibleRole = AccessibleRole.PageTab;
        Font = new Font("Segoe UI", 11f);
        Cursor = Cursors.Hand;
        TabStop = true;
        Height = 42;
        Margin = Padding.Empty;
    }

    internal void SetSelected(bool selected)
    {
        if (_selected == selected) return;
        _selected = selected;
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Focus(); base.OnMouseDown(e); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space)
        {
            OnClick(EventArgs.Empty);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var back = new SolidBrush(_selected ? DaocTheme.PanelAlt : _hovered ? DaocTheme.StoneDark : DaocTheme.Nav);
        e.Graphics.FillRectangle(back, ClientRectangle);
        if (_selected)
        {
            using var mark = new SolidBrush(DaocTheme.Gold);
            e.Graphics.FillRectangle(mark, 0, 0, UiScale.Px(this, 3), Height);
        }
        int left = UiScale.Px(this, 22);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left, Height), _selected ? Color.White : DaocTheme.Parchment,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -4), DaocTheme.Muted, DaocTheme.Nav);
    }
}

/// <summary>The launcher's pages: tab pages without their tab strip; the navigation chooses the page.</summary>
internal sealed class PageHost : TabControl
{
    private const int TcmAdjustRect = 0x1328;

    public PageHost()
    {
        Appearance = TabAppearance.FlatButtons;
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(1, 1);
        Margin = System.Windows.Forms.Padding.Empty;
        TabStop = false;
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == TcmAdjustRect)
        {
            message.Result = 1; // the page fills the whole control, strip and borders included
            return;
        }
        base.WndProc(ref message);
    }
}

/// <summary>A realm on the Home page: bots online of all, gank guilds on, realm colour.</summary>
internal sealed class RealmPanel : Control
{
    private readonly Color _color;
    private int _online, _total;
    private string _line1 = "", _line2 = "";

    public RealmPanel(string realm, Color color)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = realm;
        _color = color;
        Font = new Font("Segoe UI", 10f);
        Dock = DockStyle.Fill;
        Margin = new Padding(0, 0, 14, 0);
    }

    internal void Show(int online, int total, string line1, string line2)
    {
        (_online, _total, _line1, _line2) = (online, total, line1, line2);
        AccessibleName = $"{Text}: {online} of {total} online. {line1}. {line2}";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        int P(int value) => UiScale.Px(this, value);
        using var back = new SolidBrush(DaocTheme.Panel);
        using var edge = new Pen(DaocTheme.StoneLight);
        using var bar = new SolidBrush(_color);
        e.Graphics.FillRectangle(back, ClientRectangle);
        e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        int left = P(18), wide = Math.Max(1, Width - 2 * left);
        using Font title = new("Palatino Linotype", 13f * UiScale.TextFactor, FontStyle.Bold), number = new("Palatino Linotype", 24f * UiScale.TextFactor, FontStyle.Bold);
        const TextFormatFlags near = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding, far = TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(e.Graphics, Text, title, new Rectangle(left, P(12), wide, P(26)), DaocTheme.Text, near);
        e.Graphics.FillRectangle(bar, left, P(43), wide, P(4));
        TextRenderer.DrawText(e.Graphics, _online.ToString("N0"), number, new Rectangle(left, P(56), wide / 2, P(44)), DaocTheme.Text, near);
        TextRenderer.DrawText(e.Graphics, $"online of {_total:N0}", Font, new Rectangle(left, P(101), wide / 2, P(22)), DaocTheme.Muted, near);
        TextRenderer.DrawText(e.Graphics, _line1, Font, new Rectangle(left + wide / 2, P(75), wide - wide / 2, P(22)), DaocTheme.Text, far);
        TextRenderer.DrawText(e.Graphics, _line2, Font, new Rectangle(left + wide / 2, P(101), wide - wide / 2, P(22)), DaocTheme.Text, far);
    }
}

/// <summary>The arena's matches, from the history the Herald keeps (runtime\herald\herald_history.db).</summary>
internal static class ArenaHistory
{
    internal sealed record Match(DateTime When, string A, int RealmA, string B, int RealmB, char Winner, int Seconds, int AliveA, int AliveB, bool ByPlayer);
    internal sealed record Standing(string Guild, string Realm, int Wins, int Losses, string Last);

    internal static string Realm(int realm) => realm switch { 1 => "Albion", 2 => "Midgard", 3 => "Hibernia", _ => "" };

    internal static List<Match> Read(string runtime)
    {
        var matches = new List<Match>();
        string file = Path.Combine(runtime, "herald", "herald_history.db");
        if (!File.Exists(file)) return matches;
        using var connection = new SQLiteConnection(new SQLiteConnectionStringBuilder { DataSource = file, ReadOnly = true, BusyTimeout = 3000 }.ToString());
        connection.Open();
        using var command = new SQLiteCommand("SELECT t, data FROM arena ORDER BY t DESC LIMIT 2000", connection);
        using SQLiteDataReader reader = command.ExecuteReader();
        while (reader.Read())
        {
            try
            {
                using JsonDocument json = JsonDocument.Parse(reader.GetString(1));
                JsonElement g = json.RootElement;
                string Text(string key) => g.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
                int Number(string key) => g.TryGetProperty(key, out JsonElement v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int n) ? n : 0;
                string winner = Text("w");
                matches.Add(new Match(DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(0)).LocalDateTime, Text("a") is { Length: > 0 } a ? a : Text("player"), Number("ra"),
                    Text("b"), Number("rb"), winner.Length > 0 ? winner[0] : ' ', Number("s"), Number("la"), Number("lb"), Text("a").Length == 0));
            }
            catch (JsonException) { /* one unreadable match does not hide the others */ }
        }
        return matches;
    }

    /// <summary>A player's matches are his guild's: a match kept with his name only gets the guild he is in, and its realm.</summary>
    internal static List<Match> UnderGuilds(List<Match> matches, string database)
    {
        var guilds = new Dictionary<string, (string Guild, int Realm)>(StringComparer.Ordinal);
        try
        {
            using var connection = new SQLiteConnection(new SQLiteConnectionStringBuilder { DataSource = database, ReadOnly = true, BusyTimeout = 3000 }.ToString());
            connection.Open();
            using var command = new SQLiteCommand("SELECT c.Name, g.GuildName, c.Realm FROM DOLCharacters c JOIN Guild g ON g.GuildID = c.GuildID", connection);
            using SQLiteDataReader reader = command.ExecuteReader();
            while (reader.Read())
                guilds[reader.GetString(0)] = (reader.GetString(1), Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture));
        }
        catch (SQLiteException) { return matches; }
        return matches.Select(m => m.ByPlayer && guilds.TryGetValue(m.A, out var mine) ? m with { A = mine.Guild, RealmA = mine.Realm } : m).ToList();
    }

    /// <summary>Guilds by wins, then by fewer losses. Pure.</summary>
    internal static List<Standing> Rank(IReadOnlyList<Match> matches)
    {
        var all = new Dictionary<string, (int Realm, int Wins, int Losses, string Last)>(StringComparer.Ordinal);
        void Add(string guild, int realm, bool won, bool lost, string other)
        {
            if (guild.Length == 0) return;
            all.TryGetValue(guild, out var s);
            // matches come newest first: the first one seen is the last played
            string last = s.Last ?? (won ? "Won against " : lost ? "Lost to " : "Draw with ") + other;
            all[guild] = (realm != 0 ? realm : s.Realm, s.Wins + (won ? 1 : 0), s.Losses + (lost ? 1 : 0), last);
        }
        foreach (Match m in matches)
        {
            Add(m.A, m.RealmA, m.Winner == 'a', m.Winner == 'b', m.B);
            Add(m.B, m.RealmB, m.Winner == 'b', m.Winner == 'a', m.A);
        }
        return all.Select(p => new Standing(p.Key, Realm(p.Value.Realm), p.Value.Wins, p.Value.Losses, p.Value.Last))
            .OrderByDescending(s => s.Wins).ThenBy(s => s.Losses).ThenBy(s => s.Guild, StringComparer.CurrentCulture).ToList();
    }
}

internal sealed partial class MainForm
{
    /// <summary>Placeholder until the edition has its own name.</summary>
    internal const string EditionName = "Living Server", EditionLine = "RvR BotAI edition", EditionVersion = "1.0.9";

    private static readonly string[] FrontierZones = ["Forest Sauvage", "Snowdonia", "Pennine Mountains", "Hadrian's Wall", "Uppland", "Yggdra Forest",
        "Jamtland Mountains", "Odin's Gate", "Mount Collory", "Cruachan Gorge", "Breifine", "Emain Macha"];

    private readonly PageHost _pages = new() { Dock = DockStyle.Fill };
    private readonly List<NavItem> _nav = [];
    private readonly RealmPanel _homeAlbion = new("Albion", DaocTheme.Albion), _homeMidgard = new("Midgard", DaocTheme.Midgard), _homeHibernia = new("Hibernia", DaocTheme.Hibernia);
    private readonly Label _homeSubtitle = new() { AutoSize = true, ForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 10f), Margin = new Padding(2, 2, 0, 14) };
    private readonly DataGridView _homeZones = new(), _homeGuilds = new(), _arenaRanking = new(), _arenaMatches = new();
    private readonly Label _arenaNote = new() { AutoSize = true, ForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 10f), Margin = new Padding(2, 2, 0, 14) };
    private Button? _heraldButton;
    private bool _readingArena;

    private static Label Heading(string text, float size = 18f) => new()
    {
        Text = text, AutoSize = true, Font = new Font("Palatino Linotype", size, FontStyle.Bold), ForeColor = DaocTheme.GoldLight, Margin = Padding.Empty,
    };

    /// <summary>The window: navigation at the left, the page, and the bar with the server and PLAY at the bottom of every page.</summary>
    private Control BuildShell()
    {
        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = DaocTheme.Void, Margin = Padding.Empty, Padding = Padding.Empty };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        BuildTabs();
        shell.Controls.Add(BuildNavigation(), 0, 0);
        shell.Controls.Add(_pages, 1, 0);
        Control bar = BuildBar();
        shell.Controls.Add(bar, 0, 1);
        shell.SetColumnSpan(bar, 2);
        return shell;
    }

    private Control BuildNavigation()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, BackColor = DaocTheme.Nav, Margin = Padding.Empty, Padding = new Padding(0, 16, 0, 12) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(Control control, SizeType type = SizeType.AutoSize, float height = 0)
        {
            panel.RowStyles.Add(new RowStyle(type, height));
            panel.Controls.Add(control, 0, panel.RowCount++ - 1);
        }
        panel.RowCount = 1;
        Label name = Heading(EditionName, 15f);
        name.Margin = new Padding(19, 0, 0, 0);
        Row(name);
        Row(new Label { Text = EditionLine, AutoSize = true, ForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 9f), Margin = new Padding(21, 0, 0, 18) });
        for (int index = 0; index < _pages.TabPages.Count; index++)
        {
            int page = index;
            var item = new NavItem(_pages.TabPages[index].Text) { Dock = DockStyle.Fill };
            item.Click += (_, _) => _pages.SelectedIndex = page;
            _nav.Add(item);
            Row(item, SizeType.Absolute, 42);
        }
        Row(new Panel { Margin = Padding.Empty, Height = 1 }, SizeType.Percent, 100);
        Row(new Label { Text = "Version " + EditionVersion, AutoSize = true, ForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 9f), Margin = new Padding(21, 0, 0, 2) });
        var about = new LinkLabel
        {
            Text = "About and credits", AutoSize = true, Font = new Font("Segoe UI", 9f), LinkColor = DaocTheme.Muted, ActiveLinkColor = DaocTheme.GoldLight,
            VisitedLinkColor = DaocTheme.Muted, LinkBehavior = LinkBehavior.HoverUnderline, Margin = new Padding(21, 0, 0, 0),
        };
        about.LinkClicked += (_, _) => _aboutButton.PerformClick();
        Row(about);
        _pages.SelectedIndexChanged += (_, _) => SyncNavigation();
        SyncNavigation();
        return panel;
    }

    private void SyncNavigation()
    {
        for (int index = 0; index < _nav.Count; index++)
            _nav[index].SetSelected(index == Math.Max(0, _pages.SelectedIndex));
    }

    private Control BuildBar()
    {
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = DaocTheme.PanelAlt, Margin = Padding.Empty, Padding = new Padding(18, 0, 14, 0) };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var state = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = new Padding(0, 10, 0, 8), BackColor = Color.Transparent };
        state.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        state.RowStyles.Add(new RowStyle(SizeType.Percent, 46));
        _serverState.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _serverState.Dock = _footer.Dock = DockStyle.Fill;
        _serverState.Padding = _footer.Padding = _serverState.Margin = _footer.Margin = Padding.Empty;
        _serverState.TextAlign = _footer.TextAlign = ContentAlignment.MiddleLeft;
        _footer.BackColor = Color.Transparent;
        _footer.AutoEllipsis = true;
        state.Controls.Add(_serverState, 0, 0);
        state.Controls.Add(_footer, 0, 1);
        bar.Controls.Add(state, 0, 0);

        var buttons = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Anchor = AnchorStyles.Right, BackColor = Color.Transparent, Margin = Padding.Empty };
        _heraldButton = ActionButton("Open Herald", DaocTheme.Iron);
        _heraldButton.Click += async (_, _) => { if (_settings != null) await _settings.ClickAction("action.herald"); };
        foreach (var (button, text, width) in new[] { (_joinFriendButton, "Join friend", 104), (_hostFriendsButton, "Host for friends", 130), (_heraldButton, "Open Herald", 112),
                     (_stopButton, "Stop server", 110), (_startButton, "Start server", 150), (_playButton, "Play", 130) })
        {
            button.Text = text;
            button.Size = new Size(width, 38);
            button.Margin = new Padding(8, 0, 0, 0);
            buttons.Controls.Add(button);
        }
        foreach (Button main in new[] { _startButton, _playButton })
            if (main is RuneButton rune)
            {
                rune.Primary = true;
                rune.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            }
        if (_newClient)
        {
            _joinFriendButton.Enabled = false;
            SetToolTip(_joinFriendButton, "Join Friend is not available for the new client yet. Use the original game's launcher.");
        }
        else
            SetToolTip(_joinFriendButton, "Play in a friend's world over your home network, Tailscale or the internet. Your own server and save are not touched.");
        SetToolTip(_hostFriendsButton, "Let friends join this game's server over your home network or Tailscale, with a password, and set up the firewall for it.");
        bar.Controls.Add(buttons, 1, 0);
        ShowMainButtons();
        return bar;
    }

    /// <summary>START SERVER while it is stopped, STOP and PLAY while it runs or starts: one main button at a time.</summary>
    private void ShowMainButtons()
    {
        string state = _serverState.Text;
        bool running = state.StartsWith("RUNNING", StringComparison.OrdinalIgnoreCase) || state.StartsWith("STARTING", StringComparison.OrdinalIgnoreCase) ||
            state.StartsWith("STOPPING", StringComparison.OrdinalIgnoreCase);
        if (_startButton.Visible == running && IsHandleCreated || !IsHandleCreated)
        {
            _startButton.Visible = !running;
            _stopButton.Visible = running;
            _playButton.Visible = running;
        }
    }

    private static TableLayoutPanel PagePanel(params (SizeType Type, float Size)[] rows)
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length, BackColor = DaocTheme.Void, Padding = new Padding(24, 18, 24, 18), Margin = Padding.Empty };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (type, size) in rows)
            page.RowStyles.Add(new RowStyle(type, size));
        return page;
    }

    /// <summary>A grid with its title, in a panel.</summary>
    private static Control Titled(string title, DataGridView grid, Padding margin)
    {
        var panel = new InsetPanel { Dock = DockStyle.Fill, Margin = margin, Padding = new Padding(16, 12, 16, 12) };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Color.Transparent, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Label heading = Heading(title, 12.5f);
        heading.ForeColor = DaocTheme.Text;
        heading.Margin = new Padding(0, 0, 0, 6);
        layout.Controls.Add(heading, 0, 0);
        layout.Controls.Add(grid, 0, 1);
        panel.Controls.Add(layout);
        return panel;
    }

    private static void PlainGrid(DataGridView grid, params (string Header, int Weight, bool Number)[] columns)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = grid.AllowUserToResizeColumns = false;
        grid.RowHeadersVisible = grid.MultiSelect = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.BackgroundColor = DaocTheme.Panel;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.GridColor = DaocTheme.StoneLight;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = DaocTheme.Panel, ForeColor = DaocTheme.Muted, SelectionBackColor = DaocTheme.Panel, SelectionForeColor = DaocTheme.Muted, Font = new Font("Segoe UI", 9f) };
        grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = DaocTheme.Panel, ForeColor = DaocTheme.Text, SelectionBackColor = DaocTheme.PanelAlt, SelectionForeColor = DaocTheme.Text, Font = new Font("Segoe UI", 10f) };
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 28;
        grid.RowTemplate.Height = 32;
        foreach (var (header, weight, number) in columns)
        {
            var column = new DataGridViewTextBoxColumn { HeaderText = header, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
            if (number) column.DefaultCellStyle.Alignment = column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            else if (grid.Columns.Count > 0) column.DefaultCellStyle.Padding = column.HeaderCell.Style.Padding = new Padding(12, 0, 0, 0);
            grid.Columns.Add(column);
        }
        grid.CellFormatting += (_, e) =>
        {
            Color? color = (e.Value as string) switch
            {
                "Albion" => Color.FromArgb(225, 116, 105), "Midgard" => Color.FromArgb(124, 161, 215), "Hibernia" => Color.FromArgb(112, 178, 112), _ => null,
            };
            if (color is { } realm && e.CellStyle != null) e.CellStyle.ForeColor = e.CellStyle.SelectionForeColor = realm;
        };
    }

    private static void Fill(DataGridView grid, IEnumerable<object[]> rows)
    {
        int top = grid.FirstDisplayedScrollingRowIndex;
        grid.SuspendLayout();
        grid.Rows.Clear();
        foreach (object[] row in rows) grid.Rows.Add(row);
        grid.ClearSelection();
        if (top > 0 && top < grid.Rows.Count) grid.FirstDisplayedScrollingRowIndex = top;
        grid.ResumeLayout();
    }

    private TabPage BuildHomePage()
    {
        var page = new TabPage("Home") { BackColor = DaocTheme.Void, ForeColor = DaocTheme.Text };
        TableLayoutPanel layout = PagePanel((SizeType.AutoSize, 0), (SizeType.AutoSize, 0), (SizeType.Absolute, 136), (SizeType.Percent, 100));
        layout.Controls.Add(Heading("The realms right now"), 0, 0);
        layout.Controls.Add(_homeSubtitle, 0, 1);
        var realms = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty, BackColor = Color.Transparent };
        realms.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _homeHibernia.Margin = Padding.Empty;
        foreach (RealmPanel realm in new[] { _homeAlbion, _homeMidgard, _homeHibernia })
        {
            realms.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            realms.Controls.Add(realm);
        }
        layout.Controls.Add(realms, 0, 2);
        PlainGrid(_homeZones, ("Zone", 40, false), ("Albion", 20, true), ("Midgard", 20, true), ("Hibernia", 20, true));
        PlainGrid(_homeGuilds, ("Guild", 52, false), ("Realm", 26, false), ("Online", 22, true));
        var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 14, 0, 0), BackColor = Color.Transparent };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        lists.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        lists.Controls.Add(Titled("Who is in the frontier", _homeZones, new Padding(0, 0, 14, 0)), 0, 0);
        lists.Controls.Add(Titled("Guilds online", _homeGuilds, Padding.Empty), 1, 0);
        layout.Controls.Add(lists, 0, 3);
        page.Controls.Add(layout);
        return page;
    }

    private void RenderHome(string serverState)
    {
        bool running = serverState.Equals("Running", StringComparison.OrdinalIgnoreCase);
        List<BotRow> online = _bots.Where(bot => bot.IsOnline).ToList();
        foreach (var (panel, realm) in new[] { (_homeAlbion, "Albion"), (_homeMidgard, "Midgard"), (_homeHibernia, "Hibernia") })
        {
            int here = online.Count(bot => bot.Realm == realm), front = online.Count(bot => bot.Realm == realm && FrontierZones.Contains(bot.ZoneName));
            int guilds = online.Where(bot => bot.Realm == realm && bot.Guild != BotProfileText.Missing).Select(bot => bot.Guild).Distinct().Count();
            panel.Show(here, _bots.Count(bot => bot.Realm == realm), $"{front:N0} in the frontier", $"{guilds:N0} guilds online");
        }
        _homeSubtitle.Text = running
            ? $"{DateTime.Now.ToString("dddd d MMMM, HH:mm", CultureInfo.GetCultureInfo("en-US"))}. {online.Count:N0} bots online, bot AI delay {_performanceValue.Text}."
            : "The server is stopped. Start it to bring the realms to life.";
        Fill(_homeZones, FrontierZones.Select(zone => (Zone: zone, Bots: online.Where(bot => bot.ZoneName == zone).ToList())).Where(z => z.Bots.Count > 0)
            .OrderByDescending(z => z.Bots.Count).Select(z => new object[] { z.Zone, z.Bots.Count(b => b.Realm == "Albion"), z.Bots.Count(b => b.Realm == "Midgard"), z.Bots.Count(b => b.Realm == "Hibernia") }));
        Fill(_homeGuilds, online.Where(bot => bot.Guild != BotProfileText.Missing).GroupBy(bot => (bot.Guild, bot.Realm)).OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Guild, StringComparer.CurrentCulture)
            .Take(40).Select(g => new object[] { g.Key.Guild, g.Key.Realm, g.Count() }));
    }

    private TabPage BuildArenaPage()
    {
        var page = new TabPage("Arena") { BackColor = DaocTheme.Void, ForeColor = DaocTheme.Text };
        TableLayoutPanel layout = PagePanel((SizeType.AutoSize, 0), (SizeType.AutoSize, 0), (SizeType.Percent, 55), (SizeType.Percent, 45));
        layout.Controls.Add(Heading("Arena"), 0, 0);
        layout.Controls.Add(_arenaNote, 0, 1);
        PlainGrid(_arenaRanking, ("", 6, true), ("Guild", 32, false), ("Realm", 14, false), ("Wins", 9, true), ("Losses", 9, true), ("Last match", 34, false));
        PlainGrid(_arenaMatches, ("When", 18, false), ("Winner", 28, false), ("Alive", 9, true), ("Loser", 28, false), ("Length", 10, true));
        layout.Controls.Add(Titled("Ranking by wins", _arenaRanking, new Padding(0, 0, 0, 14)), 0, 2);
        layout.Controls.Add(Titled("Latest matches", _arenaMatches, Padding.Empty), 0, 3);
        page.Controls.Add(layout);
        _arenaNote.Text = "Eight against eight, full guild groups only.";
        page.Enter += async (_, _) => await RefreshArenaAsync();
        return page;
    }

    private async Task RefreshArenaAsync()
    {
        if (_readingArena) return;
        _readingArena = true;
        try
        {
            List<ArenaHistory.Match> matches = await Task.Run(() => ArenaHistory.UnderGuilds(ArenaHistory.Read(_root), _database));
            _arenaNote.Text = matches.Count == 0 ? "Eight against eight, full guild groups only. No matches yet." : $"Eight against eight, full guild groups only. {matches.Count:N0} matches played.";
            var realms = _bots.Where(bot => bot.Guild != BotProfileText.Missing).GroupBy(bot => bot.Guild).ToDictionary(g => g.Key, g => g.First().Realm, StringComparer.Ordinal);
            int place = 0;
            Fill(_arenaRanking, ArenaHistory.Rank(matches).Select(s => new object[] { ++place, s.Guild, s.Realm.Length > 0 ? s.Realm : realms.GetValueOrDefault(s.Guild, ""), s.Wins, s.Losses, s.Last }));
            Fill(_arenaMatches, matches.Take(60).Select(m =>
            {
                bool b = m.Winner == 'b';
                return new object[] { m.When.ToString("d MMM HH:mm", CultureInfo.GetCultureInfo("en-US")), (b ? m.B : m.A) + (m.Winner == ' ' ? " (draw)" : ""), b ? m.AliveB : m.AliveA, b ? m.A : m.B, $"{m.Seconds / 60}:{m.Seconds % 60:00}" };
            }));
        }
        catch (Exception ex) { _arenaNote.Text = "The arena history could not be read: " + ex.Message; }
        finally { _readingArena = false; }
    }

    /// <summary>The tools of the Bots page: new bots per realm, passport, delete all, and the refresh countdown.</summary>
    private Control BuildBotTools()
    {
        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, AutoScroll = false, Padding = new Padding(5, 5, 0, 0), BackColor = DaocTheme.Panel, Margin = Padding.Empty };
        foreach (var (realm, name, color) in new[] { (1, "ALBION", Color.FromArgb(225, 116, 105)), (2, "MIDGARD", Color.FromArgb(124, 161, 215)), (3, "HIBERNIA", Color.FromArgb(112, 178, 112)) })
        {
            tools.Controls.Add(new Label { Text = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant()), AutoSize = true, ForeColor = color, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(realm == 1 ? 0 : 12, 7, 4, 0) });
            Control add = RealmGenerateButton(realm, name, DaocTheme.Iron);
            add.Dock = DockStyle.None;
            add.Size = new Size(174, 28);
            tools.Controls.Add(add);
        }
        return tools;
    }

    private Control BuildBotFooter()
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, BackColor = DaocTheme.Panel, Margin = Padding.Empty, Padding = new Padding(0, 5, 5, 0) };
        _deleteAllBotsButton = ActionButton("Delete all bots…", DaocTheme.Danger);
        _deleteAllBotsButton.Size = new Size(140, 28);
        _deleteAllBotsButton.Enabled = false;
        _deleteAllBotsButton.Click += async (_, _) => await DeleteAllBotsAsync();
        row.Controls.Add(_deleteAllBotsButton);
        Button passport = PassportButton();
        passport.Dock = DockStyle.None;
        passport.Size = new Size(160, 28);
        passport.Margin = new Padding(0, 0, 8, 0);
        row.Controls.Add(passport);
        foreach (Label label in new[] { _autoRefreshCountdownValue, _autoRefreshCountdownCaption })
        {
            label.Dock = DockStyle.None;
            label.AutoSize = true;
            label.BackColor = Color.Transparent;
            label.Margin = new Padding(0, 6, 6, 0);
            row.Controls.Add(label);
        }
        return row;
    }
}
