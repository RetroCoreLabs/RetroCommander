#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
# RetroCommander - Dual-pane file manager for retro disk images
#

# Makes the pictures in src/docs/images again: runs the ShowcaseScreenshots test (headless, nothing
# appears on the screen, the user's settings are not touched) and turns its gif-NN.png frames into
# demo.gif with ffmpeg. Needs ffmpeg on the PATH. Run from anywhere.

$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $PSScriptRoot
$out = Join-Path $src 'docs\images'
$frames = Join-Path ([System.IO.Path]::GetTempPath()) ('rc-showcase-frames-' + [guid]::NewGuid().ToString('N'))

try {
    $env:RC_SCREENSHOT_DIR = $frames
    dotnet build (Join-Path $src 'tests\RetroCommander.Desktop.Tests') -c Release -nodeReuse:false
    if ($LASTEXITCODE -ne 0) { throw 'the build failed' }
    dotnet test (Join-Path $src 'tests\RetroCommander.Desktop.Tests') -c Release --no-build -nodeReuse:false --filter 'FullyQualifiedName~ShowcaseScreenshots'
    if ($LASTEXITCODE -ne 0) { throw 'the showcase test failed' }

    New-Item -ItemType Directory -Force $out | Out-Null
    foreach ($name in 'c64-dark', 'c64-light', 'ndfs-dark', 'ndfs-light', 'new-image-dark', 'new-image-light', 'open-dark', 'open-light') {
        Copy-Item (Join-Path $frames "$name.png") $out -Force
    }

    # One frame every 1.25 s, 960 pixels wide, with a palette made from the frames themselves.
    ffmpeg -v error -y -framerate 0.8 -i (Join-Path $frames 'gif-%02d.png') `
        -vf 'fps=10,scale=960:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none' `
        -loop 0 (Join-Path $out 'demo.gif')
    if ($LASTEXITCODE -ne 0) { throw 'ffmpeg failed' }
}
finally {
    Remove-Item Env:RC_SCREENSHOT_DIR -ErrorAction SilentlyContinue
    if (Test-Path $frames) { Remove-Item $frames -Recurse -Force }
}
