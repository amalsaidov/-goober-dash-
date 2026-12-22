# Round-2 hand-designed vertical race map "Lantern Tower" (Kris template 13:13): blocks (type, x0,y0,x1,y1) in world units.
# Flow: S1 lantern shaft UP (wind + wall-jumps) -> S2 roof run -> S3 zipline DROP (bots: stair roofs under the cable)
# -> S4 rope swings over a pit (FORK: ropes = fast + coins / stepping stones = safe) -> S5 crumble bridge -> S6 second shaft UP -> finish high.
import json, sys, textwrap
from PIL import Image, ImageDraw, ImageFont
G,P,MH,MV,BNC,SPD,WLL,KZ,CP,FIN,ROPE,SAW,WIND,CRB,COIN,ZIP,SHIELD,BOOST=range(18)
B=[]
def blk(t,x0,y0,x1,y1,**k): B.append(dict(type=t,x=(x0+x1)/2,y=(y0+y1)/2,w=x1-x0,h=y1-y0,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=''))
def ground(x0,x1,top,bot=-2): blk(G,x0,bot,x1,top)
def plat(x0,x1,top): blk(P,x0,top-0.42,x1,top)
def spikes(x0,x1,y): blk(KZ,x0+0.1,y,x1-0.1,y+0.6)
def cp(x,top): blk(CP,x-0.2,top,x+0.2,top+4.5)
def coin(x,y): blk(COIN,x-0.4,y-0.4,x+0.4,y+0.4)
def rope(x,anchor,length): blk(ROPE,x-0.15,anchor-length,x+0.15,anchor)
W,H=206,46

# frame + global kill floor
blk(WLL,-7,-2,-6,H); blk(WLL,W,-2,W+1,H)
blk(KZ,-6,-7,W,-5)

# ── S1 LANTERN SHAFT: start floor, chimney 15..18 (walls 3 apart = bots wall-jump), wind for humans up to 25
ground(-6,18,0)
blk(WLL,14,3,15,32)          # left wall (open below: walk in)
blk(WLL,18,-2,19,28)         # right wall, lower -> exit right onto the roof at 28
blk(WIND,15,0.5,18,25,speed=13)
for y in (6,11,16,21): coin(16.5,y)

# ── S2 ROOF RUN (top 28 -> step up to 30), hops, spikes, two gaps
ground(19,27,28); cp(22,28)
ground(27,28.5,29.5)         # chimney stub to hop (own column: a block lying ON the roof would hide the roof from the bot graph)
ground(28.5,39,28)
spikes(33,35,28)
spikes(39,42,8)              # gap 1 (3 u): falling = back to the checkpoint
ground(42,48,28); ground(48,56,30)
blk(SPD,50,30,54,30.22)
spikes(56,59.5,8)            # gap 2 (3.5 u, boosted)
ground(59.5,74,30)
blk(BOOST,61,30.6,62,31.6)
spikes(64,65.5,30)

# ── S3 ZIPLINE DROP 73,32.5 -> 101,16 (humans); bots take the stair roofs ~4 u under the cable
blk(ZIP,73,16,101,32.5)
for x0,top in [(76,26),(81,23),(86,20),(91,17)]: plat(x0,x0+3,top)
ground(96,110,14); cp(104,14)

# ── S4 ROPE SWINGS over a spike pit. FORK: ropes (fast, coins) vs stepping stones (slow, safe)
spikes(110,146,3)
for x in (114,120,126,132): rope(x,22,5.5)
for x in (117,123,129,135): coin(x,18.2)
for x0 in (111.5,116,120.5,125,129.5,134): plat(x0,x0+2,11.5)
ground(138,146,13.5); cp(140,13.5)

# ── S5 CRUMBLE BRIDGE 146..176 (two stone rests so the pack doesn't all drop)
spikes(146,176,3)
x=146.0
while x<175.5:
    if abs(x-156.4)<0.1 or abs(x-166.8)<0.1: plat(x,x+2.2,13.5)
    else: blk(CRB,x,13.0,x+2.2,13.5)
    x+=2.6
for xc in (151,161.5,171.5): coin(xc,15.2)

# ── S6 SECOND SHAFT (wind + wall-jumps) to the high finish
ground(176,183,13.5); cp(177.5,13.5)
blk(WLL,179,16.5,180,46)
blk(WLL,183,-2,184,38)
blk(WIND,180,14,183,35,speed=13)
for y in (19,24,29,34): coin(181.5,y)
ground(184,W,38); blk(FIN,197.75,38,198.25,46)

L=dict(version=1,name="Lantern Tower",author="Built-in",startX=6.0,startY=1.0,theme="dawn",parSeconds=0,blocks=B,zones=[],decor=[])
out=sys.argv[1] if len(sys.argv)>1 else 'round2_tower.json'
json.dump(L,open(out,'w'),ensure_ascii=False,indent=1)

# ── annotated schematic
S=8; M=40; img=Image.new('RGB',(W*S+2*M+60,H*S+2*M+90),(24,26,46)); d=ImageDraw.Draw(img)
f=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial Bold.ttf',18); fs=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf',14)
def px(x,y): return M+(x+7)*S, M+(H-y)*S
col={G:(120,110,150),P:(170,140,110),SPD:(90,220,255),WLL:(110,160,110),KZ:(230,60,60),CP:(255,240,90),FIN:(255,255,255),ROPE:(210,160,90),WIND:(150,220,255),CRB:(200,120,80),COIN:(255,215,60),ZIP:(240,240,240),BOOST:(255,120,220)}
for b in B:
    x0,y0,x1,y1=b['x']-b['w']/2,b['y']-b['h']/2,b['x']+b['w']/2,b['y']+b['h']/2
    c=col.get(b['type'],(200,200,200)); t=b['type']
    if t==WIND: d.rectangle([*px(x0,y1),*px(x1,y0)],outline=c,width=2)
    elif t==ZIP: d.line([px(x0,y1),px(x1,y0)],fill=c,width=2)
    elif t==ROPE: d.line([px(b['x'],y1),px(b['x'],y0)],fill=c,width=2)
    elif t==COIN: d.ellipse([*px(x0,y1),*px(x1,y0)],fill=c)
    elif t in (CP,FIN): d.line([px(b['x'],y0),px(b['x'],y1)],fill=c,width=2)
    elif t==KZ and y0<-4: continue
    else: d.rectangle([*px(x0,y1),*px(x1,y0)],fill=c)
d.ellipse([*px(5.6,1.8),*px(6.4,1.0)],fill=(255,80,160))
for n,x,y,t in [(1,16.5,34,'Шахта: ветер + стены'),(2,40,32.5,'Крыши'),(3,84,33,'Зиплайн вниз'),(4,124,25,'Верёвки (быстро+монеты) / камни (надёжно)'),(5,160,18,'Рушащийся мост'),(6,181.5,47.5,'Шахта 2 → финиш')]:
    X,Y=px(x,y); d.ellipse([X-11,Y-11,X+11,Y+11],fill=(255,80,120)); d.text((X-5,Y-10),str(n),fill='white',font=fs); d.text((X+14,Y-9),t,fill='white',font=fs)
d.text((M,H*S+M+20),'LANTERN TOWER — раунд 2 (8→4) · вертикальная карта · жёлтые линии = чекпоинты · 206×46',fill=(255,220,120),font=f)
img.save(out.replace('.json','.png')); print(len(B),'blocks')
