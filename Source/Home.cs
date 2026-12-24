// SPDX-License-Identifier: MIT
// The bar, the Home page and the appearance of Workscape. Shared colours, lettering and buttons are in Look/JagoLook.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

sealed partial class WorkspaceWindow {
  static readonly string[] Appearances = { "Sketchbook", "Charcoal", "Paper", "Plum", "Candy", "Forest", "Blueprint" };
  JagoSkin skin = JagoSkin.For("Sketchbook");
  readonly ToolStripDropDownButton appearanceMenu = new ToolStripDropDownButton("Appearance");

  ToolStripItem BarItem(ToolStripItem item, bool right = false) {
    item.Padding = new Padding(JagoLook.Px(7), JagoLook.Px(5), JagoLook.Px(7), JagoLook.Px(5));
    item.Margin = new Padding(1, JagoLook.Px(10), 1, JagoLook.Px(10));
    if (right) item.Alignment = ToolStripItemAlignment.Right;
    bar.Items.Add(item);
    return item;
  }
  ToolStripButton BarButton(string text, string tip, Action action, bool right = false) {
    var b = new ToolStripButton(text) { DisplayStyle = ToolStripItemDisplayStyle.Text, ToolTipText = tip };
    b.Click += (s, e) => action();
    return (ToolStripButton)BarItem(b, right);
  }

  void SetupBar() {
    bar.AutoSize = false;
    bar.Height = JagoLook.Px(56);
    bar.Padding = new Padding(JagoLook.Px(10), 0, JagoLook.Px(10), 0);
    bar.Font = new Font("Segoe UI Semibold", 10);
    var name = new ToolStripButton("Workscape") { AutoSize = false, DisplayStyle = ToolStripItemDisplayStyle.None, ToolTipText = "Home · Ctrl T", AccessibleName = "Workscape Home", Margin = new Padding(0, 0, JagoLook.Px(8), 0) };
    name.Paint += (s, e) => JagoLook.Letters(e.Graphics, "Workscape", JagoLook.Px(25), new PointF(JagoLook.Px(8), (name.Height - JagoLook.Px(20)) / 2f), Color.White, skin.Craft);
    using (var g = CreateGraphics()) name.Size = new Size((int)JagoLook.Letters(g, "Workscape", JagoLook.Px(25), PointF.Empty, Color.White, Color.White, false) + JagoLook.Px(18), JagoLook.Px(44));
    name.Click += (s, e) => tabs.SelectedTab = home;
    bar.Items.Add(name);

    var add = new ToolStripDropDownButton("+ Studio");
    add.DropDown.ImageScalingSize = new Size(JagoLook.Px(20), JagoLook.Px(20));
    foreach (var s in studios) { string key = s.Key; add.DropDownItems.Add(s.Value, StudioDot(key), (a, b) => Add(key)); }
    add.DropDownItems.Add("3D Workshop · separate window", StudioDot("workshop"), (a, b) => LaunchWorkshop());
    add.DropDownItems.Add(new ToolStripSeparator());
    add.DropDownItems.Add("Manage studios…", null, (a, b) => ManageStudios());
    BarItem(add);
    BarButton("Open…", "Open a workspace or a studio project", async () => await ChooseOpen());

    // Items on the right are added from the edge inwards.
    BarButton("Save", "Save every tab together as one workspace · Ctrl Alt S", async () => await Save(), true).Tag = "go";
    BarButton("?", "Guide, shortcuts and rights", ShowGuide, true).AccessibleName = "Guide";
    foreach (string option in Appearances) { string chosen = option; appearanceMenu.DropDownItems.Add(option, SkinDot(JagoSkin.For(option)), (a, b) => ApplyAppearance(chosen, true)); }
    var matching = new ToolStripMenuItem("Match studios to Workscape") { CheckOnClick = true, Checked = matchStudioThemes };
    matching.CheckedChanged += (a, b) => { matchStudioThemes = matching.Checked; File.WriteAllText(Path.Combine(root, "match-themes.txt"), matchStudioThemes.ToString()); if (matchStudioThemes) MatchStudios(); };
    appearanceMenu.DropDownItems.Add(new ToolStripSeparator());
    appearanceMenu.DropDownItems.Add(matching);
    BarItem(appearanceMenu, true);
    SetupCompanionMenu();
    BarItem(detachedMenu, true);
    detachedMenu.DropDownOpening += (a, b) => RefreshDetachedMenu();
    pairMenu = new ToolStripDropDownButton("Pair");
    pairMenu.DropDownOpening += (a, b) => PairChoices();
    BarItem(pairMenu, true);
    compareButton = BarButton("Side by side", "Show two studios together", Compare, true);
  }

