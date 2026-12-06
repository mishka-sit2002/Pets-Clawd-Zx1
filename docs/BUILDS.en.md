# Which build do I need?

Russian version: [BUILDS.ru.md](BUILDS.ru.md)


| Your PC | Download |
|---|---|
| Windows 10/11, 64-bit (almost everyone) | `Clawd-Setup-<version>.exe` |
| Windows 10/11, 32-bit (old laptops, tablets) | `Clawd-Setup-<version>-x86.exe` |
| Windows 11 on ARM | the normal `Clawd-Setup-<version>.exe` (x64 runs through emulation) |
| Windows 7 SP1 (joke build, no support) | `Clawd-Win7-x64-<version>.zip` or `Clawd-Win7-x86-<version>.zip` |
| Linux, 64-bit PC | `Clawd-Linux-x64-<version>.tar.gz` |
| Linux, Raspberry Pi 4/5 (64-bit) | `Clawd-Linux-arm64-<version>.tar.gz` |
| Linux, 32-bit ARM | `Clawd-Linux-arm-<version>.tar.gz` |

Not sure if your Windows is 32 or 64-bit? Settings > System > About > "System type".

## For maintainers
- Auto-update picks the manifest for its own architecture: `manifest.json` (x64, the original names, so old installs keep updating) or `manifest-x86.json` (files are prefixed `x86__`).
- One release job publishes everything at once; a failed Win7 job never blocks it.
- Not built on purpose: Linux x86 (no .NET runtime), native Windows ARM64 (the x64 build already runs there).

## Notes
- Windows 7 build: needs Windows 7 SP1 with the TLS 1.2 update (KB3140245) for HTTPS to work; without it the update check fails (it just reports an error). The single-file build has no manifest.json, so it never updates itself: only the Windows installer build updates in place. Linux and Win7 builds only announce new versions.
