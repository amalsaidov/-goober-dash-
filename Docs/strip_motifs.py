# Review #4: bright triangle "crystal" motifs baked into stone_cave / stone_crimson read as spikes.
# They use exactly two flat colours each: repaint those pixels with the surrounding brick colour.
import sys, numpy as np
from PIL import Image
MOTIF={'stone_cave':[(213,191,255),(180,140,255)],'stone_crimson':[(255,157,174),(255,77,109)]}
for path in sys.argv[1:]:
    key=path.split('/')[-1].replace('.png','')
    im=np.array(Image.open(path).convert('RGBA'))
    rgb=im[...,:3].astype(int)
    m=np.zeros(rgb.shape[:2],bool)
    for c in MOTIF[key]: m|=(np.abs(rgb-np.array(c)).max(-1)<=45)
    L=rgb.mean(-1); mortar=L<45
    out=im.copy(); H,W=m.shape; R=5
    ys,xs=np.nonzero(m)
    for y,x in zip(ys,xs):
        y0,y1,x0,x1=max(0,y-R),min(H,y+R+1),max(0,x-R),min(W,x+R+1)
        ok=~m[y0:y1,x0:x1] & ~mortar[y0:y1,x0:x1]
        if ok.any(): out[y,x,:3]=np.median(rgb[y0:y1,x0:x1][ok],axis=0).astype(np.uint8)
    Image.fromarray(out).save(path); print(path,int(m.sum()),'px repainted')
