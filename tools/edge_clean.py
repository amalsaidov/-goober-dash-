#!/usr/bin/env python3
"""edge_clean.py - clean the silhouette edge of SAKURA DASH sprite frames (ANIM_RULES.md, rule 10).

    python3 edge_clean.py IN_DIR OUT_DIR [--overlay IN_OVERLAY_DIR OUT_OVERLAY_DIR] [options]
    python3 edge_clean.py --check DIR [--overlay-check OVERLAY_DIR] [options]

Clean mode never writes in place (OUT_DIR must differ from IN_DIR). Pure Pillow + numpy.

What it does to every RGBA frame, in this order (canvas size and pixel positions never change):
  1. alpha -> 0 / 255 at --alpha-thr.
  2. specks: 8-connected opaque components smaller than --speck px are deleted.
  3. fringe peel, on the outer ring only (pixels that touch transparency), never deeper than --peel layers:
       a. pixels of the pipeline's light RIM colour (--rim, default #603a5d) -> transparent (exact colour only);
       b. LIGHT key-colour spill (magenta / green, lum >= T) -> transparent, up to --spill-depth layers;
          DARK spill (the dark magenta #780872 / #530655 that the pipeline's edge darkening makes of the key colour, sitting
          just inside the contour) -> recoloured to the outline colour in place, only where it is reached from the edge through
          at most --spill-depth layers of spill / contour: geometry is untouched, the magenta line is gone;
       c. a light pixel (lum >= T) whose only inner support is dark line-art (every opaque 4-neighbour that is not on the
          ring itself is darker than T) -> transparent: this is a light halo sitting OUTSIDE the drawn outline.
     A light ring pixel that has light interior behind it is REAL art (shoe, T-shirt, skin) and is kept; it gets an outline in 4.
     Dark pixels (lum < T) are never peeled, so line-art, fingers and hair spikes survive.
  4. specks again (the rim used to bridge crumbs to the body).
  4b. --smooth (off by default): fill 1-px notches, clip lone 1-px burrs. For soft upscaled frames such as the old base set.
  5. outline: every transparent 4-neighbour of a ring pixel with lum >= --T-add becomes the outline colour (--outline, default #09020b).
     T-add (24) is lower than T (60): only near-black line-art counts as "already outlined", so the contour is one uniform colour.
     Each outlined stretch is run one ring pixel further at both ends and lone dark-ish candidates are skipped (no teeth).
     On the canvas border there is no room outside, so the light border pixel itself is recoloured.
Hand overlays (--overlay): an overlay is a cut-out of its body frame. The cleaned overlay = the CLEANED body's pixels at the
overlay's opaque positions (positions the cleaner made transparent drop out), so the overlay stays pixel-exact with the body.

--check prints the metrics per frame and exits 1 if any frame fails:
  semi   pixels with 0 < alpha < 255                                   must be 0
  light  ring pixels with lum >= T, composited on the DARK and on the LIGHT background (the worse of the two)
         must be <= --max-light  (and <= --max-light-share of the ring)
  rim    ring pixels of the rim colour                                 counted inside `light`
  spill  ring pixels of a key colour (magenta / green / dark magenta)  must be <= --max-spill
  specks opaque components smaller than --speck px                     must be 0
--overlay-check: every opaque overlay pixel must be opaque in the body frame of the same name and have the same colour.
"""
import argparse, os, sys, glob, json
import numpy as np
from PIL import Image

LUMW = np.array([0.299, 0.587, 0.114], np.float32)
DARK_BG = (0x1a, 0x1d, 0x28)
LIGHT_BG = (0xe8, 0xe8, 0xe8)


def hexc(s):
    s = s.lstrip('#')
    return tuple(int(s[i:i + 2], 16) for i in (0, 2, 4))


def lum(rgb):
    return rgb.astype(np.float32) @ LUMW


def shift(m, dx, dy, fill=False):
    o = np.full_like(m, fill)
    H, W = m.shape[:2]
    o[max(0, dy):H + min(0, dy), max(0, dx):W + min(0, dx)] = m[max(0, -dy):H + min(0, -dy), max(0, -dx):W + min(0, -dx)]
    return o


