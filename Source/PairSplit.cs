// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Two areas with a divider that can be seen, grabbed and pulled. Both sides follow while it moves.
sealed class JagoSplit : SplitContainer {
  internal Func<JagoSkin> Skin;
  internal Action Moved, Swap;             // Moved runs while pulling; Swap adds the button that trades sides
  internal Action Settled;
  internal bool Snaps = true;
  internal int Least = 260;
  bool hot, swapHot, pulling, snapped, swapDown; int grab;
  readonly ToolTip tip = new ToolTip();

  internal JagoSplit() {
    SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    IsSplitterFixed = true; // Windows' own divider only moves when it is let go; this one moves as it is pulled
    SplitterWidth = JagoLook.Px(16);
    TabStop = true; AccessibleName = "Divider"; AccessibleDescription = "Drag to resize both sides. Arrow keys move it. Double-click for equal space.";
    Panel1.Cursor = Panel2.Cursor = Cursors.Default;
  }
  bool Sideways { get { return Orientation == Orientation.Vertical; } }
  int Length { get { return Sideways ? Width : Height; } }
  int Room { get { return Math.Max(1, Length - SplitterWidth); } }
  internal double Ratio { get { return (double)SplitterDistance / Room; } set { Place((int)Math.Round(Room * value)); } }
  internal void Place(int distance) {
    int least = Math.Min(JagoLook.Px(Least), Room / 3), low = Math.Max(least, Panel1MinSize), high = Math.Min(Room - least, Room - Panel2MinSize);
    if (high < low) return;
    distance = Math.Max(low, Math.Min(high, distance));
    if (distance == SplitterDistance) return;
    SplitterDistance = distance; Invalidate(SplitterRectangle); Update();
    if (Moved != null) Moved();
  }
  // The handle sits in the middle, with the swap button just after it.
  Rectangle Along(int from, int size) { var r = SplitterRectangle; return Sideways ? new Rectangle(r.Left, r.Top + r.Height / 2 + from, r.Width, size) : new Rectangle(r.Left + r.Width / 2 + from, r.Top, size, r.Height); }
  internal Rectangle Handle1 { get { return Along(-JagoLook.Px(30), JagoLook.Px(60)); } }
  internal Rectangle SwapArea { get { return Swap == null ? Rectangle.Empty : Along(JagoLook.Px(38), JagoLook.Px(30)); } }

  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (pulling) {
      int at = (Sideways ? e.X : e.Y) - grab; snapped = false;
      if (Snaps && (ModifierKeys & Keys.Control) == 0) foreach (double stop in new[] { 1 / 3d, .5, 2 / 3d }) if (Math.Abs(at - Room * stop) < JagoLook.Px(11)) { at = (int)Math.Round(Room * stop); snapped = true; }
      Place(at); Invalidate(SplitterRectangle); return;
    }
    bool swap = SwapArea.Contains(e.Location), over = SplitterRectangle.Contains(e.Location);
    if (swap != swapHot || over != hot) { swapHot = swap; hot = over; Invalidate(SplitterRectangle); tip.SetToolTip(this, swap ? "Swap sides" : over ? "Drag to resize. Double-click for equal space." : null); }
    Cursor = swap ? Cursors.Hand : over ? Sideways ? Cursors.SizeWE : Cursors.SizeNS : Cursors.Default;
  }
  protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (!pulling) { hot = swapHot = false; Invalidate(SplitterRectangle); } }
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (e.Button != MouseButtons.Left || !SplitterRectangle.Contains(e.Location)) return;
    if (SwapArea.Contains(e.Location)) { swapDown = true; return; }
    if (e.Clicks == 2 && Snaps) { Ratio = .5; if (Settled != null) Settled(); return; }
    grab = (Sideways ? e.X : e.Y) - SplitterDistance; pulling = Capture = true; Invalidate(SplitterRectangle);
  }
  void Stop() { if (!pulling) return; pulling = snapped = false; Capture = false; Invalidate(SplitterRectangle); if (Settled != null) Settled(); }
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (swapDown) { swapDown = false; if (SwapArea.Contains(e.Location) && Swap != null) { BeginInvoke(Swap); } return; }
    Stop();
  }
  protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) Stop(); }
  protected override bool IsInputKey(Keys key) { switch (key & Keys.KeyCode) { case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down: return true; } return base.IsInputKey(key); }
  protected override void OnKeyDown(KeyEventArgs e) {
    int step = JagoLook.Px(e.Shift ? 80 : 20);
    if (e.KeyCode == (Sideways ? Keys.Left : Keys.Up)) { Place(SplitterDistance - step); e.Handled = true; }
    else if (e.KeyCode == (Sideways ? Keys.Right : Keys.Down)) { Place(SplitterDistance + step); e.Handled = true; }
    else if (e.KeyCode == Keys.Home && Snaps) { Ratio = .5; e.Handled = true; }
    if (e.Handled) { if (Settled != null) Settled(); return; }
    base.OnKeyDown(e);
  }
  protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(SplitterRectangle); }
  protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(SplitterRectangle); }
  protected override void OnPaintBackground(PaintEventArgs e) { }
  protected override void OnPaint(PaintEventArgs e) {
    var skin = Skin == null ? JagoSkin.For("Sketchbook") : Skin(); var g = e.Graphics; var r = SplitterRectangle;
    if (r.Width < 1 || r.Height < 1) return;
    Color band = pulling ? snapped ? skin.Go : skin.Pick : hot && !swapHot ? JagoLook.Mix(skin.Bar, skin.Pick, .55f) : skin.Bar;
    using (var fill = new SolidBrush(band)) g.FillRectangle(fill, r);
    // A fine edge on each side keeps the band visible beside dark and light studios alike.
    using (var edge = new Pen(JagoLook.Mix(band, skin.BarText, .32f))) if (Sideways) { g.DrawLine(edge, r.Left, r.Top, r.Left, r.Bottom); g.DrawLine(edge, r.Right - 1, r.Top, r.Right - 1, r.Bottom); } else { g.DrawLine(edge, r.Left, r.Top, r.Right, r.Top); g.DrawLine(edge, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1); }
    g.SmoothingMode = SmoothingMode.AntiAlias;
    var grip = Handle1; float inset = JagoLook.Px(3);
    var pill = new RectangleF(grip.Left + (Sideways ? inset : 0), grip.Top + (Sideways ? 0 : inset), grip.Width - (Sideways ? inset * 2 : 0), grip.Height - (Sideways ? 0 : inset * 2));
    Color plate = pulling ? skin.BarText : skin.Go, mark = skin.GoText;
    using (var path = JagoLook.Round(pill, JagoLook.Px(4))) using (var fill = new SolidBrush(plate)) g.FillPath(fill, path);
    float dot = JagoLook.Px(3);
    using (var fill = new SolidBrush(mark)) for (int i = -1; i <= 1; i++) { float x = pill.Left + pill.Width / 2 - dot / 2 + (Sideways ? 0 : i * dot * 2.6f), y = pill.Top + pill.Height / 2 - dot / 2 + (Sideways ? i * dot * 2.6f : 0); g.FillEllipse(fill, x, y, dot, dot); }
    if (Focused && !pulling) using (var pen = new Pen(skin.BarText, JagoLook.Px(1.5f))) using (var path = JagoLook.Round(RectangleF.Inflate(pill, JagoLook.Px(1), JagoLook.Px(1)), JagoLook.Px(5))) g.DrawPath(pen, path);
    if (Swap == null) return;
    var swap = SwapArea; using (var pen = new Pen(swapHot ? skin.Go : skin.BarText, JagoLook.Px(1.6f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
      // Two arrows, one each way across the divider.
      float cx = swap.Left + swap.Width / 2f, cy = swap.Top + swap.Height / 2f, half = JagoLook.Px(4), head = JagoLook.Px(2.4f), apart = JagoLook.Px(4);
      foreach (int way in new[] { 1, -1 }) { Func<float, float, PointF> at = (along, across) => Sideways ? new PointF(cx + along * way, cy + (across - apart) * way) : new PointF(cx + (across - apart) * way, cy + along * way); g.DrawLine(pen, at(-half, 0), at(half, 0)); g.DrawLines(pen, new[] { at(half - head, -head), at(half, 0), at(half - head, head) }); }
    }
  }
  protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
}

sealed partial class WorkspaceWindow {
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint which);
  double pairRatio = .5;
  readonly HashSet<WorkTab> resizing = new HashSet<WorkTab>(); System.Windows.Forms.Timer resizeTimer;

  JagoSplit NewPairSplit() {
    var split = new JagoSplit { Skin = () => skin, Dock = DockStyle.Fill, Orientation = pairVertical ? Orientation.Horizontal : Orientation.Vertical, Panel1MinSize = 100, Panel2MinSize = 100 };
    split.Moved = () => { pairRatio = split.Ratio; PairSizes(); };
    split.Swap = SwapPair;
    return split;
  }
  void PairSizes() {
    if (compare == null || pairSplit == null) return; var first = items.Find(x => x.panel == comparePanel); if (first == null) return;
    int left = (int)Math.Round(pairSplit.Ratio * 100);
    SetStatus(studios[first.studio] + " " + left + "%  ·  " + studios[compare.studio] + " " + (100 - left) + "%");
  }
  void SwapPair() { if (compare == null) return; var first = items.Find(x => x.panel == comparePanel); var second = compare; double keep = pairRatio; BeginPair(second, first, keep); }
  // A studio is another program's window inside this one. Moving it directly keeps it with the divider;
  // the written command follows once things are still, for a studio that was busy.
  void ResizeTab(WorkTab tab) {
    if (!tab.attached || tab.detached || tab.lastSize == tab.panel.Size || tab.panel.Width < 1 || tab.panel.Height < 1) return;
    tab.lastSize = tab.panel.Size;
    for (var child = GetWindow(tab.panel.Handle, 5); child != IntPtr.Zero; child = GetWindow(child, 2)) if (Control.FromHandle(child) == null) SetWindowPos(child, IntPtr.Zero, 0, 0, tab.panel.Width, tab.panel.Height, 0x4014);
    resizing.Add(tab);
    if (resizeTimer == null) { resizeTimer = new System.Windows.Forms.Timer { Interval = 180 }; resizeTimer.Tick += (a, b) => { resizeTimer.Stop(); foreach (var item in resizing.ToArray()) if (items.Contains(item) && item.attached && !item.detached && !item.panel.IsDisposed) Command(item, "resize", new Dictionary<string, object> { { "width", item.panel.Width }, { "height", item.panel.Height } }); resizing.Clear(); }; }
    resizeTimer.Stop(); resizeTimer.Start();
  }
}
