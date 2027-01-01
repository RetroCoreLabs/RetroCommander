#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs
#
# Shared parts of the release packaging scripts (package-windows.sh, package-linux.sh,
# package-macos.sh). Sourced, never run. Nothing in here names a product: every name comes in as
# an argument, so any Retro program can use the same scripts.

# Stops the script with a message on standard error.
die() {
    echo "error: $*" >&2
    exit 1
}

# need_value NAME VALUE: stops when a required argument was not given.
need_value() {
    [ -n "$2" ] || die "$1 is required"
}

# one_file_named DIR NAME: the publish folder DIR must hold exactly one file, and it must be NAME.
# A Retro program ships as ONE file with everything inside it. A loose .dll, .pdb or any second
# file here means a publish switch stopped working: fail rather than ship it.
one_file_named() {
    local dir="$1" name="$2" count
    [ -d "$dir" ] || die "publish folder '$dir' does not exist"
    ls -la "$dir"
    count=$(find "$dir" -type f | wc -l | tr -d ' ')
    [ "$count" -eq 1 ] || die "expected exactly one file in $dir, found $count"
    [ -f "$dir/$name" ] || die "the one file in $dir is not named $name"
}

# fill_template TEMPLATE OUTPUT NAME=VALUE...: copies TEMPLATE to OUTPUT with every @NAME@ replaced
# by VALUE. Stops when a @NAME@ is left over, so a template can never ship with a hole in it.
fill_template() {
    local template="$1" output="$2" pair name value script=""
    shift 2
    [ -f "$template" ] || die "template '$template' does not exist"
    for pair in "$@"; do
        name="${pair%%=*}"
        value="${pair#*=}"
        # In a sed replacement \ & and the separator | have a meaning of their own.
        value=$(printf '%s' "$value" | sed -e 's/[\\&|]/\\&/g')
        script="${script}s|@${name}@|${value}|g;"
    done
    # tr: a template checked out on Windows may carry CR line ends, which would break a shell
    # script or a menu entry on the system it is meant for.
    tr -d '\r' < "$template" | sed -e "$script" > "$output"
    if grep -n '@[A-Z_][A-Z_]*@' "$output"; then
        die "$output still has a placeholder that was not filled in"
    fi
}

# xml_text VALUE: VALUE with the three characters XML text cannot hold written as entities.
xml_text() {
    printf '%s' "$1" | sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g'
}
