from pathlib import Path
import math
import random

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "docs" / "background-options"
OUT.mkdir(parents=True, exist_ok=True)

S = 2
CARD_W, CARD_H = 380, 232
CANVAS_W, CANVAS_H = 436, 330
CARD_X, CARD_Y = 28, 58

TEXT = (247, 243, 233)
MUTED = (158, 180, 168)
ACCENT = (231, 184, 102)
ACCENT_LIGHT = (243, 213, 146)
TRACK = (38, 58, 49)
BORDER = (48, 72, 58)


def font(size, bold=False):
    path = "C:/Windows/Fonts/msyhbd.ttc" if bold else "C:/Windows/Fonts/msyh.ttc"
    return ImageFont.truetype(path, int(size * S))


def scaled_box(x, y, w, h):
    return [int(x * S), int(y * S), int((x + w) * S), int((y + h) * S)]


def draw_ripple(draw, cx, cy, radii, color, width=1.5, alpha=60):
    for i, radius in enumerate(radii):
        a = max(0, int(alpha * (1 - i / max(1, len(radii)))))
        draw.ellipse(
            [int((cx - radius) * S), int((cy - radius) * S),
             int((cx + radius) * S), int((cy + radius) * S)],
            outline=color + (a,),
            width=max(1, int(width * S)),
        )


def card_gradient():
    image = Image.new("RGBA", (CARD_W * S, CARD_H * S), (22, 37, 31, 255))
    pixels = image.load()
    top = (28, 48, 40)
    bottom = (20, 34, 29)
    for y in range(CARD_H * S):
        t = y / (CARD_H * S - 1)
        color = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
        for x in range(CARD_W * S):
            pixels[x, y] = color
    return image


