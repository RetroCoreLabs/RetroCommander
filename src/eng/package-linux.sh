#!/usr/bin/env bash
#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs
#
# Makes the Linux download of a Retro program: one .tar.gz holding the window program, the
# command-line program (each ONE self-contained file), the menu entry, the icon, install.sh and
# uninstall.sh. A .tar.gz, because a bare program loses its execute bit when it is downloaded.
#
#   package-linux.sh --product NAME --app-id ID --description TEXT
#                    --window-dir DIR --window-file NAME --command-dir DIR --command-file NAME
#                    --icon-png FILE --wm-class CLASS [--categories LIST] --output FILE.tar.gz
#
#   --product        the name people see (menu entry), for example RetroCommander. The icon is
#                    named after it in lowercase.
#   --app-id         the program's id in reverse-domain form, for example
#                    io.github.retrocorelabs.retrocommander (the same id as the macOS bundle). The
#                    menu entry file is named <id>.desktop, as the desktop entry rules advise.
#                    It is NOT named <product>.desktop: that differs from the window program's
#                    name <Product>.Desktop only in upper and lower case, and on a disk that
#                    ignores case (Windows, the usual macOS disk) one would overwrite the other.
#   --description    one line for the menu entry's Comment
#   --window-dir / --command-dir    the two `dotnet publish` output folders; each must hold
#                                   exactly one file
#   --window-file / --command-file  the name that one file must have
#   --icon-png       the 256 x 256 icon picture
#   --wm-class       the class the program's windows report (X11 WM_CLASS), so the desktop groups
#                    a running window under its menu entry. Avalonia uses the name of the program's
#                    assembly unless the program sets X11PlatformOptions.WmClass.
#   --categories     menu categories, each ending in ; (default: Utility;)
#   --output         the .tar.gz to write
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
. "$here/packaging/common.sh"

product="" app_id="" description="" window_dir="" window_file="" command_dir="" command_file=""
icon_png="" wm_class="" categories="Utility;" output=""
while [ $# -gt 0 ]; do
    case "$1" in
        --product) product="${2:-}"; shift 2 ;;
        --app-id) app_id="${2:-}"; shift 2 ;;
        --description) description="${2:-}"; shift 2 ;;
        --window-dir) window_dir="${2:-}"; shift 2 ;;
        --window-file) window_file="${2:-}"; shift 2 ;;
        --command-dir) command_dir="${2:-}"; shift 2 ;;
        --command-file) command_file="${2:-}"; shift 2 ;;
        --icon-png) icon_png="${2:-}"; shift 2 ;;
        --wm-class) wm_class="${2:-}"; shift 2 ;;
        --categories) categories="${2:-}"; shift 2 ;;
        --output) output="${2:-}"; shift 2 ;;
        *) die "unknown argument '$1'" ;;
    esac
done
need_value --product "$product"
need_value --app-id "$app_id"
need_value --description "$description"
need_value --window-dir "$window_dir"
need_value --window-file "$window_file"
need_value --command-dir "$command_dir"
need_value --command-file "$command_file"
need_value --icon-png "$icon_png"
need_value --wm-class "$wm_class"
need_value --categories "$categories"
need_value --output "$output"
[ -f "$icon_png" ] || die "icon '$icon_png' does not exist"

one_file_named "$window_dir" "$window_file"
one_file_named "$command_dir" "$command_file"

lower=$(printf '%s' "$product" | tr '[:upper:]' '[:lower:]')

stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
cp "$window_dir/$window_file" "$stage/$window_file"
cp "$command_dir/$command_file" "$stage/$command_file"
cp "$icon_png" "$stage/$lower.png"
fill_template "$here/packaging/app.desktop.template" "$stage/$app_id.desktop" \
    "PRODUCT=$product" "DESCRIPTION=$description" "WINDOW_FILE=$window_file" \
    "LOWER_NAME=$lower" "CATEGORIES=$categories" "WM_CLASS=$wm_class"
fill_template "$here/packaging/install.sh.template" "$stage/install.sh" \
    "PRODUCT=$product" "WINDOW_FILE=$window_file" "COMMAND_FILE=$command_file" "LOWER_NAME=$lower" "APP_ID=$app_id"
fill_template "$here/packaging/uninstall.sh.template" "$stage/uninstall.sh" \
    "PRODUCT=$product" "WINDOW_FILE=$window_file" "COMMAND_FILE=$command_file" "LOWER_NAME=$lower" "APP_ID=$app_id"

# Six files, each under a name that no other differs from only in upper and lower case. Count
# them and compare the window program with what was published: if two names ever collide on a disk
# that ignores case, one file has silently replaced the other, and this stops instead of packing a
# download with a program missing.
staged=$(find "$stage" -type f | wc -l | tr -d ' ')
[ "$staged" -eq 6 ] || die "expected 6 files in the package and have $staged: two of the names are the same on this disk"
cmp -s "$window_dir/$window_file" "$stage/$window_file" || die "'$stage/$window_file' is not the published window program"

chmod 755 "$stage/$window_file" "$stage/$command_file" "$stage/install.sh" "$stage/uninstall.sh"
chmod 644 "$stage/$app_id.desktop" "$stage/$lower.png"

# The two scripts must at least be read without an error by the shell that will run them.
sh -n "$stage/install.sh"
sh -n "$stage/uninstall.sh"
cat "$stage/$app_id.desktop"

mkdir -p "$(dirname "$output")"
tar -C "$stage" -czf "$output" \
    "$window_file" "$command_file" "$app_id.desktop" "$lower.png" install.sh uninstall.sh
tar -tvzf "$output"
