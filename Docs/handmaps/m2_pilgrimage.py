# Hand-designed map #1 "Sakura Pilgrimage". Units = tiles (1 world unit). y up.
import json, sys
W, H = 196, 54
rock = [[False]*H for _ in range(W)]
def fill(x0,x1,y0,y1,v=True):
    for x in range(x0,x1):
        for y in range(y0,y1): rock[x][y]=v
def carve(x0,x1,y0,y1): fill(x0,x1,y0,y1,False)
extra=[]
def B(t,x,y,w,h,**k): extra.append(dict(type=t,x=x,y=y,w=w,h=h,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=""))
GROUND,PLAT,MOVH,MOVV,BOUNCE,SPEED,WALL,KILL,CP,FIN,ROPE,SAW,WIND,CRUMBLE,COIN,ZIP,SHIELD,BOOST,FLOOD=range(19)
def zipline(hx,hy,lx,ly): B(ZIP,(hx+lx)/2,(hy+ly)/2,abs(lx-hx),hy-ly,speed=(2.0 if lx>hx else -2.0))
def coin(x,y): B(COIN,x,y,0.8,0.8)
def wind(x0,x1,y0,y1,lift=13.0): B(WIND,(x0+x1)/2,(y0+y1)/2,x1-x0,y1-y0,speed=lift)
def spikes(x0,x1,y): B(KILL,(x0+x1)/2,y+0.3,x1-x0-0.2,0.6)
def ceilspikes(x0,x1,y): B(KILL,(x0+x1)/2,y-0.3,x1-x0-0.2,0.6)
def plat(x0,x1,top): B(PLAT,(x0+x1)/2,top-0.21,x1-x0,0.42)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))

def speed(x0,x1,top): B(SPEED,(x0+x1)/2,top+0.11,x1-x0,0.22)
def chimney(farX,floor,farTop,side):   # side=+1: far wall on the right
    B(WALL,farX-side*0.275,(floor+farTop)/2,0.55,farTop-floor)
    nx=farX-side*(3+0.275); B(WALL,nx,(floor+2.1+farTop+5)/2,0.55,farTop+5-floor-2.1)

# ── Z1 TOWN street y=10: every 3-4 tiles an action
fill(0,44,0,10)
carve(8,11,8,10); spikes(8,11,8)                  # pit
fill(14,16,10,12); fill(16,18,10,14)              # crate stair
carve(18,22,8,10); spikes(18,22,8)                # jump down over a pit
fill(22,24,10,12)                                 # crate
fill(27,33,14,15); spikes(29,31,10)               # beam overhead + spikes: LOW hop
carve(36,40,8,10); spikes(36,40,8)                # pit under the roof stairs
plat(34,37,13); plat(39,44,15.5)                  # stairs to the ROOF route
zone("town",0,44,0,30)

# ── Z2 HOUSE: roof (fast, risky) / cellar (safe, longer)
fill(44,82,0,18)
carve(49,53,15,18); spikes(49,53,15)              # roof gap
fill(56,57,18,20); fill(59,60,18,21)              # chimney stacks to hop
carve(62,66,15,18); spikes(62,66,15)              # roof gap
speed(68,72,18)                                   # speed strip → long jump
carve(74,78,15,18); spikes(74,78,15)              # wide-ish gap after the boost
carve(44,52,10,14); carve(50,53,4,14)             # cellar door, drop
carve(50,82,4,9)                                  # cellar corridor (5 high)
spikes(56,58,4); fill(61,63,4,6); spikes(66,68,4)
carve(72,82,4,14)
fill(74,76,4,6); fill(77,79,4,8); fill(79,82,4,10)
zone("roofs",44,82,14,32); zone("cellar",44,82,0,14)

# ── Z3 COURTYARD + wall-jump well up the cliff
fill(82,96,0,10)
B(CP,85,12.5,0.4,5); spikes(88,90,10)
chimney(96,10,40,+1)
zone("town",82,96,0,32)

