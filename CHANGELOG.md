# Changelog

## [Unreleased]

## [3.0.2]

- Double-click the image to close a pin, including selectable OCR text, long pins and the image preview in the OCR editor. Drag to select text.
- Scroll to the end by default, detect short final scrolls and ignore changing values on stationary lists. Review why capture stopped and keep large results in consecutive parts.
- Includes the 3.0.1 updater fixes. SnapAnchor retries temporary file access failures up to three times, prevents overlapping checks and gives clearer error messages.

## [3.0.1]

- Prevent overlapping update checks from Settings, the tray and scheduled checks.
- Retry temporarily locked files and Windows access errors up to three times during updates.
- Distinguish network errors, timeouts, permission issues and files in use. Record failed operations and affected paths in local diagnostic logs.

## [3.0.0]

- Search workspace and OCR commands with Ctrl+K. Inspect uncertain words with F8, edit masks and preview translated lines over the source image.
- Open Export studio with Ctrl+Shift+E for framed screenshots, watermarks, saved export settings, batch resizing, PNG, JPEG, WebP and multipage PDF.
- Arrange visible pins by monitor, snap neighboring pins together and optionally collapse top-edge pins.
- Preview scrolling captures, correct individual joins and optionally show the cursor halo and modifier keys when recording.
- Optionally index new screenshots locally for history search. Use installed Ollama models for text cleanup, translation, summaries or image descriptions.

## [2.7.0]

- Enlarge small selections for annotation with Ctrl + wheel, keep the original output resolution, access actions by right-click and place the toolbar beside tall regions.
- Remember individual pen styles, draw circular magnifiers, preview gallery images on hover and flag duplicate hotkeys before saving.
- Review uncertain OCR words on the source image, recognize numbers, clean line breaks, edit spreadsheet cells and save masked PNG files.
- Compare pixels, drag to reorder a collage, trim white edges and customize spacing, alignment, background, padding, corner radius and shadows.
- Translate selected text through a user-provided LibreTranslate endpoint with explicit confirmation for external requests.
- Retry busy clipboard writes, validate the last capture against display changes and extend opt-in DXGI recovery to selected GDI device failures.

## [2.4.0]

- Add private and continuous capture. Full desktop context images are now opt-in for region history.
- Share an editable OCR panel across captures and pins. Copy spreadsheet cells or review suggested email and phone masks, draw extra masks and copy the covered image.
- Preview with Space, drag captures into other apps, compare two images at a shared zoom or join several vertically or horizontally.
- Open recent captures from the tray, search settings and review default settings before saving.
- Compact annotation controls, dismiss active tools with Escape and show brief copy and save feedback.

## [2.2.3]

- Shorten the capture bar with a More tools menu, preserve custom ordering and shortcuts, and offer a setting to show all enabled tools.
- Group capture preferences by task and fit both toolbar lists side by side on smaller windows.
- Put copy, annotate, crop, recognize and save at the top of the pin menu. Ctrl+C copies selected text or the image, Ctrl+S saves and C crops.
- Apply the same always-on-top state to all selected pins.

## [2.2.2]

- Focus the workspace on recent captures, with direct access to the full history, inline search, keyboard shortcuts and visible copy feedback.
- Restore single-click window capture, simplify capture hints, keep the magnifier out of the completed selection and move selected regions by dragging.
- Use one copy workflow for Enter, Ctrl+C and the toolbar, support Ctrl+S, and keep annotation tools and undo/redo indicators in sync.
- Keep OCR above annotations, let users correct and copy selected text, and restore the capture when the OCR panel closes.

## [2.2.1] - 2026-10-07

- Introduce an original blue capture-and-pin app icon, multi-size Windows ICO, and a coordinated rounded toolbar/navigation icon set with larger, clearer glyphs.
- Place capture toolbars above or beside edge selections when there is no room below, measure annotation properties together, and keep the complete group on one monitor.
- Enable the capture toolbar drag grip and wrap tools on narrow displays so covered parts of a full-screen capture can be reached.
- Fix double text-box padding, stale settings field widths after resize/tab changes, and compact font/size selectors; keep complete ARGB values visible.
- Restyle selectable OCR actions and highlights with the current theme, place the selection bar above text, and support Ctrl+A, Ctrl+C and Ctrl+Shift+C.
- Add an editable, responsive OCR text view with cached results, selection-aware copy/search/link actions and automatic recognition after changing language.
- Include focused desktop regression checks, English/Chinese localization, and 100–200% settings renders in the smoke workflow.

