using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SoundProHost
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool created;
            using (var mutex = new Mutex(true, "SoundPro_LiquidChrome_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("SoundPro уже запущен.", "SoundPro", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.Run(new HostForm());
            }
        }
    }

    internal sealed class HostForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        private readonly WebView2 webView;
        private readonly LocalAppServer server;

        public HostForm()
        {
            Text = "SoundPro";
            BackColor = Color.FromArgb(5, 5, 5);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1340, 820);
            MinimumSize = new Size(1024, 660);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            string wwwDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "www");
            server = new LocalAppServer(wwwDir);
            server.Start();

            webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(5, 5, 5)
            };
            Controls.Add(webView);

            Load += async (s, e) =>
            {
                try
                {
                    string userData = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "SoundPro", "WebView2");
                    var env = await CoreWebView2Environment.CreateAsync(null, userData);
                    await webView.EnsureCoreWebView2Async(env);

                    var core = webView.CoreWebView2;
                    core.Settings.AreDefaultContextMenusEnabled = false;
                    core.Settings.AreDevToolsEnabled = false;
                    core.Settings.IsStatusBarEnabled = false;
                    core.Settings.IsZoomControlEnabled = false;

                    core.PermissionRequested += (ps, pe) =>
                    {
                        if (pe.PermissionKind == CoreWebView2PermissionKind.Microphone)
                            pe.State = CoreWebView2PermissionState.Allow;
                    };

                    core.NewWindowRequested += (ns, ne) =>
                    {
                        ne.Handled = true;
                        try { Process.Start(ne.Uri); } catch { }
                    };

                    core.Navigate(server.BaseUrl);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка инициализации WebView2: " + ex.Message, "SoundPro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int one = 1;
                DwmSetWindowAttribute(Handle, 20, ref one, sizeof(int));
            }
            catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { server.Stop(); } catch { }
            base.OnFormClosing(e);
        }
    }

    internal sealed class LocalAppServer
    {
        private readonly string rootDir;
        private readonly HttpListener listener;
        private readonly int port;
        private volatile bool running;

        public string BaseUrl { get { return "http://127.0.0.1:" + port + "/"; } }

        public LocalAppServer(string rootDir)
        {
            this.rootDir = rootDir;
            this.port = FindFreePort();
            listener = new HttpListener();
            listener.Prefixes.Add(BaseUrl);
        }

        private static int FindFreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }

        public void Start()
        {
            running = true;
            listener.Start();
            var t = new Thread(AcceptLoop) { IsBackground = true };
            t.Start();
        }

        public void Stop()
        {
            running = false;
            try { listener.Stop(); } catch { }
            try { listener.Close(); } catch { }
        }

        private void AcceptLoop()
        {
            while (running)
            {
                try
                {
                    var ctx = listener.GetContext();
                    ThreadPool.QueueUserWorkItem(_ => Handle(ctx));
                }
                catch
                {
                    if (!running) break;
                }
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            try
            {
                string rawPath = ctx.Request.RawUrl ?? "/";

                // Native proxy for MyInstants so it works offline-server-free inside SoundPro.exe
                if (rawPath.StartsWith("/api/myinstants", StringComparison.OrdinalIgnoreCase))
                {
                    string target = "https://www.myinstants.com" + rawPath.Substring("/api/myinstants".Length);
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0 Safari/537.36");
                        wc.Headers.Add("Accept-Language", "ru-RU,ru;q=0.9,en;q=0.8");
                        byte[] data = wc.DownloadData(target);
                        ctx.Response.ContentType = target.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                            ? "audio/mpeg"
                            : "text/html; charset=utf-8";
                        ctx.Response.ContentLength64 = data.Length;
                        ctx.Response.OutputStream.Write(data, 0, data.Length);
                    }
                    ctx.Response.Close();
                    return;
                }

                string clean = rawPath.Split('?')[0].TrimStart('/');
                if (string.IsNullOrEmpty(clean)) clean = "index.html";
                string full = Path.GetFullPath(Path.Combine(rootDir, clean.Replace('/', Path.DirectorySeparatorChar)));
                if (!full.StartsWith(Path.GetFullPath(rootDir), StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                    full = Path.Combine(rootDir, "index.html");

                byte[] bytes = File.ReadAllBytes(full);
                ctx.Response.ContentType = GetMime(full);
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { }
            }
        }

        private static string GetMime(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".jpg": return "image/jpeg";
                case ".ico": return "image/x-icon";
                case ".json": return "application/json";
                case ".wasm": return "application/wasm";
                default: return "application/octet-stream";
            }
        }
    }
}
