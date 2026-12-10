# Manual checks

CI builds both projects, runs the `Core` tests, and produces the installer and the release zip. It
cannot run Inventor, so the install, the ribbon and the uninstall are checked by hand on a Windows
machine with Inventor 2026 before a release is published.

## Clean-profile install

0. Get the setup from the latest green `build` run's `inventor-drawing-kit` artifact: Actions → the
   run → Artifacts, or `gh run download <run-id> -R HectarPeitar/inventor-drawing-kit -n
   inventor-drawing-kit`. Unzip it; the setup `.exe` is inside. There is no release yet — the first
   function ships with one. The installer is unsigned, so SmartScreen will ask: More info → Run anyway.
1. Close Inventor. Uninstall any previous copy (Add/Remove Programs → RCG Drawing Kit) and answer yes
   to the logs question.
2. Confirm `%PROGRAMDATA%\Autodesk\Inventor 2026\Addins\RCG.DrawingKit*` and
   `%LOCALAPPDATA%\RCG\DrawingKit\` are gone.
3. Run the installer from the release zip. It asks for administrator once, finishes without a reboot
   and registers in Add/Remove Programs as **RCG Drawing Kit**.
4. The install folder
   `%PROGRAMDATA%\Autodesk\Inventor 2026\Addins\RCG.DrawingKit\` holds `DrawingKit.AddIn.dll`,
   `DrawingKit.Core.dll`, `Autodesk.Inventor.Interop.dll`, `DrawingKit.AddIn.X.manifest`, the deps file
   and the PDBs. The manifest `RCG.DrawingKit.Inventor.addin` sits beside it, and its `<Assembly>` is the
   **full path** to `DrawingKit.AddIn.dll`. `stdole.dll` is **not** installed: the interop resolves it
   from `%PROGRAMFILES%\Autodesk\Inventor 2026\Bin\`, where Inventor keeps it.
5. Start Inventor with no document open: the `RCG` tab with the `Drawings` panel and its `Logs` button
   is on the ribbon. Open a part, an assembly and a drawing in turn: the tab is on each of those ribbons
   too.
6. `%LOCALAPPDATA%\RCG\DrawingKit\settings.json` exists, and `logs\` holds a line naming the Inventor
   version. A malformed settings file still loads the add-in and is named in the log.

## Uninstall

1. Close Inventor. Add/Remove Programs → RCG Drawing Kit → Uninstall.
2. The manifest and the assembly folder are gone.
3. The logs question appears. Answer **No**: the logs stay. Reinstall, uninstall again, answer
   **Yes**: `logs\` is gone. `settings.json` is left either way.
4. Start Inventor: no `RCG` tab and no error dialog.
