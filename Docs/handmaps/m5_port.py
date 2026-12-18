# Hand-designed map #4 "Harbor Run": docks -> crane climb (zipline for humans / pier for bots) -> shipwreck
# (deck + mast ropes / flooded hold) -> lighthouse climb (rising water) -> finish on top. Units = tiles, y up.
import json, sys
W, H = 222, 62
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
def zipline(hx,hy,lx,ly): B(ZIP,(hx+lx)/2,(hy+ly)/2,abs(lx-hx),hy-ly,speed=(2.0 if lx>hx else -2.0))
def mush(x,top): B(BOUNCE,x,top+0.15,2.0,0.3)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))


# ── Z1 DOCKS x0..44, ground y=10 over the water (pits = sea, spikes on the sea bed)
fill(0,44,0,10)
carve(10,14,4,10); spikes(10,14,4)                  # gap between piers
fill(17,19,10,12); fill(19,21,10,14)                # crate stack
carve(24,28,4,10); spikes(24,28,4)
fill(31,32,10,11); speed(34,38,10)                  # bollard, then a speed strip
carve(40,44,4,10); spikes(40,44,4)                  # boosted gap
B(CP,30,12.5,0.4,5)
zone("town",0,44,0,30)

# ── Z2 CRANE x44..56: zigzag up the lattice tower to the arm (y 34). Bots: the pier below runs on.
fill(44,86,0,10)                                    # long pier at y 10
for i in range(7):
    top=13+i*3
    if i%2==0: fill(52,56,top-1,top)                # ledges alternate sides, same side 6 apart
    else:      fill(44,48,top-1,top)
B(MOVV,50,22,3,0.4,speed=1.6,distance=10.5)          # container lift up the crane (optional, faster)
fill(56,72,33,34)                                   # the crane ARM, top y=34 (starts right of the top ledge: no head-bump)
B(CP,59,36.5,0.4,4.5)
zipline(71,36.2,93,19.6)                            # arm tip -> ship deck (humans)
zone("roofs",44,80,10,40)
carve(60,64,4,10); spikes(60,64,4); crumble(60,64,10)   # rotten crates bridge the gap: keep running
fill(67,69,10,12)
carve(72,76,4,10); spikes(72,76,4)
fill(80,83,10,12); fill(83,86,10,14)                # steps up to the hull
B(CP,78,12.5,0.4,5)

# ── Z3 SHIPWRECK x86..132: deck y=16, a broken deck (rope / double jump), hatch into the hold
fill(86,132,0,16)
carve(98,102,12,16); spikes(98,102,12)              # broken deck
B(ROPE,100,22,0.3,5)
plat(102,107,25); plat(106,110,30)                  # mast yards (rigging route, from the rope)
B(ROPE,112,30,0.3,5); B(ROPE,117,30,0.3,5)          # rope chain along the rigging over the hatch
plat(119,123,30)
zipline(122,32.6,141,28.4)                          # rigging → warehouse roof (humans)
carve(112,120,8,16)                                 # hatch → hold (8 wide drop)
carve(112,132,8,12)                                 # the hold, runs right (4 high)
spikes(116,118,8); fill(121,123,8,9); spikes(125,127,8)
carve(128,132,8,16) if False else None
for k in range(2):                                  # climb out at the stern: ledges on alternating sides of a 8-wide shaft
    pass
carve(124,132,12,16)                                # open the stern so the hold's exit is a 4-up step to the deck
fill(126,129,8,10); fill(129,132,8,14)             # stern steps out of the hold: 8 → 10 → 14 → 18
B(CP,106,18.5,0.4,4.5)
zone("cellar",112,132,8,13); zone("town",80,132,13,40)

# ── Z3b FISH WAREHOUSE x132..178, floor y=18 under a roof at y=22..23 (humans can run the roof)
fill(132,178,0,18)
B(CP,136,20.5,0.4,4.5)
fill(138,178,26,27)                                 # warehouse roof (ceiling inside, path on top)
speed(140,145,18)                                   # conveyor belt
carve(148,152,12,18); spikes(148,152,12)            # loading pit
fill(155,157,18,20); crumble(159,163,20); fill(159,163,12,17); spikes(159,163,17)   # crate stack + rotten crates over a pit
fill(166,168,18,19)
carve(170,174,12,18); spikes(170,174,12); crumble(170,174,18)
fill(176,178,18,20)
plat(140,142,30); plat(160,164,30)
zone("town",132,178,13,40)

# ── Z4 LIGHTHOUSE (shifted +46)
fill(178,222,0,18)
carve(180,184,12,18); spikes(180,184,12)            # last gap before the tower
B(CP,185,20.5,0.4,4.5)
fill(186,202,18,48); carve(188,200,18,46)           # tower shell, hollow, roof 46..48
carve(186,188,18,22)                                # door
for i in range(8):
    top=21+i*3
    if i%2==0: fill(195,200,top-1,top)
    else:      fill(188,193,top-1,top)
wind(193.3,194.7,20,42,lift=11.0)                   # STORM draft through the stairwell (optional boost up)
B(FLOOD,194,30,12,24,speed=1.3,distance=0.0)
B(FIN,190.5,44,0.5,4)
zone("shrine",178,222,18,62); zone("cave",178,222,0,18)

# ── extras: coins + power-ups
for x,y in [(12,12),(26,12),(36,11.5),(42,12.5),(50,20),(46,26),(62,35),(68,35),(78,30),(86,25),(100,18.5),(115,13),(122,10.5),(150,20),(161,21.5),(172,19.5),(150,28),(162,31.5),(182,14),(191,31),(197,40),(108,31),(114,30),(121,29.5)]:
    coin(x,y)
B(SHIELD,3,11.5,1,1); B(BOOST,81,15.4,1,1); B(SHIELD,108,17.5,1,1)

# ── frame
B(WALL,-0.275,30,0.55,60); B(WALL,W+0.275,30,0.55,60)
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
L=dict(version=1,name="Harbor Run",author="Built-in",startX=4.0,startY=11.0,theme="night",parSeconds=46,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