N4 = ((1, 0), (-1, 0), (0, 1), (0, -1))
N8 = N4 + ((1, 1), (1, -1), (-1, 1), (-1, -1))


def dil4(m):
    o = m.copy()
    for dx, dy in N4:
        o |= shift(m, dx, dy)
    return o


def dil8(m):
    o = m.copy()
    for dx, dy in N8:
        o |= shift(m, dx, dy)
    return o


def ring_of(m):
    """opaque pixels with a transparent 4-neighbour; the canvas border counts as transparent outside"""
    inner = m.copy()
    for dx, dy in N4:
        inner &= shift(m, dx, dy, fill=False)
    return m & ~inner


def components_small(m, limit):
    """mask of all 8-connected components of m that have fewer than `limit` pixels, and their count.
    The big components are flood-filled with numpy; only the small remainder is walked in Python."""
    small = np.zeros_like(m)
    count = 0
    rest = m.copy()
    H, W = m.shape
    while rest.any():
        ys, xs = np.nonzero(rest)
        seed = np.zeros_like(m)
        seed[ys[0], xs[0]] = True
        n_prev = 0
        cur = seed
        # geodesic dilation, doubling the number of steps between convergence tests
        steps = 1
        while True:
            for _ in range(steps):
                cur = dil8(cur) & rest
            n = int(cur.sum())
            if n == n_prev:
                break
            n_prev = n
            steps = min(steps * 2, 64)
        if n_prev < limit:
            small |= cur
            count += 1
        rest &= ~cur
    return small, count


def spill_mask(rgb):
    r, g, b = [rgb[..., i].astype(np.int32) for i in range(3)]
    magenta = (r - g > 70) & (b - g > 60) & (r >= b - 20) & (r > 120)
    green = (g - np.maximum(r, b) > 40) & (g > 90)
    # the pipeline's edge-darkening turns magenta spill into dark magenta (#780872, #530655): r ~ b, almost no green
    mx = np.maximum(r, b); mn = np.minimum(r, b)
    dark_magenta = (g * 4 <= mn) & (np.abs(r - b) * 10 <= mx * 3) & (mx >= 60)
    return magenta | green | dark_magenta


def composite(a, bg):
    al = a[..., 3:4].astype(np.float32) / 255
    return a[..., :3].astype(np.float32) * al + np.array(bg, np.float32) * (1 - al)


def metrics(a, cfg):
    """a: RGBA uint8. Returns dict of edge metrics (see module docstring)."""
    al = a[..., 3]
    vis = al > 0
    ring = ring_of(vis) | ((al > 0) & (al < 255))
    nring = int(ring.sum())
    ld = lum(composite(a, DARK_BG)) >= cfg.T
    ll = lum(composite(a, LIGHT_BG)) >= cfg.T
    rgb = a[..., :3]
    rimc = np.array(cfg.rim_rgb, np.uint8)
    rim = ring & (rgb == rimc).all(-1) & (al == 255)
    sp = ring & spill_mask(rgb)
    small, nspeck = components_small(al >= cfg.alpha_thr, cfg.speck)
    m = dict(opaque=int(vis.sum()), ring=nring,
             semi=int(((al > 0) & (al < 255)).sum()),
             light_dark=int((ring & ld).sum()), light_light=int((ring & ll).sum()),
             rim=int(rim.sum()), spill=int(sp.sum()),
             specks=int(nspeck), speck_px=int(small.sum()))
    m['light'] = max(m['light_dark'], m['light_light'])
    m['light_share'] = round(m['light'] / nring, 4) if nring else 0.0
    m['semi_ring_share'] = round(m['semi'] / nring, 4) if nring else 0.0
    fails = []
    if m['semi'] > 0: fails.append('semi')
    if m['light'] > cfg.max_light or m['light_share'] > cfg.max_light_share: fails.append('light')
    if m['spill'] > cfg.max_spill: fails.append('spill')
    if m['specks'] > 0: fails.append('specks')
    m['fail'] = fails
    return m


