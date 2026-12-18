#!/usr/bin/env python3
"""SAKURA DASH zone dressing art: tileable zone rock textures + a decor sprite atlas.
Pixel art at 16 px per world unit. Rock textures are drawn at 128x128 (8x8 units) and
upscaled x4 to 512 (the game reads them at 64 ppu, same as stone.png).
Outputs into Assets/Resources/{Textures,Decor}."""
import json, math, random, os
from PIL import Image, ImageDraw

ROOT = os.path.expanduser("~/UnityProjects/Goober Dash/Assets/Resources")
TEX = os.path.join(ROOT, "Textures"); DEC = os.path.join(ROOT, "Decor")
os.makedirs(DEC, exist_ok=True)

def hexc(h, a=255):
    h = h.lstrip('#'); return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)

def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))

# ───────────────────────── rock textures ─────────────────────────
def bricks(seed, base, dark, light, line, moss=None, speck=None, crystal=None, plank=False):
    R = random.Random(seed); S = 128
    im = Image.new("RGBA", (S, S), line); px = im.load()
    rows = 8 if not plank else 16
    rh = S // rows
    for r in range(rows):
        y0 = r * rh
        x = -R.randint(0, 12) if not plank else 0
        while x < S:
            w = R.choice([12, 16, 20, 24]) if not plank else R.choice([32, 48, 64])
            shade = R.uniform(-0.18, 0.18)
            col = mix(base, light if shade > 0 else dark, abs(shade) * 2.2)
            for yy in range(y0 + 1, y0 + rh):
                for xx in range(x + 1, x + w):
                    X = xx % S
                    c = col
                    if yy == y0 + 1: c = mix(col, light, 0.35)          # lit top lip
                    elif yy == y0 + rh - 1: c = mix(col, dark, 0.45)    # shaded bottom
                    if R.random() < 0.06: c = mix(c, dark, 0.3)
                    px[X, yy] = c
            if plank:   # nail dots + grain
                for gy in range(y0 + 2, y0 + rh - 1, 3):
                    for gx in range(x + 2, x + w - 1):
                        if R.random() < 0.25: px[gx % S, gy] = mix(col, dark, 0.25)
                px[(x + 3) % S, y0 + rh // 2] = dark; px[(x + w - 3) % S, y0 + rh // 2] = dark
            x += w
    if speck:
        for _ in range(260):
            px[R.randrange(S), R.randrange(S)] = speck
    if crystal:   # little embedded crystals
        for _ in range(14):
            cx, cy = R.randrange(S), R.randrange(S); h = R.randint(3, 6)
            for k in range(h):
                for d in range(-(h - k) // 2, (h - k) // 2 + 1):
                    px[(cx + d) % S, (cy - k) % S] = crystal if d < 0 else mix(crystal, (255, 255, 255, 255), 0.45)
    if moss:
        for _ in range(40):
            cx, cy = R.randrange(S), R.randrange(S)
            for _ in range(R.randint(4, 12)):
                px[(cx + R.randint(-3, 3)) % S, (cy + R.randint(-2, 2)) % S] = moss if R.random() < 0.7 else mix(moss, (255, 255, 255, 255), 0.3)
    return im.resize((512, 512), Image.NEAREST)

ROCKS = {
    "ice":     dict(base=hexc("7fb0e0"), dark=hexc("3d5f99"), light=hexc("d8f0ff"), line=hexc("2a3f6e"), speck=hexc("eaf8ff"), crystal=hexc("9fe0ff")),
    "crimson": dict(base=hexc("7a2a3c"), dark=hexc("3a0f1d"), light=hexc("c25064"), line=hexc("26070f"), crystal=hexc("ff4d6d"), speck=hexc("a33a50")),
    "moss":    dict(base=hexc("4f6f58"), dark=hexc("27392d"), light=hexc("86a98c"), line=hexc("1a2820"), moss=hexc("5fbf5a"), speck=hexc("3e5a44")),
    "mine":    dict(base=hexc("7a5a40"), dark=hexc("3e2a1c"), light=hexc("b08860"), line=hexc("2a1c12"), speck=hexc("9a7a58")),
    "cave":    dict(base=hexc("57507e"), dark=hexc("2c2848"), light=hexc("8c84c0"), line=hexc("1c1a30"), crystal=hexc("b48cff"), speck=hexc("6a62a0")),
    "sakura":  dict(base=hexc("8a7a96"), dark=hexc("4a3e58"), light=hexc("cbbcd8"), line=hexc("2f2740"), speck=hexc("f2b6cf")),
    "roof":    dict(base=hexc("6a3a4a"), dark=hexc("341a26"), light=hexc("a65a6a"), line=hexc("1f0f16")),
}
for i, (k, v) in enumerate(ROCKS.items()):
    bricks(100 + i, **v).save(os.path.join(TEX, f"stone_{k}.png"))
bricks(200, hexc("8a6a48"), hexc("4a3420"), hexc("c09468"), hexc("2a1c12"), plank=True).save(os.path.join(TEX, "planks_mine.png"))

# ───────────────────────── decor atlas ─────────────────────────
SPR = {}     # name -> Image ; pivot rule by prefix: cap_* tile, hang_* top, glow centre, else bottom

def new(w, h): return Image.new("RGBA", (w, h), (0, 0, 0, 0))

def caps():
    R = random.Random(7)
    def cap(name, body, top, blade, petals=None, height=6, blades=0.5, spikes=None):
        for v in range(3):
            im = new(16, 12); px = im.load()
            for x in range(16):
                d = height - (R.random() < 0.35)
                for y in range(12 - d, 12): px[x, y] = body if y > 12 - d + 1 else top
                if R.random() < blades:
                    for y in range(12 - d - R.randint(1, 3), 12 - d): px[x, y] = blade
                if spikes and R.random() < 0.25:
                    hh = R.randint(2, 4)
                    for y in range(12 - d - hh, 12 - d): px[x, y] = spikes
            if petals:
                for _ in range(3): px[R.randrange(16), R.randint(12 - height, 11)] = petals
            # drips below the top band
            for x in range(16):
                if R.random() < 0.3:
                    for y in range(12, 12): pass
            SPR[f"cap_{name}_{v}"] = im
    cap("sakura", hexc("4f8a4a"), hexc("7cc46a"), hexc("9fe07f"), petals=hexc("ffb7d5"), height=5, blades=0.55)
    cap("snow", hexc("d6ecff"), hexc("ffffff"), hexc("ffffff"), height=5, blades=0.2)
    cap("moss", hexc("2f7a3c"), hexc("58b94f"), hexc("8be26a"), petals=hexc("f6e27a"), height=5, blades=0.6)
    cap("crimson", hexc("5a1020"), hexc("a8233e"), hexc("ff5a78"), height=4, blades=0.0, spikes=hexc("ff6d8a"))
    cap("mine", hexc("5a4030"), hexc("8a6a4a"), hexc("a8865e"), height=3, blades=0.15)
    cap("roof", hexc("8c2f3a"), hexc("c44a52"), hexc("c44a52"), height=4, blades=0.0)
    cap("cave", hexc("4a4470"), hexc("7a72b0"), hexc("a39cdc"), height=3, blades=0.2)
caps()

def hangers():
    R = random.Random(11)
    def icicle(n, L):
        im = new(8, L); d = ImageDraw.Draw(im)
        for y in range(L):
            w = max(1, int(4 * (1 - y / L)))
            for x in range(4 - w, 4 + w):
                im.putpixel((x, y), hexc("eaf8ff") if x < 4 else hexc("9fd2ff"))
        SPR[f"hang_icicle_{n}"] = im
    for n, L in enumerate([8, 14, 22]): icicle(n, L)
    def vine(n, L):
        im = new(10, L); px = im.load(); x = 5
        for y in range(L):
            x += R.choice([0, 0, 0, -1, 1]); x = max(2, min(7, x))
            px[x, y] = hexc("2f7a3c")
            if y % 4 == 2:
                px[x - 1, y] = hexc("58b94f"); px[x - 2, y] = hexc("58b94f")
            if y % 4 == 0:
                px[x + 1, y] = hexc("8be26a"); px[min(9, x + 2), y] = hexc("58b94f")
        if L > 16: px[x, L - 1] = hexc("ff8fc0"); px[x, L - 2] = hexc("ffb7d5")
        SPR[f"hang_vine_{n}"] = im
    for n, L in enumerate([12, 22, 34]): vine(n, L)
    def stal(name, n, L, c1, c2):
        im = new(10, L)
        for y in range(L):
            w = max(1, int(5 * (1 - y / L) ** 0.8))
            for x in range(5 - w, 5 + w): im.putpixel((x, y), c1 if x < 5 else c2)
        SPR[f"hang_{name}_{n}"] = im
    for n, L in enumerate([8, 14, 20]):
        stal("stal", n, L, hexc("6a5240"), hexc("3e2a1c"))
        stal("stalp", n, L, hexc("6a62a0"), hexc("2c2848"))
        stal("redcry", n, L, hexc("ff6d8a"), hexc("a8233e"))
    # mine hanging lantern on a chain
    im = new(8, 22)
    for y in range(0, 14): im.putpixel((4, y), hexc("4a4a52") if y % 2 else hexc("7a7a84"))
    for y in range(14, 21):
        for x in range(1, 7): im.putpixel((x, y), hexc("ffd27a") if 2 <= x <= 5 and 15 <= y <= 19 else hexc("3a2a1c"))
    SPR["hang_lantern_0"] = im
    # paper lantern string piece (sakura)
    im = new(10, 16)
    for y in range(0, 6): im.putpixel((5, y), hexc("3a2a2a"))
    for y in range(6, 15):
        w = 4 if 8 <= y <= 12 else 3
        for x in range(5 - w, 5 + w): im.putpixel((x, y), hexc("ff5a5a") if (y % 3) else hexc("c42e3a"))
    for x in range(3, 7): im.putpixel((x, 15), hexc("3a2a2a"))
    SPR["hang_paper_0"] = im
hangers()

def props():
    R = random.Random(23)
    # cherry tree
    for v in range(2):
        im = new(48, 48); d = ImageDraw.Draw(im)
        d.rectangle([22, 26, 25, 47], fill=hexc("4a2a2a")); d.rectangle([22, 26, 23, 47], fill=hexc("6a3a3a"))
        d.line([24, 30, 14, 22], fill=hexc("4a2a2a"), width=2); d.line([24, 28, 34, 20], fill=hexc("4a2a2a"), width=2)
        for _ in range(26):
            cx, cy, r = R.randint(8, 40), R.randint(6, 26), R.randint(4, 8)
            d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=R.choice([hexc("f6a6c8"), hexc("ffc2dc"), hexc("e889b4")]))
        for _ in range(30):
            im.putpixel((R.randint(6, 42), R.randint(4, 30)), hexc("ffe6f0"))
        SPR[f"tree_sakura_{v}"] = im
    # stone lantern (tōrō)
    im = new(16, 26); d = ImageDraw.Draw(im)
    st, sd = hexc("9a96a6"), hexc("5e5a6a")
    d.rectangle([4, 22, 11, 25], fill=sd); d.rectangle([6, 14, 9, 22], fill=st)
    d.rectangle([3, 9, 12, 14], fill=st); d.rectangle([5, 10, 10, 13], fill=hexc("ffd27a"))
    d.polygon([(0, 9), (15, 9), (11, 4), (4, 4)], fill=sd); d.rectangle([7, 1, 8, 4], fill=sd)
    SPR["lantern_stone"] = im
    # torii
    im = new(44, 36); d = ImageDraw.Draw(im); red, dk = hexc("d8344a"), hexc("8a1c2c")
    d.rectangle([8, 8, 11, 35], fill=red); d.rectangle([32, 8, 35, 35], fill=red)
    d.rectangle([2, 3, 41, 6], fill=red); d.rectangle([0, 1, 43, 3], fill=dk); d.rectangle([5, 12, 38, 14], fill=red)
    d.rectangle([20, 7, 23, 12], fill=dk)
    SPR["torii"] = im
    # pink bush, grass tuft
    for v in range(2):
        im = new(20, 10); d = ImageDraw.Draw(im)
        for _ in range(8):
            cx, r = R.randint(4, 15), R.randint(3, 5); d.ellipse([cx - r, 10 - 2 * r + 1, cx + r, 10 + 1], fill=R.choice([hexc("4f8a4a"), hexc("6aa85a")]))
        for _ in range(7): im.putpixel((R.randint(2, 17), R.randint(3, 8)), hexc("ffb7d5"))
        SPR[f"bush_{v}"] = im
    # ice crystal cluster + snow pile
    for v in range(2):
        im = new(24, 22); d = ImageDraw.Draw(im)
        for _ in range(4):
            cx, h, w = R.randint(5, 18), R.randint(9, 21), R.randint(2, 4)
            d.polygon([(cx - w, 22), (cx + w, 22), (cx + w, 22 - h + w), (cx, 22 - h), (cx - w, 22 - h + w)], fill=hexc("9fd2ff"))
            d.polygon([(cx - w, 22), (cx, 22), (cx, 22 - h), (cx - w, 22 - h + w)], fill=hexc("eaf8ff"))
        SPR[f"crystal_ice_{v}"] = im
        im2 = im.copy(); p2 = im2.load()
        for x in range(24):
            for y in range(22):
                c = p2[x, y]
                if c[3]: p2[x, y] = (min(255, c[0] + 60), int(c[1] * 0.35), int(c[2] * 0.45), 255)
        SPR[f"crystal_red_{v}"] = im2
        im3 = im.copy(); p3 = im3.load()
        for x in range(24):
            for y in range(22):
                c = p3[x, y]
                if c[3]: p3[x, y] = (int(c[0] * 0.8 + 40), int(c[1] * 0.55), 255, 255)
        SPR[f"crystal_cave_{v}"] = im3
    im = new(20, 8); d = ImageDraw.Draw(im); d.ellipse([0, 1, 19, 14], fill=hexc("eaf6ff")); d.ellipse([3, 1, 12, 8], fill=hexc("ffffff"))
    SPR["snowpile"] = im
    # fern, glow plant, small mushrooms
    for v in range(2):
        im = new(18, 16); px = im.load()
        for k in range(5):
            ang = math.radians(-150 + k * 30 + R.randint(-8, 8)); L = R.randint(9, 14)
            for t in range(L):
                x = int(9 + math.cos(ang) * t); y = int(15 + math.sin(ang) * t + (t * t) / 40)
                if 0 <= x < 18 and 0 <= y < 16:
                    px[x, y] = hexc("3f9a4a") if t % 3 else hexc("7ed66a")
                    if t % 2 == 0 and 0 <= x + 1 < 18 and y - 1 >= 0: px[x + 1, y - 1] = hexc("5fbf5a")
        SPR[f"fern_{v}"] = im
    im = new(12, 18); d = ImageDraw.Draw(im)
    d.line([6, 17, 6, 6], fill=hexc("2f7a3c")); d.line([6, 12, 3, 9], fill=hexc("2f7a3c")); d.line([6, 10, 9, 7], fill=hexc("2f7a3c"))
    for (x, y) in [(6, 4), (3, 8), (9, 6)]: d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=hexc("9ffff0")); im.putpixel((x, y), hexc("ffffff"))
    SPR["glowplant"] = im
    for v, cap_c in enumerate([hexc("e05a8a"), hexc("5ad0d0"), hexc("a070e0")]):
        im = new(12, 10); d = ImageDraw.Draw(im)
        d.rectangle([5, 5, 6, 9], fill=hexc("e8e0d0")); d.ellipse([1, 1, 10, 7], fill=cap_c); d.rectangle([1, 5, 10, 6], fill=(0, 0, 0, 0))
        im.putpixel((4, 3), hexc("ffffff")); im.putpixel((7, 2), hexc("ffffff"))
        SPR[f"mushroom_{v}"] = im
    # bamboo stalk (tall, 4 units) and bamboo leaves
    for v in range(2):
        im = new(10, 64); d = ImageDraw.Draw(im)
        d.rectangle([3, 0, 6, 63], fill=hexc("5fa84a")); d.rectangle([3, 0, 3, 63], fill=hexc("8fd06a")); d.rectangle([6, 0, 6, 63], fill=hexc("3f7a34"))
        for y in range(6 + v * 4, 64, 13): d.rectangle([2, y, 7, y], fill=hexc("2f5a2a"))
        for y in range(10 + v * 5, 56, 17):
            side = R.choice([-1, 1])
            d.polygon([(5, y), (5 + side * 5, y - 3), (5 + side * 4, y - 1)], fill=hexc("6ac05a"))
        SPR[f"bamboo_{v}"] = im
    # mine: crate, barrel, cart, lantern post, rocks
    im = new(14, 14); d = ImageDraw.Draw(im)
    d.rectangle([0, 0, 13, 13], fill=hexc("8a6038")); d.rectangle([0, 0, 13, 13], outline=hexc("4a3018"))
    d.line([1, 1, 12, 12], fill=hexc("5a3a1c")); d.line([1, 12, 12, 1], fill=hexc("5a3a1c")); d.rectangle([2, 2, 11, 3], fill=hexc("a87a4a"))
    SPR["crate"] = im
    im = new(12, 14); d = ImageDraw.Draw(im)
    d.rectangle([1, 0, 10, 13], fill=hexc("7a5030")); d.rectangle([1, 2, 10, 3], fill=hexc("5a5a62")); d.rectangle([1, 10, 10, 11], fill=hexc("5a5a62"))
    d.rectangle([2, 0, 3, 13], fill=hexc("9a6a40"))
    SPR["barrel"] = im
    im = new(30, 18); d = ImageDraw.Draw(im)
    d.polygon([(1, 3), (28, 3), (25, 13), (4, 13)], fill=hexc("6a6a74")); d.rectangle([1, 3, 28, 5], fill=hexc("8a8a96"))
    for x in range(5, 25, 5): d.line([x, 6, x - 1, 12], fill=hexc("4a4a52"))
    for _ in range(9): cx = R.randint(5, 24); d.ellipse([cx - 3, 0, cx + 3, 5], fill=R.choice([hexc("ffd25a"), hexc("8a6a4a"), hexc("c0a070")]))
    d.ellipse([5, 12, 11, 17], fill=hexc("2a2a30")); d.ellipse([19, 12, 25, 17], fill=hexc("2a2a30"))
    SPR["cart"] = im
    im = new(10, 30); d = ImageDraw.Draw(im)
    d.rectangle([4, 4, 5, 29], fill=hexc("5a3a20")); d.rectangle([3, 4, 8, 5], fill=hexc("5a3a20"))
    d.rectangle([6, 6, 9, 11], fill=hexc("3a2a1c")); d.rectangle([7, 7, 8, 10], fill=hexc("ffd27a"))
    SPR["lantern_post"] = im
    for v in range(2):
        im = new(16, 8); d = ImageDraw.Draw(im)
        for _ in range(4):
            cx, r = R.randint(3, 12), R.randint(2, 4); d.ellipse([cx - r, 8 - 2 * r, cx + r, 9], fill=R.choice([hexc("6a5a50"), hexc("8a7a6a"), hexc("5a4a40")]))
        SPR[f"rocks_{v}"] = im
    # support beam pieces (stretched in game): post 4px wide x 16, cross beam 16 x 4
    im = new(4, 16); d = ImageDraw.Draw(im); d.rectangle([0, 0, 3, 15], fill=hexc("6a4628")); d.rectangle([0, 0, 0, 15], fill=hexc("8a5e36")); d.rectangle([3, 0, 3, 15], fill=hexc("3e2a18"))
    SPR["beam_v"] = im
    im = new(16, 4); d = ImageDraw.Draw(im); d.rectangle([0, 0, 15, 3], fill=hexc("6a4628")); d.rectangle([0, 0, 15, 0], fill=hexc("8a5e36")); d.rectangle([0, 3, 15, 3], fill=hexc("3e2a18"))
    SPR["beam_h"] = im
    # soft glow (white, tinted in game)
    im = new(32, 32); px = im.load()
    for x in range(32):
        for y in range(32):
            r = math.hypot(x - 15.5, y - 15.5) / 16
            a = max(0.0, 1 - r) ** 2
            px[x, y] = (255, 255, 255, int(a * 255))
    SPR["glow"] = im
