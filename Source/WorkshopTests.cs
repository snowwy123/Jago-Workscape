// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// 3D Workshop as a tab: edits, undo, other tabs, its own window and back, a pair, artwork sent in, saving and closing.
sealed partial class WorkspaceWindow {
  async Task WorkshopTest() {
    var checks = new List<string>(); Action<string, bool> check = (name, ok) => { if (!ok) throw new Exception(name); checks.Add(name); };
    Func<WorkTab, Task> attach = async tab => { Start(tab); for (int i = 0; i < 400 && !tab.attached; i++) { await Tick(); await Task.Delay(100); } if (!tab.attached) throw new Exception("Did not attach: " + tab.studio); await Task.Delay(1200); };
    Func<WorkTab, string, Task> page = (tab, script) => ProbeChild(tab, "(async()=>{const until=async f=>{for(let i=0;i<100;i++){if(f())return;await new Promise(r=>setTimeout(r,50))}throw Error('Waited too long: '+f)};try{" + script + ";window.__workspaceTestResult={ok:true}}catch(e){window.__workspaceTestResult={error:e.message}}})()");
    try {
      foreach (var studio in studios.Keys.ToArray()) { string built = SiblingExe(studio); if (built != null) ChooseStudio(studio, built); }
      PairPicture("workshop-home");
      var tab = Add("workshop"); await attach(tab);
      check("3D opens inside a Workscape tab", GetParent(new IntPtr(Convert.ToInt64(json.Deserialize<Dictionary<string, object>>(ReadShared(Path.Combine(tab.folder, "ready.json")))["handle"]))) == tab.panel.Handle);
      check("It fills the tab", StudioSize(tab) == tab.panel.Size);
      check("A new tab starts without unsaved changes", !await CaptureNeedsSavePrompt(tab));
      PairPicture("workshop-tab");
      await page(tab, "window.liveSentinel=512;window.startCount=JagoWorkshop.project.objects.length;const n=document.getElementById('projectName');n.value='Docked set';n.onchange();document.querySelector('[data-add=box]').click();await until(()=>JagoWorkshop.project.objects.length===startCount+1)");
      check("An edit counts as unsaved", await CaptureNeedsSavePrompt(tab));
      await Tick(); check("The tab carries the project name", tab.page.Text.Contains("Docked set"));
      tabs.SelectedTab = tab.page; Command(tab, "focus", new Dictionary<string, object> { { "active", true } }); Command(tab, "shortcut", new Dictionary<string, object> { { "key", "z" }, { "shift", false } });
      await page(tab, "await until(()=>JagoWorkshop.project.objects.length===startCount)");
      Command(tab, "shortcut", new Dictionary<string, object> { { "key", "y" }, { "shift", false } });
      await page(tab, "await until(()=>JagoWorkshop.project.objects.length===startCount+1)"); checks.Add("Undo and redo reach it from Workscape");
      int pid = tab.process.Id; await Detach();
      check("It can go back to its own window", GetParent(new IntPtr(Convert.ToInt64(json.Deserialize<Dictionary<string, object>>(ReadShared(Path.Combine(tab.folder, "detached.json")))["handle"]))) == IntPtr.Zero);
      await Reattach(tab); await Task.Delay(800);
      await page(tab, "if(liveSentinel!==512||document.getElementById('undo').disabled)throw Error('Set or undo history lost')");
      check("Detaching and returning keeps the same window, set and undo history", tab.process.Id == pid && StudioSize(tab) == tab.panel.Size);
      tabs.SelectedTab = home; await SelectTab(); await Task.Delay(700); check("It rests behind another tab", !tab.active);
      tabs.SelectedTab = tab.page; await SelectTab(); await page(tab, "if(JagoWorkshop.project.name!=='Docked set')throw Error('Set lost')"); checks.Add("It resumes with its set");
      foreach (string name in new[] { "Forest", "Charcoal" }) { Command(tab, "theme", new Dictionary<string, object> { { "name", name } }); await page(tab, "await until(()=>document.documentElement.dataset.theme==='" + name.ToLower() + "')"); }
      Command(tab, "theme", new Dictionary<string, object> { { "name", "Sketchbook" } }); checks.Add("It follows the Workscape appearance");

      var material = Add("material"); await attach(material); BeginPair(material, tab); await SelectTab(); await Task.Delay(1500);
      check("It works side by side", StudioSize(tab) == tab.panel.Size && StudioSize(material) == material.panel.Size); PairPicture("workshop-pair");
      // Material sends a drawing to the open 3D tab through the ordinary Send window's route.
      string sample = "const c=document.createElement('canvas');c.width=c.height=64;const g=c.getContext('2d');g.fillStyle='#b5452c';g.fillRect(0,0,64,64);const id=crypto.randomUUID();chrome.webview.postMessage({type:'jago-suite-send',target:'workshop',route:'" + tab.id + "',text:JSON.stringify({format:'jago-studio-transfer',version:1,id,sourceStudio:'material',sourceProjectId:'probe',name:'Sent swatch',width:64,height:64,seconds:1,frameRate:1,layers:[{id:'a',name:'Sent swatch',blend:'source-over',frames:[{time:0,duration:1,src:c.toDataURL('image/png')}]}],original:null})})";
      int open = items.Count; await page(material, sample); for (int i = 0; i < 30; i++) { await Tick(); await Task.Delay(100); }
      check("Artwork sent to 3D uses the open tab", items.Count == open);
      await page(tab, "await until(()=>document.getElementById('suiteReceive')?.open||[...document.querySelectorAll('dialog[open]')].some(d=>/Sent swatch/.test(d.textContent)))"); PairPicture("workshop-receive");
      await page(tab, "window.before=JagoWorkshop.project.objects.length;(document.getElementById('suiteAccept')||[...document.querySelectorAll('dialog[open] button')].find(b=>/bring|add|import/i.test(b.textContent))).click();await until(()=>JagoWorkshop.project.objects.length===before+1)"); checks.Add("Artwork arrives as a card in the set");
      await page(tab, "document.getElementById('sendToStudio').click();await new Promise(r=>setTimeout(r,500));const d=document.getElementById('suiteDestination');d.value='material';d.dispatchEvent(new Event('change'));const r=document.getElementById('suiteWorkspaceRoute');if(![...r.options].some(o=>/Existing tab/.test(o.text)))throw Error('No open tab offered: '+[...r.options].map(o=>o.text));document.querySelectorAll('dialog[open]').forEach(d=>d.close())"); checks.Add("3D offers the open Material tab when sending");
      EndCompare(); await SelectTab();
      await Task.Delay(1500); int was = tabs.SelectedIndex; await page(tab, "document.dispatchEvent(new KeyboardEvent('keydown',{key:'Tab',ctrlKey:true,bubbles:true}))"); await Tick(); check("Ctrl Tab works from inside 3D", tabs.SelectedIndex != was); tabs.SelectedTab = tab.page; await SelectTab(); await Task.Delay(500);

      await CaptureTab(tab); string saved = ReadShared(Path.Combine(tab.folder, "snapshot.json")); check("The whole set is captured", saved.Contains("Docked set") && saved.Contains("Sent swatch"));
      var document = json.Deserialize<Dictionary<string, object>>(saved)["document"]; string workspace = Path.Combine(root, "Docked.jagoworkspace"), project = Path.Combine(root, "Docked.jago3d");
      Atomic(workspace, json.Serialize(new { format = "jago-workspace", version = 1, tabs = new[] { new { studio = "workshop", name = "Docked set", document } } })); Atomic(project, json.Serialize(document));
      check("Its tab closes", await CloseChild(tab)); items.Remove(tab); tabs.TabPages.Remove(tab.page);
      await OpenWorkspace(workspace); var again = items.Last(); await attach(again);
      await page(again, "const p=JagoWorkshop.project;if(p.name!=='Docked set'||!p.objects.some(o=>o.name==='Sent swatch'))throw Error('Saved workspace lost the set');if(JagoWorkshop.isDirty)throw Error('Reopened set claims changes')"); checks.Add("A saved workspace brings the set back");
      await OpenProject(project); var opened = items.Last(); check("A .jago3d project opens as a tab", opened != again && opened.studio == "workshop"); await attach(opened);
      await page(opened, "if(JagoWorkshop.project.name!=='Docked set')throw Error('Project did not open')");
      if (File.Exists(Path.Combine(root, "surface.jagosurface"))) {
        string inbox = Path.Combine(Path.GetTempPath(), "Jago-Workshop-Inbox"), surface = Path.Combine(inbox, Guid.NewGuid() + ".jagosurface"); Directory.CreateDirectory(inbox); File.Copy(Path.Combine(root, "surface.jagosurface"), surface);
        Atomic(Path.Combine(session, "action-" + Guid.NewGuid() + ".json"), json.Serialize(new { action = "surface", path = surface })); for (int i = 0; i < 5; i++) { await Tick(); await Task.Delay(50); }
        var swatch = items.Last(); check("A Material surface opens a new 3D tab", swatch != opened && swatch.studio == "workshop"); await attach(swatch); await page(swatch, "await until(()=>JagoWorkshop.project.objects.some(o=>o.surfaceMaps));if(JagoWorkshop.project.name==='Balloon party')throw Error('It landed in the example')"); await Task.Delay(500); PairPicture("workshop-surface"); check("The passed file is tidied away", !File.Exists(surface));
      }
      foreach (var left in items.ToArray()) { check(left.studio + " closes", await CloseChild(left)); items.Remove(left); tabs.TabPages.Remove(left.page); }
      Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = true, checks }));
    } catch (Exception e) { PairPicture("workshop-failed"); Atomic(Path.Combine(root, "result.json"), json.Serialize(new { ok = false, error = e.ToString(), checks })); foreach (var tab in items.ToArray()) Command(tab, "close"); }
    await Task.Delay(300); allowClose = true; Close();
  }
}
