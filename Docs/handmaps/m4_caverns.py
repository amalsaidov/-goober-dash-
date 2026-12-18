# Hand-designed map #3 "Sakura Caverns": surface -> ICE hall (down, zigzag) -> CRIMSON shaft (up, saws)
# -> GROTTO (down, leaves + mushrooms) -> MINES (long run left) -> finish. Units = tiles, y up.
import json, sys
W, H = 144, 72
rock = [[False]*H for _ in range(W)]
def fill(x0,x1,y0,y1,v=True):
    for x in range(x0,x1):
        for y in range(y0,y1): rock[x][y]=v
def carve(x0,x1,y0,y1): fill(x0,x1,y0,y1,False)
extra=[]
def B(t,x,y,w,h,**k): extra.append(dict(type=t,x=x,y=y,w=w,h=h,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=""))
GROUND,PLAT,MOVH,MOVV,BOUNCE,SPEED,WALL,KILL,CP,FIN,ROPE,SAW,WIND,CRUMBLE,COIN,ZIP,SHIELD,BOOST,FLOOD=range(19)
def coin(x,y): B(COIN,x,y,0.8,0.8)
def crumble(x0,x1,top): B(CRUMBLE,(x0+x1)/2,top-0.25,x1-x0,0.5)
def wind(x0,x1,y0,y1,lift=13.0): B(WIND,(x0+x1)/2,(y0+y1)/2,x1-x0,y1-y0,speed=lift)
def spikes(x0,x1,y): B(KILL,(x0+x1)/2,y+0.3,x1-x0-0.2,0.6)
def ceilspikes(x0,x1,y): B(KILL,(x0+x1)/2,y-0.3,x1-x0-0.2,0.6)
def plat(x0,x1,top): B(PLAT,(x0+x1)/2,top-0.21,x1-x0,0.42)
def speed(x0,x1,top): B(SPEED,(x0+x1)/2,top+0.11,x1-x0,0.22)
def saw(x,y,dist,spd=2.0): B(SAW,x,y,1.3,1.3,distance=dist,speed=spd)      # moves horizontally +-dist
def mush(x,top): B(BOUNCE,x,top+0.15,2.0,0.3)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))

fill(0,W,0,64)

# ── Z0 SURFACE (start, run LEFT to the ice hole)
fill(84,W,64,68)                                    # hill on the right: not that way
B(CP,80,66.5,0.4,4.5)
fill(70,72,64,66)                                   # crate
carve(62,66,62,64); spikes(62,66,62)                # pit
carve(47,56,58,64)                                  # the hole into the ice hall
zone("sakura",0,W,58,72)

# ── Z1 ICE HALL x6..58 y32..58: zigzag down (L1 left, L2 right), icicles
carve(6,58,32,58)
fill(16,58,51,52)                                   # L1 top 52, run LEFT
spikes(44,46,52); fill(36,37,52,54); ceilspikes(22,34,58)   # spikes, ice stub, icicles: no double jump
fill(6,46,44,45)                                    # L2 top 45, run RIGHT
carve(20,26,44,45); crumble(22,24,45)               # broken ice: the float cracks under you
fill(32,34,45,46); spikes(38,40,45)
spikes(6,45,32)                                     # floor under L2 is deadly
B(CP,52,34.5,0.4,4.5)
carve(58,64,32,36)                                  # tunnel to the shaft
zone("ice",6,58,32,58)

# ── Z2 CRIMSON SHAFT x64..74 y32..60: climb UP, saws sweep across
carve(64,74,32,60)
for i in range(7):
    top=35+i*3                                     # same side = 6 apart (> double jump): you must zigzag
    if i%2==0: fill(70,74,int(top)-1,int(top))     # rock ledges on the walls (not thin planks: no head-bumps)
    else:      fill(64,68,int(top)-1,int(top))
ceilspikes(64,68,43); ceilspikes(70,74,46)              # spiky undersides: don't jump too high
B(CP,72,42.6,0.4,3)                                 # mid-shaft checkpoint
carve(74,82,56,60)                                  # exit tunnel at the top, to the right
B(CP,78,58.5,0.4,4)
zone("crimson",64,74,32,60)

# ── Z3 GROTTO x82..138 y30..60: down to the right on leaves; mushrooms = shortcut
carve(82,138,30,60)
fill(82,90,52,56)                                   # entrance ledge top 56
plat(93,96,54); plat(99,102,52); plat(105,108,50)   # leaves
fill(110,121,46,47); spikes(114,116,47)             # ledge A top 47
B(CP,112,49.5,0.4,4.5)
plat(123,126,44); plat(128,131,41)                  # leaves
fill(126,138,36,37); carve(130,138,36,37)           # ledge B with a hole -> mines
spikes(82,126,30)                                   # poison pool
fill(96,98,30,38); mush(97,38)                      # mushroom island: bounce back up if you fall short
fill(118,120,30,36); mush(119,36)
zone("grotto",80,140,30,60)