  // Tab commands sit above the list of detached and standalone windows.
  void AddTabCommands() {
    var tab = Current();
    var detach = new ToolStripMenuItem("Detach this tab into its own window") { Enabled = tab != null && tab.attached };
    detach.Click += async (s, e) => await Detach();
    var close = new ToolStripMenuItem("Close this tab") { Enabled = tab != null, ShortcutKeyDisplayString = "Ctrl W" };
    close.Click += async (s, e) => await CloseTab();
    var all = new ToolStripMenuItem("Close all tabs…") { Enabled = items.Count > 0 };
    all.Click += async (s, e) => await CloseAllTabs();
    int at = 0;
    foreach (ToolStripItem item in new ToolStripItem[] { detach, close, all, new ToolStripSeparator() }) detachedMenu.DropDownItems.Insert(at++, item);
  }

  static Bitmap Dot(Action<Graphics> draw) {
    var image = new Bitmap(16, 16);
    using (var g = Graphics.FromImage(image)) { g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; draw(g); }
    return image;
  }
  static Bitmap StudioDot(string studio) {
    using (var stream = typeof(WorkspaceWindow).Assembly.GetManifestResourceStream("Jago.Icon." + studio + ".png")) {
      if (stream == null) return null;
      int size = JagoLook.Px(20);
      using (var image = Image.FromStream(stream)) { var small = new Bitmap(size, size); using (var g = Graphics.FromImage(small)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(image, 0, 0, size, size); } return small; }
    }
  }
  static Bitmap SkinDot(JagoSkin s) {
    return Dot(g => {
      using (var path = JagoLook.Round(new RectangleF(1, 1, 13, 13), 4)) {
        using (var b = new SolidBrush(s.Panel)) g.FillPath(b, path);
        g.SetClip(path); using (var b = new SolidBrush(s.Name == "Sketchbook" ? JagoPlate.For("repeat").Bar : s.Bar)) g.FillRectangle(b, 0, 0, 16, 8); g.ResetClip();
        using (var p = new Pen(Color.FromArgb(120, 128, 128, 128))) g.DrawPath(p, path);
      }
    });
  }

