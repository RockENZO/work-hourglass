from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "assets"
ASSETS.mkdir(parents=True, exist_ok=True)

SIZE = 1024
img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
draw = ImageDraw.Draw(img)

# Deep green rounded tile
draw.rounded_rectangle(
    [56, 56, SIZE - 56, SIZE - 56],
    radius=232,
    fill=(22, 37, 31, 255),
    outline=(48, 72, 58, 255),
    width=18,
)

# Gold hourglass
cx = SIZE // 2
top = 262
neck = 512
bottom = 762
half = 176
gold = (231, 184, 102, 255)
gold_light = (243, 213, 146, 255)
bulb = (31, 51, 41, 255)

upper = [(cx - half, top), (cx + half, top), (cx, neck)]
lower = [(cx, neck), (cx - half, bottom), (cx + half, bottom)]

# Upper bulb: dark glass with a small amount of sand left at the top
draw.polygon(upper, fill=bulb)
sand_top = top + (neck - top) * 0.38
sand_half = half * (1.0 - 0.38)
draw.polygon(
    [
        (cx - half + 6, top + 6),
        (cx + half - 6, top + 6),
        (cx + sand_half - 4, sand_top),
        (cx - sand_half + 4, sand_top),
    ],
    fill=gold,
)

# Lower bulb: full, lighter sand
draw.polygon(lower, fill=gold_light)

# Outlines
for points in (upper, lower):
    draw.line(points + [points[0]], fill=gold, width=40, joint="curve")

# Thin sand stream through the neck
draw.line([(cx, neck - 20), (cx, neck + 22)], fill=gold, width=24)

# Rounded caps
cap_w = half * 2 + 46
cap_h = 34
draw.rounded_rectangle(
    [cx - cap_w // 2, top - 48, cx + cap_w // 2, top - 48 + cap_h],
    radius=17,
    fill=gold,
)
draw.rounded_rectangle(
    [cx - cap_w // 2, bottom + 14, cx + cap_w // 2, bottom + 14 + cap_h],
    radius=17,
    fill=gold,
)

# Save a 256 px preview and a multi-size Windows icon
preview = img.resize((256, 256), Image.Resampling.LANCZOS)
preview.save(ASSETS / "app.png")

img.save(
    ASSETS / "app.ico",
    format="ICO",
    sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
)

print(f"Wrote {ASSETS / 'app.ico'} and {ASSETS / 'app.png'}")
