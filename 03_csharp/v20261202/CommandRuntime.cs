using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class CommandEntry
{
    public int Number;
    public string Command, Executable, Arguments, ConfigPath, Name, ConfigFile;
    public bool IsTun;

    public static CommandEntry Parse(string command, int number, string directory)
    {
        command = command.Trim();
        if (command.Length == 0) throw new FormatException("命令为空。");
        int end;
        string executable;
        if (command[0] == '"')
        {
            end = command.IndexOf('"', 1);
            if (end < 0) throw new FormatException("程序路径的引号没有闭合。");
            executable = command.Substring(1, end - 1);
            end++;
            if (end < command.Length && !char.IsWhiteSpace(command[end]))
                throw new FormatException("程序路径和参数之间需要空格。");
        }
        else
        {
            end = 0;
            while (end < command.Length && !char.IsWhiteSpace(command[end])) end++;
            executable = command.Substring(0, end);
        }
        if (executable.Length == 0) throw new FormatException("程序路径为空。");
        CommandEntry entry = new CommandEntry();
        entry.Command = command;
        entry.Number = number;
        entry.Executable = executable;
        // Keep the original argument string: quoted paths and Windows backslashes survive unchanged.
        entry.Arguments = command.Substring(end).TrimStart();
        Match match = Regex.Match(entry.Arguments,
            "(?:^|\\s)(?:--config|-config|-c|-f)(?:=|\\s+)(?:\"([^\"]+)\"|([^\\s]+))",
            RegexOptions.IgnoreCase);
        entry.ConfigPath = match.Success ? (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value) : "";
        entry.ConfigFile = entry.ConfigPath.Length == 0 ? "未指定配置文件" : Path.GetFileName(entry.ConfigPath);
        entry.Name = entry.ConfigPath.Length == 0 ? "配置 " + number.ToString("D2") : Path.GetFileNameWithoutExtension(entry.ConfigPath);
        if (String.IsNullOrWhiteSpace(entry.Name)) entry.Name = "配置 " + number.ToString("D2");
        try
        {
            string path = Path.IsPathRooted(entry.ConfigPath) ? entry.ConfigPath : Path.Combine(directory, entry.ConfigPath);
            if (entry.ConfigPath.Length > 0 && File.Exists(path) && new FileInfo(path).Length <= 8 * 1024 * 1024)
            {
                string contents = File.ReadAllText(path);
                if (!contents.TrimStart().StartsWith("{"))
                {
                    entry.IsTun = HasYamlTun(contents);
                    return entry;
                }
                JavaScriptSerializer parser = new JavaScriptSerializer();
                parser.MaxJsonLength = 8 * 1024 * 1024;
                Dictionary<string, object> json = parser.DeserializeObject(contents) as Dictionary<string, object>;
                object tun;
                if (json != null && json.TryGetValue("tun", out tun))
                {
                    Dictionary<string, object> settings = tun as Dictionary<string, object>;
                    object enabled;
                    if (settings != null && settings.TryGetValue("enable", out enabled) && enabled is bool)
                        entry.IsTun = (bool)enabled;
                }
                object inbounds;
                if (json != null && json.TryGetValue("inbounds", out inbounds))
                {
                    IEnumerable entries = inbounds as IEnumerable;
                    if (entries != null)
                        foreach (object item in entries)
                        {
                            Dictionary<string, object> inbound = item as Dictionary<string, object>;
                            object protocol;
                            if (inbound != null && inbound.TryGetValue("protocol", out protocol)
                                && String.Equals(Convert.ToString(protocol), "tun", StringComparison.OrdinalIgnoreCase))
                                entry.IsTun = true;
                        }
                }
            }
        }
        catch (Exception)
        {
            // A label is best-effort. Never reject an otherwise executable command here.
        }
        return entry;
    }

    // Best-effort label detection for the normal block-style mihomo YAML.
    // This is not a YAML validator; unfamiliar syntax never prevents launching.
    private static bool HasYamlTun(string contents)
    {
        bool inTun = false;
        int childIndent = -1;
        foreach (string raw in Regex.Split(contents, "\\r\\n|\\r|\\n"))
        {
            string line = raw.TrimEnd();
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith("#")) continue;
            if (!inTun)
            {
                if (Regex.IsMatch(line, "^(?:tun|\"tun\"|'tun')[ \\t]*:[ \\t]*(?:#.*)?$"))
                    inTun = true;
                continue;
            }
            int indent = line.Length - line.TrimStart().Length;
            if (indent == 0) break;
            if (childIndent < 0) childIndent = indent;
            if (indent != childIndent) continue;
            Match enabled = Regex.Match(line.TrimStart(),
                "^(?:enable|\"enable\"|'enable')[ \\t]*:[ \\t]*(true|false)[ \\t]*(?:#.*)?$",
                RegexOptions.IgnoreCase);
            if (enabled.Success) return String.Equals(enabled.Groups[1].Value, "true", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public static List<CommandEntry> Load(string file, string directory, Action<string> warning)
    {
        string text;
        byte[] bytes = File.ReadAllBytes(file);
        try
        {
            using (MemoryStream stream = new MemoryStream(bytes))
            using (StreamReader reader = new StreamReader(stream, new UTF8Encoding(false, true), true))
                text = reader.ReadToEnd();
        }
        catch (DecoderFallbackException) { text = Encoding.Default.GetString(bytes); }
        List<CommandEntry> result = new List<CommandEntry>();
        string[] lines = Regex.Split(text, "\\r\\n|\\r|\\n");
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0) continue;
            try { result.Add(Parse(line, result.Count + 1, directory)); }
            catch (Exception exception)
            { warning("第 " + (i + 1) + " 行未载入：" + exception.Message); }
        }
        return result;
    }
}

