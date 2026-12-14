using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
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

    internal static class HotkeyParser
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        public static bool TryParse(string combo, out uint mods, out uint vk)
        {
            mods = 0;
            vk = 0;
            if (string.IsNullOrWhiteSpace(combo)) return false;

            string keyPart = null;
            foreach (var raw in combo.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = raw.Trim();
                if (p.Length == 0) continue;
                var lo = p.ToLowerInvariant();
                if (lo == "ctrl" || lo == "control") mods |= MOD_CONTROL;
                else if (lo == "alt") mods |= MOD_ALT;
                else if (lo == "shift") mods |= MOD_SHIFT;
                else if (lo == "win" || lo == "meta") mods |= MOD_WIN;
                else keyPart = p;
            }
            if (string.IsNullOrEmpty(keyPart)) return false;

            string up = keyPart.ToUpperInvariant();

            // Layout-independent Cyrillic (ЙЦУКЕН) -> physical QWERTY Virtual Key mapping
            if (up.Length == 1)
            {
                char ch = up[0];
                switch (ch)
                {
                    case 'Й': ch = 'Q'; break;
                    case 'Ц': ch = 'W'; break;
                    case 'У': ch = 'E'; break;
                    case 'К': ch = 'R'; break;
                    case 'Е': ch = 'T'; break;
                    case 'Н': ch = 'Y'; break;
                    case 'Г': ch = 'U'; break;
                    case 'Ш': ch = 'I'; break;
                    case 'Щ': ch = 'O'; break;
                    case 'З': ch = 'P'; break;
                    case 'Ф': ch = 'A'; break;
                    case 'Ы': ch = 'S'; break;
                    case 'В': ch = 'D'; break;
                    case 'А': ch = 'F'; break;
                    case 'П': ch = 'G'; break;
                    case 'Р': ch = 'H'; break;
                    case 'О': ch = 'J'; break;
                    case 'Л': ch = 'K'; break;
                    case 'Д': ch = 'L'; break;
                    case 'Я': ch = 'Z'; break;
                    case 'Ч': ch = 'X'; break;
                    case 'С': ch = 'C'; break;
                    case 'М': ch = 'V'; break;
                    case 'И': ch = 'B'; break;
                    case 'Т': ch = 'N'; break;
                    case 'Ь': ch = 'M'; break;
                    case 'Х': vk = 0xDB; return true;
                    case 'Ъ': vk = 0xDD; return true;
                    case 'Ж': vk = 0xBA; return true;
                    case 'Э': vk = 0xDE; return true;
                    case 'Б': vk = 0xBC; return true;
                    case 'Ю': vk = 0xBE; return true;
                    case 'Ё': vk = 0xC0; return true;
                }
                if ((ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z'))
                {
                    vk = (uint)ch;
                    return true;
                }
            }

            if (up.StartsWith("NUM") && up.Length == 4 && up[3] >= '0' && up[3] <= '9')
            {
                vk = (uint)(0x60 + (up[3] - '0'));
                return true;
            }

            if (up.StartsWith("F") && up.Length <= 3)
            {
                int fn;
                if (int.TryParse(up.Substring(1), out fn) && fn >= 1 && fn <= 24)
                {
                    vk = (uint)(0x70 + fn - 1);
                    return true;
                }
            }

            switch (up)
            {
                case "SPACE": case " ": vk = 0x20; return true;
                case "ENTER": case "RETURN": vk = 0x0D; return true;
                case "TAB": vk = 0x09; return true;
                case "BACKSPACE": vk = 0x08; return true;
                case "DELETE": case "DEL": vk = 0x2E; return true;
                case "INSERT": vk = 0x2D; return true;
                case "HOME": vk = 0x24; return true;
                case "END": vk = 0x23; return true;
                case "PAGEUP": vk = 0x21; return true;
                case "PAGEDOWN": vk = 0x22; return true;
                case "ARROWUP": case "UP": vk = 0x26; return true;
                case "ARROWDOWN": case "DOWN": vk = 0x28; return true;
                case "ARROWLEFT": case "LEFT": vk = 0x25; return true;
                case "ARROWRIGHT": case "RIGHT": vk = 0x27; return true;
                case "-": vk = 0xBD; return true;
                case "=": vk = 0xBB; return true;
                case "[": vk = 0xDB; return true;
                case "]": vk = 0xDD; return true;
                case "\\": vk = 0xDC; return true;
                case ";": vk = 0xBA; return true;
                case "'": vk = 0xDE; return true;
                case ",": vk = 0xBC; return true;
                case ".": vk = 0xBE; return true;
                case "/": vk = 0xBF; return true;
                case "`": vk = 0xC0; return true;
            }
            return false;
        }
    }

    internal sealed class HostForm : Form
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int WM_HOTKEY = 0x0312;
        private const int ID_STOP = 9001;
        private const int ID_BASS = 9002;

        private readonly WebView2 webView;
        private readonly LocalAppServer server;
        private readonly Dictionary<int, string> soundHotkeys = new Dictionary<int, string>();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        public HostForm()
        {
            Text = "SoundPro";
            BackColor = Color.FromArgb(5, 5, 5);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1340, 820);
            MinimumSize = new Size(1024, 660);
            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SoundPro-Burgundy.ico");
                if (File.Exists(icoPath))
                    Icon = new Icon(icoPath);
                else
                    Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string wwwDir = Path.Combine(baseDir, "www");
            string configPath = Path.Combine(baseDir, "config.json");
            server = new LocalAppServer(wwwDir, configPath);
            server.Start();

            webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(7, 7, 7)
            };
            Controls.Add(webView);

            Load += async (s, e) =>
            {
                try
                {
                    string userData = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "SoundPro", "WebView2");
                    var opts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required");
                    var env = await CoreWebView2Environment.CreateAsync(null, userData, opts);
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

                    core.WebMessageReceived += OnWebMessageReceived;
                    core.Navigate(server.BaseUrl);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка инициализации WebView2: " + ex.Message, "SoundPro",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                var dict = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                if (dict == null || !dict.ContainsKey("type")) return;
                string type = Convert.ToString(dict["type"]);
                if (type == "registerHotkeys")
                {
                    UpdateGlobalHotkeys(dict);
                }
            }
            catch { }
        }

        private void UpdateGlobalHotkeys(Dictionary<string, object> payload)
        {
            UnregisterAllHotkeys();

            if (payload.ContainsKey("stopHotkey"))
            {
                string hk = Convert.ToString(payload["stopHotkey"]);
                uint m, vk;
                if (HotkeyParser.TryParse(hk, out m, out vk))
                    RegisterHotKey(Handle, ID_STOP, m | HotkeyParser.MOD_NOREPEAT, vk);
            }

            if (payload.ContainsKey("bassHotkey"))
            {
                string hk = Convert.ToString(payload["bassHotkey"]);
                uint m, vk;
                if (HotkeyParser.TryParse(hk, out m, out vk))
                    RegisterHotKey(Handle, ID_BASS, m | HotkeyParser.MOD_NOREPEAT, vk);
            }

            if (payload.ContainsKey("sounds"))
            {
                var arr = payload["sounds"] as System.Collections.IEnumerable;
                if (arr != null)
                {
                    int nextId = 100;
                    foreach (var entryObj in arr)
                    {
                        var entry = entryObj as Dictionary<string, object>;
                        if (entry == null) continue;
                        string id = entry.ContainsKey("id") ? Convert.ToString(entry["id"]) : null;
                        string hk = entry.ContainsKey("hotkey") ? Convert.ToString(entry["hotkey"]) : null;
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(hk)) continue;
                        uint m, vk;
                        if (HotkeyParser.TryParse(hk, out m, out vk))
                        {
                            if (RegisterHotKey(Handle, nextId, m | HotkeyParser.MOD_NOREPEAT, vk))
                            {
                                soundHotkeys[nextId] = id;
                                nextId++;
                            }
                        }
                    }
                }
            }
        }

        private void UnregisterAllHotkeys()
        {
            try
            {
                UnregisterHotKey(Handle, ID_STOP);
                UnregisterHotKey(Handle, ID_BASS);
                foreach (var id in soundHotkeys.Keys)
                    UnregisterHotKey(Handle, id);
            }
            catch { }
            soundHotkeys.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && webView != null && webView.CoreWebView2 != null)
            {
                int id = m.WParam.ToInt32();
                if (id == ID_STOP)
                {
                    webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"hotkey\",\"action\":\"stop\"}");
                    return;
                }
                if (id == ID_BASS)
                {
                    webView.CoreWebView2.PostWebMessageAsJson("{\"type\":\"hotkey\",\"action\":\"bass\"}");
                    return;
                }
                string soundId;
                if (soundHotkeys.TryGetValue(id, out soundId))
                {
                    string msg = json.Serialize(new Dictionary<string, object>
                    {
                        { "type", "hotkey" },
                        { "action", "play" },
                        { "id", soundId }
                    });
                    webView.CoreWebView2.PostWebMessageAsJson(msg);
                    return;
                }
            }
            base.WndProc(ref m);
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
            UnregisterAllHotkeys();
            try { server.Stop(); } catch { }
            base.OnFormClosing(e);
        }
    }

    internal class TimeoutWebClient : WebClient
    {
        private readonly int timeoutMs;
        public TimeoutWebClient(int timeoutMs = 10000) { this.timeoutMs = timeoutMs; }
        protected override WebRequest GetWebRequest(Uri address)
        {
            var req = base.GetWebRequest(address);
            if (req != null) req.Timeout = timeoutMs;
            return req;
        }
    }

    internal sealed class LocalAppServer
    {
        private readonly string rootDir;
        private readonly string configPath;
        private readonly string soundsDir;
        private readonly HttpListener listener;
        private readonly int port;
        private volatile bool running;

        public string BaseUrl { get { return "http://127.0.0.1:" + port + "/"; } }

        public LocalAppServer(string rootDir, string configPath)
        {
            this.rootDir = rootDir;
            this.configPath = configPath;
            this.soundsDir = Path.Combine(Path.GetDirectoryName(configPath) ?? rootDir, "sounds");
            try { if (!Directory.Exists(this.soundsDir)) Directory.CreateDirectory(this.soundsDir); } catch { }
            this.port = FindPreferredOrFreePort(18945);
            listener = new HttpListener();
            listener.Prefixes.Add(BaseUrl);
        }

        private static int FindPreferredOrFreePort(int preferred)
        {
            try
            {
                var test = new TcpListener(IPAddress.Loopback, preferred);
                test.Start();
                test.Stop();
                return preferred;
            }
            catch
            {
                var l = new TcpListener(IPAddress.Loopback, 0);
                l.Start();
                int p = ((IPEndPoint)l.LocalEndpoint).Port;
                l.Stop();
                return p;
            }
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

                // Persistent local audio upload & serving (saved in sounds\ next to SoundPro.exe)
                if (rawPath.StartsWith("/api/sounds/upload", StringComparison.OrdinalIgnoreCase) && ctx.Request.HttpMethod == "POST")
                {
                    try
                    {
                        string ext = ".mp3";
                        int ei = rawPath.IndexOf("ext=", StringComparison.OrdinalIgnoreCase);
                        if (ei >= 0)
                        {
                            string rawExt = Uri.UnescapeDataString(rawPath.Substring(ei + 4).Split('&')[0]).Trim().ToLowerInvariant();
                            if (rawExt == ".mp3" || rawExt == ".wav" || rawExt == ".ogg" || rawExt == ".flac" || rawExt == ".m4a" || rawExt == ".aac")
                                ext = rawExt;
                        }
                        if (!Directory.Exists(soundsDir)) Directory.CreateDirectory(soundsDir);
                        string fileName = Guid.NewGuid().ToString("N") + ext;
                        string destPath = Path.Combine(soundsDir, fileName);
                        using (var fs = File.Create(destPath))
                        {
                            ctx.Request.InputStream.CopyTo(fs);
                        }
                        string respJson = "{\"url\":\"/api/sounds/" + fileName + "\"}";
                        byte[] respBytes = Encoding.UTF8.GetBytes(respJson);
                        ctx.Response.ContentType = "application/json; charset=utf-8";
                        ctx.Response.ContentLength64 = respBytes.Length;
                        ctx.Response.OutputStream.Write(respBytes, 0, respBytes.Length);
                    }
                    catch
                    {
                        ctx.Response.StatusCode = 500;
                    }
                    ctx.Response.Close();
                    return;
                }

                if (rawPath.StartsWith("/api/sounds/", StringComparison.OrdinalIgnoreCase))
                {
                    string fileName = Path.GetFileName(rawPath.Split('?')[0].Substring("/api/sounds/".Length));
                    string fullAudio = Path.Combine(soundsDir, fileName);
                    if (!string.IsNullOrEmpty(fileName) && File.Exists(fullAudio))
                    {
                        byte[] audioBytes = File.ReadAllBytes(fullAudio);
                        ctx.Response.ContentType = GetMime(fullAudio);
                        ctx.Response.ContentLength64 = audioBytes.Length;
                        ctx.Response.OutputStream.Write(audioBytes, 0, audioBytes.Length);
                    }
                    else
                    {
                        ctx.Response.StatusCode = 404;
                    }
                    ctx.Response.Close();
                    return;
                }

                // Persistent JSON settings API (config.json next to SoundPro.exe)
                if (rawPath.StartsWith("/api/config", StringComparison.OrdinalIgnoreCase))
                {
                    if (ctx.Request.HttpMethod == "POST")
                    {
                        using (var sr = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                        {
                            string body = sr.ReadToEnd();
                            File.WriteAllText(configPath, body, new UTF8Encoding(false));
                        }
                        byte[] ok = Encoding.UTF8.GetBytes("{\"ok\":true}");
                        ctx.Response.ContentType = "application/json";
                        ctx.Response.ContentLength64 = ok.Length;
                        ctx.Response.OutputStream.Write(ok, 0, ok.Length);
                        ctx.Response.Close();
                        return;
                    }
                    else
                    {
                        string content = File.Exists(configPath) ? File.ReadAllText(configPath, Encoding.UTF8) : "{}";
                        byte[] bytes = Encoding.UTF8.GetBytes(content);
                        ctx.Response.ContentType = "application/json; charset=utf-8";
                        ctx.Response.ContentLength64 = bytes.Length;
                        ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                        ctx.Response.Close();
                        return;
                    }
                }

                // Check GitHub for newer SoundPro releases
                if (rawPath.StartsWith("/api/check-update", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        using (var wc = new TimeoutWebClient(8000))
                        {
                            wc.Encoding = Encoding.UTF8;
                            wc.Headers.Add("User-Agent", "SoundPro-Desktop/2.0.0");
                            wc.Headers.Add("Accept", "application/vnd.github+json");
                            string ghJson = wc.DownloadString("https://api.github.com/repos/mentoll197/SoundPro/releases/latest");
                            var ser = new JavaScriptSerializer();
                            var obj = ser.Deserialize<Dictionary<string, object>>(ghJson);
                            string tag = obj != null && obj.ContainsKey("tag_name") ? Convert.ToString(obj["tag_name"]) : "v2.0.0";
                            string url = obj != null && obj.ContainsKey("html_url") ? Convert.ToString(obj["html_url"]) : "https://github.com/mentoll197/SoundPro/releases";
                            string name = obj != null && obj.ContainsKey("name") ? Convert.ToString(obj["name"]) : tag;

                            bool hasUpdate = IsNewerVersion(tag, "v2.0.0");
                            var respObj = new Dictionary<string, object>
                            {
                                { "currentVersion", "v2.0.0" },
                                { "latestVersion", tag },
                                { "releaseName", name },
                                { "releaseUrl", url },
                                { "hasUpdate", hasUpdate }
                            };
                            byte[] outBytes = Encoding.UTF8.GetBytes(ser.Serialize(respObj));
                            ctx.Response.ContentType = "application/json; charset=utf-8";
                            ctx.Response.ContentLength64 = outBytes.Length;
                            ctx.Response.OutputStream.Write(outBytes, 0, outBytes.Length);
                        }
                    }
                    catch
                    {
                        byte[] fb = Encoding.UTF8.GetBytes("{\"currentVersion\":\"v2.0.0\",\"hasUpdate\":false}");
                        ctx.Response.ContentType = "application/json; charset=utf-8";
                        ctx.Response.ContentLength64 = fb.Length;
                        ctx.Response.OutputStream.Write(fb, 0, fb.Length);
                    }
                    ctx.Response.Close();
                    return;
                }

                // Native proxy for sound effects catalog
                if (rawPath.StartsWith("/api/myinstants", StringComparison.OrdinalIgnoreCase))
                {
                    string target = "https://www.myinstants.com" + rawPath.Substring("/api/myinstants".Length);
                    using (var wc = new TimeoutWebClient(12000))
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

                byte[] fileBytes = File.ReadAllBytes(full);
                ctx.Response.ContentType = GetMime(full);
                ctx.Response.ContentLength64 = fileBytes.Length;
                ctx.Response.OutputStream.Write(fileBytes, 0, fileBytes.Length);
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { }
            }
        }

        private static bool IsNewerVersion(string latest, string current)
        {
            try
            {
                Version vLatest = new Version((latest ?? "0.0.0").TrimStart('v', 'V').Split('-')[0]);
                Version vCurrent = new Version((current ?? "0.0.0").TrimStart('v', 'V').Split('-')[0]);
                return vLatest > vCurrent;
            }
            catch
            {
                return !string.Equals(latest, current, StringComparison.OrdinalIgnoreCase);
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
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".ogg": return "audio/ogg";
                case ".flac": return "audio/flac";
                case ".m4a": return "audio/mp4";
                case ".aac": return "audio/aac";
                default: return "application/octet-stream";
            }
        }
    }
}
