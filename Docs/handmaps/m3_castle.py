# Hand-designed map #1 "Sakura Pilgrimage". Units = tiles (1 world unit). y up.
import json, sys
W, H = 120, 52
rock = [[False]*H for _ in range(W)]
def fill(x0,x1,y0,y1,v=True):
    for x in range(x0,x1):
        for y in range(y0,y1): rock[x][y]=v
def carve(x0,x1,y0,y1): fill(x0,x1,y0,y1,False)
extra=[]
def B(t,x,y,w,h,**k): extra.append(dict(type=t,x=x,y=y,w=w,h=h,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=""))
GROUND,PLAT,MOVH,MOVV,BOUNCE,SPEED,WALL,KILL,CP,FIN,ROPE,SAW,WIND,CRUMBLE,COIN,ZIP,SHIELD,BOOST,FLOOD=range(19)
def coin(x,y): B(COIN,x,y,0.8,0.8)
def spikes(x0,x1,y): B(KILL,(x0+x1)/2,y+0.3,x1-x0-0.2,0.6)
def ceilspikes(x0,x1,y): B(KILL,(x0+x1)/2,y-0.3,x1-x0-0.2,0.6)
def plat(x0,x1,top): B(PLAT,(x0+x1)/2,top-0.21,x1-x0,0.42)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))

def speed(x0,x1,top): B(SPEED,(x0+x1)/2,top+0.11,x1-x0,0.22)
def chimney(farX,floor,farTop,side):   # side=+1: far wall on the right
    B(WALL,farX-side*0.275,(floor+farTop)/2,0.55,farTop-floor)
    nx=farX-side*(3+0.275); B(WALL,nx,(floor+2.1+farTop+5)/2,0.55,farTop+5-floor-2.1)

def speed(x0,x1,top): B(SPEED,(x0+x1)/2,top+0.11,x1-x0,0.22)
OX=16   # castle x offset (courtyard before it)

# ── COURTYARD (x 0..16) outside the castle gate, ground y=10 (all y +10 so nothing is negative)
fill(0,16,0,10)
zone("town",0,16,0,30)

# ── CASTLE: one solid block, corridors carved like a maze
fill(OX,OX+72,0,52)
def C(x0,x1,y0,y1): carve(OX+x0,OX+x1,10+y0,10+y1)
def F(x0,x1,y0,y1): fill(OX+x0,OX+x1,10+y0,10+y1)
def SP(x0,x1,y): spikes(OX+x0,OX+x1,10+y)
def CS(x0,x1,y): ceilspikes(OX+x0,OX+x1,10+y)
def P(x0,x1,top): plat(OX+x0,OX+x1,10+top)
def CPt(x,y): B(CP,OX+x,10+y+2.2,0.4,4.4)

# F1 → right, y 0..5: spike rows, a no-jump zone, a squeeze, a pit, a speed strip
C(0,60,0,5)
F(8,10,0,1.0) if False else None
F(6,8,0,1)                                   # crate (to reach the vent)
SP(14,16,0); SP(22,24,0)
CS(27,33,5); F(29,31,0,1)                    # ceiling spikes: step over the bump WITHOUT jumping high
SP(36,38,0); F(40,44,3,5)                    # spikes then a low hanging block (squeeze)
C(47,51,-2,0); SP(47,51,-2)                  # pit
speed(OX+53,OX+58,10)
# the VENT: secret upper tunnel y 6..9, in through a hole at x 8..11, out at x 44..47 — skips the spike rows
C(8,11,5,6); C(8,47,6,9); C(44,47,5,6)
# TOWER A x 60..72, y 0..20: zig-zag ledges up (double jumps)
C(60,72,0,20)
F(67,72,0,3.5) if False else None
P(68,72,3.5); P(60,64,7); P(68,72,10.5); P(60,64,14)
CPt(62,14)
# F2 ← left, y 14..19
C(8,60,14,19)
SP(52,54,14); SP(46,48,14)
CS(36,46,19)                                 # ceiling spikes: keep low
C(30,34,12,14); SP(30,34,12)                 # pit
F(22,24,18,19); SP(22.5,23.5,14)                 # floor+ceiling squeeze
C(14,18,12,14); SP(14,18,12); F(15.0,16.0,12,14) if False else None
# TOWER B x 0..8, y 14..36
C(0,8,14,36)
P(4,8,17.5); P(0,4,21); P(4,8,24.5); P(0,4,28); P(4,8,31.5)
CPt(6,31.5)
# F3 → right, y 31.5..37 (floor at 31.5 via ledge) — floor carved from 31 so ledge sits flush
C(8,64,31,37)
F(8,64,30,31)                               # floor slab top at 31
SP(14,16,31); SP(20,22,31)
C(26,32,29,31); SP(26,32,29); F(28.5,29.5,29,31) if False else None
P(27.5,30.5,33.5)                            # a little stepping plank over the pit
CS(36,44,37); F(39,41,31,32)
SP(48,50,31); SP(52,54,31)
# exit to the ROOF: stairs up through a hatch at x 60..64
C(60,72,31,42)
F(64,68,31,34); F(68,72,31,37)
C(64,72,37,42)
carve(OX,OX+60,49,52)                       # roof over F3 only 2 thick
fill(OX-2,OX+62,49,50) if False else None
zone("cellar",OX,OX+72,10,30); zone("cave",OX,OX+72,30,52)

# ── ROOF of the castle, open sky, run to the finish tower
F(-16+16,72,42,42)  # no-op keep layout
fill(OX+72,120,0,52-0)  if False else None
fill(OX+72,120,0,46)                         # outer rampart, top y=46 (relative 36)
carve(OX+76,OX+80,42,46); spikes(OX+76,OX+80,42)
carve(OX+84,OX+88,42,46); spikes(OX+84,OX+88,42)
fill(OX+92,OX+94,46,48); fill(OX+96,OX+98,46,50)
carve(OX+100,120,46,46)
B(CP,OX+74,48.5,0.4,4.4)
B(FIN,116,49,0.5,6)
zone("roofs",OX+72,120,40,52)

# ── NEW: the castle floods with lava when you start up TOWER B (your own chase; bots don't care)
B(FLOOD,OX+4,10+14+11,8,22,speed=1.6,distance=1.0)
B(SHIELD,OX+57,10+2.6,1,1); B(BOOST,OX+52,10+2.6,1,1); B(BOOST,OX+73,47.4,1,1)
for x,y in [(OX+9.5,10+7.5),(OX+20,10+7.5),(OX+30,10+7.5),(OX+40,10+7.5),(OX+32,10+16.4),(OX+16,10+16.4),
            (OX+6,10+20),(OX+2,10+27),(OX+6,10+33),(OX+29,10+35.2),(OX+46,10+33),(OX+78,44.4),(OX+86,44.4),(OX+95,50.6)]:
    coin(x,y)

# ── frame
B(WALL,-0.275,25,0.55,50); B(WALL,120.275,26,0.55,52)
B(KILL,60,-3,140,4)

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
L=dict(version=1,name="Oni Castle",author="Built-in",startX=4.0,startY=11.0,theme="night",parSeconds=59,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
