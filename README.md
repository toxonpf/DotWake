<div align="center">
  <a href="https://github.com/toxonpf/DotWake"><img src="docs/hero.gif" width="960" alt="DotWake — Call Dot by voice. Local wake recognition for Windows."></a>

  <br>

  **[Releases](https://github.com/toxonpf/DotWake/releases)** &nbsp;·&nbsp; [Installation](#installation) &nbsp;·&nbsp; [Build from source](#build-from-source) &nbsp;·&nbsp; [Русский](README.ru.md)

  Windows x64 · Python 3.12 · English / Russian setup · Experimental
</div>

<br>

## Your voice. Your Dot.

Say a phrase such as **“Hey, Dot”** to start a call in the official ChatGPT desktop app. DotWake listens for the phrase locally and brings up a floating companion so the main chat can stay in the background.

<div align="center">
  <table>
    <tr>
      <td align="center"><img src="docs/active.png" width="320" alt="Active call panel with timer, mute and hang up controls"></td>
      <td align="center"><img src="docs/drawer.png" width="320" alt="Expanded call panel menu, including settings"></td>
    </tr>
    <tr><td align="center">Call controls</td><td align="center">Settings and quick actions</td></tr>
  </table>
</div>

- **A phrase of your choice.** Customize the display name and English, Russian or Japanese wake phrase without editing code.
- **Controls at hand.** Timer, mute, hang up, keep-on-top and window recovery.
- **Local by design.** Vosk recognizes commands entirely on your computer. During a call, optional voice microphone control keeps local recognition running; disable it in Settings to release DotWake’s microphone input. Both microphone phrases can be changed in setup or panel Settings. Say “Dot, microphone off” or “Dot, microphone on” (Russian: “Дот, выключи микрофон” / “Дот, включи микрофон”; Japanese: “ドット、マイクをミュート” / “ドット、マイクをオン”). A descending tone confirms mute and an ascending tone confirms unmute. A single low tone means the change could not be confirmed.

## Installation

<div align="center">
  <img src="docs/installer.png" alt="DotWake installer with English and Russian language selection" width="720">
</div>

Windows x64 and the official ChatGPT app with access to Dot calls are required. The offline installer bundles a private Python 3.12 x64 runtime, all three speech models and all Python dependencies. No system Python, internet download or administrator access is needed for DotWake setup.

1. Download `DotWake-Setup.exe` from [Releases](https://github.com/toxonpf/DotWake/releases) when available, or [build it locally](#build-from-source).
2. Choose English or Russian, the installation folder, your display name and an English, Russian or Japanese wake phrase. Optionally enable startup after calibration.
3. Wait for setup to complete. It installs the bundled dependencies and speech models without downloading them. An interrupted setup can be repaired by selecting the same installation folder.
4. Open the desired Dot chat without an active call. Select **Calibrate**. Start the countdown, switch back to the Dot chat, hover over its start-call button without clicking, then confirm the detected button in the same setup window.
5. In the Windows Start menu, open **DotWake → Start listener**. Now say your phrase.

> [!NOTE]
> The initial release is experimental, and the installer is unsigned. You can inspect and build the source rather than disabling Windows security protections.

### Everyday use

<div align="center"><img src="docs/settings.png" alt="Settings expanded inside the floating call panel" width="332"></div>

| Action | Where to find it |
| :--- | :--- |
| Start listening | Start menu → DotWake → Start listener |
| Stop listening | Start menu → DotWake → Stop listener |
| Change name or phrase | Right-click the panel → Settings (inline) |
| Open or restore ChatGPT | Panel menu / Open and minimize |
| Close the panel without hanging up | Right-click the panel → Close panel |

The listener reloads a changed phrase when it returns to its waiting state. Automatic name detection uses an accessible name only if ChatGPT exposes a compatible label; otherwise the manual name is retained.

## How it works

```mermaid
flowchart LR
  A["Microphone"] --> B["Vosk · local recognition"]
  B -- Wake phrase --> C["Windows accessibility"]
  C --> D["Official ChatGPT call"]
  D --> E["Floating panel"]
  E -- Call ends --> B
```

The wake recognizer processes samples in memory without storing or uploading them. The actual conversation happens in ChatGPT, under the app's own audio and network behavior. DotWake can observe Windows audio session metadata to recognize call activity without recording the conversation.

## Known limitations

- A fully closed ChatGPT window may not expose the call's controls. **Open and minimize** can recover access, but the window may briefly appear.
- The native Dot's internal activity is not exposed reliably. The independent graphical companion in this repository is not a mirror of the ChatGPT avatar.
- Access to Dot calls depends on your ChatGPT account and app. DotWake neither grants access nor replaces the official client.
- The installer interface supports English and Russian. Wake recognition supports English, Russian and Japanese; the model follows the configured phrase (for example, **ねえ、ドット**).

## System tray

While the listener is running, its tray icon shows the current status. Right-click for Settings, calibration, the panel or Quit DotWake. You can hide the tray icon in Settings; use the Start menu to restore it. Quit closes only DotWake, not ChatGPT.

## Uninstall

Open Windows Settings → Apps → Installed apps → DotWake → Uninstall. You can keep your wake phrase, name and calibration. The ChatGPT app is not removed.

## Build from source

On Windows, with Git, Python 3.12 x64 and the .NET Framework compiler installed:

```powershell
git clone https://github.com/toxonpf/DotWake.git
cd DotWake
powershell -NoProfile -File .\scripts\BuildInstaller.ps1
```

Output: `dist/DotWake-Setup.exe`. On the first build, the script prepares the public English, Russian and Japanese Vosk models, Python wheels and the official embeddable runtime; later builds reuse cached downloads.

| Path | Purpose |
| :--- | :--- |
| `src/windows/` | WinForms widget and Windows accessibility helpers |
| `src/installer/` | Setup wizard and offline installation |
| `src/runtime/` | Wake recognition, call lifecycle, dependencies and launchers |
| `src/runtime/CallButton.ps1` | Call-button calibration and invocation |
| `scripts/Build.ps1` | Build and stage the desktop runtime in `dist/runtime/` |
| `scripts/PrepareOffline.ps1` | Prepare Vosk models and Python wheels |
| `scripts/BuildInstaller.ps1` | Package and verify the offline installer |
| `docs/` | Screenshots, illustrations and animated previews |
| `tools/GenerateReadmeArt.ps1` | Reproduce the independent README artwork with FFmpeg |



---

<div align="center">
  <sub>DotWake is an independent project, not an official OpenAI product. No proprietary ChatGPT graphics, user settings, voice recordings, logs or calibration data are included. See <a href="THIRD-PARTY-NOTICES.md">third-party notices</a> for the Vosk model and bundled packages.</sub>
</div>

## Updates and microphone feedback

In panel or tray Settings, choose **Check for updates**. DotWake checks this repository’s published releases (including beta builds), downloads only the exact installer asset, and verifies its size and SHA-256 against the GitHub release metadata before offering installation. The in-place installer preserves saved preferences, calibration, local appearance and startup. ChatGPT itself is never terminated. A missing checksum prevents automatic installation. The feedback-volume slider defaults to 35%; 0% silences microphone confirmation tones without changing Windows volume.

Speech diagnostics in Settings or the tray displays unrestricted live transcription and recent speech, the separate command recognizer result, and input level. The full-speech recognizer uses the selected language model only while the window is open and never triggers commands. It is active only while the diagnostic window is open; audio and recognized text are not saved. Turning off voice microphone control hides the two phrase fields and feedback volume.

Japanese speech diagnostics displays readings in hiragana, using the local Janome dictionary. Japanese commands can also be compared by their full kana reading; unknown readings are marked rather than guessed. This changes text readability and command comparison, not the underlying Vosk acoustic model.

Open **DotWake** from the Start menu, desktop shortcut or DotWake.exe in the installation directory. The launcher restarts the listener after a tray exit. Setup keeps application runtime files in the **app** subdirectory and shows a Launch button after updates. Settings use three tabs: Call, Microphone, and App.
