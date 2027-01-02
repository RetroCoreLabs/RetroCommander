#!/usr/bin/env python3
#
# SPDX-License-Identifier: MIT
# Copyright (c) 1985-2027 Ronny Hansen
# RetroCore Labs - https://github.com/RetroCoreLabs/RetroCommander
# RetroCommander - Dual-pane file manager for retro disk images
#
"""Makes the pictures of the README's front page from the frames the FrontPage tests write.

1. Set RC_SCREENSHOT_DIR to an empty folder and RETROIO_TEST_IMAGES to the collection of disk images, then run
   from src:  dotnet test tests/RetroCommander.Desktop.Tests -c Release --filter "FullyQualifiedName~FrontPage|FullyQualifiedName~ShowcaseScreenshots"
2. python eng/make_front_page_pictures.py <that folder> docs/images/readme

Every frame is the real window, drawn without a screen. This script puts the window's edge and the system's three
buttons on it, lays a dialog over the window it belongs to, and joins the frames. Needs Pillow.
"""

import os
import sys
from PIL import Image, ImageDraw, ImageEnhance

WIDTH = 1000          # of a finished GIF
EDGE = (70, 76, 86)   # the window's edge
LINE = (205, 210, 218)


def rounded(picture, radius=9):
    """The picture with round corners and an edge, on a transparent ground."""
    w, h = picture.size
    big = Image.new("L", (w * 4, h * 4), 0)
    ImageDraw.Draw(big).rounded_rectangle((0, 0, w * 4 - 1, h * 4 - 1), radius * 4, fill=255)
    mask = big.resize((w, h), Image.LANCZOS)
    out = picture.convert("RGBA")
    ImageDraw.Draw(out).rounded_rectangle((0, 0, w - 1, h - 1), radius, outline=EDGE, width=1)
    out.putalpha(mask)
    return out


def buttons(draw, right, middle):
    """Minimise, maximise and close, as Windows draws them at the right of the title row."""
    for i, x in enumerate((right - 118, right - 72, right - 26)):
        if i == 0:
            draw.line((x - 5, middle, x + 5, middle), fill=LINE)
        elif i == 1:
            draw.rectangle((x - 5, middle - 5, x + 5, middle + 5), outline=LINE)
        else:
            draw.line((x - 5, middle - 5, x + 5, middle + 5), fill=LINE)
            draw.line((x - 5, middle + 5, x + 5, middle - 5), fill=LINE)


def window(path):
    picture = Image.open(path).convert("RGB")
    buttons(ImageDraw.Draw(picture), picture.width, 20)
    return picture


def dialog(path, title, under, most=0.94):
    """A dialog with a title row, over the dimmed window it was opened from."""
    inner = Image.open(path).convert("RGB")
    room = int(under.height * most) - 34
    if inner.height > room:
        inner = inner.resize((round(inner.width * room / inner.height), room), Image.LANCZOS)
    box = Image.new("RGB", (inner.width, inner.height + 34), (38, 41, 46))
    box.paste(inner, (0, 34))
    draw = ImageDraw.Draw(box)
    draw.text((14, 9), title, fill=(230, 233, 238), font_size=14)
    x = box.width - 22
    draw.line((x - 5, 12, x + 5, 22), fill=LINE)
    draw.line((x - 5, 22, x + 5, 12), fill=LINE)
    out = ImageEnhance.Brightness(under).enhance(0.45)
    shape = rounded(box)
    out.paste(shape, ((out.width - box.width) // 2, (out.height - box.height) // 2), shape)
    return out


def gif(frames, seconds, target):
    """One GIF: each frame stands for its own time, the last one longest, one set of colours for all."""
    small = []
    for frame in frames:
        size = (WIDTH, round(frame.height * WIDTH / frame.width))
        flat = Image.new("RGB", size, (30, 31, 34))
        shape = rounded(frame.resize(size, Image.LANCZOS))
        flat.paste(shape, (0, 0), shape)
        small.append(flat)
    sheet = Image.new("RGB", (WIDTH, small[0].height * len(small)))
    for i, frame in enumerate(small):
        sheet.paste(frame, (0, i * small[0].height))
    colours = sheet.quantize(255, method=Image.MEDIANCUT, dither=Image.NONE)
    flat = [frame.quantize(palette=colours, dither=Image.NONE) for frame in small]
    flat[0].save(target, save_all=True, append_images=flat[1:], duration=[int(s * 1000) for s in seconds],
                 loop=0, optimize=True, disposal=1)
    print(os.path.basename(target), flat[0].size, len(flat), "frames", round(sum(seconds), 1), "s",
          os.path.getsize(target) // 1024, "KB")


def main():
    frames, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)

    def f(tour, number):
        return os.path.join(frames, "front-" + tour, "%02d.png" % number)

    # Four machines' disks in one window, starting inside the first.
    demo = [window(f("demo", n)) for n in (2, 3, 5, 6, 8, 9, 10, 11, 12)]
    gif(demo, [1.8, 0.9, 1.8, 0.9, 1.8, 0.9, 1.4, 1.2, 2.3], os.path.join(out, "demo.gif"))

    # From a TIKI-100 floppy onto a SINTRAN disc.
    copy = [window(f("copy", n)) for n in (4, 5, 6, 7, 8)]
    gif(copy, [1.6, 1.4, 1.6, 1.4, 2.4], os.path.join(out, "copy.gif"))

    # Commodore directories drawn by the machine's own characters.
    art = []
    for n in (1, 3, 5):
        under = window(f("art", n))
        art += [dialog(f("art", n + 1), "Directory listing", under), under]
    gif(art[:-1], [2.2, 0.8, 2.2, 0.8, 2.6], os.path.join(out, "art.gif"))

    # A file server opened like a disk.
    start = window(f("server", 1))
    server = [dialog(f("server", 2), "Open", start)] + [window(f("server", n)) for n in (3, 4, 6, 7)]
    gif(server, [2.2, 1.6, 1.6, 1.4, 2.4], os.path.join(out, "server.gif"))

    # The window that makes blank disks (from the ShowcaseScreenshots test), on a ground both themes of GitHub can carry.
    inner = Image.open(os.path.join(frames, "new-image-dark.png")).convert("RGB")
    disk = Image.new("RGB", (inner.width, inner.height + 34), (38, 41, 46))
    disk.paste(inner, (0, 34))
    draw = ImageDraw.Draw(disk)
    draw.text((14, 9), "New image", fill=(230, 233, 238), font_size=14)
    buttons(draw, disk.width, 17)
    rounded(disk).save(os.path.join(out, "new-disk.png"), optimize=True)

    # The picture of the website: 1200 by 675.
    page = Image.new("RGB", (1200, 675), (24, 27, 33))
    shape = rounded(window(f("demo", 2)))
    page.paste(shape, ((1200 - shape.width) // 2, (675 - shape.height) // 2), shape)
    page.save(os.path.join(out, "main.png"), optimize=True)


if __name__ == "__main__":
    main()
