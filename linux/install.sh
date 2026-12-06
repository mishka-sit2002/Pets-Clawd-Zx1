#!/usr/bin/env bash
# Installs Clawd for the current user (no root needed): ~/.local/opt/clawd + a menu entry + an icon.
#   ./install.sh               install
#   ./install.sh --autostart   install and start Clawd when you log in
#   ./install.sh --uninstall   remove everything
set -e
DIR="$HOME/.local/opt/clawd"
APPS="$HOME/.local/share/applications"
ICONS="$HOME/.local/share/icons/hicolor/256x256/apps"
AUTO="${XDG_CONFIG_HOME:-$HOME/.config}/autostart"
if [ "$1" = "--uninstall" ]; then
  rm -rf "$DIR" "$APPS/clawd.desktop" "$ICONS/clawd.png" "$AUTO/clawd.desktop"
  echo "Clawd removed."; exit 0
fi
HERE="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$DIR" "$APPS" "$ICONS"
cp "$HERE/Clawd" "$HERE/LICENSE" "$DIR/"
chmod +x "$DIR/Clawd"
ICON=utilities-terminal
if [ -f "$HERE/clawd.png" ]; then cp "$HERE/clawd.png" "$ICONS/clawd.png"; ICON=clawd; fi
sed -e "s|@EXEC@|$DIR/Clawd|" -e "s|@ICON@|$ICON|" "$HERE/clawd.desktop" > "$APPS/clawd.desktop"
if [ "$1" = "--autostart" ]; then
  mkdir -p "$AUTO"; cp "$APPS/clawd.desktop" "$AUTO/clawd.desktop"
  echo "Clawd will start when you log in (you can also switch this in Clawd's own settings)."
fi
if command -v update-desktop-database >/dev/null 2>&1; then update-desktop-database "$APPS" 2>/dev/null || true; fi
echo "Clawd installed. Find it in the application menu, or run: $DIR/Clawd"
echo "Optional extras: pactl + playerctl (music), paplay (quack), libXss (idle detection)."
echo "Note: on a pure Wayland session the cursor, idle time and window layouts are limited; an X11 session works best."
