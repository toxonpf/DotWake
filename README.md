<div align="center">
  <img src="docs/banner.svg" alt="DotWake — Say the word. Start a conversation." width="850">

  <p><strong>A local wake phrase and minimal call companion for ChatGPT on Windows.</strong></p>

  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-3478b8?style=flat-square">
  <img alt="Python 3.12" src="https://img.shields.io/badge/Python-3.12-3776ab?style=flat-square">
  <img alt="Local speech recognition" src="https://img.shields.io/badge/Voice-local-579a8a?style=flat-square">
  <img alt="Experimental" src="https://img.shields.io/badge/Status-experimental-d6a55f?style=flat-square">

  [Download](https://github.com/toxonpf/DotWake/releases) · [Installation](#installation) · [How it works](#how-it-works) · [Русский](README.ru.md)
</div>

---

## Your voice. One phrase.

DotWake listens for a configurable Russian phrase on your computer, then starts a Dot call in the official ChatGPT desktop app. A compact floating panel provides quick access to call controls without keeping the main window in front of you.

<div align="center">
  <img src="docs/active.png" alt="Compact call panel" width="332">
  <img src="docs/drawer.png" alt="Expanded panel menu" width="332">
</div>

## Features

| | |
| :--- | :--- |
| **Local wake phrase** | Vosk speech recognition runs locally; the phrase is configurable. |
| **Compact call controls** | Call timer, mute and hang up, with progress indicators. |
| **Customizable companion** | Change the displayed name and phrase in the panel settings. |
| **Background operation** | Optional Windows startup; the listener releases the microphone during a call. |
| **Graceful recovery** | If call controls are unavailable, open ChatGPT or open and minimize it. |
| **No UI replacement** | Uses the official desktop application and Windows accessibility interfaces. |

## Installation

<div align="center"><img src="docs/installer.png" alt="DotWake graphical setup wizard" width="680"></div>

Requirements: Windows x64, the official ChatGPT desktop app with access to Dot calls, Python 3.12 x64, and an internet connection for the initial dependency and model download.

1. Download **DotWake-Setup.exe** from the [Releases](https://github.com/toxonpf/DotWake/releases) page.
2. Choose an installation folder and optionally enable startup with Windows. Setup supports English and Russian.
3. Set your display name and Russian wake phrase, for example **Привет, Дот**.
4. Open the desired Dot chat in ChatGPT. Calibrate the call button as prompted.
5. Open **Start menu → DotWake → Start listener**, then say the phrase.

> The installer is unsigned. Review the source if you prefer to build it yourself. Do not disable Windows security protections.

### Use the panel

- Right-click the panel to access settings, pinning, positioning and closing it without hanging up.
- If you change the phrase, the listener reloads it when it returns to waiting.
- To stop listening, use **Stop listener** in the Start menu.
- Automatic name detection only works if the application exposes a compatible accessibility label; otherwise the manual name is used.

## How it works

```mermaid
flowchart LR
  A["Microphone"] --> B["Local Vosk recognizer"]
  B --> C{"Wake phrase?"}
  C -- Yes --> D["Windows accessibility"]
  D --> E["Official ChatGPT · Dot call"]
  E --> F["Floating call panel"]
  F --> G["Call ends"]
  G --> B
```

The wake listener works with microphone samples in memory. It does not save or upload them. ChatGPT handles the actual conversation using its own normal audio and network behavior. The panel can detect call activity via Windows audio session metadata without recording audio.

## Build from source

Clone the repository, then run the following in PowerShell:

```powershell
git clone https://github.com/toxonpf/DotWake.git
cd DotWake
powershell -NoProfile -File .\BuildInstaller.ps1
```

The Windows .NET Framework compiler builds the native helpers and the installer. The output is **dist/DotWake-Setup.exe**.

| Directory or file | Purpose |
| :--- | :--- |
| `src/` | WinForms panel, Windows call integration and installer |
| `wake_loop.py` | Repeated local voice trigger and call lifecycle |
| `CallButton.ps1` | Call-button calibration and accessibility invocation |
| `BuildInstaller.ps1` | Reproducible installer packaging |

## Known limitations

DotWake is experimental: it depends on the accessibility behavior of the official ChatGPT app. A fully closed application may not expose call controls immediately; the recovery options can briefly show the ChatGPT window. Exact synchronization with the native Dot avatar's internal states is not available. The distributed avatar and icons are independent graphics, and proprietary ChatGPT graphics are not included.

## Privacy and independence

User settings, calibration data, logs, local models and personal graphics are excluded from source control. The project needs neither an OpenAI API key nor a separate voice-service account. It does not grant access to Dot calls that your existing account does not have.

DotWake is an independent community utility, not an official OpenAI product. ChatGPT and Dot are names of their respective owners.