# ── Z4 MINES y6..18: long run LEFT with steps down
carve(130,138,18,36)                                # drop shaft
carve(4,136,12,18); carve(4,96,9,12); carve(4,50,6,9)
B(CP,128,14.5,0.4,4)
carve(122,125,10,12); spikes(122,125,10)            # pit
fill(116,118,12,14)                                 # cart
fill(104,110,16,18); spikes(106,108,12)             # low beam: flat hop
speed(98,102,12)
carve(86,91,7,9); spikes(86,91,7)                   # boosted long jump after the step down
fill(78,80,9,11)                                    # cart
carve(70,73,7,9); spikes(70,73,7)
B(CP,66,11.5,0.4,4)
ceilspikes(54,64,18); spikes(58,60,9)               # crystals above: small hop only
carve(40,44,4,6); spikes(40,44,4)
fill(30,32,6,8); fill(26,28,6,9); spikes(20,23,6)
B(FIN,9,10,0.5,8)
zone("mine",0,140,0,30)


# ── organic cave edges: stalactites / bumps (deterministic pattern, skipping path headroom)
PAT=[0,1,2,1,0,0,1,3,2,1,0,1,0,0,2,1]
def teeth(x0,x1,ceil,maxlen,skip=()):
    for x in range(x0,x1):
        if any(a<=x<b for a,b in skip): continue
        n=min(PAT[(x*7)%len(PAT)],maxlen)
        if n: fill(x,x+1,ceil-n,ceil)
def bumps(x0,x1,floor,maxh):
    for x in range(x0,x1):
        n=min(PAT[(x*5+3)%len(PAT)],maxh)
        if n: fill(x,x+1,floor,floor+n)
teeth(6,58,58,2,skip=((45,58),))                     # ice ceiling
teeth(82,138,60,2,skip=((82,124),))                   # grotto ceiling
fill(6,8,32,58); teeth(8,10,58,3)                    # ice left wall thicker
bumps(124,130,30,2)                                  # grotto floor right (safe rock)
# ice: crystal pillar between the ledges + float path alternative
fill(26,28,45,48); plat(10,13,49)                    # crystal + a high float
# grotto extras: hanging vines over the leaf gaps, a high mushroom shortcut
B(ROPE,103.5,57,0.3,4); B(ROPE,126,55,0.3,6)
plat(95,99,57); crumble(103,108,57); plat(112,117,56.5)   # upper leaves (faster, saws); the middle one crumbles
saw(101,58.3,1.6,2.0); saw(110,58.0,1.4,2.4)
fill(120,124,53,54)                                  # catches the upper route, drop to ledge B side

# ── NEW MECHANICS: updraft in the shaft (human shortcut) + sakura coins (risky lines pay)
wind(68.1,69.9,36,56)                               # top 56: the rider overshoots ~2.4 → head stays under the 60 ceiling
for y in (42,47,52,56.5): coin(69,y)
for x,y in [(74,65),(71,67.4),(64,65.2),(40,53.2),(30,53.2),(11.5,50.4),(23,46.4),(14,45.8),
            (97,58.4),(105.5,58.6),(114.5,58.2),(119,48),(100,13),(88.5,10.6),(35,7.2),(15,7.2),(133,40),(129.5,42.4)]:
    coin(x,y)

# power-ups: shields before spike runs, boosts on long sprints
B(SHIELD,52,53.4,1,1); B(SHIELD,111,48.4,1,1); B(BOOST,127,13.4,1,1); B(BOOST,74.5,59.0,1,1)

# ── frame
B(WALL,-0.275,36,0.55,72); B(WALL,W+0.275,36,0.55,72)
B(KILL,W/2,-3,W+14,4)

def zid(x,y):
    for k,z in enumerate(zones):
        if z['x0']<=x+0.5<=z['x1'] and z['y0']<=y+0.5<=z['y1']: return k
    return -1
used=[[False]*H for _ in range(W)]
blocks=[]
for y in range(H-1,-1,-1):
    x=0
    while x<W:
        if not rock[x][y] or used[x][y]: x+=1; continue
        e=x
        while e+1<W and rock[e+1][y] and not used[e+1][y]: e+=1
        y0=y
        while y0-1>=0 and all(rock[i][y0-1] and not used[i][y0-1] for i in range(x,e+1)): y0-=1
        for i in range(x,e+1):
            for j in range(y0,y+1): used[i][j]=True
        blocks.append(dict(type=GROUND,x=(x+e+1)/2,y=(y0+y+1)/2,w=e+1-x,h=y+1-y0,speed=2.0,distance=3.2,colorHex=""))
        x=e+1
L=dict(version=1,name="Sakura Caverns",author="Built-in",startX=78.0,startY=65.0,theme="night",parSeconds=81,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
