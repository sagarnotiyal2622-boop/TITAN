# TITAN

Maintained by [@sagarnotiyal2622-boop](https://github.com/sagarnotiyal2622-boop)

[![Download TITAN for Windows](docs/download.svg)](https://github.com/sagarnotiyal2622-boop/TITAN/releases/latest/download/TITAN.exe)

[Release notes and SHA-256](https://github.com/sagarnotiyal2622-boop/TITAN/releases/latest) · [Source ZIP](https://github.com/sagarnotiyal2622-boop/TITAN/archive/refs/heads/main.zip) · [हिंदी कमांड गाइड](docs/TITAN-HI.md)

A transparent Windows assistant for voice and keyboard. TITAN helps plan your day, remember details, open files and apps, explain a subject with visual cards and operate controls in other windows with your permission.

## New in 1.1.0

[हिंदी गाइड](docs/SYSTEM-HI.md) · [Windows installer](https://github.com/sagarnotiyal2622-boop/TITAN/releases/latest/download/TITAN-Setup.exe)

Settings → System includes performance profiles, resource alerts and daily backups. Use Ctrl+Alt+S for window help, Ctrl+Alt+C for local clipboard help and Ctrl+Alt+End for emergency stop. Local explanations require a compatible local model. Online vision requires explicit approval and a compatible provider. Each user should set up their own account and keys.

## Start

<img src="docs/commands.svg" width="100%" alt="Say Hey Titan, try YouTube kholo, or press Ctrl+Alt+Space to type.">

Download **TITAN.exe** above and open it on Windows 10 (version 2004 or later) or Windows 11, x64. The portable app unpacks into **%LOCALAPPDATA%\Titan\runtime** on first launch. No .NET installation is needed for this download. The source ZIP is for developers.

On first launch, **TITAN Settings → AI** opens. Under **Google Gemini**, paste your [Gemini API key](https://aistudio.google.com/apikey) into **Key** and press **Enter**. To reopen this page, type “settings”. Built-in commands and the mode switch work without a key.

## Talk and type

The dock has shortcuts to **History**, **API**, **Accounts** and **Studio**. History shows the most recent 100 local voice and text messages. **Actions** contains the separate activity record. The type bar supports Enter to send, Escape to close, and Up or Down to recall earlier requests.

For Hindi voice commands, choose **Voice → Speech recognition → Hindi**. Use **Automatic** when switching between English and Hindi. GPU recognition is optional and requires Vulkan and .NET 10. The app falls back to CPU speech if the worker cannot load. For local greetings and media try “हेलो”, “यूट्यूब खोलो”, or “यूट्यूब पर अरिजीत सिंह चलाओ”. Playback depends on the browser's accessible results. After music starts, say “Hey Titan” again to begin a new request.

**Connections** opens WhatsApp Web, Amazon India and Swiggy in a separate Edge profile. Sign in directly on each site. Check the recipient and message before approving a send. For purchases, select delivery and payment on the checkout page, then ask TITAN to review the order. Approval can place a real order. If the result is unclear, check the site before retrying. Page changes may prevent automation.

**Studio** exports a separate file through FFmpeg. With a CapCut project in front, select the clip and playhead position before asking TITAN to split, undo or import. These commands use the default shortcuts. See the [Hindi command guide](docs/TITAN-HI.md).

The browser worker requires Node.js, npm and Edge. The build installs the pinned Playwright Core dependency. Offline AI models, translation packs, personal account sessions and API keys are separate from the source and Windows release. This PC mode uses a local llama.cpp server with a compatible GGUF model. The optional Hindi translation helper uses Python 3.11, CTranslate2, SentencePiece and the Argos English-Hindi model.

Click the energy core or the microphone to talk. Drag the core to move it. Right-click it to toggle the dashboard. **Controls → Center** resets both positions.

Enable **Settings → Voice → Wake word** to use **Titan** or **Hey Titan**. Detection happens on the PC and keeps the microphone active until you switch it off. Push to talk is available without wake detection. TITAN understands English, Hindi and Hinglish.

Say **“हिंदी में बोलो”**, **“Speak English”** or **“Match my language”** to choose the language for voice replies. This also works offline through **Settings → Voice → Spoken replies**. The separate Windows Speech Recognition toolbar is unnecessary. Local voice can use the optional Hindi Piper model in `%LOCALAPPDATA%\Titan\models\audio\vits-piper-hi_IN-rohan-medium-int8`. It uses the standalone eSpeak NG tool in %LOCALAPPDATA%\Titan\tools\espeak-ng for Hindi pronunciation. Both are optional per-user components. Without them, TITAN uses the other installed voices.

| Action | Shortcut |
| --- | --- |
| Start or stop talking | Ctrl+Alt+V |
| Type a request | Ctrl+Alt+Space or the fallback Ctrl+Alt+I |
| Show or hide the cockpit | Ctrl+Alt+H |
| Dismiss and stop speaking | Ctrl+Alt+X |
| Accept or decline a pending request | Ctrl+Alt+Y or Ctrl+Alt+N |
| Emergency stop until you type “resume” | Ctrl+Alt+End |

Try “what’s my plan today”, “remember that I film on Sundays”, “open Notepad” or “explain black holes visually”.

## Energy core

The emerald ring is standard mode. Say **Titan mode on** or **Founding Titan mode** to hold advanced mode. The ring opens into a luminous eye with branching discharges and crystalline plates. Say **Titan mode off** or **standard mode** to release it. Complex reasoning can also trigger a temporary transformation.

**Settings → Behaviour** has crimson and gold colour options and a reduced-motion setting.

## Data and models

Memory, history, keys and logs live under `%LOCALAPPDATA%\Titan\data`. Keys use Windows account encryption. Online requests go to the provider you select. Review [privacy and permissions](docs/SECURITY.md) before connecting accounts.

This desktop package includes wake detection, noise reduction, multilingual speech recognition with Whisper small and speech output through Windows. Larger optional models are available under **Settings → Offline**. GPU features depend on available NVIDIA hardware and memory. Video tools use FFmpeg and FFprobe.

## Build and verify

Source builds use the .NET 10 SDK, Git for Windows and the Windows desktop runtime. Tests also use Node.js and FFmpeg. From Git Bash in a new checkout, run the following.

```bash
bash scripts/get-models.sh small
bash run.sh --build-only
bash test.sh
```

PowerShell 7 runs `./scripts/package.ps1` to build the standalone installer. The small voice models must already be present.

[Architecture](docs/ARCHITECTURE.md) · [Design](docs/DESIGN_SYSTEM.md) · [Integrations](docs/INTEGRATIONS.md) · [Contributing](CONTRIBUTING.md) · [MIT licence](LICENSE) · [Third-party licences](docs/THIRD_PARTY_LICENSES.md)
