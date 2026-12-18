# Pilot LONG map "Sakura Pilgrimage" (review #6): ~385 tiles, 6 acts, always left→right, no reversals.
# Town → roofs|cellar → outskirts rice terraces → bamboo grove → shrine ruins (wall-kick climb) → cave gate.
import json, sys
W, H = 772, 72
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
carve(8,12,8,10); spikes(8,12,8)
fill(14,16,10,12); fill(16,18,10,14)
carve(18,22,8,10); spikes(18,22,8)
fill(22,24,10,12)
fill(27,33,14,15); spikes(29,31,10)                 # beam overhead + spikes: LOW hop
cp(36,10)
carve(40,44,8,10); spikes(40,44,8)
fill(47,49,10,12); carve(52,56,8,10); spikes(52,56,8)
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

def mush(x,top): B(BOUNCE,x,top+0.15,2.0,0.3)

# ── ACT 6 ICE PASS (318-420), floor y=25 → wall-kick → 37
fill(318,420,0,25)
cp(321,25)
carve(324,328,19,25); spikes(324,328,19)
carve(334,338,19,25); spikes(334,338,19)
fill(341,343,25,27)
carve(346,356,17,25); spikes(346,356,17)
plat(346,348,24.6); B(MOVH,351,24.6,3,0.4,speed=2.0,distance=2.0); plat(354,356,24.6)
cp(360,25)
fill(368,404,0,37)
chimney(368,25,37,+1)
cp(371,37)
carve(374,380,31,37); spikes(374,380,31); crumble(374,380,37)
carve(386,390,31,37); spikes(386,390,31)
fill(394,396,37,39)
carve(400,404,31,37); spikes(400,404,31)
fill(404,420,0,33)
zone("ice",318,420,15,64)

# ── ACT 7 CRIMSON FORTRESS (420-520), floor 33 → wall-kick → 45
fill(420,520,0,33)
cp(423,33)
carve(426,440,25,33); spikes(426,440,25)
crumble(426,429,33); crumble(430,433,33); crumble(434,437,33); crumble(438,440,33)   # rotten drawbridge
spikes(444,446,33); fill(448,450,33,35)
fill(454,464,37,38); ceilspikes(454,464,37)                                          # low spiked gate
cp(467,33)
carve(470,482,25,33); spikes(470,482,25)
B(MOVH,473,32.6,3,0.4,speed=2.2,distance=1.2); plat(475.5,476.5,32.6); B(MOVH,479,32.6,3,0.4,speed=2.2,distance=1.2)
fill(498,520,0,45)
chimney(498,33,45,+1)
cp(501,45)
carve(503,507,39,45); spikes(503,507,39); crumble(503,507,45)
fill(510,512,45,47)
carve(513,517,39,45); spikes(513,517,39)
zone("crimson",420,520,23,68)

# ── ACT 8 GROTTO (520-620): step down 45 → 33, mushrooms, a floating staircase, crumbling leaves
fill(520,528,0,45); fill(528,534,0,41); fill(534,540,0,37); fill(540,620,0,33)
cp(543,33)
mush(551,33); fill(554,556,33,37)                                                    # mushroom over the root wall
carve(560,564,27,33); spikes(560,564,27)
carve(569,573,27,33); spikes(569,573,27)
cp(576,33)
carve(580,592,25,33); spikes(580,592,25)
plat(580,583,35); plat(584,587,37.5); plat(588,592,39)                               # floating leaf stairs
fill(592,620,0,39)
carve(598,602,33,39); spikes(598,602,33); crumble(598,602,39)
carve(608,612,33,39); spikes(608,612,33)
fill(616,620,0,39)
zone("grotto",520,620,22,66)

# ── ACT 9 OLD MINE (620-700): drop to 33 into a tunnel (ceiling 39), boost over gaps
fill(620,700,0,33); fill(626,700,39,56)
cp(623,33)
spikes(630,632,33)
carve(636,640,27,33); spikes(636,640,27)
speed(643,647,33)
carve(650,655,27,33); spikes(650,655,27)                                             # boosted long gap
fill(659,665,37,39); ceilspikes(659,665,37)
carve(669,673,27,33); spikes(669,673,27); crumble(669,673,33)
cp(676,33)
fill(679,681,33,35)
carve(685,689,27,33); spikes(685,689,27)
zone("mine",620,700,25,56)

# ── ACT 10 CAVE GATE (700-772): last sprint to the finish, floor 33, ceiling 39
fill(700,772,0,33); fill(700,772,39,56)
cp(703,33)
spikes(709,711,33)
fill(716,724,37,39); ceilspikes(716,724,37)
carve(728,732,31,33); spikes(728,732,31)
speed(735,739,33)
carve(742,746,31,33); spikes(742,746,31)
carve(750,754,31,33); spikes(750,754,31)
fill(760,772,33,34)
B(FIN,768,37,0.5,4)
zone("cave",700,772,25,56)

# ── shortcut: from the upper ruins a zipline drops to the cave gate (lands at the start of the ice pass)
wind(299.4,301,42,52,lift=12.5); plat(300,304,50)
zipline(303.5,50.6,331,26.6)

# coins, power-ups
for x,y in [(9.5,11.2),(20,11.4),(30,11.6),(42,11.4),(67,19.4),(80,19.4),(86,19.4),(92,19.2),(75,5.6),(80.5,5.6),
            (121,13.6),(132,15.6),(153,22.6),(151,26),(151,29),(167,18),(191,30),(203,32),(215,31),(238,29.6),
            (259,29.6),(277,36),(292,41.6),(312,30),(326,27),(351,27),(377,39),(388,39),(402,39),(433,35.5),(477,35),(505,47.5),(515,47),(551,38),(586,40),(600,41.5),(638,35),(652,35.5),(671,35.5),(687,35),(730,35),(744,35),(752,35)]:
    coin(x,y)
B(SHIELD,5,11.4,1,1); B(BOOST,62,19.4,1,1); B(SHIELD,186,29.4,1,1); B(BOOST,231,29.4,1,1); B(SHIELD,252.5,29.4,1,1); B(BOOST,322,26.4,1,1); B(SHIELD,424,34.4,1,1); B(BOOST,544,34.4,1,1); B(SHIELD,624,34.4,1,1); B(BOOST,704,34.4,1,1)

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
L=dict(version=1,name="Sakura Pilgrimage XXL",author="Built-in",startX=3.0,startY=11.0,theme="night",parSeconds=161,blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