internal sealed class LogLine
{
    public long Sequence;
    public string Text;
}

internal sealed class LogStore
{
    private readonly object sync = new object();
    private readonly Queue<LogLine> lines = new Queue<LogLine>();
    private static readonly Regex EscapeCodes = new Regex("\\x1B\\[[0-?]*[ -/]*[@-~]", RegexOptions.Compiled);
    private long sequence;
    private int length, clearVersion;
    public void Add(string source, string text)
    {
        if (text == null) return;
        text = EscapeCodes.Replace(text, "").Replace("\0", "");
        if (text.Length > 4096) text = text.Substring(0, 4096) + " …[该行已截断]";
        string formatted = "[" + DateTime.Now.ToString("HH:mm:ss") + "] [" + source + "] " + text;
        lock (sync)
        {
            lines.Enqueue(new LogLine { Sequence = ++sequence, Text = formatted });
            length += formatted.Length;
            while (lines.Count > 3000 || length > 800000)
                length -= lines.Dequeue().Text.Length;
        }
    }
    public void Clear() { lock (sync) { lines.Clear(); length = 0; clearVersion++; } }
    public LogLine[] Read(long after, int knownVersion, out int version, out bool reset)
    {
        lock (sync)
        {
            version = clearVersion;
            reset = knownVersion != clearVersion || (lines.Count > 0 && after < lines.Peek().Sequence - 1);
            bool includeAll = reset;
            return lines.Where(delegate(LogLine line) { return includeAll || line.Sequence > after; }).ToArray();
        }
    }
}

internal sealed class RunSnapshot
{
    public string State, Detail;
    public CommandEntry Entry;
    public int ProcessId;
    public DateTime StartedAt;
    public bool Busy;
}

internal sealed class XrayController
{
    private readonly object sync = new object();
    private readonly string directory;
    private readonly LogStore logs;
    private Process process;
    private CommandEntry entry;
    private DateTime startedAt;
    private string state = "未启动", detail = "选择一个配置开始运行";
    private bool busy;
    public event Action<RunSnapshot> Changed;

