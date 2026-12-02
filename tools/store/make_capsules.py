"""12-01 Steam store art for Emberlast over the key art (docs/release/keyart/, PixelLab, see its README).

  python tools/store/make_capsules.py

Sizes: docs/research/1201_release_checklist.md §1 (header 920x430, small 462x174, main 1232x706, vertical 748x896,
library capsule 600x900, library hero 3840x1240 with no text, logo transparent 1280 wide, page background 1438x810).
The logo is the title font (Gowun Batang Bold, OFL) in an ember gradient with a soft glow. Writes docs/release/capsules/.
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageEnhance

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
KEYART = os.path.join(ROOT, "docs", "release", "keyart")
OUT = os.path.join(ROOT, "docs", "release", "capsules")
FONT = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "Fonts", "GowunBatang-Bold.ttf")

# Key art and where the lantern-keeper stands in it (source pixels).
WIDE = ("keyart_wide_396x168.png", (198, 82))    # 21:9, the keeper small in the cave mouth, stairs below
TALL = ("keyart_tall_212x316.png", (104, 100))   # 2:3, the keeper above the spiral stairs


def fit(img, size, at, where=(0.5, 0.5)):
    """Pixel art scaled up by a whole number (nearest neighbour, crisp pixels) to cover the size, then cropped so
    the source point `at` lands at the fraction `where` of the frame (clamped to the picture)."""
    w, h = img.size
    tw, th = size
    k = max(1, math.ceil(max(tw / w, th / h)))
    big = img.resize((w * k, h * k), Image.NEAREST)
    x = min(max(int(at[0] * k - where[0] * tw), 0), w * k - tw)
    y = min(max(int(at[1] * k - where[1] * th), 0), h * k - th)
    return big.crop((x, y, x + tw, y + th))


def floor_dark(img, start=0.6, strength=0.75):
    """Darken the bottom of the frame from `start` down so the word mark sits on quiet ground."""
    w, h = img.size
    mask = Image.new("L", (1, h))
    for y in range(h):
        t = min(max((y / h - start) / (1 - start), 0), 1)
        mask.putpixel((0, y), int(255 * strength * t))
    dark = Image.new("RGB", (w, h), (6, 4, 6))
    return Image.composite(dark, img, mask.resize((w, h)))


def grade(img, darken=0.75, vignette=0.85):
    img = ImageEnhance.Brightness(img).enhance(darken)
    img = ImageEnhance.Contrast(img).enhance(1.12)
    w, h = img.size
    mask = Image.new("L", (w, h), 0)
    d = ImageDraw.Draw(mask)
    d.ellipse((-w * 0.25, -h * 0.35, w * 1.25, h * 1.35), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(min(w, h) * 0.25))
    dark = Image.new("RGB", (w, h), (8, 5, 6))
    return Image.composite(img, Image.blend(img, dark, vignette), mask)


# 12-01 희승: "로고 좀 바꾸자 … 인디게임 같은 느낌으로 … 픽셀같은 느낌". The word mark is pixel lettering now: the game's
# own bold pixel font (Galmuri11 Bold, OFL) drawn at its native size, shaded in a five-step ember ramp with a lit top
# edge, a dark rim and a drop shadow, a few embers rising, then scaled by a whole number (crisp pixels).
PIXEL_FONT = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "Fonts", "Galmuri11-Bold.ttf")
SUB_FONT = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "Fonts", "Galmuri11.ttf")
RAMP = [(255, 241, 196), (255, 208, 112), (246, 150, 52), (206, 88, 30), (140, 44, 22)]
RIM, SHADOW = (28, 10, 8), (10, 4, 6)


def _mask(text, font_file, px, track):
    font = ImageFont.truetype(font_file, px)
    w = int(sum(font.getlength(c) for c in text) + track * len(text) + 8)
    m = Image.new("1", (w, px * 2), 0)
    d = ImageDraw.Draw(m)
    d.fontmode = "1"
    x = 2
    for c in text:
        d.text((x, 2), c, font=font, fill=1)
        x += font.getlength(c) + track
    return m.crop(m.getbbox())


def _shade(mask, ramp):
    w, h = mask.size
    out = Image.new("RGBA", (w + 4, h + 4), (0, 0, 0, 0))
    px, o = mask.load(), out.load()
    on = lambda x, y: 0 <= x < w and 0 <= y < h and px[x, y]
    for y in range(-1, h + 2):
        for x in range(-1, w + 2):
            if on(x, y):
                continue
            if any(on(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)):
                o[x + 2, y + 2] = RIM + (255,)
            elif on(x - 1, y - 2) or on(x - 2, y - 2):
                o[x + 2, y + 2] = SHADOW + (200,)
    for y in range(h):
        band = min(len(ramp) - 1, int(y / h * len(ramp)))
        for x in range(w):
            if on(x, y):
                c = ramp[max(0, band - 1)] if not on(x, y - 1) else ramp[band]
                o[x + 2, y + 2] = c + (255,)
    return out


def _sparks(img, n, seed):
    import random
    rnd = random.Random(seed)
    w, h = img.size
    canvas = Image.new("RGBA", (w, h + 10), (0, 0, 0, 0))
    canvas.alpha_composite(img, (0, 10))
    o = canvas.load()
    for _ in range(n):
        x, y = rnd.randrange(2, w - 2), rnd.randrange(0, 9)
        o[x, y] = rnd.choice(RAMP[1:4]) + (255,)
        if rnd.random() < 0.4:
            o[x, y + 1] = RAMP[3] + (160,)
    return canvas


def pixel_mark(text="EMBERLAST", sub=None):
    """The mark at 1x (one art pixel per image pixel)."""
    mark = _sparks(_shade(_mask(text, PIXEL_FONT, 12, 1), RAMP), 14, 7)
    if not sub:
        return mark
    s = _shade(_mask(sub, SUB_FONT, 12, 0), [(232, 214, 186), (214, 190, 156), (190, 160, 124)])
    out = Image.new("RGBA", (max(mark.width, s.width), mark.height + s.height + 2), (0, 0, 0, 0))
    out.alpha_composite(mark, ((out.width - mark.width) // 2, 0))
    out.alpha_composite(s, ((out.width - s.width) // 2, mark.height + 2))
    return out


SUB_KO = "기억을 태우는 불"
CREAM = [(240, 226, 200), (222, 204, 172), (196, 170, 132)]


def sub_mark(text=SUB_KO):
    """The Korean subtitle at 1x (12-02 희승: 시안 3): spaced cream pixel letters between two thin rules with a diamond,
    ─◆─ 기 억 을  태 우 는  불 ─◆─."""
    s = _shade(_mask(text, SUB_FONT, 12, 3), CREAM)
    rule = Image.new("RGBA", (28, 5), (0, 0, 0, 0))
    d = ImageDraw.Draw(rule)
    d.line((0, 2, 27, 2), fill=(214, 160, 90, 255))
    d.polygon([(14, 0), (16, 2), (14, 4), (12, 2)], fill=(214, 160, 90, 255))
    row = Image.new("RGBA", (rule.width * 2 + s.width + 12, s.height), (0, 0, 0, 0))
    row.alpha_composite(rule, (0, (s.height - rule.height) // 2))
    row.alpha_composite(s, (rule.width + 6, 0))
    row.alpha_composite(rule, (rule.width + 12 + s.width, (s.height - rule.height) // 2))
    return row


def logo(width, text="EMBERLAST", sub=None):
    """The pixel word mark scaled by the largest whole number that fits `width`, on a soft ember glow."""
    m = pixel_mark(text)
    k = max(1, width // (m.width + 12))  # the glow margin (6 art pixels a side) inside the width too
    if sub:  # the subtitle row (half scale) may be the wider line: step down until both fit with the margin
        sw = sub_mark(sub).width
        while k > 1 and max(m.width * k, sw * max(1, k // 2)) + k * 12 > width:
            k -= 1
    big = m.resize((m.width * k, m.height * k), Image.NEAREST)
    if sub:
        # The Korean subtitle (희승 12-02: 시안 3) at half the title's scale, a step under the name.
        s = sub_mark(sub)
        ks = max(1, k // 2)
        s = s.resize((s.width * ks, s.height * ks), Image.NEAREST)
        both = Image.new("RGBA", (max(big.width, s.width), big.height + s.height + k * 2), (0, 0, 0, 0))
        both.alpha_composite(big, ((both.width - big.width) // 2, 0))
        both.alpha_composite(s, ((both.width - s.width) // 2, big.height + k * 2))
        big = both
    pad = k * 6
    glow_mask = big.split()[3].filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(k * 3))
    out = Image.new("RGBA", (big.width + pad * 2, big.height + pad * 2), (0, 0, 0, 0))
    glow = Image.new("RGBA", out.size, (255, 120, 30, 0))
    gm = Image.new("L", out.size, 0)
    gm.paste(glow_mask.point(lambda v: int(v * 0.3)), (pad, pad))
    glow.putalpha(gm)
    out.alpha_composite(glow)
    out.alpha_composite(big, (pad, pad))
    return out


def place(bg, mark, cx, cy):
    bg = bg.convert("RGBA")
    bg.alpha_composite(mark, (int(cx - mark.width / 2), int(cy - mark.height / 2)))
    return bg.convert("RGB")


def main():
    os.makedirs(OUT, exist_ok=True)
    wide = Image.open(os.path.join(KEYART, WIDE[0])).convert("RGB")
    tall = Image.open(os.path.join(KEYART, TALL[0])).convert("RGB")
    made = []

    def save(img, name):
        p = os.path.join(OUT, name); img.save(p, optimize=True); made.append((name, img.size))

    def header_bg(size):
        # The keeper in the upper middle, the stairs below darkened for the word mark.
        return floor_dark(grade(fit(wide, size, WIDE[1], (0.5, 0.36)), darken=1.0, vignette=0.55), start=0.5)

    # Header 920x430 and main 1232x706: the word mark in the lower third, over the stairs.
    for name, size, lw in (("header_capsule_920x430.png", (920, 430), 560), ("main_capsule_1232x706.png", (1232, 706), 760)):
        save(place(header_bg(size), logo(lw), size[0] * 0.5, size[1] * 0.76), name)
    # Small 462x174: the name has to read at a glance, so it fills the width over a darker scene.
    # The sky of falling stars above the keeper, so the name does not sit on the figure.
    bg = grade(fit(wide, (462, 174), (198, 30), (0.5, 0.5)), darken=0.7)
    save(place(bg, logo(400), 231, 87), "small_capsule_462x174.png")
    # Vertical 748x896 and library capsule 600x900: the keeper high, the mark in the bottom quarter.
    for name, size, lw in (("vertical_capsule_748x896.png", (748, 896), 620), ("library_capsule_600x900.png", (600, 900), 520)):
        bg = floor_dark(grade(fit(tall, size, TALL[1], (0.5, 0.3)), darken=1.0, vignette=0.55), start=0.62, strength=0.8)
        save(place(bg, logo(lw), size[0] * 0.5, size[1] * 0.86), name)
    # Library hero 3840x1240: no text (Steam rule); the keeper in the middle 860x380.
    save(grade(fit(wide, (3840, 1240), WIDE[1], (0.5, 0.5)), darken=1.0, vignette=0.45), "library_hero_3840x1240.png")
    # Page background 1438x810: dim, no text.
    save(grade(fit(wide, (1438, 810), WIDE[1], (0.5, 0.45)), darken=0.5, vignette=0.85), "page_background_1438x810.png")
    # Logo: transparent, 1280 wide (library logo). 12-01 희승: "한국어 부제는 넣지 마" — one mark for every language.
    lg = logo(1280); lg.save(os.path.join(OUT, "library_logo_1280.png")); made.append(("library_logo_1280.png", lg.size))
    # The game's own title screen draws the same mark (1x, no glow; scaled by a whole number in the game).
    game = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "UI", "emberlast_logo.png")
    os.makedirs(os.path.dirname(game), exist_ok=True)
    pixel_mark().save(game); made.append(("Resources/UI/emberlast_logo.png", pixel_mark().size))

    # 12-02 희승: the Korean edition's subtitle, 시안 3 ("3번으로 가자"). Steam lets each language have its own
    # capsules: the same scenes with the subtitle under the mark (*_ko.png), and the subtitle for the game's title.
    for name, size, lw in (("header_capsule_920x430_ko.png", (920, 430), 560), ("main_capsule_1232x706_ko.png", (1232, 706), 760)):
        save(place(header_bg(size), logo(lw, sub=SUB_KO), size[0] * 0.5, size[1] * 0.74), name)
    bg = grade(fit(wide, (462, 174), (198, 30), (0.5, 0.5)), darken=0.7)
    save(place(bg, logo(400, sub=SUB_KO), 231, 87), "small_capsule_462x174_ko.png")
    for name, size, lw in (("vertical_capsule_748x896_ko.png", (748, 896), 620), ("library_capsule_600x900_ko.png", (600, 900), 520)):
        bg = floor_dark(grade(fit(tall, size, TALL[1], (0.5, 0.3)), darken=1.0, vignette=0.55), start=0.58, strength=0.8)
        save(place(bg, logo(lw, sub=SUB_KO), size[0] * 0.5, size[1] * 0.84), name)
    lk = logo(1280, sub=SUB_KO); lk.save(os.path.join(OUT, "library_logo_1280_ko.png")); made.append(("library_logo_1280_ko.png", lk.size))
    sub_game = os.path.join(ROOT, "IdleARPG", "Assets", "_Game", "Resources", "UI", "emberlast_subtitle_ko.png")
    sub_mark().save(sub_game); made.append(("Resources/UI/emberlast_subtitle_ko.png", sub_mark().size))
    for n, s in made:
        print(n, s)


if __name__ == "__main__":
    main()
