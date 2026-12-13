using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZYXTool
{
    static class Program
    {
        const string HtmlName = "Z-YX采集视频时长管理系统.html";
        static string root = "";
        static int port = 0;
        static TcpListener listener = null;
        static Form window;
        static Label pathLabel;
        static Label portLabel;
        static TextBox dropBox;
        static NotifyIcon tray;
        static bool showWindow=false;

        static string HtmlPath()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            string beside = Path.Combine(dir, HtmlName);
            if (File.Exists(beside)) return beside;
            string cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Z-YX采集视频时长系统");
            Directory.CreateDirectory(cache);
            string cached = Path.Combine(cache, HtmlName);
            try
            {
                using (Stream s = typeof(Program).Assembly.GetManifestResourceStream("APP_HTML"))
                {
                    if (s != null)
                    {
                        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        {
                            File.WriteAllText(cached, r.ReadToEnd(), new UTF8Encoding(false));
                        }
                    }
                }
            }
            catch { }
            return cached;
        }

        [STAThread]
        static void Main(string[] args)
        {
            bool noOpen = false;
            foreach (string a in args)
            {
                string t = a.Trim().Trim('"');
                if (t == "--noopen") { noOpen = true; continue; }
                if (t == "--window") { showWindow = true; continue; }
                if (Directory.Exists(t)) root = t;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            EnsureShotDirs();
            BuildWindow();
            if (root == "")
            {
                string saved = SavedRoot();
                if (saved != "" && Directory.Exists(saved)) root = saved;
            }
            if (root == "") PickFolder(true);
            StartServer();
            RefreshUi();
            if (!noOpen) OpenPage();
            if (showWindow) { window.Show(); Application.Run(window); }
            else { SetupTray(); Application.Run(); }
        }

        static void SetupTray()
        {
            try
            {
                tray = new NotifyIcon();
                try { tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                tray.Text = "Z-YX 采集视频时长管理系统（在托盘运行）";
                tray.Visible = true;
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.Items.Add("打开工具网页", null, (s, e) => OpenPage());
                menu.Items.Add("选择采集文件夹", null, (s, e) => PickFolder(false));
                menu.Items.Add("显示控制窗口", null, (s, e) => ShowWindow());
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("退出", null, (s, e) => QuitApp());
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += (s, e) => OpenPage();
            }
            catch { }
        }

        static void ShowWindow()
        {
            try
            {
                if (window == null) return;
                window.ShowInTaskbar = true;
                window.Show();
                window.WindowState = FormWindowState.Normal;
                window.Activate();
            }
            catch { }
        }

        static void QuitApp()
        {
            try { if (tray != null) tray.Visible = false; } catch { }
            try { if (listener != null) listener.Stop(); } catch { }
            Application.Exit();
        }

        static void HideWindowToTray()
        {
            try
            {
                if (window == null) return;
                window.Hide();
                window.ShowInTaskbar = false;
            }
            catch { }
        }
        static void BuildWindow()
        {
            window = new Form();
            window.Text = "Z-YX 采集视频时长管理系统";
            window.StartPosition = FormStartPosition.CenterScreen;
            window.FormBorderStyle = FormBorderStyle.FixedSingle;
            window.MaximizeBox = false;
            window.ClientSize = new Size(620, 250);
            window.BackColor = Color.FromArgb(245, 247, 250);
            window.AllowDrop = true;

            Label title = new Label();
            title.Text = "Z-YX 采集视频时长管理系统";
            title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(28, 22);
            window.Controls.Add(title);

            Label tip = new Label();
            tip.Text = "把这个小窗口留着别关：网页上的「打开文件夹」要靠它才能弹出资源管理器。";
            tip.Font = new Font("Microsoft YaHei UI", 9F);
            tip.ForeColor = Color.FromArgb(120, 130, 145);
            tip.AutoSize = true;
            tip.Location = new Point(30, 56);
            window.Controls.Add(tip);

            Label cap1 = new Label();
            cap1.Text = "采集路径";
            cap1.Font = new Font("Microsoft YaHei UI", 9F);
            cap1.ForeColor = Color.FromArgb(90, 100, 115);
            cap1.AutoSize = true;
            cap1.Location = new Point(30, 92);
            window.Controls.Add(cap1);

            pathLabel = new Label();
            pathLabel.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            pathLabel.ForeColor = Color.FromArgb(30, 40, 55);
            pathLabel.AutoEllipsis = true;
            pathLabel.Size = new Size(560, 24);
            pathLabel.Location = new Point(30, 114);
            window.Controls.Add(pathLabel);

            Label cap2 = new Label();
            cap2.Text = "本地端口";
            cap2.Font = new Font("Microsoft YaHei UI", 9F);
            cap2.ForeColor = Color.FromArgb(90, 100, 115);
            cap2.AutoSize = true;
            cap2.Location = new Point(30, 146);
            window.Controls.Add(cap2);

            portLabel = new Label();
            portLabel.Font = new Font("Microsoft YaHei UI", 9F);
            portLabel.ForeColor = Color.FromArgb(30, 40, 55);
            portLabel.AutoSize = true;
            portLabel.Location = new Point(100, 146);
            window.Controls.Add(portLabel);

            Button pick = new Button();
            pick.Text = "重新选择采集文件夹";
            pick.Size = new Size(160, 34);
            pick.Location = new Point(30, 190);
            pick.Click += (s, e) => PickFolder(false);
            window.Controls.Add(pick);

            Button open = new Button();
            open.Text = "打开工具网页";
            open.Size = new Size(120, 34);
            open.Location = new Point(200, 190);
            open.Click += (s, e) => OpenPage();
            window.Controls.Add(open);

            Button quit = new Button();
            quit.Text = "退出";
            quit.Size = new Size(80, 34);
            quit.Location = new Point(330, 190);
            quit.Click += (s, e) => { try { if (listener != null) listener.Stop(); } catch { } window.Close(); };
            window.Controls.Add(quit);

            dropBox = new TextBox();
            dropBox.Size = new Size(1, 1);
            dropBox.Location = new Point(-10, -10);
            window.Controls.Add(dropBox);

            window.FormClosing += (s, e) =>
            {
                if (tray != null && tray.Visible) { e.Cancel = true; HideWindowToTray(); }
            };
            window.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            window.DragDrop += (s, e) =>
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0 && Directory.Exists(files[0]))
                {
                    SetRoot(files[0]);
                }
            };
        }

        static void PickFolder(bool first)
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = first ? "请选择采集文件夹（存放视频和 meta.json 的那一层）" : "重新选择采集文件夹";
                dlg.ShowNewFolderButton = false;
                if (root != "") dlg.SelectedPath = root;
                if (dlg.ShowDialog(window) == DialogResult.OK)
                {
                    SetRoot(dlg.SelectedPath);
                }
            }
        }

        static void RefreshUi()
        {
            if (pathLabel != null) pathLabel.Text = root == "" ? "（还没有选择文件夹）" : root;
            if (portLabel != null) portLabel.Text = port == 0 ? "尚未启动" : ("http://127.0.0.1:" + port + "（仅本机可见）");
        }

        static void StartServer()
        {
            Exception last = null;
            for (int p = 8765; p <= 8815; p++)
            {
                try
                {
                    TcpListener l = new TcpListener(IPAddress.Loopback, p);
                    l.Start();
                    listener = l;
                    port = p;
                    Thread th = new Thread(() => ServeLoop(l));
                    th.IsBackground = true;
                    th.Start();
                    return;
                }
                catch (Exception ex) { last = ex; }
            }
            MessageBox.Show("启动本地服务失败：" + (last == null ? "端口都被占用" : last.Message));
        }

        static void ServeLoop(TcpListener l)
        {
            while (true)
            {
                Socket client;
                try { client = l.AcceptSocket(); }
                catch { return; }
                Thread th = new Thread(() =>
                {
                    try { Handle(client); }
                    catch { }
                    finally { try { client.Close(); } catch { } }
                });
                th.IsBackground = true;
                th.Start();
            }
        }

        static void Handle(Socket client)
        {
            NetworkStream ns = new NetworkStream(client, false);
            MemoryStream headBuf = new MemoryStream();
            byte[] buf = new byte[16384];
            int headerEnd = -1;
            while (headerEnd < 0)
            {
                int n = ns.Read(buf, 0, buf.Length);
                if (n <= 0) break;
                headBuf.Write(buf, 0, n);
                byte[] probe = headBuf.ToArray();
                for (int i = 0; i + 3 < probe.Length; i++)
                {
                    if (probe[i] == 13 && probe[i + 1] == 10 && probe[i + 2] == 13 && probe[i + 3] == 10) { headerEnd = i; break; }
                }
            }
            byte[] all = headBuf.ToArray();
            if (all.Length == 0) return;
            string headText = Encoding.UTF8.GetString(all, 0, headerEnd < 0 ? all.Length : headerEnd);
            string[] lines = headText.Split(new string[] { "\r\n" }, StringSplitOptions.None);
            string[] parts = lines[0].Split(' ');
            if (parts.Length < 2) return;
            string method = parts[0];
            string url = parts[1];
            Dictionary<string, string> headers = new Dictionary<string, string>();
            for (int i = 1; i < lines.Length; i++)
            {
                int c = lines[i].IndexOf(':');
                if (c > 0) headers[lines[i].Substring(0, c).Trim().ToLowerInvariant()] = lines[i].Substring(c + 1).Trim();
            }
            string query = "";
            int qm = url.IndexOf('?');
            if (qm >= 0) { query = url.Substring(qm + 1); url = url.Substring(0, qm); }

            int contentLength = 0;
            if (headers.ContainsKey("content-length")) int.TryParse(headers["content-length"], out contentLength);
            byte[] body = new byte[0];
            if (contentLength > 0)
            {
                MemoryStream bodyMs = new MemoryStream();
                int already = Math.Max(0, all.Length - (headerEnd + 4));
                if (already > 0) bodyMs.Write(all, headerEnd + 4, Math.Min(already, contentLength));
                while (bodyMs.Length < contentLength)
                {
                    int n = ns.Read(buf, 0, (int)Math.Min(buf.Length, contentLength - bodyMs.Length));
                    if (n <= 0) break;
                    bodyMs.Write(buf, 0, n);
                }
                body = bodyMs.ToArray();
            }

            if (method == "OPTIONS")
            {
                string cors = "HTTP/1.1 204 No Content\r\n"
                    + "Access-Control-Allow-Origin: *\r\n"
                    + "Access-Control-Allow-Methods: GET, POST, OPTIONS\r\n"
                    + "Access-Control-Allow-Headers: Content-Type\r\n"
                    + "Access-Control-Max-Age: 600\r\n"
                    + "Content-Length: 0\r\n"
                    + "Connection: close\r\n\r\n";
                byte[] cb = Encoding.ASCII.GetBytes(cors);
                try { ns.Write(cb, 0, cb.Length); } catch { }
                return;
            }

            string json;
            switch (url)
            {
                case "/ping":
                    json = "{\"ok\":true,\"root\":" + Json(root) + ",\"port\":" + port + ",\"saveDir\":" + Json(SaveDir()) + "}";
                    Send(ns, 200, json);
                    break;
                case "/state":
                    json = "{\"ok\":true,\"root\":" + Json(root) + ",\"port\":" + port + ",\"html\":" + Json(HtmlPath()) + ",\"saveDir\":" + Json(SaveDir()) + "}";
                    Send(ns, 200, json);
                    break;
                case "/exists":
                {
                    string p = Param(query, "p");
                    bool isDir = p != "" && Directory.Exists(p);
                    bool isFile = p != "" && File.Exists(p);
                    json = "{\"ok\":true,\"exists\":" + ((isDir || isFile) ? "true" : "false") + ",\"dir\":" + (isDir ? "true" : "false") + "}";
                    Send(ns, 200, json);
                    break;
                }
                case "/open":
                {
                    string p = Param(query, "p");
                    bool ok = false;
                    if (p != "" && (Directory.Exists(p) || File.Exists(p)))
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + p + "\"") { UseShellExecute = true });
                            ok = true;
                        }
                        catch { ok = false; }
                    }
                    json = "{\"ok\":" + (ok ? "true" : "false") + ",\"path\":" + Json(p) + "}";
                    Send(ns, 200, json);
                    break;
                }
                case "/iploc":
                    Send(ns, 200, IpLocJson());
                    break;
                case "/list":
                {
                    string p = Param(query, "p");
                    if (p == "") p = root;
                    Send(ns, 200, ListJson(p));
                    break;
                }
                case "/probe":
                {
                    string p = Param(query, "p");
                    bool plain = false; string kind = "";
                    bool sniffed = SniffPlain(p, out plain, out kind);
                    if (sniffed && !plain)
                    {
                        Send(ns, 200, "{\"ok\":false,\"plain\":false,\"encrypted\":true,\"kind\":" + Json(kind) + ",\"error\":\"加密/非标准容器（文件头没有 ftyp/moov）\"}");
                        break;
                    }
                    double dur; int w, h; string err;
                    bool ok = ProbeMp4(p, out dur, out w, out h, out err);
                    if (ok) Send(ns, 200, "{\"ok\":true,\"plain\":true,\"encrypted\":false,\"duration\":" + dur.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + ",\"width\":" + w + ",\"height\":" + h + ",\"source\":\"container\"}");
                    else Send(ns, 200, "{\"ok\":false,\"plain\":true,\"encrypted\":false,\"error\":" + Json(err) + "}");
                    break;
                }
                case "/pts":
                {
                    string p = Param(query, "p");
                    double pd; string perr;
                    if (PtsDuration(p, out pd, out perr)) Send(ns, 200, "{\"ok\":true,\"duration\":" + pd.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture) + ",\"source\":\"pts\"}");
                    else Send(ns, 200, "{\"ok\":false,\"error\":" + Json(perr) + "}");
                    break;
                }
                case "/file":
                {
                    string p = Param(query, "p");
                    ServeFile(ns, p, headers);
                    break;
                }
                case "/pickdir":
                {
                    string picked = PickDirFromUi();
                    if (picked != "")
                    {
                        SetSaveDir(picked);
                        Send(ns, 200, "{\"ok\":true,\"dir\":" + Json(picked) + "}");
                    }
                    else Send(ns, 200, "{\"ok\":false,\"dir\":\"\"}");
                    break;
                }
                case "/savecfg":
                    Send(ns, 200, "{\"ok\":true,\"saveDir\":" + Json(SaveDir()) + "}");
                    break;
                case "/save":
                {
                    string name = Path.GetFileName(Param(query, "name"));
                    string dir = SaveDir();
                    if (dir == "" || !Directory.Exists(dir))
                    {
                        Send(ns, 200, "{\"ok\":false,\"error\":\"未设置自动保存目录\"}");
                        break;
                    }
                    if (name == "" || body.Length == 0)
                    {
                        Send(ns, 200, "{\"ok\":false,\"error\":\"内容为空\"}");
                        break;
                    }
                    try
                    {
                        string full = Path.Combine(dir, name);
                        File.WriteAllBytes(full, body);
                        Send(ns, 200, "{\"ok\":true,\"path\":" + Json(full) + "}");
                    }
                    catch (Exception ex)
                    {
                        Send(ns, 200, "{\"ok\":false,\"error\":" + Json(ex.Message) + "}");
                    }
                    break;
                }
                case "/shot":
                {
                    string name = Path.GetFileName(Param(query, "name"));
                    string sub = Param(query, "sub");
                    string baseDir = ShotRoot();
                    string dir = baseDir;
                    try
                    {
                        EnsureShotDirs();
                        if (sub != "") dir = Path.Combine(baseDir, sub);
                        Directory.CreateDirectory(dir);
                        if (name == "" || body.Length == 0)
                        {
                            Send(ns, 200, "{\"ok\":false,\"error\":\"内容为空\"}");
                            break;
                        }
                        string full = Path.Combine(dir, name);
                        File.WriteAllBytes(full, body);
                        Send(ns, 200, "{\"ok\":true,\"path\":" + Json(full) + ",\"dir\":" + Json(dir) + "}");
                    }
                    catch (Exception ex)
                    {
                        Send(ns, 200, "{\"ok\":false,\"error\":" + Json(ex.Message) + "}");
                    }
                    break;
                }                case "/saveroot":
                {
                    string p = Param(query, "p");
                    if (p != "" && Directory.Exists(p)) { SetRoot(p); Send(ns, 200, "{\"ok\":true,\"root\":" + Json(root) + "}"); }
                    else Send(ns, 200, "{\"ok\":false}");
                    break;
                }
                default:
                    Send(ns, 404, "{\"ok\":false}");
                    break;
            }
        }

        static string Param(string query, string key)
        {
            foreach (string kv in query.Split('&'))
            {
                if (kv.StartsWith(key + "=")) return Uri.UnescapeDataString(kv.Substring(key.Length + 1));
            }
            return "";
        }

        static string Json(string s)
        {
            if (s == null) s = "";
            StringBuilder sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append("\"");
            return sb.ToString();
        }

        static void Send(NetworkStream ns, int code, string body)
        {
            byte[] payload = Encoding.UTF8.GetBytes(body);
            string head = "HTTP/1.1 " + code + (code == 200 ? " OK" : " Not Found") + "\r\n"
                + "Content-Type: application/json; charset=utf-8\r\n"
                + "Access-Control-Allow-Origin: *\r\n"
                + "Cache-Control: no-store\r\n"
                + "Content-Length: " + payload.Length + "\r\n"
                + "Connection: close\r\n\r\n";
            byte[] headBytes = Encoding.ASCII.GetBytes(head);
            ns.Write(headBytes, 0, headBytes.Length);
            ns.Write(payload, 0, payload.Length);
            ns.Flush();
        }

        static readonly string[] VideoExt = { ".mp4", ".mov", ".m4v", ".webm", ".avi", ".mkv", ".mpg", ".mpeg", ".3gp", ".mts", ".m2ts" };

        static string JsonStr(string text, string key)
        {
            if (string.IsNullOrEmpty(text)) return "";
            int i = text.IndexOf("\"" + key + "\"");
            if (i < 0) return "";
            int c = text.IndexOf(':', i + key.Length + 2);
            if (c < 0) return "";
            int q1 = text.IndexOf('"', c);
            if (q1 < 0) return "";
            int q2 = text.IndexOf('"', q1 + 1);
            if (q2 < 0) return "";
            return text.Substring(q1 + 1, q2 - q1 - 1);
        }

        static string FetchText(string url, Encoding enc)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)";
                req.Accept = "application/json,text/plain,*/*";
                req.Timeout = 6000;
                req.ReadWriteTimeout = 6000;
                req.KeepAlive = false;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream st = resp.GetResponseStream())
                {
                    MemoryStream ms = new MemoryStream();
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = st.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    return enc.GetString(ms.ToArray());
                }
            }
            catch { return ""; }
        }

        static string ipLocCache = null;
        static DateTime ipLocCacheAt = DateTime.MinValue;
        static string IpCacheFile()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Z-YX采集视频时长系统");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "ipcache.json");
            }
            catch { return ""; }
        }

        static string IpLocJson()
        {
            if (ipLocCache != null && (DateTime.Now - ipLocCacheAt).TotalMinutes < 10) return ipLocCache;
            string province = "", city = "", district = "", ip = "", source = "";
            string text = FetchText("https://api.vore.top/api/IPdata", Encoding.UTF8);
            if (text != "")
            {
                province = JsonStr(text, "info1");
                city = JsonStr(text, "info2");
                district = JsonStr(text, "info3");
                ip = JsonStr(text, "text");
                if (province != "" || city != "") source = "vore";
            }
            if (source == "")
            {
                string t2 = FetchText("https://whois.pconline.com.cn/ipJson.jsp?json=true", Encoding.GetEncoding(936));
                if (t2 != "")
                {
                    province = JsonStr(t2, "pro");
                    city = JsonStr(t2, "city");
                    district = JsonStr(t2, "region");
                    ip = JsonStr(t2, "ip");
                    if (province != "" || city != "") source = "pconline";
                }
            }
            if (source == "")
            {
                string t3 = FetchText("https://myip.ipip.net/", Encoding.UTF8);
                Match m = Regex.Match(t3, "来自于：\\s*(\\S+)\\s+(\\S+)\\s*(\\S*)");
                if (m.Success)
                {
                    string p1 = m.Groups[1].Value, c1 = m.Groups[2].Value;
                    string[] muni = { "北京", "上海", "天津", "重庆" };
                    if (Array.IndexOf(muni, p1) >= 0) province = p1 + "市";
                    else if (!p1.EndsWith("省") && !p1.EndsWith("市") && !p1.EndsWith("自治区")) province = p1 + "省";
                    else province = p1;
                    if (c1 != "" && c1 != "中国") city = (c1.EndsWith("市") || c1.EndsWith("区") || c1.EndsWith("州")) ? c1 : c1 + "市";
                    Match mi = Regex.Match(t3, "当前 IP：\\s*([0-9a-fA-F:\\.]+)");
                    if (mi.Success) ip = mi.Groups[1].Value;
                    source = "ipip";
                }
            }
            string cacheFile = IpCacheFile();
            if (source == "" && cacheFile != "" && File.Exists(cacheFile))
            {
                try
                {
                    string cached = File.ReadAllText(cacheFile, Encoding.UTF8);
                    province = JsonStr(cached, "province");
                    city = JsonStr(cached, "city");
                    district = JsonStr(cached, "district");
                    ip = JsonStr(cached, "ip");
                    if (province != "" || city != "") source = "cache";
                }
                catch { }
            }
            string json = "{\"ok\":" + (source != "" ? "true" : "false")
                + ",\"province\":" + Json(province) + ",\"city\":" + Json(city)
                + ",\"district\":" + Json(district) + ",\"ip\":" + Json(ip)
                + ",\"source\":" + Json(source) + "}";
            if (source != "" && source != "cache" && cacheFile != "")
            {
                try { File.WriteAllText(cacheFile, json, Encoding.UTF8); } catch { }
            }
            ipLocCache = json;
            ipLocCacheAt = DateTime.Now;
            return ipLocCache;
        }
        static string ListJson(string dir)
        {
            if (dir == "" || !Directory.Exists(dir)) return "{\"ok\":false,\"error\":\"目录不存在\",\"files\":[]}";
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"ok\":true,\"root\":").Append(Json(dir)).Append(",\"files\":[");
            bool first = true;
            int count = 0;
            try
            {
                foreach (string f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(f).ToLowerInvariant();
                    bool isVideo = false;
                    foreach (string ext in VideoExt) { if (name.EndsWith(ext)) { isVideo = true; break; } }
                    bool isMeta = name == "meta.json" || (name.StartsWith("meta_") && name.EndsWith(".json"));
                    bool isPts = name.EndsWith("_pts.csv");
                    if (!isVideo && !isMeta && !isPts) continue;
                    if (count >= 20000) break;
                    count++;
                    string rel = f.Substring(dir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    long size = 0;
                    try { size = new FileInfo(f).Length; } catch { }
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append("{\"rel\":").Append(Json(rel)).Append(",\"abs\":").Append(Json(f))
                      .Append(",\"size\":").Append(size)
                      .Append(",\"kind\":").Append(isVideo ? "\"video\"" : (isMeta ? "\"meta\"" : "\"pts\"")).Append('}');
                }
            }
            catch (Exception ex)
            {
                return "{\"ok\":false,\"error\":" + Json(ex.Message) + ",\"files\":[]}";
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static long Be64(byte[] b, int o)
        {
            long v = 0;
            for (int i = 0; i < 8; i++) v = (v << 8) | b[o + i];
            return v;
        }

        static uint Be32(byte[] b, int o)
        {
            return (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);
        }

        static string BoxType(byte[] b, int o)
        {
            return Encoding.ASCII.GetString(b, o, 4);
        }

        // 容器嗅探：区分明文容器与「整体加密 / 非标准」文件（凌迪、WristCam 等腕部设备会写加密 mp4）
        static bool SniffPlain(string path, out bool plain, out string kind)
        {
            plain = false; kind = "未知";
            try
            {
                if (path == "" || !File.Exists(path)) { kind = "文件不存在"; return false; }
                byte[] b = new byte[4096];
                int n;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    n = fs.Read(b, 0, b.Length);
                }
                if (n <= 0) { kind = "读不到文件头"; return false; }
                if (n >= 189 && b[0] == 0x47 && b[188] == 0x47) { plain = true; kind = "MPEG-TS"; return true; }
                if (n >= 2 && b[0] == 0xFF && b[1] == 0xD8) { plain = true; kind = "JPEG"; return true; }
                if (n >= 4 && b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3) { plain = true; kind = "EBML"; return true; }
                string head = Encoding.ASCII.GetString(b, 0, n);
                if (head.StartsWith("RIFF", StringComparison.Ordinal)) { plain = true; kind = "RIFF"; return true; }
                string[] tags = { "ftyp", "moov", "mdat", "free", "styp", "skip", "wide", "pnot" };
                foreach (string tag in tags)
                {
                    if (head.IndexOf(tag, StringComparison.Ordinal) >= 0) { plain = true; kind = tag; return true; }
                }
                kind = "无已知容器标记";
                return true;
            }
            catch (Exception ex) { kind = "读文件头失败：" + ex.Message; return false; }
        }

        // 帧时间戳侧写（*_pts.csv）：首尾时间戳相减，单位微秒
        static bool PtsDuration(string path, out double duration, out string error)
        {
            duration = 0; error = "";
            try
            {
                if (path == "" || !File.Exists(path)) { error = "文件不存在"; return false; }
                double first = double.NaN, last = double.NaN;
                long lines = 0;
                using (StreamReader sr = new StreamReader(path, Encoding.UTF8, true, 65536))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null && lines++ < 5000000)
                    {
                        int c = line.IndexOf(',');
                        string v = (c >= 0 ? line.Substring(0, c) : line).Trim();
                        if (v == "") continue;
                        double num;
                        if (!double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out num)) continue;
                        if (num <= 1e12) continue;
                        if (double.IsNaN(first)) first = num;
                        last = num;
                    }
                }
                if (double.IsNaN(first) || double.IsNaN(last) || last <= first) { error = "帧时间戳不足"; return false; }
                duration = (last - first) / 1000000.0;
                if (duration <= 0) { error = "帧时间戳异常"; return false; }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        // 纯容器解析：mp4/mov 通用，先看 mvhd，再看 mehd，最后按分片累加，全程不依赖解码器
        static bool ProbeMp4(string path, out double duration, out int width, out int height, out string error)
        {
            duration = 0; width = 0; height = 0; error = "";
            try
            {
                if (path == "" || !File.Exists(path)) { error = "文件不存在"; return false; }
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext != ".mp4" && ext != ".m4v" && ext != ".mov" && ext != ".3gp") { error = "非 MP4 容器"; return false; }
                long total = new FileInfo(path).Length;
                if (total < 16) { error = "文件过小"; return false; }

                long moovOff = -1, moovSize = 0;
                List<long> moofs = new List<long>();
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long pos = 0;
                    byte[] hdr = new byte[16];
                    int guard = 0;
                    while (pos + 8 <= total && guard++ < 100000)
                    {
                        fs.Seek(pos, SeekOrigin.Begin);
                        int need = (int)Math.Min(16, total - pos);
                        int got = 0;
                        while (got < need)
                        {
                            int n = fs.Read(hdr, got, need - got);
                            if (n <= 0) break;
                            got += n;
                        }
                        if (got < 8) break;
                        long size = Be32(hdr, 0);
                        string type = BoxType(hdr, 4);
                        if (size == 1 && got >= 16) size = Be64(hdr, 8);
                        else if (size == 0) size = total - pos;
                        if (size < 8) break;
                        if (type == "moov") { moovOff = pos; moovSize = size; }
                        else if (type == "moof") { if (moofs.Count < 50000) moofs.Add(pos); }
                        pos += size;
                    }

                    if (moovOff < 0) { error = "没有找到 moov（不是标准 MP4，或文件被截断）"; return false; }
                    if (moovSize > 64L * 1024 * 1024) { error = "moov 过大"; return false; }

                    byte[] moov = new byte[(int)moovSize];
                    fs.Seek(moovOff, SeekOrigin.Begin);
                    int read = 0;
                    while (read < moov.Length)
                    {
                        int n = fs.Read(moov, read, moov.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    if (read < moov.Length) { error = "moov 读取不完整"; return false; }

                    uint timeScale = 0;
                    long mvhdDuration = 0, mehdDuration = 0;
                    bool hasMvhd = false;
                    long firstTrackW = 0, firstTrackH = 0;
                    int videoTrackId = 0;
                    uint videoTimeScale = 0;
                    Dictionary<int, long> trexDefault = new Dictionary<int, long>();

                    long off = 8;
                    int guard2 = 0;
                    while (off + 8 <= moov.Length && guard2++ < 20000)
                    {
                        long size = Be32(moov, (int)off);
                        string type = BoxType(moov, (int)off + 4);
                        if (size == 1 && off + 16 <= moov.Length) size = Be64(moov, (int)off + 8);
                        else if (size == 0) size = moov.Length - off;
                        if (size < 8 || off + size > moov.Length) break;
                        int body = (int)off + 8;

                        if (type == "mvhd")
                        {
                            byte version = moov[body];
                            if (version == 1)
                            {
                                timeScale = Be32(moov, body + 4 + 16);
                                mvhdDuration = Be64(moov, body + 4 + 20);
                            }
                            else
                            {
                                timeScale = Be32(moov, body + 4 + 8);
                                mvhdDuration = Be32(moov, body + 4 + 12);
                            }
                            hasMvhd = true;
                        }
                        else if (type == "mvex")
                        {
                            long m = body;
                            int guard4 = 0;
                            while (m + 8 <= off + size && guard4++ < 5000)
                            {
                                long msz = Be32(moov, (int)m);
                                string mty = BoxType(moov, (int)m + 4);
                                if (msz == 1 && m + 16 <= moov.Length) msz = Be64(moov, (int)m + 8);
                                else if (msz == 0) msz = (off + size) - m;
                                if (msz < 8) break;
                                if (mty == "mehd")
                                {
                                    int mb = (int)m + 8;
                                    byte ver = moov[mb];
                                    mehdDuration = ver == 1 ? Be64(moov, mb + 4) : Be32(moov, mb + 4);
                                }
                                else if (mty == "trex")
                                {
                                    int tb = (int)m + 8;
                                    int tid = (int)Be32(moov, tb + 4);
                                    long defDur = Be32(moov, tb + 4 + 4 + 4);
                                    trexDefault[tid] = defDur;
                                }
                                m += msz;
                            }
                        }
                        else if (type == "trak")
                        {
                            int trackId = 0;
                            uint trakTimeScale = 0;
                            bool isVideo = false;
                            long t = off + 8;
                            int guard3 = 0;
                            while (t + 8 <= off + size && guard3++ < 3000)
                            {
                                long tsz = Be32(moov, (int)t);
                                string tty = BoxType(moov, (int)t + 4);
                                if (tsz == 1 && t + 16 <= moov.Length) tsz = Be64(moov, (int)t + 8);
                                else if (tsz == 0) tsz = (off + size) - t;
                                if (tsz < 8) break;
                                int tbody = (int)t + 8;
                                if (tty == "tkhd")
                                {
                                    byte ver = moov[tbody];
                                    int tail;
                                    if (ver == 1)
                                    {
                                        trackId = (int)Be32(moov, tbody + 4 + 16);
                                        tail = tbody + 4 + 8 + 8 + 4 + 4 + 8 + 8 + 2 + 2 + 2 + 2 + 36;
                                    }
                                    else
                                    {
                                        trackId = (int)Be32(moov, tbody + 4 + 8);
                                        tail = tbody + 4 + 4 + 4 + 4 + 4 + 4 + 8 + 2 + 2 + 2 + 2 + 36;
                                    }
                                    if (firstTrackW == 0 && tail + 8 <= moov.Length)
                                    {
                                        firstTrackW = Be32(moov, tail);
                                        firstTrackH = Be32(moov, tail + 4);
                                    }
                                }
                                else if (tty == "mdia")
                                {
                                    long d = tbody;
                                    int g5 = 0;
                                    while (d + 8 <= t + tsz && g5++ < 2000)
                                    {
                                        long dsz = Be32(moov, (int)d);
                                        string dty = BoxType(moov, (int)d + 4);
                                        if (dsz == 1 && d + 16 <= moov.Length) dsz = Be64(moov, (int)d + 8);
                                        else if (dsz == 0) dsz = (t + tsz) - d;
                                        if (dsz < 8) break;
                                        if (dty == "mdhd")
                                        {
                                            int mb2 = (int)d + 8;
                                            byte mv = moov[mb2];
                                            trakTimeScale = mv == 1 ? Be32(moov, mb2 + 4 + 16) : Be32(moov, mb2 + 4 + 8);
                                        }
                                        else if (dty == "hdlr")
                                        {
                                            int hb = (int)d + 8;
                                            if (hb + 12 <= moov.Length && BoxType(moov, hb + 8) == "vide") isVideo = true;
                                        }
                                        d += dsz;
                                    }
                                }
                                t += tsz;
                            }
                            if (isVideo && videoTrackId == 0 && trackId > 0) { videoTrackId = trackId; videoTimeScale = trakTimeScale; }
                        }
                        off += size;
                    }

                    if (!hasMvhd) { error = "moov 里没有 mvhd"; return false; }
                    if (timeScale <= 0) { error = "时间刻度异常"; return false; }

                    // 1) 普通 MP4：mvhd 直接带总时长
                    if (mvhdDuration > 0)
                    {
                        duration = (double)mvhdDuration / timeScale;
                        width = (int)(firstTrackW >> 16); height = (int)(firstTrackH >> 16);
                        return true;
                    }
                    // 2) 分片 MP4：mehd 带总时长
                    if (mehdDuration > 0)
                    {
                        duration = (double)mehdDuration / timeScale;
                        width = (int)(firstTrackW >> 16); height = (int)(firstTrackH >> 16);
                        return true;
                    }
                    // 3) 分片 MP4 且没写 mehd：逐分片累加视频轨样本时长
                    if (moofs.Count == 0) { error = "时长字段为 0（容器异常）"; return false; }

                    long fragmentTicks = 0;
                    int videoTracksFound = 0;
                    foreach (long moofPos in moofs)
                    {
                        long moofSize = BoxSizeAt(fs, moofPos, total);
                        if (moofSize < 8 || moofSize > 32L * 1024 * 1024) continue;
                        byte[] moof = new byte[(int)moofSize];
                        fs.Seek(moofPos, SeekOrigin.Begin);
                        int r2 = 0;
                        while (r2 < moof.Length) { int n = fs.Read(moof, r2, moof.Length - r2); if (n <= 0) break; r2 += n; }
                        if (r2 < moof.Length) continue;

                        long o2 = 8;
                        int g6 = 0;
                        while (o2 + 8 <= moof.Length && g6++ < 2000)
                        {
                            long sz2 = Be32(moof, (int)o2);
                            string ty2 = BoxType(moof, (int)o2 + 4);
                            if (sz2 == 1 && o2 + 16 <= moof.Length) sz2 = Be64(moof, (int)o2 + 8);
                            else if (sz2 == 0) sz2 = moof.Length - o2;
                            if (sz2 < 8) break;

                            if (ty2 == "traf")
                            {
                                int trafTrack = 0;
                                long trafDefault = 0;
                                long trafTotal = 0;
                                bool trafHasDur = false;
                                long r3 = o2 + 8;
                                int g7 = 0;
                                while (r3 + 8 <= o2 + sz2 && g7++ < 2000)
                                {
                                    long sz3 = Be32(moof, (int)r3);
                                    string ty3 = BoxType(moof, (int)r3 + 4);
                                    if (sz3 == 1 && r3 + 16 <= moof.Length) sz3 = Be64(moof, (int)r3 + 8);
                                    else if (sz3 == 0) sz3 = (o2 + sz2) - r3;
                                    if (sz3 < 8) break;

                                    if (ty3 == "tfhd")
                                    {
                                        int fb = (int)r3 + 8;
                                        uint flags = Be32(moof, (int)r3 + 8) & 0x00FFFFFF;
                                        trafTrack = (int)Be32(moof, fb + 4);
                                        int cursor = fb + 8;
                                        if ((flags & 0x000001) != 0) cursor += 8;
                                        if ((flags & 0x000002) != 0) cursor += 4;
                                        if ((flags & 0x000008) != 0) { trafDefault = Be32(moof, cursor); cursor += 4; }
                                    }
                                    else if (ty3 == "trun")
                                    {
                                        int tb2 = (int)r3 + 8;
                                        byte ver = moof[tb2];
                                        uint flags = Be32(moof, (int)r3 + 8) & 0x00FFFFFF;
                                        int count = (int)Be32(moof, tb2 + 4);
                                        int cursor = tb2 + 8;
                                        if ((flags & 0x000001) != 0) cursor += 4;   // data offset
                                        if ((flags & 0x000004) != 0) cursor += 4;   // first sample flags
                                        bool durPerSample = (flags & 0x000100) != 0;
                                        bool sizePerSample = (flags & 0x000200) != 0;
                                        bool flagsPerSample = (flags & 0x000400) != 0;
                                        bool ctoPerSample = (flags & 0x000800) != 0;
                                        if (durPerSample)
                                        {
                                            for (int k = 0; k < count; k++)
                                            {
                                                if (cursor + 4 > moof.Length) break;
                                                trafTotal += Be32(moof, cursor); cursor += 4;
                                                if (sizePerSample) cursor += 4;
                                                if (flagsPerSample) cursor += 4;
                                                if (ctoPerSample) cursor += 4;
                                            }
                                            trafHasDur = true;
                                        }
                                        else
                                        {
                                            long defDur = trafDefault;
                                            if (defDur == 0 && trexDefault.ContainsKey(trafTrack)) defDur = trexDefault[trafTrack];
                                            if (defDur > 0) { trafTotal += (long)count * defDur; trafHasDur = true; }
                                        }
                                    }
                                    r3 += sz3;
                                }
                                if (trafHasDur && trafTrack > 0)
                                {
                                    if (videoTrackId == 0 || trafTrack == videoTrackId)
                                    {
                                        fragmentTicks += trafTotal;
                                        if (trafTrack == videoTrackId) videoTracksFound++;
                                    }
                                }
                            }
                            o2 += sz2;
                        }
                    }

                    if (fragmentTicks <= 0) { error = "分片里没读到样本时长"; return false; }
                    uint tickScale = videoTimeScale > 0 ? videoTimeScale : timeScale;
                    duration = (double)fragmentTicks / tickScale;
                    width = (int)(firstTrackW >> 16); height = (int)(firstTrackH >> 16);
                    return true;
                }
            }
            catch (Exception ex) { error = "解析失败：" + ex.Message; return false; }
        }

        static long BoxSizeAt(FileStream fs, long pos, long total)
        {
            byte[] h = new byte[16];
            fs.Seek(pos, SeekOrigin.Begin);
            int need = (int)Math.Min(16, total - pos);
            int got = 0;
            while (got < need) { int n = fs.Read(h, got, need - got); if (n <= 0) break; got += n; }
            if (got < 8) return 0;
            long size = Be32(h, 0);
            if (size == 1 && got >= 16) size = Be64(h, 8);
            else if (size == 0) size = total - pos;
            return size;
        }
        static void ServeFile(NetworkStream ns, string p, Dictionary<string, string> headers)
        {
            if (p == "" || !File.Exists(p))
            {
                Send(ns, 404, "{\"ok\":false}");
                return;
            }
            long total = new FileInfo(p).Length;
            long start = 0, end = total - 1;
            bool partial = false;
            string range;
            if (headers.TryGetValue("range", out range) && range.StartsWith("bytes="))
            {
                string spec = range.Substring(6).Split(',')[0].Trim();
                string[] se = spec.Split('-');
                long startVal, endVal, suffix;
                if (se[0] == "")
                {
                    if (long.TryParse(se[1], out suffix)) start = Math.Max(0, total - suffix);
                }
                else
                {
                    if (long.TryParse(se[0], out startVal)) start = startVal;
                    if (se.Length > 1 && se[1] != "" && long.TryParse(se[1], out endVal)) end = endVal;
                }
                if (start < 0) start = 0;
                if (end >= total) end = total - 1;
                if (start > end) { start = 0; end = total - 1; }
                partial = true;
            }
            string mime = "application/octet-stream";
            string ext2 = Path.GetExtension(p).ToLowerInvariant();
            if (ext2 == ".mp4" || ext2 == ".m4v") mime = "video/mp4";
            else if (ext2 == ".webm") mime = "video/webm";
            else if (ext2 == ".json") mime = "application/json";
            StringBuilder head = new StringBuilder();
            head.Append(partial ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
            head.Append("Content-Type: ").Append(mime).Append("\r\n");
            head.Append("Accept-Ranges: bytes\r\n");
            head.Append("Access-Control-Allow-Origin: *\r\n");
            head.Append("Cache-Control: no-store\r\n");
            head.Append("Content-Length: ").Append(end - start + 1).Append("\r\n");
            if (partial) head.Append("Content-Range: bytes ").Append(start).Append('-').Append(end).Append('/').Append(total).Append("\r\n");
            head.Append("Connection: close\r\n\r\n");
            byte[] hb = Encoding.ASCII.GetBytes(head.ToString());
            try
            {
                ns.Write(hb, 0, hb.Length);
                using (FileStream fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(start, SeekOrigin.Begin);
                    byte[] chunk = new byte[131072];
                    long remain = end - start + 1;
                    while (remain > 0)
                    {
                        int n = fs.Read(chunk, 0, (int)Math.Min(chunk.Length, remain));
                        if (n <= 0) break;
                        ns.Write(chunk, 0, n);
                        remain -= n;
                    }
                }
            }
            catch { }
        }

        static string PickDirFromUi()
        {
            string result = "";
            try
            {
                window.Invoke(new Action(() =>
                {
                    using (FolderBrowserDialog dlg = new FolderBrowserDialog())
                    {
                        dlg.Description = "选择自动保存目录（读取完成后 CSV 会直接存到这里）";
                        dlg.ShowNewFolderButton = true;
                        string cur = SaveDir();
                        if (cur != "" && Directory.Exists(cur)) dlg.SelectedPath = cur;
                        if (dlg.ShowDialog(window) == DialogResult.OK) result = dlg.SelectedPath;
                    }
                }));
            }
            catch { }
            return result;
        }

        static string ConfigPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Z-YX采集视频时长系统");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "config.json");
        }

        static string cfgCache = null;

        static string CfgRaw()
        {
            if (cfgCache != null) return cfgCache;
            try
            {
                string f = ConfigPath();
                cfgCache = File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : "";
            }
            catch { cfgCache = ""; }
            return cfgCache;
        }

        static string CfgGet(string key)
        {
            string text = CfgRaw();
            int i = text.IndexOf("\"" + key + "\"");
            if (i < 0) return "";
            int q1 = text.IndexOf('"', i + key.Length + 2);
            int q2 = q1 >= 0 ? text.IndexOf('"', q1 + 1) : -1;
            if (q2 <= q1) return "";
            return text.Substring(q1 + 1, q2 - q1 - 1).Replace("\\\\", "\\");
        }

        static void CfgWrite()
        {
            try
            {
                string sd = saveDirValue != null ? saveDirValue : CfgGet("saveDir");
                string rt = rootValue != null ? rootValue : CfgGet("root");
                string json = "{\"saveDir\":" + Json(sd) + ",\"root\":" + Json(rt) + "}";
                File.WriteAllText(ConfigPath(), json, new UTF8Encoding(false));
                cfgCache = json;
            }
            catch { }
        }

        static string saveDirValue = null;
        static string rootValue = null;

        public static readonly string[] ShotGroups = new string[] { "智元", "简智", "盛达", "光轮", "凌迪" };

        static string ShotRoot()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Z-YX截图");
        }

        static void EnsureShotDirs()
        {
            try
            {
                string baseDir = ShotRoot();
                Directory.CreateDirectory(baseDir);
                foreach (string g in ShotGroups) Directory.CreateDirectory(Path.Combine(baseDir, g));
            }
            catch { }
        }
        static string SaveDir()
        {
            if (saveDirValue == null) saveDirValue = CfgGet("saveDir");
            return saveDirValue;
        }

        static void SetSaveDir(string dir)
        {
            saveDirValue = dir;
            CfgWrite();
            if (window != null) RefreshUi();
        }

        static string SavedRoot()
        {
            if (rootValue == null) rootValue = CfgGet("root");
            return rootValue;
        }

        static void SetRoot(string dir)
        {
            root = dir;
            rootValue = dir;
            CfgWrite();
            RefreshUi();
        }
        static void OpenPage()
        {
            if (port == 0) return;
            string html = HtmlPath();
            if (!File.Exists(html))
            {
                MessageBox.Show("找不到网页文件：" + html);
                return;
            }
            string uri = new Uri(html).AbsoluteUri + "?helper=" + port;
            if (StartBrowser(uri)) return;

            // 兜底 1：直接打开 html 文件（少一个 helper 参数，路径还能靠上一次保存的值）
            try { Process.Start(new ProcessStartInfo(html) { UseShellExecute = true }); return; }
            catch { }

            MessageBox.Show("打开浏览器失败。\n可以把下面这段复制到浏览器地址栏打开：\n\n" + uri);
        }

        static bool StartBrowser(string uri)
        {
            string[] browsers = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe")
            };
            foreach (string exe in browsers)
            {
                if (!File.Exists(exe)) continue;
                try
                {
                    Process.Start(new ProcessStartInfo(exe, "\"" + uri + "\"") { UseShellExecute = false });
                    return true;
                }
                catch { }
            }
            // 兜底 0：交给 shell 的 start 命令
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c start \"\" \"" + uri + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
                return true;
            }
            catch { return false; }
        }
    }
}