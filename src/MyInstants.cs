using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal sealed class MyInstantEntry
    {
        public string Title;
        public string Mp3Url;
        public string PageUrl;
        public Color ButtonColor;
    }

    internal static class MyInstantsClient
    {
        private const string BaseUrl = "https://www.myinstants.com";
        private const string TrendsRuUrl = "https://www.myinstants.com/ru/index/ru/";

        static MyInstantsClient()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        public static string SoundsDir
        {
            get
            {
                string dir = Path.Combine(AppSettings.Dir, "sounds");
                try { Directory.CreateDirectory(dir); }
                catch
                {
                    dir = Path.Combine(AppSettings.LegacyDir, "sounds");
                    Directory.CreateDirectory(dir);
                }
                return dir;
            }
        }

        public static List<MyInstantEntry> FetchTrendsRu()
        {
            return ParseListing(DownloadString(TrendsRuUrl));
        }

        public static List<MyInstantEntry> Search(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return FetchTrendsRu();
            string url = BaseUrl + "/ru/search/?name=" + Uri.EscapeDataString(query.Trim());
            return ParseListing(DownloadString(url));
        }

        /// <summary>
        /// Resolves any MyInstants sound page URL, direct MP3 URL, or general audio URL into a title + MP3 URL.
        /// </summary>
        public static MyInstantEntry ResolveUrl(string rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl))
                throw new InvalidOperationException("Вставь ссылку на звук.");

            string url = rawUrl.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (url.StartsWith("/")) url = BaseUrl + url;
                else url = "https://" + url;
            }

            // Direct audio file link (.mp3, .wav, .ogg, .m4a, .flac)
            string lower = url.ToLowerInvariant();
            string pathNoQuery = lower.Split('?')[0];
            if (pathNoQuery.EndsWith(".mp3") || pathNoQuery.EndsWith(".wav") ||
                pathNoQuery.EndsWith(".ogg") || pathNoQuery.EndsWith(".m4a") ||
                pathNoQuery.EndsWith(".flac"))
            {
                string fileName = Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(pathNoQuery));
                return new MyInstantEntry
                {
                    Title = CleanTitle(string.IsNullOrWhiteSpace(fileName) ? "Звук MyInstants" : fileName),
                    Mp3Url = url,
                    PageUrl = url,
                    ButtonColor = Theme.Accent
                };
            }

            // Otherwise fetch HTML page (e.g. https://www.myinstants.com/ru/instant/.../)
            string html = DownloadString(url);

            // Extract /media/sounds/...mp3 from play('...') or href="..."
            string mp3 = null;
            var mPlay = Regex.Match(html, @"play\(\s*'([^']+\.(?:mp3|wav|ogg))'", RegexOptions.IgnoreCase);
            if (mPlay.Success) mp3 = mPlay.Groups[1].Value;

            if (string.IsNullOrEmpty(mp3))
            {
                var mHref = Regex.Match(html, @"(/media/sounds/[^""'\s<>]+\.(?:mp3|wav|ogg))", RegexOptions.IgnoreCase);
                if (mHref.Success) mp3 = mHref.Groups[1].Value;
            }

            if (string.IsNullOrEmpty(mp3))
                throw new InvalidOperationException("На этой странице не найден звук MP3. Убедись, что это ссылка на конкретный звук с myinstants.com.");

            if (mp3.StartsWith("/")) mp3 = BaseUrl + mp3;

            string title = null;
            var mH1 = Regex.Match(html, @"<h1[^>]*>([\s\S]*?)</h1>", RegexOptions.IgnoreCase);
            if (mH1.Success) title = StripTags(mH1.Groups[1].Value);

            if (string.IsNullOrWhiteSpace(title))
            {
                var mTitle = Regex.Match(html, @"<title[^>]*>([\s\S]*?)</title>", RegexOptions.IgnoreCase);
                if (mTitle.Success)
                {
                    title = StripTags(mTitle.Groups[1].Value);
                    int dash = title.IndexOf(" - ", StringComparison.Ordinal);
                    if (dash > 0) title = title.Substring(0, dash);
                }
            }

            if (string.IsNullOrWhiteSpace(title))
                title = Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(mp3.Split('?')[0]));

            return new MyInstantEntry
            {
                Title = CleanTitle(title),
                Mp3Url = mp3,
                PageUrl = url,
                ButtonColor = Theme.Accent
            };
        }

        /// <summary>
        /// Downloads the MP3 into the local sounds\ folder and returns the saved file path.
        /// </summary>
        public static string DownloadToSoundsFolder(MyInstantEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Mp3Url))
                throw new InvalidOperationException("Нет ссылки на MP3");

            string ext = Path.GetExtension(entry.Mp3Url.Split('?')[0]);
            if (string.IsNullOrWhiteSpace(ext) || ext.Length > 6) ext = ".mp3";

            string safeName = SanitizeFileName(entry.Title);
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "myinstant_sound";

            string dir = SoundsDir;
            string dest = Path.Combine(dir, safeName + ext);

            // If file already exists with same name, avoid clobbering a different sound
            if (File.Exists(dest))
            {
                string urlFile = SanitizeFileName(Path.GetFileNameWithoutExtension(entry.Mp3Url.Split('?')[0]));
                if (!string.IsNullOrEmpty(urlFile))
                {
                    string alt = Path.Combine(dir, safeName + "_" + urlFile.Substring(0, Math.Min(12, urlFile.Length)) + ext);
                    dest = alt;
                }
            }

            if (!File.Exists(dest))
            {
                byte[] data = DownloadBytes(entry.Mp3Url);
                if (data == null || data.Length < 128)
                    throw new InvalidOperationException("Скачанный файл пуст или повреждён");
                File.WriteAllBytes(dest, data);
            }

            return dest;
        }

        /// <summary>
        /// Downloads into a temp file for instant preview playback.
        /// </summary>
        public static string DownloadTempPreview(MyInstantEntry entry)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "SoundPadLite_Preview");
            Directory.CreateDirectory(tempDir);
            string hash = Math.Abs(entry.Mp3Url.GetHashCode()).ToString();
            string dest = Path.Combine(tempDir, "preview_" + hash + ".mp3");
            if (!File.Exists(dest))
            {
                byte[] data = DownloadBytes(entry.Mp3Url);
                if (data == null || data.Length < 128)
                    throw new InvalidOperationException("Не удалось загрузить превью");
                File.WriteAllBytes(dest, data);
            }
            return dest;
        }

        private static List<MyInstantEntry> ParseListing(string html)
        {
            var list = new List<MyInstantEntry>();
            if (string.IsNullOrEmpty(html)) return list;

            var blocks = Regex.Split(html, @"<div\s+class=""instant""[^>]*>", RegexOptions.IgnoreCase);
            for (int i = 1; i < blocks.Length; i++)
            {
                string block = blocks[i];
                if (block.Length > 1500) block = block.Substring(0, 1500);

                var mPlay = Regex.Match(block, @"play\(\s*'([^']+\.(?:mp3|wav|ogg))'", RegexOptions.IgnoreCase);
                if (!mPlay.Success) continue;

                string mp3 = mPlay.Groups[1].Value;
                if (mp3.StartsWith("/")) mp3 = BaseUrl + mp3;

                string title = "";
                string pageUrl = "";
                var mLink = Regex.Match(block, @"<a\s+href=""([^""]+)""[^>]*class=""instant-link[^""]*""[^>]*>([\s\S]*?)</a>", RegexOptions.IgnoreCase);
                if (mLink.Success)
                {
                    pageUrl = mLink.Groups[1].Value;
                    if (pageUrl.StartsWith("/")) pageUrl = BaseUrl + pageUrl;
                    title = StripTags(mLink.Groups[2].Value);
                }

                if (string.IsNullOrWhiteSpace(title))
                {
                    var mAlt = Regex.Match(block, @"title=""([^""]+)""", RegexOptions.IgnoreCase);
                    if (mAlt.Success) title = mAlt.Groups[1].Value;
                }
                if (string.IsNullOrWhiteSpace(title))
                    title = Path.GetFileNameWithoutExtension(mp3);

                Color color = Theme.Accent;
                var mCol = Regex.Match(block, @"background-color\s*:\s*#([0-9A-Fa-f]{6})", RegexOptions.IgnoreCase);
                if (mCol.Success)
                {
                    try { color = ColorTranslator.FromHtml("#" + mCol.Groups[1].Value); }
                    catch { }
                }

                list.Add(new MyInstantEntry
                {
                    Title = CleanTitle(title),
                    Mp3Url = mp3,
                    PageUrl = pageUrl,
                    ButtonColor = color
                });
            }

            return list;
        }

        private static string DownloadString(string url)
        {
            byte[] bytes = DownloadBytes(url);
            return Encoding.UTF8.GetString(bytes);
        }

        private static byte[] DownloadBytes(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0 Safari/537.36");
                wc.Headers.Add("Accept-Language", "ru-RU,ru;q=0.9,en;q=0.8");
                return wc.DownloadData(url);
            }
        }

        private static string StripTags(string html)
        {
            string s = Regex.Replace(html ?? "", "<[^>]+>", "");
            return WebUtility.HtmlDecode(s).Trim();
        }

        private static string CleanTitle(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "Звук";
            s = WebUtility.HtmlDecode(s).Replace('\r', ' ').Replace('\n', ' ').Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        private static string SanitizeFileName(string name)
        {
            var sb = new StringBuilder();
            var invalid = Path.GetInvalidFileNameChars();
            foreach (char c in (name ?? ""))
            {
                if (Array.IndexOf(invalid, c) >= 0) sb.Append('_');
                else sb.Append(c);
            }
            string res = sb.ToString().Trim().Trim('.');
            if (res.Length > 64) res = res.Substring(0, 64).Trim();
            return res;
        }
    }

    /// <summary>
    /// Sleek dark neon MyInstants browser + direct link importer dialog.
    /// </summary>
    internal sealed class MyInstantsDialog : Form
    {
        private readonly Action<string, string> onAddSound;
        private readonly Action<string> onPreviewFile;

        private TextBox tbUrl;
        private TextBox tbSearch;
        private FlowLayoutPanel resultsFlow;
        private Label lblStatus;
        private RoundButton btnFetchUrl, btnSearch, btnTrends;
        private bool busy;

        public MyInstantsDialog(Action<string, string> onAddSound, Action<string> onPreviewFile)
        {
            this.onAddSound = onAddSound;
            this.onPreviewFile = onPreviewFile;

            Text = "MyInstants — скачать звуки по ссылке или из каталога";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(880, 620);
            MinimumSize = new Size(720, 480);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            DoubleBuffered = true;

            BuildUi();
            HandleCreated += (s, e) => Theme.DarkTitleBar(Handle);
            Shown += (s, e) => LoadTrendsAsync();
        }

        private void BuildUi()
        {
            // Top bar: Direct Link import
            var topPanel = new Panel { Dock = DockStyle.Top, Height = 114, BackColor = Theme.Panel, Padding = new Padding(18, 12, 18, 10) };
            topPanel.Paint += (s, e) =>
            {
                using (var p = new Pen(Theme.Border))
                    e.Graphics.DrawLine(p, 0, topPanel.Height - 1, topPanel.Width, topPanel.Height - 1);
            };

            topPanel.Controls.Add(new Label
            {
                Text = "ВСТАВИТЬ ССЫЛКУ С MYINSTANTS.COM (страница звука или прямая ссылка .mp3)",
                Font = Theme.Tiny,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(18, 10, 640, 16)
            });

            tbUrl = new TextBox
            {
                Bounds = new Rectangle(18, 30, 650, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Body
            };
            tbUrl.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; ImportFromUrlAsync(); } };

            btnFetchUrl = new RoundButton
            {
                Text = "+ Скачать по ссылке",
                Accent = true,
                CustomAccent = Theme.Accent,
                CustomAccent2 = Theme.Purple,
                Bounds = new Rectangle(680, 27, 180, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnFetchUrl.Click += (s, e) => ImportFromUrlAsync();

            // Search row
            tbSearch = new TextBox
            {
                Bounds = new Rectangle(18, 72, 530, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Body
            };
            tbSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SearchAsync(tbSearch.Text); } };

            btnSearch = new RoundButton
            {
                Text = "Поиск",
                Bounds = new Rectangle(560, 69, 108, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnSearch.Click += (s, e) => SearchAsync(tbSearch.Text);

            btnTrends = new RoundButton
            {
                Text = "Тренды RU",
                CustomAccent = Theme.Pink,
                CustomAccent2 = Theme.Purple,
                Bounds = new Rectangle(680, 69, 180, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnTrends.Click += (s, e) => LoadTrendsAsync();

            topPanel.Controls.AddRange(new Control[] { tbUrl, btnFetchUrl, tbSearch, btnSearch, btnTrends });

            // Status bar
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 34, BackColor = Theme.Panel };
            lblStatus = new Label
            {
                Text = "Загружаю тренды с myinstants.com/ru/index/ru/...",
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 0, 18, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            bottom.Controls.Add(lblStatus);

            // Results grid
            resultsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Bg,
                Padding = new Padding(18, 14, 10, 14),
                AutoScroll = true,
                WrapContents = true
            };

            Controls.Add(resultsFlow);
            Controls.Add(bottom);
            Controls.Add(topPanel);
        }

        private void SetStatus(string text, Color color)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => SetStatus(text, color))); return; }
            lblStatus.Text = text;
            lblStatus.ForeColor = color;
        }

        private void ImportFromUrlAsync()
        {
            if (busy) return;
            string url = tbUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                SetStatus("Сначала вставь ссылку с myinstants.com в верхнее поле.", Theme.Warn);
                return;
            }
            busy = true;
            SetStatus("Загружаю звук по ссылке...", Theme.Accent);

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var entry = MyInstantsClient.ResolveUrl(url);
                    string savedPath = MyInstantsClient.DownloadToSoundsFolder(entry);
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        tbUrl.Clear();
                        if (onAddSound != null) onAddSound(savedPath, entry.Title);
                        SetStatus("Добавлено в SoundPad: " + entry.Title, Theme.Ok);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        SetStatus("Ошибка: " + ex.Message, Theme.Danger);
                    }));
                }
            });
        }

        private void LoadTrendsAsync()
        {
            if (busy) return;
            busy = true;
            SetStatus("Загружаю тренды RU с myinstants.com...", Theme.Accent);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var items = MyInstantsClient.FetchTrendsRu();
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        RenderResults(items);
                        SetStatus("Загружено звуков (Тренды RU): " + items.Count + ". Нажми ▶ для прослушки или «+ В панель».", Theme.Ok);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        SetStatus("Не удалось загрузить каталог: " + ex.Message, Theme.Danger);
                    }));
                }
            });
        }

        private void SearchAsync(string query)
        {
            if (busy) return;
            busy = true;
            SetStatus("Ищу «" + query + "» на myinstants.com...", Theme.Accent);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var items = MyInstantsClient.Search(query);
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        RenderResults(items);
                        SetStatus("Найдено звуков: " + items.Count, items.Count > 0 ? Theme.Ok : Theme.Warn);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() =>
                    {
                        busy = false;
                        SetStatus("Ошибка поиска: " + ex.Message, Theme.Danger);
                    }));
                }
            });
        }

        private void RenderResults(List<MyInstantEntry> items)
        {
            resultsFlow.SuspendLayout();
            foreach (Control c in resultsFlow.Controls) c.Dispose();
            resultsFlow.Controls.Clear();

            foreach (var entry in items)
            {
                var card = BuildResultCard(entry);
                resultsFlow.Controls.Add(card);
            }
            resultsFlow.ResumeLayout();
        }

        private Control BuildResultCard(MyInstantEntry entry)
        {
            var card = new Panel
            {
                Size = new Size(200, 96),
                Margin = new Padding(0, 0, 10, 10),
                BackColor = Theme.Card
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Theme.DrawRound(e.Graphics, new Rectangle(0, 0, card.Width - 1, card.Height - 1), 11, Theme.Border);
                // Colored MyInstants dot
                using (var b = new SolidBrush(entry.ButtonColor))
                    e.Graphics.FillEllipse(b, 12, 14, 14, 14);
            };

            card.Controls.Add(new Label
            {
                Text = entry.Title,
                Font = Theme.Semi,
                ForeColor = Theme.Text,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(32, 10, 158, 40)
            });

            var btnPlay = new RoundButton
            {
                Text = "▶",
                Bounds = new Rectangle(10, 56, 44, 28),
                CustomAccent = entry.ButtonColor,
                CustomAccent2 = Theme.Accent
            };
            btnPlay.Click += (s, e) =>
            {
                SetStatus("Прослушивание: " + entry.Title + "...", Theme.Accent);
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        string tmp = MyInstantsClient.DownloadTempPreview(entry);
                        BeginInvoke(new Action(() =>
                        {
                            if (onPreviewFile != null) onPreviewFile(tmp);
                            SetStatus("Играет превью: " + entry.Title, Theme.Ok);
                        }));
                    }
                    catch (Exception ex)
                    {
                        BeginInvoke(new Action(() => SetStatus("Ошибка превью: " + ex.Message, Theme.Danger)));
                    }
                });
            };

            var btnAdd = new RoundButton
            {
                Text = "+ В панель",
                Accent = true,
                Font = Theme.Small,
                Bounds = new Rectangle(60, 56, 128, 28),
                CustomAccent = Theme.Accent,
                CustomAccent2 = Theme.Purple
            };
            btnAdd.Click += (s, e) =>
            {
                btnAdd.Enabled = false;
                btnAdd.Text = "Загрузка...";
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        string saved = MyInstantsClient.DownloadToSoundsFolder(entry);
                        BeginInvoke(new Action(() =>
                        {
                            btnAdd.Text = "✓ Добавлен";
                            btnAdd.CustomAccent = Theme.Ok;
                            btnAdd.CustomAccent2 = Theme.Accent;
                            btnAdd.Invalidate();
                            if (onAddSound != null) onAddSound(saved, entry.Title);
                            SetStatus("Сохранено в SoundPad: " + entry.Title, Theme.Ok);
                        }));
                    }
                    catch (Exception ex)
                    {
                        BeginInvoke(new Action(() =>
                        {
                            btnAdd.Enabled = true;
                            btnAdd.Text = "+ В панель";
                            SetStatus("Ошибка загрузки: " + ex.Message, Theme.Danger);
                        }));
                    }
                });
            };

            card.Controls.Add(btnPlay);
            card.Controls.Add(btnAdd);
            return card;
        }
    }
}
