#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2026 Ronny Hansen
# RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
# RetroCommander - Dual-pane file manager for retro disk images
#

# Makes the pictures in src/docs/images again: runs the ShowcaseScreenshots and ShowcaseTours tests
# (headless, nothing appears on the screen, the user's settings are not touched) and turns their
# frames into GIFs with ffmpeg: demo.gif, and tour-<name>.gif for each filesystem tour. Needs ffmpeg
# on the PATH, and RETROIO_TEST_IMAGES naming a folder of disk images (they do not come with the code), whose showcase
# folder holds the disk images the tours open. Run from anywhere.

$ErrorActionPreference = 'Stop'
$src = Split-Path -Parent $PSScriptRoot
$out = Join-Path $src 'docs\images'
$frames = Join-Path ([System.IO.Path]::GetTempPath()) ('rc-showcase-frames-' + [guid]::NewGuid().ToString('N'))

try {
    $env:RC_SCREENSHOT_DIR = $frames
    dotnet build (Join-Path $src 'tests\RetroCommander.Desktop.Tests') -c Release -m:4 -nodeReuse:false
    if ($LASTEXITCODE -ne 0) { throw 'the build failed' }
    if (-not $env:RETROIO_TEST_IMAGES) { throw 'RETROIO_TEST_IMAGES is not set; it names the test-image collection' }
    dotnet test (Join-Path $src 'tests\RetroCommander.Desktop.Tests') -c Release --no-build -m:4 -nodeReuse:false --filter 'FullyQualifiedName~ShowcaseScreenshots|FullyQualifiedName~ShowcaseTours'
    if ($LASTEXITCODE -ne 0) { throw 'the showcase tests failed' }

    New-Item -ItemType Directory -Force $out | Out-Null
    foreach ($name in 'c64-dark', 'c64-light', 'ndfs-dark', 'ndfs-light', 'new-image-dark', 'new-image-light', 'open-dark', 'open-light') {
        Copy-Item (Join-Path $frames "$name.png") $out -Force
    }

    # One frame every 1.25 s, 960 pixels wide, with a palette made from the frames themselves.
    ffmpeg -v error -y -framerate 0.8 -i (Join-Path $frames 'gif-%02d.png') `
        -vf 'fps=10,scale=960:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none' `
        -loop 0 (Join-Path $out 'demo.gif')
    if ($LASTEXITCODE -ne 0) { throw 'ffmpeg failed' }

    # One GIF per tour. Frames differ in size (the Mount window or a listing window between views of
    # the main window), so each frame is first fitted into 960 by 570 and padded with the window's
    # dark grey, one file at a time. Fitting them inside the GIF step instead made ffmpeg write every
    # frame whole after a size change: a 0.5 MB tour came out at 24 MB. 1.4 s a frame.
    foreach ($tour in Get-ChildItem $frames -Directory) {
        $fitted = Join-Path $tour.FullName 'fitted'
        New-Item -ItemType Directory -Force $fitted | Out-Null
        foreach ($frame in Get-ChildItem $tour.FullName -Filter '*.png') {
            ffmpeg -v error -y -i $frame.FullName `
                -vf 'scale=960:570:force_original_aspect_ratio=decrease:flags=lanczos,pad=960:570:(ow-iw)/2:(oh-ih)/2:color=0x1e1f22' `
                (Join-Path $fitted $frame.Name)
            if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on $($frame.FullName)" }
        }
        ffmpeg -v error -y -framerate 0.7 -i (Join-Path $fitted '%02d.png') `
            -vf 'fps=10,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=none' `
            -loop 0 (Join-Path $out ('tour-' + $tour.Name + '.gif'))
        if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed on the $($tour.Name) tour" }
    }
}
finally {
    Remove-Item Env:RC_SCREENSHOT_DIR -ErrorAction SilentlyContinue
    if (Test-Path $frames) { Remove-Item $frames -Recurse -Force }
}