## [2.2.0] - 2026-10-07

- Replace the introductory dashboard with a Windows 11 style workspace, recent captures and consistent sidebar navigation for pins, history and settings.
- Share the real history view between the workspace and library, with responsive image cards, a selected-item command bar, accessible focus and secondary actions in menus.
- Reorganize all ten settings categories into a readable sidebar layout, preserve explicit save/cancel behavior and protect unsaved edits during navigation.
- Add system, light and dark appearance modes, shared application/toolbar resources, high-contrast support and ARGB color pickers that preserve transparency.
- Align OCR and recording review controls with the application style, retain all capture tools and add localized screen-reader labels.
- Add isolated WPF checks for navigation, history filters, recycle/restore, settings persistence, themes, colors, three languages and constrained/DPI layouts.

## [2.1.31] - 2026-10-06

- Merge settings changes by field so old editor/pin windows preserve newer preferences; cache capture settings and debounce annotation style saves.
- Recover pin sessions from a previous generation when a PNG is corrupt; coalesce saves and reuse unchanged PNG encodings.
- Store annotation revisions before committing the history index, retaining a complete recovery version and cleaning obsolete revisions.
- Load history in pages of 60 with debounced search, background thumbnails, a bounded cache and width/height limits for long captures.
- Stitch scrolling captures incrementally on a background worker with cancellation checks and a 64 MiB output-pixel budget.
- Encode GIFs in the background using actual frame durations, cumulative delay rounding and reusable pixel buffers.
- Move capture exports, annotation saves, recording imports and pin refresh persistence off the dispatcher; refresh only the selected screen region.
- Reuse unchanged annotation visuals and append live stroke points; bound undo/redo history by count and estimated memory.
- Initialize each OCR engine once, reuse OCR input between segmentation passes, limit concurrent work and discard stale UI results.
- Add isolated regression tests for settings conflicts, corrupt PNG recovery, failed document commits, long thumbnails, GIF timing and annotation rendering.

## [2.1.30] - 2026-07-27

- Fixed the whiteboard crash caused by sending logical inline text (`Run`) through WPF's visual-tree traversal.
- Accessibility and keyboard toolbar discovery now safely handles both visual elements and non-visual logical content.
- Extended the whiteboard regression probe to exercise its toolbar accessibility setup.

## [2.1.29] - 2026-07-27

- Prevented the disabled colour picker / magnifier from flashing for one frame at the upper-left corner of another monitor when capture starts.
- Added a regression check that requires the magnifier visual to start collapsed before the capture overlay is rendered.

## [2.1.28] - 2026-07-27

- Centralized application, installer, package, documentation, and release-manifest version metadata.
- Hardened installed and portable updates with mandatory SHA-256 verification, pending-package revalidation, Windows-build compatibility checks, and visible signing status.
- Added committed GitHub CI for release builds, smoke/localization tests, dependency auditing, and release-metadata validation.
- Refreshed window and UI-element detection caches on a bounded lifetime so moved windows and dynamic controls do not retain stale outlines.
- Added a versioned settings migration that preserves legacy color-magnifier choices.
- Replaced non-event asynchronous lifecycle APIs with awaitable tasks and made shutdown cleanup resilient to session-save failures.
- Split update policy, annotation overlay/command handling, and regression checks into focused components to reduce UI-controller and smoke-runner responsibilities.

## [2.1.27] - 2026-07-24

- **Pin + Show toolbar:** right-click on the pin image opens the **same context menu** as without the toolbar
- Context menu offers **Hide toolbar** while editing; closing the overlay restores normal pin interaction

## [2.1.26] - 2026-07-24