  JagoStudioButton HomeStudio(string key, string name, string about, Action open) {
    var card = new JagoStudioButton(new[] { key }, new[] { name }, about) { Margin = new Padding(0, 0, JagoLook.Px(12), JagoLook.Px(12)) };
    card.Click += (s, e) => open();
    return card;
  }
  JagoButton HomeButton(string text, Action action) {
    var b = new JagoButton { Text = text, AutoSize = false, Font = new Font("Segoe UI Semibold", 10), Margin = new Padding(0, 0, JagoLook.Px(10), JagoLook.Px(10)), Padding = new Padding(JagoLook.Px(14), 0, JagoLook.Px(14), 0) };
    b.Size = new Size(TextRenderer.MeasureText(text, b.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + JagoLook.Px(32), JagoLook.Px(42));
    b.Click += (s, e) => action();
    return b;
  }
  Label HomeHeading(string text) { return new Label { Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", 13), Margin = new Padding(0, JagoLook.Px(12), 0, JagoLook.Px(10)) }; }

  void SetupHome() {
    var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMargin = new Size(0, 24) };
    int edge = JagoLook.Px(32);
    var content = new FlowLayoutPanel { Dock = DockStyle.Top, Padding = new Padding(edge, JagoLook.Px(18), edge, JagoLook.Px(18)), FlowDirection = FlowDirection.TopDown, WrapContents = false };

    var head = new Panel { Height = JagoLook.Px(108), Margin = new Padding(0, 0, 0, JagoLook.Px(12)) };
    using (var stream = typeof(WorkspaceWindow).Assembly.GetManifestResourceStream("Jago.Icon.suite-logo.png"))
      if (stream != null) using (var source = Image.FromStream(stream)) {
        approvedSuiteLogo = new Bitmap(source);
        head.Controls.Add(new PictureBox { Tag = "suite-logo", Image = OutlinedLogo(approvedSuiteLogo, ForeColor), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(-JagoLook.Px(6), 0, JagoLook.Px(212), JagoLook.Px(106)), TabStop = false });
      }
    var ask = new Label { Name = "homeQuestion", AccessibleName = "What would you like to make?", Bounds = new Rectangle(JagoLook.Px(232), JagoLook.Px(20), JagoLook.Px(700), JagoLook.Px(42)) };
    ask.Paint += (s, e) => JagoLook.Letters(e.Graphics, "What would you like to make?", JagoLook.Px(28), new PointF(1, 4), skin.Text, skin.Text);
    head.Controls.Add(ask);
    head.Controls.Add(new Label { Text = "Pick a studio. Each one opens in its own tab, and work can move between them.", AutoSize = true, Location = new Point(JagoLook.Px(230), JagoLook.Px(66)) });
    content.Controls.Add(head);

    var grid = new FlowLayoutPanel { WrapContents = true, Margin = Padding.Empty };
    foreach (var s in new[] {
      Tuple.Create("wobble", "Draw and animate by hand"), Tuple.Create("dither", "Print textures and palettes"), Tuple.Create("repeat", "Patterns that repeat"),
      Tuple.Create("worldbuilding", "Worlds, maps and stories"), Tuple.Create("material", "Crafted surfaces and lettering"), Tuple.Create("music", "Music and sound effects"),
      Tuple.Create("library", "Collections, boards and layouts"), Tuple.Create("pulse", "Films that move to music") }) {
      string key = s.Item1;
      var card = HomeStudio(key, studios[key], s.Item2, () => Add(key));
      if (key == "pulse") card.Name = "pulseHome";
      grid.Controls.Add(card);
    }
    grid.Controls.Add(HomeStudio("workshop", "3D Workshop", "Stage 3D scenes in a separate window", () => LaunchWorkshop()));
    grid.Controls.Add(HomeStudio("companion", "Companion", "Notes, tasks and capture", () => Add("companion")));
    content.Controls.Add(grid);

    SetupProjects(content);

    content.Controls.Add(HomeHeading("Start with a pair"));
    var pairs = new FlowLayoutPanel { Margin = Padding.Empty };
    foreach (var pair in new[] { Tuple.Create("Artwork on materials", "library", "material"), Tuple.Create("Patterns on surfaces", "repeat", "material"), Tuple.Create("Drawings to print", "wobble", "dither"), Tuple.Create("A world and its sound", "worldbuilding", "music"), Tuple.Create("Music and its film", "music", "pulse") }) {
      var use = pair;
      var tile = new JagoStudioButton(new[] { use.Item2, use.Item3 }, new[] { studios[use.Item2], studios[use.Item3] }, use.Item1) { Margin = new Padding(0, 0, JagoLook.Px(12), JagoLook.Px(12)) };
      tile.Click += (a, b) => { if (items.Count > 10) { SetStatus("Close an unused tab before opening a new pair."); return; } var left = Add(use.Item2); var right = Add(use.Item3); BeginPair(left, right); };
      pairs.Controls.Add(tile);
    }
    content.Controls.Add(pairs);

    content.Controls.Add(HomeHeading("Carry on"));
    var rest = new Panel { Margin = Padding.Empty };
    var more = new FlowLayoutPanel { Location = new Point(JagoLook.Px(216), 0) };
    AddHomeQuickAccess(rest);
    rest.Controls.Add(more);
    more.Controls.Add(HomeButton("Open a saved workspace…", async () => await ChooseOpen()));
    string recent = Path.Combine(root, "recent.json");
    if (File.Exists(recent)) try {
      foreach (var path in json.Deserialize<string[]>(ReadShared(recent)).Take(5).Where(File.Exists)) { string file = path; more.Controls.Add(HomeButton(Path.GetFileNameWithoutExtension(file), async () => await OpenWorkspace(file))); }
    } catch { }
    more.Controls.Add(HomeButton("Recover a previous session…", Recover));
    more.Controls.Add(HomeButton("Back up your projects…", ShowBackup));
    more.Controls.Add(HomeButton("Manage studios & versions…", () => ManageStudios()));
    content.Controls.Add(rest);

    viewport.Controls.Add(content);
    home.Controls.Add(viewport);
    Action layout = () => {
      int width = Math.Max(JagoLook.Px(280), viewport.ClientSize.Width - content.Padding.Horizontal - 4), gap = JagoLook.Px(12);
      head.Width = width;
      ask.Width = Math.Max(10, width - ask.Left);
      Tile(grid, width, gap, 218, 118);
      TileProjects(width, gap);
      Tile(pairs, width, gap, 218, 88);
      more.Width = width - more.Left + gap;
      more.Height = more.GetPreferredSize(new Size(more.Width, 0)).Height;
      rest.Size = new Size(width, Math.Max(more.Height, JagoLook.Px(96)));
      content.Height = content.Padding.Vertical + content.Controls.Cast<Control>().Where(c => c != projectRow && c != projectHead || projects.Count > 0).Sum(c => c.Height + c.Margin.Vertical);
      // Windows skips the scroll range while a resize is in progress, so set it straight after.
      if (viewport.IsHandleCreated && viewport.VerticalScroll.Maximum != content.Height) BeginInvoke(new Action(() => { if (!viewport.IsDisposed) { viewport.AutoScrollMinSize = Size.Empty; viewport.AutoScrollMinSize = new Size(0, content.Height); } }));
    };
    viewport.Resize += (s, e) => layout();
    layoutHome = layout;
    layout();
  }
  // Fills the width with equal tiles, at most five to a row.
  static void Tile(FlowLayoutPanel row, int width, int gap, int least, int height) {
    int across = Math.Max(1, Math.Min(5, (width + gap) / (JagoLook.Px(least) + gap))), each = (width + gap) / across - gap;
    foreach (Control c in row.Controls) c.Size = new Size(each, JagoLook.Px(height));
    row.Size = new Size(width + gap + 2, (row.Controls.Count + across - 1) / across * (JagoLook.Px(height) + gap));
  }

  void LoadAppearance() { string saved = null; try { saved = File.ReadAllText(Path.Combine(root, "appearance.txt")).Trim(); } catch { } ApplyAppearance(saved, false); }
  void MatchStudios() { foreach (var tab in items.Where(x => x.attached)) Command(tab, "theme", new Dictionary<string, object> { { "name", appearance } }); }
  void ApplyAppearance(string name, bool save) {
    skin = JagoSkin.For(name);
    appearance = skin.Name;
    BackColor = skin.Panel; ForeColor = skin.Text;
    JagoLook.TitleBar(this, skin.Bar, skin.BarText);
    ((QuietTabs)tabs).StripColor = skin.Well;
    bar.BackColor = skin.Bar; bar.ForeColor = skin.BarText; bar.Renderer = new JagoRenderer(skin);
    status.BackColor = skin.Well; status.ForeColor = skin.Text;
    foreach (TabPage page in tabs.TabPages) page.BackColor = skin.Panel;
    ThemeChildren(home, skin.Panel, skin.Text, skin.Well);
    foreach (Control area in home.Controls) JagoLook.ScrollBars(area, skin.Dark);
    foreach (ToolStripItem item in appearanceMenu.DropDownItems) { var choice = item as ToolStripMenuItem; if (choice != null && Appearances.Contains(choice.Text)) choice.Checked = choice.Text == appearance; }
    bar.Invalidate(true); tabs.Invalidate(true); if (companionSide != null) companionSide.Invalidate();
    if (save) File.WriteAllText(Path.Combine(root, "appearance.txt"), appearance);
    if (matchStudioThemes) MatchStudios();
  }
  void ThemeChildren(Control parent, Color bg, Color fg, Color card) {
    if (parent is JagoStudioButton) { parent.BackColor = bg; parent.ForeColor = fg; return; }
    if (Convert.ToString(parent.Tag) == "suite-logo") {
      parent.BackColor = bg;
      var picture = parent as PictureBox;
      if (picture != null && approvedSuiteLogo != null) { var previous = picture.Image; picture.Image = OutlinedLogo(approvedSuiteLogo, fg); if (previous != null) previous.Dispose(); }
      return;
    }
    var button = parent as Button;
    parent.BackColor = button != null || parent is ListBox || Convert.ToString(parent.Tag) == "card" ? card : bg;
    parent.ForeColor = fg;
    if (button != null) {
      button.FlatStyle = FlatStyle.Flat; button.FlatAppearance.BorderSize = 0;
      if (Convert.ToString(button.Tag) == "go") { button.BackColor = skin.Go; button.ForeColor = skin.GoText; }
      if (button.Name == "quickCapture" || button.Name == "quickBoard") { var previous = button.Image; button.Image = QuickIcon(button.Text, fg); if (previous != null) previous.Dispose(); }
    }
    var list = parent as ListBox;
    if (list != null) { list.BorderStyle = BorderStyle.None; JagoLook.ScrollBars(list, skin.Dark); }
    foreach (Control child in parent.Controls) ThemeChildren(child, parent.BackColor, fg, card == parent.BackColor ? JagoLook.Mix(card, fg, .08f) : card);
  }
  // Dialogs take the current appearance just before they open.
  Form Dressed(Form form) { form.Font = Font; ThemeChildren(form, skin.Panel, skin.Text, skin.Well); Finish(form); JagoLook.TitleBar(form, skin.Bar, skin.BarText); if (form.Icon == null || !form.ShowIcon || form.Owner == null) form.Icon = Icon; return form; }
  void Finish(Control parent) {
    foreach (Control c in parent.Controls) {
      var field = c as TextBoxBase; if (field != null) JagoLook.Frame(field, skin.Rule);
      var choice = c as ThemeComboBox; if (choice != null) { choice.Rule = skin.Rule; choice.BackColor = skin.Panel; }
      var tick = c as JagoCheck; if (tick != null) tick.Accent = skin.Pick;
      var list = c as ThemeList; if (list != null) { list.Chosen = skin.Fill; list.BackColor = skin.Panel; JagoLook.Frame(list, skin.Rule); }
      Finish(c);
    }
  }
  // A question in Workscape's own look, in place of a Windows message box. The last answer is the suggested one.
  DialogResult Ask(string title, string message, params KeyValuePair<string, DialogResult>[] answers) {
    using (var form = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(JagoLook.Px(540), JagoLook.Px(190)), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, BackColor = BackColor, ForeColor = ForeColor }) {
      var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = JagoLook.Px(62), Padding = new Padding(12, 8, 12, 8), FlowDirection = FlowDirection.RightToLeft };
      foreach (var answer in answers.Reverse()) {
        var b = new JagoButton { Text = answer.Key, DialogResult = answer.Value, AutoSize = true, Tag = answer.Key == answers.Last().Key ? "go" : null }; row.Controls.Add(b);
        if (answer.Value == DialogResult.Cancel) form.CancelButton = b;
      }
      form.AcceptButton = (Button)row.Controls[0];
      form.Controls.Add(new Label { Text = message, Dock = DockStyle.Fill, Padding = new Padding(20, 20, 20, 8), UseMnemonic = false }); form.Controls.Add(row);
      return Dressed(form).ShowDialog(this);
    }
  }
  static KeyValuePair<string, DialogResult> Answer(string text, DialogResult result) { return new KeyValuePair<string, DialogResult>(text, result); }

