<p align="center">
  <img src="docs/banner.png" alt="ScreenChick" width="100%">
</p>

<p align="center">
  <a href="README.md">Русский</a> · <b>English</b>
</p>

<h3 align="center">Circle it, comment it, press Ctrl+V. The chat knows exactly what you mean.</h3>

<p align="center">Screenshots with marks and notes for AI assistants, consoles and team chats.<br><b>Free and open source: no ads, no subscriptions, no sign-up.</b></p>

<p align="center">
  <a href="https://github.com/EvgLans/ScreenChick/releases/latest"><img alt="Download for Windows" src="https://img.shields.io/badge/Download-for_Windows-FFC400?style=for-the-badge&labelColor=202124"></a>
  <a href="https://github.com/EvgLans/ScreenChick/releases"><img alt="Latest version" src="https://img.shields.io/github/v/release/EvgLans/ScreenChick?style=for-the-badge&label=version&color=F4511E&labelColor=202124"></a>
  <a href="LICENSE"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-5F6368?style=for-the-badge&labelColor=202124"></a>
</p>

<p align="center">
  <img src="docs/demo-en.gif" alt="Animation: on a park's page, marks are placed with a rectangle, an oval, a lasso and a click, an address is redacted, the rest is blurred, the shot is saved to disk, and then two shots with five notes are sent to a chat and to a console" width="100%">
</p>
<p align="center"><sub>The park's page, the chat and the console are made up. The marks, the toolbar, the strip, the settings and everything pasted are real, drawn by the app itself.</sub></p>
<p align="center"><a href="https://www.youtube.com/watch?v=mCw67eFVSpU"><b>▶ Watch it with sound on YouTube</b></a></p>

## How it works

<table>
  <tr>
    <th width="33%">1. Capture</th>
    <th width="33%">2. Mark</th>
    <th width="33%">3. Paste</th>
  </tr>
  <tr>
    <td valign="top"><b>Print Screen</b> freezes the monitor under your cursor. You can change the key in settings.</td>
    <td valign="top">Circle a spot with a rectangle, an oval or a lasso and type a note. Redact, crop or blur whatever shouldn't be seen.</td>
    <td valign="top">Put the cursor in the chat box or the console and press <b>Ctrl+V</b>. The shots go in with their notes. You press Send yourself.</td>
  </tr>
</table>

<p align="center"><img src="docs/overlay-en.png" alt="Capture mode: mark A1 is a rectangle, A2 an oval, A3 a lasso and A4 a pin, and an address is redacted" width="100%"></p>

### Into a chat

The shots and notes go in one message, and stay in the side strip so you can paste them somewhere else too:

<table>
  <tr>
    <td width="78%"><img src="docs/chat-en.png" alt="A chat: the message sent has two shots and notes A1 to A4 and B1, and the assistant replies that it sees both shots and every note"></td>
    <td valign="middle" align="center"><img src="docs/strip-en.png" alt="The side strip with two shots and the Paste, To console and Save buttons" width="190"></td>
  </tr>
</table>

### Into a console

The same Ctrl+V works in Claude Code and other programs in a terminal. No more saving a screenshot and explaining where it is:

<p align="center"><img src="docs/terminal-en.png" alt="A console: [Image #1], [Image #2] and all the notes are pasted, and the agent lists each of them" width="80%"></p>

## Features

| | |
|---|---|
| **Marks of any shape** | A rectangle, an oval, a point-by-point lasso or just a click. Each has a number (A1, A2, B1), so a note says which spot it's about. |
| **Paste into a chat** | Up to 26 shots with notes in one Ctrl+V. They stay in the strip until you clear it, so they can go into another chat too. |
| **Paste into a console** | Ctrl+V or a right click. Claude Code shows the shots as `[Image #1]`. |
| **Blur** | Blurs everything except the marks, as strongly as you choose. |
| **Redact and crop** | The final image is rebuilt from scratch, so the original pixels don't survive under a redaction. |
| **Save to disk** | A plain screenshot without notes, or one with the notes on the picture. |
| **Undo** | Ctrl+Z and Ctrl+Y with no step limit. |
| **Stays out of your way** | Copy something in another program after a shot and Ctrl+V pastes that. The strip's button still pastes the shots. |
| **Updates at a button press** | The app downloads the new version from GitHub, checks it and updates itself. |
| **English and Russian** | The language follows Windows, or you can pick it in settings. |

