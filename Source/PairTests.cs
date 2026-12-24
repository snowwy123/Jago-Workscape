// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

// Pulls the divider between two live studios with real mouse messages and measures how closely they follow.
sealed partial class WorkspaceWindow {
  [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr MouseMessage(IntPtr window, uint message, IntPtr word, IntPtr extra);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out PairRect rect);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
  struct PairRect { public int left, top, right, bottom; }
  Size StudioSize(WorkTab tab) { for (var child = GetWindow(tab.panel.Handle, 5); child != IntPtr.Zero; child = GetWindow(child, 2)) if (Control.FromHandle(child) == null) { PairRect r; GetWindowRect(child, out r); return new Size(r.right - r.left, r.bottom - r.top); } return Size.Empty; }
  void PairPicture(string name) { using (var picture = new Bitmap(Width, Height)) { using (var g = Graphics.FromImage(picture)) { var dc = g.GetHdc(); PrintWindow(Handle, dc, 2); g.ReleaseHdc(dc); } picture.Save(Path.Combine(root, name + ".png")); } }
  async Task PairTest() {
    var checks = new List<string>(); Action<string, bool> check = (name, ok) => { if (!ok) throw new Exception(name); checks.Add(name); };
    try {
      foreach (var studio in studios.Keys.ToArray()) { string built = SiblingExe(studio); if (built != null) ChooseStudio(studio, built); }
      foreach (string studio in new[] { "repeat", "dither" }) { var tab = Add(studio); for (int i = 0; i < 300 && !tab.attached; i++) { await Tick(); await Task.Delay(100); } if (!tab.attached) throw new Exception("Attach failed"); await Task.Delay(1200); }
      var one = items[0]; var two = items[1]; BeginPair(one, two); await SelectTab(); await Task.Delay(1500);
      Func<int, int, IntPtr> at = (x, y) => new IntPtr((y << 16) | (x & 0xffff));
      Action<uint, int, int> mouse = (message, x, y) => MouseMessage(pairSplit.Handle, message, new IntPtr(message == 0x202 ? 0 : 1), at(x, y));
      check("The divider is wide enough to grab", pairSplit.SplitterWidth >= JagoLook.Px(12));
      check("A new pair starts equal", Math.Abs(pairSplit.Ratio - .5) < .01);
      PairPicture("pair-rest");
      int mid = pairSplit.SplitterRectangle.Top + JagoLook.Px(90), start = pairSplit.SplitterDistance + pairSplit.SplitterWidth / 2;
      mouse(0x201, start, mid); var lag = new List<double>(); int apart = 0;
      for (int i = 1; i <= 40; i++) {
        mouse(0x200, start + i * 7, mid); var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 600 && (StudioSize(one) != one.panel.Size || StudioSize(two) != two.panel.Size)) await Task.Delay(1);
        if (StudioSize(one) != one.panel.Size || StudioSize(two) != two.panel.Size) apart++; lag.Add(clock.Elapsed.TotalMilliseconds);
      }
      check("Both studios resize while the divider is still held", apart == 0);
      PairPicture("pair-pulling"); lag.Sort(); double typical = lag[20], worst = lag[39];
      check("They keep up with the hand (" + typical.ToString("0") + " ms, slowest " + worst.ToString("0") + ")", typical < 60);
      int third = (int)Math.Round((pairSplit.Width - pairSplit.SplitterWidth) * 2 / 3d);
      mouse(0x200, third + pairSplit.SplitterWidth / 2 + 5, mid); check("It settles on two thirds when close", Math.Abs(pairSplit.SplitterDistance - third) <= 1);
      mouse(0x200, 5, mid); check("Neither side can be squeezed away", pairSplit.SplitterDistance >= 180); mouse(0x202, 5, mid);
      double kept = pairSplit.Ratio; mouse(0x200, 700, mid); check("Letting go lets go", Math.Abs(kept - pairSplit.Ratio) < .001);
      var swap = pairSplit.SwapArea; mouse(0x201, swap.Left + 5, swap.Top + 8); mouse(0x202, swap.Left + 5, swap.Top + 8); await Task.Delay(400);
      check("The arrows on the divider swap sides", comparePanel == two.panel && compare == one); check("Swapping keeps the divider where it was", Math.Abs(kept - pairSplit.Ratio) < .01);
      mouse(0x203, pairSplit.SplitterDistance + 5, mid); check("Double-click makes both sides equal", Math.Abs(pairSplit.Ratio - .5) < .01); mouse(0x202, pairSplit.SplitterDistance + 5, mid);
      pairSplit.Ratio = .6; pairVertical = true; BeginPair(two, one, pairRatio); await Task.Delay(500); check("Above and below keeps the same share", Math.Abs(pairSplit.Ratio - .6) < .01); PairPicture("pair-stacked");
      var saved = json.Deserialize<Dictionary<string, object>>(json.Serialize(SavedView())); EndCompare(); RestoreView(saved, 0); check("A saved arrangement returns", pairVertical && Math.Abs(pairSplit.Ratio - .6) < .01);
      Size wasForm = Size; Size = new Size(Width - 120, Height - 80); await Task.Delay(700); check("The share holds when the window changes size", Math.Abs(pairSplit.Ratio - .6) < .02 && StudioSize(one) == one.panel.Size && StudioSize(two) == two.panel.Size); Size = wasForm;
      Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = true, checks }));
    } catch (Exception e) { Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = false, error = e.ToString(), checks })); }
    foreach (var tab in items.ToArray()) await CloseChild(tab); allowClose = true; Close();
  }
}
