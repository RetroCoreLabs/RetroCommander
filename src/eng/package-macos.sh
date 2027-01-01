#!/usr/bin/env bash
#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs
#
# Makes the macOS download of a Retro program: one .tar.gz holding the bundle folder
# <Product>.app (macOS takes the name and the icon a person sees from the bundle) and the
# command-line program beside it. Runs on macOS only: it needs iconutil and plutil.
#
#   <Product>.app/Contents/MacOS/<window file>      the window program, ONE self-contained file
#   <Product>.app/Contents/Resources/<Product>.icns the icon
#   <Product>.app/Contents/Info.plist               name, bundle id, icon, version
#   <command file>                                  the command-line program
#
#   package-macos.sh --product NAME --bundle-id ID --version VERSION --min-macos VERSION
#                    --window-dir DIR --window-file NAME --command-dir DIR --command-file NAME
#                    --icon-pattern 'PATH-WITH-{size}.png' --output FILE.tar.gz
#
#   --product        the name people see (Finder, Dock, menu bar), for example RetroCommander
#   --bundle-id      for example io.github.retrocorelabs.retrocommander
#   --version        the release version, for example 1.2.3 or 1.2.3-rc1. macOS wants digits and
#                    dots only, so the bundle carries the part in front of the first '-'.
#   --min-macos      the oldest macOS the program starts on (what the .NET version supports)
#   --window-dir / --command-dir    the two `dotnet publish` output folders; each must hold
#                                   exactly one file
#   --window-file / --command-file  the name that one file must have
#   --icon-pattern   where the square icon pictures are, with {size} for the side in pixels:
#                    'Assets/RetroCommander-{size}.png' finds RetroCommander-16.png, -32.png ...
#   --output         the .tar.gz to write
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
. "$here/packaging/common.sh"

product="" bundle_id="" version="" min_macos="" window_dir="" window_file=""
command_dir="" command_file="" icon_pattern="" output=""
while [ $# -gt 0 ]; do
    case "$1" in
        --product) product="${2:-}"; shift 2 ;;
        --bundle-id) bundle_id="${2:-}"; shift 2 ;;
        --version) version="${2:-}"; shift 2 ;;
        --min-macos) min_macos="${2:-}"; shift 2 ;;
        --window-dir) window_dir="${2:-}"; shift 2 ;;
        --window-file) window_file="${2:-}"; shift 2 ;;
        --command-dir) command_dir="${2:-}"; shift 2 ;;
        --command-file) command_file="${2:-}"; shift 2 ;;
        --icon-pattern) icon_pattern="${2:-}"; shift 2 ;;
        --output) output="${2:-}"; shift 2 ;;
        *) die "unknown argument '$1'" ;;
    esac
done
need_value --product "$product"
need_value --bundle-id "$bundle_id"
need_value --version "$version"
need_value --min-macos "$min_macos"
need_value --window-dir "$window_dir"
need_value --window-file "$window_file"
need_value --command-dir "$command_dir"
need_value --command-file "$command_file"
need_value --icon-pattern "$icon_pattern"
need_value --output "$output"
case "$icon_pattern" in
    *"{size}"*) ;;
    *) die "--icon-pattern must contain {size}" ;;
esac
command -v iconutil > /dev/null || die "iconutil is not on the search path (this script runs on macOS)"
command -v plutil > /dev/null || die "plutil is not on the search path (this script runs on macOS)"

one_file_named "$window_dir" "$window_file"
one_file_named "$command_dir" "$command_file"

# 1.2.3-rc1 -> 1.2.3. CFBundleShortVersionString and CFBundleVersion hold three numbers.
bundle_version="${version%%-*}"
if ! printf '%s' "$bundle_version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$'; then
    die "version '$version' does not start with MAJOR.MINOR.PATCH"
fi

stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
app="$stage/$product.app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"

cp "$window_dir/$window_file" "$app/Contents/MacOS/$window_file"
cp "$command_dir/$command_file" "$stage/$command_file"
chmod 755 "$app/Contents/MacOS/$window_file" "$stage/$command_file"

# The icon. iconutil wants a folder named *.iconset holding pictures with these exact names; the
# @2x ones are the same picture at twice the size. A size there is no picture for is left out and
# said so: macOS then scales the nearest one.
iconset="$stage/$product.iconset"
mkdir "$iconset"
found=0
for entry in \
    "icon_16x16.png=16" "icon_16x16@2x.png=32" \
    "icon_32x32.png=32" "icon_32x32@2x.png=64" \
    "icon_128x128.png=128" "icon_128x128@2x.png=256" \
    "icon_256x256.png=256" "icon_256x256@2x.png=512" \
    "icon_512x512.png=512" "icon_512x512@2x.png=1024"; do
    name="${entry%%=*}"
    size="${entry#*=}"
    picture="${icon_pattern//\{size\}/$size}"
    if [ -f "$picture" ]; then
        cp "$picture" "$iconset/$name"
        found=$((found + 1))
    else
        echo "icon: no $size x $size picture ($picture), $name is left out"
    fi
done
[ "$found" -gt 0 ] || die "no icon picture matches '$icon_pattern'"
iconutil --convert icns --output "$app/Contents/Resources/$product.icns" "$iconset"

fill_template "$here/packaging/Info.plist.template" "$app/Contents/Info.plist" \
    "PRODUCT=$(xml_text "$product")" "WINDOW_FILE=$(xml_text "$window_file")" \
    "BUNDLE_ID=$(xml_text "$bundle_id")" "ICON_FILE=$(xml_text "$product.icns")" \
    "BUNDLE_VERSION=$bundle_version" "MIN_MACOS=$(xml_text "$min_macos")"
cat "$app/Contents/Info.plist"
# A property list macOS cannot read gives a bundle that does not start: stop here instead.
plutil -lint "$app/Contents/Info.plist"

mkdir -p "$(dirname "$output")"
# COPYFILE_DISABLE: without it the macOS tar adds a hidden ._name file beside every file that has
# extended attributes, and those would show up as stray files where the download is unpacked.
COPYFILE_DISABLE=1 tar -C "$stage" -czf "$output" "$product.app" "$command_file"
tar -tvzf "$output"
