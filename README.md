# Voice Typer PC

**Fast, Multilingual Rambler Voice Typing for Windows** — inspired by PixelBoard's Rambler voice dictation, built as a native frosted-glass Windows desktop application.

> Created by **Chengdu Shuze International** ([www.chengdushuze.com](https://www.chengdushuze.com))

---

## Features

- **46+ Languages + Hinglish (`hi-Latn`)**: Searchable language selector supporting English, Hinglish, Hindi, Marathi, Spanish, French, German, Arabic, Japanese, Chinese, and more.
- **Rambler Natural Speech Cleanup**: Automatically removes filler words (`um`, `uh`, `ah`, `er`), eliminates stuttered duplicate words, resolves self-corrections on the fly, and applies proper capitalization and punctuation (`?` / `.`).
- **Fast-Speech Ready**: Ordered sequential speech batching and seamless auto-restart so rapid speech is captured without dropped words.
- **Global Hotkey (`Ctrl + Alt + V`)**: Dictate directly into any Windows application (browsers, Word, Notepad, Discord, VS Code) without opening visible browser tabs.
- **Modern Frosted Glass UI**: Responsive Windows Acrylic Glass interface with custom app icon, Start Menu integration, and system tray support.

---

## Quick Start

1. Download **`VoiceTyper.exe`** from [`Uploads/VoiceTyper.exe`](Uploads/VoiceTyper.exe) (or the **Releases** page).
2. Double-click `VoiceTyper.exe` to launch (or run `install.bat` to add Start Menu & Desktop shortcuts).
3. On first launch, review and optionally trust the **Chengdu Shuze International** publisher certificate (`ChengduShuze_CodeSigning.cer`).
4. Select your language (or type to search, e.g. `Hinglish`) and press **`Ctrl + Alt + V`** anywhere to start speaking.

---

## Building from Source

Requires Windows 10/11 (uses the built-in .NET Framework 4.x `csc.exe` compiler — no external SDK required):

```bat
build.bat
```

This compiles `VoiceTyper.exe` with the embedded `VoiceTyper.ico` and assembly metadata.

---

## License

MIT License — Created by **Chengdu Shuze International** ([www.chengdushuze.com](https://www.chengdushuze.com)).
