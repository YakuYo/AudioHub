using System;
using Microsoft.Win32;
using System.Windows.Forms;

namespace AudioHub
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            // 必须在任何 adb / scrcpy 启动之前：避开用户 %TEMP%\adb.log 的权限问题
            AppPaths.PrepareTemp();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                CrashReporter.Handle(e.Exception, "UI thread", true);
                Application.Exit();
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                CrashReporter.Handle(ex, "AppDomain", true);
            };
            if (HasArg("--crash-ui"))
            {
                CrashReporter.Handle(new Exception("AudioHub crash UI test"), "Crash UI test", false);
                return;
            }
            if (HasArg("--crash-test"))
            {
                CrashReporter.Handle(new Exception("AudioHub crash test"), "Crash test", true);
                return;
            }
            bool created;
            using (System.Threading.Mutex mutex = new System.Threading.Mutex(true, "AudioHub_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("AudioHub 已经在运行。", "AudioHub", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try
                {
                    if (!HasArg("--no-notice"))
                    {
                        AppConfig welcomeCfg = ConfigStore.Load();
                        bool welcomeDark = welcomeCfg.ThemeMode == "dark" ||
                            (welcomeCfg.ThemeMode == "system" && SystemUsesDarkTheme());
                        Ui.ApplyTheme(welcomeDark, welcomeCfg.Accent);
                        using (WelcomeForm welcome = new WelcomeForm(MainForm.AppVersion))
                        {
                            welcome.TopMost = true;
                            welcome.ShowDialog();
                        }
                    }
                    bool legacy = HasArg("--legacy") ||
                        string.Equals(Environment.GetEnvironmentVariable("AUDIOHUB_LEGACY"), "1",
                            StringComparison.OrdinalIgnoreCase);
                    bool webUi = !legacy || HasArg("--webui");
                    if (webUi)
                    {
                        bool fallback = false;
                        using (MainForm backend = new MainForm(true))
                        using (UiHost host = new UiHost(backend))
                        {
                            Application.Run(host);
                            fallback = host.InitFailed;
                        }
                        if (fallback)
                        {
                            Application.Run(new MainForm());
                        }
                    }
                    else
                    {
                        Application.Run(new MainForm());
                    }
                }
                catch (Exception ex)
                {
                    try
                    {
                        string log = System.IO.Path.Combine(
                            System.IO.Path.GetDirectoryName(Application.ExecutablePath),
                            "startup-error.txt");
                        System.IO.File.WriteAllText(log, ex.ToString());
                    }
                    catch { }
                    CrashReporter.Handle(ex, "Startup", true);
                }
            }
        }

        static bool HasArg(string name)
        {
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static bool SystemUsesDarkTheme()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }
    }
}
