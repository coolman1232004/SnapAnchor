# SnapAnchor icon design

The original application mark combines a rounded blue tile, four capture corners and a tilted white pin. A teal corner gives the mark a small accent without adding detail to the central silhouette.

- Editable vector source: `Assets/SnapAnchor-icon.svg` (64-unit grid).
- Application, sidebar and window PNG: `Assets/SnapAnchor-icon-512.png`.
- Application, tray and installer ICO: `Assets/SnapAnchor.ico`, with 16, 20, 24, 32, 40, 48, 64, 96, 128 and 256 px frames.
- Toolbar and navigation vectors: `Resources/ToolbarResources.xaml` (24-unit grid, rounded caps and joins).

Compact, standard and large toolbars use 18, 20 and 22 px glyphs, respectively. Tooltips, localized accessible names, keyboard focus and high-contrast/theme resources remain attached to the existing controls. The blur glyph uses a mosaic, OCR uses a framed text symbol, and save uses a down arrow into a tray.

Regenerate the PNG/ICO assets on Windows without third-party tools:

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\packaging\generate-icon-assets.ps1
```

The renderer supports the SVG primitives used by this mark (rounded rectangle, paths, gradient and rotation); it is not a general SVG importer. `generate-app-icon.ps1` remains a compatible entry point.
Small ICO frames use 32-bit DIB data and alpha masks for Win32 tray consumers; the 256 px frame uses PNG compression.

To render the actual toolbar resources beside the application mark in both themes:

```powershell
$env:SNAPANCHOR_UI_RENDER_ROOT = 'C:\path\to\renders'
.\Tests\Run-Smoke.ps1
```

The resulting `icon-redesign.png` includes a labeled vector catalog and the actual compact button controls. The same workflow also renders the capture toolbar, editable OCR and settings at multiple DPI scales.

The test host enables software rendering without display devices and rejects fully transparent renders. Live GDI desktop capture tests still require access to an active Windows desktop.

For a design sheet that does not require the WPF compositor:

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\packaging\render-icon-preview.ps1 -OutputPng .\icon-design-preview.png
```
