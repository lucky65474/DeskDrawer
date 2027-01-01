// v288-update: background update check / download / verify / helper launch.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

static class UpdateService
{
    const string DefaultRepo = "lucky65474/DeskDrawer";
    const string DefaultFeed = "https://github.com/" + DefaultRepo + "/releases/latest/download/latest.json";
    const int MaxManifestBytes = 1024 * 1024;

    static readonly object _gate = new object();
    static UpdatePhase _phase = UpdatePhase.Idle;
    static UpdateManifest _manifest;
    static string _message = "";
    static int _progress = -1;
    static bool _inited;
    static bool _checking;
    static bool _busyInstalling;
    static DateTime _lastAttemptUtc = DateTime.MinValue;
    static string _lastNotifiedVersion = "";

    public static event Action Changed;
    public static Action<string, string> Notify;
    public static Action ApplyRequested;

    public static UpdatePhase Phase { get { lock (_gate) { return _phase; } } }
    public static UpdateManifest Manifest { get { lock (_gate) { return _manifest; } } }
    public static string Message { get { lock (_gate) { return _message; } } }
    public static int Progress { get { lock (_gate) { return _progress; } } }

    public static string UpdateDir
    {
        get { return Path.Combine(AppPaths.LocalDir, "update"); }
    }

    public static string CurrentVersion()
    {
        try
        {
            Version v = typeof(UpdateService).Assembly.GetName().Version;
            if (v == null) return "0.0.0";
            int ma = v.Major < 0 ? 0 : v.Major;
            int mi = v.Minor < 0 ? 0 : v.Minor;
            int bu = v.Build < 0 ? 0 : v.Build;
            return ma.ToString(CultureInfo.InvariantCulture) + "." + mi.ToString(CultureInfo.InvariantCulture) + "." + bu.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            return "0.0.0";
        }
    }

    static void RaiseChanged()
    {
        Action h = Changed;
        if (h == null) return;
        try { h(); }
        catch (Exception ex) { Log.Write("update changed handler fail " + ex.GetType().Name + ": " + ex.Message); }
    }

