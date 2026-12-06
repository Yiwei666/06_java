using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

internal static class ApplicationIcon
{
    public static Icon Load(string directory, string executable, Action<string> warning)
    {
        string path = Path.Combine(directory, "app.ico");
        if (File.Exists(path))
        {
            try
            {
                // Clone the icon while the stream is open, then release the file immediately.
                // A missing or invalid external icon must not prevent the manager from starting.
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (Icon source = new Icon(stream))
                    return (Icon)source.Clone();
            }
            catch (Exception exception)
            { warning("无法加载 app.ico，将使用 exe 内置图标：" + exception.Message); }
        }
        try
        {
            Icon embedded = Icon.ExtractAssociatedIcon(executable);
            if (embedded != null) return embedded;
        }
        catch (Exception exception)
        { warning("无法读取 exe 内置图标，将使用默认图标：" + exception.Message); }
        return (Icon)SystemIcons.Application.Clone();
    }
}

internal sealed class StableScrollPanel : Panel
{
    private bool preservingPosition;

    protected override Point ScrollToControl(Control activeControl)
    {
        // Only suppress focus-driven scrolling during a programmatic state refresh.
        // Outside that refresh, normal keyboard navigation still scrolls into view.
        return preservingPosition ? DisplayRectangle.Location : base.ScrollToControl(activeControl);
    }

    public void PreserveScrollPosition(Action update)
    {
        if (preservingPosition) { update(); return; }
        Point previous = AutoScrollPosition;
        preservingPosition = true;
        SuspendLayout();
        try { update(); }
        finally
        {
            try
            {
                ResumeLayout(true);
                // The getter returns negative offsets; the setter expects positive offsets.
                AutoScrollPosition = new Point(Math.Max(0, -previous.X), Math.Max(0, -previous.Y));
            }
            finally { preservingPosition = false; }
        }
    }
}

internal static class Theme
{
    public static float Scale = 1;
    public static readonly Color Background = Color.FromArgb(246, 247, 250);
    public static readonly Color Ink = Color.FromArgb(26, 32, 44);
    public static readonly Color Muted = Color.FromArgb(112, 120, 135);
    public static readonly Color Blue = Color.FromArgb(0, 113, 238);
    public static readonly Color Border = Color.FromArgb(222, 227, 235);
    public static readonly Color Green = Color.FromArgb(37, 156, 89);
    public static readonly Color Red = Color.FromArgb(207, 62, 69);
    public static int S(int value) { return (int)Math.Round(value * Scale); }
    public static Font Font(float size, bool bold) { return new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular); }
    public static GraphicsPath Round(RectangleF rect, float radius)
    {
        float diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        GraphicsPath path = new GraphicsPath();
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
    public static Label Label(string text, float size, bool bold, Color color)
    {
        return new Label { Text = text, Font = Font(size, bold), ForeColor = color,
            AutoSize = false, BackColor = Color.Transparent, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false };
    }
}

internal class RoundedPanel : Panel
{
    private Color fill = Color.White, border = Theme.Border;
    public Color Fill { get { return fill; } set { fill = value; Invalidate(); } }
    public Color Border { get { return border; } set { border = value; Invalidate(); } }
    public RoundedPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 3 || Height < 3) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using (GraphicsPath path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.S(12)))
        using (Brush brush = new SolidBrush(fill))
        using (Pen pen = new Pen(border))
        { e.Graphics.FillPath(brush, path); e.Graphics.DrawPath(pen, path); }
    }
}

internal sealed class ModernButton : Button
{
    public Color Accent = Theme.Blue;
    public bool Solid = false;
    private bool hover, pressed;
    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = Color.Transparent;
        Font = Theme.Font(9.5f, true);
        Cursor = Cursors.Hand;
        UseVisualStyleBackColor = false;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width < 3 || Height < 3) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color accent = Enabled ? Accent : Color.FromArgb(159, 166, 180);
        Color bg = Solid ? accent : Color.White;
        if (Enabled && hover) bg = Solid ? ControlPaint.Light(accent, 0.1f) : Color.FromArgb(240, 246, 255);
        if (Enabled && pressed) bg = Solid ? ControlPaint.Dark(accent, 0.05f) : Color.FromArgb(229, 239, 254);
        using (GraphicsPath path = Theme.Round(new RectangleF(0.7f, 0.7f, Width - 2, Height - 2), Theme.S(8)))
        using (Brush brush = new SolidBrush(bg))
        using (Pen pen = new Pen(Solid ? bg : Color.FromArgb(150, accent)))
        { e.Graphics.FillPath(brush, path); e.Graphics.DrawPath(pen, path); }
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle,
            Solid ? Color.White : accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -Theme.S(4), -Theme.S(4)), accent, bg);
    }
}

internal sealed class CommandCard : RoundedPanel
{
    public readonly CommandEntry Entry;
    private readonly Label number, name, subtitle, tun;
    public readonly ModernButton StartButton;
    public CommandCard(CommandEntry entry, Action<CommandEntry> start, ToolTip tips)
    {
        Entry = entry;
        AccessibleName = "配置 " + entry.Number.ToString("D2") + " " + entry.Name;
        number = Theme.Label(entry.Number.ToString("D2"), 11, false, Theme.Muted);
        number.TextAlign = ContentAlignment.MiddleCenter;
        number.BackColor = Color.FromArgb(241, 243, 247);
        name = Theme.Label(entry.Name, 11, true, Theme.Ink);
        subtitle = Theme.Label(entry.ConfigFile, 8.5f, false, Theme.Muted);
        tun = Theme.Label("TUN", 8, true, Theme.Blue);
        tun.TextAlign = ContentAlignment.MiddleCenter;
        tun.BackColor = Color.FromArgb(218, 235, 255);
        tun.Visible = entry.IsTun;
        StartButton = new ModernButton { Text = "启动", AccessibleName = "启动 " + entry.Name };
        StartButton.Click += delegate { start(entry); };
        Controls.AddRange(new Control[] { number, name, subtitle, tun, StartButton });
        foreach (Control item in new Control[] { this, name, subtitle }) tips.SetToolTip(item, entry.Command);
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (number == null) return;
        number.SetBounds(Theme.S(14), Theme.S(22), Theme.S(34), Theme.S(32));
        int actionX = Width - Theme.S(88);
        int textWidth = Math.Max(Theme.S(30), actionX - Theme.S(74));
        name.SetBounds(Theme.S(62), Theme.S(12), textWidth, Theme.S(26));
        subtitle.SetBounds(Theme.S(62), Theme.S(40), textWidth - (Entry.IsTun ? Theme.S(43) : 0), Theme.S(22));
        tun.SetBounds(actionX - Theme.S(47), Theme.S(42), Theme.S(39), Theme.S(19));
        StartButton.SetBounds(actionX, Theme.S(22), Theme.S(72), Theme.S(34));
    }
    public void SetState(RunSnapshot state)
    {
        bool active = state.Entry != null && state.Entry.Command == Entry.Command;
        bool running = active && state.ProcessId != 0;
        Fill = running ? Color.FromArgb(235, 244, 255) : Color.White;
        Border = running ? Color.FromArgb(118, 177, 250) : Theme.Border;
        StartButton.Text = running ? (state.Busy ? "处理中" : "运行中") : "启动";
        StartButton.Accent = running ? Theme.Green : Theme.Blue;
        StartButton.Enabled = !state.Busy && !running;
        StartButton.Invalidate();
    }
}
