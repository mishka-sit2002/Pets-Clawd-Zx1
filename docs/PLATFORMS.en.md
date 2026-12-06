# Platforms and support

Russian version: [PLATFORMS.ru.md](PLATFORMS.ru.md)

| Platform | Status | Who tests | When it ships |
|---|---|---|---|
| Windows 10/11 (x64, x86) | Official | Zx1 | same day |
| Linux (x64, arm64, arm), X11 | Official | Zx1 and users | same day (Wayland: partial, through XWayland) |
| Windows 7 / 8 / 8.1 | Legacy | users | delayed or same day; some features unavailable (for example, music) |
| Android | Planned (a prototype after 0.3.0) | later | later |
| macOS | Community | a volunteer maintainer (wanted) | after the release, delayed |
| Windows XP / Vista | Not supported (a cut-down "Clawd Lite" is possible) | users | no promises |

**Principle:** Zx1 tests only what it can test itself. The rest is done by volunteer users, and features that the system does not allow simply do not ship (or ship later). The "feature × system" table is in `docs/LEGACY.en.md`.

## macOS: rules for the maintainer
- Until there is a maintainer, macOS is **not supported**. The source is open, pull requests are welcome.
- Work starts from **a released version** (Source code from the Releases page or a tag), **not** from dev branches and not from Open Labs.
- The port is submitted as a pull request (platform code in separate files); the main code is not changed for a port without agreement.
- The ready build lives in the maintainer's release (their fork), and the Zx1 release description links to it. Labelled "community build".
- Apple Developer signing is up to the maintainer. Without it the app opens with a right click, "Open".
- No keys or rights to the main repository are given. There are no new tags for macOS in the main repository, so the updater is not confused.
- Zx1 does not promise deadlines and is not obliged to check anything on macOS.
