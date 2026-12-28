using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Reflection;

namespace DAoCLivingServer.Launcher;

internal static class DaocTheme
{
    internal static readonly Color Nav = Color.FromArgb(12, 17, 19);
    internal static readonly Color Void = Color.FromArgb(17, 23, 26);
    internal static readonly Color Stone = Color.FromArgb(33, 44, 49);
    internal static readonly Color StoneDark = Color.FromArgb(20, 27, 31);
    internal static readonly Color StoneLight = Color.FromArgb(43, 55, 60);
    internal static readonly Color Iron = Color.FromArgb(110, 124, 129);
    internal static readonly Color Gold = Color.FromArgb(211, 164, 76);
    internal static readonly Color GoldLight = Color.FromArgb(239, 228, 198);
    internal static readonly Color Parchment = Color.FromArgb(201, 207, 201);
    internal static readonly Color Ink = Color.FromArgb(26, 20, 8);
    internal static readonly Color Panel = Color.FromArgb(24, 33, 37);
    internal static readonly Color PanelAlt = Color.FromArgb(30, 41, 46);
    internal static readonly Color Text = Color.FromArgb(230, 226, 214);
    internal static readonly Color Muted = Color.FromArgb(147, 160, 163);
    internal static readonly Color Success = Color.FromArgb(121, 180, 92);
    internal static readonly Color Danger = Color.FromArgb(224, 116, 100);
    internal static readonly Color Albion = Color.FromArgb(181, 69, 60);
    internal static readonly Color Midgard = Color.FromArgb(74, 120, 184);
    internal static readonly Color Hibernia = Color.FromArgb(76, 148, 87);
    internal static readonly Color Input = Color.FromArgb(36, 48, 53);
    internal static readonly Color Highlight = Color.FromArgb(62, 55, 38);

    /// <summary>
    /// #1116: a NumericUpDown in the launcher's colours. Its value is shown by an inner edit box that keeps the system colours
    /// under visual styles (dark text on the dark box), so the inner controls are coloured too.
    /// </summary>
    internal static void StyleNumber(NumericUpDown number, Color? back = null)
    {
        Color background = back ?? Input;
        number.BackColor = background;
        number.ForeColor = Text;
        number.BorderStyle = BorderStyle.FixedSingle;
        foreach (Control inner in number.Controls)
        {
            if (inner is TextBoxBase)
            {
                inner.BackColor = background;
                inner.ForeColor = Text;
            }
        }
        CommitWhileTyping(number);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<NumericUpDown, object> CommitWired = new();

    /// <summary>
    /// #1126: a NumericUpDown only commits a typed number (and raises ValueChanged) when it loses the focus, so a screen that
    /// enables SAVE on ValueChanged stayed grey while the person was still typing. This commits a typed number as soon as it
    /// is a whole, in-range value, keeping the caret where it was. Wired once per box.
    /// </summary>
    internal static void CommitWhileTyping(NumericUpDown number)
    {
        if (CommitWired.TryGetValue(number, out _)) return;
        CommitWired.Add(number, number);
        bool committing = false;
        number.TextChanged += (_, _) =>
        {
            // A box with decimals is never touched while typing: committing a value makes it rewrite its text in its own format
            // ("1" over "2.00" becomes "1.00", and then "." gives "1..00"). Its screen listens to TextChanged instead.
            if (committing || number.DecimalPlaces > 0 || !TryTypedValue(number.Text, number, out decimal typed) || typed == number.Value) return;
            committing = true;
            try
            {
                // Setting Value can rewrite the box's text ("05" becomes "5"); it is put back as typed, and the box formats it
                // when the focus leaves, as before.
                TextBox? edit = number.Controls.OfType<TextBox>().FirstOrDefault();
                string text = edit?.Text ?? number.Text;
                int caret = edit?.SelectionStart ?? 0;
                number.Value = typed;
                if (edit != null && edit.Text != text)
                {
                    edit.Text = text;
                    edit.SelectionStart = Math.Min(caret, edit.TextLength);
                }
            }
            finally
            {
                committing = false;
            }
        };
    }

    /// <summary>The number typed in <paramref name="text"/>, when it is complete and within the box's range and decimal places.</summary>
    internal static bool TryTypedValue(string text, NumericUpDown number, out decimal value)
    {
        value = 0;
        if (!decimal.TryParse(text.Trim(), System.Globalization.NumberStyles.AllowLeadingSign | System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.CurrentCulture, out value))
            return false;
        return value == Math.Round(value, number.DecimalPlaces) && value >= number.Minimum && value <= number.Maximum;
    }

    /// <summary>
    /// #1116: a drop-down list in the launcher's colours. Under visual styles a DropDownList ignores BackColor and draws white,
    /// so it is flat and draws its own items: the chosen value on the dark box, the open list dark with a gold-brown highlight.
    /// </summary>
    internal static void StyleCombo(ComboBox combo, Color? back = null)
    {
        combo.BackColor = back ?? Input;
        combo.ForeColor = Text;
        combo.FlatStyle = FlatStyle.Flat;
        if (combo.DrawMode != DrawMode.Normal) return;
        combo.DrawMode = DrawMode.OwnerDrawFixed;
        combo.ItemHeight = Math.Max(combo.ItemHeight, combo.Font.Height + 2);
        combo.FontChanged += (_, _) => combo.ItemHeight = combo.Font.Height + 2;
        combo.DrawItem += (_, e) =>
        {
            bool edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            // The open list's highlighted item, and the closed box when it has the keyboard focus (#1121 review).
            bool selected = (e.State & DrawItemState.Selected) != 0 && (!edit || (e.State & DrawItemState.Focus) != 0);
            using var fill = new SolidBrush(selected ? Highlight : combo.BackColor);
            e.Graphics.FillRectangle(fill, e.Bounds);
            if (e.Index < 0 || e.Index >= combo.Items.Count) return;
            Color color = !combo.Enabled ? Muted : selected ? GoldLight : combo.ForeColor;
            TextRenderer.DrawText(e.Graphics, combo.GetItemText(combo.Items[e.Index]), e.Font ?? combo.Font,
                Rectangle.Inflate(e.Bounds, -2, 0), color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (edit && (e.State & DrawItemState.Focus) != 0 && (e.State & DrawItemState.NoFocusRect) == 0) e.DrawFocusRectangle();
        };
    }
}

internal sealed class StoneSurface : Panel
{
    public StoneSurface()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Padding = new Padding(14);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var background = new SolidBrush(DaocTheme.Void);
        e.Graphics.FillRectangle(background, ClientRectangle);
    }
}

internal sealed class InsetPanel : Panel
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent { get; init; } = DaocTheme.Gold;