# ── MOUNTAIN x 96..164 (cliff top y=40)
fill(96,164,0,40)
B(CP,99,42.5,0.4,5)
carve(102,106,36,40); spikes(102,106,36); B(ROPE,104,46,0.3,5)     # chasm + rope
carve(110,122,36,40); spikes(110,122,36)                           # bamboo grove: poles of different heights
fill(112,114,36,41); fill(116,118,36,42); fill(120,122,36,41)
fill(124,130,45,46); ceilspikes(124,130,45); fill(126,128,40,41)   # hanging trunk with spikes: hop the root LOW
carve(132,134,38,40); spikes(132,134,38)
carve(136,140,28,40)                                               # shaft down into the cave
fill(140,164,40,52)                                                # the peak — forest ends here
zone("bamboo",96,142,36,54)

# upper cave y 28..33, runs LEFT
carve(100,140,28,33)
B(CP,134,30.5,0.4,4.5)
carve(128,132,26,28); spikes(128,132,26)
fill(118,120,28,29); ceilspikes(114,124,33)
carve(106,113,26,28); spikes(106,113,26); fill(109,110,26,28)
carve(100,104,14,28)                                               # drop to the lower cave
# lower cave y 14..19, runs RIGHT out of the mountain
carve(100,164,14,19)
B(CP,103,16.5,0.4,4.5)
spikes(108,110,14); fill(113,114,14,16)
fill(118,126,18,19); spikes(121,123,14)                            # low ceiling + spikes
carve(130,134,12,14); spikes(130,134,12)
carve(140,147,12,14); spikes(140,147,12); fill(143,144,12,14)
speed(150,154,14); spikes(156,158,14)
zone("cave",96,164,10,36)

# ── Z7 SHRINE: last sprint and the steps
fill(164,196,0,14)
B(CP,167,16.5,0.4,4.5)
carve(170,173,12,14); spikes(170,173,12)
carve(177,180,12,14); spikes(177,180,12)
fill(182,184,14,16); fill(184,186,14,18); fill(186,196,14,20)
B(FIN,193,23,0.5,6)
zone("shrine",164,196,10,40)

# ── NEW MECHANICS: bamboo updraft between the poles → high coin arc → land on the hanging trunk
wind(114.2,115.8,39,50)
for x,y in [(115,47),(115,50.6),(118,51.4),(121,51),(124,50),(127,47.4)]: coin(x,y)
for x,y in [(9.5,11.2),(20,11.4),(30,11.6),(51,19.4),(64,19.4),(70,19.4),(76,19.2),(59,5.6),(64.5,5.6),
            (110,30.2),(122,15.6),(132,15.4),(171.5,14.6),(178.5,14.6)]:
    coin(x,y)

# ── SECRET ROUTE: jump into the updraft at the end of the bamboo → the peak → zipline straight to the finish
wind(134.4,136,43,58)
zipline(163.5,54.8,195,23)
for x,y in [(138,54.6),(146,53.4),(152,53.4),(158,53.4),(171,45.5),(179,37.4),(187,29.4)]: coin(x,y)

# power-ups: shields before spike runs, boosts on long sprints
B(SHIELD,5,11.4,1,1); B(BOOST,46,19.4,1,1); B(SHIELD,138,29.4,1,1); B(BOOST,106,15.4,1,1); B(SHIELD,168.5,15.4,1,1)

# ── NEW: the wall-jump well floods with water from below once you start the climb
B(FLOOD,94.2,25.25,2.5,30.5,speed=1.5,distance=0.0)

# ── frame
B(WALL,-0.275,25,0.55,50); B(WALL,196.275,27,0.55,54)
B(KILL,98,-3,210,4)

# rock grid → merged rectangles (greedy: horizontal runs, then extend down rows with the same run)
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
L=dict(version=1,name="Sakura Pilgrimage v2",author="Built-in",startX=3.0,startY=11.0,theme="night",parSeconds=62,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