def draw_option(option):
    card = card_gradient()
    overlay = Image.new("RGBA", card.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)

    if option == "A":
        # 静水微光：极淡的大圈 + 斜向光带
        d.polygon(
            [(int(60 * S), 0), (int(150 * S), 0), (int(310 * S), CARD_H * S), (int(220 * S), CARD_H * S)],
            fill=(120, 190, 170, 8),
        )
        draw_ripple(d, 310, 190, [42, 70, 98, 126, 154, 182], (130, 200, 180), width=1.4, alpha=42)
        draw_ripple(d, 75, 112, [28, 48, 68, 88], (120, 190, 170), width=1.2, alpha=24)
    elif option == "B":
        # 雨点涟漪：多个小落点
        random.seed(7)
        for cx, cy, base, alpha in [(78, 82, 8, 76), (304, 104, 10, 64), (168, 186, 12, 58), (334, 208, 8, 52), (52, 208, 7, 42)]:
            d.ellipse(
                [int((cx - 2) * S), int((cy - 2) * S), int((cx + 2) * S), int((cy + 2) * S)],
                fill=(190, 230, 220, min(120, alpha + 30)),
            )
            draw_ripple(d, cx, cy, [base + i * 10 for i in range(4)], (140, 205, 190), width=1.3, alpha=alpha)
    elif option == "C":
        # 触水互动：光标处强涟漪 + 旧涟漪
        draw_ripple(d, 236, 148, [12, 24, 36, 48, 60, 72], (190, 235, 220), width=1.7, alpha=96)
        draw_ripple(d, 94, 92, [10, 20, 30, 40], (140, 205, 190), width=1.2, alpha=34)
        draw_ripple(d, 326, 198, [10, 20, 30], (140, 205, 190), width=1.2, alpha=28)
        # 光标
        d.polygon(
            [(int(236 * S), int(148 * S)), (int(246 * S), int(176 * S)), (int(252 * S), int(160 * S)),
             (int(268 * S), int(154 * S))],
            fill=(247, 243, 233, 235),
        )
    else:
        # 流动水纹：连续波纹
        for row in range(8):
            y0 = 44 + row * 25
            points = []
            for x in range(0, CARD_W + 1, 4):
                y = y0 + math.sin((x / 46.0) + row * 0.9) * 7 + math.sin((x / 17.0) + row) * 2
                points.append((int(x * S), int(y * S)))
            d.line(points, fill=(110, 185, 170, 34), width=max(1, int(1.2 * S)))
        d.polygon(
            [(0, int(70 * S)), (int(180 * S), int(130 * S)), (int(380 * S), int(80 * S)),
             (int(380 * S), int(180 * S)), (0, int(180 * S))],
            fill=(90, 170, 150, 10),
        )

    card.alpha_composite(overlay)

    # 内容层
    content = Image.new("RGBA", card.size, (0, 0, 0, 0))
    c = ImageDraw.Draw(content)

    # 图标
    c.rounded_rectangle(scaled_box(22, 18, 30, 30), radius=int(9 * S), fill=(31, 51, 41, 255), outline=BORDER + (255,), width=S)
    cx, cy = 37, 33
    c.polygon([(int((cx - 5.2) * S), int(25 * S)), (int((cx + 5.2) * S), int(25 * S)), (int(cx * S), int(33 * S))], fill=(231, 184, 102, 255))
    c.polygon([(int(cx * S), int(33 * S)), (int((cx - 5.2) * S), int(41 * S)), (int((cx + 5.2) * S), int(41 * S))], fill=(231, 184, 102, 255))
    c.line([(int((cx - 5.2) * S), int(25 * S)), (int((cx + 5.2) * S), int(25 * S)), (int(cx * S), int(33 * S)),
            (int((cx - 5.2) * S), int(41 * S)), (int((cx + 5.2) * S), int(41 * S)), (int(cx * S), int(33 * S))],
           fill=ACCENT + (255,), width=int(1.4 * S), joint="curve")

    c.text((int(60 * S), int(12 * S)), "今日工时", font=font(14.5, True), fill=TEXT + (255,))
    c.text((int(60 * S), int(34 * S)), "周四 · 10:00 — 19:00", font=font(11), fill=MUTED + (255,))

    c.rounded_rectangle(scaled_box(292, 18, 66, 24), radius=int(12 * S), fill=(59, 51, 32, 255))
    c.ellipse(scaled_box(303, 27.5, 5, 5), fill=ACCENT + (255,))
    c.text((int(333 * S), int(30 * S)), "工作中", font=font(11, True), fill=ACCENT + (255,), anchor="mm")

    c.text((int(22 * S), int(56 * S)), "距离下班", font=font(11.5), fill=MUTED + (255,))
    c.text((int(358 * S), int(56 * S)), "已完成", font=font(11), fill=MUTED + (255,), anchor="ra")
    c.text((int(22 * S), int(72 * S)), "2 小时 53 分", font=font(38, True), fill=TEXT + (255,))
    c.text((int(358 * S), int(78 * S)), "64%", font=font(30, True), fill=ACCENT + (255,), anchor="ra")

    c.rounded_rectangle(scaled_box(22, 138, 336, 10), radius=int(5 * S), fill=TRACK + (255,))
    bar_w = 336 * 0.64
    c.rounded_rectangle(scaled_box(22, 138, bar_w, 10), radius=int(5 * S), fill=(231, 184, 102, 255))
    c.rounded_rectangle(scaled_box(22 + bar_w * 0.45, 138, bar_w * 0.55, 10), radius=int(5 * S), fill=(243, 213, 146, 255))

    c.text((int(22 * S), int(154 * S)), "10:00", font=font(10.5), fill=MUTED + (255,))
    c.text((int(190 * S), int(154 * S)), "已工作 5 小时 7 分", font=font(10.5), fill=MUTED + (255,), anchor="ma")
    c.text((int(358 * S), int(154 * S)), "19:00", font=font(10.5), fill=MUTED + (255,), anchor="ra")

    c.line([(int(22 * S), int(178 * S)), (int(358 * S), int(178 * S))], fill=TRACK + (255,), width=S)
    c.text((int(22 * S), int(184 * S)), "本周 29.1 / 40 小时", font=font(10), fill=MUTED + (255,))
    c.text((int(358 * S), int(184 * S)), "72%", font=font(10), fill=ACCENT + (255,), anchor="ra")
    c.text((int(22 * S), int(208 * S)), "本月 141.1 / 184 小时", font=font(10), fill=MUTED + (255,))
    c.text((int(358 * S), int(208 * S)), "76%", font=font(10), fill=ACCENT + (255,), anchor="ra")

    card.alpha_composite(content)

    mask = Image.new("L", card.size, 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle([0, 0, card.width - 1, card.height - 1], radius=8 * S, fill=255)
    card.putalpha(mask)

    # 画布
    canvas = Image.new("RGBA", (CANVAS_W * S, CANVAS_H * S), (10, 16, 13, 255))
    # 背景渐变
    bg = Image.new("RGBA", canvas.size)
    bgp = bg.load()
    for y in range(canvas.height):
        t = y / (canvas.height - 1)
        color = (int(22 + (10 - 22) * t), int(33 + (16 - 33) * t), int(28 + (13 - 28) * t), 255)
        for x in range(canvas.width):
            bgp[x, y] = color
    canvas.alpha_composite(bg)

    # 阴影
    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.rounded_rectangle(
        [(CARD_X + 2) * S, (CARD_Y + 4) * S, (CARD_X + CARD_W + 2) * S, (CARD_Y + CARD_H + 4) * S],
        radius=8 * S,
        fill=(0, 0, 0, 150),
    )
    shadow = shadow.filter(ImageFilter.GaussianBlur(12 * S))
    canvas.alpha_composite(shadow)
    canvas.alpha_composite(card, (CARD_X * S, CARD_Y * S))

    # 方案标题
    labels = {
        "A": ("A · 静水微光", "极低耗", "2–4 fps · 仅展开时", (130, 200, 180)),
        "B": ("B · 雨点涟漪", "低耗", "10 fps · 仅展开时", (140, 205, 190)),
        "C": ("C · 触水互动", "推荐", "仅鼠标移动时 · 空闲 0", (190, 235, 220)),
        "D": ("D · 流动水纹", "高耗 · 不推荐", "20–30 fps · 持续重绘", (110, 185, 170)),
    }
    title, tag, sub, color = labels[option]
    draw = ImageDraw.Draw(canvas)
    draw.text((28 * S, 12 * S), title, font=font(14, True), fill=TEXT + (255,))
    draw.text((408 * S, 14 * S), tag, font=font(10, True), fill=ACCENT + (255,), anchor="ra")
    draw.text((28 * S, 34 * S), sub, font=font(10), fill=MUTED + (255,))
    draw.ellipse([398 * S, 16 * S, 404 * S, 22 * S], fill=color + (255,))

    out = canvas.convert("RGB").resize((CANVAS_W, CANVAS_H), Image.Resampling.LANCZOS)
    out.save(OUT / f"option-{option}.png")
    print(f"Wrote {OUT / f'option-{option}.png'}")


for option in "ABCD":
    draw_option(option)
