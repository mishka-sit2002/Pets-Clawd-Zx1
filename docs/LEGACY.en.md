# Feature × system table

Russian version: [LEGACY.ru.md](LEGACY.ru.md)

Platform status: [PLATFORMS.en.md](PLATFORMS.en.md). This only holds what is known from the code and other documents. If you find a mismatch, tell us on Discord.

| Feature | Windows 10/11 | Linux (X11) | Linux (pure Wayland) | Windows 7 |
|---|---|---|---|---|
| Pet on the taskbar | yes | yes | through XWayland | yes |
| Music (headphones, Island) | system media sessions | `playerctl` | `playerctl` | no media sessions: music counts as playing when the output is not silent |
| Island: music, timers | yes | yes | yes | not checked |
| Island: window layouts | yes | yes (with a window manager) | no (a program cannot move other windows) | not checked |
| Cursor position, AFK | yes | yes (`libX11`, `libXss`) | may be unavailable | yes |
| Auto-update | yes (installer build) | no, notification only | no, notification only | no, notification only |
| Shooting mode: finding the Start menu | yes | no (Clawd jumps to where the menu usually is) | no | not checked |
| Mods (`pictures/`) | yes | yes | yes | yes |
| Code mods (`scripts/`, `code/`) | later | later | later | later |

Windows 7: HTTPS needs KB3140245 (TLS 1.2). Windows XP and Vista are not supported.
