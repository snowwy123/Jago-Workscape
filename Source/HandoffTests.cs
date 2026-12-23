// SPDX-License-Identifier: MIT
using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
sealed partial class WorkspaceWindow {
  // Give the test folder a handoff-only.txt listing studios, and a sample.jagotransfer saved from any studio.
  async Task HandoffTest() {
    var checks = new List<string>();
    try {
      string sample = Path.Combine(WorkspaceProgram.Test, "sample.jagotransfer"), folder = Path.Combine(SharedRoot, "Handoffs");
      Directory.CreateDirectory(folder);
      foreach (string target in File.ReadAllText(Path.Combine(WorkspaceProgram.Test, "handoff-only.txt")).Split(',').Select(t => t.Trim())) {
        string transfer = Path.Combine(folder, Guid.NewGuid() + ".jagotransfer"), job = Path.Combine(folder, Guid.NewGuid() + ".jagohandoff");
        File.Copy(sample, transfer);
        Atomic(job, json.Serialize(new { action = "handoff", target, route = "new", path = transfer }));
        int before = items.Count;
        await OpenHandoff(job);
        if (items.Count != before + 1 || items.Last().studio != target) throw new Exception(target + ": " + status.Text);
        var tab = items.Last();
        await Until(tab, "document.getElementById('suiteDialog')&&document.getElementById('suiteDialog').open&&!document.getElementById('suiteImport').disabled", target + " did not show the transfer");
        await ProbeChild(tab, "document.getElementById('suiteImport').click();window.__workspaceTestResult={ok:true}");
        await Until(tab, "!document.getElementById('suiteDialog').open", target + " did not bring the work in");
        checks.Add(target + " opens a transfer in its own tab and brings it in");
        await CloseChild(tab);
      }
      Atomic(Path.Combine(WorkspaceProgram.Test, "result.json"), json.Serialize(new { ok = true, checks }));
    } catch (Exception e) { Atomic(Path.Combine(WorkspaceProgram.Test, "result.json"), json.Serialize(new { ok = false, error = e.ToString(), checks })); }
    allowClose = true; Close();
  }
  async Task Until(WorkTab tab, string condition, string problem) {
    string last = "";
    for (int i = 0; i < 60; i++) {
      try { await ProbeChild(tab, "window.__workspaceTestResult=(" + condition + ")?{ok:true}:{error:((document.getElementById('suiteStatus')||{}).textContent)||'waiting'}"); return; }
      catch (Exception e) { last = e.Message; }
      await Task.Delay(300);
    }
    throw new Exception(problem + ". " + last);
  }
}