    public XrayController(string directory, LogStore logs) { this.directory = directory; this.logs = logs; }
    public RunSnapshot Snapshot
    {
        get
        {
            lock (sync)
                return new RunSnapshot { State = state, Detail = detail, Entry = entry,
                    ProcessId = process == null ? 0 : process.Id, StartedAt = startedAt, Busy = busy };
        }
    }
    private void Publish()
    {
        Action<RunSnapshot> changed = Changed;
        if (changed != null) changed(Snapshot);
    }
    public bool Start(CommandEntry next)
    {
        lock (sync)
        {
            if (busy) return false;
            busy = true; state = "启动中"; detail = "正在切换至 " + next.Name;
        }
        Publish();
        Task.Run(delegate
        {
            Process launched = null;
            bool launchedStarted = false;
            try
            {
                StopExisting();
                logs.Add("管理器", "执行：" + next.Command);
                logs.Add("管理器", "工作目录：" + directory);
                ProcessStartInfo info = new ProcessStartInfo(next.Executable, next.Arguments);
                info.WorkingDirectory = directory;
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.RedirectStandardOutput = true;
                info.RedirectStandardError = true;
                info.StandardOutputEncoding = Encoding.UTF8;
                info.StandardErrorEncoding = Encoding.UTF8;
                launched = new Process();
                launched.StartInfo = info;
                string source = Path.GetFileNameWithoutExtension(next.Executable);
                launched.OutputDataReceived += delegate(object sender, DataReceivedEventArgs args) { logs.Add(source, args.Data); };
                launched.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs args) { logs.Add("stderr", args.Data); };
                launched.Start();
                launchedStarted = true;
                lock (sync) { process = launched; entry = next; startedAt = DateTime.Now; }
                launched.BeginOutputReadLine();
                launched.BeginErrorReadLine();
                logs.Add("管理器", "进程已启动，PID " + launched.Id + "。此状态不代表联网测试已通过。");
                lock (sync) { state = "运行中"; detail = "进程运行中"; busy = false; }
                Publish();
                Process watched = launched;
                Task.Run(delegate { Watch(watched); });
            }
            catch (Exception exception)
            {
                logs.Add("错误", "启动失败：" + exception.Message);
                if (launched != null && launchedStarted)
                {
                    try { if (!launched.HasExited) { launched.Kill(); launched.WaitForExit(5000); } }
                    catch (Exception cleanup) { logs.Add("错误", "清理失败：" + cleanup.Message); }
                }
                lock (sync)
                {
                    // Retain a prior process if stopping it failed; keep its stop button usable.
                    if (process != null && !HasExited(process))
                    { state = "运行中"; detail = "切换失败：" + exception.Message; }
                    else
                    { process = null; entry = next; state = "启动失败"; detail = exception.Message; }
                    busy = false;
                }
                Publish();
                if (launched != null)
                {
                    bool retained;
                    lock (sync) { retained = Object.ReferenceEquals(process, launched); }
                    if (retained) { Process watched = launched; Task.Run(delegate { Watch(watched); }); }
                    else launched.Dispose();
                }
            }
        });
        return true;
    }
    public bool Stop()
    {
        lock (sync)
        {
            if (busy || process == null) return false;
            busy = true; state = "停止中"; detail = "正在停止当前进程";
        }
        Publish();
        Task.Run(delegate
        {
            try
            {
                StopExisting();
                lock (sync) { state = "已停止"; detail = "当前进程已停止"; }
            }
            catch (Exception exception)
            {
                logs.Add("错误", "停止失败：" + exception.Message);
                lock (sync) { state = process != null && !HasExited(process) ? "运行中" : "已退出"; detail = "停止失败：" + exception.Message; }
            }
            finally { lock (sync) { busy = false; } Publish(); }
        });
        return true;
    }
    private static bool HasExited(Process target)
    {
        try { return target.HasExited; }
        catch (InvalidOperationException) { return true; }
    }
    private void StopExisting()
    {
        Process old;
        lock (sync) { old = process; }
        if (old == null) return;
        if (!HasExited(old))
        {
            logs.Add("管理器", "停止 PID " + old.Id);
            old.Kill();
            if (!old.WaitForExit(5000)) throw new TimeoutException("进程未在 5 秒内退出，请查看日志后重试。");
        }
        lock (sync) { if (Object.ReferenceEquals(process, old)) process = null; }
        // Watch() owns disposal, after asynchronous output has finished draining.
    }
    private void Watch(Process watched)
    {
        try
        {
            watched.WaitForExit();
            int code = watched.ExitCode;
            logs.Add("管理器", "PID " + watched.Id + " 已退出，退出码 " + code);
            bool notify = false;
            lock (sync)
            {
                if (Object.ReferenceEquals(process, watched) && !busy)
                {
                    process = null; state = code == 0 ? "已退出" : "异常退出";
                    detail = "退出码 " + code + (code == 0 ? "" : "，请查看运行日志");
                    notify = true;
                }
            }
            if (notify) Publish();
        }
        catch (Exception exception) { logs.Add("错误", "读取进程状态失败：" + exception.Message); }
        finally
        {
            // If a switch/stop is still referencing it, StopExisting may query the handle.
            lock (sync) { if (!Object.ReferenceEquals(process, watched)) watched.Dispose(); }
        }
    }
}