def clean(a, cfg, stats=None):
    """a: RGBA uint8 -> cleaned RGBA uint8, same shape."""
    a = a.copy()
    outl = np.array(cfg.outline_rgb, np.uint8)
    st = dict(cover_px=0, speck_px=0, rim_px=0, spill_px=0, halo_px=0, outline_px=0, border_px=0)
    m = a[..., 3] >= cfg.alpha_thr
    rgb = a[..., :3].copy()
    L = lum(rgb)
    # 2. specks
    small, _ = components_small(m, cfg.speck)
    st['speck_px'] += int(small.sum()); m &= ~small
    # 3a. rim (one layer, exact colour)
    rimc = np.array(cfg.rim_rgb, np.uint8)
    if not cfg.keep_rim:
        for _ in range(cfg.peel):          # the rim is 1 px, but it fills 2-px slits between limbs from both sides
            r = ring_of(m) & (rgb == rimc).all(-1)
            if not r.any(): break
            st['rim_px'] += int(r.sum()); m &= ~r
    # 3b/3c. spill and light halo outside dark line-art, up to cfg.peel layers
    sp_all = spill_mask(rgb)
    for i in range(max(cfg.peel, cfg.spill_depth)):
        ring = ring_of(m)
        sp = ring & sp_all & (L >= cfg.T) if i < cfg.spill_depth else np.zeros_like(m)
        halo = np.zeros_like(m)
        if i < cfg.peel:
            inner = m & ~ring
            has_inner = np.zeros_like(m); light_inner = np.zeros_like(m)
            for dx, dy in N4:
                s = shift(inner, dx, dy)
                has_inner |= s
                light_inner |= s & (shift(L, dx, dy, fill=0) >= cfg.T)
            halo = ring & (L >= cfg.T) & has_inner & ~light_inner & ~sp
        if not (sp.any() or halo.any()):
            break
        st['spill_px'] += int(sp.sum()); st['halo_px'] += int(halo.sum())
        m &= ~(sp | halo)
    # 3b'. dark spill (the pipeline's edge darkening made it dark magenta) -> outline colour, in place. It is reached from the
    # edge through at most spill_depth layers of spill / old contour, so the same colour deep inside the body is not touched.
    is_outl = (rgb == outl).all(-1)
    dsp = sp_all & (L < cfg.T) & m
    reach = ring_of(m); fix = np.zeros_like(m)
    for _ in range(cfg.spill_depth + 1):
        fix |= reach & dsp
        reach |= dil4(fix | (reach & is_outl)) & m
    st['cover_px'] = int(fix.sum())
    rgb[fix] = outl; L[fix] = float(lum(outl))
    # 4. specks again
    small, _ = components_small(m, cfg.speck)
    st['speck_px'] += int(small.sum()); m &= ~small
    # 4b. optional (--smooth, for soft upscaled frames): one pass that fills 1-px notches (transparent pixel with >= 3 opaque
    # 4-neighbours takes the colour of one of them) and clips lone 1-px burrs (opaque pixel with <= 1 opaque 8-neighbours)
    if cfg.smooth:
        cnt = np.zeros(m.shape, np.int32)
        for dx, dy in N4:
            cnt += shift(m, dx, dy)
        notch = ~m & (cnt >= 3)
        for dx, dy in N4:
            src = shift(m, dx, dy) & notch
            rgb[src] = shift(rgb, dx, dy, fill=0)[src]
        L = lum(rgb)
        c8 = np.zeros(m.shape, np.int32)
        for dx, dy in N8:
            c8 += shift(m, dx, dy)
        burr = m & (c8 <= 1)
        st['smooth_px'] = int(notch.sum() + burr.sum())
        m = (m | notch) & ~burr
    # 5. outline outside every light ring pixel
    ring = ring_of(m)
    need = ring & (L >= cfg.T_add)
    # keep the contour continuous instead of toothed where the edge luminance wobbles around T-add:
    # drop a lone dark-ish candidate, then run the outline one ring pixel further along both ends of every stretch
    around = np.zeros_like(m)
    for dx, dy in N8:
        around |= shift(need, dx, dy)
    need &= around | (L >= cfg.T)
    need = ring & dil8(need) & ~(rgb == outl).all(-1)
    add = dil4(need) & ~m
    H, W = m.shape
    border = np.zeros_like(m); border[0, :] = border[-1, :] = True; border[:, 0] = border[:, -1] = True
    onb = need & border
    rgb[add] = outl; rgb[onb] = outl
    st['outline_px'] = int(add.sum()); st['border_px'] = int(onb.sum())
    m |= add
    out = np.zeros_like(a)
    out[..., :3] = np.where(m[..., None], rgb, 0)
    out[..., 3] = np.where(m, 255, 0)
    if stats is not None:
        stats.update(st)
    return out