  Rectangle TabClose(Rectangle tab) { int size = JagoLook.Px(24); return new Rectangle(tab.Right - size - JagoLook.Px(8), tab.Top + (tab.Height - size) / 2, size, size); }
  void DrawTab(Graphics g, int index, Rectangle bounds) {
    if (index < 0 || index >= tabs.TabCount) return;
    var page = tabs.TabPages[index];
    var item = items.FirstOrDefault(x => x.page == page);
    bool chosen = index == tabs.SelectedIndex, paired = compare != null && item != null && (item == compare || item.panel == comparePanel);
    var plate = item == null ? null : JagoPlate.For(item.studio);
    // An open tab takes its studio's colour and runs into that studio's own bar.
    Color back = chosen || paired ? plate == null ? skin.Panel : plate.Bar : skin.Well, ink = chosen || paired ? plate == null ? skin.Text : plate.Text : skin.Text;
    using (var b = new SolidBrush(skin.Well)) g.FillRectangle(b, bounds);
    using (var b = new SolidBrush(back)) g.FillRectangle(b, bounds);
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    int left = bounds.Left + JagoLook.Px(14), right = item == null ? bounds.Right - JagoLook.Px(8) : TabClose(bounds).Left;
    if (plate != null && !chosen && !paired) { using (var path = JagoLook.Round(new RectangleF(left, bounds.Top + (bounds.Height - JagoLook.Px(12)) / 2f, JagoLook.Px(12), JagoLook.Px(12)), JagoLook.Px(4))) using (var b = new SolidBrush(plate.Bar)) g.FillPath(b, path); left += JagoLook.Px(20); }
    TextRenderer.DrawText(g, page.Text, bar.Font, Rectangle.FromLTRB(left, bounds.Top, right, bounds.Bottom), ink, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    if (item != null) { var r = TabClose(bounds); float x = r.X + r.Width / 2f, y = r.Y + r.Height / 2f, u = 4.5f * JagoLook.Scale; using (var p = new Pen(ink, 1.8f * JagoLook.Scale)) { g.DrawLine(p, x - u, y - u, x + u, y + u); g.DrawLine(p, x - u, y + u, x + u, y - u); } }
    if (chosen && paired) using (var b = new SolidBrush(plate.Craft)) g.FillRectangle(b, bounds.Left, bounds.Top, bounds.Width, JagoLook.Px(3));
    if (chosen && ((QuietTabs)tabs).Cues) using (var p = new Pen(ink, 2)) g.DrawRectangle(p, bounds.Left + 3, bounds.Top + 3, bounds.Width - 7, bounds.Height - 7);
  }
}
