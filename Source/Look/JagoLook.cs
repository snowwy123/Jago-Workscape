// SPDX-License-Identifier: MIT
// The Jago look for native windows: the same colours, lettering and studio plates as look.css.
// Shared by Workscape and Companion. Edit the copy in Jago-Suite/Suite/Look, then run sync.cjs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class JagoSkin {
  internal string Name;
  internal Color Panel, Well, Text, Quiet, Rule, Fill, Bar, BarText, Go, GoText, Pick, Craft;
  internal bool Dark { get { return Panel.GetBrightness() < .5f; } }
  static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
  static JagoSkin Make(string name, string panel, string well, string text, string quiet, string rule, string fill, string bar, string go, string pick, string craft) {
    return new JagoSkin { Name = name, Panel = C(panel), Well = C(well), Text = C(text), Quiet = C(quiet), Rule = C(rule), Fill = C(fill), Bar = C(bar), BarText = Color.White, Go = C(go), GoText = C("#14252b"), Pick = C(pick), Craft = C(craft) };
  }
  // For windows that carry five colours: well, panel, text, quiet text and accent.
  internal static JagoSkin From(Color[] p) { return new JagoSkin { Name = "", Well = p[0] == p[1] ? JagoLook.Mix(p[1], p[2], .08f) : p[0], Panel = p[1], Text = p[2], Quiet = p[3], Pick = p[4], Rule = JagoLook.Mix(p[1], p[2], .16f), Fill = JagoLook.Mix(p[1], p[4], .3f), Bar = p[1], BarText = p[2], Go = C("#f2b12c"), GoText = C("#14252b"), Craft = p[4] }; }
  // Values match look.css. The bar is ink, the logo's outline colour, unless the appearance has its own.
  internal static JagoSkin For(string name) {
    switch ((name ?? "").ToLowerInvariant()) {
      case "charcoal": return Make("Charcoal", "#17282e", "#22373e", "#f3f0e6", "#a9babd", "#30474f", "#12635f", "#0c181c", "#f2b12c", "#f2b12c", "#ffd36b");
      case "paper": return Make("Paper", "#fffaf0", "#f3ead8", "#33261c", "#6b5a49", "#e2d5bd", "#f4d3a8", "#a34c1f", "#f2b12c", "#a34c1f", "#ffd36b");
      case "plum": return Make("Plum", "#261c2c", "#35283d", "#f3eaf5", "#c3b0ca", "#493853", "#6a3a6b", "#5b2a55", "#ffb45e", "#ffb45e", "#ff9f78");
      case "candy": return Make("Candy", "#fff7fb", "#f8e6f0", "#45203a", "#7b5570", "#ecd0e0", "#f9c3da", "#c23a7c", "#ffd36b", "#c23a7c", "#ffd36b");
      case "forest": return Make("Forest", "#1d3029", "#2a4339", "#f2ebd2", "#b4c7b8", "#3c584b", "#4b6d3c", "#101d18", "#f2b12c", "#f2b12c", "#ffd36b");
      case "blueprint": return Make("Blueprint", "#1b3348", "#28455e", "#e4f1f6", "#a9c4d3", "#3a5a74", "#2f6f92", "#0f2030", "#f2b12c", "#91d9f4", "#91d9f4");
      default: return Make("Sketchbook", "#ffffff", "#eef1ef", "#14252b", "#52646a", "#d5dcda", "#bfe3df", "#14252b", "#f2b12c", "#007f7a", "#ffd36b");
    }
  }
}

// Each studio's bar colour and two-colour lettering, as in its own window.
sealed class JagoPlate {
  internal Color Bar, Top, Craft, Text;
  static JagoPlate Make(string bar, string craft) { return new JagoPlate { Bar = ColorTranslator.FromHtml(bar), Top = Color.White, Craft = ColorTranslator.FromHtml(craft), Text = Color.White }; }
  internal static JagoPlate For(string studio) {
    switch (studio) {
      case "wobble": return Make("#b5452c", "#ffd9a0");
      case "dither": { var p = Make("#f2b12c", "#00645f"); p.Top = p.Text = ColorTranslator.FromHtml("#14252b"); return p; }
      case "repeat": return Make("#007f7a", "#ffd36b");
      case "worldbuilding": return Make("#2c5a41", "#f4cf5f");
      case "material": return Make("#64402a", "#f0c074");
      case "music": return Make("#2b3a78", "#ff9f86");
      case "library": return Make("#2f5a86", "#ffcf70");
      case "pulse": return Make("#3b2a63", "#ffd36b");
      case "workshop": return Make("#3b444d", "#f7a63b");
      default: return Make("#6b2f4a", "#ffc4a3");
    }
  }
}

