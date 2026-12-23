"""Generate the original ZipMate application icon.

The icon is drawn from primitives; no third-party artwork is used.
"""
from __future__ import annotations

import math
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "assets"
ASSETS.mkdir(exist_ok=True)

SIZE = 1024


def rounded_mask(size: int, radius: int) -> Image.Image:
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius, fill=255)
    return mask


def diagonal_gradient(size: int) -> Image.Image:
    top = (11, 55, 128)
    bottom = (24, 125, 229)
    img = Image.new("RGB", (size, size))
    px = img.load()
    for y in range(size):
        for x in range(size):
            t = min(1.0, max(0.0, (x * 0.45 + y * 0.75) / (size * 1.2)))
            px[x, y] = tuple(round(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
    return img


def build_icon() -> Image.Image:
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))

    # Soft shadow under the rounded tile.
    shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle(
        (78, 96, 946, 964), radius=220, fill=(6, 22, 54, 150)
    )
    shadow = shadow.filter(ImageFilter.GaussianBlur(38))
    canvas.alpha_composite(shadow)

    tile = diagonal_gradient(SIZE).convert("RGBA")
    draw = ImageDraw.Draw(tile)

    # Soft light sweep near the top-left.
    glow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((-200, -360, 980, 470), fill=(137, 206, 255, 92))
    glow = glow.filter(ImageFilter.GaussianBlur(70))
    tile.alpha_composite(glow)
    draw = ImageDraw.Draw(tile)

    # A fine rim makes the tile feel crisp against both light and dark desktops.
    draw.rounded_rectangle(
        (24, 24, 999, 999), radius=215, outline=(176, 222, 255, 80), width=8
    )

    # Folder tab behind the archive body.
    draw.rounded_rectangle((238, 248, 570, 505), radius=78, fill=(200, 231, 255, 255))
    draw.rounded_rectangle((290, 280, 534, 490), radius=48, fill=(228, 243, 255, 255))

    # Archive body shadow.
    body_shadow = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(body_shadow).rounded_rectangle(
        (230, 350, 812, 840), radius=94, fill=(0, 26, 76, 140)
    )
    body_shadow = body_shadow.filter(ImageFilter.GaussianBlur(22))
    tile.alpha_composite(body_shadow)
    draw = ImageDraw.Draw(tile)

    # Main white folder/archive body.
    draw.rounded_rectangle((218, 326, 800, 812), radius=92, fill=(246, 251, 255, 255))
    draw.rounded_rectangle((250, 358, 768, 780), radius=66, fill=(255, 255, 255, 255))
    # Subtle fold lines on the body.
    draw.line((268, 702, 750, 702), fill=(211, 231, 250, 255), width=10)
    draw.line((268, 738, 585, 738), fill=(225, 240, 252, 255), width=8)

    # Zipper strip with warm gradient to contrast with the blue tile.
    zip_img = Image.new("RGBA", (142, 520), (0, 0, 0, 0))
    zp = zip_img.load()
    for y in range(520):
        t = y / 519
        c = (
            round(255 * (1 - t) + 255 * t),
            round(211 * (1 - t) + 143 * t),
            round(92 * (1 - t) + 45 * t),
            255,
        )
        for x in range(142):
            zp[x, y] = c
    zip_mask = Image.new("L", zip_img.size, 0)
    ImageDraw.Draw(zip_mask).rounded_rectangle((0, 0, 141, 519), radius=38, fill=255)
    zip_img.putalpha(zip_mask)
    tile.alpha_composite(zip_img, (438, 292))
    draw = ImageDraw.Draw(tile)

    # Alternating zipper teeth.
    for i, y in enumerate(range(356, 780, 46)):
        if i % 2 == 0:
            draw.rounded_rectangle((452, y, 500, y + 24), radius=10, fill=(255, 239, 189, 255))
            draw.rounded_rectangle((518, y + 22, 566, y + 46), radius=10, fill=(255, 239, 189, 255))
        else:
            draw.rounded_rectangle((518, y, 566, y + 24), radius=10, fill=(255, 239, 189, 255))
            draw.rounded_rectangle((452, y + 22, 500, y + 46), radius=10, fill=(255, 239, 189, 255))

    # Zipper slider and pull.
    draw.rounded_rectangle((424, 286, 594, 398), radius=46, fill=(255, 230, 157, 255))
    draw.rounded_rectangle((444, 302, 574, 350), radius=18, fill=(255, 249, 222, 255))
    draw.rounded_rectangle((476, 372, 542, 484), radius=28, fill=(255, 203, 84, 255), outline=(235, 160, 46, 255), width=8)
    draw.ellipse((491, 430, 527, 466), fill=(255, 248, 222, 255))

    # Small sparkle in the top-right corner for a polished, original touch.
    def star(cx: int, cy: int, outer: int, inner: int, color):
        pts = []
        for k in range(8):
            ang = -math.pi / 2 + k * math.pi / 4
            r = outer if k % 2 == 0 else inner
            pts.append((cx + math.cos(ang) * r, cy + math.sin(ang) * r))
        draw.polygon(pts, fill=color)

    star(818, 238, 72, 18, (255, 228, 150, 240))
    star(852, 364, 34, 10, (196, 236, 255, 220))

    tile.putalpha(rounded_mask(SIZE, 210))
    canvas.alpha_composite(tile)
    return canvas


def main() -> None:
    icon = build_icon()
    icon.save(ASSETS / "app.png")
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    icon.save(ASSETS / "app.ico", format="ICO", sizes=[(s, s) for s in sizes])
    print(f"Wrote {ASSETS / 'app.ico'} and app.png")


if __name__ == "__main__":
    main()
