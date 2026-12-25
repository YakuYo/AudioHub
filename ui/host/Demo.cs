using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AudioHubUiDemo
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ShellForm(args));
        }
    }

    /// <summary>无边框 WebView2 外壳：自绘标题栏、PerMonitorV2 DPI、Win11 圆角。</summary>
    sealed class ShellForm : Form
    {
        const int WM_NCLBUTTONDOWN = 0x00A1;
        const int HTCAPTION = 2;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);

        readonly WebView2 _web;
        readonly string _shotPath;
        string _view;
        readonly bool _selfTest;
        Rectangle _restore;
        bool _maximized;
        bool _sized;

        public ShellForm(string[] args)
        {
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    switch (args[i])
                    {
                        case "--shot":
                            if (i + 1 < args.Length) _shotPath = args[++i];
                            break;
                        case "--view":
                            if (i + 1 < args.Length) _view = args[++i];
                            break;
                        case "--selftest":
                            _selfTest = true;
                            break;
                    }
                }
            }
            Text = "AudioHub · UI Demo";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(7, 8, 11);
            AutoScaleMode = AutoScaleMode.Dpi;

            _web = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(7, 8, 11)
            };
            Controls.Add(_web);

            Load += OnFormLoad;
        }

        const int WS_THICKFRAME = 0x00040000;

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style |= WS_THICKFRAME;          // 无标题栏也能拖边缩放
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)        {
            base.OnHandleCreated(e);
            try
            {
                int round = 2;                                  // DWMWCP_ROUND
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
                int border = unchecked((int)0x002C241E);        // COLORREF(BGR)
                DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            }
            catch { }

            if (!_sized)
            {
                _sized = true;
                ApplyDpi(GetDpiForWindow(Handle));
            }
        }

        void ApplyDpi(uint dpi)
        {
            float s = Math.Max(1f, dpi / 96f);
            ClientSize = new Size((int)(1200 * s), (int)(760 * s));
            MinimumSize = new Size((int)(940 * s), (int)(600 * s));
            Log("apply dpi=" + dpi + " client=" + ClientSize);
        }

        async void OnFormLoad(object sender, EventArgs e)
        {
            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string uiDir = Path.GetFullPath(Path.Combine(exeDir, ".."));
            string udf = Path.Combine(exeDir, "wv2data");
            Directory.CreateDirectory(udf);

            try
            {
                Log("create env, uiDir=" + uiDir);
                var env = await CoreWebView2Environment.CreateAsync(null, udf);
                Log("env ok, browser=" + env.BrowserVersionString);
                await _web.EnsureCoreWebView2Async(env);
                Log("controller ready, dpi=" + DeviceDpi);

                var st = _web.CoreWebView2.Settings;
                st.AreDefaultContextMenusEnabled = false;
                st.IsStatusBarEnabled = false;
                st.IsZoomControlEnabled = false;
                st.AreBrowserAcceleratorKeysEnabled = false;

                _web.CoreWebView2.WebMessageReceived += OnWebMessage;
                _web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "app.local", uiDir, CoreWebView2HostResourceAccessKind.Allow);

                if (_shotPath != null)
                {
                    _web.CoreWebView2.NavigationCompleted += async (s2, e2) =>
                    {
                        Log("nav completed success=" + e2.IsSuccess + " status=" + e2.WebErrorStatus);
                        await System.Threading.Tasks.Task.Delay(900);
                        try
                        {
                            using (var fs = File.Create(_shotPath))
                                await _web.CoreWebView2.CapturePreviewAsync(
                                    CoreWebView2CapturePreviewImageFormat.Png, fs);
                            Log("captured " + _shotPath);
                        }
                        catch (Exception ce) { Log("capture failed: " + ce.Message); }
                        Close();
                    };
                }

                if (_selfTest)
                {
                    _web.CoreWebView2.NavigationCompleted += async (s3, e3) =>
                    {
                        await System.Threading.Tasks.Task.Delay(300);
                        Log("selftest: posting win:close from JS");
                        await _web.CoreWebView2.ExecuteScriptAsync(
                            "window.chrome && window.chrome.webview && window.chrome.webview.postMessage('win:close')");
                        await System.Threading.Tasks.Task.Delay(1500);
                        Log("selftest: FAIL - 窗口没有被 JS 消息关闭");
                        Close();
                    };
                }

                Log("navigate");
                string url = "https://app.local/prototype.html";
                if (!string.IsNullOrEmpty(_view)) url += "?view=" + _view;
                _web.CoreWebView2.Navigate(url);
            }
            catch (Exception ex)
            {
                Log("FATAL " + ex);
                MessageBox.Show("WebView2 初始化失败：\r\n" + ex.Message, "AudioHub UI Demo");
                Close();
            }
        }

        static void Log(string msg)
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "demo.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg + "\r\n");
            }
            catch { }
        }

        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string msg;
            try { msg = e.TryGetWebMessageAsString(); } catch { return; }

            switch (msg)
            {
                case "win:min": WindowState = FormWindowState.Minimized; break;
                case "win:max": ToggleMaximize(); break;
                case "win:close": Close(); break;
                case "win:drag":
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                    break;
            }
        }

        void ToggleMaximize()
        {
            if (!_maximized)
            {
                _restore = Bounds;
                Bounds = Screen.FromHandle(Handle).WorkingArea;
                _maximized = true;
            }
            else
            {
                Bounds = _restore;
                _maximized = false;
            }
        }
    }
}