    public InsetPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = DaocTheme.Panel;
        Padding = new Padding(2);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var edge = new Pen(DaocTheme.StoneLight);
        e.Graphics.DrawRectangle(edge, 0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
    }
}

internal sealed class RuneButton : Button
{
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowOrnaments { get; set; } = true;
    /// <summary>The page's main action: filled with the accent.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Primary { get; set; }
    private bool _hovered;
    private bool _pressed;
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Accent
    {
        get => _accent;
        // Settable after creation: START SERVER turns gold as GET UPDATE when a Living Server update is offered.
        set { _accent = value; Invalidate(); }
    }
    private Color _accent = DaocTheme.Gold;

    public RuneButton()
    {
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9f, FontStyle.Bold);
        ForeColor = DaocTheme.GoldLight;
        Width = 104;
        Height = 31;
        Margin = new Padding(4, 0, 0, 0);
    }

    protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        e.Graphics.Clear(Parent?.BackColor is { A: 255 } parent ? parent : DaocTheme.Panel);
        Color face = !Enabled ? DaocTheme.StoneDark : Primary
            ? _pressed ? Color.FromArgb(184, 141, 62) : _hovered ? Color.FromArgb(226, 181, 95) : DaocTheme.Gold
            : _pressed ? DaocTheme.StoneDark : _hovered ? DaocTheme.StoneLight : DaocTheme.Stone;
        // A red accent marks what deletes something; every other button is plain.
        bool danger = _accent.R > 140 && _accent.R > _accent.G * 1.8;
        Color ink = !Enabled ? Color.FromArgb(98, 110, 114) : Primary ? DaocTheme.Ink : danger ? DaocTheme.Danger : DaocTheme.Text;
        using var fill = new SolidBrush(face);
        using var edge = new Pen(!Enabled ? DaocTheme.StoneLight : Primary ? face : Color.FromArgb(67, 83, 90));
        e.Graphics.FillRectangle(fill, bounds);
        e.Graphics.DrawRectangle(edge, bounds);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(0, 0, Width, Height), ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3), ink, face);
    }
}

