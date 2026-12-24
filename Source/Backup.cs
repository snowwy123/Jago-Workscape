// SPDX-License-Identifier: MIT
// One dated ZIP of your projects and notes, checked after it is written. Restoring always makes a new folder.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed class JagoBackupItem { internal string From, Entry; internal long Size; }
sealed class JagoBackupResult { internal string File; internal int Count; internal long Size; internal List<string> Missed = new List<string>(); }

static class JagoBackup {
  const string List = "backup.json";
  static readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 100000000 };

  static string Safe(string name) { foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_'); return name; }
  internal static List<JagoBackupItem> Plan(IEnumerable<JagoProjectFile> projects, Func<string, string> studio, string notes, bool captures) {
    var plan = new List<JagoBackupItem>();
    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    Action<string, string> add = (from, entry) => {
      string ext = Path.GetExtension(entry), stem = entry.Substring(0, entry.Length - ext.Length), name = entry;
      for (int n = 2; !used.Add(name); n++) name = stem + " (" + n + ")" + ext;
      try { plan.Add(new JagoBackupItem { From = from, Entry = name, Size = new FileInfo(from).Length }); } catch { }
    };
    foreach (var p in projects) add(p.Path, "Projects/" + Safe(studio(p.Studio)) + "/" + Path.GetFileName(p.Path));
    if (notes != null) foreach (string part in captures ? new[] { "Notes", "Attachments", "Templates", ".jago", "Captures" } : new[] { "Notes", "Attachments", "Templates", ".jago" }) {
      string folder = Path.Combine(notes, part);
      if (Directory.Exists(folder)) Walk(folder, file => add(file, "Companion/" + file.Substring(notes.TrimEnd('\\').Length + 1).Replace('\\', '/')));
    }
    return plan;
  }
  static void Walk(string folder, Action<string> each) {
    try {
      foreach (var file in new DirectoryInfo(folder).EnumerateFiles()) if (((int)file.Attributes & 0x400000) == 0) each(file.FullName);
      foreach (var child in new DirectoryInfo(folder).EnumerateDirectories()) if ((child.Attributes & FileAttributes.ReparsePoint) == 0) Walk(child.FullName, each);
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
  }
  static string Hash(Stream stream) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", ""); }

  // Written beside its final name first. It only takes that name once every file inside has been read back and matches.
  internal static JagoBackupResult Make(string folder, List<JagoBackupItem> plan, Func<double, bool> progress) {
    Directory.CreateDirectory(folder);
    string stem = Path.Combine(folder, "Jago backup " + DateTime.Now.ToString("yyyy-MM-dd HHmm")), final = stem + ".zip";
    for (int n = 2; File.Exists(final); n++) final = stem + " (" + n + ").zip";
    string temp = Path.Combine(folder, ".jago-" + Guid.NewGuid().ToString("N") + ".tmp");
    var result = new JagoBackupResult { File = final };
    var saved = new List<Dictionary<string, object>>();
    double total = Math.Max(1, plan.Sum(p => p.Size)) * 2, done = 0;
    try {
      using (var zip = new ZipArchive(new FileStream(temp, FileMode.CreateNew), ZipArchiveMode.Create)) {
        foreach (var item in plan) {
          if (!progress(done / total)) throw new OperationCanceledException();
          string hash;
          DateTime when;
          byte[] content = null;
          try {
            when = File.GetLastWriteTime(item.From);
            using (var from = new FileStream(item.From, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
              if (from.Length < 200000000) { using (var memory = new MemoryStream()) { from.CopyTo(memory); content = memory.ToArray(); } hash = Hash(new MemoryStream(content)); }
              else { hash = Hash(from); }
            }
          } catch (IOException) { result.Missed.Add(item.From); done += item.Size * 2; continue; } catch (UnauthorizedAccessException) { result.Missed.Add(item.From); done += item.Size * 2; continue; }
          string ext = Path.GetExtension(item.From).ToLowerInvariant();
          var entry = zip.CreateEntry(item.Entry, new[] { ".png", ".jpg", ".mp4", ".webp", ".gif", ".zip" }.Contains(ext) ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
          entry.LastWriteTime = when.Year < 1980 ? new DateTime(1980, 1, 1) : when;
          using (var to = entry.Open()) {
            if (content != null) to.Write(content, 0, content.Length);
            else using (var from = new FileStream(item.From, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) from.CopyTo(to);
          }
          saved.Add(new Dictionary<string, object> { { "entry", item.Entry }, { "from", item.From }, { "sha256", hash } });
          done += item.Size;
        }
        using (var writer = new StreamWriter(zip.CreateEntry(List).Open())) writer.Write(json.Serialize(new { format = "jago-backup", version = 1, made = DateTime.Now.ToString("s"), files = saved }));
        using (var writer = new StreamWriter(zip.CreateEntry("READ-ME.txt").Open())) writer.Write("Your Jago projects and notes.\r\n\r\nProjects are sorted by studio and open in the usual way. In Workscape, choose Back up, then Restore, to put them all in a new folder. Nothing you already have is replaced.\r\n\r\nLibrary projects point at pictures and files kept elsewhere on your PC. Those originals are not in here, so back them up as well.\r\n");
      }
      using (var zip = new ZipArchive(new FileStream(temp, FileMode.Open, FileAccess.Read), ZipArchiveMode.Read)) foreach (var file in saved) {
        if (!progress(Math.Min(.999, done / total))) throw new OperationCanceledException();
        var entry = zip.GetEntry((string)file["entry"]);
        using (var stream = entry.Open()) if (Hash(stream) != (string)file["sha256"]) throw new InvalidDataException(entry.Name + " did not copy correctly. The backup was not kept.");
        done += entry.Length;
      }
      File.Move(temp, final);
      result.Count = saved.Count;
      result.Size = new FileInfo(final).Length;
      return result;
    } finally { try { if (File.Exists(temp)) File.Delete(temp); } catch { } }
  }

  internal static List<Dictionary<string, object>> Contents(string file) {
    using (var zip = ZipFile.OpenRead(file)) {
      var entry = zip.GetEntry(List);
      if (entry == null) throw new InvalidDataException("This ZIP was not made by Workscape's backup.");
      using (var reader = new StreamReader(entry.Open())) {
        var data = json.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
        if (Convert.ToString(data["format"]) != "jago-backup") throw new InvalidDataException("This ZIP was not made by Workscape's backup.");
        return ((System.Collections.IEnumerable)data["files"]).Cast<Dictionary<string, object>>().ToList();
      }
    }
  }
  internal static string Restore(string file, string into, Func<double, bool> progress) {
    var files = Contents(file);
    string stem = Path.Combine(into, "Jago restored " + DateTime.Now.ToString("yyyy-MM-dd HHmm")), folder = stem;
    for (int n = 2; Directory.Exists(folder) || File.Exists(folder); n++) folder = stem + " (" + n + ")";
    string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
    int done = 0;
    using (var zip = ZipFile.OpenRead(file)) foreach (var item in files) {
      if (!progress(done++ / (double)Math.Max(1, files.Count))) throw new OperationCanceledException("Stopped. What was restored so far is in " + folder + ".");
      string name = Convert.ToString(item["entry"]), target = Path.GetFullPath(Path.Combine(folder, name.Replace('/', '\\')));
      var entry = zip.GetEntry(name);
      if (entry == null || !target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("This backup is damaged: " + name);
      Directory.CreateDirectory(Path.GetDirectoryName(target));
      using (var to = new FileStream(target, FileMode.CreateNew)) using (var from = entry.Open()) from.CopyTo(to);
      using (var check = File.OpenRead(target)) if (Hash(check) != Convert.ToString(item["sha256"])) throw new InvalidDataException(entry.Name + " in this backup is damaged. The files before it were restored to " + folder + ".");
      File.SetLastWriteTime(target, entry.LastWriteTime.LocalDateTime);
    }
    return folder;
  }
}

sealed partial class WorkspaceWindow {
  static string Amount(long bytes) { return bytes < 1048576 ? Math.Max(1, bytes / 1024) + " KB" : bytes < 1073741824 ? (bytes / 1048576.0).ToString("0.#") + " MB" : (bytes / 1073741824.0).ToString("0.##") + " GB"; }
  string LastBackup() {
    string[] last; ReadProjectMemory().TryGetValue("backup", out last);
    DateTime when;
    if (last == null || last.Length < 2 || !DateTime.TryParse(last[1], out when)) return "You have not made a backup here yet.";
    return "Last backup: " + JagoProjectCard.Ago(when) + (File.Exists(last[0]) ? "." : ". That file has been moved or deleted since.");
  }
  void ShowBackup() { using (var form = BackupDialog()) form.ShowDialog(this); }

  Form BackupDialog() {
    int edge = JagoLook.Px(28), wide = JagoLook.Px(560);
    var form = new Form { Text = "Back up", ClientSize = new Size(wide + edge * 2, JagoLook.Px(400)), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false, ShowIcon = false, KeyPreview = true };
    int y = JagoLook.Px(22);
    Func<Control, int, Control> put = (c, height) => { c.Location = new Point(edge, y); if (!(c is CheckBox)) c.Size = new Size(wide, JagoLook.Px(height)); form.Controls.Add(c); y += JagoLook.Px(height); return c; };
    put(new Label { Text = "Back up your projects and notes", Font = new Font("Segoe UI Semibold", 14) }, 36);
    var about = put(new Label { Name = "backupAbout", Text = "Looking for your projects…" }, 46);
    var notes = (CheckBox)put(new JagoCheck { Name = "backupNotes", Text = "Companion notes and attachments", AutoSize = true, Checked = true }, 32);
    var captures = (CheckBox)put(new JagoCheck { Name = "backupCaptures", Text = "Captures and recordings kept with them", AutoSize = true }, 42);
    string[] last; ReadProjectMemory().TryGetValue("backup", out last);
    string folder = last != null && last.Length > 0 && Directory.Exists(Path.GetDirectoryName(last[0])) ? Path.GetDirectoryName(last[0]) : Path.Combine(WorkspaceProgram.Test ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Jago Backups");
    put(new Label { Text = "Kept in", Font = new Font("Segoe UI Semibold", 10) }, 26);
    var where = put(new Label { Name = "backupFolder", Text = folder, AutoEllipsis = true, UseMnemonic = false }, 28);
    var choose = new JagoButton { Name = "backupChoose", Text = "Choose a folder…", Font = new Font("Segoe UI Semibold", 10) }; put(choose, 38); choose.Width = JagoLook.Px(170); y += JagoLook.Px(12);
    var progress = (ProgressBar)put(new ProgressBar { Name = "backupProgress", Maximum = 1000, Visible = false }, 8);
    var say = put(new Label { Name = "backupStatus", Text = LastBackup() + " A second drive or a synced folder is the safest place.", UseMnemonic = false }, 58);
    var go = new JagoButton { Name = "backupGo", Text = "Back up now", Tag = "go", Font = new Font("Segoe UI Semibold", 10), Size = new Size(JagoLook.Px(140), JagoLook.Px(42)), Location = new Point(edge, y), Enabled = false };
    var restore = new JagoButton { Name = "backupRestore", Text = "Restore from a backup…", Font = new Font("Segoe UI Semibold", 10), Size = new Size(JagoLook.Px(200), JagoLook.Px(42)), Location = new Point(edge + JagoLook.Px(152), y) };
    var show = new JagoButton { Name = "backupShow", Text = "Show it", Font = new Font("Segoe UI Semibold", 10), Size = new Size(JagoLook.Px(100), JagoLook.Px(42)), Location = new Point(edge + JagoLook.Px(364), y), Visible = false };
    form.Controls.AddRange(new Control[] { go, restore, show });
    form.ClientSize = new Size(wide + edge * 2, y + JagoLook.Px(64));

    string home = JagoNotes.Home(), result = null;
    bool working = false, stop = false;
    List<JagoProjectFile> all = null;
    if (home == null) { notes.Checked = notes.Enabled = false; notes.Text = "Companion notes (none found)"; }
    Action count = () => {
      captures.Enabled = notes.Checked && notes.Enabled; if (!captures.Enabled) captures.Checked = false;
      if (all == null) return;
      var plan = JagoBackup.Plan(all, ProjectStudio, notes.Checked ? home : null, captures.Checked);
      int others = plan.Count - all.Count;
      about.Text = all.Count + (all.Count == 1 ? " project" : " projects") + (others > 0 ? " and " + others + (others == 1 ? " file" : " files") + " from Companion" : "") + ", about " + Amount(plan.Sum(p => p.Size)) + ". Looked in Documents, Desktop, Downloads, Pictures, Music and your recent files.";
      go.Enabled = !working && plan.Count > 0;
    };
    notes.CheckedChanged += (s, e) => count(); captures.CheckedChanged += (s, e) => count();
    Action<Action> later = action => { try { if (!form.IsDisposed && form.IsHandleCreated) form.BeginInvoke(action); } catch { } };
    Action<string, Func<Func<double, bool>, string>> run = (doing, work) => {
      working = true; stop = false; go.Text = "Stop"; go.Enabled = true; restore.Enabled = choose.Enabled = notes.Enabled = captures.Enabled = false; show.Visible = false; progress.Visible = true; progress.Value = 0; say.Text = doing;
      int shown = -1;
      Func<double, bool> step = part => { int now = (int)(part * 1000); if (now != shown) { shown = now; later(() => progress.Value = Math.Max(0, Math.Min(1000, now))); } return !stop; };
      new Thread(() => {
        string message;
        try { message = work(step); } catch (OperationCanceledException e) { message = e.Message.StartsWith("Stopped") ? e.Message : "Stopped. No backup was kept."; } catch (Exception e) { message = e.Message; }
        later(() => { working = false; go.Text = "Back up now"; restore.Enabled = choose.Enabled = true; notes.Enabled = home != null; progress.Visible = false; say.Text = message; show.Visible = result != null; count(); });
      }) { IsBackground = true }.Start();
    };
    choose.Click += (s, e) => { string picked = ModernFolder.Pick(form.Handle, "Where should backups be kept?"); if (picked != null) { folder = picked; where.Text = folder; } };
    go.Click += (s, e) => {
      if (working) { stop = true; go.Enabled = false; return; }
      result = null;
      var plan = JagoBackup.Plan(all, ProjectStudio, notes.Checked ? home : null, captures.Checked);
      run("Copying, then checking every file…", step => {
        var made = JagoBackup.Make(folder, plan, step);
        result = made.File;
        later(() => { var memory = ReadProjectMemory(); memory["backup"] = new[] { made.File, DateTime.Now.ToString("s") }; try { Atomic(ProjectMemory, json.Serialize(memory)); } catch { } });
        return "Backed up and checked: " + made.Count + " files, " + Amount(made.Size) + "." + (made.Missed.Count > 0 ? " " + made.Missed.Count + " could not be read: " + String.Join(", ", made.Missed.Take(3).Select(Path.GetFileName)) + (made.Missed.Count > 3 ? " and more." : ".") : "");
      });
    };
    restore.Click += (s, e) => {
      using (var open = new OpenFileDialog { Title = "Choose a Jago backup", Filter = "Jago backup|*.zip", InitialDirectory = Directory.Exists(folder) ? folder : null }) {
        if (open.ShowDialog(form) != DialogResult.OK) return;
        string from = open.FileName, into = Path.GetDirectoryName(from);
        result = null;
        run("Restoring to a new folder…", step => { string made = JagoBackup.Restore(from, into, step); result = made; return "Restored to a new folder, " + Path.GetFileName(made) + ". Nothing you already had was changed."; });
      }
    };
    show.Click += (s, e) => { try { Process.Start(new ProcessStartInfo("explorer.exe", File.Exists(result) ? "/select,\"" + result + "\"" : "\"" + result + "\"") { UseShellExecute = true }); } catch (Exception error) { say.Text = error.Message; } };
    form.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape && !working) form.Close(); };
    form.FormClosing += (s, e) => { if (working) { stop = true; say.Text = "Stopping…"; e.Cancel = true; } };
    form.Shown += (s, e) => {
      string only = WorkspaceProgram.Test == null ? null : Path.Combine(WorkspaceProgram.Test, "Projects");
      string[] known; ReadProjectMemory().TryGetValue("opened", out known);
      var worker = new Thread(() => { List<JagoProjectFile> found; try { found = JagoProjectFinder.Find(known ?? new string[0], only, true); } catch { found = new List<JagoProjectFile>(); } later(() => { all = found; count(); if (all.Count == 0 && home == null) about.Text = "No Jago projects were found in the usual places."; }); }) { IsBackground = true };
      worker.SetApartmentState(ApartmentState.STA); worker.Start();
    };
    count();
    return Dressed(form);
  }

  async System.Threading.Tasks.Task BackupTest(Action<bool, string> check) {
    using (var form = BackupDialog()) {
      form.Show(this);
      var go = Find<JagoButton>(form, c => c.Name == "backupGo");
      for (int i = 0; i < 100 && !go.Enabled; i++) await System.Threading.Tasks.Task.Delay(50);
      check(go.Enabled, "Backup finds the projects");
      using (var image = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(image, new Rectangle(0, 0, form.Width, form.Height)); image.Save(Path.Combine(WorkspaceProgram.Test, "backup.png")); }
      go.PerformClick();
      var say = Find<Label>(form, c => c.Name == "backupStatus");
      for (int i = 0; i < 200 && go.Text != "Back up now"; i++) await System.Threading.Tasks.Task.Delay(50);
      check(say.Text.StartsWith("Backed up and checked: 8 files"), "Projects and the note are backed up: " + say.Text);
      form.Close();
    }
    string folder = Path.Combine(WorkspaceProgram.Test, "Jago Backups"), file = Directory.GetFiles(folder, "*.zip").Single();
    check(Directory.GetFiles(folder).Length == 1, "No half-made file is left behind");
    string back = JagoBackup.Restore(file, folder, p => true), again = JagoBackup.Restore(file, folder, p => true);
    check(back != again, "Restoring twice makes two folders");
    foreach (var item in JagoBackup.Contents(file)) check(File.ReadAllBytes((string)item["from"]).SequenceEqual(File.ReadAllBytes(Path.Combine(back, ((string)item["entry"]).Replace('/', '\\')))), "Restored exactly: " + item["entry"]);
    bool stopped = false; try { JagoBackup.Make(folder, JagoBackup.Plan(projects, ProjectStudio, null, false), p => p < .2); } catch (OperationCanceledException) { stopped = true; }
    check(stopped && Directory.GetFiles(folder).Length == 1, "Stopping keeps nothing half made");
    string hurt = Path.Combine(folder, "hurt.zip"); File.Copy(file, hurt);
    using (var zip = ZipFile.Open(hurt, ZipArchiveMode.Update)) { var entry = zip.Entries.First(x => x.FullName.StartsWith("Projects/")); string name = entry.FullName; entry.Delete(); using (var w = new StreamWriter(zip.CreateEntry(name).Open())) w.Write("changed"); }
    string said = ""; try { JagoBackup.Restore(hurt, folder, p => true); } catch (InvalidDataException e) { said = e.Message; }
    check(said.Contains("damaged"), "A changed file in a backup is noticed");
    check(LastBackup().StartsWith("Last backup: just now"), "The last backup is remembered");
  }
}