def load(p):
    return np.array(Image.open(p).convert('RGBA'))


def save(a, p):
    Image.fromarray(a, 'RGBA').save(p, optimize=True)


def overlay_from(body_clean, ov_src, cfg):
    m = (ov_src[..., 3] >= cfg.alpha_thr) & (body_clean[..., 3] > 0)
    o = np.zeros_like(body_clean)
    o[m] = body_clean[m]
    return o


def overlay_check(body, ov):
    """number of opaque overlay pixels that are not identical to the body pixel under them"""
    if body.shape != ov.shape:
        return -1
    m = ov[..., 3] > 0
    bad = m & ((body[..., 3] == 0) | (ov[..., :3] != body[..., :3]).any(-1) | (ov[..., 3] != 255))
    return int(bad.sum())


def fmt(name, m, extra=''):
    return (f"{name:34s} ring {m['ring']:5d}  semi {m['semi']:5d}  light {m['light']:5d} ({m['light_share']*100:5.1f}%)"
            f" [dark-bg {m['light_dark']:4d} light-bg {m['light_light']:4d}]  rim {m['rim']:5d}  spill {m['spill']:4d}"
            f"  specks {m['specks']:2d}/{m['speck_px']:3d}px{extra}  {'FAIL ' + ','.join(m['fail']) if m['fail'] else 'ok'}")


