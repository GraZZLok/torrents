using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.IO; using System.IO.Pipes; using System.Linq; using System.Net; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using System.Threading; using System.Threading.Tasks; using System.Web.Script.Serialization; using System.Windows.Forms;
using Microsoft.Web.WebView2.Core; using Microsoft.Web.WebView2.WinForms; using Microsoft.Win32; using System.Net.Sockets; using System.Security.Cryptography;
[assembly: System.Reflection.AssemblyTitle("Торренты")] [assembly: System.Reflection.AssemblyProduct("Торренты")] [assembly: System.Reflection.AssemblyDescription("Современное окно для qBittorrent. Автор: GraZZLok")]
// Автор: GraZZLok, https://github.com/GraZZLok/torrents
// Окно «Торренты»: запускает официальный qBittorrent, показывает новый интерфейс и принимает торрент-файлы и магнет-ссылки.
static class P {
  public static int Port = 18080; public static string Profile = null, TestLog = null, Here = AppDomain.CurrentDomain.BaseDirectory, Tag = "", Data, Key;
  // Own: свой профиль движка в папке данных. Иначе программа подключена к обычному профилю qBittorrent (ручная настройка).
  public static bool Own; public static string Ini { get { return Own || Profile != null ? Path.Combine(Profile, @"qBittorrent\config\qBittorrent.ini") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"qBittorrent\qBittorrent.ini"); } }
  static void Where() {
    string t = Environment.GetEnvironmentVariable("TORRENTS_TEST"), d = Environment.GetEnvironmentVariable("TORRENTS_DATA");
    // Для проверок. TORRENTS_TEST=порт|профиль|журнал: готовый профиль. TORRENTS_DATA=папка: отдельная папка данных. Команды питания тогда только пишутся в журнал.
    if (!string.IsNullOrEmpty(t)) { var a = t.Split('|'); Port = int.Parse(a[0]); Profile = a[1]; TestLog = a[2]; Tag = "Test"; Data = Here; return; }
    if (string.IsNullOrEmpty(d)) { Data = Here; string mark = "RootFolder=" + Here.Replace('\\', '/').TrimEnd('/') + "/www"; try { if (File.Exists(Ini) && File.ReadAllLines(Ini).Contains(mark)) return; } catch { } }
    Own = true; Data = d; if (string.IsNullOrEmpty(d)) Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GraZZLok Torrents"); else { TestLog = Path.Combine(d, "power.log"); Tag = "Data"; }
    Directory.CreateDirectory(Data); Profile = Path.Combine(Data, "profile");
  }
  public static string Url { get { return "http://127.0.0.1:" + Port + "/"; } }
  [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
  [STAThread] static void Main(string[] args) {
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { string f = Path.Combine(Here, "app", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(f) ? Assembly.LoadFrom(f) : null; };
    Where(); bool exit = args.Contains("--exit");
    var items = args.Where(Good).Select(a => a.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) ? a : Path.GetFullPath(a)).ToArray();
    bool first; using (new Mutex(true, "TorrentsUi" + Tag, out first)) {
      if (!first) { Send(exit ? new[] { "--exit" } : items); return; }
      if (!exit) Run(items);
    }
  }
  public static bool Good(string a) { return a.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) || (a.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) && File.Exists(a)); }
  static void Send(string[] items) {
    try { using (var c = new NamedPipeClientStream(".", "TorrentsUi" + Tag, PipeDirection.Out)) { c.Connect(15000); AllowSetForegroundWindow(-1); var b = Encoding.UTF8.GetBytes(string.Join("\n", items)); c.Write(b, 0, b.Length); } }
    catch (Exception e) { MessageBox.Show(T.L("Программа уже запущена, но не отвечает. Закрой её через значок в трее и попробуй ещё раз.", "The app is already running but does not respond. Close it from the tray icon and try again.") + "\n\n" + e.Message, T.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
  }
  static void Run(string[] items) { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Main(items)); }
}
// Язык программы: выбор хранится в torrents.ini, без него берётся язык Windows
static class T {
  public static bool En = !new[] { "ru", "be", "uk", "kk", "ky", "uz", "tg", "hy", "az" }.Contains(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
  public static string L(string ru, string en) { return En ? en : ru; } public static string Name { get { return L("Торренты", "Torrents"); } }
}
static class Api {
  public static string Call(string path, string post = null, int ms = 4000) {
    try { return Raw(path, post, ms); } catch (WebException e) { var h = e.Response as HttpWebResponse; if (P.Key == null || h == null || h.StatusCode != HttpStatusCode.Forbidden) throw; }
    Login(); return Raw(path, post, ms);
  }
  // Вход по случайному ключу, который знает только эта программа
  static CookieContainer jar = new CookieContainer(); static readonly object gate = new object(); static DateTime last;
  public static Cookie Login() { lock (gate) { if ((DateTime.UtcNow - last).TotalSeconds > 5) { last = DateTime.UtcNow; var old = jar; jar = new CookieContainer(); try { Raw("auth/login", "username=torrents&password=" + P.Key, 4000); } catch { jar = old; last = DateTime.MinValue; throw; } } return Sid(); } }
  public static Cookie Sid() { return jar.GetCookies(new Uri(P.Url)).Cast<Cookie>().FirstOrDefault(c => c.Name.StartsWith("QBT_SID") || c.Name == "SID"); }
  static string Raw(string path, string post, int ms) {
    var r = (HttpWebRequest)WebRequest.Create(P.Url + "api/v2/" + path); r.CookieContainer = jar; r.Timeout = ms; r.ReadWriteTimeout = ms; r.Proxy = null; r.Referer = P.Url;
    if (post != null) { r.Method = "POST"; r.ContentType = "application/x-www-form-urlencoded"; var b = Encoding.UTF8.GetBytes(post); r.ContentLength = b.Length; using (var s = r.GetRequestStream()) s.Write(b, 0, b.Length); }
    using (var a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return s.ReadToEnd();
  }
  public static bool Ready() { try { return Call("app/version", null, 1500).StartsWith("v"); } catch { return false; } }
}
class MenuSkin : ToolStripProfessionalRenderer {
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Skin.Card); }
  protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (!e.Item.Selected) return; var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; using (var p = Skin.Round(new RectangleF(4, 1, e.Item.Width - 9, e.Item.Height - 3), 12)) using (var b = new SolidBrush(Skin.Hover)) g.FillPath(b, p); }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Skin.Text; base.OnRenderItemText(e); }
}
class Main : Form {
  readonly WebView2 web = new WebView2(); readonly NotifyIcon tray = new NotifyIcon(); readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 200000000 };
  readonly List<string> pending = new List<string>(); bool pageReady, quitting; readonly Label wait = new Label();
  readonly Dictionary<string, string> ini = new Dictionary<string, string>(); readonly string iniPath;
  string power = "none", scope = "down"; readonly HashSet<string> watched = new HashSet<string>(); bool finished; long since; int idle; Countdown count;
  Dictionary<string, bool> known; readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 2500 }; bool polling; Rectangle normal;
  Bar bar; [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct TME { public int Size, Flags; public IntPtr H; public int Time; }
  [DllImport("user32.dll")] static extern bool TrackMouseEvent(ref TME t); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int q, int f);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);

  public Main(string[] items) {
    pending.AddRange(items); iniPath = Path.Combine(P.Data, "torrents" + (P.Own ? "" : P.Tag) + ".ini");
    if (File.Exists(iniPath)) foreach (var l in File.ReadAllLines(iniPath)) { int i = l.IndexOf('='); if (i > 0) ini[l.Substring(0, i)] = l.Substring(i + 1); }
    if (P.Own) { int pt; if (int.TryParse(Get("port", ""), out pt)) P.Port = pt; Secret(); }
    string lg = Get("lang", ""); if (lg != "") T.En = lg == "en"; Text = T.Name; Icon = Skin.AppIcon(); Skin.Light = Get("light", "0") == "1"; BackColor = Skin.Bg; MinimumSize = new Size(560, 480);
    float k; using (var g = CreateGraphics()) k = g.DpiX / 96f;
    var wa = Screen.PrimaryScreen.WorkingArea; Size = new Size(Math.Min(wa.Width, (int)(1240 * k)), Math.Min(wa.Height, (int)(780 * k))); StartPosition = FormStartPosition.Manual; Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
    var p = Get("window", "").Split(','); int[] n; if (p.Length == 4 && (n = p.Select(x => { int v; int.TryParse(x, out v); return v; }).ToArray())[2] > 400) { var r = new Rectangle(n[0], n[1], n[2], n[3]); if (Screen.AllScreens.Any(s => { var c = Rectangle.Intersect(s.WorkingArea, r); return c.Width > 200 && c.Height > 200; })) { StartPosition = FormStartPosition.Manual; Bounds = r; } }
    normal = Bounds; if (Get("max", "0") == "1") WindowState = FormWindowState.Maximized;
    wait.Dock = DockStyle.Fill; wait.TextAlign = ContentAlignment.MiddleCenter; wait.ForeColor = Skin.Dim; wait.Font = new Font("Segoe UI", 12); wait.Text = T.L("Запускаю qBittorrent…", "Starting qBittorrent…"); Controls.Add(wait);
    web.Dock = DockStyle.Fill; web.DefaultBackgroundColor = BackColor; web.Visible = false; Controls.Add(web);
    bar = new Bar(Icon, k) { Title = T.Name, Font = new Font("Segoe UI", 9) }; Controls.Add(bar); SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37); // пересчитать рамку без стандартного заголовка
    tray.Icon = new Icon(Icon, SystemInformation.SmallIconSize); tray.Text = T.Name; tray.Visible = true; tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Front(); }; tray.BalloonTipClicked += (s, e) => Front();
    tray.ContextMenuStrip = new ContextMenuStrip { Renderer = new MenuSkin(), ShowImageMargin = false, Font = new Font("Segoe UI", 10), Padding = new Padding(2, 5, 2, 5) }; tray.ContextMenuStrip.Opening += (s, e) => Skin.Frame(tray.ContextMenuStrip.Handle); tray.ContextMenuStrip.Items.Add(T.L("Открыть", "Open"), null, (s, e) => Front()); tray.ContextMenuStrip.Items.Add(T.L("Остановить загрузки и выйти", "Stop downloads and exit"), null, (s, e) => Quit()); foreach (ToolStripItem i in tray.ContextMenuStrip.Items) i.Padding = new Padding(4, 5, 4, 5);
    Shown += async (s, e) => await Start(); poll.Tick += async (s, e) => await Poll();
    ResizeEnd += (s, e) => { if (WindowState == FormWindowState.Normal) normal = Bounds; };
    new Thread(Listen) { IsBackground = true }.Start();
  }
  void Lang(string l) {
    if (l != "ru" && l != "en") return; Set("lang", l); T.En = l == "en"; Text = tray.Text = bar.Title = T.Name; bar.Invalidate();
    tray.ContextMenuStrip.Items[0].Text = T.L("Открыть", "Open"); tray.ContextMenuStrip.Items[1].Text = T.L("Остановить загрузки и выйти", "Stop downloads and exit");
  }
  string Get(string k, string d) { string v; return ini.TryGetValue(k, out v) ? v : d; }
  void Set(string k, string v) { ini[k] = v; try { File.WriteAllLines(iniPath, ini.Select(x => x.Key + "=" + x.Value)); } catch { } }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Skin.Frame(Handle); SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37); }
  // ---- своя шапка: стандартный заголовок убран, рамка для изменения размера осталась системной ----
  void Hot(int c) { if (bar.Hot != c) { bar.Hot = c; bar.Invalidate(); } }
  protected override void WndProc(ref Message m) {
    if (bar == null) { base.WndProc(ref m); return; } int hit = (int)m.WParam.ToInt64();
    switch (m.Msg) {
      case 0x47: { bool was = moving; moving = true; try { base.WndProc(ref m); } finally { moving = was; } return; }
      case 0x83: if (m.WParam != IntPtr.Zero && !IsIconic(m.HWnd)) { int top = ((RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT))).T; base.WndProc(ref m); var r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT)); r.T = top + (IsZoomed(m.HWnd) ? GetSystemMetrics(33) + GetSystemMetrics(92) : 0); Marshal.StructureToPtr(r, m.LParam, false); m.Result = IntPtr.Zero; return; } break;
      case 0x84: { base.WndProc(ref m); if ((int)m.Result != 1) return; long v = m.LParam.ToInt64(); var p = bar.PointToClient(new Point((short)(v & 0xffff), (short)(v >> 16 & 0xffff))); if (p.Y >= bar.Height) return; int b = bar.Button(p); if (WindowState == FormWindowState.Normal && p.Y < 5 * bar.K && b != 20) { int c = (int)(8 * bar.K); m.Result = (IntPtr)(p.X < c ? 13 : p.X > bar.Width - c ? 14 : 12); return; } m.Result = (IntPtr)(b != 0 ? b : 2); return; }
      case 0xA0: { bool b = hit == 8 || hit == 9 || hit == 20; if (!b) bar.Down = 0; Hot(b ? hit : 0); if (b) { var t = new TME { Flags = 0x12, H = Handle }; t.Size = Marshal.SizeOf(t); TrackMouseEvent(ref t); } break; }
      case 0x2A2: bar.Down = 0; Hot(0); break;
      case 0xA1: case 0xA3: if (hit == 8 || hit == 9 || hit == 20) { bar.Down = hit; return; } break; // стандартные кнопки Windows рисовать не надо
      case 0xA2: if (hit == 8 || hit == 9 || hit == 20) { bool ok = bar.Down == hit; bar.Down = 0; if (ok) { Hot(0); if (hit == 20) Close(); else WindowState = hit == 8 ? FormWindowState.Minimized : WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; } return; } break;
    }
    base.WndProc(ref m);
  }
  [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
  protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (bar != null) { bar.Active = true; bar.Invalidate(); } }
  protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (bar != null) { bar.Active = false; bar.Invalidate(); } }
  protected override void OnResize(EventArgs e) { base.OnResize(e); if (bar != null) bar.Max = WindowState == FormWindowState.Maximized; }
  // Размер при восстановлении ставит сама Windows. WinForms добавил бы к нему высоту стандартного заголовка, и окно росло бы.
  bool moving; protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified b) { if (!moving) base.SetBoundsCore(x, y, w, h, b); }
  void Theme() { Skin.Light = Get("light", "0") == "1"; BackColor = Skin.Bg; web.DefaultBackgroundColor = BackColor; wait.ForeColor = Skin.Dim; Skin.Frame(Handle); bar.Invalidate(); }
  protected override void OnFormClosing(FormClosingEventArgs e) {
    Set("window", string.Join(",", normal.X, normal.Y, normal.Width, normal.Height)); Set("max", WindowState == FormWindowState.Maximized ? "1" : "0");
    if (!quitting && (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing)) {
      if (Get("tray", "1") == "1" || power != "none") { e.Cancel = true; Hide(); if (Get("told", "0") == "0") { Set("told", "1"); tray.ShowBalloonTip(6000, T.L("Торренты работают дальше", "Torrents is still running"), T.L("Загрузки продолжаются. Чтобы остановить их, нажми правой кнопкой на этот значок.", "Downloads continue. To stop them, right-click this icon."), ToolTipIcon.Info); } return; }
      e.Cancel = true; Quit(); return;
    }
    base.OnFormClosing(e);
  }
  protected override void OnFormClosed(FormClosedEventArgs e) { tray.Visible = false; base.OnFormClosed(e); }
  async void Quit() { if (quitting) return; quitting = true; poll.Stop(); Hide(); await Task.Run(() => StopEngine()); tray.Visible = false; Close(); }
  static void StopEngine() { try { Api.Call("app/shutdown", ""); } catch { return; } for (int i = 0; i < 100 && Api.Ready(); i++) Thread.Sleep(300); Thread.Sleep(1500); }
  void Front() { if (quitting) return; Show(); if (WindowState == FormWindowState.Minimized) WindowState = Get("max", "0") == "1" ? FormWindowState.Maximized : FormWindowState.Normal; Activate(); SetForegroundWindow(Handle); }

  void Secret() { // ключ хранится зашифрованным для этого пользователя Windows
    string f = Path.Combine(P.Data, "key.dat"); try { P.Key = Encoding.ASCII.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), null, DataProtectionScope.CurrentUser)); } catch { }
    if (string.IsNullOrEmpty(P.Key)) { P.Key = BitConverter.ToString(Rnd(24)).Replace("-", ""); File.WriteAllBytes(f, ProtectedData.Protect(Encoding.ASCII.GetBytes(P.Key), null, DataProtectionScope.CurrentUser)); }
  }
  static byte[] Rnd(int n) { var b = new byte[n]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(b); return b; }
  void Listen() {
    while (true) try {
      using (var s = new NamedPipeServerStream("TorrentsUi" + P.Tag, PipeDirection.In, 4)) { s.WaitForConnection(); using (var r = new StreamReader(s, Encoding.UTF8)) { var t = r.ReadToEnd().Split('\n').ToArray(); if (t.Contains("--exit")) { BeginInvoke((Action)Quit); return; } t = t.Where(P.Good).ToArray(); BeginInvoke((Action)(() => { Front(); lock (pending) pending.AddRange(t); Flush(); })); } }
    } catch { Thread.Sleep(200); }
  }
  void Flush() {
    if (!pageReady) return; string[] a; lock (pending) { a = pending.ToArray(); pending.Clear(); }
    foreach (var x in a) {
      if (x.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) { Post(new { ev = "open", link = x }); continue; }
      try { if (new FileInfo(x).Length > 50000000) throw new IOException(T.L("файл слишком большой для торрента", "the file is too big for a torrent")); Post(new { ev = "open", name = Path.GetFileName(x), data = Convert.ToBase64String(File.ReadAllBytes(x)) }); }
      catch (Exception e) { Post(new { ev = "toast", text = T.L("Не удалось прочитать ", "Could not read ") + Path.GetFileName(x) + ": " + e.Message }); }
    }
  }
  void Post(object o) { try { web.CoreWebView2.PostWebMessageAsJson(js.Serialize(o)); } catch { } }

  // qBittorrent работает как невидимый движок: без своего значка в трее и без окна, чтобы на экране была одна программа
  static void Put(List<string> l, string sec, string key, string val, bool keep = false) {
    sec = "[" + sec + "]"; int i = l.IndexOf(sec); if (i < 0) { if (l.Count > 0) l.Add(""); l.Add(sec); i = l.Count - 1; }
    int e = l.FindIndex(i + 1, x => x.StartsWith("[")); if (e < 0) e = l.Count; int j = l.FindIndex(i + 1, e - i - 1, x => x.StartsWith(key + "="));
    if (j < 0) l.Insert(i + 1, key + "=" + val); else if (!keep) l[j] = key + "=" + val;
  }
  void Configure() {
    string ini = P.Ini; bool fresh = !File.Exists(ini); if (fresh && !P.Own) return; var l = fresh ? new List<string>() : File.ReadAllLines(ini).ToList(); var was = l.ToArray();
    Put(l, "Preferences", @"General\SystrayEnabled", "false");
    if (P.Own) {
      if (fresh) {
        Put(l, "LegalNotice", "Accepted", "true"); Put(l, "Meta", "MigrationVersion", "12"); // уведомление qBittorrent об ответственности показывает установщик
        foreach (var x in new[] { "QueueingSystemEnabled=true", "MaxActiveDownloads=1", "MaxActiveUploads=3", "MaxActiveTorrents=4", "IgnoreSlowTorrentsForQueueing=true" }) { var q = x.Split('='); Put(l, "BitTorrent", @"Session\" + q[0], q[1]); }
        IntPtr sp; if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out sp) == 0) { Put(l, "BitTorrent", @"Session\DefaultSavePath", "\"" + Marshal.PtrToStringUni(sp).Replace('\\', '/') + "\""); Marshal.FreeCoTaskMem(sp); }
      }
      for (int n = 0; !Free(P.Port) && n < 50; n++) P.Port = 18081 + n; Set("port", P.Port.ToString());
      var salt = Rnd(16); string hash; using (var k = new Rfc2898DeriveBytes(Encoding.ASCII.GetBytes(P.Key), salt, 100000, HashAlgorithmName.SHA512)) hash = Convert.ToBase64String(salt) + ":" + Convert.ToBase64String(k.GetBytes(64));
      Put(l, "Preferences", @"General\ExitConfirm", "false"); Put(l, "Preferences", @"General\Locale", T.En ? "en" : "ru"); // на этом языке приходят ошибки qBittorrent
      Put(l, "GUI", "StartUpWindowState", "Hidden");
      foreach (var x in new Dictionary<string, string> { { "Enabled", "true" }, { "Address", "127.0.0.1" }, { "Port", P.Port.ToString() }, { "LocalHostAuth", "true" }, { "Username", "torrents" }, { "Password_PBKDF2", "\"@ByteArray(" + hash + ")\"" }, { "ServerDomains", "127.0.0.1" }, { "UseUPnP", "false" }, { "AlternativeUIEnabled", "true" }, { "RootFolder", "\"" + Path.Combine(P.Here, "www").Replace('\\', '/') + "\"" } }) Put(l, "WebUI", x.Key, x.Value);
    }
    if (l.SequenceEqual(was)) return; Directory.CreateDirectory(Path.GetDirectoryName(ini)); string tmp = ini + ".new"; File.WriteAllLines(tmp, l); if (fresh) File.Move(tmp, ini); else File.Replace(tmp, ini, ini + ".do_torrentov");
  }
  [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint f, IntPtr t, out IntPtr p);
  static bool Free(int port) { try { var t = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true }; t.Start(); t.Stop(); return true; } catch { return false; } }
  static string FindEngine() {
    using (var m = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = m.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\qBittorrent")) { var u = k == null ? null : k.GetValue("UninstallString") as string; if (u != null) { u = Path.Combine(Path.GetDirectoryName(u.Trim('"')), "qbittorrent.exe"); if (File.Exists(u)) return u; } }
    return Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", @"qBittorrent\qbittorrent.exe");
  }
  delegate bool EnumW(IntPtr h, IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(EnumW f, IntPtr l); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  // Без значка в трее qBittorrent открывается свёрнутым на панели задач. Прячем только главное окно, сообщения об ошибках остаются видны.
  static void HideEngine(uint pid) {
    var t = Stopwatch.StartNew(); while (t.Elapsed.TotalSeconds < 30) { EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p == pid && IsWindowVisible(h)) { var b = new StringBuilder(100); GetWindowText(h, b, 100); if (b.ToString().StartsWith("qBittorrent v")) ShowWindow(h, 0); } return true; }, IntPtr.Zero); Thread.Sleep(t.Elapsed.TotalSeconds < 10 ? 10 : 200); }
  }
  // На этом порту может отвечать чужой qBittorrent: подключаемся только к своему
  static bool Ours() { try { return !P.Own || Api.Call("app/preferences").Replace("\\\\", "/").Contains(Path.Combine(P.Here, "www").Replace('\\', '/')); } catch { return false; } }
  bool Launch(out string err) {
    err = null; if (Api.Ready() && Ours()) return true;
    if (P.Profile != null || Process.GetProcessesByName("qbittorrent").Length == 0) {
      string q = FindEngine(); if (!File.Exists(q)) { err = T.L("Не найден qBittorrent, он нужен для загрузки.\nЗапусти установщик «Торрентов» ещё раз.", "qBittorrent was not found, and it is needed for downloading.\nRun the Torrents installer again."); return false; }
      var fv = FileVersionInfo.GetVersionInfo(q); if (P.Own && fv.FileMajorPart * 100 + fv.FileMinorPart < 503) { err = T.L("Нужен qBittorrent 5.3 или новее, а установлен ", "qBittorrent 5.3 or newer is required, installed: ") + fv.FileVersion + T.L(".\nЗапусти установщик «Торрентов» ещё раз.", ".\nRun the Torrents installer again."); return false; }
      try { Configure(); } catch (Exception e) { err = T.L("Не удалось подготовить настройки.\n", "Could not prepare the settings.\n") + e.Message; return false; }
      int id = Process.Start(new ProcessStartInfo(q, P.Profile == null ? "" : "--profile=\"" + P.Profile + "\"") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(q) }).Id;
      new Thread(() => HideEngine((uint)id)) { IsBackground = true }.Start();
    }
    var t = Stopwatch.StartNew(); while (!Api.Ready()) { if (t.Elapsed.TotalSeconds > 45) { err = T.L("qBittorrent запущен, но не отвечает.\nЗакрой его через значок в трее и открой «Торренты» ещё раз.", "qBittorrent is running but does not respond.\nClose it and open Torrents again."); return false; } Thread.Sleep(250); }
    return true;
  }
  async Task Start() {
    try {
      string err = null; bool ok = await Task.Run(() => Launch(out err)); if (!ok) { wait.Text = err; return; }
      CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(P.Here, "app"));
      var env = await CoreWebView2Environment.CreateAsync(null, P.Own ? Path.Combine(P.Data, "webview") : Path.Combine(P.Here, "app", "data" + P.Tag), new CoreWebView2EnvironmentOptions { Language = T.En ? "en-US" : "ru" });
      await web.EnsureCoreWebView2Async(env); var c = web.CoreWebView2;
      c.Settings.AreDevToolsEnabled = P.TestLog != null; c.Settings.IsStatusBarEnabled = false; c.Settings.AreBrowserAcceleratorKeysEnabled = false; c.Settings.IsZoomControlEnabled = false; c.Settings.IsPasswordAutosaveEnabled = false; c.Settings.IsGeneralAutofillEnabled = false;
      c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith(P.Url)) e.Cancel = true; else pageReady = false; };
      c.NewWindowRequested += (s, e) => { e.Handled = true; };
      c.PermissionRequested += (s, e) => { e.State = e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny; };
      c.WebMessageReceived += (s, e) => { if (e.Source.StartsWith(P.Url)) Handle_(e.WebMessageAsJson); };
      c.ProcessFailed += (s, e) => { if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); };
      await c.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache); // иначе после обновления 12 часов показывается старый интерфейс
      Sid(); c.Navigate(P.Url); web.Visible = true; wait.Visible = false; web.Focus(); poll.Start();
    } catch (Exception e) { wait.Text = T.L("Не удалось открыть окно.\n", "Could not open the window.\n") + e.Message; }
  }
  void Sid() { var k = P.Key == null ? null : Api.Sid(); if (k == null) return; var m = web.CoreWebView2.CookieManager; var c = m.CreateCookie(k.Name, k.Value, "127.0.0.1", "/"); c.IsHttpOnly = true; m.AddOrUpdateCookie(c); }
  async void Relogin() { if (P.Key == null) return; try { await Task.Run(() => Api.Login()); Sid(); } catch { } }
  static void Open(string url) { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
  // Проверка новой версии: только по кнопке
  async void Check() {
    try {
      var m = await Task.Run(() => { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; using (var w = new WebClient { Encoding = Encoding.UTF8 }) return js.Deserialize<Dictionary<string, object>>(w.DownloadString(Info.Feed + "manifest.json")); });
      string v = (string)m["version"]; Post(new { ev = "update", state = new Version(v) > new Version(Info.Version) ? "new" : "same", version = v });
    } catch { Post(new { ev = "update", state = "error" }); }
  }
  void Upgrade() { string f = Path.Combine(P.Here, "Setup.exe"); if (P.Own && File.Exists(f)) Process.Start(new ProcessStartInfo(f, "/update") { UseShellExecute = false }); else Open(Info.Site); }
  void Handle_(string json) {
    var m = js.Deserialize<Dictionary<string, object>>(json); object o; Func<string, string> f = k => m.TryGetValue(k, out o) && o != null ? o.ToString() : "";
    switch (f("cmd")) {
      case "ready": pageReady = true; State(); Flush(); break;
      case "pick": BeginInvoke((Action)(() => Post(new { ev = "picked", id = f("id"), path = FolderPick.Show(Handle, f("path")) }))); break;
      case "login": Relogin(); break;
      case "link": Open(f("to") == "repo" ? Info.Repo : Info.Site); break;
      case "check": Check(); break;
      case "upgrade": Upgrade(); break;
      case "frame": { int l, rr; int.TryParse(f("l"), out l); int.TryParse(f("r"), out rr); bar.L = l; bar.R = rr; bar.Dim = f("dim") == "1"; bar.Invalidate(); break; }
      case "reveal": Reveal(f("path")); break;
      case "power": Arm(f("action"), f("scope")); break;
      case "opt": var k1 = f("key"); if (k1 == "lang") Lang(f("value")); else if (new[] { "tray", "awake", "notify", "light" }.Contains(k1)) { Set(k1, f("value") == "1" ? "1" : "0"); if (k1 == "light") Theme(); } else if (k1 == "magnet") Magnet(f("value") == "1"); State(); break;
    }
  }
  void State() { Post(new { ev = "state", version = Info.Version, power, scope, tray = Get("tray", "1") == "1", awake = Get("awake", "1") == "1", notify = Get("notify", "1") == "1", magnet = MagnetOn() }); }
  static void Reveal(string p) {
    try { p = Path.GetFullPath(p); if (File.Exists(p) || Directory.Exists(p)) { Process.Start("explorer.exe", "/select,\"" + p + "\""); return; } while (p != null && !Directory.Exists(p)) p = Path.GetDirectoryName(p); if (p != null) Process.Start("explorer.exe", "\"" + p + "\""); } catch { }
  }
  static string Cmd { get { return "\"" + Application.ExecutablePath + "\" \"%1\""; } }
  static bool MagnetOn() { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\magnet\shell\open\command")) return k != null && (k.GetValue("") as string) == Cmd; }
  static void Magnet(bool on) {
    if (P.TestLog != null) { File.AppendAllText(P.TestLog, "magnet " + on + "\n"); return; }
    if (on) { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\magnet")) { k.SetValue("", "URL:Magnet"); k.SetValue("URL Protocol", ""); using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", Cmd); } }
    else if (MagnetOn()) Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\magnet", false);
  }

  // ---- питание: считаем сами, чтобы работало и при скрытом окне ----
  static readonly string[] Actions = { "none", "exit", "sleep", "hibernate", "logoff", "restart", "shutdown" };
  void Arm(string a, string s) { power = Actions.Contains(a) ? a : "none"; scope = s == "seed" ? "seed" : "down"; watched.Clear(); since = DateTimeOffset.UtcNow.ToUnixTimeSeconds(); finished = false; idle = 0; if (count != null) { count.Close(); count = null; } State(); }
  async Task Poll() {
    if (polling || quitting) return; polling = true;
    try {
      object[] list; try { list = await Task.Run(() => js.Deserialize<object[]>(Api.Call("torrents/info"))); } catch { idle = 0; return; }
      var now = new Dictionary<string, bool>(); int down = 0, seed = 0;
      foreach (Dictionary<string, object> t in list) {
        string h = (string)t["hash"], st = (string)t["state"]; bool done = Convert.ToDouble(t["progress"]) >= 1 && Convert.ToInt64(t["size"]) > 0; now[h] = done;
        bool halted = st.StartsWith("stopped") || st == "error" || st == "missingFiles" || st == "unknown", busy = st.StartsWith("checking") || st == "moving";
        if (busy || (!done && !halted)) { down++; if (!done) watched.Add(h); } else if (done && !halted) seed++;
        if (done && !busy && (watched.Contains(h) || Convert.ToInt64(t["completion_on"]) >= since)) finished = true;
        bool was; if (known != null && known.TryGetValue(h, out was) && !was && done && Get("notify", "1") == "1" && !ContainsFocus) tray.ShowBalloonTip(5000, T.L("Скачано", "Downloaded"), (string)t["name"], ToolTipIcon.None);
      }
      known = now; bool armed = power != "none";
      SetThreadExecutionState(down > 0 && (armed || Get("awake", "1") == "1") ? 0x80000001 : 0x80000000);
      if (!armed || count != null) return;
      if (scope == "seed" && seed > 0) { idle = 0; if (seed > 0) finished = true; return; }
      if (finished && down == 0) { if (++idle >= 3) Ask(); } else idle = 0;
    } finally { polling = false; }
  }
  void Ask() {
    string a = power; int sec = 60, v; if (P.TestLog != null && int.TryParse(Environment.GetEnvironmentVariable("TORRENTS_SEC"), out v)) sec = v;
    count = new Countdown(a, sec, Icon); count.FormClosed += async (s, e) => { var c = count; if (c != s) return; count = null; bool go = c.Go; Arm("none", scope); if (go) await Do(a); else Post(new { ev = "toast", text = T.L("Отменено", "Canceled") }); }; count.Show();
  }
  async Task Do(string a) {
    if (a != "sleep" && a != "hibernate") { quitting = true; poll.Stop(); await Task.Run(() => StopEngine()); }
    if (P.TestLog != null) File.AppendAllText(P.TestLog, "power " + a + "\n");
    else if (a == "sleep") Application.SetSuspendState(PowerState.Suspend, false, false);
    else if (a == "hibernate") { if (!Application.SetSuspendState(PowerState.Hibernate, false, false)) Post(new { ev = "toast", text = T.L("Гибернация отключена в Windows", "Hibernation is turned off in Windows") }); }
    else if (a != "exit") Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), a == "shutdown" ? "/s /t 0" : a == "restart" ? "/r /t 0" : "/l") { UseShellExecute = false, CreateNoWindow = true });
    if (quitting) { tray.Visible = false; Close(); }
  }
}
class Countdown : Form {
  public bool Go; int left; readonly Label num = new Label(); readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 1000 };
  static string Name_(string a) { switch (a) { case "shutdown": return T.L("Выключаю компьютер", "Shutting down"); case "restart": return T.L("Перезагружаю компьютер", "Restarting"); case "sleep": return T.L("Перевожу в сон", "Going to sleep"); case "hibernate": return T.L("Перевожу в гибернацию", "Hibernating"); case "logoff": return T.L("Выхожу из Windows", "Signing out"); default: return T.L("Закрываю торренты", "Closing Torrents"); } }
  readonly int all; readonly float k; int Z(float x) { return (int)(x * k); }
  public Countdown(string a, int sec, Icon ic) {
    left = all = Math.Max(1, sec); using (var g = CreateGraphics()) k = g.DpiX / 96f; DoubleBuffered = true;
    Text = T.L("Загрузки завершены", "Downloads finished"); Icon = ic; TopMost = true; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Size = new Size(Z(420), Z(236)); var wa = Screen.PrimaryScreen.WorkingArea; Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2); BackColor = Skin.Side; ForeColor = Skin.Text; Font = new Font("Segoe UI", 10);
    num.Font = new Font("Segoe UI Semibold", 30); num.TextAlign = ContentAlignment.MiddleCenter; num.Bounds = new Rectangle(0, Z(74), Width, Z(62)); num.Text = left + T.L(" с", " s"); num.Enabled = true; Controls.Add(num);
    Controls.Add(new Label { Text = T.L("Всё скачано", "Everything is downloaded"), Font = new Font("Segoe UI Semibold", 14), TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, Z(20), Width, Z(30)) });
    Controls.Add(new Label { Text = Name_(a) + T.L(" через", " in"), ForeColor = Skin.Dim, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(0, Z(50), Width, Z(24)) });
    var no = new Btn { Text = T.L("Отменить", "Cancel"), Main_ = true, Font = new Font("Segoe UI Semibold", 10), Bounds = new Rectangle(Z(66), Z(164), Z(156), Z(44)) }; no.Click += (s, e) => Close();
    var yes = new Btn { Text = T.L("Сейчас", "Now"), Bounds = new Rectangle(Z(230), Z(164), Z(124), Z(44)) }; yes.Click += (s, e) => { Go = true; Close(); };
    Controls.Add(no); Controls.Add(yes); CancelButton = no; ActiveControl = no;
    foreach (Control c in Controls) if (c is Label) c.MouseDown += (s, e) => Drag(e); MouseDown += (s, e) => Drag(e);
    t.Tick += (s, e) => { if (--left <= 0) { t.Stop(); Go = true; Close(); } else { num.Text = left + T.L(" с", " s"); Invalidate(); } }; Shown += (s, e) => { System.Media.SystemSounds.Exclamation.Play(); t.Start(); }; FormClosed += (s, e) => t.Dispose();
  }
  [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  void Drag(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } }
  protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; } } // тень
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Skin.Frame(Handle); }
  protected override void OnPaint(PaintEventArgs e) { // сколько времени осталось
    base.OnPaint(e); var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float w = Z(288), x = Z(66), y = Z(144), h = Math.Max(3, Z(4));
    using (var p = Skin.Round(new RectangleF(x, y, w, h), h)) using (var b = new SolidBrush(Skin.Line)) g.FillPath(b, p);
    float q = w * left / all; if (q > h) using (var p = Skin.Round(new RectangleF(x, y, q, h), h)) using (var b = new SolidBrush(Skin.Hot)) g.FillPath(b, p);
  }
}
static class FolderPick {
  [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")] class Dlg { }
  [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IFileDialog {
    [PreserveSig] int Show(IntPtr h); void SetFileTypes(uint n, IntPtr p); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i); void Advise(IntPtr p, out uint c); void Unadvise(uint c); void SetOptions(uint o); void GetOptions(out uint o);
    void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i); void GetCurrentSelection(out IShellItem i); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string s); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void GetResult(out IShellItem i); }
  [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItem { void BindToHandler(IntPtr a, ref Guid b, ref Guid c, out IntPtr d); void GetParent(out IShellItem i); void GetDisplayName(uint n, [MarshalAs(UnmanagedType.LPWStr)] out string s); }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr b, ref Guid g, out IShellItem i);
  public static string Show(IntPtr owner, string start) {
    try { var d = (IFileDialog)new Dlg(); uint o; d.GetOptions(out o); d.SetOptions(o | 0x20 | 0x40 | 0x8); d.SetTitle(T.L("Куда сохранять", "Save to"));
      try { while (!string.IsNullOrEmpty(start) && !Directory.Exists(start)) start = Path.GetDirectoryName(start); if (!string.IsNullOrEmpty(start)) { var g = typeof(IShellItem).GUID; IShellItem i; SHCreateItemFromParsingName(start.Replace('/', '\\'), IntPtr.Zero, ref g, out i); d.SetFolder(i); } } catch { }
      if (d.Show(owner) != 0) return null; IShellItem r; d.GetResult(out r); string s; r.GetDisplayName(0x80058000, out s); return s; } catch { return null; }
  }
}