static class JagoLook {
  static readonly PrivateFontCollection fonts = new PrivateFontCollection();
  static IntPtr fontMemory;
  internal static readonly float Scale = ReadScale();
  static float ReadScale() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
  internal static int Px(float value) { return (int)Math.Round(value * Scale); }

  internal static FontFamily Sign {
    get {
      if (fonts.Families.Length == 0)
        using (var stream = typeof(JagoLook).Assembly.GetManifestResourceStream("Jago.Font.Bowlby")) {
          if (stream == null) return FontFamily.GenericSansSerif;
          var bytes = new byte[stream.Length];
          int at = 0, read;
          while (at < bytes.Length && (read = stream.Read(bytes, at, bytes.Length - at)) > 0) at += read;
          fontMemory = Marshal.AllocCoTaskMem(bytes.Length); // GDI+ reads it for as long as the app runs
          Marshal.Copy(bytes, 0, fontMemory, bytes.Length);
          fonts.AddMemoryFont(fontMemory, bytes.Length);
        }
      return fonts.Families[0];
    }
  }

  // Lettering in two colours: `craft` fills the lower part of the letters. Returns its width.
  internal static float Letters(Graphics g, string text, float height, PointF at, Color top, Color craft, bool draw = true) {
    using (var path = new GraphicsPath()) {
      path.AddString(text, Sign, 0, height, PointF.Empty, StringFormat.GenericTypographic);
      var box = path.GetBounds();
      if (!draw) return box.Width;
      using (var place = new Matrix()) { place.Translate(at.X - box.X, at.Y - box.Y); path.Transform(place); }
      var old = g.SmoothingMode;
      g.SmoothingMode = SmoothingMode.AntiAlias;
      using (var brush = new SolidBrush(top)) g.FillPath(brush, path);
      if (craft != top) {
        var clip = g.Clip;
        g.IntersectClip(new RectangleF(at.X - 2, at.Y + height * .4f, box.Width + 4, height));
        using (var brush = new SolidBrush(craft)) g.FillPath(brush, path);
        g.Clip = clip;
      }
      g.SmoothingMode = old;
      return box.Width;
    }
  }

  internal static GraphicsPath Round(RectangleF r, float radius) {
    float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
    var p = new GraphicsPath();
    p.AddArc(r.X, r.Y, d, d, 180, 90);
    p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
    p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure();
    return p;
  }

  internal static Color Mix(Color a, Color b, float amount) {
    return Color.FromArgb((int)(a.R + (b.R - a.R) * amount), (int)(a.G + (b.G - a.G) * amount), (int)(a.B + (b.B - a.B) * amount));
  }