def summarise(ms):
    k = ['ring', 'semi', 'light', 'light_dark', 'light_light', 'rim', 'spill', 'specks', 'speck_px']
    s = {x: int(sum(m[x] for m in ms)) for x in k}
    s['frames'] = len(ms); s['failed'] = sum(1 for m in ms if m['fail'])
    s['light_share'] = round(s['light'] / s['ring'], 4) if s['ring'] else 0.0
    s['semi_share'] = round(s['semi'] / s['ring'], 4) if s['ring'] else 0.0
    return s


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('src'); ap.add_argument('dst', nargs='?')
    ap.add_argument('--check', action='store_true', help='only measure SRC; exit 1 if a frame fails')
    ap.add_argument('--overlay', nargs=2, metavar=('IN', 'OUT'), help='hand overlay folder for SRC and where to write the cleaned overlays')
    ap.add_argument('--overlay-check', metavar='DIR', help='with --check: overlay folder that must match SRC pixel for pixel')
    ap.add_argument('--alpha-thr', type=int, default=128, help='alpha >= this is opaque (default 128)')
    ap.add_argument('--T', type=float, default=60.0, help='outline luminance threshold: ring pixels at or above it are "light" (default 60, the pipeline\'s T)')
    ap.add_argument('--T-add', type=float, default=24.0, help='clean: a ring pixel at or above this luminance gets an outline pixel outside it (default 24: only near-black line-art counts as an outline already)')
    ap.add_argument('--speck', type=int, default=12, help='detached components smaller than this many px are specks (default 12)')
    ap.add_argument('--peel', type=int, default=2, help='max fringe layers to peel (default 2)')
    ap.add_argument('--spill-depth', type=int, default=3, help='max layers of key-colour spill to peel from the edge inwards (default 4)')
    ap.add_argument('--outline', default='09020b'); ap.add_argument('--rim', default='603a5d')
    ap.add_argument('--smooth', action='store_true', help='clean: fill 1-px notches and clip lone 1-px burrs before outlining (for soft, upscaled frames)')
    ap.add_argument('--keep-rim', action='store_true', help='do not strip the light rim (then the check will fail on it)')
    ap.add_argument('--max-light', type=int, default=6, help='check: allowed light ring pixels per frame (default 6)')
    ap.add_argument('--max-light-share', type=float, default=0.01, help='check: allowed share of the ring (default 0.01)')
    ap.add_argument('--max-spill', type=int, default=2)
    ap.add_argument('--json', help='write per-frame metrics to this file')
    ap.add_argument('-q', '--quiet', action='store_true', help='print only failures and the summary')
    cfg = ap.parse_args()
    cfg.outline_rgb = hexc(cfg.outline); cfg.rim_rgb = hexc(cfg.rim)
    files = sorted(glob.glob(os.path.join(cfg.src, '*.png')))
    if not files:
        print('no PNG frames in', cfg.src); return 2
    res = {}; bad = 0
    if cfg.check:
        for f in files:
            n = os.path.basename(f); a = load(f); m = metrics(a, cfg); extra = ''
            if cfg.overlay_check:
                p = os.path.join(cfg.overlay_check, n)
                if os.path.exists(p):
                    m['overlay_mismatch'] = overlay_check(a, load(p)); extra = f"  ov-mismatch {m['overlay_mismatch']}"
                    if m['overlay_mismatch'] != 0: m['fail'].append('overlay')
                else:
                    m['overlay_mismatch'] = None
            res[n] = m; bad += bool(m['fail'])
            if m['fail'] or not cfg.quiet: print(fmt(n, m, extra))
    else:
        if not cfg.dst: ap.error('OUT_DIR is required unless --check')
        same = lambda x, y: os.path.realpath(x) == os.path.realpath(y)
        if same(cfg.src, cfg.dst) or (cfg.overlay and (same(*cfg.overlay) or same(cfg.overlay[1], cfg.src))):
            ap.error('refusing to write in place: the output folder must differ from the input folder')
        os.makedirs(cfg.dst, exist_ok=True)
        if cfg.overlay: os.makedirs(cfg.overlay[1], exist_ok=True)
        for f in files:
            n = os.path.basename(f); a = load(f); st = {}
            c = clean(a, cfg, st); assert c.shape == a.shape
            save(c, os.path.join(cfg.dst, n))
            m = metrics(c, cfg); m['before'] = metrics(a, cfg); m['changed'] = st; extra = ''
            if cfg.overlay:
                p = os.path.join(cfg.overlay[0], n)
                if os.path.exists(p):
                    o = overlay_from(c, load(p), cfg); save(o, os.path.join(cfg.overlay[1], n))
                    m['overlay_mismatch'] = overlay_check(c, o); m['overlay_px'] = int((o[..., 3] > 0).sum())
                    extra = f"  ov {m['overlay_px']}px mismatch {m['overlay_mismatch']}"
                    if m['overlay_mismatch'] != 0: m['fail'].append('overlay')
            res[n] = m; bad += bool(m['fail'])
            if m['fail'] or not cfg.quiet: print(fmt(n, m, extra))
        if cfg.overlay:
            for p in sorted(glob.glob(os.path.join(cfg.overlay[0], '*.png'))):
                if os.path.basename(p) not in res: print('WARNING: overlay without a body frame:', os.path.basename(p))
    s = summarise(list(res.values()))
    print(f"-- {cfg.src}: {s['frames']} frames, ring {s['ring']} px, semi {s['semi']} ({s['semi_share']*100:.1f}% of ring), "
          f"light {s['light']} ({s['light_share']*100:.1f}%), rim {s['rim']}, spill {s['spill']}, specks {s['specks']} ({s['speck_px']} px), FAILED {s['failed']}/{s['frames']}")
    if not cfg.check:
        b = summarise([m['before'] for m in res.values()])
        print(f"   before: semi {b['semi']} ({b['semi_share']*100:.1f}%), light {b['light']} ({b['light_share']*100:.1f}%), rim {b['rim']}, spill {b['spill']}, specks {b['specks']}, failed {b['failed']}/{b['frames']}")
    if cfg.json:
        json.dump(dict(summary=s, frames=res, thresholds=dict(alpha_thr=cfg.alpha_thr, T=cfg.T, T_add=cfg.T_add, speck=cfg.speck, peel=cfg.peel, spill_depth=cfg.spill_depth, outline=cfg.outline, rim=cfg.rim,
                  max_light=cfg.max_light, max_light_share=cfg.max_light_share, max_spill=cfg.max_spill)), open(cfg.json, 'w'), indent=1)
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
