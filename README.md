<p align="center">
  <img src="Assets/SnapAnchor-icon-512.png" width="104" alt="SnapAnchor icon">
</p>

<h1 align="center">SnapAnchor</h1>

<p align="center">
  <strong>Capture it. Keep it in sight.</strong><br>
  A fast, local-first screenshot, annotation, OCR, pinning, and recording tool for Windows.
</p>

<p align="center">
  <img alt="Windows 10 and 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows">
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet">
  <img alt="Current version" src="https://img.shields.io/github/v/release/coolman1232004/SnapAnchor?color=292524">
  <img alt="Local first" src="https://img.shields.io/badge/privacy-local--first-57534E">
  <img alt="MIT license" src="https://img.shields.io/badge/license-MIT-E7E5E4">
</p>

SnapAnchor keeps the whole capture workflow close to the screen: select a region, annotate it in place, copy or save it, pin it above other windows, extract text locally, or record the selected area. No account is required and recognition runs on the computer.

> [!IMPORTANT]
> SnapAnchor is an independent project. It does not contain Snipaste code, branding, icons, assets, or reverse-engineered internals, and it is not affiliated with or endorsed by Snipaste.

## Highlights

| Capture | Annotate | Pin and organize | Recognize and record |
|---|---|---|---|
| Region, window, UI element, active window, full screen, delayed, fixed-size, and scrolling capture | Shapes, arrows, lines, pencil, marker, text, blur brush, eraser, magnifier, undo/redo, and editable objects | Always-on-top pins, groups, multi-select, click-through, opacity, zoom, transforms, titles, shade, locking, and session restore | Offline OCR, selectable text inside pins, QR/barcode reading, MP4/GIF recording, pause/resume, review, trim, keep, or discard |

Other useful capabilities include:

- Configurable global hotkeys and per-application hotkey exclusions
- Physical-pixel, mixed-DPI multi-monitor capture
- Pixel-exact native pins with source-preserving linear rendering and exact physical-pixel zoom steps
- Rollback-safe scrolling capture with feature-matched seams and sticky-header tolerance
- HDR-display colour correction and cached UI-element detection
- Hot-start local OCR with contrast preprocessing and rotated-text detection
- Searchable local history with favourites, tags, recycle bin, and repeat-last-region
- PNG, JPEG, and WebP export, quick save, auto-save, printing, and copy-as-file
- English, Simplified Chinese, and Traditional Chinese interfaces
- Configurable capture and annotation toolbars in Compact, Standard, or Large sizes
- Privacy exclusions for SnapAnchor and selected applications during captures and recordings
- Crash recovery, atomic settings, pin-session backup, update verification, and installer rollback
- Command-line actions for capture, recording, pinning, drawing, history, settings, and whiteboards

## Quick look

| After capture | Pins dashboard | History |
|---|---|---|
| Movable toolbar beside the selection (annotate, copy, pin, save, OCR, record) | Grouped pin manager with denser thumbnails | Searchable local history with favourites first |

Press **Print Screen**, drag a region and press **Enter** to copy. The toolbar moves above or beside the region when there is no space below it.

## Working with 3.0

| Where | Shortcut | Action |
| --- | --- | --- |
| Workspace | **Ctrl+K** | Search commands such as **Arrange pins**. Type a few words, then press **Enter**. |
| Capture selection | **Ctrl+K** | Recognize the selected image and show relevant actions for the result. |
| OCR review | **Ctrl+K** / **F8** | Find a tool or jump to the next low-confidence word and inspect a magnified crop. |
| Capture selection or History | **Ctrl+Shift+E** | Open Export studio. In History, Ctrl-click several still images first to export a batch. |

**Export studio** can resize images, frame them and add a watermark. Choose PNG, JPEG or WebP for separate files or PDF for one document with a page per screenshot. A History batch can contain up to 40 megapixels in total. With sensitive text masking enabled, review every page before exporting. OCR can miss details. Use **Review masks** in OCR to correct a mask by hand.

**Remember export settings** saves one reusable preset, including the quick-save folder option and optional clipboard copy for a single image. Check the preview and press **Export** to write files. Private captures skip the saved watermark and start with quick-save and clipboard copy off.

