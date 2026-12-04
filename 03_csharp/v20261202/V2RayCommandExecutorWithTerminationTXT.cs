using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

public class V2RayCommandExecutorWithTerminationTXT : Form
{
    private readonly LogStore logs = new LogStore();
    private readonly XrayController controller;
    private readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000 };
    private readonly List<CommandCard> cards = new List<CommandCard>();
    private readonly StableScrollPanel viewport = new StableScrollPanel();
    private readonly Panel list = new Panel(), footer = new Panel();
    private readonly RoundedPanel status = new RoundedPanel();
    private readonly Label heading, description, privilege, stateLabel, activeName, elapsed, pid, listTitle, footerStatus, count;
    private readonly Label empty;
    private readonly ModernButton stop, logButton, reload;
    private readonly Timer clock = new Timer { Interval = 1000 };
    private LogWindow logWindow;
    private Icon applicationIcon;
    private bool closeAfterStop, refreshingLayout;
    private readonly string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
    private string loadMessage;
    private bool loadHasProblem;

    public V2RayCommandExecutorWithTerminationTXT()
    {
        Text = "Xray Manager";
        BackColor = Theme.Background;
        ForeColor = Theme.Ink;
        Font = Theme.Font(10, false);
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        applicationIcon = ApplicationIcon.Load(baseDirectory, Application.ExecutablePath,
            delegate(string message) { logs.Add("图标", message); });
        Icon = applicationIcon;
        ShowIcon = true;
        controller = new XrayController(baseDirectory, logs);
        controller.Changed += delegate { PostUI(UpdateState); };

        heading = Theme.Label("代理配置", 22, true, Theme.Ink);
        description = Theme.Label("选择配置，启动服务", 10, false, Theme.Muted);
        privilege = Theme.Label(IsAdministrator() ? "管理员" : "普通权限", 9, true, Theme.Blue);
        privilege.TextAlign = ContentAlignment.MiddleRight;
        tips.SetToolTip(privilege, IsAdministrator() ? "已获得管理员权限，可启动 TUN 配置" : "当前无管理员权限，TUN 可能无法启动");
        status.Fill = Color.FromArgb(235, 244, 255);
        status.Border = Color.FromArgb(191, 217, 251);
        stateLabel = Theme.Label("●  未启动", 10, true, Theme.Muted);
        activeName = Theme.Label("选择一个配置开始运行", 12, true, Theme.Ink);
        elapsed = Theme.Label("运行时长  —", 9, false, Theme.Muted);
        pid = Theme.Label("PID  —", 9, false, Theme.Muted);
        status.Controls.AddRange(new Control[] { stateLabel, activeName, elapsed, pid });
        listTitle = Theme.Label("配置列表", 11, true, Theme.Ink);
        count = Theme.Label("", 9, false, Theme.Muted);
        count.TextAlign = ContentAlignment.MiddleRight;
        reload = new ModernButton { Text = "重新加载", Accent = Theme.Muted, AccessibleName = "重新加载命令文件" };
        reload.Click += delegate { LoadCommands(false); };
        viewport.AutoScroll = true;
        viewport.BackColor = Theme.Background;
        viewport.Controls.Add(list);
        viewport.ClientSizeChanged += delegate { LayoutCards(); };
        list.BackColor = Theme.Background;
        empty = Theme.Label("", 10, false, Theme.Muted);
        empty.TextAlign = ContentAlignment.MiddleCenter;
        list.Controls.Add(empty);
        footer.BackColor = Theme.Background;
        footer.Paint += delegate(object sender, PaintEventArgs args)
        { using (Pen pen = new Pen(Theme.Border)) args.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
        stop = new ModernButton { Text = "■  停止服务", Accent = Theme.Red, AccessibleName = "停止当前启动的进程" };
        stop.Click += delegate { controller.Stop(); };
        logButton = new ModernButton { Text = ">_  运行日志", Accent = Theme.Ink };
        logButton.Click += delegate { ToggleLogs(); };
        footerStatus = Theme.Label("", 8.5f, false, Theme.Muted);
        footerStatus.Cursor = Cursors.Hand;
        footerStatus.Click += delegate { ShowLogs(); };
        footer.Controls.AddRange(new Control[] { stop, logButton, footerStatus });
        Controls.AddRange(new Control[] { heading, description, privilege, status, listTitle, count, reload, viewport, footer });
        clock.Tick += delegate { UpdateClock(); };
        clock.Start();
        LoadCommands(true);
        UpdateState();
    }

    private static bool IsAdministrator()
    {
        try { using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator); }
        catch { return false; }
    }

    private void LoadCommands(bool first)
    {
        if (controller.Snapshot.Busy) return;
        List<CommandEntry> entries = new List<CommandEntry>();
        string path = Path.Combine(baseDirectory, "v2rayCommands.txt");
        bool hasWarning = false;
        try
        {
            entries = CommandEntry.Load(path, baseDirectory, delegate(string warning)
            { hasWarning = true; logs.Add("提示", warning); });
            loadMessage = hasWarning ? "部分命令未载入，点击查看日志" : "配置已加载 · " + entries.Count + " 项";
            logs.Add("管理器", "已从 " + path + " 加载 " + entries.Count + " 条命令。");
        }
        catch (Exception exception)
        {
            hasWarning = true;
            loadMessage = "无法读取命令文件，点击查看日志";
            logs.Add("错误", "读取 " + path + " 失败：" + exception.Message);
        }
        list.SuspendLayout();
        foreach (CommandCard card in cards) { list.Controls.Remove(card); card.Dispose(); }
        cards.Clear();
        foreach (CommandEntry entry in entries)
        {
            CommandCard card = new CommandCard(entry, delegate(CommandEntry selected) { controller.Start(selected); }, tips);
            cards.Add(card); list.Controls.Add(card);
        }
        empty.Text = hasWarning ? "请将 v2rayCommands.txt 放在 exe 同一目录\n再点击“重新加载”" : "命令文件中还没有配置\n添加命令后点击“重新加载”";
        loadHasProblem = hasWarning;
        empty.Visible = cards.Count == 0;
        list.ResumeLayout();
        count.Text = "共 " + cards.Count + " 项";
        viewport.AutoScrollPosition = Point.Empty;
        if (first)
        {
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int desired = Theme.S(380 + Math.Max(2, cards.Count) * 84);
            int availableHeight = Math.Max(Theme.S(220), (int)(area.Height * 0.8) - SystemInformation.CaptionHeight - Theme.S(16));
            int width = Math.Min(Theme.S(550), Math.Max(Theme.S(320), area.Width - Theme.S(32)));
            ClientSize = new Size(width, Math.Min(desired, availableHeight));
            MinimumSize = SizeFromClientSize(new Size(Math.Min(Theme.S(450), width), Math.Min(Theme.S(400), ClientSize.Height)));
        }
        Arrange();
        UpdateState();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); if (heading != null) Arrange(); }
    private void Arrange()
    {
        int margin = Theme.S(24), width = Math.Max(Theme.S(230), ClientSize.Width - margin * 2);
        heading.SetBounds(margin, Theme.S(18), width - Theme.S(105), Theme.S(44));
        description.SetBounds(margin, Theme.S(64), width, Theme.S(25));
        privilege.SetBounds(ClientSize.Width - margin - Theme.S(105), Theme.S(30), Theme.S(105), Theme.S(24));
        status.SetBounds(margin, Theme.S(108), width, Theme.S(100));
        int rightWidth = Theme.S(157);
        stateLabel.SetBounds(Theme.S(17), Theme.S(12), width - rightWidth - Theme.S(30), Theme.S(26));
        activeName.SetBounds(Theme.S(17), Theme.S(43), width - rightWidth - Theme.S(30), Theme.S(39));
        elapsed.SetBounds(width - rightWidth, Theme.S(24), rightWidth - Theme.S(12), Theme.S(25));
        pid.SetBounds(width - rightWidth, Theme.S(52), rightWidth - Theme.S(12), Theme.S(25));
        listTitle.SetBounds(margin, Theme.S(226), Theme.S(100), Theme.S(30));
        count.SetBounds(ClientSize.Width - margin - Theme.S(172), Theme.S(226), Theme.S(78), Theme.S(30));
        reload.SetBounds(ClientSize.Width - margin - Theme.S(84), Theme.S(226), Theme.S(84), Theme.S(30));
        int footerHeight = Theme.S(92);
        footer.SetBounds(margin, ClientSize.Height - footerHeight, width, footerHeight);
        stop.SetBounds(0, Theme.S(16), Theme.S(142), Theme.S(39));
        logButton.SetBounds(width - Theme.S(146), Theme.S(16), Theme.S(146), Theme.S(39));
        footerStatus.SetBounds(0, Theme.S(61), width, Theme.S(24));
        viewport.SetBounds(margin, Theme.S(269), width, Math.Max(Theme.S(35), footer.Top - Theme.S(279)));
        LayoutCards();
    }
    private void LayoutCards()
    {
        if (refreshingLayout) return;
        refreshingLayout = true;
        try
        {
            int height = cards.Count == 0 ? Theme.S(115) : cards.Count * Theme.S(84);
            viewport.AutoScrollMinSize = new Size(0, height);
            list.Size = new Size(Math.Max(Theme.S(220), viewport.ClientSize.Width - Theme.S(5)), height);
            for (int i = 0; i < cards.Count; i++)
                cards[i].SetBounds(0, i * Theme.S(84), list.Width, Theme.S(76));
            empty.SetBounds(0, 0, list.Width, Theme.S(110));
        }
        finally { refreshingLayout = false; }
    }
    private void UpdateState()
    {
        if (IsDisposed) return;
        RunSnapshot current = controller.Snapshot;
        stateLabel.Text = "●  " + current.State;
        stateLabel.ForeColor = current.State == "运行中" ? Theme.Green :
            current.State == "启动失败" || current.State == "异常退出" ? Theme.Red : Theme.Muted;
        activeName.Text = current.Entry == null ? "选择一个配置开始运行" : current.Entry.Name;
        tips.SetToolTip(activeName, current.Entry == null ? "" : current.Entry.Command);
        viewport.PreserveScrollPosition(delegate
        {
            // Disabling a focused button otherwise moves focus to the next button;
            // repeating this down the list can scroll all the way to the bottom.
            foreach (CommandCard card in cards)
            {
                bool willDisable = current.Busy || (current.ProcessId != 0 && current.Entry != null
                    && current.Entry.Command == card.Entry.Command);
                if (willDisable && card.StartButton.ContainsFocus)
                { logButton.Focus(); break; }
            }
            stop.Enabled = !current.Busy && current.ProcessId != 0;
            reload.Enabled = !current.Busy;
            foreach (CommandCard card in cards) card.SetState(current);
        });
        bool error = current.State == "启动失败" || current.State == "异常退出" || current.Detail.IndexOf("失败", StringComparison.Ordinal) >= 0;
        footerStatus.Text = error ? current.Detail + " · 点击查看日志" : loadHasProblem ? loadMessage : current.Entry == null ? loadMessage : current.Detail;
        footerStatus.ForeColor = error || loadHasProblem ? Theme.Red : Theme.Muted;
        tips.SetToolTip(footerStatus, footerStatus.Text);
        if (logWindow != null && !logWindow.IsDisposed) logWindow.SetContext(current.Entry == null ? "尚未启动配置" : current.Entry.Name);
        UpdateClock();
        if (closeAfterStop && !current.Busy)
        {
            if (current.ProcessId == 0) { closeAfterStop = false; Close(); }
            else { closeAfterStop = false; MessageBox.Show(this, "进程未能停止，请查看日志后重试。", "退出未完成", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
    private void UpdateClock()
    {
        RunSnapshot current = controller.Snapshot;
        pid.Text = current.ProcessId == 0 ? "PID  —" : "PID  " + current.ProcessId;
        if (current.ProcessId == 0) { elapsed.Text = "运行时长  —"; return; }
        TimeSpan duration = DateTime.Now - current.StartedAt;
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        elapsed.Text = "已运行 " + ((long)duration.TotalHours).ToString("D2") + ":" + duration.Minutes.ToString("D2") + ":" + duration.Seconds.ToString("D2");
    }
    private void PostUI(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); } catch (InvalidOperationException) { }
    }
    private void ToggleLogs()
    {
        if (logWindow != null && !logWindow.IsDisposed && logWindow.Visible) logWindow.Hide();
        else ShowLogs();
    }
    private void ShowLogs()
    {
        if (logWindow == null || logWindow.IsDisposed)
        {
            logWindow = new LogWindow(logs);
            logWindow.Icon = Icon;
            logWindow.ShowIcon = true;
            logWindow.VisibleChanged += delegate
            { logButton.Text = logWindow.Visible ? ">_  隐藏日志" : ">_  运行日志"; };
            Rectangle area = Screen.FromControl(this).WorkingArea;
            logWindow.StartPosition = FormStartPosition.Manual;
            int x = Right + Theme.S(12);
            if (x + logWindow.Width > area.Right) x = Math.Max(area.Left, Left - Theme.S(20));
            logWindow.Location = new Point(x, Math.Max(area.Top, Math.Min(Top + Theme.S(60), area.Bottom - logWindow.Height)));
        }
        RunSnapshot current = controller.Snapshot;
        logWindow.SetContext(current.Entry == null ? "尚未启动配置" : current.Entry.Name);
        logWindow.Show(this);
        logWindow.Activate();
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        RunSnapshot current = controller.Snapshot;
        if (current.Busy)
        {
            e.Cancel = true;
            MessageBox.Show(this, "正在启动或停止进程，请稍后再退出。", "请稍候", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else if (current.ProcessId != 0)
        {
            e.Cancel = true;
            if (ConfirmStopAndExit())
            {
                closeAfterStop = true;
                // The process can exit while the confirmation dialog is open.
                // Stop() then returns false and may not publish another state change.
                if (!controller.Stop()) PostUI(UpdateState);
            }
        }
        if (!e.Cancel && logWindow != null && !logWindow.IsDisposed) { logWindow.AllowClose = true; logWindow.Close(); }
        base.OnFormClosing(e);
    }
    protected virtual bool ConfirmStopAndExit()
    {
        return MessageBox.Show(this, "退出管理器将停止当前启动的 Xray 进程。\n确定停止并退出吗？", "停止并退出",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { clock.Dispose(); tips.Dispose(); }
        base.Dispose(disposing);
        if (disposing && applicationIcon != null) { applicationIcon.Dispose(); applicationIcon = null; }
    }

    [STAThread]
    public static void Main()
    {
        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = graphics.DpiX / 96f; }
        catch { Theme.Scale = 1; }
        try { Application.Run(new V2RayCommandExecutorWithTerminationTXT()); }
        catch (Exception exception)
        { MessageBox.Show("管理器启动失败：\n" + exception.Message, "Xray Manager", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }
}

internal sealed class LogWindow : Form
{
    private readonly LogStore store;
    private readonly Label context, note;
    private readonly RichTextBox text = new RichTextBox();
    private readonly CheckBox autoScroll = new CheckBox();
    private readonly ModernButton copy, clear, hide;
    private readonly Timer refresh = new Timer { Interval = 250 };
    private long lastSequence;
    private int version = -1;
    public bool AllowClose;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    public LogWindow(LogStore store)
    {
        this.store = store;
        Text = "运行日志";
        BackColor = Theme.Background;
        Font = Theme.Font(10, false);
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        ClientSize = new Size(Math.Min(Theme.S(720), area.Width - Theme.S(50)), Math.Min(Theme.S(510), area.Height - Theme.S(100)));
        MinimumSize = SizeFromClientSize(new Size(Math.Min(Theme.S(470), ClientSize.Width), Math.Min(Theme.S(300), ClientSize.Height)));
        context = Theme.Label("", 10, false, Theme.Muted);
        note = Theme.Label("关闭此窗口不影响服务运行 · 最多保留最近 3000 行", 8.5f, false, Theme.Muted);
        text.ReadOnly = true;
        text.BackColor = Color.FromArgb(28, 32, 39);
        text.ForeColor = Color.FromArgb(218, 229, 239);
        text.Font = new Font("Consolas", 9.5f);
        text.BorderStyle = BorderStyle.None;
        text.WordWrap = false;
        text.DetectUrls = false;
        text.HideSelection = false;
        text.ScrollBars = RichTextBoxScrollBars.Both;
        autoScroll.Text = "自动滚动";
        autoScroll.Checked = true;
        autoScroll.AutoSize = true;
        autoScroll.Font = Theme.Font(9.5f, false);
        copy = new ModernButton { Text = "复制", Accent = Theme.Muted };
        clear = new ModernButton { Text = "清空", Accent = Theme.Muted };
        hide = new ModernButton { Text = "隐藏", Accent = Theme.Ink };
        copy.Click += delegate
        {
            try { string contents = text.SelectionLength > 0 ? text.SelectedText : text.Text; if (contents.Length > 0) Clipboard.SetText(contents); }
            catch (ExternalException) { MessageBox.Show(this, "剪贴板暂时不可用，请重试。", "复制日志"); }
        };
        clear.Click += delegate { store.Clear(); Pump(); };
        hide.Click += delegate { Hide(); };
        Controls.AddRange(new Control[] { context, text, autoScroll, copy, clear, hide, note });
        refresh.Tick += delegate { if (Visible) Pump(); };
        refresh.Start();
        VisibleChanged += delegate { if (Visible) Pump(); };
        Arrange();
    }
    public void SetContext(string value) { context.Text = value; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (context != null) Arrange(); }
    private void Arrange()
    {
        int pad = Theme.S(20), width = ClientSize.Width;
        context.SetBounds(pad, Theme.S(12), width - pad * 2, Theme.S(27));
        text.SetBounds(pad, Theme.S(49), width - pad * 2, Math.Max(Theme.S(80), ClientSize.Height - Theme.S(147)));
        int y = ClientSize.Height - Theme.S(79);
        autoScroll.Location = new Point(pad, y + Theme.S(7));
        copy.SetBounds(width - pad - Theme.S(232), y, Theme.S(68), Theme.S(34));
        clear.SetBounds(width - pad - Theme.S(150), y, Theme.S(68), Theme.S(34));
        hide.SetBounds(width - pad - Theme.S(68), y, Theme.S(68), Theme.S(34));
        note.SetBounds(pad, ClientSize.Height - Theme.S(34), width - pad * 2, Theme.S(24));
    }
    private void Pump()
    {
        int currentVersion;
        bool reset;
        LogLine[] lines = store.Read(lastSequence, version, out currentVersion, out reset);
        version = currentVersion;
        if (lines.Length == 0 && !reset) return;
        int selection = text.SelectionStart, selectionLength = text.SelectionLength, firstLine = 0;
        if (!autoScroll.Checked && Environment.OSVersion.Platform == PlatformID.Win32NT)
            firstLine = SendMessage(text.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero).ToInt32();
        if (reset) text.Clear();
        StringBuilder append = new StringBuilder();
        foreach (LogLine line in lines) { append.AppendLine(line.Text); lastSequence = line.Sequence; }
        text.AppendText(append.ToString());
        if (text.TextLength > 1000000)
        {
            string currentText = text.Text;
            int trim = currentText.IndexOf('\n', Math.Max(0, currentText.Length - 750000));
            if (trim >= 0)
            { text.Select(0, trim + 1); text.SelectedText = ""; selection = Math.Max(0, selection - trim - 1); }
        }
        if (autoScroll.Checked) { text.SelectionStart = text.TextLength; text.SelectionLength = 0; text.ScrollToCaret(); }
        else
        {
            text.Select(Math.Min(selection, text.TextLength), Math.Min(selectionLength, Math.Max(0, text.TextLength - selection)));
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                int now = SendMessage(text.Handle, 0xCE, IntPtr.Zero, IntPtr.Zero).ToInt32();
                SendMessage(text.Handle, 0xB6, IntPtr.Zero, new IntPtr(firstLine - now));
            }
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Hiding is only appropriate when the user closes this log window itself.
        // Cancelling FormOwnerClosing can also cancel the main form's close in Windows.
        if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
        { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing) { if (disposing) refresh.Dispose(); base.Dispose(disposing); }
}
