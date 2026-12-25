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

- **A phrase of your choice.** Customize the display name and English or Russian wake phrase without editing code.
- **Controls at hand.** Timer, mute, hang up, keep-on-top and window recovery.
- **Local by design.** Vosk recognizes the wake phrase on your computer; the listener releases the microphone during a call.

## Installation

<div align="center">
  <img src="docs/installer.png" alt="DotWake installer with English and Russian language selection" width="720">
</div>

Windows x64 and the official ChatGPT app with access to Dot calls are required. The offline installer bundles a private Python 3.12 x64 runtime, both speech models and all Python dependencies. No system Python, internet download or administrator access is needed for DotWake setup.

1. Download `DotWake-Setup.exe` from [Releases](https://github.com/toxonpf/DotWake/releases) when available, or [build it locally](#build-from-source).
2. Choose English or Russian, the installation folder, your display name and an English or Russian wake phrase. Optionally enable startup after calibration.
3. Wait for setup to complete. It installs the bundled dependencies and speech models without downloading them. An interrupted setup can be repaired by selecting the same installation folder.
4. Open the desired Dot chat without an active call. Select **Calibrate** and follow the instruction to hover over the start-call button.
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
- Wake recognition and the installer support English and Russian; the model follows the configured phrase.

## Build from source

On Windows, with Git, Python 3.12 x64 and the .NET Framework compiler installed:

```powershell
git clone https://github.com/toxonpf/DotWake.git
cd DotWake
powershell -NoProfile -File .\scripts\BuildInstaller.ps1
```

Output: `dist/DotWake-Setup.exe`. On the first build, the script prepares the public English and Russian Vosk models, Python wheels and the official embeddable runtime; later builds reuse cached downloads.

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