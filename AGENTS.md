# Working on DWGQL

This repository contains the plugin, its offline viewer, build scripts, tests, and the static website. Run commands from the repository root. See README.md for setup and limitations.

## Project map

- `Plugin.cs`, `Drawing.cs`, `DwgPreview.cs`, `RenderBudget.cs` handle QuickLook, file reads, WebView2 messaging, and memory guards.
- `Workspace.cs`, `Ribbon.cs`, `LayoutStrip.cs` implement the WPF UI.
- `web/` contains the viewer source. Modify these files and `build-web.cjs` rather than the generated files under Assets.
- `CadPane.cs` and `bridge/` implement the optional out-of-process CADImport adapter. Normal plugin builds work without CADImport installed.
- `docs/` is the GitHub Pages site. Keep public download links on a published release.
- `tests/` contains Node regressions, Windows integration tests, and optional local comparison tools.

## Verification

- In a fresh checkout, install Node.js 24 and run `npm ci --ignore-scripts --no-audit --no-fund` then `npm run check`. This works without Windows, QuickLook, a drawing, or a local CAD installation. Dependencies must be available to npm.
- On Windows with PowerShell 7 and the .NET SDK, run `./build-plugin.ps1`. This builds the WPF host, helper and web bundle and verifies the archive. On other platforms, use the Windows CI result for packaging. Report whether the live QuickLook UI was tested separately.
- Use Windows PowerShell 5.1 in STA mode for the scripts in tests. Supply trusted DWGs locally. Test guard behavior, layer visibility, navigation, and layouts for changes that affect those paths.
- For a version change, keep AssemblyInfo.cs, QuickLook.Plugin.Metadata.config, package.json, the lockfile root and test package defaults consistent.

## Privacy and runtime boundaries

- Keep preview operations read-only and local. Retain the WebView2 request restrictions, optional helper hash check and memory limits.
- Keep drawings, screenshots, measurements, real project names, font binaries, third-party plugin DLLs, local profiles and credentials out of Git. Use tests/inputs for private files and tests/out for captures.
- If a task needs AutoCAD tools, use AutoCAD MCP Pro (autocad_pro). If unavailable, ask before using another AutoCAD tool. Ordinary builds and viewer tests do not require AutoCAD.
