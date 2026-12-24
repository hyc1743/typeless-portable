using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Typeless Portable Launcher")]
[assembly: AssemblyDescription("Portable launcher for Typeless 2.17.0 (x64)")]
[assembly: AssemblyProduct("Typeless Portable")]
[assembly: AssemblyVersion("2.17.0.1")]
[assembly: AssemblyFileVersion("2.17.0.1")]

internal static class Program
{
    private const string DefaultSettingsJson = "{\"launchAtSystemStartup\":false}";
    private const string ProtocolScheme = "typeless";
    private const string ProtocolKeyPath = @"Software\Classes\typeless";
    private const string ProtocolCommandKeyPath = @"Software\Classes\typeless\shell\open\command";
    private const int PollIntervalMs = 100;
    private const int MaxWatchMs = 120000;
    private const int QuietPeriodAfterRestoreMs = 3000;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string launcherExe = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);
            string appDir = Path.Combine(baseDir, "app");
            string appExe = Path.GetFullPath(Path.Combine(appDir, "Typeless.exe"));

            if (!File.Exists(appExe))
            {
                MessageBox.Show(
                    "找不到主程序：\n" + appExe + "\n\n请确认已将压缩包完整解压到普通文件夹后再运行。",
                    "Typeless 便携版",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return 1;
            }

            string dataRoot = Path.Combine(baseDir, "data");
            string userDataDir = Path.Combine(dataRoot, "userData");
            string roamingDir = Path.Combine(dataRoot, "Roaming");
            string localDir = Path.Combine(dataRoot, "Local");
            string tempDir = Path.Combine(dataRoot, "Temp");

            try
            {
                Directory.CreateDirectory(userDataDir);
                Directory.CreateDirectory(roamingDir);
                Directory.CreateDirectory(localDir);
                Directory.CreateDirectory(tempDir);

                string settingsPath = Path.Combine(userDataDir, "app-settings.json");
                if (!File.Exists(settingsPath))
                {
                    File.WriteAllText(settingsPath, DefaultSettingsJson, new UTF8Encoding(false));
                }
            }
            catch (Exception ioEx)
            {
                MessageBox.Show(
                    "无法在当前目录创建数据文件夹：\n" + dataRoot + "\n\n请将压缩包解压到有写入权限的目录（如桌面或 D 盘）后再运行。\n\n详细信息：" + ioEx.Message,
                    "Typeless 便携版",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return 2;
            }

            bool hasUserDataDirArg = false;
            bool isProtocolCallback = false;
            if (args != null)
            {
                foreach (string arg in args)
                {
                    if (string.IsNullOrEmpty(arg))
                    {
                        continue;
                    }
                    if (arg.StartsWith("--user-data-dir=", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(arg, "--user-data-dir", StringComparison.OrdinalIgnoreCase))
                    {
                        hasUserDataDirArg = true;
                    }
                    if (arg.StartsWith(ProtocolScheme + "://", StringComparison.OrdinalIgnoreCase))
                    {
                        isProtocolCallback = true;
                    }
                }
            }

            string expectedCommand = "\"" + launcherExe + "\" \"%1\"";
            if (!isProtocolCallback)
            {
                SetProtocolHandler(expectedCommand);
            }
            else
            {
                RestoreProtocolIfOwned(expectedCommand, appExe, launcherExe);
            }

            var argBuilder = new StringBuilder();
            if (!hasUserDataDirArg)
            {
                argBuilder.Append("--user-data-dir=").Append(QuoteArg(userDataDir));
            }
            if (args != null && args.Length > 0)
            {
                foreach (string arg in args)
                {
                    if (argBuilder.Length > 0)
                    {
                        argBuilder.Append(' ');
                    }
                    argBuilder.Append(QuoteArg(arg));
                }
            }

            var psi = new ProcessStartInfo
            {
                FileName = appExe,
                WorkingDirectory = appDir,
                Arguments = argBuilder.ToString(),
                UseShellExecute = false
            };

            psi.EnvironmentVariables["APPDATA"] = roamingDir;
            psi.EnvironmentVariables["LOCALAPPDATA"] = localDir;
            psi.EnvironmentVariables["TEMP"] = tempDir;
            psi.EnvironmentVariables["TMP"] = tempDir;

            Process proc = Process.Start(psi);
            if (proc != null)
            {
                WatchAndRestoreProtocol(proc, expectedCommand, appExe, launcherExe);
            }
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "启动 Typeless 失败：\n" + ex.Message,
                "Typeless 便携版",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
            return 3;
        }
    }

    private static void WatchAndRestoreProtocol(Process proc, string expectedCommand, string appExe, string launcherExe)
    {
        var totalWatch = Stopwatch.StartNew();
        long? lastRestoreMs = null;

        while (totalWatch.ElapsedMilliseconds < MaxWatchMs)
        {
            if (RestoreProtocolIfOwned(expectedCommand, appExe, launcherExe))
            {
                lastRestoreMs = totalWatch.ElapsedMilliseconds;
            }

            if (proc.HasExited)
            {
                RestoreProtocolIfOwned(expectedCommand, appExe, launcherExe);
                return;
            }

            if (lastRestoreMs.HasValue && (totalWatch.ElapsedMilliseconds - lastRestoreMs.Value) >= QuietPeriodAfterRestoreMs)
            {
                return;
            }

            Thread.Sleep(PollIntervalMs);
        }

        RestoreProtocolIfOwned(expectedCommand, appExe, launcherExe);
    }

    private static void SetProtocolHandler(string expectedCommand)
    {
        try
        {
            using (RegistryKey protoKey = Registry.CurrentUser.CreateSubKey(ProtocolKeyPath))
            {
                if (protoKey != null)
                {
                    protoKey.SetValue("", "URL:" + ProtocolScheme, RegistryValueKind.String);
                    protoKey.SetValue("URL Protocol", "", RegistryValueKind.String);
                }
            }
            using (RegistryKey cmdKey = Registry.CurrentUser.CreateSubKey(ProtocolCommandKeyPath))
            {
                if (cmdKey != null)
                {
                    cmdKey.SetValue("", expectedCommand, RegistryValueKind.String);
                }
            }
        }
        catch
        {
            // Do not block app launch if registry writes are restricted by policy.
        }
    }

    private static bool RestoreProtocolIfOwned(string expectedCommand, string appExe, string launcherExe)
    {
        try
        {
            using (RegistryKey cmdKey = Registry.CurrentUser.OpenSubKey(ProtocolCommandKeyPath, false))
            {
                string current = cmdKey != null ? cmdKey.GetValue("") as string : null;
                if (string.Equals(current, expectedCommand, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                string registeredExe = ExtractCommandExecutable(current);
                if (string.IsNullOrEmpty(registeredExe))
                {
                    if (string.IsNullOrEmpty(current))
                    {
                        SetProtocolHandler(expectedCommand);
                        return true;
                    }
                    return false;
                }

                if (string.Equals(registeredExe, appExe, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(registeredExe, launcherExe, StringComparison.OrdinalIgnoreCase))
                {
                    SetProtocolHandler(expectedCommand);
                    return true;
                }

                return false;
            }
        }
        catch
        {
            return false;
        }
    }

    private static string ExtractCommandExecutable(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return null;
        }

        string trimmed = commandLine.Trim();
        string exePart;
        if (trimmed[0] == '"')
        {
            int endQuote = trimmed.IndexOf('"', 1);
            if (endQuote <= 1)
            {
                return null;
            }
            exePart = trimmed.Substring(1, endQuote - 1);
        }
        else
        {
            int firstSpace = trimmed.IndexOf(' ');
            exePart = firstSpace > 0 ? trimmed.Substring(0, firstSpace) : trimmed;
        }

        try
        {
            return Path.GetFullPath(exePart);
        }
        catch
        {
            return exePart;
        }
    }

    private static string QuoteArg(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        bool needsQuotes = false;
        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c) || c == '"')
            {
                needsQuotes = true;
                break;
            }
        }

        if (!needsQuotes)
        {
            return value;
        }

        var sb = new StringBuilder();
        sb.Append('"');
        int backslashes = 0;
        foreach (char c in value)
        {
            if (c == '\\')
            {
                backslashes++;
            }
            else if (c == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
                backslashes = 0;
            }
            else
            {
                if (backslashes > 0)
                {
                    sb.Append('\\', backslashes);
                    backslashes = 0;
                }
                sb.Append(c);
            }
        }

        if (backslashes > 0)
        {
            sb.Append('\\', backslashes * 2);
        }
        sb.Append('"');
        return sb.ToString();
    }
}
