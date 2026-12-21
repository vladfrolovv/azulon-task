import sys, json, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont

config_path, src, out = sys.argv[1], sys.argv[2], sys.argv[3]
cfg = json.load(open(config_path, encoding="utf-8"))
FONT = cfg.get("font", "C:/Windows/Fonts/seguibl.ttf")
TOP, BOTTOM = tuple(cfg.get("top", [64, 26, 98])), tuple(cfg.get("bottom", [16, 8, 34]))
GLOW, BORDER = tuple(cfg.get("glow", [255, 120, 190])), tuple(cfg.get("border", [255, 214, 236]))
COLORS = [tuple(c) for c in cfg.get("colors", [[255, 255, 255], [255, 196, 90]])]
STROKE = tuple(cfg.get("stroke", [44, 12, 60]))
W, H = 1080, 1920
WW, WH = 900, 1400


def background(seed):
    random.seed(seed)
    bg = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(bg)
    for y in range(H):
        t = y / (H - 1)
        d.line([(0, y), (W, y)], fill=tuple(int(TOP[i] * (1 - t) + BOTTOM[i] * t) for i in range(3)))
    bg = bg.convert("RGBA")
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((W // 2 - 520, -260, W // 2 + 520, 520), fill=GLOW + (90,))
    bg.alpha_composite(glow.filter(ImageFilter.GaussianBlur(120)))
    stars = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    s = ImageDraw.Draw(stars)
    for _ in range(70):
        x, y, r = random.randint(0, W), random.randint(0, H), random.choice([2, 2, 3, 4])
        s.ellipse((x - r, y - r, x + r, y + r), fill=(255, 235, 255, random.randint(90, 220)))
    bg.alpha_composite(stars)
    return bg


def caption(img, lines, y, size):
    for i, line in enumerate(lines):
        f = ImageFont.truetype(FONT, size)
        while f.getlength(line) > W - 100:
            f = ImageFont.truetype(FONT, f.size - 4)
        x = (W - f.getlength(line)) / 2
        shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ImageDraw.Draw(shadow).text((x, y + 8), line, font=f, fill=(20, 4, 30, 200), stroke_width=12, stroke_fill=(20, 4, 30, 200))
        img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(6)))
        ImageDraw.Draw(img).text((x, y), line, font=f, fill=COLORS[i % len(COLORS)], stroke_width=10, stroke_fill=STROKE)
        y += int(f.size * 1.12)


def frame(shot, seed):
    canvas = background(seed)
    image = Image.open(f"{src}/{shot['file']}.png").convert("RGBA").crop(tuple(shot.get("box", [0, 0, 1080, 1680])))
    image = image.resize((WW, WH), Image.LANCZOS)
    x0, y0, rad = (W - WW) // 2, 470, 56
    mask = Image.new("L", (WW, WH), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, WW - 1, WH - 1), rad, fill=255)
    halo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(halo).rounded_rectangle((x0 - 18, y0 - 18, x0 + WW + 18, y0 + WH + 18), rad + 18, fill=GLOW + (160,))
    canvas.alpha_composite(halo.filter(ImageFilter.GaussianBlur(28)))
    border = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(border).rounded_rectangle((x0 - 10, y0 - 10, x0 + WW + 10, y0 + WH + 10), rad + 10, fill=BORDER + (255,))
    canvas.alpha_composite(border)
    canvas.paste(image, (x0, y0), mask)
    caption(canvas, shot["lines"], 90, 132)
    return canvas.convert("RGB")


for i, shot in enumerate(cfg["shots"]):
    frame(shot, i).save(f"{out}/phone_{i + 1:02d}_{shot['file']}.png", optimize=True)
