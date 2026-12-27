// SPDX-License-Identifier: MIT
// Your projects on Home. Jago projects carry a small picture of themselves, so every studio's work can be shown together.
// Only the usual places are looked at, nothing is indexed or sent, and files are opened read-only.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

sealed class JagoProjectFile {
  internal string Path, Studio;
  internal DateTime When;
  internal string Name { get { return System.IO.Path.GetFileNameWithoutExtension(Path); } }
}

static class JagoProjectFinder {
  internal static readonly Dictionary<string, string> Kinds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
    { ".jago", "wobble" }, { ".jagodither", "dither" }, { ".jagorepeat", "repeat" }, { ".jagoworld", "worldbuilding" }, { ".jagomaterial", "material" },
    { ".jagomusic", "music" }, { ".jagolibrary", "library" }, { ".jagopulse", "pulse" }, { ".jago3d", "workshop" }, { ".jagoworkspace", "workscape" } };
  const FileAttributes Remote = (FileAttributes)0x400000 | FileAttributes.Offline; // files that would have to be downloaded first

  internal static JagoProjectFile At(string path) {
    try {
      string studio;
      if (!Kinds.TryGetValue(System.IO.Path.GetExtension(path) ?? "", out studio)) return null;
      var info = new FileInfo(path);
      if (!info.Exists || info.Length < 2 || (info.Attributes & Remote) != 0) return null;
      return new JagoProjectFile { Path = info.FullName, Studio = studio, When = info.LastWriteTime };
    } catch { return null; }
  }
  // Stops at a set number of folders and a set time, and never follows links to other places.
  internal static void Look(string folder, int deep, Dictionary<string, JagoProjectFile> found, Stopwatch clock, ref int folders, bool all = false) {
    if (clock.ElapsedMilliseconds > (all ? 60000 : 4000) || folders++ > (all ? 60000 : 4000) || found.Count > (all ? 10000 : 600)) return;
    try {
      foreach (string path in Directory.EnumerateFiles(folder, "*.jago*")) { var item = At(path); if (item != null) found[item.Path] = item; }
      if (deep > 0) foreach (var child in new DirectoryInfo(folder).EnumerateDirectories()) {
        if ((child.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0 || child.Name.StartsWith(".") || child.Name == "node_modules") continue;
        Look(child.FullName, deep - 1, found, clock, ref folders, all);
      }
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
  }
  // Windows keeps shortcuts to recently used files, wherever they are.
  static void Shortcuts(Dictionary<string, JagoProjectFile> found) {
    object shell = null;
    try {
      var links = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.jago*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(80).ToArray();
      if (links.Length == 0) return;
      shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
      foreach (var link in links) {
        object shortcut = null;
        try {
          shortcut = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link.FullName });
          string target = shortcut.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null) as string;
          if (String.IsNullOrEmpty(target) || target.StartsWith(@"\\")) continue;
          var item = At(target);
          if (item != null) found[item.Path] = item;
        } catch { } finally { if (shortcut != null) Marshal.ReleaseComObject(shortcut); }
      }
    } catch { } finally { if (shell != null) Marshal.ReleaseComObject(shell); }
  }
  internal static List<JagoProjectFile> Find(IEnumerable<string> known, string only, bool all = false) {
    var found = new Dictionary<string, JagoProjectFile>(StringComparer.OrdinalIgnoreCase);
    var clock = Stopwatch.StartNew();
    int folders = 0;
    foreach (string path in known) { var item = At(path); if (item != null) found[item.Path] = item; }
    if (only != null) Look(only, all ? 8 : 3, found, clock, ref folders, all);
    else {
      Shortcuts(found);
      string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
      foreach (string place in new[] { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), System.IO.Path.Combine(home, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) }.Where(p => !String.IsNullOrEmpty(p) && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase)) Look(place, all ? 8 : 3, found, clock, ref folders, all);
    }
    return found.Values.OrderByDescending(p => p.When).ToList();
  }

  static readonly Regex picture = new Regex("^\\s*\\{\\s*\"_jagoPreview\"\\s*:\\s*\\{[^{}]*?\"png\"\\s*:\\s*\"(iVBORw0KGgo[A-Za-z0-9+/=]+)\"", RegexOptions.Compiled);
  internal static Bitmap Picture(string path) {
    try {
      var bytes = new byte[420000];
      int length = 0;
      using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { int read; while (length < bytes.Length && (read = stream.Read(bytes, length, bytes.Length - length)) > 0) length += read; }
      var match = picture.Match(Encoding.UTF8.GetString(bytes, 0, length).TrimStart('\uFEFF'));
      if (!match.Success) return null;
      using (var memory = new MemoryStream(Convert.FromBase64String(match.Groups[1].Value))) using (var image = Image.FromStream(memory)) {
        if (image.Width > 512 || image.Height > 512) return null;
        return new Bitmap(image);
      }
    } catch { return null; }
  }
}

