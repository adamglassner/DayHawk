"""Draws the DayHawk app icon: a calendar page on a coral tile, today's square picked out, and a small link badge for
calendars linked from other Bytehawk apps.

    python tools/make_icon.py

Output: src/DayHawk.Desktop/Assets/dayhawk.png (256 px), dayhawk.ico (16-256 px) and assets/dayhawk-256.png
"""
import os
from PIL import Image, ImageDraw, ImageFilter

root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
S = 1024


def grad(box, top, bottom):
    x0, y0, x1, y1 = [int(v) for v in box]
    g = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    for y in range(y0, y1 + 1):
        t = (y - y0) / max(1, y1 - y0)
        d.line([(x0, y), (x1, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(4)))
    return g


def rounded_mask(box, r):
    m = Image.new("L", (S, S), 0)
    ImageDraw.Draw(m).rounded_rectangle(box, radius=r, fill=255)
    return m


img = Image.new("RGBA", (S, S), (0, 0, 0, 0))

# Tile: warm coral to deep red
tile = [40, 40, 984, 984]
img.paste(grad(tile, (255, 128, 96, 255), (206, 52, 52, 255)), (0, 0), rounded_mask(tile, 220))
hl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(hl).ellipse([40, -320, 984, 380], fill=(255, 255, 255, 40))
hl = hl.filter(ImageFilter.GaussianBlur(40))
img.paste(hl, (0, 0), Image.composite(hl.split()[3], Image.new("L", (S, S), 0), rounded_mask(tile, 220)))

# Page shadow
page = [184, 226, 840, 846]
sh = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(sh).rounded_rectangle(page, radius=86, fill=(90, 10, 10, 120))
img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(26)), (0, 18))

# Page: white body, dark header band
img.paste(Image.new("RGBA", (S, S), (255, 255, 255, 255)), (0, 0), rounded_mask(page, 86))
band = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(band).rectangle([page[0], page[1], page[2], 380], fill=(36, 32, 48, 255))
img.paste(band, (0, 0), Image.composite(band.split()[3], Image.new("L", (S, S), 0), rounded_mask(page, 86)))

d = ImageDraw.Draw(img)
# Binder rings
for x in (346, 678):
    d.rounded_rectangle([x - 26, 168, x + 26, 300], radius=26, fill=(255, 236, 228, 255))
    d.rounded_rectangle([x - 26, 168, x + 26, 300], radius=26, outline=(140, 30, 30, 90), width=4)
# Header text placeholder bar
d.rounded_rectangle([404, 318, 620, 344], radius=13, fill=(255, 255, 255, 150))

# Day grid: 4 columns x 3 rows of soft squares, one picked out in coral
cols, rows = 4, 3
gx0, gy0, gx1, gy1 = 246, 430, 778, 786
cw, ch = (gx1 - gx0) / cols, (gy1 - gy0) / rows
pad = 16
for r in range(rows):
    for c in range(cols):
        x0, y0 = gx0 + c * cw + pad, gy0 + r * ch + pad
        box = [x0, y0, x0 + cw - 2 * pad, y0 + ch - 2 * pad]
        if (r, c) == (1, 2):
            d.rounded_rectangle(box, radius=26, fill=(232, 76, 61, 255))
        else:
            d.rounded_rectangle(box, radius=22, fill=(242, 236, 240, 255))
# Event bars on two other days
d.rounded_rectangle([gx0 + pad + 14, gy0 + pad + 70, gx0 + cw - pad - 14, gy0 + pad + 92], radius=11, fill=(70, 130, 220, 255))
d.rounded_rectangle([gx0 + 3 * cw + pad + 14, gy0 + 2 * ch + pad + 70, gx0 + 4 * cw - pad - 14, gy0 + 2 * ch + pad + 92], radius=11, fill=(40, 170, 140, 255))

# Link badge (bottom right): white circle with two chain links
cx, cy, rad = 800, 812, 132
bs = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ImageDraw.Draw(bs).ellipse([cx - rad, cy - rad, cx + rad, cy + rad], fill=(80, 10, 10, 130))
img.alpha_composite(bs.filter(ImageFilter.GaussianBlur(16)), (0, 10))
d = ImageDraw.Draw(img)
d.ellipse([cx - rad, cy - rad, cx + rad, cy + rad], fill=(36, 32, 48, 255))
d.ellipse([cx - rad + 10, cy - rad + 10, cx + rad - 10, cy + rad - 10], outline=(255, 255, 255, 40), width=4)
link = Image.new("RGBA", (S, S), (0, 0, 0, 0))
ld = ImageDraw.Draw(link)
w = 24
ld.rounded_rectangle([cx - 92, cy - 34, cx + 8, cy + 34], radius=34, outline=(255, 154, 122, 255), width=w)
ld.rounded_rectangle([cx - 8, cy - 34, cx + 92, cy + 34], radius=34, outline=(255, 255, 255, 255), width=w)
img.alpha_composite(link.rotate(-35, center=(cx, cy), resample=Image.BICUBIC))

out_dir = os.path.join(root, "src", "DayHawk.Desktop", "Assets")
os.makedirs(out_dir, exist_ok=True)
os.makedirs(os.path.join(root, "assets"), exist_ok=True)
small = img.resize((256, 256), Image.LANCZOS)
small.save(os.path.join(out_dir, "dayhawk.png"))
small.save(os.path.join(root, "assets", "dayhawk-256.png"))
img.save(os.path.join(out_dir, "dayhawk.ico"), sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
print("icon written")
