using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Globalization; using System.IO; using System.IO.Compression; using System.Linq; using System.Net; using System.Reflection; using System.Runtime.InteropServices; using System.Security.Cryptography; using System.Security.Cryptography.X509Certificates; using System.Text; using System.Threading; using System.Web.Script.Serialization; using System.Windows.Forms; using Microsoft.Win32;
[assembly: AssemblyTitle("Торренты: установка")] [assembly: AssemblyProduct("Торренты")] [assembly: AssemblyDescription("Сетевой установщик. Автор: GraZZLok")]
// Автор: GraZZLok, https://github.com/GraZZLok/torrents
// Сетевой установщик: самой программы внутри нет, свежая версия скачивается из релизов на GitHub и сверяется по SHA-256.
static class S {
  public static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\GraZZLok Torrents"), Feed = Info.Feed; public static bool Update, Remove, Quiet, NoLinks;
  static readonly bool Ru = new[] { "ru", "be", "uk", "kk", "ky", "uz", "tg", "hy", "az" }.Contains(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) != (Environment.GetEnvironmentVariable("TORRENTS_LANG") == "en");
  public static string L(string ru, string en) { return Ru ? ru : en; }
  [STAThread] static int Main(string[] a) {
    for (int i = 0; i < a.Length; i++) { string x = a[i].ToLowerInvariant(); if (x == "/update") Update = true; else if (x == "/uninstall") Remove = true; else if (x == "/quiet") Quiet = true; else if (x == "/nolinks") NoLinks = true; else if (x == "/dir" && i + 1 < a.Length) Dir = Path.GetFullPath(a[++i]); }
    string t = Environment.GetEnvironmentVariable("TORRENTS_FEED"); if (t != null && t.StartsWith("http://127.0.0.1:")) Feed = t; // проверка на локальном сервере
    ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
    // Из папки программы установщик работать не может: ему нужно её заменить. Поэтому переходит во временную.
    string me = Application.ExecutablePath;
    if (string.Equals(Path.GetDirectoryName(me), Dir, StringComparison.OrdinalIgnoreCase)) {
      string d = Path.Combine(Path.GetTempPath(), "TorrentsSetup_" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(d); string c = Path.Combine(d, "Torrents_Setup.exe"); File.Copy(me, c);
      var p = Process.Start(new ProcessStartInfo(c, string.Join(" ", a.Select(x => "\"" + x + "\"")) + (a.Any(x => x.ToLowerInvariant() == "/dir") ? "" : " /dir \"" + Dir + "\"")) { UseShellExecute = false }); if (Quiet && !Remove) { p.WaitForExit(); return p.ExitCode; } return 0;
    }
    if (Quiet) try { if (Remove) Work.Uninstall(false); else Work.Install(true, true, (s, v) => Console.WriteLine(s)); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "torrents_setup_error.txt"), e.ToString()); return 1; }
    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Wizard()); return 0;
  }
}
class Stop : Exception { public Stop(string m) : base(m) { } }
static class Work {
  public delegate void Step(string text, double part); const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GraZZLokTorrents", Prog = "GraZZLok.Torrents";
  static string Exe { get { return Path.Combine(S.Dir, "Torrents.exe"); } } static string Name { get { return S.L("Торренты", "Torrents"); } }
  static string OpenCmd { get { return "\"" + Exe + "\" \"%1\""; } }
  static string Mb(long b) { return (b / 1048576.0).ToString("0.0") + S.L(" МБ", " MB"); }

