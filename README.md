<p align="center"><img width="96" height="96" src="docs/dwgql.svg" alt="DWGQL"></p>

# DWGQL

Preview a DWG in Windows File Explorer with **Space**. DWGQL adds a read-only drawing workspace to [QuickLook](https://github.com/QL-Win/QuickLook), with local rendering, layout tabs and a compact inspection ribbon.

[Download the Windows plugin](https://github.com/alazycomputer/DWGQL/releases/latest) · [Try the interactive floor plan](https://alazycomputer.github.io/DWGQL/) · [Report an issue](https://github.com/alazycomputer/DWGQL/issues)

## Install

1. Install QuickLook for Windows. DWGQL requires .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Download the `.qlplugin` from Releases. With QuickLook running, select the package in Explorer, press **Space**, choose **Install**, then restart QuickLook.
3. Select a local `.dwg` file and press **Space**. DWGQL registers for DWG only, at priority 30. The blue and mint D mark identifies this preview.

## Inspect a drawing

| Tool | Action |
| --- | --- |
| Zoom Fit / Extents | Frame the main drawing with Home. Use Shift+Home for all geometry. |
| Window / Pan | Drag a box around a detail, or drag the canvas. Wheel zoom and middle-button pan are also available in the interactive view. |
| Layers | Filter by name, click to show or hide, Shift-click to isolate, or use the target icon to zoom to a layer. Restore returns to the original visibility. |
| Distance | Pick two points for an approximate 2D distance and X/Y differences in current drawing units. Click again to restart. There is no object snapping or paper viewport scale correction. |
| Lineweight | Toggle display of authored lineweights. |
| Canvas | Choose White, Cream, Deep, Grey or OLED Black for this session. Saved thumbnails retain their original colors. |
| Layouts | Switch between Model and available sheets along the bottom. Scroll over a long row of tabs. |
| Clean Screen | Use the upper right button or Ctrl+0 to collapse the ribbon and status area. |
| Saved | Switch between the stored thumbnail and the live view. |
| Escape | Leave the active inspection tool. With no tool active, Escape or Space in the viewer requests that QuickLook close. |

All layer and display changes stay in the preview. The website uses a separate interactive SVG illustration and does not read DWG files.

## Rendering and limits

MLightCAD and LibreDWG run locally in WebView2. A bounded read looks for the DWG's embedded PNG while the interactive view loads. Saved images can be stale or missing. Files over 16 MiB require **Load drawing**. Above 64 MiB only the saved preview is attempted. Initial render timeouts are 60 seconds for automatic loads and 90 seconds for larger drawings. A sampled memory guard can stop complex renders. Use Stop to cancel.

The default engine does not resolve external drawings. Proxy objects, fonts, hatches, leaders, paper-space viewports and other entities may be missing or approximated. A warning cannot detect every omission. Check measurements and plotted output in the original CAD application.

### Optional CADImport support

If the supported [QuickLook CADImport](https://github.com/emako/QuickLook.Plugin.CADImport) v1 is already installed under the user's QuickLook plugins directory, select **CADImport** or **Compare**. Comparison follows the interactive layout and allows independent zoom. CADImport supplies a 1500 × 940 snapshot. Wheel to magnify, left-drag to pan and double-click to fit. Changing the layout or background regenerates the snapshot. Layer, distance and lineweight tools apply to MLightCAD.

The optional helper checks the installed wrapper's hash before loading it. This integration depends on that build's wrapper fields. It runs separately with the current user's file permissions and can follow external references. Use trusted drawings only. No CADImport binaries or licenses are supplied. Check your own rights to use the installed renderer.

## Build and test

Use 64-bit Windows with PowerShell 7, a current .NET SDK, .NET Framework 4.8 and Node.js with npm.

```powershell
npm.cmd ci --ignore-scripts --no-audit --no-fund
./build-plugin.ps1
```

The build fetches the pinned [QuickLook.Common reference](lib/README.md) if absent, verifies the downloaded hash, and writes the plugin under `dist/`. QuickLook supplies the runtime copy. The packaging script checks versions, native loaders, viewer assets and archive contents. It does not install anything into QuickLook.

These Windows PowerShell STA checks use your own trusted files. Pick a drawing with visible layers for the inspection tests. Add `-Compare -Palette` to the smoke test if the supported optional plugin is installed.

```powershell
powershell.exe -NoProfile -STA -File tests/smoke.ps1 -DrawingRoot C:\Drawings -Names Plan -Controls
powershell.exe -NoProfile -STA -File tests/workspace.ps1 -Drawing C:\Drawings\Plan.dwg
powershell.exe -NoProfile -STA -File tests/guards.ps1 -DrawingRoot C:\Drawings -Names Plan
```

Test images and WebView profiles stay under `tests/out/`. Keep confidential drawings and captures out of public issues and commits.

## Source and credits

DWGQL is an independent project, unaffiliated with Autodesk. Its QuickLook integration builds on the approach used in [Rhino3DQL](https://github.com/alazycomputer/Rhino3DQL). See [LICENSE](LICENSE) for the GNU GPL v3. The plugin includes library notices in LICENSES. Windows and CAD font files are never bundled.

- [MLightCAD viewer 1.9.0](https://github.com/mlightcad/mlightcad/tree/v1.9.0)
- [LibreDWG converter 3.16.31](https://github.com/mlightcad/realdwg-web/tree/v1.16.31/packages/libredwg-converter)
- [LibreDWG Web 0.9.16 source and build instructions](https://github.com/mlightcad/libredwg-web/tree/v0.9.16) including the pinned jsmn submodule. Clone recursively.
- [Exact dependency versions and integrity hashes](package-lock.json)