- **Mixed-DPI dual-monitor pin toolbar:** overlay spans the full virtual desktop (no per-monitor thrash when dragging between laptop and external)
- Pin drag with **Show toolbar** uses physical HWND moves instead of WPF Left/Top DPI conversion
- **Double-click** on the pin image still closes the pin while the annotation toolbar is open
- Capture / pin toolbars **clamp to a single physical monitor** so bars no longer split across vertical multi-monitor seams

## [2.1.25] - 2026-07-24

- **P0/P1 polish:** properties toolbar matches primary chrome; capture toolbar sits snug under the selection
- DXGI multi-adapter binding for hard full-screen captures; layout extracted to `CaptureOverlayWindow.Layout.cs`
- Annotation interiors of callouts/numbers no longer block nested drawing tools
- Long-capture alignment skips sticky-header band for more reliable seams
- Hotkey conflicts show a tray balloon with Preferences guidance
- History: favourites first, search focuses on open
- Pin manager: denser thumbnail cards
- Recording failures show actionable tips (region / audio / format)
- README quick-look table and version badge

## [2.1.24] - 2026-07-24

- **Annotation / capture toolbar polish:** compact Snipaste-like chrome (~32–34 px)
- Even icon size (16 px strokes, consistent weight) and 4–6 px gaps
- Cool light surface (`#F8F9FA`), subtle border, 6 px corners, soft drop shadow
- Clear hover / active states; keyboard focus without layout jump
- Shared frame style for capture action bar and annotation primary toolbar

## [2.1.23] - 2026-07-24

- **Code-judo follow-up to P2 review:** still capture is **GDI-first**; DXGI only retries when opted in and GDI looks mostly blank
- Prefer DXGI preference defaults **off**; label clarifies retry-on-blank behaviour
- Shared `AccessibilityService.TryHandleToolbarNavigation` (F6 / arrows) used by capture, annotation, and pin windows
- Annotation tool keys live on `AnnotationToolbarCatalog.ToolForKey`
- Shared `CaptureService.DrawCursor`; single finalize path (normalize → HDR → exclusions)
- Detection highlight path moved to `CaptureOverlayWindow.Detection.cs`
- Smoke: GDI and DXGI-opt-in capture budgets + tool key map

## [2.1.22] - 2026-07-24

- **P2 quality / trust:** keyboard accessibility for capture and pin toolbars (F6 focuses tools, arrows move focus, visible focus ring, screen-reader names from tooltips)
- Annotation shortcuts: R/O/A/L/P/M/B/T/N/W/E/G select drawing tools when not typing
- Prefer **DXGI Desktop Duplication** for still captures (better on some full-screen DirectX apps), with automatic GDI fallback — Preferences → Capture
- Overlay coordinate mapping shared in `CaptureCoordinateService` for mixed-DPI spanning windows
- Expanded smoke tests: overlay HWND mapping, stitch edge cases, DXGI/GDI capture sample, toolbar accessible names

## [2.1.21] - 2026-07-24

- **P1 polish:** clearer first-run tray tip (capture, pin, record, colour picker)
- Capture overlay hints now include a short **How to capture** guide plus shortcuts
- Tray menu reorganised into Capture · Annotate/Record · Pins · Tools (matches README quick start)
- Stronger defaults for new installs / pure-default profiles: annotation includes **Ellipse** and **Line**; capture actions include **OCR** and **Long capture**
- Default capture hotkey is **Print Screen** (aligned with the README)
- README quick-start table lists colour picker and capture-and-copy shortcuts

## [2.1.20] - 2026-07-24

- Detection defaults to **smooth window spotlight** (Snow Shot–like window snap); small UI controls are optional
- Preferences: **Show automatic window detection outline** + separate **Also detect small UI controls inside windows** (default off)
- **Tab** still switches Window / UI-element mode for the current capture session
- Multi-monitor: refresh window list when the cursor crosses displays; use DWM extended frame bounds and inclusive hit-tests
- Smoother hover path with less layout work in window-only mode

## [2.1.19] - 2026-07-24

- Fixed multi-monitor detection: overlay no longer uses WPF `PointToScreen`/`PointFromScreen` across mixed-DPI displays (that broke the notebook panel when another monitor was above it)
- Maps detection geometry through the overlay HWND’s physical `GetWindowRect` so window and UI outlines land on the correct screen
- Smoother hover: UI Automation element walks run on a dedicated low-priority STA worker (never on the UI thread); window rects refresh cheaply when the cursor leaves all cached windows
- Tighter element budgets and less spotlight / magnifier work while moving the mouse