  // A small drawing of what each studio does, in a 100 by 100 box.
  internal static void Motif(Graphics g, string studio, RectangleF box, Color ink) {
    var state = g.Save();
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.TranslateTransform(box.X, box.Y);
    g.ScaleTransform(box.Width / 100, box.Height / 100);
    using (var pen = new Pen(ink, 7) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
    using (var fill = new SolidBrush(ink)) {
      switch (studio) {
        case "wobble":
          for (int i = 0; i < 4; i++) {
            var points = new List<PointF>();
            for (int x = 0; x <= 100; x += 10) points.Add(new PointF(x, 17 + i * 22 + (float)Math.Sin(x * .075 + i * 1.1) * 9));
            g.DrawCurve(pen, points.ToArray());
          }
          break;
        case "dither":
          for (int y = 0; y < 6; y++) for (int x = 0; x < 6; x++) { float s = 2 + (x + y) * 1.35f; g.FillRectangle(fill, 8 + x * 17 - s / 2, 8 + y * 17 - s / 2, s, s); }
          break;
        case "repeat":
          for (int y = 0; y < 3; y++) for (int x = 0; x < 3; x++) g.FillPie(fill, 2 + x * 33, 2 + y * 33, 30, 30, (x + y) % 2 * 180, 180);
          break;
        case "worldbuilding":
          for (int i = 0; i < 4; i++) g.DrawClosedCurve(pen, new[] { new PointF(4 + i * 12, 54), new PointF(24 + i * 8, 14 + i * 11), new PointF(66 - i * 3, 8 + i * 12), new PointF(97 - i * 11, 44), new PointF(76 - i * 7, 92 - i * 10), new PointF(28 + i * 6, 88 - i * 9) });
          break;
        case "material":
          for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) if ((x + y) % 2 == 0) g.FillRectangle(fill, x * 25 + 2, y * 25 + 7, 21, 11); else g.FillRectangle(fill, x * 25 + 7, y * 25 + 2, 11, 21);
          break;
        case "music":
          var bars = new[] { 34, 62, 92, 50, 76, 28 };
          for (int i = 0; i < bars.Length; i++) g.FillRectangle(fill, 3 + i * 17, 98 - bars[i], 10, bars[i]);
          break;
        case "library":
          g.FillRectangle(fill, 3, 4, 42, 54); g.FillRectangle(fill, 3, 65, 42, 31); g.FillRectangle(fill, 53, 4, 44, 27); g.FillRectangle(fill, 53, 38, 44, 58);
          break;
        case "pulse":
          g.DrawLines(pen, new[] { new PointF(2, 55), new PointF(24, 55), new PointF(36, 16), new PointF(52, 92), new PointF(65, 38), new PointF(73, 55), new PointF(98, 55) });
          break;
        case "workshop":
          g.DrawPolygon(pen, new[] { new PointF(50, 5), new PointF(92, 28), new PointF(92, 73), new PointF(50, 96), new PointF(8, 73), new PointF(8, 28) });
          g.DrawLines(pen, new[] { new PointF(8, 28), new PointF(50, 51), new PointF(92, 28) }); g.DrawLine(pen, 50, 51, 50, 96);
          break;
        default:
          g.DrawLines(pen, new[] { new PointF(6, 20), new PointF(15, 30), new PointF(32, 9) }); g.DrawLine(pen, 47, 20, 95, 20);
          g.DrawLines(pen, new[] { new PointF(6, 53), new PointF(15, 63), new PointF(32, 42) }); g.DrawLine(pen, 47, 53, 95, 53);
          g.DrawLine(pen, 6, 86, 70, 86);
          break;
      }
    }
    g.Restore(state);
  }

  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
  [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
  // Windows 11 can colour the title bar. Older versions ignore this.
  internal static void TitleBar(Form form, Color back, Color text) {
    Action set = () => { try { int dark = back.GetBrightness() < .5f ? 1 : 0, b = ColorTranslator.ToWin32(back), t = ColorTranslator.ToWin32(text); DwmSetWindowAttribute(form.Handle, 20, ref dark, 4); DwmSetWindowAttribute(form.Handle, 35, ref b, 4); DwmSetWindowAttribute(form.Handle, 36, ref t, 4); } catch { } };
    if (form.IsHandleCreated) set(); else form.HandleCreated += (s, e) => set();
  }
  // Windows draws text field borders in its own grey or white. This repaints them in the theme's colour.
  static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, JagoFrame> frames = new System.Runtime.CompilerServices.ConditionalWeakTable<Control, JagoFrame>();
  internal static void Frame(TextBoxBase field, Color rule) { if (field.BorderStyle == BorderStyle.None) return; field.BorderStyle = BorderStyle.FixedSingle; frames.GetValue(field, c => new JagoFrame(c)).Colour(rule); }
  internal static void Hint(TextBoxBase field, string text) { frames.GetValue(field, c => new JagoFrame(c)).Hint = text; field.AccessibleDescription = text; field.TextChanged += (s, e) => { if (field.TextLength < 2) field.Invalidate(); }; field.Invalidate(); }
  internal static void Frame(ListBox list, Color rule) { if (list.BorderStyle == BorderStyle.None) return; list.BorderStyle = BorderStyle.FixedSingle; frames.GetValue(list, c => new JagoFrame(c)).Colour(rule); }
  internal static void ScrollBars(Control control, bool dark) { try { SetWindowTheme(control.Handle, dark ? "DarkMode_Explorer" : "Explorer", null); } catch { } }
}

sealed class JagoFrame : NativeWindow {
  [DllImport("user32.dll")] static extern IntPtr GetWindowDC(IntPtr window);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
  readonly Control field; Color rule; internal string Hint;
  internal JagoFrame(Control control) { field = control; if (control.IsHandleCreated) AssignHandle(control.Handle); control.HandleCreated += (s, e) => AssignHandle(field.Handle); control.HandleDestroyed += (s, e) => ReleaseHandle(); }
  internal void Colour(Color value) { rule = value; if (field.IsHandleCreated) Draw(); }
  void Draw() { var dc = GetWindowDC(Handle); if (dc == IntPtr.Zero) return; try { using (var g = Graphics.FromHdc(dc)) using (var pen = new Pen(field.Focused && field is TextBoxBase ? field.ForeColor : rule)) g.DrawRectangle(pen, 0, 0, field.Width - 1, field.Height - 1); } finally { ReleaseDC(Handle, dc); } }
  // Windows draws its own hints in a grey that disappears on dark looks.
  void DrawHint() { if (String.IsNullOrEmpty(Hint) || field.Text != "") return; using (var g = Graphics.FromHwnd(Handle)) TextRenderer.DrawText(g, Hint, field.Font, new Rectangle(1, 0, field.ClientSize.Width - 2, field.ClientSize.Height), JagoLook.Mix(field.ForeColor, field.BackColor, .38f), field.BackColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | (((TextBoxBase)field).Multiline ? 0 : TextFormatFlags.VerticalCenter)); }
  // 0xF paint, 0x85 border paint, 7 and 8 focus in and out
  protected override void WndProc(ref Message m) { base.WndProc(ref m); if (m.Msg == 0xF || m.Msg == 0x85 || m.Msg == 7 || m.Msg == 8) Draw(); if (m.Msg == 0xF) DrawHint(); }
}

// A tick box in the look's own colours. Accent fills it once ticked.
class JagoCheck : CheckBox {
  internal Color Accent = Color.Empty, Rule = Color.Empty;
  bool over;
  internal JagoCheck() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); UseMnemonic = false; Cursor = Cursors.Hand; }
  static int Side { get { return JagoLook.Px(17); } }
  static int Gap { get { return JagoLook.Px(9); } }
  public override Size GetPreferredSize(Size offered) {
    int room = MaximumSize.Width > 0 ? MaximumSize.Width - Side - Gap : 0;
    var text = TextRenderer.MeasureText(Text, Font, new Size(room > 0 ? room : int.MaxValue, 0), TextFormatFlags.NoPrefix | (room > 0 ? TextFormatFlags.WordBreak : 0));
    return new Size(Side + Gap + text.Width + JagoLook.Px(2), Math.Max(Side, text.Height) + JagoLook.Px(6));
  }
  protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
  internal static void Box(Graphics g, RectangleF box, bool ticked, Color accent, Color rule, Color back) {
    var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
    using (var path = JagoLook.Round(box, box.Width * .28f)) {
      if (ticked) using (var b = new SolidBrush(accent)) g.FillPath(b, path);
      using (var p = new Pen(ticked ? accent : rule, 1.5f * JagoLook.Scale)) g.DrawPath(p, path);
    }
    if (ticked) {
      float x = box.X + box.Width / 2, y = box.Y + box.Height / 2, u = box.Width * .27f;
      using (var p = new Pen(accent.GetBrightness() > .5f ? Color.FromArgb(20, 37, 43) : Color.White, 2.2f * JagoLook.Scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, new[] { new PointF(x - u, y), new PointF(x - u * .25f, y + u * .75f), new PointF(x + u, y - u * .8f) });
    }
    g.SmoothingMode = old;
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.Clear(BackColor);
    var ink = Enabled ? ForeColor : JagoLook.Mix(ForeColor, BackColor, .5f);
    var accent = Accent.IsEmpty ? ink : Accent;
    float side = Side - 3, top = (Height - side) / 2f;
    Box(g, new RectangleF(1.5f, top, side, side), Checked, Enabled ? accent : JagoLook.Mix(accent, BackColor, .5f), over ? ink : JagoLook.Mix(BackColor, ink, .5f), BackColor);
    var area = new Rectangle(Side + Gap - JagoLook.Px(3), 0, Width - Side - Gap + JagoLook.Px(3), Height);
    TextRenderer.DrawText(g, Text, Font, area, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
    if (Focused && ShowFocusCues) using (var p = new Pen(JagoLook.Mix(BackColor, ink, .45f))) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
  }
}

// Lists drawn with room around each line and the look's own highlight instead of Windows blue.
sealed class ThemeList:ListBox {
 internal Color Chosen=Color.Empty;
 internal ThemeList(){DrawMode=DrawMode.OwnerDrawFixed;IntegralHeight=false;BorderStyle=BorderStyle.FixedSingle;ItemHeight=JagoLook.Px(30);}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);ItemHeight=Math.Max(JagoLook.Px(30),Font.Height+JagoLook.Px(10));}
 protected override void OnDrawItem(DrawItemEventArgs e){if(e.Index<0||e.Index>=Items.Count)return;using(var b=new SolidBrush(BackColor))e.Graphics.FillRectangle(b,e.Bounds);if((e.State&DrawItemState.Selected)!=0){e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var path=JagoLook.Round(new RectangleF(e.Bounds.X+3,e.Bounds.Y+1,e.Bounds.Width-7,e.Bounds.Height-3),7*JagoLook.Scale))using(var b=new SolidBrush(Chosen.IsEmpty?ControlPaint.Light(BackColor,.12f):Chosen))e.Graphics.FillPath(b,path);}TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,new Rectangle(e.Bounds.X+JagoLook.Px(9),e.Bounds.Y,e.Bounds.Width-JagoLook.Px(16),e.Bounds.Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);}
}

