using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("AudioHub Uninstall")]
[assembly: AssemblyProduct("AudioHub")]
[assembly: AssemblyDescription("AudioHub uninstaller")]
[assembly: AssemblyCompany("YakuYo")]
[assembly: AssemblyVersion("1.8.0.0")]
[assembly: AssemblyFileVersion("1.8.0.0")]
[assembly: AssemblyInformationalVersion("beta 1.8.0")]

namespace AudioHubSetup
{
    static class UninstallProgram
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            DialogResult r = MessageBox.Show(
                "确定卸载 AudioHub？\n\n将删除安装目录、快捷方式和卸载注册项。\nAudioHubData（配置、日志、解压的 scrcpy）也会被删除。",
                "卸载 AudioHub",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;

            try
            {
                foreach (Process p in Process.GetProcessesByName("AudioHub"))
                {
                    try
                    {
                        if (string.Equals(Path.GetFullPath(p.MainModule.FileName), Path.GetFullPath(Path.Combine(dir, "AudioHub.exe")), StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                            p.WaitForExit(3000);
                        }
                    }
                    catch { }
                }
            }
            catch { }

            DeleteShortcuts();
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AudioHub", false);
            }
            catch { }

            try
            {
                string cmd = Environment.GetEnvironmentVariable("ComSpec");
                if (string.IsNullOrEmpty(cmd)) cmd = "cmd.exe";
                ProcessStartInfo psi = new ProcessStartInfo(
                    cmd,
                    "/c ping 127.0.0.1 -n 3 >nul & rd /s /q \"" + dir + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process.Start(psi);
            }
            catch { }
        }

        static void DeleteShortcuts()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            TryDelete(Path.Combine(desktop, "AudioHub.lnk"));
            TryDelete(Path.Combine(programs, "AudioHub", "AudioHub.lnk"));
            TryDelete(Path.Combine(programs, "AudioHub", "卸载 AudioHub.lnk"));
            try
            {
                string d = Path.Combine(programs, "AudioHub");
                if (Directory.Exists(d)) Directory.Delete(d, true);
            }
            catch { }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }
}
