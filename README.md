# RCG Drawing Kit

An Autodesk Inventor add-in for the drawing package around a model: clean the model's iProperties,
make the drawing, add the revision, set the status, check coverage, open the drawing, export the
package. It grows one function at a time, and a function ships only when the reference project needs
it.

**What it does today:** adds the `RCG` tab with a `Drawings` panel to the no-document, Part, Assembly
and Drawing ribbons. The panel carries one support button, `Logs`, which opens the log folder; there
are no drawing actions yet. It writes a log line per event and reads its settings.

**What it does not do**

- Automatic dimensioning. The API retrieves model dimensions, which is not a dimensioned drawing.
- iLogic rules. The add-in never rewrites a rule.
- Balloons, part-list formatting, DSTV/NC output.
- Anything for Inventor 2024 or older, or any 32-bit install.
- Telemetry. Nothing leaves the machine.

**Supported Inventor:** Inventor 2026, 64-bit. The binary is built against the Inventor 2026 API;
other releases are not tested. It targets .NET 8 because that is the target every Inventor 2026 point
release can host: base 2026 runs add-ins on .NET 8 and 2026.4 on .NET 10, which runs a .NET 8 assembly
fine — a .NET 10 build would silently never load on base 2026.

## Install

There is no download yet: the first function ships with the first release. CI already builds the
installer, so the install and uninstall are checked before that release goes out. When it does:

1. Close Inventor.
2. Run `inventor-drawing-kit-setup-<build>.exe` from the [latest release](https://github.com/HectarPeitar/inventor-drawing-kit/releases).
   It asks for administrator once: the add-in is installed per machine, for every Windows user.
3. Start Inventor. The `RCG` tab with the `Drawings` panel is on the no-document, Part, Assembly and
   Drawing ribbons.

The installer writes the manifest and the assemblies under
`%PROGRAMDATA%\Autodesk\Inventor 2026\Addins\` and registers itself in Add/Remove Programs.

Uninstall from Add/Remove Programs. It asks before deleting your logs; your settings file is left in
place.

## Settings

`%LOCALAPPDATA%\RCG\DrawingKit\settings.json` is created on first start.

| Key | Default | Meaning |
|---|---|---|
| `logFolder` | `%LOCALAPPDATA%\RCG\DrawingKit\logs` | Where the log files go |

A missing file means the defaults. A malformed file is reported in the log, and the defaults are used
so the add-in still loads.

## Logs

One file per day, `drawingkit-YYYY-MM-DD.log`, one line per event. Include the relevant line when you
report a problem.

## Report a problem

Open an issue at <https://github.com/HectarPeitar/inventor-drawing-kit/issues> and include:

- what you did, what happened and what you expected;
- the log line;
- your Inventor release and point release, from Help → About.

For a broken install, include whether the `RCG` tab appears and what
`%PROGRAMDATA%\Autodesk\Inventor 2026\Addins\` contains.

## Build from source

Windows with the .NET 8 SDK:

```
dotnet build DrawingKit.sln -c Release
dotnet test tests/DrawingKit.Core.Tests -c Release
dotnet publish src/DrawingKit.AddIn -c Release -o publish
iscc /DBuildStamp=dev installer\drawingkit.iss
```

The CI workflow runs the build and the tests on `windows-latest`, makes the installer and the release
zip, and prints the zip's SHA-256. Inventor is not installed on CI: the interop assembly comes from the
`Autodesk.Inventor.Sdk` package, and every check that needs a running Inventor is in
[docs/manual-checks.md](docs/manual-checks.md).

`DrawingKit.Core` holds the logic and references nothing from Autodesk; `DrawingKit.AddIn` is the thin
adapter that talks to Inventor.

## Develop against Inventor

No installer is needed to run the add-in. Build it, copy the output into the current user's Inventor
2026 add-in folder, and give it a manifest:

```powershell
dotnet build src\DrawingKit.AddIn\DrawingKit.AddIn.csproj -c Debug
```

The output is plain IL and the interop is the same file on every platform, so a build made on another
machine (or by CI) copies in exactly the same way. Copy everything from
`src\DrawingKit.AddIn\bin\Debug\net8.0-windows\` except the `.xml` into
`%APPDATA%\Autodesk\Inventor 2026\Addins\`, and copy `stdole.dll` there from
`%PROGRAMFILES%\Autodesk\Inventor 2026\Bin\`. Then copy
[`installer\RCG.DrawingKit.Inventor.addin`](installer/RCG.DrawingKit.Inventor.addin) into the same
folder and replace `%ASSEMBLY%` with the **full path** to the copied `DrawingKit.AddIn.dll`.
Close Inventor completely and start it again.

Three things stop the add-in appearing, all seen on the first real side-load:

- **No quotes around the path.** Explorer's *Copy as path* adds them; Inventor treats the quotes as
  part of the file name and cannot find the DLL.
- **One copy of the `.addin`.** The same GUID in `%APPDATA%\...\Addins` and
  `%PROGRAMDATA%\Autodesk\Inventor 2026\Addins` makes Inventor refuse to load it and hide it from
  the Add-ins list.
- **Block.** If Windows tagged the copied files as coming from another computer, Inventor can list the
  add-in with **Block** ticked: Tools → Add-ins, clear Block, tick Loaded.

`.\check.ps1` prints every manifest that carries the GUID, the assembly path and the log when the tab
does not appear.

`.\deploy.ps1` does those copies for you, and `.\deploy.ps1 -Undo` removes them. Nothing here needs
admin, and activation, the ribbon and logging run the same paths the installer uses. The installer
remains the release path: it writes under `%PROGRAMDATA%` for every Windows user and carries the
uninstaller.

## Licence

Apache-2.0; see [LICENSE](LICENSE). `Autodesk.Inventor.Interop.dll` is © Autodesk and is redistributed
under the licence of the Autodesk Inventor SDK package it is built from. The interop's `stdole`
dependency is loaded from Inventor's own `Bin` folder and is not redistributed.

Built by [RCG Solutions](https://rcg-solutions.com/).
