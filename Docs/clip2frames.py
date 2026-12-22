# clip2frames.py <clip.mp4> <set> <name> [fps=15] [h=420]
# Kling clip (hero on flat green) -> chroma-keyed frames on the SAME canvas/anchor as menu_<set>_idle
# (scale from body height, feet bottom-aligned, feet x matched) -> Resources/Characters/anim/<set>/<name>/f_NNN.png
import sys, os, glob, shutil, subprocess, statistics
import numpy as np
from PIL import Image
vid, st, name = sys.argv[1], sys.argv[2], sys.argv[3]
fps = int(sys.argv[4]) if len(sys.argv) > 4 else 15
OUTH = int(sys.argv[5]) if len(sys.argv) > 5 else 420
C = '/Users/mac/UnityProjects/Goober Dash/Assets/Resources/Characters'
tmp = f'/private/tmp/claude-502/s/474948488686/scratchpad/c2f_{st}_{name}'; shutil.rmtree(tmp, True); os.makedirs(tmp)
subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', vid, '-vf', f'fps={fps}', f'{tmp}/%03d.png'], check=True)
def key(im):
    a = np.array(im.convert('RGB')).astype(np.int16); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    green = (g > 110) & (g > r + 45) & (g > b + 35)
    alpha = np.where(green, 0, 255).astype(np.uint8)
    spill = (g > r) & (g > b) & ~green
    a[..., 1] = np.where(spill, np.maximum(r, b), g)
    out = np.dstack([a.clip(0, 255).astype(np.uint8), alpha])
    im = Image.fromarray(out, 'RGBA')
    # drop specks: keep pixels with alpha after a tiny erode/dilate is overkill; just clean isolated noise via bbox later
    return im
def bbox(im): return im.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox()
def feet_cx(im, b):
    a = np.array(im.getchannel('A'))[int(b[3] - (b[3] - b[1]) * 0.10):b[3], b[0]:b[2]]
    return b[0] + np.where(a > 40)[1].mean()
ref = Image.open(f'{C}/menu_{st}_idle.png').convert('RGBA'); rb = bbox(ref); W, H = ref.size
frames = [key(Image.open(p)) for p in sorted(glob.glob(f'{tmp}/*.png'))]
f0 = frames[0]; b0 = bbox(f0)
s = (rb[3] - rb[1]) / (b0[3] - b0[1])                       # one scale for the whole clip (no breathing "zoom")
cx0 = feet_cx(f0, b0); bot0 = b0[3]; rcx = feet_cx(ref, rb)
# canvas: idle canvas widened/heightened so motion never clips; idle's feet anchor kept (bottom margin + x offset from centre)
union = None
for im in frames:
    b = bbox(im); union = b if union is None else (min(union[0], b[0]), min(union[1], b[1]), max(union[2], b[2]), max(union[3], b[3]))
half = int(max(cx0 - union[0], union[2] - cx0) * s + abs(rcx - W / 2) + 6)
CW = max(W, 2 * half); top = int((bot0 - union[1]) * s) + 6; CH = max(H, top + (H - rb[3]))
k = OUTH / CH                                                 # store small: the lobby shows the hero ~300-600 px tall
out = f'{C}/anim/{st}/{name}'; shutil.rmtree(out, True); os.makedirs(out)
for i, im in enumerate(frames):
    big = im.resize((round(im.width * s), round(im.height * s)), Image.LANCZOS)
    can = Image.new('RGBA', (CW, CH), (0, 0, 0, 0))
    can.paste(big, (int(round(CW / 2 + (rcx - W / 2) - cx0 * s)), int(round(CH - (H - rb[3]) - bot0 * s))), big)
    can = can.resize((round(CW * k), OUTH), Image.LANCZOS)
    can.save(f'{out}/f_{i:03d}.png')
open(f'{out}/info.txt','w').write(f'{CH/OUTH:.5f} {len(frames)} {fps}')
print(st, name, len(frames), 'frames', (round(CW * k), OUTH), 'idle canvas', (W, H), 'k', round(k, 3))
