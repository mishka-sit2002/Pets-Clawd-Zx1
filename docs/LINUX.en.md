# Clawd on Linux (v0.2.5 Open Labs)

Russian version: [LINUX.ru.md](LINUX.ru.md)


Clawd runs through Avalonia's X11 backend. On Wayland sessions it runs through XWayland, which keeps window positioning and always-on-top working.

| Feature | How it works on Linux |
|---|---|
| Ground / taskbar | the bottom of the screen's working area (a panel is respected) |
| Click-through (snow, mascots) | X11 Shape extension (`libXext`) |
| Cursor position, idle time | X11 (`libX11`, idle needs `libXss`) |
| Music reactions | `pactl` (volume) + `playerctl` (is something playing) |
| Quack | `paplay` |
| Auto-update | not yet: update by installing the new .tar.gz |

Everything optional is silent when the tool is missing. Nothing needs root.

Builds: `Clawd-Linux-x64` (64-bit PC), `Clawd-Linux-arm64` (64-bit ARM, Raspberry Pi 4/5), `Clawd-Linux-arm` (32-bit ARM). .NET has no 32-bit x86 Linux build, so very old 32-bit PCs are not covered.

Install: unpack the .tar.gz, run `./install.sh` (`./install.sh --uninstall` removes it).

Needs a compositing desktop for the transparent windows. Pure Wayland compositors without XWayland are not supported.

# Windows 7 build (for fun)

`dotnet publish src/Clawd/Clawd.csproj -c Release -r win-x64 --self-contained -p:Win7=true` (use `-r win-x86` for 32-bit Windows 7)

Builds against .NET 6, the last .NET that runs on Windows 7 SP1. Differences: no media-session detection (music counts as playing when the output is not silent). Avalonia itself says Windows 7 works but gets no bug fixes there.

## Wayland and updates
- Clawd runs through X11/XWayland. On pure Wayland the cursor position and AFK time may be unavailable (the crab won't notice the mouse or fall asleep from idling) and window placement depends on the compositor. If something does not work, use an X11 session. Quiet failures are logged to `~/.local/share/Clawd/crashes/quiet.log`.
- On Linux Clawd does not update itself: it only tells you a new version is out and links to the release.

## What the Linux build does (0.2.5)
- **Install:** `./install.sh` adds Clawd to the application menu (with an icon); `./install.sh --autostart` also starts it at login. Autostart can be switched in Clawd itself too (the "Автозапуск" tile). Remove everything: `./install.sh --uninstall`.
- **Island:** the window-layouts module works on X11 with a normal window manager (GNOME, KDE, Xfce, Cinnamon, Openbox...). It is not offered on pure Wayland: a program cannot move other programs' windows there.
- **Music** goes through `playerctl` (repeat and shuffle depend on the player).
- **Error reports** now carry the session type (X11 / Wayland) and the desktop, so it is easier to see what broke for whom.
