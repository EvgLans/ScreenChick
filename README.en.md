<p align="center">
  <img src="docs/banner.png" alt="ScreenChick" width="100%">
</p>

<p align="center">
  <a href="README.md">Русский</a> · <b>English</b>
</p>

<h3 align="center">Circle it, comment it, press Ctrl+V. The chat gets the point right away.</h3>

<p align="center">Screenshots with numbered marks, notes, visual annotations, and multi-shot collages for AI assistants, terminals, and team chats.<br><b>Free and open source: no ads, no subscriptions, no sign-up.</b></p>

<p align="center">
  <a href="https://github.com/EvgLans/ScreenChick/releases/latest"><img alt="Download for Windows" src="https://img.shields.io/badge/Download-for_Windows-FFC400?style=for-the-badge&labelColor=202124"></a>
  <a href="https://github.com/EvgLans/ScreenChick/releases"><img alt="Latest version" src="https://img.shields.io/github/v/release/EvgLans/ScreenChick?style=for-the-badge&label=version&color=F4511E&labelColor=202124"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-5F6368?style=for-the-badge&labelColor=202124"></a>
</p>

<p align="center">
  <img src="docs/demo-en.gif" alt="ScreenChick animation: numbered marks and notes, pasting into chat and console, curved arrows, shapes, text, watermarks, canvas collage assembly, and stickers" width="100%">
</p>
<p align="center"><sub>The park page, chat, and console are fictional. The editor, toolbar, strip, collage canvas, settings, and pasted output are real — rendered by the app itself.</sub></p>
<p align="center"><a href="https://youtu.be/ZKKjRxGxjYo"><b>▶ Watch the extended version with sound on YouTube</b></a></p>

## How it works

<table>
  <tr>
    <th width="33%">1. Capture</th>
    <th width="33%">2. Annotate</th>
    <th width="33%">3. Paste</th>
  </tr>
  <tr>
    <td valign="top"><b>Print Screen</b> freezes the monitor under the cursor. The hotkey can be changed in settings.</td>
    <td valign="top">Highlight areas with numbered marks and notes, add arrows, shapes, text, watermarks, redact private data, or blur the background.</td>
    <td valign="top">Place the cursor in a chat box or console and press <b>Ctrl+V</b>. All shots and notes go in together; sending remains manual.</td>
  </tr>
</table>

<p align="center"><img src="docs/overlay-en.png" alt="Capture mode: marks A1 rectangle, A2 oval, A3 lasso and A4 pin, with the email redacted" width="100%"></p>

### Into chat and console

Shots and notes paste as a single message and remain in the side strip so the same batch can be pasted into other chats or straight into a terminal (Claude Code and other CLI agents):

<table>
  <tr>
    <td width="78%"><img src="docs/chat-en.png" alt="Chat: sent message with two shots and notes A1–A4 and B1, with the assistant replying"></td>
    <td valign="middle" align="center"><img src="docs/strip-en.png" alt="Side strip with two shots and Paste, To console, Assemble collage, and Save buttons" width="190"></td>
  </tr>
</table>

<p align="center"><img src="docs/terminal-en.png" alt="Console: [Image #1], [Image #2] and every note pasted, with the agent listing each one" width="80%"></p>

### Visual editor & multi-shot collages

Beyond AI annotations, the editor includes drawing tools, watermarks, stickers, and a full canvas mode for combining multiple captures into one crisp image:

<p align="center"><img src="docs/tools-en.png" alt="Editor tools: curved arrow, geometric shape, text, and sticker placed on a screenshot" width="100%"></p>
<p align="center"><img src="docs/collage-en.png" alt="Multi-shot collage assembled on the ScreenChick Brand studio background" width="100%"></p>

## Features

