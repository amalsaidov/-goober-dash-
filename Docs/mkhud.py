# Racing-HUD sprites matching Kris's pick (lobby mockup #9): slanted plates, thin light outline,
# pink slanted end-cap, checkered-flag blocks. Drawn at 4x and downsampled for clean AA.
from PIL import Image, ImageDraw
import sys, os
OUT = sys.argv[1]; S = 4
PINK = (233, 30, 99, 255); DARK = (14, 10, 22, 225); LINE = (235, 225, 240, 150)

def para(d, x0, y0, x1, y1, sl, fill=None, outline=None, w=0):
    pts = [(x0 + sl, y0), (x1, y0), (x1 - sl, y1), (x0, y1)]
    d.polygon(pts, fill=fill)
    if outline: d.line(pts + [pts[0]], fill=outline, width=w, joint="curve")

def checker(d, x, y, h, cols, cell, sl, color=PINK):
    # slanted checker block: `cols` columns, rows to fill h
    rows = int(h // cell)
    for r in range(rows):
        for c in range(cols):
            if (r + c) % 2: continue
            yy = y + r * cell; off = sl * (1 - (r * cell) / h)
            xx = x + c * cell + off
            d.polygon([(xx, yy), (xx + cell, yy), (xx + cell - sl * cell / h, yy + cell), (xx - sl * cell / h, yy + cell)], fill=color)

def save(img, name, w, h):
    img.resize((w, h), Image.LANCZOS).save(os.path.join(OUT, name))

def plate(name, W, H, flag_left=False, flag_right=False, pink_cap=True, fill=DARK, pinkfill=False):
    w, h = W * S, H * S; sl = int(h * 0.32); pad = 6 * S
    flagw = int(h * 0.55) if (flag_left or flag_right) else 0
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    x0 = pad + (flagw if flag_left else 0); x1 = w - pad - (flagw if flag_right else 0)
    if pinkfill:
        para(d, x0, pad, x1, h - pad, sl, fill=PINK)
    else:
        para(d, x0, pad, x1, h - pad, sl, fill=fill, outline=LINE, w=2 * S)
        if pink_cap:   # pink slanted sliver at the right end
            cw = 7 * S
            d.polygon([(x1 - cw, pad), (x1, pad), (x1 - sl, h - pad), (x1 - sl - cw, h - pad)], fill=PINK)
    cell = max(4 * S, (h - 2 * pad) // 5)
    if flag_left: checker(d, pad, pad, h - 2 * pad, 3, cell, sl)
    if flag_right: checker(d, x1 - sl * 0.2, pad, h - 2 * pad, 2, cell, sl)
    return img

os.makedirs(OUT, exist_ok=True)
save(plate("strip", 820, 64, flag_left=True), "hud_strip.png", 820, 64)
# PLAY: pink plate with checker on the left + chevron
w, h = 400 * S, 100 * S; img = plate("play", 400, 100, flag_left=True, pinkfill=True)
d = ImageDraw.Draw(img); cx, cy = w - 70 * S, h // 2
d.line([(cx - 9 * S, cy - 16 * S), (cx + 5 * S, cy), (cx - 9 * S, cy + 16 * S)], fill=(255, 255, 255, 255), width=5 * S, joint="curve")
save(img, "hud_play.png", 400, 100)
save(plate("card", 420, 92, flag_right=True), "hud_card.png", 420, 92)
save(plate("tag", 200, 72, flag_right=True), "hud_tag.png", 200, 72)
save(plate("chip", 210, 64, pink_cap=False), "hud_chip.png", 210, 64)
save(plate("chipsm", 110, 64, pink_cap=False), "hud_chip_sm.png", 110, 64)
save(plate("profile", 440, 70), "hud_profile.png", 440, 70)
# round button: dark disc + pink ring + thin light inner ring
R = 96 * S; img = Image.new("RGBA", (R, R), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
d.ellipse([3 * S, 3 * S, R - 3 * S, R - 3 * S], fill=PINK)
d.ellipse([8 * S, 8 * S, R - 8 * S, R - 8 * S], fill=DARK)
d.ellipse([11 * S, 11 * S, R - 11 * S, R - 11 * S], outline=(235, 225, 240, 70), width=2 * S)
save(img, "hud_round.png", 96, 96)
print("ok")

# ── hero card (HEROES screen): chamfered shape, white so Image.color tints it (rim = selection colour) ──
def chamfer(W, H, c, inset=0):
    w, h = W * S, H * S; img = Image.new("RGBA", (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    i = inset * S; k = c * S
    d.polygon([(i, i), (w - i - k, i), (w - i, i + k), (w - i, h - i), (i + k, h - i), (i, h - i - k)], fill=(255, 255, 255, 255))
    return img
save(chamfer(250, 330, 40), "hud_herocard.png", 250, 330)
# selected chip: pink parallelogram
img = Image.new("RGBA", (180 * S, 44 * S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
para(d, 2 * S, 2 * S, 178 * S, 42 * S, 14 * S, fill=PINK); save(img, "hud_sel.png", 180, 44)
print("ok2")

# outfit swatch: white parallelogram (tinted by the outfit colour)
img = Image.new("RGBA", (100 * S, 34 * S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
para(d, 1 * S, 1 * S, 99 * S, 33 * S, 10 * S, fill=(255, 255, 255, 255)); save(img, "hud_swatch.png", 100, 34)
save(chamfer(118, 96, 18), "hud_chipcard.png", 118, 96)
print("ok3")
