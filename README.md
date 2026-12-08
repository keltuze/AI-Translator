# 🌐 AI Translator Control Center

<p align="center">
  <strong>Universal Real-Time AI & Google Translator for Discord (RU / EN / CN)</strong>
</p>

<p align="center">
  <a href="https://github.com/keltuze/AI-Translator/releases/latest/download/AI_Translator.exe">
    <img src="https://img.shields.io/badge/⬇️_DOWNLOAD_NOW-AI_Translator.exe-22c55e?style=for-the-badge&logo=windows&logoColor=white&labelColor=1e293b" height="46" alt="Download AI_Translator.exe"/>
  </a>
  &nbsp;&nbsp;
  <a href="https://github.com/keltuze/AI-Translator/releases/latest/download/AI_Translator_Portable.zip">
    <img src="https://img.shields.io/badge/📦_PORTABLE_ZIP-Download_Archive-5865f2?style=for-the-badge&logo=zip&logoColor=white&labelColor=1e293b" height="46" alt="Download Portable Zip"/>
  </a>
</p>

<p align="center">
  <img src="https://img.shields.io/github/v/release/keltuze/AI-Translator?style=flat-square&color=5865F2&label=Latest%20Release" alt="Release"/>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011-0078D4?style=flat-square&logo=windows" alt="Platform"/>
  <img src="https://img.shields.io/badge/Discord-Vencord%20Integration-5865F2?style=flat-square&logo=discord" alt="Discord"/>
  <img src="https://img.shields.io/badge/AI%20Model-Qwen%202.5%207B%20Instruct-success?style=flat-square" alt="AI Model"/>
</p>

---

<p align="center">
  <img src="https://raw.githubusercontent.com/keltuze/AI-Translator/main/docs/preview.png" alt="AI Translator Control Center Preview" width="740"/>
</p>

---

## 🆕 What's new in v1.3.2

- 🔤 **The 文A button is back** — fixed the broken send-arrow icon that crashed the Translate buttons and made the chat input patch apply to every matching Discord module after a Discord update.
- 🛡️ **Vencord no longer nags to update itself** — the bundled build keeps its own updater disabled, so a stock Vencord update cannot silently replace the translator and remove the plugin.
- 💾 **Nothing is reset** — models, AI settings, Discord profiles and the Vencord settings stay untouched on upgrade.

## 🆕 What's new in v1.3.1

- 📥 **Visible update downloads** — a dedicated window shows the percentage, size, speed and estimated time, with a Cancel button.
- 🔁 **Dropped connections recover** — a stalled download is retried automatically instead of hanging silently forever.
- 🔔 **No more dead buttons** — while an update downloads, the footer shows live progress, and Check for updates reopens the download window instead of doing nothing.

## 🆕 What's new in v1.3.0

- 🪟 **Manual translation is now a separate window** — resizable from every edge and corner, remembers its position and size, and no longer stretches the main window.
- 🧲 **Independent windows** — the main window's ✕ hides only itself to the tray while manual translation stays open; a full exit closes both. The ▣ button restores the main window, and the tray menu has a new Manual Translation item.
- 📌 **10 px snapping** — the two windows snap to each other's edges.
- ✨ **Clearer update prompt** — Check for updates now shows a short changelog digest with Update / Later buttons in the same window.
- 🧹 **Stability pass** — the footer no longer breaks at narrow widths, and resource leaks in clipboard images, HTTP requests, OCR bitmaps and notification timers are fixed.

<p align="center">
  <img src="https://raw.githubusercontent.com/keltuze/AI-Translator/main/docs/manual.png" alt="Manual translation window" width="380"/>
</p>

## 🆕 What's new in v1.2.4

- 🙈 **The 文A toggle now hides every translation** — turning chat auto-translate off removes translation blocks from the chat, including the ones under your own sent messages.
- ⚡ **Instant restore** — turning it back on brings cached translations back immediately, with no new model request.
- 🔁 **Plugin ships with the app** — the Translate AI profile updates together with AI Translator; no separate Vencord reinstall.

## 🆕 What's new in v1.2.3

- 🧹 **No GDI growth while dragging** — splitter fonts are created once instead of on every mouse step.
- 🪟 **Menus release their handles** — 100 consecutive opens keep GDI/USER counts flat.
- 🖼️ **Image translation cleans up** — text-formatting objects and discarded bitmaps are freed.
- ⏱️ **Lighter background work** — process checks run every 2 s instead of every 400 ms.
- 🔔 **Cached tray icons** — no new icon handle per state change.