| | |
|---|---|
| **Numbered marks & notes** | Rectangle, oval, point-by-point lasso, or click pin (`A1`, `A2`, `B1`), resizable directly by dragging edges or corners. |
| **Chat & console paste** | Up to 26 shots in one `Ctrl+V` (or right click in classic console). Claude Code recognizes pasted shots as `[Image #1]`. |
| **Lines, arrows & shapes** | Freehand or straight lines, 4 arrow styles (straight or curved with draggable endpoints and bend point), 5 geometric shapes (outline or filled). |
| **Text & stickers** | On-image text with built-in and custom `.ttf`/`.otf` fonts; 25+ vector stickers (including chainable garland & tinsel) plus custom image import. |
| **Color picker & eyedropper** | 2D color square, HEX/RGB input, recent colors list, and a circular `15×15` pixel-loupe eyedropper. |
| **Watermarks** | Single badge stamp (none/circle/square/triangle), single band, horizontal or `45°` diagonal repeating grid with optional blur stripes to deter removal. |
| **Canvas collage builder** | Combine multiple shots with 6 layouts, free dragging/resizing, and 4 backgrounds: solid HEX/RGB, transparent PNG, Brand studio, and Holiday. |
| **Redact, crop, blur & eraser** | Pixel-destructive redaction, resizable/movable crop, outside-marks blur, click-to-delete eraser (`0`), and unlimited `Ctrl+Z` / `Ctrl+Y`. |
| **Flexible UI & audio** | 4-edge dockable toolbar, subtle toggleable feedback sounds, one-click GitHub updates, English and Russian interface. |

<p align="center"><img src="docs/blur-en.png" alt="Blur mode: only the marked areas and pin stay crisp" width="100%"></p>

## Install