class ThemeComboBox:ComboBox {
 internal Color Rule=Color.Empty;
 internal ThemeComboBox(){FlatStyle=FlatStyle.Flat;DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=25;IntegralHeight=false;MaxDropDownItems=12;}
 protected override void WndProc(ref Message m){base.WndProc(ref m);if((m.Msg==0xF||m.Msg==0x85||m.Msg==0x317||m.Msg==0x318)&&IsHandleCreated)try{using(var g=(m.Msg==0x317||m.Msg==0x318)&&m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):Graphics.FromHwnd(Handle)){var rect=new Rectangle(ClientSize.Width-22,1,21,ClientSize.Height-2);using(var b=new SolidBrush(BackColor))g.FillRectangle(b,rect);if(!Rule.IsEmpty)using(var p=new Pen(Focused?ForeColor:Rule))g.DrawRectangle(p,0,0,Width-1,Height-1);using(var b=new SolidBrush(ForeColor)){int x=rect.X+10,y=rect.Y+rect.Height/2;g.FillPolygon(b,new[]{new Point(x-4,y-2),new Point(x+4,y-2),new Point(x,y+2)});}}}catch{}}
 protected override void OnDrawItem(DrawItemEventArgs e){if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;Color fill=selected?ControlPaint.Light(BackColor,.12f):BackColor;using(var b=new SolidBrush(fill))e.Graphics.FillRectangle(b,e.Bounds);TextRenderer.DrawText(e.Graphics,Convert.ToString(Items[e.Index]),Font,new Rectangle(e.Bounds.X+7,e.Bounds.Y+3,e.Bounds.Width-14,e.Bounds.Height-4),ForeColor,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter);}
}

