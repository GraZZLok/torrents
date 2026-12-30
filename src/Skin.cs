using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Runtime.InteropServices; using System.Windows.Forms;
// Общий вид окон программы и установщика.
// Цвета те же, что в app.css
static class Skin {
  public static bool Light; static Color H(int v) { return Color.FromArgb(255, v >> 16 & 255, v >> 8 & 255, v & 255); }
  static Color Pick(int dark, int light) { return H(Light ? light : dark); }
  public static Color Bg { get { return Pick(0x151211, 0xf6f3f0); } } public static Color Side { get { return Pick(0x1b1715, 0xeee9e4); } } public static Color Card { get { return Pick(0x211c1a, 0xffffff); } }
  public static Color Hover { get { return Pick(0x2a2421, 0xe2dad3); } } public static Color Line { get { return Pick(0x352d29, 0xddd4cc); } } public static Color Text { get { return Pick(0xf3ece5, 0x231c18); } } public static Color Dim { get { return Pick(0xa99c92, 0x6b5f56); } }
  public static Color Hot { get { return Pick(0xd8451b, 0xd9431a); } } public static Color Bad { get { return H(0xc5342d); } }
  public static Color Shade(Color c, bool on) { return on ? Color.FromArgb((c.R * 4 + 60) / 10, (c.G * 4 + 42) / 10, (c.B * 4 + 30) / 10) : c; } // как подложка под окнами в интерфейсе
  public static Icon AppIcon() { using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico")) return new Icon(s); } // со всеми размерами: мелкие нарисованы проще
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
  static void Attr(IntPtr h, int a, int v) { DwmSetWindowAttribute(h, a, ref v, 4); }
  public static void Frame(IntPtr h) { var c = Line; Attr(h, 20, Light ? 0 : 1); Attr(h, 33, 2); Attr(h, 34, c.R | c.G << 8 | c.B << 16); } // тёмная рамка, скруглённые углы, цвет обводки
  public static GraphicsPath Round(RectangleF r, float d) { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
}
// Полоса заголовка. Мышь она пропускает к окну, поэтому перетаскивание, двойной щелчок и раскладки Windows 11 остаются системными.
class Bar : Control {
  public int L, R, Hot, Down; public bool Dim, Active = true, Max; public float K = 1; public string Title = ""; Bitmap pic;
  public Bar(Icon ic, float k) { K = k; Height = (int)(36 * k); Dock = DockStyle.Top; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); int s = (int)(18 * k); using (var i = new Icon(ic, s, s)) pic = i.ToBitmap(); }
  protected override void WndProc(ref Message m) { if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; } base.WndProc(ref m); }
  public int BtnW { get { return (int)(46 * K); } }
  // 8 свернуть, 9 развернуть, 20 закрыть: коды Windows
  public int Button(Point p) { if (p.Y < 0 || p.Y >= Height || p.X >= Width) return 0; int n = (Width - 1 - p.X) / BtnW; return n == 0 ? 20 : n == 1 ? 9 : n == 2 ? 8 : 0; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.Clear(Skin.Shade(Skin.Bg, Dim));
    using (var b = new SolidBrush(Skin.Shade(Skin.Side, Dim))) { g.FillRectangle(b, 0, 0, L, Height); if (R > 0) g.FillRectangle(b, Width - R, 0, R, Height); }
    if (R > 0) using (var b = new SolidBrush(Skin.Shade(Skin.Line, Dim))) g.FillRectangle(b, Width - R, 0, Math.Max(1, (int)K), Height);
    g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; int s = (int)(18 * K), x0 = (int)(20 * K); g.DrawImage(pic, x0, (Height - s) / 2, s, s);
    if (L == 0 || L > 120 * K) TextRenderer.DrawText(g, Title, Font, new Rectangle(x0 + s + (int)(8 * K), 0, (int)(140 * K), Height), Skin.Shade(Active ? Skin.Text : Skin.Dim, Dim), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
    foreach (int c in new[] { 8, 9, 20 }) {
      int i = c == 20 ? 1 : c == 9 ? 2 : 3; var q = new Rectangle(Width - BtnW * i, 0, BtnW, Height); bool on = Hot == c;
      if (on) { var z = new RectangleF(q.X + 4 * K, 4 * K, q.Width - 8 * K, q.Height - 8 * K); using (var p = Skin.Round(z, 14 * K)) using (var b = new SolidBrush(c == 20 ? Skin.Bad : Skin.Hover)) g.FillPath(b, p); }
      using (var pen = new Pen(Skin.Shade(on ? (c == 20 ? Color.White : Skin.Text) : Skin.Dim, Dim && !on), 1.3f * K) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
        float x = q.X + q.Width / 2f, y = q.Height / 2f, d = 4.5f * K;
        if (c == 8) g.DrawLine(pen, x - d, y, x + d, y);
        else if (c == 20) { g.DrawLine(pen, x - d, y - d, x + d, y + d); g.DrawLine(pen, x + d, y - d, x - d, y + d); }
        else if (!Max) using (var p = Skin.Round(new RectangleF(x - d, y - d, 2 * d, 2 * d), 3.5f * K)) g.DrawPath(pen, p);
        else { float o = 2.5f * K, w = 2 * d - o; using (var p = Skin.Round(new RectangleF(x - d, y - d + o, w, w), 3 * K)) g.DrawPath(pen, p); g.DrawLines(pen, new[] { new PointF(x - d + o, y - d), new PointF(x + d, y - d), new PointF(x + d, y + d - o) }); }
      }
    }
  }
}
class Btn : Button {
  public bool Main_; bool over; public Btn() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
  protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.Clear(Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; float k = g.DpiX / 96f; var r = new RectangleF(2 * k, 2 * k, Width - 4 * k - 1, Height - 4 * k - 1);
    using (var p = Skin.Round(r, 20 * k)) { using (var b = new SolidBrush(Main_ ? (over ? ControlPaint.Light(Skin.Hot, .15f) : Skin.Hot) : over ? Skin.Hover : Skin.Card)) g.FillPath(b, p); if (!Main_) using (var n = new Pen(Skin.Line, k)) g.DrawPath(n, p); }
    if (Focused && ShowFocusCues) using (var p = Skin.Round(new RectangleF(.5f * k, .5f * k, Width - k - 1, Height - k - 1), 23 * k)) using (var n = new Pen(Color.FromArgb(255, 138, 98), k)) g.DrawPath(n, p);
    TextRenderer.DrawText(g, Text, Font, ClientRectangle, Main_ ? Color.White : Skin.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
  }
}