Download `ScreenChick-Setup-*.exe` from [Releases](https://github.com/EvgLans/ScreenChick/releases/latest) and run it. Requires 64-bit Windows 10 or 11. No administrator rights or separate .NET install needed: the runtime is bundled, and the app installs for the current user only.

<details>
<summary><b>Windows SmartScreen warning</b></summary>
<br>

The installer is unsigned, so Windows may show a SmartScreen warning. Click "More info", then "Run anyway". Building directly from source is also supported (instructions below).

</details>

<details>
<summary><b>Updating and uninstalling</b></summary>
<br>

- Self-updates live under Settings → Check for updates: the app downloads the latest installer, verifies its checksum, closes, updates, and relaunches. Startup checks are opt-in and disabled by default; installation always requires clicking the button.
- Source-built copies open the release page instead of self-updating.
- Because the installer is unsigned, antivirus software may block it; if so, the previous version reopens automatically and the new installer can be downloaded manually.
- Before updating manually or uninstalling, quit the app from the tray menu. Uninstall via Apps in Windows Settings; settings in `%APPDATA%\ScreenChick`, temporary files in `%LOCALAPPDATA%\ScreenChick`, and saved screenshots remain intact.

</details>

## Where it works

| Target | Shots and notes |
|---|---|
| Claude | ✅ |
| ChatGPT | ✅ |
| Google AI Mode | ✅ |
| Telegram | ✅ |
| Claude Code in classic Windows console | ✅ |
| Claude Code in Windows Terminal & VS Code terminal | expected to work, not yet verified |
| WhatsApp, Cursor, and others | not yet verified — feedback welcome in [Issues](https://github.com/EvgLans/ScreenChick/issues) |

Built specifically for Windows 10 and 11 (WPF + Win32 API). Linux and macOS are not supported.

## Reference guide

ScreenChick lives in the system tray: left click captures the screen, right click opens settings and exit. Autostart can be toggled in the installer or settings.

<details>
<summary><b>Capture mode shortcuts</b></summary>
<br>

| Shortcut | Action |
|---|---|
| `1` | mark (press again to cycle rectangle, oval, lasso) |
| `2` / `3` / `4` | redact / crop / blur everything outside marks |
| `5` / `6` / `F` | line (freehand or straight) / arrow / geometric shape |
| `7` / `8` / `9` / `0` | stickers / text / watermark / eraser (click any element to remove) |
| `Shift` while drawing | even square, circle, or angle-snapped line |
| mouse wheel | brush thickness, sticker size, or blur strength over the slider |
| `Ctrl+Z` / `Ctrl+Y` | unlimited undo / redo |
| `Ctrl+S` / `Ctrl+Shift+S` | save clean image / save with notes drawn on the picture |
| `Enter` | send finished shot to the side strip |
| `Esc` | exit without saving (press twice if edits were made) |

</details>

<details>
<summary><b>Marks, lasso, resizing frames & blur</b></summary>
<br>

- Mark badges and shot letters stay outside the highlighted area unless no surrounding space is available.
- Existing marks and the crop box can be resized from edges and corners; the crop box can also be moved via its center handle or while holding `Ctrl`.
- **Lasso:** clicks place vertices, `Shift` snaps horizontal/vertical/diagonal angles, `Backspace` removes the last point, double click or `Enter` closes the shape.
- **Blur:** softens everything outside marks (click pins keep a sharp circular area). Always use Redact (`2`) for passwords and personal data — redaction rebuilds the image so original pixels do not survive.

</details>

<details>
<summary><b>Arrows, text, stickers, watermarks & collage</b></summary>
<br>

- **Arrows (`6`):** 4 styles (classic, open, double, block) and curved mode. Endpoints and bend handle remain draggable after drawing.
- **Colors & eyedropper:** 2D saturation/brightness square, `HEX`/`RGB` fields, recent colors row, and a circular `15×15` pixel-loupe eyedropper.
- **Stickers (`7`) & fonts (`8`):** alongside built-in vector stickers and fonts, custom PNG/JPG images and `.ttf`/`.otf` fonts can be imported via `+` or settings. Garland and tinsel stickers magnetically snap into continuous chains.
- **Watermarks (`9`):** single stamp (plain or inside a circle, triangle, or square), single band, horizontal grid, or `45°` diagonal grid. Repeating grids include an independent Blur Stripes toggle to make watermark removal difficult.
- **Collage canvas:** available from the strip whenever 2 or more shots are queued. Pick shots, switch between 6 layouts, drag/resize freely, and choose among 4 backgrounds (solid HEX/RGB, true transparent PNG, Brand studio, Holiday). The result opens directly in the editor for further annotations.

</details>

<details>
<summary><b>Console pasting & Ctrl+V behavior</b></summary>
<br>

- **Console:** since terminals accept text only, shots are written to `%LOCALAPPDATA%\ScreenChick\console` and pasted as a single line of paths plus notes (without pressing Enter). Classic console also supports right-click pasting when no text is selected.
- Classic console and Windows Terminal are detected automatically. Embedded terminals (such as VS Code) use the "To console" button in the strip. SSH sessions are unsupported because temporary files are local.
- **Administrator windows:** Windows blocks standard apps from sending input to elevated windows. Use "Restart as administrator" in the tray menu or enable "Run as administrator" in settings (UAC prompts on start).
- **Ctrl+V rules:** behaves normally when the strip is empty; pastes the queued shots repeatedly when non-empty. Copying new content in another app restores normal `Ctrl+V` while keeping the strip intact (the strip's Paste button still works). Inside a console, `Ctrl+V` keeps pasting shots even after mouse selection copies text.
- If a chat misses some images in a batch, increase the paste delay in settings.

</details>

<details>
<summary><b>Saving to disk</b></summary>
<br>

- Use `Ctrl+S`, `Ctrl+Shift+S`, or Save in the editor; the strip's Save button exports all queued shots at once.
- Rendered notes sit beside their marks without covering content (or below the image when space is tight).
- Save folder defaults to `Pictures\ScreenChick` (configurable in settings); existing files are never overwritten.

</details>

## Privacy

- Zero telemetry. Network access occurs solely against the GitHub Releases API when clicking "Check for updates" / "Update" or when opt-in startup checks are enabled (off by default). All network code lives in [`Updater.cs`](src/ScreenChick/Updating/Updater.cs).
- Shots remain in RAM and vanish on strip clear or exit. They touch disk only when explicitly saved or pasted into a console (temporary console files older than 24 hours are purged automatically, with manual cleanup in settings).
- Shots are excluded from Windows clipboard history (`Win+V`) and cloud sync.
- Global keyboard hooks (and mouse hooks for console right-click while shots are queued) listen strictly for the capture key and `Ctrl+V`, recording nothing — verifiable in [`KeyRouter.cs`](src/ScreenChick/Input/KeyRouter.cs) and [`RightClickRouter.cs`](src/ScreenChick/Input/RightClickRouter.cs).

<details>
<summary><b>Building from source</b></summary>
<br>

Requires the .NET 10 SDK:

```powershell
dotnet test
dotnet run --project src\ScreenChick
```

Build the installer into `dist\` (requires Inno Setup 6):

```powershell
winget install --id JRSoftware.InnoSetup -e --scope user
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Set `SCREENCHICK_PREVIEW_DIR=<folder>` during tests to export offscreen PNG previews, `SCREENCHICK_ANIMATION_DIR=<folder>` for README GIF frames, or `SCREENCHICK_VIDEO_DIR=<folder>` for extended video frames.

</details>

## License

[MIT](LICENSE). The installer bundles the .NET runtime from the .NET Foundation and Microsoft (licenses are included in the `licenses` folder next to the installed app). Installer built with [Inno Setup](https://jrsoftware.org/isinfo.php).