internal sealed class FantasyBanner : Panel
{
    private static readonly Lazy<Image?> Artwork = new(() =>
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("DAoCLivingServer.Launcher.Assets.DAoC-LivingServer-header.png");
        if (stream == null)
            return null;
        using var loaded = new Bitmap(stream);
        return new Bitmap(loaded);
    });

    public FantasyBanner()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Padding = new Padding(4);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.FromArgb(18, 19, 18));
        Image? artwork = Artwork.Value;
        if (artwork != null && Width > 0 && Height > 0)
        {
            float scale = Math.Max(Width / (float)artwork.Width, Height / (float)artwork.Height);
            float sourceWidth = Width / scale;
            float sourceHeight = Height / scale;
            float sourceX = Math.Max(0, (artwork.Width - sourceWidth) / 2f);
            float sourceY = Math.Max(0, (artwork.Height - sourceHeight) / 2f);
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(artwork, ClientRectangle,
                sourceX, sourceY, sourceWidth, sourceHeight, GraphicsUnit.Pixel);
        }

        using var shade = new LinearGradientBrush(ClientRectangle,
            Color.FromArgb(190, 10, 9, 8), Color.FromArgb(80, 10, 9, 8), 0f);
        e.Graphics.FillRectangle(shade, ClientRectangle);
        using var lowerShade = new LinearGradientBrush(ClientRectangle,
            Color.FromArgb(5, 0, 0, 0), Color.FromArgb(105, 0, 0, 0), 90f);
        e.Graphics.FillRectangle(lowerShade, ClientRectangle);

        using var outer = new Pen(Color.FromArgb(8, 7, 5), 2f);
        using var gold = new Pen(Color.FromArgb(113, 83, 43));
        e.Graphics.DrawRectangle(outer, 1, 1, Math.Max(0, Width - 3), Math.Max(0, Height - 3));
        e.Graphics.DrawRectangle(gold, 3, 3, Math.Max(0, Width - 7), Math.Max(0, Height - 7));
    }
}

// Inspired by the classic Camelot knot (the game client's effects/camknot.tga): the dragon
// in the triquetra with the Hibernia tree, Midgard hammer and Albion grail, in gold, red and
// the realm colours.
internal sealed class RealmShieldPicture : PictureBox
{
    private static readonly Lazy<Image?> Shield = new(() =>
    {
        using Stream? stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("DAoCLivingServer.Launcher.Assets.DAoC-LivingServer-realm-emblem.png");
        if (stream == null)
            return null;
        using var loaded = new Bitmap(stream);
        return new Bitmap(loaded);
    });

    public RealmShieldPicture()
    {
        BackColor = Color.Transparent;
        Image = Shield.Value;
        SizeMode = PictureBoxSizeMode.Zoom;
        TabStop = false;
    }
}

internal sealed class DaocTabControl : TabControl
{
    public DaocTabControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SizeMode = TabSizeMode.Fixed;
        ItemSize = new Size(172, 29);
        Padding = new Point(8, 3);
        Font = new Font("Segoe UI", 9f, FontStyle.Bold);
    }

    /// <summary>The page starts right under the tabs, without the frame Windows draws.</summary>
    public override Rectangle DisplayRectangle
    {
        get
        {
            int top = TabCount > 0 && IsHandleCreated ? GetTabRect(0).Bottom + 1 : ItemSize.Height + 3;
            return new Rectangle(0, top, Math.Max(0, Width), Math.Max(0, Height - top));
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using var back = new SolidBrush(DaocTheme.StoneDark);
        e.Graphics.FillRectangle(back, ClientRectangle);
        for (int index = 0; index < TabCount; index++)
        {
            bool selected = index == SelectedIndex;
            Rectangle tab = GetTabRect(index);
            if (selected)
            {
                using var fill = new SolidBrush(DaocTheme.PanelAlt);
                using var mark = new SolidBrush(DaocTheme.Gold);
                e.Graphics.FillRectangle(fill, tab);
                e.Graphics.FillRectangle(mark, tab.X, tab.Bottom - 3, tab.Width, 3);
            }
            TextRenderer.DrawText(e.Graphics, TabPages[index].Text, Font, tab, selected ? Color.White : DaocTheme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        int line = DisplayRectangle.Top - 1;
        using var edge = new Pen(DaocTheme.StoneLight);
        e.Graphics.DrawLine(edge, 0, line, Width, line);
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }
}

/// <summary>Windows' own dark scroll bars and boxes for the launcher's controls (Windows 10 1809 and later; ignored by older ones).</summary>
internal static class DarkControls
{
    [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string? app, string? ids);

    internal static void Attach(Control root)
    {
        if (root is ScrollBar or ScrollableControl or ListBox or TextBoxBase or ListView or TreeView)
            Apply(root, "DarkMode_Explorer");
        else if (root is ComboBox)
            Apply(root, "DarkMode_CFD");
        foreach (Control child in root.Controls) Attach(child);
        root.ControlAdded += (_, e) => { if (e.Control != null) Attach(e.Control); };
    }

    private static void Apply(Control control, string theme)
    {
        void Set()
        {
            try { _ = SetWindowTheme(control.Handle, theme, null); }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
        }
        control.HandleCreated += (_, _) => Set();
        if (control.IsHandleCreated) Set();
    }
}
