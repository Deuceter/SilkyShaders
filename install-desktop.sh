
#!/usr/bin/env bash
# Install SilkyShaders in the application menu and optionally on the desktop.
set -euo pipefail

DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

APP="$DIR/src/publish/cli/SilkyShaders.App"
APPS="$HOME/.local/share/applications"
DESKTOP_FILE="$APPS/SilkyShaders.desktop"
ICONS="$HOME/.local/share/icons/hicolor"

if [[ ! -x "$APP" ]]; then
    echo "ERROR: SilkyShaders application not found or not executable:"
    echo "  $APP"
    echo "Build/publish the application first."
    exit 1
fi

mkdir -p "$APPS"

# The application generates and installs its own SilkyShaders icon.
cat > "$DESKTOP_FILE" <<DESKTOP
[Desktop Entry]
Type=Application
Name=SilkyShaders
GenericName=Shader stutter killer
Comment=Stutter reduction for games
Exec="$APP"
Icon=SilkyShaders
Terminal=false
Categories=Game;Utility;
StartupWMClass=SilkyShaders
DESKTOP

chmod +x "$DESKTOP_FILE"

# Optional desktop shortcut.
DESK="$(xdg-user-dir DESKTOP 2>/dev/null || echo "$HOME/Desktop")"

if [[ -d "$DESK" ]]; then
    cp "$DESKTOP_FILE" "$DESK/SilkyShaders.desktop"
    chmod +x "$DESK/SilkyShaders.desktop"
fi

command -v update-desktop-database >/dev/null &&
    update-desktop-database "$APPS" >/dev/null 2>&1 || true

command -v kbuildsycoca6 >/dev/null &&
    kbuildsycoca6 --noincremental >/dev/null 2>&1 || true

echo "SilkyShaders desktop integration installed."
echo "Application: $APP"
echo "Launcher:    $DESKTOP_FILE"
