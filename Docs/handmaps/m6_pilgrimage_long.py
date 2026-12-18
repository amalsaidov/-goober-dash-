# Pilot LONG map "Sakura Pilgrimage" (review #6): ~385 tiles, 6 acts, always left→right, no reversals.
# Town → roofs|cellar → outskirts rice terraces → bamboo grove → shrine ruins (wall-kick climb) → cave gate.
import json, sys
W, H = 388, 60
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
def crumble(x0,x1,top): B(CRUMBLE,(x0+x1)/2,top-0.25,x1-x0,0.5)
def saw(x,y,dist,spd=2.0): B(SAW,x,y,1.3,1.3,distance=dist,speed=spd)
def speed(x0,x1,top): B(SPEED,(x0+x1)/2,top+0.11,x1-x0,0.22)
def cp(x,floor): B(CP,x,floor+2.5,0.4,5)
def chimney(farX,floor,farTop,side):
    B(WALL,farX-side*0.275,(floor+farTop)/2,0.55,farTop-floor)
    nx=farX-side*(3+0.275); B(WALL,nx,(floor+2.1+farTop+5)/2,0.55,farTop+5-floor-2.1)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))

# ── ACT 1 NIGHT TOWN (0-60), street y=10: teach run / hop / pits
fill(0,60,0,10)
carve(8,11,8,10); spikes(8,11,8)
fill(14,16,10,12); fill(16,18,10,14)
carve(18,22,8,10); spikes(18,22,8)
fill(22,24,10,12)
fill(27,33,14,15); spikes(29,31,10)                 # beam overhead + spikes: LOW hop
cp(36,10)
carve(40,44,8,10); spikes(40,44,8)
fill(47,49,10,12); carve(52,55,8,10); spikes(52,55,8)
plat(50,53,13); plat(55,60,15.5)                    # stairs up to the roofs
zone("town",0,60,0,32)

# ── ACT 2 HOUSE (60-98): roofs (fast, risky) | cellar (safe, longer); both land in the courtyard
fill(60,98,0,18)
carve(65,69,15,18); spikes(65,69,15)
fill(72,73,18,20); fill(75,76,18,21)
carve(78,82,15,18); spikes(78,82,15)
speed(84,88,18)
carve(90,94,15,18); spikes(90,94,15)
carve(60,68,10,14); carve(66,69,4,14)               # cellar door
carve(66,98,4,9)
spikes(72,74,4); fill(77,79,4,6); spikes(82,84,4)
carve(88,98,4,14)
fill(90,92,4,6); fill(93,95,4,8); fill(95,98,4,10)
zone("roofs",60,98,14,32); zone("cellar",60,98,0,14)

# ── courtyard (98-112)
fill(98,112,0,10)
cp(101,10); spikes(105,107,10)
zone("town",98,112,0,32)

# ── ACT 3 OUTSKIRTS RICE TERRACES (112-182): climb 10 → 28 in gentle steps; crumble + one updraft
fill(112,120,0,12)
fill(120,122,0,8); spikes(120,122,8)
fill(122,130,0,14)
fill(130,134,0,8); spikes(130,134,8); crumble(130,134,14)     # crumbling paddy bridge
fill(134,142,0,16)
cp(136,16)
fill(142,150,0,18); spikes(145,146,18)
fill(150,156,0,8); spikes(150,156,8)
plat(151,154,20.5)                                   # stepping stone over the flooded paddy
wind(150.2,151.8,8,30,lift=12.0)                     # optional updraft → coin arc (whole lane, humans)
fill(156,166,0,22)
cp(159,22)
fill(166,168,0,16); spikes(166,168,16)
fill(168,176,0,24)
fill(176,182,0,26)
zone("sakura",112,182,0,40)

# ── ACT 4 BAMBOO GROVE (182-252), plateau y=28
fill(182,252,0,28)
cp(185,28)
carve(189,192,22,28); spikes(189,192,22)                           # chasm
carve(197,209,22,28); spikes(197,209,22)
fill(199,201,22,29); fill(203,205,22,30); fill(207,209,22,29)     # bamboo poles
fill(214,216,28,30); spikes(211,213,28)                            # stump + thorn patch: jump timing
fill(220,226,33,34); ceilspikes(220,226,33); fill(222,224,28,29)  # hanging trunk: hop the root LOW
cp(229,28)
carve(233,243,20,28); spikes(233,243,20)
B(MOVH,238,27.6,3,0.4,speed=2.2,distance=2.6)                       # swinging log raft
plat(233,235,27); plat(241,243,27)
zone("bamboo",182,252,22,52)

# ── ACT 5 SHRINE RUINS (252-318): crumble floor → dry wall-kick climb → upper ruins → step down
fill(252,282,0,28)
carve(254,264,20,28); spikes(254,264,20)
crumble(254,257,28); crumble(258,261,28); crumble(262,264,28)      # rotten temple floor
fill(268,270,28,30)                                                 # fallen torii beam
cp(273,28)
fill(282,302,0,40)
chimney(282,28,40,+1)                                               # dry wall-kick climb (taught here)
cp(285,40)
carve(290,294,34,40); spikes(290,294,34); crumble(290,294,40)
fill(297,299,40,42)
fill(302,306,0,36); fill(306,310,0,32); fill(310,314,0,28); fill(314,318,0,25)
zone("shrine",252,318,22,56)

# ── ACT 6 CAVE GATE (318-388): into the mountain, last sprint to the finish
fill(318,388,0,22); fill(330,388,28,40)
cp(321,25)
fill(318,330,22,25)
spikes(337,339,22)
fill(345,353,26,28); ceilspikes(345,353,26)                         # low ceiling with spikes
carve(357,361,20,22); spikes(357,361,20)
speed(364,368,22)
carve(371,374,20,22); spikes(371,374,20)
fill(377,388,22,23)
B(FIN,384,26,0.5,6)
zone("cave",318,388,18,40)

# ── shortcut: from the upper ruins a zipline drops to the cave gate (lands at the start of the last act, not at FIN)
wind(299.4,301,42,52,lift=12.5); plat(300,304,50)
zipline(303.5,50.6,327,26)

# coins, power-ups
for x,y in [(9.5,11.2),(20,11.4),(30,11.6),(42,11.4),(67,19.4),(80,19.4),(86,19.4),(92,19.2),(75,5.6),(80.5,5.6),
            (121,13.6),(132,15.6),(153,22.6),(151,26),(151,29),(167,18),(191,30),(203,32),(215,31),(238,29.6),
            (259,29.6),(277,36),(292,41.6),(312,30),(338,24),(359,23.6),(372,23.4)]:
    coin(x,y)
B(SHIELD,5,11.4,1,1); B(BOOST,62,19.4,1,1); B(SHIELD,186,29.4,1,1); B(BOOST,231,29.4,1,1); B(SHIELD,252.5,29.4,1,1); B(BOOST,324,23.4,1,1)

# frame
B(WALL,-0.275,30,0.55,60); B(WALL,W+0.275,30,0.55,60)
B(KILL,W/2,-3,W+20,4)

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
L=dict(version=1,name="Sakura Pilgrimage XL",author="Built-in",startX=3.0,startY=11.0,theme="night",parSeconds=63,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
