// SPDX-License-Identifier: MIT
// Words inside projects and Companion notes. Files are read as you search and forgotten when Workscape closes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

static class JagoProjectWords {
  // The parts of a project a person wrote: names, titles, lettering, notes and descriptions.
  static readonly HashSet<string> Written = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "name", "title", "text", "label", "caption", "note", "notes", "body", "description", "summary", "content", "words", "lyrics", "lyric", "tags", "tag", "premise", "tone", "genre", "aliases", "subtitle", "comment", "heading", "quote", "author", "details" };
  sealed class Kept { internal long Stamp; internal string Words; }
  static readonly Dictionary<string, Kept> kept = new Dictionary<string, Kept>(StringComparer.OrdinalIgnoreCase);

  internal static string Of(string path) {
    try {
      var info = new FileInfo(path);
      long stamp = info.LastWriteTimeUtc.Ticks ^ info.Length;
      lock (kept) { Kept old; if (kept.TryGetValue(path, out old) && old.Stamp == stamp) return old.Words; }
      if (info.Length > 120000000) return "";
      string all;
      using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var reader = new StreamReader(stream, Encoding.UTF8)) all = reader.ReadToEnd();
      string words = path.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ? all : Read(all);
      lock (kept) kept[path] = new Kept { Stamp = stamp, Words = words };
      return words;
    } catch { return ""; }
  }
  // Walks the file once. Pictures and sounds are long strings, and are stepped over.
  internal static string Read(string s) {
    var found = new StringBuilder();
    var lists = new Stack<string>();
    string key = null;
    for (int i = 0; i < s.Length && found.Length < 2000000; i++) {
      char c = s[i];
      if (c == '[') { lists.Push(key); continue; }
      if (c == '{') { lists.Push(null); key = null; continue; }
      if (c == ']' || c == '}') { if (lists.Count > 0) lists.Pop(); key = null; continue; }
      if (c == ',') { key = lists.Count > 0 ? lists.Peek() : null; continue; }
      if (c != '"') continue;
      int start = i + 1, end = start;
      while (true) {
        end = s.IndexOf('"', end);
        if (end < 0) return found.ToString();
        int slashes = 0;
        for (int k = end - 1; k >= start && s[k] == '\\'; k--) slashes++;
        if (slashes % 2 == 0) break;
        end++;
      }
      i = end;
      int next = end + 1;
      while (next < s.Length && Char.IsWhiteSpace(s[next])) next++;
      if (next < s.Length && s[next] == ':') { key = end - start < 40 ? s.Substring(start, end - start) : null; i = next; continue; }
      if (key == null || !Written.Contains(key) || end == start || end - start > 200000 || String.CompareOrdinal(s, start, "data:", 0, 5) == 0) continue;
      string value = s.Substring(start, end - start);
      if (value.IndexOf('\\') >= 0) try { value = new JavaScriptSerializer().Deserialize<string>("\"" + value + "\""); } catch { }
      if (value.IndexOf('<') >= 0) value = System.Text.RegularExpressions.Regex.Replace(value, "<[^<>]{1,400}>", " ");
      found.Append(value).Append('\n');
    }
    return found.ToString();
  }
  // Every word has to be somewhere in the name or the contents. Returns a few words around the first one found inside.
  internal static bool Match(string name, string words, string[] wanted, out string around) {
    around = null;
    foreach (string want in wanted) {
      if (name.IndexOf(want, StringComparison.CurrentCultureIgnoreCase) >= 0) continue;
      int at = words.IndexOf(want, StringComparison.CurrentCultureIgnoreCase);
      if (at < 0) return false;
      if (around != null) continue;
      int from = Math.Max(0, at - 14), to = Math.Min(words.Length, at + want.Length + 44);
      while (from > 0 && from < at && !Char.IsWhiteSpace(words[from - 1])) from++;
      around = (from > 0 ? "…" : "") + System.Text.RegularExpressions.Regex.Replace(words.Substring(from, to - from), "\\s+", " ").Trim();
    }
    return true;
  }
}

static class JagoNotes {
  // Companion keeps its notes as ordinary files in the folder named in its settings.
  internal static string Home() {
    try {
      string settings = WorkspaceProgram.Test != null ? Path.Combine(WorkspaceProgram.Test, "Companion settings") : Environment.GetEnvironmentVariable("JAGO_COMPANION_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jago Companion Preview");
      string file = Path.Combine(settings, "preferences.json");
      if (!File.Exists(file)) return null;
      var saved = new JavaScriptSerializer { MaxJsonLength = 45000000 }.Deserialize<Dictionary<string, object>>(File.ReadAllText(file));
      string home = saved.ContainsKey("Home") ? Convert.ToString(saved["Home"]) : "";
      return home != "" && !home.StartsWith(@"\\") && Directory.Exists(home) ? home : null;
    } catch { return null; }
  }
  internal static List<JagoProjectFile> All() {
    var list = new List<JagoProjectFile>();
    string home = Home();
    if (home == null || !Directory.Exists(Path.Combine(home, "Notes"))) return list;
    try { foreach (var file in new DirectoryInfo(Path.Combine(home, "Notes")).EnumerateFiles("*.md", SearchOption.AllDirectories).Take(5000)) if ((file.Attributes & (FileAttributes)0x400000) == 0) list.Add(new JagoProjectFile { Path = file.FullName, Studio = "companion", When = file.LastWriteTime }); } catch { }
    return list.OrderByDescending(p => p.When).ToList();
  }
}
