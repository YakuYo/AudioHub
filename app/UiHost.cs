using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AudioHub
{
    /// <summary>
    /// WebView2 实验外壳。后端仍是 MainForm（隐藏），本窗口只负责新界面和消息桥。
    /// 通过 --webui 启用；旧 WinForms 界面保留为灰度回退。
    /// </summary>
    public sealed class UiHost : Form
    {
        const int WM_NCLBUTTONDOWN = 0x00A1;
        const int HTCAPTION = 2;
        const int WM_SETICON = 0x0080;
        const int ICON_SMALL = 0;
        const int ICON_BIG = 1;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int value, int size);

        readonly MainForm _backend;
        readonly WebView2 _web;
        readonly Timer _push;
        bool _ready;
        Rectangle _restore;
        bool _maximized;
        Icon _appIcon;
        string _shotPath;
        string _view;
        bool _uiTest;
        public bool InitFailed { get; private set; }

        public UiHost(MainForm backend)
        {
            _backend = backend;
            Text = "AudioHub · 音频中心";
            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (_appIcon != null) Icon = _appIcon;
            }
            catch { }
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(7, 8, 11);
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(940, 600);
            DoubleBuffered = true;

            _web = new WebView2();
            _web.Dock = DockStyle.Fill;
            _web.DefaultBackgroundColor = Color.FromArgb(7, 8, 11);
            Controls.Add(_web);

            _push = new Timer();
            _push.Interval = 600;
            _push.Tick += delegate { PushState(); };

            Load += OnFormLoad;
            FormClosing += delegate
            {
                try { if (_backend != null && !_backend.IsDisposed) _backend.Close(); } catch { }
            };
            ParseArgs();
        }

        void ParseArgs()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--shot" && i + 1 < args.Length) _shotPath = args[i + 1];
                if (args[i] == "--view" && i + 1 < args.Length) _view = args[i + 1];
                if (args[i] == "--uitest") _uiTest = true;
            }
        }

        const int WS_THICKFRAME = 0x00040000;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= WS_THICKFRAME;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (_appIcon != null)
            {
                try
                {
                    SendMessage(Handle, WM_SETICON, (IntPtr)ICON_SMALL, _appIcon.Handle);
                    SendMessage(Handle, WM_SETICON, (IntPtr)ICON_BIG, _appIcon.Handle);
                }
                catch { }
            }
            try
            {
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
                int border = unchecked((int)0x002C241E);
                DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int));
            }
            catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            // 默认给 1200×760 DIP 的舒适尺寸，同时不超过工作区 88%；不再一上来铺满整屏。
            Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
            double dpi = Math.Max(1.0, GetDpiForWindow(Handle) / 96.0);
            int w = Math.Min((int)(1200 * dpi), (int)(wa.Width * 0.88));
            int h = Math.Min((int)(760 * dpi), (int)(wa.Height * 0.88));
            w = Math.Max(760, w);
            h = Math.Max(520, h);
            Bounds = new Rectangle(wa.X + (wa.Width - w) / 2,
                wa.Y + (wa.Height - h) / 2, w, h);
        }

        async void OnFormLoad(object sender, EventArgs e)
        {
            try
            {
                _backend.StartHeadlessBackend();
                _backend.SetUiOwner(this);

                string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
                string uiDir = FindUiDir(exeDir);
                if (uiDir == null)
                {
                    MessageBox.Show("找不到 ui 目录（app.html）。", "AudioHub", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Close();
                    return;
                }

                string udf = Path.Combine(AppPaths.BaseDir, "webview2");
                Directory.CreateDirectory(udf);
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, udf);
                await _web.EnsureCoreWebView2Async(env);

                CoreWebView2Settings st = _web.CoreWebView2.Settings;
                st.AreDefaultContextMenusEnabled = false;
                st.IsStatusBarEnabled = false;
                st.IsZoomControlEnabled = false;
                st.AreBrowserAcceleratorKeysEnabled = false;
                st.IsPasswordAutosaveEnabled = false;
                st.IsGeneralAutofillEnabled = false;

                _web.CoreWebView2.WebMessageReceived += OnWebMessage;
                _web.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "app.local", uiDir, CoreWebView2HostResourceAccessKind.Allow);
                _web.CoreWebView2.NavigationCompleted += delegate
                {
                    _ready = true;
                    ApplyWebZoom();
                    PushState();
                    _push.Start();
                    if (_uiTest) RunUiTest();
                    else if (_shotPath != null) CaptureAndExit();
                };
                _web.CoreWebView2.Navigate("https://app.local/app.html"
                    + (string.IsNullOrEmpty(_view) ? "" : "?view=" + _view));
            }
            catch (Exception ex)
            {
                InitFailed = true;
                try
                {
                    MessageBox.Show("WebView2 初始化失败，已切换回旧界面：\r\n" + ex.Message, "AudioHub",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
                Close();
            }
        }

        static string FindUiDir(string exeDir)
        {
            string[] candidates = new string[]
            {
                Path.Combine(exeDir, "ui"),
                Path.GetFullPath(Path.Combine(exeDir, "..", "ui")),
                Path.Combine(AppPaths.BaseDir, "ui")
            };
            foreach (string d in candidates)
                if (File.Exists(Path.Combine(d, "app.html"))) return d;
            return null;
        }

        void PushState()
        {
            if (!_ready) return;
            try
            {
                string json = _backend.BuildUiStateJson();
                _web.CoreWebView2.PostWebMessageAsJson(json);
            }
            catch { }
        }

        void ApplyWebZoom()
        {
            try
            {
                double dpi = Math.Max(1.0, GetDpiForWindow(Handle) / 96.0);
                double cssWidth = _web.ClientSize.Width / dpi;
                // 1200 DIP 的设计稿在 175% 缩放下如果只按物理像素开窗，CSS 视口会过窄。
                // 必要时缩小页面，保证左右操作区不被裁掉。
                double zoom = Math.Min(1.0, cssWidth / 1100.0);
                if (zoom < 0.55) zoom = 0.55;
                _web.ZoomFactor = zoom;
            }
            catch { }
        }

        async void CaptureAndExit()
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(800);
                using (FileStream fs = File.Create(_shotPath))
                    await _web.CoreWebView2.CapturePreviewAsync(
                        CoreWebView2CapturePreviewImageFormat.Png, fs);
            }
            catch { }
            Close();
        }

        async void RunUiTest()
        {
            try
            {
                await System.Threading.Tasks.Task.Delay(700);
                await _web.CoreWebView2.ExecuteScriptAsync(
                    "document.querySelector('[data-theme-set=\"light\"]').click();" +
                    "document.querySelector('[data-act=\"refresh\"]').click(); 'ok'");
                await System.Threading.Tasks.Task.Delay(1200);
                if (_shotPath != null)
                {
                    using (FileStream fs = File.Create(_shotPath))
                        await _web.CoreWebView2.CapturePreviewAsync(
                            CoreWebView2CapturePreviewImageFormat.Png, fs);
                }
            }
            catch { }
            Close();
        }

        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string simple = null;
            try { simple = e.TryGetWebMessageAsString(); } catch { }
            if (!string.IsNullOrEmpty(simple) && simple.StartsWith("win:"))
            {
                switch (simple)
                {
                    case "win:min": WindowState = FormWindowState.Minimized; return;
                    case "win:max": ToggleMaximize(); return;
                    case "win:close": Close(); return;
                    case "win:drag":
                        ReleaseCapture();
                        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                        return;
                }
                return;
            }
            try
            {
                _backend.HandleUiCommand(e.WebMessageAsJson);
            }
            catch { }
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