<p align="center"><img src="docs/blur-en.png" alt="Blur: only the circled button, ducklings, pond on the map and the spot at the pin stay sharp" width="100%"></p>

## Install

Download `ScreenChick-Setup-*.exe` from [Releases](https://github.com/EvgLans/ScreenChick/releases/latest) and run it. You need 64-bit Windows 10 or 11. You don't need admin rights or a separate .NET install: the runtime comes with the installer, and the app installs for the current user only.

<details>
<summary><b>Windows shows a SmartScreen warning</b></summary>
<br>

The installer isn't signed, so Windows may warn you. Click "More info", then "Run anyway". If you'd rather not trust a prebuilt file, build the app from source using the steps below.

</details>

<details>
<summary><b>Updating and uninstalling</b></summary>
<br>

From version 1.5.2 the app updates itself: Settings → Check for updates. It downloads the installer from the latest release, compares its checksum, closes, updates and starts again. "Check for updates at start" tells you about a new version by itself, but only the button ever installs one. A copy built from source isn't updated; the app shows the release page instead.

The app isn't signed, so an antivirus may stop the installer. If it won't let the installer start, the app opens again in its old version, and you can download the new one from the release page.

If you update by hand or uninstall, quit the app from its tray menu first. To remove it, use Apps in Windows Settings. Your settings file in `%APPDATA%\ScreenChick`, temporary files in `%LOCALAPPDATA%\ScreenChick` and the shots you saved stay behind.

</details>

## Where it works

| Where to paste | Shots and text |
|---|---|
| Claude | ✅ |
| ChatGPT | ✅ |
| Google AI Mode | ✅ |
| Telegram | ✅ |
| Claude Code in the classic Windows console | ✅ |
| Claude Code in Windows Terminal and the VS Code terminal | should work, not tested yet |
| WhatsApp, Cursor and others | not tested yet, please report in [Issues](https://github.com/EvgLans/ScreenChick/issues) |

The app has been tested on one Windows 10 PC. Linux and macOS aren't supported, because it's built on WPF and Windows features.

## Using it

The app lives in the tray. Left-click takes a shot, right-click opens the menu with settings and exit. You can turn on autostart in the installer or in settings.

| In capture mode | |
|---|---|
| `1` / `2` / `3` / `4` | mark / redact / crop / blur everything except the marks |
| `1` again | mark shape: rectangle, oval, lasso |
| `Shift` while drawing | an even square or circle |
| mouse wheel | redaction thickness, or blur strength over the slider |
| `Ctrl+Z` / `Ctrl+Y` | undo / redo, with no step limit |
| click a mark | edit or delete it |
| `Ctrl+S` | save to disk without notes (crop, redactions and blur stay); the app asks where |
| `Ctrl+Shift+S` | the same with the notes on the picture |
| `Enter` | done, the shot goes to the strip |
| `Esc` | exit without saving (press twice if you've made edits) |

A mark and the shot's letter stay out of the area you circled. They only end up inside it when there's no room around it.

<details>
<summary><b>Lasso</b></summary>
<br>

- Each click places a point, and straight lines join the points. A click on the first point, a double click or `Enter` closes the area.
- `Shift` turns the line level, upright or diagonal. `Backspace` removes the last point, `Esc` cancels the lasso.
- While the lasso is selected, click a mark's number to open that mark.

</details>

<details>
<summary><b>Blur</b></summary>
<br>

- `4` or the Blur button blurs everything except the marks. The slider in the toolbar, or the mouse wheel over it, changes the strength. A mark made by a click keeps a clear circle around it.
- The blur shows right away and stays on the shot everywhere: in chats, in a console and when saved.
- Blurred text can sometimes be recovered, especially when the blur is weak. Redact passwords and personal data instead: no original pixels survive under a redaction, and none get into the blur around it.

</details>

<details>
<summary><b>Pasting into a console</b></summary>
<br>

- A console only accepts text, so shots are written to temporary files, and their paths and your notes are pasted into the console. Claude Code shows such paths as `[Image #1]`.
- Everything is pasted on one line, and the app never presses Enter. Line breaks in notes become spaces, so the console can't take them for Enter.
- In the classic console a right click pastes the shots too, if you haven't copied anything since. If text is selected in the console, a right click copies it, as always.
- The app recognizes the classic console and Windows Terminal by itself. If the console is inside another program, such as VS Code, put the cursor there and press "To console" in the strip.
- If a console runs as administrator, Windows keeps ordinary programs out of it and hides key presses there from them. Choose "Restart as administrator" in the tray menu or turn on "Run as administrator" in settings. Windows asks you to confirm every such start. If you don't need administrator rights, it's easier to open a regular console: Claude Code works in it.
- It doesn't work over SSH, because the files are on your computer.

</details>

<details>
<summary><b>Saving to disk</b></summary>
<br>

- In capture mode, use `Ctrl+S`, `Ctrl+Shift+S` or the Save button. The strip's Save button writes all the shots at once.
- Notes sit next to their marks and don't cover anything. If there's no room, the note goes below the picture.
- The app asks where to save every time and suggests `Pictures\ScreenChick`. You can change that folder in settings. If the strip has several shots, you pick one folder for all of them, and files already in it are never overwritten.

</details>

<details>
<summary><b>How Ctrl+V behaves</b></summary>
<br>

- While the strip is empty, Ctrl+V works as usual.
- While the strip has shots, Ctrl+V pastes them into any window, as many times as you like.
- If you copy something after taking a shot or pasting, Ctrl+V pastes what you copied. The shots stay in the strip, and its Paste button still works.
- A console is the exception: if you copied something in the console itself, Ctrl+V there still pastes the shots. Claude Code copies whatever you select with the mouse by itself, so otherwise the shots would get lost. In that case a right click pastes the shots once, and text again after that.
- If you switch windows during a paste, it stops so your shots don't land in the wrong place. The strip stays as it was, but shots that already went in get pasted again if you retry.
- If a chat doesn't accept all the shots, increase the pause between images in settings.
- Ctrl+V isn't intercepted in windows running as administrator. That's how Windows security works. Running ScreenChick as administrator helps: from the tray menu or with the checkbox in settings.

</details>

## Privacy

- There is no telemetry. The app goes online only when you press "Check for updates" or "Update" in settings, or if you turned on the check at start there (it's off by default): it asks GitHub for the latest version and downloads the installer. Nothing about you or your shots is sent. All network code is in [`Updater.cs`](src/ScreenChick/Updating/Updater.cs).
- Shots are kept in memory and disappear when you clear the strip or quit. They only reach the disk if you save them yourself or paste them into a console.
- For a console, shots are written to `%LOCALAPPDATA%\ScreenChick\console`. While running, the app deletes files older than a day by itself, and "Delete temporary files" in settings deletes them right away. It doesn't touch the shots you saved.
- The program inside the console may keep its own copy of the picture. ScreenChick has no control over that.
- Shots stay out of the Windows clipboard history (Win+V) and its cloud sync.
- For the capture key and Ctrl+V to work, the app installs a global keyboard hook. It sees every key press, but only acts on those two and records nothing. While the strip has shots, the mouse is hooked the same way, and it only acts on a right click in a console. The app also learns that the clipboard has changed, but doesn't read it. You can check this in [`KeyRouter.cs`](src/ScreenChick/Input/KeyRouter.cs) and [`RightClickRouter.cs`](src/ScreenChick/Input/RightClickRouter.cs). Because of this hook, antivirus software may be wary of the app.

<details>
<summary><b>Building from source</b></summary>
<br>

You need the .NET 10 SDK.

```
dotnet test
dotnet run --project src\ScreenChick
```

The installer is built with Inno Setup 6 and lands in `dist`:

```
winget install --id JRSoftware.InnoSetup -e --scope user
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

Setting `SCREENCHICK_PREVIEW_DIR=<folder>` while running the tests also writes PNGs of the windows, rendered offscreen. That's where the pictures on this page come from. `installer\make-animation.ps1` builds the animation.

</details>

## License

[MIT](LICENSE). The installer includes the .NET runtime from the .NET Foundation and Microsoft; its licenses are in the `licenses` folder next to the installed app. The installer is made with [Inno Setup](https://jrsoftware.org/isinfo.php).