## 🆕 What's new in v1.2.2

- 🖱️ **Panel follows the cursor** — dragging the divider changes the width one-to-one, without lag or jumps.
- ↔️ **No sticking at the limits** — after hitting the maximum or minimum, dragging back responds immediately.
- 📐 **Main column stays usable** — shrinking the window adapts the panel instead of crushing the status card.
- ✨ **Smoother redraw** — the whole window is no longer repainted synchronously on every drag step.

## 🆕 What's new in v1.2.1

- 🖥️ **Resizable window** — drag any edge or corner; the app remembers the window size.
- ↔️ **Roomier manual panel** — drag the divider to widen the quick-translate panel; its input and output fields grow with the window.
- ✨ **No ghost strips** — resizing and divider dragging redraw cleanly.
- 🏷️ **Cleaner labels** — the "Warhammer · PC" caption no longer clips in a narrow panel.

## 🆕 What's new in v1.2.0

- 🪟 **Redesigned window** — a compact single-screen layout with a clear status card and one primary action per row.
- 🔀 **"On this PC / Google" switch** — the app explains the trade-off in plain words: local AI is private and offline but needs a model; Google works instantly but needs internet.
- 🧭 **First-run wizard** — pick the mode and languages in one step. Skippable, and can be reopened from the ⚙️ menu.
- 🎯 **Honest statuses** — "Start" stays disabled and says "Model required" until a model is downloaded.
- 🔔 **Toasts and tidy menus** — notifications float at the bottom; destructive actions live in the "⋯" menu.

<p align="center">
  <img src="https://raw.githubusercontent.com/keltuze/AI-Translator/main/docs/wizard.png" alt="First-run wizard" width="360"/>
  &nbsp;&nbsp;
  <img src="https://raw.githubusercontent.com/keltuze/AI-Translator/main/docs/google.png" alt="Google mode" width="360"/>
</p>

## ⚡ Highlights

- 🪟 **Detached Manual Translation Window**: A separate, freely resizable window for text and screenshots, with auto language detection, one-click copy, and remembered size and position.
- 🎮 **Two-Way Live Translation**: Incoming chat messages are translated in-place; messages you send are automatically translated to the target channel language upon pressing Enter.
- 🧠 **Smart Local AI (Qwen 2.5 7B Instruct)**: High-speed GPU-accelerated local neural translation with gaming slang, gamer vocabulary, idiom adaptation, and tag protection.
- ⚡ **Google Translate Mode**: Lightweight zero-VRAM mode requiring no local server or model download.
- 🛡️ **Safe 1-Click Discord Integration**: Creates an isolated **Translate AI** Vencord profile without touching your existing `%APPDATA%\Vencord` plugins, themes, or settings. Switch between **Current Vencord** and **Translate AI** at any time and remove only the AI profile when needed.
- 🔄 **In-App Auto-Update**: Check and upgrade the program with one click directly from GitHub Releases without manual file copying.
- 🌐 **Multilingual Interface**: Seamless switching between Russian, English, and Chinese.

## 🚀 Quick Start

1. Download **[AI_Translator.exe](https://github.com/keltuze/AI-Translator/releases/latest/download/AI_Translator.exe)**.
2. Run the application. On first launch the wizard asks **"How should it translate?"** — pick **On this PC** (private, offline, needs a model) or **Google** (instant, needs internet), then choose your languages.
3. Open the **Discord · Translate AI** row and click **Check plugin**. Your current Vencord stays untouched; the app creates a separate **Translate AI** profile.
4. *(Local AI only)* In the **Model** row click **Download model** to fetch Qwen 2.5 7B (~4.4 GB), then click **Start** in the **Engine** row.
5. Launch Discord and enjoy seamless gaming chat translation!

## 📄 License

AI Translator is released under the **Apache License 2.0** — see [LICENSE](LICENSE).
You may use, modify and redistribute the app, including commercially, as long as
you keep the copyright notice. The app is free; donations are voluntary.

Third-party components keep their own licenses — see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
The bundled Vencord build is GPL-3.0, llama.cpp is MIT, and the AI models are Apache-2.0.

---

<p align="center">
  Author: <strong>KelTuze</strong> (Discord: <code>@keltuze</code>)
</p>
