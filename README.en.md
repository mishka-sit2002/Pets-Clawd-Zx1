# 🦀 Clawd: a pet on your taskbar

[Русский](README.ru.md) · [Documentation](docs/README.md) · [Changelog](docs/CHANGELOG.en.md)

A tiny pixel crab called Clawd lives right on your taskbar: he walks along it, blinks, cheers up, asks for tokens, and goes to bed at night. Open source, MIT.

> **v0.2.5 (Open Labs):** an open beta before 0.3.0. Only those who turned on "Get beta versions" in settings will see it. The full 0.3.0 ships on December 28.

## 🎉 Happy anniversary, Google!

On December 6 it is three years since the first generation of Gemini: it was released on December 6, 2023. Congratulations to Google and the whole Gemini team! That is exactly why 0.2.5 ships on December 6 instead of the 7th, as we had planned: it is our little bow. 🥳

## What he can do

**The pet**
- Walks along the taskbar, blinks, cheers up, gets offended if you poke him too often
- **Hunger:** every ~20 minutes he asks for tokens. A hungry crab goes home to his apartment, where a DGX Spark feeds him (if you turn off "Own apartment" in settings, tiny humans run in on a click and build a mini data center)
- **Sleep:** at 22:00 PC time he is put to bed, at 8:00 he wakes up and drinks coffee
- **Name:** right-click the crab → "Give a name…"
- You can **pet** him (move the cursor over him) and **drag** him (hold and carry, then he drops back onto the taskbar)
- Listens to music with you: puts on headphones. At night he asks you to turn the music down, and if you ignore him, he gets offended, leaves and slams the door
- On the very first launch he climbs out of a box. There are easter eggs 🤫

**December**
- Boxes with mascots appear in the panel corner, one per day (including the **rubber duck** from December 3: it quacks on click, and you can dress it up with a right click)
- New Year taskbar decor and a guest, Zex Bug junior

**Panels**
- **Stats panel** on the left of the taskbar: fullness, company, affection, AFK and jealousy
- **A panel next to the Start menu**
- **Island** (new): a Material 3 style capsule at the top center and a widget switcher at the screen edge. Built in: **music**, **window layouts** and **limit timers**: [docs/ISLAND.en.md](docs/ISLAND.en.md)
- You can pick the settings handle on first launch: a thin line or the "island"

**Settings**
- A Google/Pixel style settings window, light and dark theme
- **Russian and English** language (by default as in the system): [docs/LANGUAGES.en.md](docs/LANGUAGES.en.md)
- You can turn off the "mom/dad" address and other features so the crab just runs around
- Autostart, auto-update, error reports sent only with your consent

## Mods

Version 0.2.5 brings **mods**. A mod is a plain folder with a `mod.json` file: you can add your own mascots to the boxes and recolor Clawd. No programming needed, and you can make a mod in the browser: open `tools/mod-maker.html`, draw a mascot and download `mod.json`. Mods folder: right-click the crab → "Mods folder".

Mods come in three levels:

| Level | What is inside | In 0.2.5 |
|---|---|---|
| `pictures/` | pictures and `mod.json` | works |
| `scripts/` | safe scenarios | accepted for review, Clawd does not run them yet |
| `code/` | C# mods | accepted for review, Clawd does not run them yet |

Every mod is checked. Format and details: [docs/MODS.en.md](docs/MODS.en.md).

**Full mods (scripts and C# code) will work in a patch coming December 9.**

### Community and Discord

Clawd is an open source project with its own Discord: **https://discord.gg/qPnP3kMSh**. Ideas for mods can be shared freely. To send a **finished mod** for review:

1. Stay in the Discord channel for 3 days.
2. Mention a moderator: they will give you the modder role.
3. Message the developers privately or mention them in the developer channels.
4. The mod goes through a check. After it we post the mod on the forum, where everyone can download it.

We do not check mods from third-party sites and are not responsible for them: use only approved ones.

## For developers and modders

- **Shooting mode** (right-click the crab → "Shooting mode"): a transparent full-screen layer with Clawd's double appears. Draw a path with the mouse and he runs along it; the scenario is stored in JSON. Handy for filming trailers and videos about your mods: [docs/SHOOTING.en.md](docs/SHOOTING.en.md)
- **Island widgets** are plugged in from the app code through `IslandModule`: [docs/ISLAND.en.md](docs/ISLAND.en.md)
- **A new language** is added by copying `LocEn.cs`: [docs/LANGUAGES.en.md](docs/LANGUAGES.en.md)
- **Mod checks:** [tools/modcheck](tools/modcheck/README.en.md), the sandbox `tools/sandbox`

## Installation

Download the file you need from the [Releases](../../releases) page. Installation needs no administrator rights, and you do not need to install .NET. Which build to choose: [docs/BUILDS.en.md](docs/BUILDS.en.md).

| Your PC | File |
|---|---|
| Windows 10/11, 64-bit (almost everyone) | `Clawd-Setup-<version>.exe` |
| Windows 10/11, 32-bit | `Clawd-Setup-<version>-x86.exe` |
| Windows 11 on ARM | the normal `Clawd-Setup-<version>.exe` |
| Linux, 64-bit | `Clawd-Linux-x64-<version>.tar.gz` |
| Raspberry Pi 4/5 | `Clawd-Linux-arm64-<version>.tar.gz` |
| Windows 7 SP1 (joke build, no support) | `Clawd-Win7-x64-<version>.zip` or `-x86` |

The installer can turn on autostart with Windows. Windows may show a SmartScreen warning because the installer is not signed: "More info" → "Run anyway".

**Linux:** unpack the `.tar.gz` and run `./install.sh` (`--autostart` adds launch at login, `--uninstall` removes everything). It works through X11, and on Wayland through XWayland. On Linux Clawd does not update itself, it only tells you about a new version: [docs/LINUX.en.md](docs/LINUX.en.md).

**Beta versions** (`-beta` and `X.Y.5`) are offered by the updater only to those who are on a beta themselves or turned on "Get beta versions" in settings. Everyone gets a full version.

## Controls

- **Left click** on the crab: touch him
- **Right click**: menu (name, shooting mode, exit)
- **Tray icon at the clock**: settings, panels, mods folder, exit

## Platforms

Windows 10/11 and Linux (X11) are official, Windows 7 is legacy, Android is planned, macOS is community only: [docs/PLATFORMS.en.md](docs/PLATFORMS.en.md), [the "feature × system" table](docs/LEGACY.en.md).

## Building from source

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download) and (for the installer) [Inno Setup 6+](https://jrsoftware.org/isdl.php).

```powershell
# run for development
dotnet run --project src/Clawd

# build Clawd.exe and the installer into dist/
./build.ps1
```

Windows 7 build: `dotnet publish src/Clawd/Clawd.csproj -c Release -r win-x64 --self-contained -p:Win7=true`.

GitHub release: create a tag (tags with `beta` are published as a pre-release) and push it to the repository. GitHub Actions builds the installer and attaches it to the release. For 0.2.5 the tag is `v0.2.5-beta`.

## Versions

We count versions with **ZTV (Zx1 Version Technology)**: `X.Y.0` are main versions, `X.Y.5` are betas of the next main version, and a main version is a beta first and becomes full on a specific date: [docs/ZTV.en.md](docs/ZTV.en.md).

## Disclaimer

An unofficial fan project, not affiliated with Anthropic. Clawd is the mascot of Claude Code, Tux is the mascot of Linux, all rights to the characters belong to their owners.

## License

[MIT](LICENSE)