// A flat rounded button. Its colours are the usual BackColor and ForeColor.
class JagoButton : Button {
  bool over, down;
  internal JagoButton() { FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
  public override Size GetPreferredSize(Size offered) { var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix); return new Size(Math.Max(text.Width + JagoLook.Px(28), MinimumSize.Width), Math.Max(text.Height + JagoLook.Px(16), MinimumSize.Height)); }
  protected bool Lit { get { return over || down; } }
  protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); }
  protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
  protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
  protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
  protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
  protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
  protected GraphicsPath Plate(Graphics g, Color fill, float radius) {
    g.Clear(Parent == null ? BackColor : Parent.BackColor);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    var path = JagoLook.Round(new RectangleF(1, 1, Width - 3, Height - 3), radius * JagoLook.Scale);
    using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
    return path;
  }
  protected void Ring(Graphics g, GraphicsPath path) { if (Focused && ShowFocusCues) using (var pen = new Pen(ForeColor, 2 * JagoLook.Scale)) g.DrawPath(pen, path); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    using (var path = Plate(g, Lit ? JagoLook.Mix(BackColor, ForeColor, .1f) : BackColor, 9)) Ring(g, path);
    var ink = Enabled ? ForeColor : JagoLook.Mix(ForeColor, BackColor, .5f);
    var area = new Rectangle(Padding.Left, 0, Width - Padding.Horizontal, Height);
    if (Image != null) {
      int size = TextRenderer.MeasureText(Text, Font).Height, gap = JagoLook.Px(6), top = (Height - Image.Height - gap - size) / 2;
      g.DrawImage(Image, (Width - Image.Width) / 2, top, Image.Width, Image.Height);
      TextRenderer.DrawText(g, Text, Font, new Rectangle(0, top + Image.Height + gap, Width, size + 2), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
      return;
    }
    TextRenderer.DrawText(g, Text, Font, area, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
  }
}

// A studio in its own colours: its name in lettering, what it is for, and a drawing of it.
sealed class JagoStudioButton : JagoButton {
  readonly string[] studio, title;
  // One studio fills the plate. Two split it, for a working pair.
  internal JagoStudioButton(string[] studios, string[] names, string about) { studio = studios; title = names; Text = about; AccessibleName = String.Join(" and ", names) + ". " + about; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var first = JagoPlate.For(studio[0]);
    float z = JagoLook.Scale, pad = 16 * z;
    bool pair = studio.Length > 1;
    using (var path = Plate(g, Tone(first.Bar), 14)) {
      g.SetClip(path);
      for (int i = 0; i < studio.Length; i++) {
        var plate = JagoPlate.For(studio[i]);
        var part = new RectangleF(Width * i / (float)studio.Length, 0, Width / (float)studio.Length, Height);
        if (i > 0) using (var brush = new SolidBrush(Tone(plate.Bar))) g.FillRectangle(brush, part);
        float art = Math.Min(part.Height * .55f, part.Width * .4f);
        if (!pair || i > 0) JagoLook.Motif(g, studio[i], new RectangleF(part.Right - art - pad * .8f, part.Bottom - art - pad * .8f, art, art), Color.FromArgb(Lit ? 150 : 92, plate.Craft));
        float size = (pair ? 17 : 24) * z, room = part.Width - pad * 1.7f, wide = JagoLook.Letters(g, title[i], size, PointF.Empty, plate.Top, plate.Craft, false);
        if (wide > room) size *= room / wide;
        JagoLook.Letters(g, title[i], size, new PointF(part.X + pad, pad + 2 * z), plate.Top, plate.Craft);
      }
      g.ResetClip();
      if (Focused && ShowFocusCues) using (var pen = new Pen(first.Text, 3 * z)) g.DrawPath(pen, path);
    }
    using (var font = new Font("Segoe UI Semibold", 10)) {
      var flags = TextFormatFlags.WordBreak | TextFormatFlags.Bottom | TextFormatFlags.NoPrefix;
      int width = pair ? (int)(Width / 2 - pad) : (int)(Width * .62f - pad);
      int need = TextRenderer.MeasureText(Text, font, new Size(width, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
      TextRenderer.DrawText(g, Text, font, new Rectangle((int)pad - 3, Height - (int)(pad * .8f) - need, width, need), first.Text, flags);
    }
  }
  Color Tone(Color c) { return Lit ? JagoLook.Mix(c, Color.White, .1f) : c; }
}

// Flat bars and menus. Mark a bar button's Tag "go" for the one amber next step.
sealed class JagoRenderer : ToolStripProfessionalRenderer {
  readonly JagoSkin skin;
  internal JagoRenderer(JagoSkin skin) : base(new Table(skin)) { this.skin = skin; RoundedEdges = false; }
  sealed class Table : ProfessionalColorTable {
    readonly JagoSkin s;
    internal Table(JagoSkin skin) { s = skin; UseSystemColors = false; }
    public override Color ToolStripDropDownBackground { get { return s.Panel; } }
    public override Color MenuBorder { get { return s.Rule; } }
    public override Color MenuItemBorder { get { return s.Well; } }
    public override Color MenuItemSelected { get { return s.Well; } }
    public override Color ImageMarginGradientBegin { get { return s.Panel; } }
    public override Color ImageMarginGradientMiddle { get { return s.Panel; } }
    public override Color ImageMarginGradientEnd { get { return s.Panel; } }
    public override Color SeparatorDark { get { return s.Rule; } }
    public override Color SeparatorLight { get { return s.Panel; } }
  }
  bool Flat { get { return skin.Bar == skin.Panel; } } // a strip inside a panel rather than a coloured bar
  static bool Menu(ToolStripItem item) { return item.Owner is ToolStripDropDown && !(item.Owner is ToolStripOverflow); }
  protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(e.ToolStrip is ToolStripDropDown && !(e.ToolStrip is ToolStripOverflow) ? skin.Panel : skin.Bar)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { if (e.ToolStrip is ToolStripDropDown) using (var p = new Pen(skin.Rule)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
    using (var b = new SolidBrush(skin.Panel)) e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
    if (e.Item.Selected && e.Item.Enabled) Plate(e.Graphics, new RectangleF(4, 1, e.Item.Width - 8, e.Item.Height - 2), skin.Well);
  }
  static void Plate(Graphics g, RectangleF r, Color c) { var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; using (var path = JagoLook.Round(r, 7 * JagoLook.Scale)) using (var b = new SolidBrush(c)) g.FillPath(b, path); g.SmoothingMode = old; }
  void Face(ToolStripItemRenderEventArgs e, bool chosen) {
    var r = new RectangleF(1, 1, e.Item.Width - 3, e.Item.Height - 3);
    bool lit = e.Item.Selected || e.Item.Pressed;
    if (Convert.ToString(e.Item.Tag) == "go") Plate(e.Graphics, r, lit ? JagoLook.Mix(skin.Go, Color.White, .2f) : skin.Go);
    else if (chosen) Plate(e.Graphics, r, Flat ? skin.Text : skin.Panel);
    else if (lit && e.Item.Enabled) Plate(e.Graphics, r, Flat ? skin.Well : JagoLook.Mix(skin.Bar, Color.White, .16f));
  }
  protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e) { var b = e.Item as ToolStripButton; Face(e, b != null && b.Checked); }
  protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e) { Face(e, false); }
  protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e) { Face(e, false); }
  protected override void OnRenderOverflowButtonBackground(ToolStripItemRenderEventArgs e) { Face(e, false); base.DrawArrow(new ToolStripArrowRenderEventArgs(e.Graphics, e.Item, new Rectangle(0, 0, e.Item.Width, e.Item.Height), skin.BarText, ArrowDirection.Down)); }
  Color Ink(ToolStripItem item) {
    if (Menu(item)) return item.Enabled ? skin.Text : skin.Quiet;
    if (Convert.ToString(item.Tag) == "go") return skin.GoText;
    var b = item as ToolStripButton;
    var ink = b != null && b.Checked ? Flat ? skin.Panel : skin.Text : skin.BarText;
    return item.Enabled ? ink : JagoLook.Mix(ink, skin.Bar, .55f);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, Ink(e.Item), e.TextFormat); }
  protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Ink(e.Item); base.OnRenderArrow(e); }
  protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
    var r = e.ImageRectangle;
    float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, u = 5 * JagoLook.Scale;
    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
    using (var pen = new Pen(skin.Pick, 2.4f * JagoLook.Scale)) e.Graphics.DrawLines(pen, new[] { new PointF(x - u, y), new PointF(x - u * .25f, y + u * .75f), new PointF(x + u, y - u * .8f) });
  }
}