    public static void Init(bool autoCheck)
    {
        bool first = false;
        lock (_gate)
        {
            if (!_inited) { _inited = true; first = true; }
        }
        if (!first) return;
        try { Directory.CreateDirectory(UpdateDir); }
        catch (Exception ex) { Log.Write("update dir fail " + ex.Message); }
        LoadState();
        ReadLastResult();
        CleanPartFiles();
        if (autoCheck)
        {
            int delay = 5000;
            string env = Environment.GetEnvironmentVariable("DESKDRAWER_UPDATE_DELAY_MS");
            int d;
            if (!string.IsNullOrEmpty(env) && int.TryParse(env.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out d) && d >= 0 && d <= 600000)
                delay = d;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { if (delay > 0) Thread.Sleep(delay); }
                catch (Exception) { }
                AutoCheckIfDue();
            });
        }
    }

    static void LoadState()
    {
        try
        {
            string p = Path.Combine(UpdateDir, "state.ini");
            if (!File.Exists(p)) return;
            string[] lines = File.ReadAllLines(p, Encoding.UTF8);
            long ticks = 0;
            string notified = "";
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v = line.Substring(eq + 1).Trim();
                if (k == "lastAttemptUtc")
                {
                    long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks);
                }
                else if (k == "lastNotifiedVersion")
                {
                    notified = v;
                }
            }
            lock (_gate)
            {
                if (ticks > 0 && ticks <= DateTime.MaxValue.Ticks) _lastAttemptUtc = new DateTime(ticks, DateTimeKind.Utc);
                _lastNotifiedVersion = notified ?? "";
            }
        }
        catch (Exception ex) { Log.Write("update state load fail " + ex.Message); }
    }

    static void SaveState()
    {
        DateTime attempt;
        string notified;
        lock (_gate)
        {
            attempt = _lastAttemptUtc;
            notified = _lastNotifiedVersion ?? "";
        }
        try
        {
            Directory.CreateDirectory(UpdateDir);
            string p = Path.Combine(UpdateDir, "state.ini");
            string tmp = p + ".tmp";
            StringBuilder sb = new StringBuilder();
            sb.Append("lastAttemptUtc=").Append(attempt.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("lastNotifiedVersion=").Append(notified).Append('\n');
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(p)) File.Delete(p);
            File.Move(tmp, p);
        }
        catch (Exception ex) { Log.Write("update state save fail " + ex.Message); }
    }

    static void CleanPartFiles()
    {
        try
        {
            if (!Directory.Exists(UpdateDir)) return;
            string[] files = Directory.GetFiles(UpdateDir, "*.part");
            for (int i = 0; i < files.Length; i++)
            {
                try { File.Delete(files[i]); } catch (Exception) { }
            }
            if (files.Length > 0) Log.Write("update clean parts=" + files.Length.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) { Log.Write("update clean fail " + ex.Message); }
    }

    static void ReadLastResult()
    {
        string p = Path.Combine(UpdateDir, "last-result.txt");
        if (!File.Exists(p)) return;
        string text = "";
        try { text = File.ReadAllText(p, Encoding.UTF8); }
        catch (Exception ex) { Log.Write("update last-result read fail " + ex.Message); }
        try { File.Delete(p); }
        catch (Exception ex) { Log.Write("update last-result delete fail " + ex.Message); }
        if (text == null) return;
        string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        if (lines.Length == 0) return;
        string head = lines[0].Trim();
        string msg = lines.Length > 1 ? lines[1].Trim() : "";
        if (head == "FAIL")
        {
            if (msg.Length == 0) msg = "更新失败，请重试";
            lock (_gate)
            {
                _phase = UpdatePhase.Failed;
                _message = msg;
                _progress = -1;
                _manifest = null;
            }
            Log.Write("update last-result FAIL " + msg);
        }
        else if (head == "OK")
        {
            Log.Write("update last-result OK " + msg);
        }
    }

    static List<string> FeedUrls()
    {
        List<string> list = new List<string>();
        string env = Environment.GetEnvironmentVariable("DESKDRAWER_UPDATE_FEED");
        if (env != null)
        {
            string[] parts = env.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string s = parts[i].Trim();
                if (s.Length > 0) list.Add(s);
            }
            if (list.Count > 0) return list;
        }
        list.Add(DefaultFeed);
        list.Add("https://ghfast.top/" + DefaultFeed);
        list.Add("https://gh-proxy.com/" + DefaultFeed);
        return list;
    }

    static bool HasEnvFeed()
    {
        return Environment.GetEnvironmentVariable("DESKDRAWER_UPDATE_FEED") != null;
    }

    static void AutoCheckIfDue()
    {
        bool blocked;
        lock (_gate) { blocked = _checking || _busyInstalling || _manifest != null; }
        if (blocked) return;
        if (HasEnvFeed()) { CheckAsync(false); return; }
        DateTime last;
        lock (_gate) { last = _lastAttemptUtc; }
        if (last == DateTime.MinValue || (DateTime.UtcNow - last) >= TimeSpan.FromHours(24.0))
            CheckAsync(false);
    }

    public static void CheckAsync(bool manual)
    {
        lock (_gate)
        {
            if (_checking || _busyInstalling) return;
            _checking = true;
            if (manual)
            {
                _phase = UpdatePhase.Checking;
                _message = "正在检查更新…";
                _progress = -1;
            }
        }
        if (manual) RaiseChanged();
        ThreadPool.QueueUserWorkItem(delegate { DoCheck(manual); });
    }

    static void DoCheck(bool manual)
    {
        try
        {
            bool autoStarted = false;
            lock (_gate)
            {
                if (!_busyInstalling && !manual)
                {
                    _phase = UpdatePhase.Checking;
                    _message = "正在检查更新…";
                    _progress = -1;
                    autoStarted = true;
                }
            }
            if (autoStarted) RaiseChanged();
            UpdateManifest m = null;
            List<string> urls = FeedUrls();
            for (int i = 0; i < urls.Count; i++)
            {
                string url = urls[i];
                try
                {
                    string json = FetchText(url, 5000, MaxManifestBytes);
                    m = ParseManifest(json);
                    Log.Write("update check ok " + url + " version=" + m.Version);
                    break;
                }
                catch (Exception ex)
                {
                    string em = (ex.Message ?? "").Replace("\r", " ").Replace("\n", " ");
                    Log.Write("update check fail " + url + " " + ex.GetType().Name + ": " + em);
                }
            }
            DateTime now = DateTime.UtcNow;
            string notifyTitle = null;
            string notifyText = null;
            bool changed = false;
            bool newer = m != null && UpdateUtil.IsNewer(m.Version, CurrentVersion());
            lock (_gate)
            {
                _lastAttemptUtc = now;
                _checking = false;
                if (!_busyInstalling)
                {
                    if (m == null)
                    {
                        _phase = UpdatePhase.Failed;
                        _message = "检查更新失败，请检查网络后重试";
                        _progress = -1;
                    }
                    else if (newer)
                    {
                        _manifest = m;
                        _phase = UpdatePhase.Available;
                        _message = "发现新版本 " + m.Version;
                        _progress = -1;
                        if (!manual && !string.Equals(_lastNotifiedVersion, m.Version, StringComparison.OrdinalIgnoreCase))
                        {
                            _lastNotifiedVersion = m.Version;
                            notifyTitle = "发现新版本 " + m.Version;
                            notifyText = "点击查看并更新";
                        }
                    }
                    else
                    {
                        _manifest = null;
                        _phase = UpdatePhase.UpToDate;
                        _message = "已是最新版本";
                        _progress = -1;
                    }
                    changed = true;
                }
            }
            SaveState();
            if (m != null)
            {
                if (newer) Log.Write("update available version=" + m.Version + " current=" + CurrentVersion());
                else Log.Write("update check up-to-date version=" + m.Version + " current=" + CurrentVersion());
            }
            if (changed) RaiseChanged();
            if (notifyTitle != null)
            {
                Action<string, string> n = Notify;
                if (n != null)
                {
                    try { n(notifyTitle, notifyText); }
                    catch (Exception ex) { Log.Write("update notify fail " + ex.Message); }
                }
            }
        }
        catch (Exception ex)
        {
            lock (_gate)
            {
                _checking = false;
                _lastAttemptUtc = DateTime.UtcNow;
                if (!_busyInstalling)
                {
                    _phase = UpdatePhase.Failed;
                    _message = "检查更新失败，请检查网络后重试";
                    _progress = -1;
                }
            }
            Log.Write("update check fail fatal " + ex.GetType().Name + ": " + ex.Message);
            SaveState();
            RaiseChanged();
        }
    }

    static void EnsureTls()
    {
        try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; }
        catch (Exception) { }
    }

    static bool IsHttpUrl(string raw, out Uri uri)
    {
        uri = null;
        string u = (raw ?? "").Trim();
        if (u.Length == 0) return false;
        if (!Uri.TryCreate(u, UriKind.Absolute, out uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        return !string.IsNullOrEmpty(uri.Host);
    }

    static string FetchText(string url, int timeoutMs, int maxBytes)
    {
        EnsureTls();
        Uri uri;
        if (!IsHttpUrl(url, out uri)) throw new ArgumentException("invalid url");
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
        req.Method = "GET";
        req.UserAgent = "DeskDrawer/" + CurrentVersion();
        req.Timeout = timeoutMs;
        req.ReadWriteTimeout = timeoutMs;
        req.AllowAutoRedirect = true;
        req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        req.KeepAlive = false;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (Stream s = resp.GetResponseStream())
        using (MemoryStream ms = new MemoryStream())
        {
            byte[] buf = new byte[16384];
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                if (ms.Length + n > maxBytes) throw new InvalidOperationException("response too large");
                ms.Write(buf, 0, n);
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    static string OptionalString(JVal root, string key)
    {
        JVal j = root.Get(key);
        if (j == null || j.Kind == 0) return null;
        if (j.Kind != 3) throw new FormatException(key + " must be a string");
        return j.S ?? "";
    }

    static bool IsHex64(string s)
    {
        if (s == null || s.Length != 64) return false;
        for (int i = 0; i < 64; i++)
        {
            char c = s[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex) return false;
        }
        return true;
    }

    static void AddSetupUrl(UpdateManifest m, string raw)
    {
        Uri uri;
        if (!IsHttpUrl(raw, out uri)) throw new FormatException("setup URL must be absolute http/https");
        m.SetupUrls.Add(raw.Trim());
    }

    public static UpdateManifest ParseManifest(string json)
    {
        if (string.IsNullOrEmpty(json) || json.Trim().Length == 0) throw new FormatException("manifest is empty");
        JVal root = JParse.Parse(json);
        if (root == null || root.Kind != 5) throw new FormatException("manifest must be a JSON object");
        UpdateManifest m = new UpdateManifest();
        JVal vj = root.Get("version");
        if (vj == null || vj.Kind != 3) throw new FormatException("version is required");
        string ver = (vj.S ?? "").Trim();
        if (ver.Length == 0 || UpdateUtil.ParseVersionParts(ver) == null) throw new FormatException("version is invalid");
        m.Version = ver;
        JVal sj = root.Get("sha256");
        if (sj == null || sj.Kind != 3) throw new FormatException("sha256 is required");
        string sha = (sj.S ?? "").Trim().ToLowerInvariant();
        if (!IsHex64(sha)) throw new FormatException("sha256 must be 64 hex characters");
        m.Sha256 = sha;
        JVal setup = root.Get("setup");
        if (setup == null || setup.Kind == 0) setup = root.Get("setupUrl");
        if (setup == null) throw new FormatException("setup is required");
        if (setup.Kind == 3)
        {
            AddSetupUrl(m, setup.S);
        }
        else if (setup.Kind == 4)
        {
            if (setup.A == null || setup.A.Count == 0) throw new FormatException("setup array is empty");
            for (int i = 0; i < setup.A.Count; i++)
            {
                JVal e = setup.A[i];
                if (e == null || e.Kind != 3) throw new FormatException("setup entries must be strings");
                AddSetupUrl(m, e.S);
            }
        }
        else
        {
            throw new FormatException("setup must be a URL string or an array of URLs");
        }
        JVal size = root.Get("size");
        if (size != null && size.Kind != 0)
        {
            if (size.Kind != 2) throw new FormatException("size must be a number");
            double d = size.N;
            if (double.IsNaN(d) || double.IsInfinity(d) || d <= 0 || d > 9007199254740992.0)
                throw new FormatException("size must be > 0");
            m.Size = (long)d;
        }
        string notes = OptionalString(root, "notes");
        m.Notes = notes ?? "";
        string pub = OptionalString(root, "publishedAt");
        m.PublishedAt = pub ?? "";
        string page = OptionalString(root, "page");
        if (page == null) page = OptionalString(root, "pageUrl");
        if (page != null && page.Trim().Length > 0)
        {
            Uri pageUri;
            if (!IsHttpUrl(page, out pageUri)) throw new FormatException("page must be absolute http/https");
            m.PageUrl = page.Trim();
        }
        return m;
    }

    public static void StartInstall()
    {
        UpdateManifest m = null;
        lock (_gate)
        {
            if (_checking || _busyInstalling) return;
            if (_manifest == null) return;
            m = _manifest;
            _busyInstalling = true;
            _phase = UpdatePhase.Downloading;
            _message = "正在下载更新…";
            _progress = 0;
        }
        RaiseChanged();
        ThreadPool.QueueUserWorkItem(delegate { DoInstall(m); });
    }

    static string SafeToken(string s)
    {
        if (string.IsNullOrEmpty(s)) return "update";
        StringBuilder sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool ok = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '.' || c == '-' || c == '_';
            sb.Append(ok ? c : '_');
        }
        return sb.ToString();
    }

    static string HexOf(byte[] hash)
    {
        if (hash == null) return "";
        StringBuilder sb = new StringBuilder(hash.Length * 2);
        for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    static void TryDelete(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception) { }
    }

    static void SetDownloadProgress(int pct)
    {
        lock (_gate)
        {
            if (_phase == UpdatePhase.Downloading) _progress = pct;
        }
    }

    static void DownloadOnce(string url, string partPath, UpdateManifest m, string finalPath)
    {
        EnsureTls();
        Uri uri;
        if (!IsHttpUrl(url, out uri)) throw new ArgumentException("invalid url");
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(uri);
        req.Method = "GET";
        req.UserAgent = "DeskDrawer/" + CurrentVersion();
        req.Timeout = 15000;
        req.ReadWriteTimeout = 30000;
        req.AllowAutoRedirect = true;
        req.KeepAlive = false;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (Stream s = resp.GetResponseStream())
        using (FileStream fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None))
        using (SHA256 sha = SHA256.Create())
        {
            long expected = m.Size > 0 ? m.Size : (resp.ContentLength > 0 ? resp.ContentLength : -1);
            if (expected <= 0)
            {
                SetDownloadProgress(-1);
                RaiseChanged();
            }
            byte[] buf = new byte[65536];
            long total = 0;
            int lastPct = -1;
            long lastTick = 0;
            Stopwatch sw = Stopwatch.StartNew();
            int n;
            while ((n = s.Read(buf, 0, buf.Length)) > 0)
            {
                fs.Write(buf, 0, n);
                sha.TransformBlock(buf, 0, n, null, 0);
                total += n;
                if (expected > 0)
                {
                    int pct = (int)(total * 100L / expected);
                    if (pct > 99) pct = 99;
                    if (pct < 0) pct = 0;
                    long ms = sw.ElapsedMilliseconds;
                    if (pct != lastPct || ms - lastTick >= 200)
                    {
                        lastPct = pct;
                        lastTick = ms;
                        SetDownloadProgress(pct);
                        RaiseChanged();
                    }
                }
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            fs.Flush();
            if (m.Size > 0 && total != m.Size)
                throw new InvalidDataException("size mismatch expected=" + m.Size.ToString(CultureInfo.InvariantCulture) + " actual=" + total.ToString(CultureInfo.InvariantCulture));
            if (resp.ContentLength > 0 && total != resp.ContentLength)
                throw new InvalidDataException("content-length mismatch");
            string hash = HexOf(sha.Hash);
            if (!string.Equals(hash, m.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("sha256 mismatch");
        }
        TryDelete(finalPath);
        File.Move(partPath, finalPath);
    }

    static void DoInstall(UpdateManifest m)
    {
        string partPath = null;
        try
        {
            Directory.CreateDirectory(UpdateDir);
            string ver = SafeToken(m.Version);
            string finalPath = Path.Combine(UpdateDir, "DeskDrawer-Setup-" + ver + ".exe");
            partPath = finalPath + ".part";
            bool ok = false;
            string okUrl = "";
            for (int i = 0; i < m.SetupUrls.Count && !ok; i++)
            {
                string url = m.SetupUrls[i];
                Log.Write("update download start " + url + " ver=" + m.Version + (i > 0 ? " try=" + (i + 1).ToString(CultureInfo.InvariantCulture) : ""));
                try
                {
                    TryDelete(partPath);
                    DownloadOnce(url, partPath, m, finalPath);
                    ok = true;
                    okUrl = url;
                }
                catch (Exception ex)
                {
                    string em = (ex.Message ?? "").Replace("\r", " ").Replace("\n", " ");
                    Log.Write("update download fail " + url + " " + ex.GetType().Name + ": " + em);
                    TryDelete(partPath);
                }
            }
            if (!ok)
            {
                lock (_gate)
                {
                    _busyInstalling = false;
                    _phase = UpdatePhase.Failed;
                    _message = "下载更新失败，请检查网络后重试";
                    _progress = -1;
                }
                RaiseChanged();
                return;
            }
            long finalSize = 0;
            try { finalSize = new FileInfo(finalPath).Length; } catch (Exception) { }
            Log.Write("update download ok " + finalPath + " size=" + finalSize.ToString(CultureInfo.InvariantCulture) + " from=" + okUrl);
            lock (_gate)
            {
                _phase = UpdatePhase.Applying;
                _progress = 100;
                _message = "安装包已校验，正在重启并安装更新…";
            }
            RaiseChanged();
            string exePath = null;
            try { exePath = Assembly.GetExecutingAssembly().Location; } catch (Exception) { }
            if (string.IsNullOrEmpty(exePath))
            {
                try { exePath = Process.GetCurrentProcess().MainModule.FileName; } catch (Exception) { }
            }
            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                throw new InvalidOperationException("cannot locate current exe");
            int pid = Process.GetCurrentProcess().Id;
            string pidText = pid.ToString(CultureInfo.InvariantCulture);
            string helper = Path.Combine(UpdateDir, "DeskDrawer-updater.exe");
            string helper2 = Path.Combine(UpdateDir, "DeskDrawer-updater-" + pidText + ".exe");
            try { File.Copy(exePath, helper, true); }
            catch (Exception ex1)
            {
                Log.Write("update apply helper copy fallback " + ex1.GetType().Name + ": " + ex1.Message);
                try { File.Copy(exePath, helper2, true); helper = helper2; }
                catch (Exception ex2) { throw new IOException("copy helper failed: " + ex2.Message); }
            }
            string args = UpdateApplier.BuildApplyArguments(finalPath, m.Sha256, m.Version, Path.GetDirectoryName(exePath), pid);
            ProcessStartInfo psi = new ProcessStartInfo(helper, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.WorkingDirectory = UpdateDir;
            Process.Start(psi);
            Log.Write("update apply spawn " + helper + " setup=" + finalPath + " version=" + m.Version);
            Action ar = ApplyRequested;
            if (ar != null)
            {
                try { ar(); }
                catch (Exception ex) { Log.Write("update apply quit fail " + ex.Message); }
            }
        }
        catch (Exception ex)
        {
            bool wasApplying;
            lock (_gate) { wasApplying = _phase == UpdatePhase.Applying; }
            string em = (ex.Message ?? "").Replace("\r", " ").Replace("\n", " ");
            if (wasApplying) Log.Write("update apply spawn fail " + ex.GetType().Name + ": " + em);
            else Log.Write("update download fail fatal " + ex.GetType().Name + ": " + em);
            TryDelete(partPath);
            lock (_gate)
            {
                _busyInstalling = false;
                _phase = UpdatePhase.Failed;
                _message = wasApplying ? "启动更新程序失败，请稍后重试" : "下载更新失败，请检查网络后重试";
                _progress = -1;
            }
            RaiseChanged();
        }
    }
}