**Pins and recording** support arranging pins per monitor, snapping nearby pins together and optionally folding pins at the top edge. For scrolling capture, start at the first row you want and select the moving list without fixed headers or footers. The default follows the list until scrolling stops, with a safety limit of 500 frames. Press **Esc** or **Stop** to finish early. The old default of 12 frames switches to automatic mode on upgrade. Set a manual cap under **Settings → Capture** if needed. You can inspect and adjust joins in a single image. Very large captures prompt for a folder and save consecutive numbered PNG files, then copy the file list to the clipboard. Optional recording guides show the pointer and held Ctrl, Alt and Shift keys. They skip window-only MP4 recordings.

**History indexing** is off by default. When enabled, it runs OCR locally on new saved screenshots up to 16 megapixels and stores the text in History. Private captures bypass History. A busy queue may skip images. Turning indexing off leaves previously recognized text in place.

**Local assistant** requires a separately installed Ollama service at `http://127.0.0.1:11434` and an installed local model. Enter its name in the assistant. Text tasks send the displayed text to this service when you choose **Run locally**. **Describe image** sends the original screenshot and requires a vision model. Use a trusted service with local models and check the result before sharing it.

## Download and install

Use the [latest GitHub release](https://github.com/coolman1232004/SnapAnchor/releases/latest) for ready-to-run builds. Do not download the automatically generated source-code archive unless you intend to compile SnapAnchor yourself.

### Windows installer

1. Download `SnapAnchor-Setup-win-x64.exe` from the latest release.
2. Open it and follow the setup wizard.
3. Choose the install location and optional Desktop/Start Menu shortcuts.
4. Leave **Launch SnapAnchor** selected on the final page if you want to start immediately.

The installer places SnapAnchor under `%LOCALAPPDATA%\Programs\SnapAnchor` by default and registers a normal Windows uninstaller.

<details>
<summary>View the four installer steps</summary>

| Welcome and terms | Install location and shortcuts |
|---|---|
| ![SnapAnchor setup welcome](packaging/published-setup-previews/setup-step-1.png) | ![SnapAnchor setup options](packaging/published-setup-previews/setup-step-2.png) |

| Installation progress | Finish and launch |
|---|---|
| ![SnapAnchor setup progress](packaging/published-setup-previews/setup-step-3.png) | ![SnapAnchor setup complete](packaging/published-setup-previews/setup-step-4.png) |

</details>

### Portable version

1. Download `SnapAnchor-Portable-win-x64.zip` from the latest release.
2. Extract the entire ZIP to a writable folder.
3. Open the extracted folder and run `SnapAnchor.exe`.

The package is self-contained; a separate .NET installation is not required. Portable copies update in place from official GitHub releases: SnapAnchor verifies the ZIP, retains a rollback backup, replaces the program files after closing, and restarts automatically. No installer or manual re-extraction is required.

### Upgrading from version 1.x

Version 2.0 renames the application to **SnapAnchor**. On first launch, it automatically imports existing local settings, capture history, pinned sessions, diagnostics, and startup registration. The 2.0 portable ZIP includes a hidden, one-release compatibility launcher so an existing 1.x portable copy can update in place; it is removed after the transition. The installer upgrades the previous per-user installation and removes obsolete product files and shortcuts after a successful copy.

The original application data is left intact as an additional fallback. The exact pre-rename source is also preserved by the `pre-snapanchor-v1.2.15` Git tag.

> [!NOTE]
> Current packages are not code-signed. Windows SmartScreen may therefore show an “Unknown publisher” warning. Verify that the file came from this repository's release page and compare its SHA-256 value with `release.json` before running it.

Verify a download in PowerShell:

```powershell
Get-FileHash .\SnapAnchor-Setup-win-x64.exe -Algorithm SHA256
```

## Quick start

| Action | Default shortcut |
|---|---:|
| Capture a region | `Print Screen` |
| Capture and copy | `Ctrl` + `F1` |
| Pin clipboard content | `F3` |
| Restore interaction with click-through pins | `Alt` + `Shift` + `P` |
| Full-screen drawing | `Ctrl` + `Shift` + `D` |
| Record a selected region | `Ctrl` + `Shift` + `R` |
| Colour picker / magnifier | `Ctrl` + `Shift` + `C` |

After starting a capture:

1. Click a highlighted window or drag to select a region. Press **F1** for detailed shortcuts.
2. Before annotating, drag inside the region to move it. Drag a handle to resize it, or use the dotted grip to move the toolbar.
3. Annotate, pin or open **OCR**. You can correct recognized text and copy a selection. Press **Esc** in the OCR panel to return to the screenshot.
4. Press **Ctrl+C** or **Enter** to copy the image, or **Ctrl+S** to save it. Text fields keep their own editing shortcuts.

For a small selection, hold **Ctrl** and scroll up to enlarge the editing surface up to 8× as space permits. **Ctrl+0** or **Esc** restores the original view. Copy and save always use the selected pixel dimensions. Right-click an empty part of the selection for quick actions. Right-click an annotation to manage that object.

Tall regions can move the toolbar to the side. Tools remember colour, size and opacity individually. Choose **Magnifier** to draw a circular detail lens. If an older toolbar configuration hides it, enable it under **Settings → Toolbar**. **Settings → Hotkeys** flags duplicate assignments before saving.

The capture bar shows up to six drawing tools and five output actions. Open **More tools (⋯)** for the rest. Choosing a hidden drawing tool brings it onto the bar while it is active. Custom orders put the first enabled tools first. To keep everything visible, select **Settings → Toolbar → Show all enabled tools on the capture bar**.

The workspace shows the latest six captures. Press **Ctrl+F** to search the full library, or use **View all** for advanced filters. With a gallery card focused, **Ctrl+C** copies it and **Enter** opens it.

Hover over a thumbnail for a larger preview. Press **Space** to preview a focused image. Drag a thumbnail to another app to copy the file. **Ctrl-click** multiple still images and choose **Compare / join**. Compare two images at the same zoom or join a selection vertically or horizontally. Use **Reverse order** to swap the sequence. The selection and the combined output each have a 40-megapixel limit.

- With two images, choose **Highlight changes** for a pixel comparison aligned to the top left. Red marks changed pixels and areas present in only one image. Even a small shift can highlight many pixels.
- In a join or **Grid collage**, drag the thumbnails into order and adjust spacing and alignment. **Style** controls white-edge trimming, padding, corner radius, background and shadow. The shadow reserves at least 24 pixels around the composition. Save the result as a separate PNG or copy it.
- **Settings → Capture** can enable DXGI retry for blank frames and selected display errors. A changed monitor layout may require selecting your region again. Older history entries without layout information are checked against desktop bounds.

Click the tray icon to capture or copy and pin one of the four most recent images. Double-click to open the workspace. Right-click for capture modes, pins, whiteboards, history and preferences.

In **Workspace → More tools**, choose **Continuous capture** to start another selection after copying, saving or pinning. **Esc** dismisses an active tool first. Press it again from selection mode to stop. For sensitive information, start with **Private capture**.

In **Settings**, type a setting name to narrow down the categories. **Restore defaults** prepares a draft. Review it before choosing **Save changes**, or choose **Cancel** to discard it.

### Working with recognized text

- Correct text in the OCR editor. Select a passage to copy it or copy the entire result with no selection.
- Orange boxes on the source flag uncertain readings. Click a marked word to select the text, or place the caret inside recognized text to locate the word. A narrow panel may hide the source preview. **Numbers** focuses on digits, dates and amounts. Verify numbers, currency symbols and identifiers before using them.
- **More → Clean line breaks** joins wrapped text and preserves paragraph breaks. Select part of the text to clean just that passage.
- **Edit table** infers cells from the original word positions. Double-click cells to correct them and use **Copy table** for tab-separated values. Formula-like entries are escaped as text. Edits in the main text box affect ordinary copying.
- **Review masks** suggests black rectangles over possible email addresses, phone numbers, long number sequences and some ID formats. The suggestions can miss sensitive details. Inspect the entire image and drag over missed details. **Undo** removes the last mask. Choose **Copy masked image** or **Save masked PNG** to create a flattened image with opaque black pixels. The original remains unchanged.

### Optional translation

**More → Translate text** opens a review window with the selected OCR text or the entire result. Translation requires a running [LibreTranslate-compatible service](https://docs.libretranslate.com/guides/api_usage/) with the desired language models. The installer includes no translation server or translation models. The initial endpoint is `http://127.0.0.1:5000/translate`. Change the destination language, review the text, then choose **Translate**. A remote HTTPS endpoint requires confirmation for every request. Only the text, translation parameters and any entered API key are sent. The image stays on the device. Private capture accepts only a loopback IP address. Use a local service you trust. To preview translated lines on the screenshot, keep the original OCR text intact and use a server that accepts an array of strings in the `q` field.

On a focused pin, press **Ctrl+C** to copy selected OCR text or, with no text selected, the image. **Ctrl+S** saves the image. Use **E** to annotate, **C** to crop and **R** to recognize text or codes. Right-click to find the same actions and open **Pin options** for locking, thumbnails and click-through.

With OCR enabled, drag across words to select text. Double-click the pinned image or the OCR image preview to close the pin. Double-clicking in the editable text box still selects a word.

Pinned images support mouse-wheel resizing (including while their toolbar is open), `Ctrl` + wheel opacity, right-click tools, and double-click close. Preferences can change the hotkeys, toolbar layout, output folders, OCR defaults, pin behaviour, recording options, and capture hints.

## Privacy

**Private capture** skips SnapAnchor history, automatic saves and automatic OCR copying. Manual saves and anything you copy can persist in files or clipboard history. In ordinary capture mode the original image and OCR text can remain in history even after you copy a masked version.

Region history saves the selected area and its coordinates by default. Enable **Settings → History → Keep a full desktop image with each region capture** only if you need surrounding context. Changing this option leaves existing history files in place.

SnapAnchor is designed to work locally:

- SnapAnchor stores screenshots, history, pins, OCR results and recordings locally. Using web search or a remote translation service sends the text you choose to that service.
- OCR uses bundled Tesseract language data; images are not uploaded for recognition.
- There is no SnapAnchor account, telemetry service, or cloud storage dependency.
- Opening links recognized from QR codes is always an explicit user action.
- Update checking is optional and uses the configured HTTPS release feed.

Review the code and third-party components before using SnapAnchor in a sensitive or regulated environment.

## Build from source

Requirements:

- Windows 10 version 1809 (build 17763) or later, x64
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- PowerShell 5.1 or later

Clone the repository, then run:

```powershell
dotnet restore .\SnapAnchor.csproj
dotnet build .\SnapAnchor.csproj -c Release -p:Platform=x64
dotnet run --project .\SnapAnchor.csproj -c Release -p:Platform=x64
```

Run the regression suite:

```powershell
.\Tests\Run-Smoke.ps1
```

The default regression suite tests live desktop capture. If the Windows session cannot read the desktop, run the built recognition smoke executable with `--skip-screen-read` for a partial check. This skips the GDI and DXGI desktop probes. Run the full suite on an interactive desktop before publishing.

Create the portable ZIP and installer:

```powershell
.\packaging\Build-Packages.ps1
```

Generated packages are written to `dist\`. That directory is intentionally excluded from Git and should be uploaded as GitHub Release assets.

## Command-line examples

```powershell
SnapAnchor.exe capture --delay 3 --size 1280x720 --ratio 16:9 --cursor
SnapAnchor.exe capture-copy
SnapAnchor.exe pin
SnapAnchor.exe record
SnapAnchor.exe history
SnapAnchor.exe whiteboard
SnapAnchor.exe transparent-whiteboard
```

Supported command routes include `capture`, `capture-copy`, `pin`, `record`, `draw`, `history`, `settings`, `whiteboard`, `transparent-whiteboard`, and `exit`.

## Repository layout

```text
Assets/       Application icons and visual assets
Controls/     Reusable WPF controls
Models/       Settings, history, pin, OCR, and annotation models
Services/     Capture, recording, OCR, persistence, and platform services
Windows/      Capture, pin, preferences, history, and support windows
Tests/        Regression and layout smoke tests
packaging/    Portable and installer build source
tessdata/     Bundled offline OCR language data
```

Build outputs, local backups, diagnostics, personal settings, and signing certificates are deliberately ignored.

## Project status

SnapAnchor is a substantial working application, but it is still an independently developed project. Before treating a release as production-ready, test the features you rely on across your monitor scaling, Windows version, audio devices, and security software.

Suggested next areas include additional automated UI interaction coverage, signed releases (when a certificate is available), reproducible release automation (GitHub Actions workflow scope), and more real-world mixed-monitor testing. Capture and pin toolbars support keyboard focus (F6) and screen-reader names; still captures use GDI first with optional DXGI Desktop Duplication recovery.

## Issues and contributions

- Use a **bug report** for reproducible problems and include the SnapAnchor version, Windows version, display scaling, and exact steps.
- Use a **feature request** for new workflows or improvements.
- Do not attach private screenshots, recordings, OCR output, configuration files, or logs without reviewing them for sensitive data.

SnapAnchor is open-source software released under the [MIT License](LICENSE). Contributions are welcome when they follow [CONTRIBUTING.md](CONTRIBUTING.md).

## Third-party software

SnapAnchor uses Tesseract, ZXing.Net, ScreenRecorderLib, SkiaSharp, and their transitive components. Their licenses and notices remain the property of their respective authors. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

---

<p align="center">Built for fast visual reference work without an account, subscription, or cloud dependency.</p>
