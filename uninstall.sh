#!/bin/bash
# cxfiles Uninstaller
# Removes cxfiles binary
# Copyright (c) Nikolaos Protopapas. All rights reserved.
# Licensed under the MIT License.

INSTALL_DIR="$HOME/.local/bin"

echo "cxfiles Uninstaller"
echo ""

# Remove binary
if [ -f "$INSTALL_DIR/cxfiles" ]; then
    rm "$INSTALL_DIR/cxfiles"
    echo "✓ Removed $INSTALL_DIR/cxfiles"
else
    echo "  Binary not found at $INSTALL_DIR/cxfiles"
fi

# Remove uninstaller
if [ -f "$INSTALL_DIR/cxfiles-uninstall.sh" ]; then
    rm "$INSTALL_DIR/cxfiles-uninstall.sh"
fi

# Clean PATH from shell config.
# Other programs share this directory, so the PATH line stays while any of them is still there,
# and only the exact line the installer wrote is removed: never another line that mentions it.
PATH_LINE="export PATH=\"$INSTALL_DIR:\$PATH\""
if [ -z "$(ls -A "$INSTALL_DIR" 2>/dev/null)" ]; then
    for RC in "$HOME/.bashrc" "$HOME/.zshrc"; do
        if [ -f "$RC" ] && grep -qxF "$PATH_LINE" "$RC"; then
            KEPT=$(mktemp) || continue
            grep -vxF "$PATH_LINE" "$RC" > "$KEPT"
            # Exit code 1 only means that no other line is left; 2 is a real error.
            if [ $? -le 1 ]; then
                # Written in place, so a symlinked file and its permissions stay as they are.
                cat "$KEPT" > "$RC"
                echo ""
                echo "✓ Removed PATH entry from $RC"
            fi
            rm -f "$KEPT"
        fi
    done
fi

echo ""
echo "✓ cxfiles uninstalled."