  static void Get(string url, string file, string sha, string title, double from, double to, Step step) {
    for (int n = 0; ; n++) try {
      var r = (HttpWebRequest)WebRequest.Create(url); r.UserAgent = "TorrentsSetup/" + Info.Version; r.Timeout = r.ReadWriteTimeout = 30000;
      using (var a = r.GetResponse()) using (var i = a.GetResponseStream()) using (var o = File.Create(file)) { long all = a.ContentLength, got = 0; var b = new byte[65536]; int k; while ((k = i.Read(b, 0, b.Length)) > 0) { o.Write(b, 0, k); got += k; if (step != null) step(title + (all > 0 ? ": " + Mb(got) + S.L(" из ", " of ") + Mb(all) : ""), from + (to - from) * (all > 0 ? (double)got / all : 0)); } if (all > 0 && got != all) throw new IOException("short"); }
      break;
    } catch (Exception e) { if (!(e is WebException || e is IOException)) throw; if (n >= 2) throw new Stop(S.L("Не получилось скачать файлы. Проверь интернет и попробуй ещё раз.", "The download failed. Check your internet connection and try again.") + "\n" + e.Message); Thread.Sleep(1500); }
    if (sha != null) { string h; using (var s = SHA256.Create()) using (var f = File.OpenRead(file)) h = BitConverter.ToString(s.ComputeHash(f)).Replace("-", ""); if (!h.Equals(sha, StringComparison.OrdinalIgnoreCase)) { File.Delete(file); throw new Stop(S.L("Скачанный файл повреждён или подменён, поэтому он удалён. Попробуй ещё раз.", "The downloaded file is damaged or altered, so it was deleted. Try again.")); } }
  }
  static string Engine() {
    using (var m = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = m.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\qBittorrent")) { var u = k == null ? null : k.GetValue("UninstallString") as string; if (u != null) { u = Path.Combine(Path.GetDirectoryName(u.Trim('"')), "qbittorrent.exe"); if (File.Exists(u)) return u; } }
    string p = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? @"C:\Program Files", @"qBittorrent\qbittorrent.exe"); return File.Exists(p) ? p : null;
  }
  public static bool EngineOk() { string e = Engine(); if (e == null) return false; var v = FileVersionInfo.GetVersionInfo(e); return v.FileMajorPart * 100 + v.FileMinorPart >= 503; }
  public static bool ViewOk() {
    foreach (var h in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser }) using (var b = RegistryKey.OpenBaseKey(h, RegistryView.Registry32)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}")) { var v = k == null ? null : k.GetValue("pv") as string; if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return true; }
    return false;
  }
  static IEnumerable<Process> Running() { return Process.GetProcessesByName("Torrents").Where(p => { try { return string.Equals(p.MainModule.FileName, Exe, StringComparison.OrdinalIgnoreCase); } catch { return false; } }); }
  static void CloseApp() {
    if (!Running().Any()) return; Process.Start(new ProcessStartInfo(Exe, "--exit") { UseShellExecute = false }); var t = Stopwatch.StartNew();
    while (Running().Any()) { if (t.Elapsed.TotalSeconds > 50) throw new Stop(S.L("«Торренты» не закрываются. Закрой программу через значок в трее и попробуй ещё раз.", "Torrents is still running. Close it from the tray icon and try again.")); Thread.Sleep(300); }
    Thread.Sleep(800);
  }
  static void Retry(Action a) { for (int n = 0; ; n++) try { a(); return; } catch (Exception e) { if (n >= 20 || !(e is IOException || e is UnauthorizedAccessException)) throw; Thread.Sleep(250); } }

  public static void Install(bool desktop, bool assoc, Step step) {
    if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Version.Major < 10) throw new Stop(S.L("Нужна 64-битная Windows 10 или 11.", "64-bit Windows 10 or 11 is required."));
    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full")) if (k == null || Convert.ToInt32(k.GetValue("Release", 0)) < 461808) throw new Stop(S.L("Нужен .NET Framework 4.7.2 или новее. Установи обновления Windows и попробуй ещё раз.", ".NET Framework 4.7.2 or newer is required. Install Windows updates and try again."));
    if (Directory.Exists(S.Dir) && Directory.EnumerateFileSystemEntries(S.Dir).Any() && !File.Exists(Exe)) throw new Stop(S.L("В папке установки лежат посторонние файлы: ", "The install folder contains other files: ") + S.Dir);
    string tmp = Path.Combine(Path.GetTempPath(), "TorrentsSetup_" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(tmp);
    try {
      step(S.L("Узнаю последнюю версию", "Checking the latest version"), .01); string mf = Path.Combine(tmp, "manifest.json"); Get(S.Feed + "manifest.json", mf, null, "", 0, 0, null);
      var m = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(mf)); string ver = (string)m["version"], zip = Path.Combine(tmp, "app.zip"); bool eng = !EngineOk(), view = !ViewOk(); double a = eng ? .2 : view ? .4 : .75;
      // Архив берём из выпуска той же версии, что в манифесте: сразу после выкладки latest может отдать старый манифест и новый архив
      Get(S.Feed.Replace("/latest/download/", "/download/v" + ver + "/") + (string)m["file"], zip, (string)m["sha256"], S.L("Скачиваю «Торренты» ", "Downloading Torrents ") + ver, .03, a, step);
      if (eng) {
        if (Process.GetProcessesByName("qbittorrent").Length > 0) throw new Stop(S.L("Нужно обновить qBittorrent, но он сейчас работает. Закрой его и попробуй ещё раз.", "qBittorrent needs an update but it is running. Close it and try again."));
        var q = (Dictionary<string, object>)m["qbittorrent"]; string f = Path.Combine(tmp, "qbittorrent_setup.exe"); Get((string)q["url"], f, (string)q["sha256"], S.L("Скачиваю qBittorrent ", "Downloading qBittorrent ") + q["version"], a, .75, step);
        step(S.L("Устанавливаю qBittorrent. Windows спросит разрешение", "Installing qBittorrent. Windows will ask for permission"), .78);
        try { using (var p = Process.Start(new ProcessStartInfo(f, "/S") { UseShellExecute = true, Verb = "runas" })) p.WaitForExit(); } catch (System.ComponentModel.Win32Exception) { throw new Stop(S.L("Без разрешения Windows qBittorrent не установить, а качает файлы именно он.", "qBittorrent cannot be installed without permission, and it does the downloading.")); }
        for (int i = 0; i < 40 && !EngineOk(); i++) Thread.Sleep(250); if (!EngineOk()) throw new Stop(S.L("qBittorrent не установился. Поставь его с сайта qbittorrent.org и запусти установщик ещё раз.", "qBittorrent was not installed. Get it from qbittorrent.org and run this setup again."));
      }
      if (view) {
        string f = Path.Combine(tmp, "MicrosoftEdgeWebview2Setup.exe"); Get("https://go.microsoft.com/fwlink/p/?LinkId=2124703", f, null, S.L("Скачиваю компонент Microsoft WebView2", "Downloading Microsoft WebView2"), .8, .84, step);
        if (!Trust.Microsoft(f)) throw new Stop(S.L("У компонента WebView2 нет подписи Microsoft, поэтому он не запущен.", "The WebView2 component is not signed by Microsoft, so it was not run."));
        step(S.L("Устанавливаю Microsoft WebView2", "Installing Microsoft WebView2"), .85); using (var p = Process.Start(new ProcessStartInfo(f, "/silent /install") { UseShellExecute = false })) p.WaitForExit(); if (!ViewOk()) throw new Stop(S.L("Microsoft WebView2 не установился. Попробуй ещё раз.", "Microsoft WebView2 was not installed. Try again."));
      }
      step(S.L("Закрываю открытую программу", "Closing the running app"), .9); CloseApp();
      step(S.L("Копирую файлы", "Copying files"), .93); Unpack(zip, tmp);
      Retry(() => File.Copy(Application.ExecutablePath, Path.Combine(S.Dir, "Setup.exe"), true));
      step(S.L("Создаю ярлыки", "Creating shortcuts"), .97); bool first = !Known(); Register(ver);
      if (!S.NoLinks) { Link(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Name + ".lnk")); if (first && desktop) Link(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Name + ".lnk")); }
      Assoc(first && assoc); step(S.L("Готово", "Done"), 1);
    } finally { try { Directory.Delete(tmp, true); } catch { } }
  }
  // Сначала распаковка рядом, потом быстрая замена папки: при сбое остаётся прежняя версия
  static void Unpack(string zip, string tmp) {
    string neu = S.Dir + ".new", old = S.Dir + ".old"; foreach (var d in new[] { neu, old }) if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(neu); string root = Path.GetFullPath(neu) + "\\";
    using (var z = ZipFile.OpenRead(zip)) foreach (var e in z.Entries) { string p = Path.GetFullPath(Path.Combine(neu, e.FullName)); if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Stop("zip: " + e.FullName); if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(p); continue; } Directory.CreateDirectory(Path.GetDirectoryName(p)); e.ExtractToFile(p); }
    if (!File.Exists(Path.Combine(neu, "Torrents.exe"))) throw new Stop("zip: Torrents.exe");
    bool had = Directory.Exists(S.Dir); if (had) Retry(() => Directory.Move(S.Dir, old)); try { Retry(() => Directory.Move(neu, S.Dir)); } catch { if (had) Directory.Move(old, S.Dir); throw; }
    if (had) try { Retry(() => Directory.Delete(old, true)); } catch { }
  }
  static bool Known() { using (var k = Registry.CurrentUser.OpenSubKey(Un)) return k != null; }
  static void Register(string ver) {
    using (var k = Registry.CurrentUser.CreateSubKey(Un)) { k.SetValue("DisplayName", Name); k.SetValue("DisplayVersion", ver); k.SetValue("Publisher", Info.Author); k.SetValue("DisplayIcon", Exe); k.SetValue("InstallLocation", S.Dir); k.SetValue("URLInfoAbout", Info.Site); k.SetValue("UninstallString", "\"" + Path.Combine(S.Dir, "Setup.exe") + "\" /uninstall"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(new DirectoryInfo(S.Dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord); }
  }
  static void Assoc(bool make) {
    using (var c = Registry.CurrentUser.CreateSubKey(@"Software\Classes")) {
      using (var k = c.CreateSubKey(Prog)) { k.SetValue("", S.L("Торрент-файл", "Torrent file")); using (var i = k.CreateSubKey("DefaultIcon")) i.SetValue("", "\"" + Exe + "\",0"); using (var o = k.CreateSubKey(@"shell\open\command")) o.SetValue("", OpenCmd); }
      using (var k = c.CreateSubKey(@".torrent\OpenWithProgids")) k.SetValue(Prog, "");
      if (make) using (var k = c.CreateSubKey(".torrent")) { var was = k.GetValue("") as string; if (was != Prog) { using (var u = Registry.CurrentUser.CreateSubKey(Un)) u.SetValue("PreviousTorrentApp", was ?? ""); k.SetValue("", Prog); } }
    }
    SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
  }
  static void Link(string file) { dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); dynamic s = w.CreateShortcut(file); s.TargetPath = Exe; s.WorkingDirectory = S.Dir; s.Description = "© " + Info.Author; s.Save(); }
  static void Unlink(string file) { try { if (!File.Exists(file)) return; dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); if (string.Equals((string)w.CreateShortcut(file).TargetPath, Exe, StringComparison.OrdinalIgnoreCase)) File.Delete(file); } catch { } }
  public static void Uninstall(bool data) {
    if (!File.Exists(Exe)) throw new Stop(S.L("Программа не найдена: ", "The app was not found: ") + S.Dir); CloseApp();
    foreach (var n in new[] { "Торренты.lnk", "Torrents.lnk" }) { Unlink(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), n)); Unlink(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), n)); }
    using (var c = Registry.CurrentUser.CreateSubKey(@"Software\Classes")) {
      string was = null; using (var u = Registry.CurrentUser.OpenSubKey(Un)) if (u != null) was = u.GetValue("PreviousTorrentApp") as string;
      using (var k = c.OpenSubKey(".torrent", true)) if (k != null) { if ((k.GetValue("") as string) == Prog) { if (string.IsNullOrEmpty(was)) k.DeleteValue("", false); else k.SetValue("", was); } using (var o = k.OpenSubKey("OpenWithProgids", true)) if (o != null) o.DeleteValue(Prog, false); }
      c.DeleteSubKeyTree(Prog, false); bool mag; using (var k = c.OpenSubKey(@"magnet\shell\open\command")) mag = k != null && (k.GetValue("") as string) == OpenCmd; if (mag) c.DeleteSubKeyTree("magnet", false);
    }
    foreach (var d in new[] { "app", "www", "licenses" }) { string p = Path.Combine(S.Dir, d); if (Directory.Exists(p)) Retry(() => Directory.Delete(p, true)); }
    foreach (var f in new[] { "Torrents.exe", "Setup.exe" }) { string p = Path.Combine(S.Dir, f); if (File.Exists(p)) Retry(() => File.Delete(p)); }
    if (!Directory.EnumerateFileSystemEntries(S.Dir).Any()) Directory.Delete(S.Dir);
    Registry.CurrentUser.DeleteSubKeyTree(Un, false); SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    if (data) { string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GraZZLok Torrents"); if (Directory.Exists(d)) Retry(() => Directory.Delete(d, true)); }
  }
  public static void Run() { if (File.Exists(Exe)) Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = true, WorkingDirectory = S.Dir }); }
  [DllImport("shell32.dll")] static extern void SHChangeNotify(int e, int f, IntPtr a, IntPtr b);
}
static class Trust { // подпись проверяет сама Windows
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FI { public int Size; public string Path; public IntPtr H, Subj; }
  [StructLayout(LayoutKind.Sequential)] struct TD { public int Size; public IntPtr Policy, Sip; public int Ui, Revoke, Choice; public IntPtr File; public int State; public IntPtr StateData, Url; public int Flags, Context; public IntPtr Sig; }
  [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr h, ref Guid a, ref TD d);
  public static bool Microsoft(string f) {
    var i = new FI { Path = f }; i.Size = Marshal.SizeOf(typeof(FI)); IntPtr p = Marshal.AllocHGlobal(i.Size); Marshal.StructureToPtr(i, p, false);
    try { var d = new TD { Ui = 2, Choice = 1, File = p }; d.Size = Marshal.SizeOf(typeof(TD)); var g = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); if (WinVerifyTrust(new IntPtr(-1), ref g, ref d) != 0) return false; return new X509Certificate2(X509Certificate.CreateFromSignedFile(f)).GetNameInfo(X509NameType.SimpleName, false) == "Microsoft Corporation"; }
    catch { return false; } finally { Marshal.DestroyStructure(p, typeof(FI)); Marshal.FreeHGlobal(p); }
  }
}
class Check : CheckBox {
  public Check() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; float k = g.DpiX / 96f, d = 18 * k, y = (Height - d) / 2; var r = new RectangleF(1, y, d, d);
    using (var p = Skin.Round(r, 9 * k)) { using (var b = new SolidBrush(Checked ? Skin.Hot : Skin.Card)) g.FillPath(b, p); if (!Checked || Focused && ShowFocusCues) using (var n = new Pen(Focused && ShowFocusCues ? Color.FromArgb(255, 138, 98) : Skin.Line, 1.3f * k)) g.DrawPath(n, p); }
    if (Checked) using (var n = new Pen(Color.White, 2 * k) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(n, new[] { new PointF(1 + 4.5f * k, y + 9.5f * k), new PointF(1 + 7.8f * k, y + 12.8f * k), new PointF(1 + 13.5f * k, y + 5.8f * k) });
    TextRenderer.DrawText(g, Text, Font, new Rectangle((int)(28 * k), 0, Width - (int)(28 * k), Height), Skin.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.WordBreak);
  }
}
class Wizard : Form {
  readonly float k; int Z(float x) { return (int)(x * k); } double part, shown; bool busy, closeHot; readonly List<Control> page = new List<Control>(); readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 30 }; Label step; readonly Bitmap pic; Check desk, files, data;
  public Wizard() {
    using (var g = CreateGraphics()) k = g.DpiX / 96f; DoubleBuffered = true; Text = S.L("Торренты", "Torrents"); Icon = Skin.AppIcon(); FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Size = new Size(Z(520), Z(470)); BackColor = Skin.Side; ForeColor = Skin.Text; Font = new Font("Segoe UI", 10);
    var wa = Screen.PrimaryScreen.WorkingArea; Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png")) using (var i = new Bitmap(s)) pic = new Bitmap(i);
    MouseDown += (s, e) => { if (e.Button != MouseButtons.Left) return; if (X.Contains(e.Location)) { if (!busy) Close(); return; } ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); };
    MouseMove += (s, e) => { bool h = X.Contains(e.Location); if (h != closeHot) { closeHot = h; Invalidate(X); } }; MouseLeave += (s, e) => { closeHot = false; Invalidate(X); };
    anim.Tick += (s, e) => { if (shown < part) { shown = Math.Min(part, shown + Math.Max(.004, (part - shown) * .2)); Invalidate(new Rectangle(0, Z(250), Width, Z(30))); } };
    FormClosing += (s, e) => { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
    if (S.Remove) Goodbye(); else if (S.Update) Shown += (s, e) => Go(); else Hello();
  }
  Rectangle X { get { return new Rectangle(Width - Z(48), Z(6), Z(42), Z(32)); } }
  void Clear() { foreach (var c in page) { Controls.Remove(c); c.Dispose(); } page.Clear(); }
  T Add<T>(T c, float x, float y, float w, float h) where T : Control { c.Bounds = new Rectangle(Z(x), Z(y), Z(w), Z(h)); Controls.Add(c); page.Add(c); return c; }
  Label Say(string t, float y, float h, bool dim = true, float size = 10) { var l = Add(new Label { Text = t, ForeColor = dim ? Skin.Dim : Skin.Text, Font = new Font(size > 11 ? "Segoe UI Semibold" : "Segoe UI", size), UseMnemonic = false }, 40, y, 440, h); l.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); } }; return l; }
  Btn Push(string t, bool main, float x, float w, Action a) { var b = Add(new Btn { Text = t, Main_ = main, Font = new Font(main ? "Segoe UI Semibold" : "Segoe UI", 10.5f) }, x, 380, w, 46); b.Click += (s, e) => a(); if (main) { AcceptButton = b; ActiveControl = b; } return b; }
  void Hello() {
    Clear(); bool e = !Work.EngineOk();
    Say(S.L("Скачает и установит последнюю версию из репозитория автора.", "Downloads and installs the latest version from the author's repository."), 142, 24);
    Say(e ? S.L("Вместе с ней поставит qBittorrent с официального сервера: файлы качает он. Windows спросит разрешение.", "Also installs qBittorrent from its official server, which does the downloading. Windows will ask for permission.") : S.L("qBittorrent уже есть. Его настройки и список торрентов останутся как были.", "qBittorrent is already here. Its settings and torrent list will stay as they are."), 168, 44);
    desk = Add(new Check { Text = S.L("Ярлык на рабочем столе", "Desktop shortcut"), Checked = true }, 40, 222, 440, 30); files = Add(new Check { Text = S.L("Открывать торрент-файлы в этой программе", "Open torrent files with this app"), Checked = true }, 40, 254, 440, 30);
    Say(S.L("Когда ты качаешь торрент, его части одновременно раздаются другим. За то, чем ты делишься, отвечаешь ты сам. Нажимая «Установить», ты с этим соглашаешься.", "While you download a torrent, its parts are uploaded to other people. You are responsible for what you share. By clicking Install you agree to this."), 300, 62, true, 9);
    Push(S.L("Установить", "Install"), true, 40, 440, Go); Invalidate();
  }
  void Go() {
    bool d = desk != null && desk.Checked, f = files != null && files.Checked; Clear(); busy = true; part = shown = 0; step = Say("", 210, 40, false); anim.Start(); Invalidate();
    new Thread(() => { try { Work.Install(d, f, (s, v) => BeginInvoke((Action)(() => { step.Text = s; part = v; }))); BeginInvoke((Action)Done); } catch (Exception e) { BeginInvoke((Action)(() => Fail(e, Go))); } }) { IsBackground = true }.Start();
  }
  void Done() { busy = false; anim.Stop(); Clear(); Say(S.Update ? S.L("Обновлено", "Updated") : S.L("Установлено", "Installed"), 160, 40, false, 18); Say(S.L("Открой торрент-файл двойным щелчком или перетащи его в окно программы. Если Windows спросит, чем открывать такие файлы, выбери «Торренты».", "Double-click a torrent file or drag it into the app window. If Windows asks which app to use, pick Torrents."), 210, 90); Push(S.L("Открыть «Торренты»", "Open Torrents"), true, 40, 290, () => { Work.Run(); Close(); }); Push(S.L("Закрыть", "Close"), false, 340, 140, Close); Invalidate(); }
  void Fail(Exception e, Action again) { busy = false; anim.Stop(); Clear(); Say(S.L("Не получилось", "Something went wrong"), 160, 40, false, 18); Say(e is Stop ? e.Message : S.L("Ошибка: ", "Error: ") + e.Message, 210, 150); Push(S.L("Попробовать ещё раз", "Try again"), true, 40, 290, again); Push(S.L("Закрыть", "Close"), false, 340, 140, Close); Invalidate(); }
  void Goodbye() {
    Clear(); Say(S.L("Удалить «Торренты»?", "Remove Torrents?"), 160, 40, false, 18); Say(S.L("Скачанные файлы и qBittorrent останутся на компьютере.", "Your downloaded files and qBittorrent will stay on this computer."), 206, 40);
    data = Add(new Check { Text = S.L("Удалить и настройки со списком торрентов", "Also remove settings and the torrent list") }, 40, 256, 440, 30);
    Push(S.L("Удалить", "Remove"), true, 40, 290, () => { bool d = data.Checked; Clear(); busy = true; Say(S.L("Удаляю", "Removing"), 210, 40, false); Invalidate(); new Thread(() => { try { Work.Uninstall(d); BeginInvoke((Action)(() => { busy = false; Clear(); Say(S.L("Удалено", "Removed"), 160, 40, false, 18); Push(S.L("Закрыть", "Close"), true, 40, 440, Close); Invalidate(); })); } catch (Exception e) { BeginInvoke((Action)(() => Fail(e, Goodbye))); } }) { IsBackground = true }.Start(); });
    Push(S.L("Отмена", "Cancel"), false, 340, 140, Close); Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    using (var b = new SolidBrush(Skin.Bg)) g.FillRectangle(b, 0, 0, Width, Z(122)); using (var b = new SolidBrush(Skin.Line)) g.FillRectangle(b, 0, Z(122), Width, Math.Max(1, Z(1)));
    g.DrawImage(pic, Z(40), Z(32), Z(60), Z(60)); using (var f = new Font("Segoe UI Semibold", 20)) TextRenderer.DrawText(g, S.L("Торренты", "Torrents"), f, new Point(Z(112), Z(30)), Skin.Text); TextRenderer.DrawText(g, S.L("Автор: ", "By ") + Info.Author, Font, new Point(Z(115), Z(68)), Skin.Dim);
    if (closeHot && !busy) using (var p = Skin.Round(X, Z(14))) using (var b = new SolidBrush(Skin.Bad)) g.FillPath(b, p);
    if (!busy) using (var n = new Pen(closeHot ? Color.White : Skin.Dim, 1.3f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { float x = X.X + X.Width / 2f, y = X.Y + X.Height / 2f, d = 4.5f * k; g.DrawLine(n, x - d, y - d, x + d, y + d); g.DrawLine(n, x + d, y - d, x - d, y + d); }
    if (busy) { float w = Z(440), h = Z(6); using (var p = Skin.Round(new RectangleF(Z(40), Z(260), w, h), h)) using (var b = new SolidBrush(Skin.Line)) g.FillPath(b, p); float q = (float)(w * shown); if (q > h) using (var p = Skin.Round(new RectangleF(Z(40), Z(260), q, h), h)) using (var b = new SolidBrush(Skin.Hot)) g.FillPath(b, p); }
    TextRenderer.DrawText(g, "© 2026 " + Info.Author, Font, new Rectangle(0, Height - Z(34), Width, Z(22)), Skin.Dim, TextFormatFlags.HorizontalCenter);
  }
  protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Skin.Frame(Handle); }
  protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ClassStyle |= 0x20000; p.Style |= 0x20000; return p; } }
  [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}
