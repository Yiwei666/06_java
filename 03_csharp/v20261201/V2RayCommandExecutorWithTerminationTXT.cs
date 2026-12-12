using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

public class V2RayCommandExecutorWithTerminationTXT : Form
{
    private const string CommandsFilePath = "v2rayCommands.txt";
    private readonly List<string> commandsList = new List<string>();
    private Process currentProcess;

    public V2RayCommandExecutorWithTerminationTXT()
    {
        Text = "V2Ray Commands Executor";
        AutoScaleMode = AutoScaleMode.None;
        Size = new Size(400, 400);
        StartPosition = FormStartPosition.CenterScreen;

        ReadCommandsFromFile();

        TableLayoutPanel buttons = new TableLayoutPanel();
        buttons.Dock = DockStyle.Top;
        buttons.AutoSize = true;
        buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        buttons.ColumnCount = 1;
        buttons.RowCount = commandsList.Count + 1;
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.Margin = Padding.Empty;
        buttons.Padding = Padding.Empty;
        Controls.Add(buttons);

        Button zeroButton = CreateButton("00");
        zeroButton.Click += delegate { TerminateProcessOnPort(1080); };
        buttons.Controls.Add(zeroButton, 0, 0);

        for (int i = 0; i < commandsList.Count; i++)
        {
            int commandIndex = i;
            Button button = CreateButton((i + 1).ToString("D2"));
            button.Click += delegate { ExecuteV2RayCommand(commandsList[commandIndex]); };
            buttons.Controls.Add(button, 0, i + 1);
        }
    }

    private static Button CreateButton(string text)
    {
        Button button = new Button();
        button.Text = text;
        button.Size = new Size(200, button.PreferredSize.Height);
        button.Anchor = AnchorStyles.Top;
        button.Margin = Padding.Empty;
        return button;
    }

    private void ReadCommandsFromFile()
    {
        try
        {
            // Like FileReader, use the system default encoding and the working directory.
            using (StreamReader reader = new StreamReader(CommandsFilePath, Encoding.Default, false))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    // Java String.trim() removes characters U+0000 through U+0020.
                    int start = 0;
                    int end = line.Length;
                    while (start < end && line[start] <= ' ') start++;
                    while (end > start && line[end - 1] <= ' ') end--;
                    line = line.Substring(start, end - start);
                    if (line.Length != 0) commandsList.Add(line);
                }
            }
        }
        catch (IOException exception) { Console.Error.WriteLine(exception); }
        catch (UnauthorizedAccessException exception) { Console.Error.WriteLine(exception); }

        Console.WriteLine("Read commands from file:");
        foreach (string command in commandsList) Console.WriteLine(command);
    }

    private void ExecuteV2RayCommand(string command)
    {
        if (currentProcess != null)
        {
            Console.WriteLine("当前进程ID: " + currentProcess.Id);
            try
            {
                if (!currentProcess.HasExited) currentProcess.Kill();
                currentProcess.WaitForExit();
                Console.WriteLine("先前进程已终止。");
            }
            catch (Exception exception) { Console.Error.WriteLine(exception); }
        }

        Console.WriteLine("执行命令: " + command);
        Thread thread = new Thread(delegate()
        {
            try
            {
                // Preserve Java's whitespace splitting, including its quoted-path limitation.
                string[] commandArray = Regex.Split(command, @"[ \t\n\x0B\f\r]+");
                Console.WriteLine("拆分后的命令数组: ");
                foreach (string part in commandArray) Console.WriteLine(part);

                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = commandArray[0];
                startInfo.Arguments = BuildWindowsArguments(commandArray);
                startInfo.UseShellExecute = false;
                // Standard input, output and error are inherited, as in inheritIO().
                currentProcess = Process.Start(startInfo);
                Console.WriteLine("新进程ID: " + currentProcess.Id);
                currentProcess.WaitForExit();
                Console.WriteLine("进程结束，退出码: " + currentProcess.ExitCode);
            }
            catch (Exception exception) { Console.Error.WriteLine(exception); }
        });
        // JFrame.EXIT_ON_CLOSE exits the JVM even if its worker is still running.
        // A background thread allows the same application exit without killing the child.
        thread.IsBackground = true;
        thread.Start();
    }

    private static string BuildWindowsArguments(string[] parts)
    {
        // ProcessStartInfo on .NET Framework takes a command-line string.
        // Escape each ALREADY split argument to retain the original token contents.
        StringBuilder arguments = new StringBuilder();
        for (int i = 1; i < parts.Length; i++)
        {
            if (i > 1) arguments.Append(' ');
            arguments.Append('"');
            int backslashes = 0;
            foreach (char character in parts[i])
            {
                if (character == '\\') { backslashes++; continue; }
                if (character == '"')
                {
                    arguments.Append('\\', backslashes * 2 + 1);
                    arguments.Append('"');
                }
                else
                {
                    arguments.Append('\\', backslashes);
                    arguments.Append(character);
                }
                backslashes = 0;
            }
            arguments.Append('\\', backslashes * 2);
            arguments.Append('"');
        }
        return arguments.ToString();
    }

    private void TerminateProcessOnPort(int port)
    {
        try
        {
            int processId = FindProcessIdByPort(port);
            if (processId != -1)
            {
                TerminateProcess(processId);
                Console.WriteLine("Process with ID " + processId + " terminated gracefully.");
            }
            else Console.WriteLine("No process found running on port " + port);
        }
        catch (Exception exception) { Console.Error.WriteLine(exception); }
    }

    private int FindProcessIdByPort(int port)
    {
        string command = "netstat -ano | find \"LISTENING\" | find \":" + port + "\"";
        ProcessStartInfo startInfo = new ProcessStartInfo("cmd.exe", "/c " + command);
        startInfo.UseShellExecute = false;
        startInfo.RedirectStandardOutput = true;
        using (Process process = Process.Start(startInfo))
        using (StreamReader reader = process.StandardOutput)
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] parts = Regex.Split(line.Trim(), @"\s+");
                if (parts.Length >= 5) return int.Parse(parts[4]);
            }
            process.WaitForExit();
            return -1;
        }
    }

    private void TerminateProcess(int processId)
    {
        ProcessStartInfo startInfo = new ProcessStartInfo("cmd.exe", "/c taskkill /F /PID " + processId);
        startInfo.UseShellExecute = false;
        using (Process process = Process.Start(startInfo)) process.WaitForExit();
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new V2RayCommandExecutorWithTerminationTXT());
    }
}
