#!/usr/bin/env bash
#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs
#
# Makes the Windows download of a Retro program: one .zip holding the window program and the
# command-line program, each ONE self-contained file.
#
#   package-windows.sh --window-dir DIR --window-file NAME.exe
#                      --command-dir DIR --command-file name.exe --output FILE.zip
#
#   --window-dir / --command-dir    the two `dotnet publish` output folders; each must hold
#                                   exactly one file
#   --window-file / --command-file  the name that one file must have
#   --output                        the .zip to write
#
# Needs zip or 7z (the GitHub Windows runners have 7z) and unzip to read the result back.
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
. "$here/packaging/common.sh"

window_dir="" window_file="" command_dir="" command_file="" output=""
while [ $# -gt 0 ]; do
    case "$1" in
        --window-dir) window_dir="${2:-}"; shift 2 ;;
        --window-file) window_file="${2:-}"; shift 2 ;;
        --command-dir) command_dir="${2:-}"; shift 2 ;;
        --command-file) command_file="${2:-}"; shift 2 ;;
        --output) output="${2:-}"; shift 2 ;;
        *) die "unknown argument '$1'" ;;
    esac
done
need_value --window-dir "$window_dir"
need_value --window-file "$window_file"
need_value --command-dir "$command_dir"
need_value --command-file "$command_file"
need_value --output "$output"

one_file_named "$window_dir" "$window_file"
one_file_named "$command_dir" "$command_file"

# On Windows two names that differ only in upper and lower case are the same file, so the two
# programs could not sit in one folder.
if [ "$(printf '%s' "$window_file" | tr '[:upper:]' '[:lower:]')" = "$(printf '%s' "$command_file" | tr '[:upper:]' '[:lower:]')" ]; then
    die "'$window_file' and '$command_file' are the same file name on Windows"
fi

stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
cp "$window_dir/$window_file" "$stage/$window_file"
cp "$command_dir/$command_file" "$stage/$command_file"

mkdir -p "$(dirname "$output")"
output_full="$(cd "$(dirname "$output")" && pwd)/$(basename "$output")"
rm -f "$output_full"
if command -v zip > /dev/null; then
    (cd "$stage" && zip -9 "$output_full" "$window_file" "$command_file")
elif command -v 7z > /dev/null; then
    (cd "$stage" && 7z a -tzip -mx=9 "$output_full" "$window_file" "$command_file")
else
    die "neither zip nor 7z is on the search path"
fi

# Read the .zip back: it must hold the two programs and nothing else. The same two tools as
# above: GitHub's Windows runner has 7z and no unzip.
if command -v unzip > /dev/null; then
    listed=$(unzip -Z1 "$output_full" | tr -d '\r' | sort)
elif command -v 7z > /dev/null; then
    # -slt prints one "Path = NAME" line for each file; -ba leaves out the heading about the archive.
    listed=$(7z l -ba -slt "$output_full" | tr -d '\r' | sed -n 's/^Path = //p' | sort)
else
    die "neither unzip nor 7z is on the search path"
fi
wanted=$(printf '%s\n%s\n' "$window_file" "$command_file" | sort)
if [ "$listed" != "$wanted" ]; then
    echo "$listed"
    die "$output does not hold exactly $window_file and $command_file"
fi
if command -v unzip > /dev/null; then unzip -l "$output_full"; else 7z l "$output_full"; fi
