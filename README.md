<p align="center"><img width="96" height="96" src="docs/dwgql.svg" alt="DWGQL"></p>

# DWGQL

Preview a DWG in Windows File Explorer with **Space**. DWGQL adds a read-only drawing workspace to [QuickLook](https://github.com/QL-Win/QuickLook), with local rendering, layout tabs and a compact inspection ribbon.

[Download the Windows plugin](https://github.com/alazycomputer/DWGQL/releases/latest) · [Try the interactive floor plan](https://alazycomputer.github.io/DWGQL/) · [Report an issue](https://github.com/alazycomputer/DWGQL/issues)

## Work from another computer

[DWGQL v0.7.3](https://github.com/alazycomputer/DWGQL/releases/download/v0.7.3/DWGQL-source-v0.7.3.zip) includes the viewer, the WPF host, the CADImport adapter, the website and tests. [View the v0.7.3 screenshots](https://alazycomputer.github.io/DWGQL/#screenshots).

Open `alazycomputer/DWGQL` in a GitHub-connected Codex environment, or clone it locally. [AGENTS.md](AGENTS.md) maps the source and verification steps. No previous PC, sibling repository, local drawing or AutoCAD installation is needed for development.

```sh
git clone https://github.com/alazycomputer/DWGQL.git
cd DWGQL
npm ci --ignore-scripts --no-audit --no-fund
npm run check
```

Use Node.js 24. If Codex has already checked out the repository, start at the npm commands. These tests and the viewer build run on Linux, macOS and Windows. The [Windows build workflow](.github/workflows/build.yml) runs on pushes to main and pull requests. Full plugin packaging and live preview checks require Windows. The first build needs network access to download dependencies.

## Install

1. Install QuickLook for Windows. DWGQL requires .NET Framework 4.8 and the [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
2. Download the `.qlplugin` from Releases. With QuickLook running, select the package in Explorer, press **Space**, choose **Install**, then restart QuickLook.
3. Select a local `.dwg` file and press **Space**. DWGQL registers for DWG only, at priority 30. The blue and mint D mark identifies this preview.

## Version and updates

Click the version number beside **Drawing** to check GitHub immediately. This bypasses cached results, including failed checks. The result reads **Up to date**, **Local build is newer** or **Check failed**. If a newer stable release is available, the adjacent **GitHub** button turns green and reads **Plugin update available**. Use that button to open the release page, then download and install the package using the steps above. In narrow previews, hover over the icons for details.

On opening a preview, the Windows host checks the public GitHub releases API in the background. Previews share the result for 15 minutes, five minutes after a failure, or one minute if the installed build is ahead of GitHub. Each manual check refreshes that shared result. The request carries no drawing data, filenames or paths. Offline previews work normally. Set the environment variable `DWGQL_DISABLE_UPDATE_CHECK=1` and restart QuickLook to disable automatic checks. You can still check manually.

## Inspect a drawing

DWGQL uses four ribbon tabs. **Home** groups navigation, layers, measurement and display tools. **View** adds zoom controls and the navigation bar toggle. **Inspect** puts measurement and layers first. **Drawing** shows file information and engine details. Double-click a tab to minimize the ribbon, or use the chevron at the right.

The preview supports a limited set of read-only commands. Click the command line and press Enter after typing an alias. Use the menu at the left of the line to browse commands. Press Up for the last command.

| Shortcut | Action |
|---|---|
| LA / LAYISO / LAYUNISO | Open Layers, isolate a layer, or restore original visibility |
| DI / P | Distance or Pan |
| F3 / Shift during Distance | Toggle Object Snap / temporarily pick a free point |
| Z / ZE / ZF / ZP | Zoom Window, Extents, Fit or Previous |
| ZI / ZO | Zoom in or out |
| LW / F7 | Toggle lineweights or the planar display grid |
| Ctrl+9 / Ctrl+0 | Toggle command line or Clean Screen |

### Ribbon and canvas

| Tool | Action |
| --- | --- |
| Zoom Fit / Extents | Frame the main drawing with Home. Use Shift+Home for all geometry. |
| Window / Pan | Drag a box around a detail, or drag the canvas. Wheel zoom and middle-button pan are also available in the interactive view. |
| Layers | Filter by name or visibility, click a bulb to show or hide, Shift-click to isolate, or use the magnifier to zoom to a layer. Restore returns to the original visibility. |
| Distance | Pick two points for an approximate 2D distance and X/Y differences in current drawing units. Click again to restart. Object Snap is on by default. The preview does not correct for paper viewport scale. |
| Lineweight | Toggle display of authored lineweights. |
| Canvas | Choose Drafting (default), White, Cream, Deep, Grey or OLED Black for this session. Saved thumbnails retain their original colors. |
| Layouts | Switch between Model and available sheets along the bottom. Use the arrows, scroll over long rows or click the viewport label to list sheets. Returning to a tab preserves its camera. |
| Clean Screen | Use the upper right button or Ctrl+0 to collapse the ribbon and status area. |
| Saved | Switch between the stored thumbnail and the live view. |
| Escape | Leave the active inspection tool. With no tool active, Escape or Space in the viewer requests that QuickLook close. |

All layer and display changes stay in the preview. The website uses a separate interactive SVG illustration and does not read DWG files.

### Object Snap

Choose **Distance** or run **DI** in a 2D view. Hover near an endpoint, midpoint, intersection, quadrant or nearest point. The green marker and label show the point that a click will use. Hover over a circle edge first to acquire its center. Press **F3** or use the **OSNAP** button to toggle snapping. Hold **Shift** to bypass it for a free pick.

### Local DWG references in MLightCAD

The viewer reads relative DWG Xrefs beside the drawing or in subfolders on a fixed local drive. For sibling folders, open **Drawing > Xref root** and choose the common project folder containing the drawing and the references. This reloads the preview and grants access for this preview only. Review the loaded count in the status bar. Missing references leave the host drawing available.

DWGQL does not follow network links or junctions. A local absolute or out-of-root link can resolve to a DWG of the same filename next to the referring drawing. Check the revision before relying on a relocated file. Only DWG model geometry is imported. Nested overlays are excluded and some clipping, proxy objects and child dictionaries may differ from the original.

Each preview allows eight local requests, three levels of nesting, 16 MiB per reference, 24 MiB total and 250,000 referenced entities. Duplicate attachments count separately. Use trusted local projects.

## Rendering and limits

MLightCAD and LibreDWG run locally in WebView2. A bounded read looks for the DWG's embedded PNG while the interactive view loads. Saved images can be stale or missing. Files over 16 MiB require **Load drawing**. Above 64 MiB only the saved preview is attempted. MLightCAD allows 60 seconds for automatic loads and 150 seconds for larger drawings. CADImport snapshots time out after 90 seconds. Use Stop to cancel.

The viewer transfers each input buffer to the decoder and skips unused block thumbnails. Starting at 4 MiB, the main DWG uses batches of up to 2,048 entities for symbol definitions and large model spaces. The decoder exits before each subsequent Xref is parsed. Automatic previews retain a 2,800 MiB memory guard. For files above 16 MiB on 64-bit hosts, each engine can use additional memory up to 6 GiB depending on available physical memory and commit headroom. The guard samples renderer growth or snapshot process memory. It stops an extended load above 2,800 MiB if available headroom falls below 2 GiB. Compare can run both engines at once.

Rotated paper viewports use the DWG view twist. For drawings whose white masks obscure linework, DWGQL initially hides dedicated white mask layers containing only solid ByLayer hatches when the matching base layer is visible. Use **Layers → Restore** to return to the drawing’s original visibility, including any intended masking. This affects only the preview.

Proxy objects, fonts, hatches, leaders, paper-space viewports and other entities may be missing or approximated. A warning cannot detect every omission. Check measurements and plotted output in the original CAD application.

### Optional CADImport support

If the supported [QuickLook CADImport](https://github.com/emako/QuickLook.Plugin.CADImport) v1 is already installed under the user's QuickLook plugins directory, select **CADImport** or **Compare**. Comparison follows the interactive layout and allows independent zoom. CADImport supplies a 1500 × 940 snapshot. Wheel to magnify, left-drag to pan and double-click to fit. Changing the layout or background regenerates the snapshot. Layer, distance and lineweight tools apply to MLightCAD.

The optional helper checks the installed wrapper's hash before loading it. This integration depends on that build's wrapper fields. It runs separately with the current user's file permissions and can follow external references. Use trusted drawings only. No CADImport binaries or licenses are supplied. Check your own rights to use the installed renderer.

## Build and test

Use 64-bit Windows with PowerShell 7, the .NET SDK (tested with 11), .NET Framework 4.8 and Node.js 24 with npm.

```powershell
npm.cmd ci --ignore-scripts --no-audit --no-fund
./build-plugin.ps1
```

The build fetches the pinned [QuickLook.Common reference](lib/README.md) if absent, verifies the downloaded hash, and writes the plugin under `dist/`. QuickLook supplies the runtime copy. The packaging script checks versions, native loaders, viewer assets and archive contents. It does not install anything into QuickLook.

Run `npm test` for the mask, viewport, Xref, snapping and parser regression tests.

See [local comparison tools](tests/benchmark/README.md) for optional batch measurements and report generation.

These Windows PowerShell STA checks use your own trusted files. Pick a drawing with visible layers for the inspection tests. Add `-Compare -Palette` to the smoke test if the supported optional plugin is installed. Use `-AllLayouts` to inspect every sheet, `-LoadLarge` for an explicit large-file load or `-CadOnly` for an independent snapshot. For Xref projects, use `-ProjectRoot` with the common parent directory and `-ExpectRefs` with the number of expected loaded references.

```powershell
powershell.exe -NoProfile -STA -File tests/smoke.ps1 -DrawingRoot C:\Drawings -Names Plan -Controls
powershell.exe -NoProfile -STA -File tests/workspace.ps1 -Drawing C:\Drawings\Plan.dwg
powershell.exe -NoProfile -STA -File tests/guards.ps1 -DrawingRoot C:\Drawings -Names Plan
```

Add `-CheckGitHub` to the workspace test to require a successful live release lookup. Check the installed button separately in QuickLook, which uses its own assembly binding rules.

Test images and WebView profiles stay under `tests/out/`. Keep confidential drawings and captures out of public issues and commits.

## Source and credits

DWGQL is an independent project, unaffiliated with Autodesk. Its QuickLook integration builds on the approach used in [Rhino3DQL](https://github.com/alazycomputer/Rhino3DQL). See [LICENSE](LICENSE) for the GNU GPL v3. The plugin includes library notices in LICENSES. Windows and CAD font files are never bundled.

- [MLightCAD viewer 1.9.0](https://github.com/mlightcad/mlightcad/tree/v1.9.0)
- [LibreDWG converter 3.16.31](https://github.com/mlightcad/realdwg-web/tree/v1.16.31/packages/libredwg-converter)
- [LibreDWG Web 0.9.16 source and build instructions](https://github.com/mlightcad/libredwg-web/tree/v0.9.16) including the pinned jsmn submodule. Clone recursively.
- [Exact dependency versions and integrity hashes](package-lock.json)