// One project: its picture, its name, and the colour of the studio that made it.
sealed class JagoProjectCard : JagoButton {
  internal readonly JagoProjectFile Project;
  readonly string studio;
  Bitmap image;
  internal string Inside; // words found within the project, shown in place of the studio
  internal JagoProjectCard(JagoProjectFile project, string studioName) {
    Project = project; studio = studioName; Text = project.Name; Name = "project";
    AccessibleName = project.Name + ", " + studioName + ", " + Ago(project.When);
    AccessibleDescription = project.Path;
  }
  internal Bitmap Picture { get { return image; } set { var old = image; image = value; if (old != null) old.Dispose(); Invalidate(); } }
  protected override void Dispose(bool disposing) { if (disposing && image != null) { image.Dispose(); image = null; } base.Dispose(disposing); }
  internal static string Ago(DateTime when) {
    var age = DateTime.Now - when;
    if (age.TotalMinutes < 2) return "just now";
    if (age.TotalHours < 1) return (int)age.TotalMinutes + " minutes ago";
    if (when.Date == DateTime.Today) return "today, " + when.ToString("HH:mm");
    if (when.Date == DateTime.Today.AddDays(-1)) return "yesterday";
    if (age.TotalDays < 7) return when.ToString("dddd");
    return when.Year == DateTime.Now.Year ? when.ToString("d MMMM") : when.ToString("d MMM yyyy");
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    float z = JagoLook.Scale;
    var plate = JagoPlate.For(Project.Studio);
    int foot = (int)(50 * z);
    using (var path = Plate(g, Lit ? JagoLook.Mix(BackColor, ForeColor, .1f) : BackColor, 14)) {
      var state = g.Save();
      g.SetClip(path);
      var room = new RectangleF(0, 0, Width, Height - foot);
      using (var b = new SolidBrush(plate.Bar)) g.FillRectangle(b, room);
      if (image != null) {
        // Fill the space, keeping the middle of the picture.
        float k = Math.Max(room.Width / image.Width, room.Height / image.Height), w = image.Width * k + 4, h = image.Height * k + 4;
        g.SetClip(room, CombineMode.Intersect);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(image, (Width - w) / 2, (room.Height - h) / 2, w, h);
      } else { float s = room.Height * .56f; JagoLook.Motif(g, Project.Studio, new RectangleF((Width - s) / 2, (room.Height - s) / 2, s, s), Color.FromArgb(170, plate.Craft)); }
      g.Restore(state);
      // Smooth corners over the picture.
      using (var outside = new GraphicsPath(FillMode.Alternate)) using (var b = new SolidBrush(Parent == null ? BackColor : Parent.BackColor)) { outside.AddRectangle(new RectangleF(-2, -2, Width + 4, Height + 4)); outside.AddPath(path, false); g.FillPath(b, outside); }
      Ring(g, path);
    }
    int pad = (int)(12 * z), top = Height - foot + (int)(5 * z), line = (int)(20 * z);
    TextRenderer.DrawText(g, Text, Font, new Rectangle(pad, top, Width - pad * 2, line), ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    using (var dot = JagoLook.Round(new RectangleF(pad + 3, top + line + 5 * z, 10 * z, 10 * z), 3 * z)) using (var b = new SolidBrush(plate.Bar)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.FillPath(b, dot); }
    using (var small = new Font("Segoe UI", 9)) TextRenderer.DrawText(g, Inside ?? studio + "  ·  " + Ago(Project.When), small, new Rectangle(pad + (int)(16 * z), top + line, Width - pad * 2 - (int)(16 * z), line), JagoLook.Mix(ForeColor, BackColor, .25f), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
  }
}

sealed partial class WorkspaceWindow {
  List<JagoProjectFile> projects = new List<JagoProjectFile>();
  FlowLayoutPanel projectRow;
  Panel projectHead;
  Action layoutHome = () => { };
  bool findingProjects;
  DateTime projectsFound = DateTime.MinValue;

  string ProjectStudio(string key) { return key == "workshop" ? "3D Workshop" : key == "workscape" ? "Workspace" : studios.ContainsKey(key) ? studios[key] : key; }
  string ProjectMemory { get { return Path.Combine(root, "projects.json"); } }
  Dictionary<string, string[]> ReadProjectMemory() { if (!File.Exists(ProjectMemory)) return new Dictionary<string, string[]>(); try { return json.Deserialize<Dictionary<string, string[]>>(ReadShared(ProjectMemory)) ?? new Dictionary<string, string[]>(); } catch { return new Dictionary<string, string[]>(); } }
  void NoteProject(string list, string path, bool add = true) {
    var memory = ReadProjectMemory();
    string[] old; memory.TryGetValue(list, out old); old = old ?? new string[0];
    var rest = old.Where(x => !String.Equals(x, path, StringComparison.OrdinalIgnoreCase));
    memory[list] = (add ? new[] { path }.Concat(rest) : rest).Take(200).ToArray();
    try { Atomic(ProjectMemory, json.Serialize(memory)); } catch { }
  }

  void SetupProjects(FlowLayoutPanel content) {
    projectHead = new Panel { Name = "projectHead", Height = JagoLook.Px(44), Margin = new Padding(0, JagoLook.Px(6), 0, JagoLook.Px(4)), Visible = false };
    projectHead.Controls.Add(new Label { Text = "Your projects", AutoSize = true, Font = new Font("Segoe UI Semibold", 13), Location = new Point(0, JagoLook.Px(9)) });
    var all = new JagoButton { Name = "allProjects", Text = "All projects…", Font = new Font("Segoe UI Semibold", 10), Size = new Size(JagoLook.Px(122), JagoLook.Px(36)), Top = JagoLook.Px(2) };
    all.Click += (s, e) => ShowProjects();
    projectHead.Controls.Add(all);
    var find = new JagoButton { Name = "findProjects", Text = "Find…", AccessibleDescription = "Look for a name, or for words inside your projects and notes. Ctrl F", Font = new Font("Segoe UI Semibold", 10), Size = new Size(JagoLook.Px(84), JagoLook.Px(36)), Top = JagoLook.Px(2) };
    find.Click += (s, e) => ShowProjects();
    projectHead.Controls.Add(find);
    projectHead.Resize += (s, e) => { all.Left = projectHead.Width - all.Width; find.Left = all.Left - find.Width - JagoLook.Px(8); };
    projectRow = new FlowLayoutPanel { Name = "projectRow", Margin = Padding.Empty, Visible = false, WrapContents = true };
    content.Controls.Add(projectHead);
    content.Controls.Add(projectRow);
    home.AllowDrop = true;
    home.DragEnter += (s, e) => { var files = e.Data.GetData(DataFormats.FileDrop) as string[]; if (files != null && files.Any(f => JagoProjectFinder.Kinds.ContainsKey(Path.GetExtension(f)))) e.Effect = DragDropEffects.Copy; };
    home.DragDrop += async (s, e) => { foreach (string file in ((string[])e.Data.GetData(DataFormats.FileDrop)).Where(f => JagoProjectFinder.Kinds.ContainsKey(Path.GetExtension(f))).Take(6)) await OpenProject(file); };
    Shown += (s, e) => FindProjects();
    tabs.SelectedIndexChanged += (s, e) => { if (tabs.SelectedTab == home) FindProjects(); };
    Activated += (s, e) => { if (tabs.SelectedTab == home) FindProjects(); };
  }

  // Looks again when Home is shown, at most every fifteen seconds.
  void FindProjects(bool now = false) {
    if (findingProjects || !now && (DateTime.Now - projectsFound).TotalSeconds < 15) return;
    findingProjects = true;
    string only = WorkspaceProgram.Test == null ? null : Path.Combine(WorkspaceProgram.Test, "Projects");
    var memory = ReadProjectMemory();
    string[] known, hidden;
    memory.TryGetValue("opened", out known); memory.TryGetValue("hidden", out hidden);
    var worker = new Thread(() => {
      List<JagoProjectFile> list;
      try { list = JagoProjectFinder.Find(known ?? new string[0], only); } catch { list = new List<JagoProjectFile>(); }
      var away = new HashSet<string>(hidden ?? new string[0], StringComparer.OrdinalIgnoreCase);
      list.RemoveAll(p => away.Contains(p.Path));
      try { BeginInvoke(new Action(() => { findingProjects = false; projectsFound = DateTime.Now; ShowProjectRow(list); })); } catch { }
    }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
    worker.SetApartmentState(ApartmentState.STA);
    worker.Start();
  }
  static string ProjectSignature(IEnumerable<JagoProjectFile> list) { return String.Join("|", list.Select(p => p.Path + p.When.Ticks)); }
  void ShowProjectRow(List<JagoProjectFile> list) {
    if (IsDisposed) return;
    bool same = ProjectSignature(projects.Take(5)) == ProjectSignature(list.Take(5)) && projectRow.Controls.Count == Math.Min(5, list.Count);
    projects = list;
    if (same) { foreach (Control c in projectRow.Controls) c.Invalidate(); return; }
    projectRow.SuspendLayout();
    foreach (Control c in projectRow.Controls.Cast<Control>().ToArray()) c.Dispose();
    foreach (var project in list.Take(5)) projectRow.Controls.Add(ProjectCard(project, null));
    projectRow.ResumeLayout();
    projectHead.Visible = projectRow.Visible = list.Count > 0;
    // Showing a control for the first time can move it in the order, so put the heading back above its row.
    projectHead.Parent.Controls.SetChildIndex(projectHead, 2); projectHead.Parent.Controls.SetChildIndex(projectRow, 3);
    ThemeChildren(projectRow, skin.Panel, skin.Text, skin.Well);
    layoutHome();
    LoadPictures(projectRow.Controls.OfType<JagoProjectCard>().ToArray());
  }
  void LoadPictures(JagoProjectCard[] cards) {
    var worker = new Thread(() => {
      foreach (var card in cards) {
        if (card.IsDisposed) continue;
        var picture = JagoProjectFinder.Picture(card.Project.Path);
        if (picture == null) continue;
        var target = card;
        try { BeginInvoke(new Action(() => { if (target.IsDisposed) picture.Dispose(); else target.Picture = picture; })); } catch { picture.Dispose(); return; }
      }
    }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
    worker.Start();
  }
  JagoProjectCard ProjectCard(JagoProjectFile project, Form dialog) {
    var card = new JagoProjectCard(project, ProjectStudio(project.Studio)) { Font = new Font("Segoe UI Semibold", 10), Margin = new Padding(0, 0, JagoLook.Px(12), JagoLook.Px(12)) };
    Action open = async () => { if (dialog != null) dialog.Close(); await OpenProject(project.Path); };
    card.Click += (s, e) => open();
    var menu = new ContextMenuStrip();
    menu.Items.Add("Open", null, (s, e) => open());
    menu.Items.Add("Show in its folder", null, (s, e) => { try { Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + project.Path + "\"") { UseShellExecute = true }); } catch (Exception error) { SetStatus(error.Message); } });
    if (project.Studio != "companion") menu.Items.Add("Leave off this page", null, (s, e) => { NoteProject("hidden", project.Path); SetStatus(project.Name + " is no longer shown here. The file has not been touched."); if (dialog != null) card.Dispose(); FindProjects(true); });
    menu.Opening += (s, e) => menu.Renderer = new JagoRenderer(skin);
    card.ContextMenuStrip = menu;
    card.Disposed += (s, e) => { if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(menu.Dispose)); else menu.Dispose(); };
    return card;
  }
  // One row, as many as fit.
  void TileProjects(int width, int gap) {
    int across = Math.Max(1, Math.Min(5, (width + gap) / (JagoLook.Px(218) + gap))), each = (width + gap) / across - gap, height = JagoLook.Px(172);
    for (int i = 0; i < projectRow.Controls.Count; i++) { projectRow.Controls[i].Visible = i < across; projectRow.Controls[i].Size = new Size(each, height); }
    projectRow.Size = new Size(width + gap + 2, height + gap);
    projectHead.Width = width;
  }

  Form ProjectsDialog(string find = "") {
    var form = new Form { Text = "All projects", ClientSize = new Size(JagoLook.Px(1000), JagoLook.Px(700)), MinimumSize = new Size(JagoLook.Px(620), JagoLook.Px(460)), StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, ShowIcon = false, KeyPreview = true };
    var list = new FlowLayoutPanel { Name = "projectList", Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(JagoLook.Px(24), JagoLook.Px(4), JagoLook.Px(12), JagoLook.Px(12)) };
    var top = new Panel { Dock = DockStyle.Top, Height = JagoLook.Px(72) };
    var search = new TextBox { Name = "projectSearch", AccessibleName = "Find a project, or words inside one", Text = find, Font = new Font("Segoe UI", 12), Location = new Point(JagoLook.Px(24), JagoLook.Px(20)), Width = JagoLook.Px(330) };
    JagoLook.Hint(search, "Find a name, or words inside…");
    var kind = new ThemeComboBox { Name = "projectKind", AccessibleName = "Studio", DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 11), Location = new Point(JagoLook.Px(370), JagoLook.Px(20)), Width = JagoLook.Px(190) };
    var count = new Label { AutoSize = true, Location = new Point(JagoLook.Px(578), JagoLook.Px(26)) };
    var keys = new[] { "" }.Concat(projects.Select(p => p.Studio).Distinct()).Concat(JagoNotes.Home() == null ? new string[0] : new[] { "companion" }).ToArray();
    foreach (string key in keys) kind.Items.Add(key == "" ? "Every studio" : key == "companion" ? "Companion notes" : ProjectStudio(key));
    kind.SelectedIndex = 0;
    top.Controls.Add(search); top.Controls.Add(kind); top.Controls.Add(count);
    form.Controls.Add(list); form.Controls.Add(top);
    Action size = () => { int room = list.ClientSize.Width - list.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth, gap = JagoLook.Px(12), across = Math.Max(1, (room + gap) / (JagoLook.Px(210) + gap)); var each = new Size((room + gap) / across - gap, JagoLook.Px(172)); list.SuspendLayout(); foreach (Control c in list.Controls) if (c.Size != each) c.Size = each; list.ResumeLayout(); };
    int searching = 0;
    Action later = () => { };
    var next = new System.Windows.Forms.Timer { Interval = 15 }; // lets typing in between groups of cards
    next.Tick += (s, e) => { next.Stop(); later(); };
    form.FormClosed += (s, e) => next.Dispose();
    form.FormClosed += (s, e) => searching++;
    Action fill = () => {
      int turn = ++searching;
      next.Stop();
      string words = search.Text.Trim(), chosen = keys[Math.Max(0, kind.SelectedIndex)];
      var wanted = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
      // Notes join in once there is something to look for, or when they are asked for.
      var pool = projects.Concat(chosen == "companion" || wanted.Length > 0 ? JagoNotes.All() : new List<JagoProjectFile>()).Where(p => chosen == "" || p.Studio == chosen).ToList();
      var match = pool.Where(p => wanted.All(w => p.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
      int total = match.Count;
      Action<bool> tell = looking => count.Text = (total == 0 ? looking ? "Looking inside…" : "Nothing matches" : total + (total == 1 ? " found" : " found") + (total > 90 ? ", 90 shown" : looking ? ", still looking inside…" : ""));
      tell(wanted.Length > 0);
      // The first screenful goes in at once and the rest just after, so typing never waits for all of them.
      Action inside = () => { };
      Action<int> put = null;
      put = from => {
        if (turn != searching || form.IsDisposed) return;
        var cards = match.Take(90).Skip(from).Take(20).Select(project => ProjectCard(project, form)).ToArray();
        list.SuspendLayout();
        if (from == 0) foreach (Control c in list.Controls.Cast<Control>().ToArray()) c.Dispose();
        foreach (var card in cards) { list.Controls.Add(card); ThemeChildren(card, skin.Well, skin.Text, skin.Well); }
        size();
        list.ResumeLayout();
        LoadPictures(cards);
        if (from + 20 < Math.Min(90, match.Count)) { later = () => put(from + 20); next.Start(); } else inside();
      };
      if (wanted.Length == 0) { put(0); return; }
      // Then the words inside everything else, newest first, each added as it is found.
      var rest = pool.Except(match).OrderByDescending(p => p.When).ToList();
      inside = () => new Thread(() => {
        // Finds are handed over a few at a time, so the window stays smooth while many turn up.
        var hits = new List<KeyValuePair<JagoProjectFile, string>>();
        var since = Stopwatch.StartNew();
        Action hand = () => {
          if (hits.Count == 0) return;
          var some = hits.ToArray(); hits.Clear(); since.Restart();
          form.BeginInvoke(new Action(() => {
            if (turn != searching || form.IsDisposed) return;
            total += some.Length; tell(true);
            var cards = new List<JagoProjectCard>();
            list.SuspendLayout();
            foreach (var hit in some.Take(90 - list.Controls.Count)) {
              var card = ProjectCard(hit.Key, form); card.Inside = hit.Value;
              card.AccessibleName += ", " + hit.Value;
              list.Controls.Add(card); ThemeChildren(card, skin.Well, skin.Text, skin.Well); cards.Add(card);
            }
            size();
            list.ResumeLayout();
            if (cards.Count > 0) LoadPictures(cards.ToArray());
          }));
        };
        foreach (var project in rest) {
          if (turn != searching) return;
          string around;
          if (JagoProjectWords.Match(project.Name, JagoProjectWords.Of(project.Path), wanted, out around)) hits.Add(new KeyValuePair<JagoProjectFile, string>(project, around));
          if (hits.Count >= 12 || since.ElapsedMilliseconds > 150) try { hand(); } catch { return; }
        }
        try { hand(); } catch { return; }
        try { form.BeginInvoke(new Action(() => { if (turn == searching && !form.IsDisposed) tell(false); })); } catch { }
      }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
      put(0);
    };
    var wait = new System.Windows.Forms.Timer { Interval = 180 };
    wait.Tick += (s, e) => { wait.Stop(); fill(); };
    search.TextChanged += (s, e) => { wait.Stop(); wait.Start(); };
    kind.SelectedIndexChanged += (s, e) => fill();
    list.Resize += (s, e) => size();
    form.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) form.Close(); };
    form.FormClosed += (s, e) => wait.Dispose();
    form.Shown += (s, e) => search.Focus();
    Dressed(form);
    JagoLook.ScrollBars(list, skin.Dark);
    fill();
    return form;
  }
  void ShowProjects(string find = "") { using (var form = ProjectsDialog(find)) form.ShowDialog(this); }

  async System.Threading.Tasks.Task OpenProject(string file) {
    if (Path.GetExtension(file).Equals(".md", StringComparison.OrdinalIgnoreCase)) { try { var tab = Add("companion"); if (tab != null) Command(tab, "note", new Dictionary<string, object> { { "path", file } }); } catch (Exception e) { SetStatus(e.Message); } return; }
    if (Path.GetExtension(file).Equals(".jagoworkspace", StringComparison.OrdinalIgnoreCase)) { await OpenWorkspace(file); return; }
    try {
      string key;
      if (!JagoProjectFinder.Kinds.TryGetValue(Path.GetExtension(file), out key)) throw new InvalidDataException("This is not a Jago project.");
      if (key == "workshop" && !WorkshopTabs()) LaunchWorkshop(file);
      else {
        if (new FileInfo(file).Length > 100000000) throw new Exception("Project exceeds 100 MB.");
        if (Add(key, json.DeserializeObject(ReadShared(file))) == null) return;
      }
      NoteProject("opened", file);
    } catch (Exception e) { SetStatus("Could not open project: " + e.Message); }
  }

  async void ProjectsTest() {
    var checks = new List<string>();
    try {
      timer.Stop();
      Action<bool, string> check = (ok, name) => { if (!ok) throw new Exception(name); checks.Add(name); };
      for (int i = 0; i < 100 && projectRow.Controls.Count == 0; i++) await System.Threading.Tasks.Task.Delay(50);
      check(projects.Count == 7, "Every Jago project is found, and other files are not: " + projects.Count);
      check(projectHead.Bottom <= projectRow.Top, "The heading sits above the projects");
      check(projectRow.Controls.Count == 5 && projects[0].When >= projects[1].When, "Home shows the newest five");
      for (int i = 0; i < 60 && projectRow.Controls.OfType<JagoProjectCard>().Count(c => c.Picture != null) < 4; i++) await System.Threading.Tasks.Task.Delay(50);
      check(projectRow.Controls.OfType<JagoProjectCard>().Count(c => c.Picture != null) >= 4, "Saved pictures are shown");
      foreach (var size in new[] { new Size(1040, 760), new Size(1480, 980) }) {
        ClientSize = size; Application.DoEvents();
        var shown = projectRow.Controls.Cast<Control>().Where(c => c.Visible).ToArray();
        check(shown.All(c => c.Right <= projectRow.Width && c.Bottom <= projectRow.Height && c.Top == shown[0].Top), "One tidy row at " + size.Width);
        using (var image = new Bitmap(Width, Height)) { DrawToBitmap(image, new Rectangle(0, 0, Width, Height)); image.Save(Path.Combine(WorkspaceProgram.Test, "projects-" + size.Width + ".png")); }
      }
      using (var form = ProjectsDialog()) {
        form.Show(this); await System.Threading.Tasks.Task.Delay(700);
        var list = Find<FlowLayoutPanel>(form, c => c.Name == "projectList");
        using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, new Rectangle(0, 0, form.Width, form.Height)); image.Save(Path.Combine(WorkspaceProgram.Test, "projects-all.png")); }
        check(list.Controls.Count == 7, "All projects lists everything");
        Find<TextBox>(form, c => c.Name == "projectSearch").Text = projects[0].Name; await System.Threading.Tasks.Task.Delay(400);
        check(list.Controls.Count == 1, "Search finds one by name");
        Find<TextBox>(form, c => c.Name == "projectSearch").Text = "zanzibar"; await System.Threading.Tasks.Task.Delay(1500);
        check(list.Controls.Count == 2 && list.Controls.OfType<JagoProjectCard>().All(c => c.Inside != null && c.Inside.IndexOf("zanzibar", StringComparison.OrdinalIgnoreCase) >= 0), "Search finds words inside a project and a note: " + list.Controls.Count);
        using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, new Rectangle(0, 0, form.Width, form.Height)); image.Save(Path.Combine(WorkspaceProgram.Test, "projects-inside.png")); }
        Find<TextBox>(form, c => c.Name == "projectSearch").Text = "iVBORw0KGgo"; await System.Threading.Tasks.Task.Delay(1500);
        check(list.Controls.Count == 0, "Picture data is not searched");
      }
      await BackupTest(check);
      string gone = projects[0].Path;
      NoteProject("hidden", gone); FindProjects(true);
      for (int i = 0; i < 60 && projects.Count == 7; i++) await System.Threading.Tasks.Task.Delay(50);
      check(projects.Count == 6 && File.Exists(gone), "Leaving one off the page keeps its file");
      ApplyAppearance("Charcoal", false);
      using (var image = new Bitmap(Width, Height)) { DrawToBitmap(image, new Rectangle(0, 0, Width, Height)); image.Save(Path.Combine(WorkspaceProgram.Test, "projects-dark.png")); }
      Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = true, checks }));
    } catch (Exception e) { Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = false, error = e.ToString(), checks })); }
    allowClose = true; Close();
  }
}
