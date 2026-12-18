# Procedural pixel-art zone backdrops. Drawn at 512x256, upscaled x4 (nearest) -> 2048x1024 (POT).
import random, math, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops
W,H=512,256
def grad(top,bot):
    im=Image.new('RGB',(W,H)); d=ImageDraw.Draw(im)
    for y in range(H):
        t=y/(H-1); d.line([(0,y),(W,y)],fill=tuple(int(top[i]+(bot[i]-top[i])*t) for i in range(3)))
    return im
def glow(base,draw_fn,blur=6,strength=1.0):
    g=Image.new('RGB',(W,H),(0,0,0)); draw_fn(ImageDraw.Draw(g))
    g=g.filter(ImageFilter.GaussianBlur(blur))
    if strength!=1.0: g=g.point(lambda v:int(min(255,v*strength)))
    return ImageChops.add(base,g)
def layer(base,draw_fn):
    L=Image.new('RGBA',(W,H),(0,0,0,0)); draw_fn(ImageDraw.Draw(L)); base.paste(L,(0,0),L); return base
def cave_edges(d,col,rnd,top_len,bot_len,step=6):
    # stalactites from the top, stalagmites from the bottom, jagged
    x=0
    while x<W:
        w=rnd.randint(step,step*3); l=rnd.randint(top_len//3,top_len)
        d.polygon([(x,0),(x+w,0),(x+w//2+rnd.randint(-2,2),l)],fill=col)
        x+=w-rnd.randint(0,3)
    d.rectangle([0,0,W,top_len//4],fill=col)
    x=0
    while x<W:
        w=rnd.randint(step,step*3); l=rnd.randint(bot_len//3,bot_len)
        d.polygon([(x,H),(x+w,H),(x+w//2+rnd.randint(-2,2),H-l)],fill=col)
        x+=w-rnd.randint(0,3)
    d.rectangle([0,H-bot_len//4,W,H],fill=col)
def crystal(d,x,y,h,w,c,hi,up=True):
    s=-1 if up else 1
    pts=[(x-w,y),(x-w,y+s*h*0.7),(x,y+s*h),(x+w,y+s*h*0.7),(x+w,y)]
    d.polygon(pts,fill=c); d.polygon([(x,y),(x,y+s*h),(x+w,y+s*h*0.7),(x+w,y)],fill=hi)
def finish(im,name):
    im=im.resize((W*4,H*4),Image.NEAREST); im.save(name)

def ice(r):
    im=grad((10,20,48),(28,70,110))
    im=glow(im,lambda d:[d.polygon([(x,0),(x+30,0),(x+90,H),(x+50,H)],fill=(40,90,120)) for x in (60,220,380)],blur=10)
    layer(im,lambda d:cave_edges(d,(22,44,80),r,70,60,8))
    def mid(d):
        cave_edges(d,(30,62,104),r,46,40,5)
        for _ in range(14):
            x=r.randint(0,W); crystal(d,x,H-r.randint(8,26),r.randint(18,46),r.randint(4,9),(90,170,230),(170,225,255))
        for _ in range(10):
            x=r.randint(0,W); crystal(d,x,r.randint(4,20),r.randint(14,34),r.randint(3,7),(80,150,210),(150,210,250),up=False)
    layer(im,mid)
    # frozen waterfall
    layer(im,lambda d:[d.rectangle([300+i*3,30,302+i*3,H-30],fill=(150+i*8,210,240,160)) for i in range(6)])
    # (floating specks removed 2026-12-19: Kris read them as snow/rain)
    return im
def crimson(r):
    im=grad((24,6,14),(70,14,28))
    im=glow(im,lambda d:d.ellipse([W//2-160,H-60,W//2+160,H+120],fill=(120,30,40)),blur=24)
    def walls(d):
        for side in (0,1):
            x=0 if side==0 else W
            for y in range(0,H,6):
                w=90+int(25*math.sin(y*0.07+side))+r.randint(-6,6)
                d.rectangle([x-w if side else 0,y,W if side else w,y+6],fill=(40,10,22))
    layer(im,walls)
    def cr(d):
        for _ in range(26):
            side=r.random()<0.5; x=r.randint(10,95) if side else r.randint(W-95,W-10); y=r.randint(10,H-10)
            crystal(d,x,y,r.randint(14,34),r.randint(4,8),(200,40,70),(255,120,150),up=r.random()<0.5)
    layer(im,cr)
    im=glow(im,lambda d:[d.ellipse([x-6,y-6,x+6,y+6],fill=(255,60,90)) for x,y in [(r.choice([r.randint(10,95),r.randint(W-95,W-10)]),r.randint(0,H)) for _ in range(20)]],blur=7,strength=1.3)
    # (floating specks removed 2026-12-19: Kris read them as snow/rain)
    return im
def grotto(r):
    im=grad((6,26,30),(14,60,50))
    layer(im,lambda d:cave_edges(d,(10,40,38),r,60,50,9))
    def leaves(d):
        for _ in range(7):
            # far-background leaves: dark + muted so they never read as platforms
            x=r.randint(0,W); y=r.randint(60,190); w=r.randint(26,50); h=w//3
            d.ellipse([x-w,y-h,x+w,y+h],fill=(18,58,44)); d.ellipse([x-w+5,y-h+3,x+w-5,y+h-6],fill=(26,76,54))
            d.line([(x-w+8,y),(x+w-8,y)],fill=(14,44,34),width=2)
            d.rectangle([x-1,y+h-2,x+1,y+h+10],fill=(22,66,48))
    layer(im,leaves)
    def shrooms(d):
        cave_edges(d,(16,56,48),r,30,30,5)
        for _ in range(16):
            x=r.randint(0,W); base=H-r.randint(6,22); hgt=r.randint(10,26); cw=r.randint(8,18)
            col=r.choice([(170,90,230),(80,220,210),(230,110,200)])
            d.rectangle([x-2,base-hgt,x+2,base],fill=(200,220,200)); d.pieslice([x-cw,base-hgt-cw,x+cw,base-hgt+cw],180,360,fill=col)
        for _ in range(12):
            x=r.randint(0,W); l=r.randint(30,110); d.line([(x,0),(x+r.randint(-4,4),l)],fill=(50,130,70),width=2)
    layer(im,shrooms)
    # (floating specks removed 2026-12-19: Kris read them as snow/rain)
    return im
def mine(r):
    im=grad((18,12,10),(46,30,20))
    layer(im,lambda d:cave_edges(d,(34,24,18),r,40,30,7))
    def beams(d):
        for x in range(20,W,110):
            d.rectangle([x,40,x+8,H-24],fill=(90,58,30)); d.rectangle([x+70,40,x+78,H-24],fill=(90,58,30))
            d.rectangle([x-6,34,x+84,44],fill=(110,72,38)); d.line([(x+8,48),(x+40,40)],fill=(80,50,26),width=3)
            d.line([(x+70,48),(x+40,40)],fill=(80,50,26),width=3)
            d.line([(x+39,44),(x+39,62)],fill=(60,60,60)); d.rectangle([x+35,62,x+43,72],fill=(240,180,80))
        d.rectangle([0,H-20,W,H],fill=(40,28,20))
        for x in range(0,W,10): d.rectangle([x,H-22,x+6,H-18],fill=(80,56,34))
        d.line([(0,H-24),(W,H-24)],fill=(150,150,160),width=2)
        for _ in range(4):
            x=r.randint(0,W-40); d.rectangle([x,H-40,x+30,H-26],fill=(70,70,80)); d.ellipse([x+2,H-30,x+10,H-22],fill=(30,30,30)); d.ellipse([x+20,H-30,x+28,H-22],fill=(30,30,30))
            for i in range(6): d.ellipse([x+3+i*4,H-46,x+9+i*4,H-38],fill=(230,190,60))
    layer(im,beams)
    im=glow(im,lambda d:[d.ellipse([x+39-18,67-18,x+39+18,67+18],fill=(200,120,40)) for x in range(20,W,110)],blur=10,strength=1.4)
    # (floating specks removed 2026-12-19: Kris read them as snow/rain)
    return im
def sakura(r):
    im=grad((60,40,100),(240,150,170))
    im=glow(im,lambda d:d.ellipse([W-140,120,W-60,200],fill=(255,200,160)),blur=12)
    def mts(d,col,base,amp,snow=None):
        pts=[(0,H)]; x=0
        while x<=W:
            y=base-r.randint(0,amp); pts.append((x,y)); x+=r.randint(30,70)
        pts.append((W,H)); d.polygon(pts,fill=col)
        if snow:
            for (x,y) in pts[1:-1]:
                if y<base-amp*0.6: d.polygon([(x-8,y+10),(x,y),(x+8,y+10)],fill=snow)
    layer(im,lambda d:mts(d,(120,100,160),150,80,(240,235,255)))
    layer(im,lambda d:mts(d,(90,60,120),190,50))
    def town(d):
        d.rectangle([0,H-40,W,H],fill=(50,30,70))
        x=10
        while x<W:
            w=r.randint(24,44); h=r.randint(16,30)
            d.rectangle([x,H-40-h,x+w,H-40],fill=(60,36,80)); d.polygon([(x-5,H-40-h),(x+w+5,H-40-h),(x+w//2,H-52-h)],fill=(40,26,60))
            for i in range(2): d.rectangle([x+5+i*12,H-34-h//2,x+10+i*12,H-29-h//2],fill=(255,200,120))
            x+=w+r.randint(8,30)
        px=W//3; d.rectangle([px,H-120,px+18,H-40],fill=(70,30,60))
        for i in range(4): d.polygon([(px-14+i*2,H-60-i*20),(px+32-i*2,H-60-i*20),(px+9,H-76-i*20)],fill=(110,30,50))
        tx=W//2+60; d.rectangle([tx,H-80,tx+4,H-40],fill=(200,40,50)); d.rectangle([tx+30,H-80,tx+34,H-40],fill=(200,40,50))
        d.rectangle([tx-6,H-84,tx+40,H-80],fill=(220,50,60)); d.rectangle([tx-2,H-74,tx+36,H-71],fill=(200,40,50))
        for _ in range(9):
            cx=r.randint(0,W); cy=H-r.randint(50,90)
            d.rectangle([cx-1,cy,cx+2,H-40],fill=(70,40,50))
            for _ in range(7):
                ox,oy=r.randint(-14,14),r.randint(-10,6); d.ellipse([cx+ox-8,cy+oy-6,cx+ox+8,cy+oy+6],fill=r.choice([(255,170,200),(250,140,190),(255,200,220)]))
    layer(im,town)
    # (falling petal specks removed 2026-12-19)
    return im
for name in sys.argv[1:]:
    im=globals()[name](random.Random(hash(name)%1000))
    finish(im,f'{name}.png'); print(name,'ok')
