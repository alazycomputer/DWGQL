# Optional local comparison

These tools compare the QuickLook viewer with the separately installed CADImport v1 snapshot engine. They are independent of the plugin build. Keep test results private because screenshots, file names and drawing metadata are embedded in the report.

Use a fresh Windows checkout with a built plugin, WebView2, the supported QuickLook CADImport installation and Python 3.11 or later. Put trusted DWGs you can inspect into the ignored `tests/inputs/` directory. The helper can read external references. Run from the repository root and use a fresh results directory for a new batch.

```powershell
powershell.exe -NoProfile -STA -File tests/benchmark/measure-ml.ps1
python tests/benchmark/measure-cad.py
python tests/benchmark/report.py
```

Open `dist/DWGQL-comparison.html` locally. Timings are in `dist/DWGQL-timings.csv`. The Python scripts use the standard library. Use Windows PowerShell 5.1 for measurement so the JSON files have the expected UTF-16 encoding.

For additional sheet captures and the optional report check, install Chrome and run the following after the two measurement steps. The module also accepts an absolute Chromium executable path via `DWGQL_BROWSER` and an optional font directory via `DWGQL_FONTS`.

```powershell
npm ci --prefix tests/benchmark --ignore-scripts --no-audit --no-fund
python tests/benchmark/layout-ml.py
python tests/benchmark/layout-cad.py
python tests/benchmark/report.py
node tests/benchmark/check-report.cjs
```

For a single viewer probe, use `node tests/benchmark/browser.cjs tests/inputs/sample.dwg tests/out/sample.png`. Set `DWGQL_PROBE` to a trusted local JavaScript bundle to substitute it for the generated viewer during this test.
