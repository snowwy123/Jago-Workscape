# Building Jago Workscape

Use Windows x64 and Microsoft Edge WebView2 Runtime. Use the .NET Framework C# compiler for the Windows host.

From this repository, run **Build.ps1** in PowerShell. The wrapper compiles the Windows Forms host and embeds its branding resources. Edit the files under **Source**, then rebuild.

Keep licence notices with redistributed code and binaries.

## Search and backup (0.8)

**Source/ProjectSearch.cs** reads the words people wrote out of project files (names, lettering, notes, descriptions) and Companion notes, on demand and in memory only. **Source/Backup.cs** writes one dated ZIP with a SHA-256 for every file, reads it all back before the file takes its final name, and restores only to a new folder.

## Interface (0.6)

**Source/Home.cs** holds the bar, the Home page, the tab drawing and the appearances. Colours, studio plates, lettering, buttons and menu drawing are in **Source/Look/JagoLook.cs**, which Workscape shares with Companion: edit it in `Jago-Suite/Suite/Look` and run `sync.cjs` there. App icons come from `icons.cjs` in the same folder.

Pass dialogs through `Dressed(form)` before showing them so they take the current appearance. A button whose `Tag` is `go` is the amber next step.

When Workscape runs from its own repository with the other repositories beside it, it opens the studios built there. Installed and portable copies are unaffected.

`Jago-Workscape.exe --test <new folder>` runs the full check against real studios. A file such as `lifecycle-only.txt`, `scrolling-only.txt`, `quick-access-only.txt`, `branding-only.txt`, `manager-only.txt`, `pulse-only.txt` `projects-only.txt` (needs sample projects from every studio in the folder) or `keyboard-only.txt` in that folder picks one part. Set `JAGO_SUITE_ROOT` to a folder inside it so your own workspace is not touched.

`PairSplit.cs` is the divider for pairs and for Companion beside the tabs. It moves both sides as it is pulled. A studio is another program's window, so `ResizeTab` moves it directly and sends the written `resize` command once things are still. `pair-only.txt` in the test folder runs `PairTests.cs`, which pulls the divider between two live studios.

## 3D Workshop in tabs (0.11)

3D Workshop is an ordinary studio here: tabs, pairs, saved workspaces, themes and `.jago3d` projects. `workshop-only.txt` in the test folder runs `WorkshopTests.cs` against real windows. Add a valid `surface.jagosurface` beside it to check the route from Material as well.