props()

# pack atlas (simple shelf packer, 1 px gutter)
order = sorted(SPR.items(), key=lambda kv: -kv[1].size[1])
W = 256; x = y = 0; shelf = 0; rects = {}
for name, im in order:
    w, h = im.size
    if x + w + 2 > W: x = 0; y += shelf + 2; shelf = 0
    rects[name] = (x + 1, y + 1, w, h); x += w + 2; shelf = max(shelf, h)
H = 1
while H < y + shelf + 2: H *= 2
atlas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
for name, im in SPR.items():
    rx, ry, w, h = rects[name]; atlas.paste(im, (rx, ry))
atlas.save(os.path.join(DEC, "decor_atlas.png"))
# Unity rect origin is bottom-left
entries = [{"name": n, "x": r[0], "y": H - r[1] - r[3], "w": r[2], "h": r[3]} for n, r in sorted(rects.items())]
with open(os.path.join(DEC, "decor_atlas.json"), "w") as f: json.dump({"size": [W, H], "sprites": entries}, f, indent=0)
# preview sheet
prev = atlas.resize((W * 3, H * 3), Image.NEAREST)
bg = Image.new("RGBA", prev.size, (30, 30, 46, 255)); bg.alpha_composite(prev); bg.save(os.path.expanduser("~/goober-diag/decor/atlas_preview.png"))
print("atlas", W, H, len(rects))
