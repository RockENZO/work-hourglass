from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
RAW = ROOT / "docs" / "raw"
OUT = ROOT / "docs"


def rounded_mask(size, radius):
    mask = Image.new("L", size, 0)
    draw = ImageDraw.Draw(mask)
    draw.rounded_rectangle([0, 0, size[0] - 1, size[1] - 1], radius=radius, fill=255)
    return mask


def gradient_canvas(width, height):
    top = (22, 33, 28)
    bottom = (10, 16, 13)
    canvas = Image.new("RGBA", (width, height))
    pixels = canvas.load()
    for y in range(height):
        t = y / max(1, height - 1)
        color = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        for x in range(width):
            pixels[x, y] = color
    return canvas


def compose(raw_name, out_name, radius=8, pad=28):
    raw_path = RAW / raw_name
    if not raw_path.exists():
        raise SystemExit(
            f"缺少 {raw_path}。请先运行 tools/capture-clean.ps1 生成 docs/raw 下的原始截图。"
        )
    image = Image.open(raw_path).convert("RGBA")
    width, height = image.size
    canvas = gradient_canvas(width + pad * 2, height + pad * 2)

    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    shadow_draw = ImageDraw.Draw(shadow)
    shadow_draw.rounded_rectangle(
        [pad + 1, pad + 4, pad + width + 1, pad + height + 4],
        radius=radius,
        fill=(0, 0, 0, 150),
    )
    shadow = shadow.filter(ImageFilter.GaussianBlur(12))
    canvas.alpha_composite(shadow)
    canvas.paste(image, (pad, pad), rounded_mask((width, height), radius))
    canvas.convert("RGB").save(OUT / out_name)
    print(f"Wrote {OUT / out_name} from {raw_name}")


if __name__ == "__main__":
    compose("preview-collapsed.png", "preview-collapsed.png")
    compose("preview-collapsed-lunch.png", "preview-collapsed-lunch.png")
    compose("preview-before-work.png", "preview-before-work.png")
    compose("preview-morning.png", "preview-morning.png")
    compose("preview-lunch.png", "preview-lunch.png")
    compose("preview-working.png", "preview-working.png")
    compose("preview-after-work.png", "preview-after-work.png")
