using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Typeless Portable Launcher")]
[assembly: AssemblyDescription("Portable launcher for Typeless 2.17.0 (x64)")]
[assembly: AssemblyProduct("Typeless Portable")]
[assembly: AssemblyVersion("2.17.0.0")]
[assembly: AssemblyFileVersion("2.17.0.0")]

internal static class Program
{
    private const string DefaultSettingsJson = "{\"launchAtSystemStartup\":false}";

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            string appDir = Path.Combine(baseDir, "app");
            string appExe = Path.Combine(appDir, "Typeless.exe");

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

            var argBuilder = new StringBuilder();
            argBuilder.Append("--user-data-dir=").Append(QuoteArg(userDataDir));
            bool hasCustomArgs = args != null && args.Length > 0;
            if (hasCustomArgs)
            {
                foreach (string arg in args)
                {
                    argBuilder.Append(' ').Append(QuoteArg(arg));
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

            Process.Start(psi);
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