## [2.1.18] - 2026-07-24

- Fixed severe lag when element detection was enabled: capture no longer walks every window's UI Automation tree on open
- Window outlines use a **millisecond** top-level window cache; UI elements load **lazily** for the hovered window only on a background dispatcher priority
- Mouse move does geometry hit-tests only (no live UIA); spotlight layout skips unchanged regions
- Colour magnifier sampling is rate-limited so it no longer competes with detection on every pixel

## [2.1.17] - 2026-07-24

- Fixed window/UI-element detection: hover no longer uses live `FromPoint` (which only hit SnapAnchor's own full-screen overlay)
- Adopts a Snow Shot–style **geometry cache** built when capture starts (top-level windows + UI Automation tree), then pure hit-testing under the cursor
- Detection uses the physical cursor position against cached `GetWindowRect` / Automation bounds for mixed-DPI reliability
- Spotlight highlight and Tab/wheel level cycling continue to work on the rebuilt hierarchy

## [2.1.16] - 2026-07-24

- Added a **Snipaste-style colour picker / magnifier** during capture: red-bordered pixel lens, crosshair, coordinates, RGB/HEX value, and copy hints
- **C** copies the colour under the cursor; **Shift** toggles RGB ↔ HEX (preference remembered)
- Preferences: **Enable colour picker / magnifier** (default on) and a configurable **Colour picker** global hotkey (default `Ctrl+Shift+C`)
- Standalone colour-picker mode from the hotkey, tray menu, or `SnapAnchor.exe color`
- Lens samples the frozen capture bitmap with nearest-neighbor scaling for pixel-perfect, mixed-DPI-safe readout

## [2.1.15] - 2026-07-24

- Window/UI-element detection now uses a **spotlight mask**: the rest of the capture stays dimmed and only the hovered window or control lights up at full brightness
- Detection outline is a clear bright frame with no dark fill over the lit region
- Faster hover detection: spatial result cache, skip full-tree UI Automation walks, window-only path when Tab is in Window mode, and fewer re-queries while the pointer rests on the same target

## [2.1.14] - 2026-07-24

- Drawing tools can annotate **inside** existing rectangles/ellipses again (blur, pencil, marker, nested shapes); filled interiors no longer steal the hit test
- Brush tools always paint; shape borders and the Select tool still move/resize earlier objects
- Window/UI-element hover detection uses `WindowFromPoint` plus live UI Automation under the cursor for more reliable outlines (independent implementation)
- Detection outline refreshes faster while choosing a target
- Save dialogs now pre-fill a **fully expanded** timestamp name (e.g. `SnapAnchor_2026-07-24_15-04-22.png`) instead of leaving `MM-dd_HH-mm-ss` placeholders
- Migrates the legacy default filename template so every date/time token expands

## [2.1.13] - 2026-07-24

- Exposed **Numbered marker** and **Callout** annotation tools in the capture and pin toolbars (already implemented; previously missing from the toolbar catalog)
- Numbered markers are enabled by default for new installs and pure-default profiles; Callout remains available from Toolbar Preferences
- Added optional **RGB colour sampler** under the capture cursor (Preferences → Capture, off by default)
- First-run tray tip now lists capture, pin, and record shortcuts
- Tray menu gains **Capture full screen**, **Whiteboard**, and **Transparent whiteboard**
- Backfilled changelog entries for 2.1.7–2.1.12; refreshed product notes for the SnapAnchor name
- Added a GitHub Actions CI workflow that restores, builds, and runs the smoke suite on Windows

## [2.1.12] - 2026-07-23

- Restored automatic window and UI-element detection outlines after an older migration incorrectly linked them to the capture-dimensions option
- Keeps detection and dimensions as independent preferences
- Keeps pinned-image OCR text selection disabled by default
- Saves the pinned-image **Text selectable (OCR)** right-click toggle as the default for future pins and restarts

## [2.1.11] - 2026-07-23

- Click any previously drawn annotation to select and adjust it while the drawing tool stays active
- Click empty image space to continue drawing new objects; drag a selected object to move it
- Arrow endpoints use directional resize cursors; brush previews hide while hovering a selectable annotation

## [2.1.10] - 2026-07-23

- Paint-style arrow adjustment: drag the start handle (tail), end handle (length/direction), or center handle (move)
- Arrowheads stay aligned while editing; regression coverage for all three controls

## [2.1.9] - 2026-07-23

- Pinned screenshots keep the original bitmap and sample it directly at every display size
- Mouse-wheel zoom uses exact 10% steps with integer physical-pixel window sizes across mixed-DPI monitors
- Native 100% pins stay pixel exact; resized scales use crisp linear sampling
- Zooms around the pointer when it is over the pin

## [2.1.8] - 2026-07-23

- Clearer pinned screenshot text while zooming; native-size pins remain pixel exact
- Resized pins use high-quality resampling; repeated zoom no longer enlarges a cached intermediate frame

## [2.1.7] - 2026-07-23

- Mouse-wheel pin resizing remains available while the pin toolbar is open; `Ctrl` + wheel still adjusts opacity
- Long scrolling capture uses feature-weighted overlap matching, animation settling, sticky-header tolerance, rollback, and smaller-step retries
- HDR displays receive conservative colour correction only when Windows reports HDR as active
- Window and UI-element detection caches Automation geometry for smoother pointer movement
- Local OCR keeps language engines warm, preprocesses low-confidence images, upscales small text, and detects text rotated by 90/180/270 degrees
- Preferences include switches for HDR colour correction and rotated-text detection

## [2.1.6] - 2026-07-22

- Adopted a physical-pixel monitor topology throughout capture, pin placement, recording, OCR, and long scrolling capture
- Declared Per-Monitor V2 DPI awareness explicitly so Windows no longer virtualizes secondary-monitor geometry
- Normalized captured bitmaps to 96 DPI without resampling, preserving every source pixel at native pin size
- Kept capture and pin image surfaces on nearest-neighbor, device-pixel-aligned rendering paths
- Delayed the pinned toolbar's visible layout until its destination monitor DPI and native bounds settle
- Added negative-coordinate monitor, physical-union, DPI-normalization, and live owner-monitor toolbar regression coverage

## [2.1.5] - 2026-07-22

- Stabilized a new pin's physical bounds across several monitor-DPI layout passes instead of accepting Windows' first suggested size
- Made pinned images fill the exact captured native-pixel area and retained precise placement for small captures
- Moved the shadow effect off the screenshot layer so WPF no longer rasterizes and softens the image
- Positioned the pinned-image toolbar from the overlay window's native DPI before its first render, then kept it aligned while DPI settles
- Cancelled automatic placement stabilization immediately when the user starts moving or resizing a pin

## [2.1.4] - 2026-07-22

- Preserved a captured region's physical pixel size and original screen position when it is pinned on a mixed-DPI monitor
- Corrected the zoom badge so native-size pins report 100% instead of 80% on a display set to 125%
- Removed layout-consuming pin borders that subtly rescaled and softened every pinned screenshot
- Switched pinned screenshots to pixel-preserving rendering and reapplied initial native bounds after monitor DPI transitions settle
- Added 125%-scaling, initial physical placement, and pixel-sharp rendering regression coverage

## [2.1.3] - 2026-07-22

- Replaced the cross-desktop pinned-image annotation window with an overlay scoped to the pin's current monitor
- The toolbar viewport now comes directly from that monitor's native pixel bounds and DPI
- Moving a pin across displays rehomes and realigns the overlay on the destination monitor when movement finishes
- Added regression coverage verifying that the overlay exactly matches the owner pin's monitor

## [2.1.2] - 2026-07-22

- Fixed pinned-image toolbar placement on secondary monitors with a different Windows display scale
- Sized the annotation overlay from the physical virtual-desktop rectangle and aligned pins from native window bounds
- Kept pin movement synchronized when the pin and overlay use different DPI scales
- Updated the available, download, ready, and portable-update screens to the dashboard's warm-neutral and charcoal palette
- Added secondary-monitor, mixed-DPI coordinate, virtual-desktop coverage, and update-palette regression tests

## [2.1.1] - 2026-07-22

- Fixed pinned-image annotation gestures passing through the fully transparent edit surface instead of reaching the selected tool
- Re-aligned pinned toolbars from the pin's actual on-screen coordinates, including mixed-DPI placement
- Capture annotation tools can now be clicked a second time to return to an unselected state
- Added live layered-window pointer ownership, pin alignment, and capture toggle-off regression coverage

## [2.1.0] - 2026-07-22

- Long scrolling capture now sends wheel input to the selected underlying window, with a system-input fallback for controls that ignore posted messages
- Long capture now reports when the selected content did not scroll instead of silently returning the original viewport
- Redesigned the dashboard, History, Preferences, capture controls, and pinned-image surfaces with a warm neutral and charcoal palette
- Replaced the application icon with a flat charcoal capture-frame and anchor design that remains legible at taskbar and tray sizes
- Added a direct **Back to SnapAnchor** action in Capture History
- Added localized English, Simplified Chinese, and Traditional Chinese strings plus regression coverage for the new behavior and layout

## [2.0.5] - 2026-07-22

- Pinned-image editing now opens with no annotation tool selected, so the pin can be dragged immediately
- Clicking the currently active annotation tool again returns to pin-move mode
- The annotation surface now moves the original pinned window and keeps its toolbar attached
- Pinned toolbars now use the same measured-width placement calculation as capture toolbars
- Added localized move-mode guidance and regression coverage for placement, movement, toggle-off tools, and lossless editing

## [2.0.4] - 2026-07-22

- Replaced the Text toolbar icon with a clean, plain upright **T** matching the supplied reference
- Replaced the Pin toolbar icon with a rounded, tilted outline thumbtack
- Kept both icons aligned to the shared 18 px vector canvas and compact toolbar states
- Verified the refreshed artwork at compact size through the rendered toolbar regression preview

## [2.0.3] - 2026-07-22

- Pinned-image **Show toolbar** now keeps the original pin as the only visible image
- The annotation layer is transparent and anchored to the original pin instead of opening a replacement image surface
- The toolbar uses the capture-style grip and stays directly beneath the pinned image
- Added an explicit **Cancel** action that closes the toolbar without changing the pin
- Added regression coverage for transparent editing, Cancel visibility, and lossless output

## [2.0.2] - 2026-07-22

- Existing portable folders now remove the obsolete previous-name executable during in-place update or the next SnapAnchor startup
- Added regression coverage for cleaning unmanaged legacy apphosts left by version 2.0.0

## [2.0.1] - 2026-07-22

- Removed the obsolete previous-name executable from the portable ZIP and extracted folder
- Pinned-image OCR now shows an I-beam only over recognized selectable words
- Restored the normal arrow pointer over non-text areas and after leaving recognized text

## [2.0.0] - 2026-07-22

- Renamed the product, executable, installer, portable package, namespaces, assets, local storage, and update channel from SnapPin to SnapAnchor
- Added one-time migration for existing settings, capture history, pinned sessions, diagnostics, and startup registration
- Rebuilt the capture and annotation toolbar around a shared 18 px WPF vector icon system
- Reduced the compact toolbar to a light 34 px surface with restrained shadow, spacing, hover, active, and disabled states
- Retained a verified compatibility bootstrap so existing portable copies can update in place to the renamed executable

All notable user-facing changes should be recorded here. Versions follow semantic versioning where practical.

## [1.2.15] - 2026-07-21

### Added

- Added an explicit **Cancel** action beside Copy and All text for OCR text selections on pinned images
- Escape now cancels the active text selection before it can close the pinned image
- Clicking empty image space clears the current OCR text selection

### Changed

- Cancelling a selection keeps OCR text-selectable mode enabled so another selection can begin immediately

### Validation

- Added a pinned-image UI regression requiring the Cancel selection control
- Full x64 build, three-language localization audit, and smoke-test suite pass with zero warnings or errors

## [1.2.14] - 2026-07-21

### Fixed

- Taskbar-visible SnapAnchor windows now explicitly supply the high-resolution SnapAnchor logo to Windows Shell
- The dashboard, Preferences, History, custom capture, and portable updater no longer fall back to a blank or generic taskbar tile

### Validation

- Added regression checks requiring valid high-resolution window icons on the dashboard and Preferences dialog
- Full x64 build, localization audit, smoke-test suite, and isolated live Windows taskbar review pass

## [1.2.13] - 2026-07-21

### Added

- Added an independent **Check for updates every day** option beside the existing startup check
- Daily checks run at most once per local calendar day and continue while SnapAnchor remains open across midnight
- Manual update checks count toward the daily schedule to avoid an immediate duplicate check
- Added Simplified Chinese and Traditional Chinese translations for the new setting

### Validation

- Added date-boundary, same-day, future-timestamp, default-setting, and Preferences-control regression checks
- Full x64 build, three-language localization audit, rendered About-page review, and smoke-test suite pass with zero warnings or errors

## [1.2.12] - 2026-07-21

### Changed

- Reduced Preferences from 680 x 540 to a compact 620 x 470 logical-pixel layout for better use on scaled and smaller displays
- Reduced tab padding, typography, button padding, field heights, margins, toolbar list sizes, and label-column widths
- Added automatic vertical scrolling to every Preferences tab and horizontal overflow scrolling to the two-column Toolbar page
- Kept Cancel and Save changes fixed at the bottom while tab content scrolls independently

### Validation

- Added a regression requiring all ten Preferences tabs to expose automatic vertical scrolling
- Rendered and reviewed every tab at 620 x 470
- Full x64 build, localization audit, and smoke-test suite pass with zero warnings or errors

## [1.2.11] - 2026-07-21

### Changed

- The default annotation toolbar now follows Snipaste's compact order: Rectangle, Arrow, Pencil, Marker, Blur, Text, and Eraser
- The default capture actions are now Cancel, Pin, Save, and Copy; other supported actions remain available from Toolbar Preferences
- Toolbar Preferences now place Annotation settings on the left and Capture settings on the right
- Existing untouched toolbar defaults automatically migrate to the new layout while custom layouts are preserved

### Validation

- Added exact default-order and settings-column regression checks
- Full x64 build, rendered toolbar review, localization audit, and smoke-test suite pass with zero warnings or errors

## [1.2.10] - 2026-07-21

### Changed

- Capture History now follows SnapAnchor's cool light design instead of the legacy dark window
- Added a spacious header with distinct teal, sky-blue, and coral actions
- Consolidated searching, source/type/date filters, favourites, and recycle-bin controls into a rounded white panel
- Expanded history cards into a responsive three-column layout with larger previews, clearer metadata, rounded surfaces, and pastel action buttons

### Validation

- Added a rendered 1120 x 760 History layout regression with representative three-card content
- Full x64 build, localization audit, history behavior checks, and smoke-test suite pass with zero warnings or errors

## [1.2.9] - 2026-07-21

### Fixed

- Portable updates now retry with administrator permission when Windows unexpectedly denies replacement of an existing application file
- The elevated retry is offered only after the previous version was restored successfully, preventing unsafe retry loops
- Portable update failures now identify whether backup, replacement, or obsolete-file removal failed and name the affected package file

### Validation

- Added regression coverage for safe access-denied retry classification
- Full x64 build, localization audit, updater transaction tests, and smoke-test suite pass with zero warnings or errors

## [1.2.8] - 2026-07-20

### Added

- About page indicator showing whether the running copy is **Portable** or **Installed**
- One-click **Copy version information** action including SnapAnchor version, edition, and process architecture

### Validation

- Added About-page edition and copy-summary regression coverage
- Full x64 build, localization audit, and smoke-test suite pass with zero warnings or errors
- This intentionally small release provides an end-to-end update target for testing the redesigned 1.2.7 portable updater

## [1.2.7] - 2026-07-20

### Added

- Quiet startup update notification with a persistent tray action
- Release-details window showing version, edition, download size, notes, and GitHub link
- Downloaded-size, speed, and estimated-time progress
- Separate **Restart and update** / **Later** decision after verification and extraction
- Visible portable updater with replacement progress and post-update confirmation
- Managed portable-package manifest for safe removal of obsolete application files

### Changed

- Verified downloads and staged portable files are reused after choosing **Later**
- Portable replacement is performed by SnapAnchor's verified staged executable instead of a hidden PowerShell script
- Only the two newest portable rollback copies are retained

### Fixed

- Portable update failures now restore overwritten, deleted, and newly created managed files transactionally
- User-created files beside the portable application are excluded from managed-file cleanup
- Read-only folders trigger elevation before replacement, and insufficient disk space is detected before files change

### Validation

- Successful portable replacement and deliberately failed version validation both covered by real filesystem tests
- Complete x64 release build, localization audit, and smoke-test suite pass with zero warnings or errors

## [1.2.6] - 2026-07-20

### Added

- Cancellable update-download window with percentage, progress status, and a protected preparation phase
- Automated localization-resource, update-dialog, mixed-DPI, portrait-display, remote-session, audio-device, and long-capture tests
- Display/session compatibility details in copied diagnostics

### Changed

- English, Simplified Chinese, and Traditional Chinese text now lives in standard `.resx` resource files
- Capture, annotation, and pinned-image window logic is split into focused partial classes for safer maintenance
- Stale recording-device selections now fall back to the Windows default device

### Fixed

- Remaining rare error and recovery messages are localized
- Tiny or heavily scaled monitor work areas no longer inherit an oversized artificial minimum
- Update downloads can be cancelled safely before installation or portable replacement begins

### Validation

- 481 resource keys aligned across all three interface languages and 425 UI strings audited
- Full x64 release build and smoke-test suite pass with zero warnings or errors

## [1.2.5] - 2026-07-15

### Added

- Application-wide Simplified Chinese and Traditional Chinese interfaces
- Localized tray menus, pin context menus, capture/annotation tools, OCR, recording, history, and update messages
- A localized **Restart now** / **Later** dialog after changing the interface language

### Fixed

- Preferences no longer translates only its tabs while leaving the page content in English
- Traditional Chinese conversion no longer risks an extra character at the end of a window title
- Language changes restart through the single-instance handoff without racing the previous process

### Validation

- Every visible static XAML label is covered by the localization dictionary
- Simplified and Traditional Chinese control tests, visual dashboard/Preferences checks, release build, and full x64 smoke-test suite pass

## [1.2.4] - 2026-07-15

### Added

- True in-place updates for portable SnapAnchor copies
- Automatic portable-package selection, SHA-256 verification, rollback backup, and restart
- Friendly link to the SnapAnchor GitHub page in Preferences

### Changed

- Installed copies continue to update through the guided Windows installer
- The internal `release.json` address is no longer displayed or editable
- Existing custom or empty update-source settings migrate to the official GitHub release channel

### Validation

- Installed/portable mode routing and GitHub asset URL regression coverage
- Release build and complete x64 smoke-test suite pass

## [1.2.3] - 2026-07-15

### Fixed

- The capture toolbar now hides while any of the eight selection handles are dragged
- The toolbar reliably returns and re-anchors below the adjusted capture region when resizing ends
- Annotation properties hide and return with the main toolbar instead of floating separately during resizing

### Added

- Official GitHub update channel enabled by default for new and existing installations
- Manual **Check for updates…** command in the system-tray menu
- Clear GitHub update controls in Preferences, alongside automatic startup checks

### Validation

- Resize-toolbar lifecycle, anchoring, GitHub command, and update-feed regression coverage
- Release build and complete x64 smoke-test suite pass

## [1.2.2] - 2026-07-15

### Added

- Clear labelled Pause, Resume, and Stop controls during recording
- Visible Play/Pause control in the recording review panel
- Discard action with confirmation; discarded recordings are not added to history

### Changed

- Recording review now distinguishes Save trimmed, Keep full, and Discard
- Recording output path is shown before the final save decision

### Validation

- Release build and UI regression suite pass on x64 Windows
- Portable and installer SHA-256 values are emitted in `release.json`

## [1.2.1] - 2026-07-15

- Stabilized the pinned-image OCR selection toolbar during scrolling and double-click selection
- Improved toolbar sizing, visual consistency, and icon synchronization
- Expanded local-first capture, history, annotation, OCR, pin, and recording reliability
