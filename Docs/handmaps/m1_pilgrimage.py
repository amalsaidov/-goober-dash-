# Hand-designed map #1 "Sakura Pilgrimage". Units = tiles (1 world unit). y up.
import json, sys
W, H = 184, 50
rock = [[False]*H for _ in range(W)]
def fill(x0,x1,y0,y1,v=True):
    for x in range(x0,x1):
        for y in range(y0,y1): rock[x][y]=v
def carve(x0,x1,y0,y1): fill(x0,x1,y0,y1,False)
extra=[]
def B(t,x,y,w,h,**k): extra.append(dict(type=t,x=x,y=y,w=w,h=h,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=""))
GROUND,PLAT,MOVH,MOVV,BOUNCE,SPEED,WALL,KILL,CP,FIN,ROPE=range(11)
def spikes(x0,x1,y): B(KILL,(x0+x1)/2,y+0.3,x1-x0-0.2,0.6)
def ceilspikes(x0,x1,y): B(KILL,(x0+x1)/2,y-0.3,x1-x0-0.2,0.6)
def plat(x0,x1,top): B(PLAT,(x0+x1)/2,top-0.21,x1-x0,0.42)
zones=[]
def zone(theme,x0,x1,y0,y1): zones.append(dict(theme=theme,x0=x0,y0=y0,x1=x1,y1=y1))

# ── Z1 TOWN (x 0..40), street y=10 ─ teach: run, hop a spike pit, hop a crate
fill(0,40,0,10)
carve(14,17,8,10); spikes(14,17,8)
fill(22,24,10,12)                       # crate
# stair of wooden platforms → the ROOF route (risky, short)
plat(27,30,12.5); plat(31,34,15); plat(35,38,17.5)
zone("town",0,40,0,30)

# ── Z2 FORK: a long house x 40..76. Roof top y=20 (risky gaps) / cellar below (safe, longer)
fill(40,76,0,20)
carve(50,54,16,20); spikes(50,54,16)    # roof gap 1
carve(60,64,16,20); spikes(60,64,16)    # roof gap 2
carve(40,52,10,14)                      # cellar door + hall
carve(48,52,4,14)                       # drop into the cellar
carve(48,76,4,8)                        # cellar corridor
spikes(56,58,4)                         # small spike strip
carve(64,76,4,14)                       # climb-out room
fill(66,68,4,6); fill(69,71,4,8); fill(72,76,4,10)   # steps back up to the street
zone("roofs",40,76,14,32); zone("cellar",40,76,0,14)

# ── Z3 COURTYARD (x 76..90), street y=10, then the WALL-JUMP WELL up the cliff
fill(76,90,0,10)
B(CP,80,12.5,0.4,5)
# far wall = cliff face (thin Wall glued to the rock), near wall hangs down to 12.1
B(WALL,89.725,24,0.55,28)               # y 10..38
B(WALL,86.725,27.55,0.55,30.9)          # y 12.1..43
zone("town",76,90,0,30)

# ── MOUNTAIN x 90..160 (rock up to 38) — bamboo forest on top, caves inside
fill(90,160,0,38)
# Z4 BAMBOO on the cliff top (y=38), running right
B(CP,93,40.5,0.4,5)
carve(102,108,34,38); spikes(102,108,34)          # chasm: double-jump it, or swing the rope
B(ROPE,105,44,0.3,5)
carve(114,126,34,38); spikes(114,126,34)          # spiky bamboo grove with stepping poles
for px in (117,120,123): fill(px,px+1,34,38)
fill(136,160,38,50)                     # the peak: the forest ends at the shaft
zone("bamboo",90,138,34,50)

# ── Z5 CAVE: drop down a shaft at x 132..136, run LEFT under the forest, drop again, run RIGHT out of the mountain
carve(132,136,26,38)                    # shaft down from the forest
carve(96,136,26,31)                     # upper cave, y 26..31 (runs left)
carve(124,128,24,26); spikes(124,128,24)          # pit
fill(116,118,26,27); ceilspikes(110,120,31)       # ceiling spikes over a bump: don't jump high
carve(104,110,24,26); spikes(104,110,24); fill(106,107,24,26)  # pit with one post
B(CP,130,28.5,0.4,4.5)
carve(96,100,14,26)                     # second shaft down
carve(96,160,14,19)                     # lower cave, y 14..19 (runs right, out of the mountain)
spikes(104,107,14)
fill(116,124,18,19)                     # low ceiling section (4 high)
spikes(119,121,14)
carve(130,134,12,14); spikes(130,134,12)
carve(140,146,12,14); spikes(140,146,12); fill(142,144,12,14)
B(CP,100,16.5,0.4,4.5)
zone("cave",90,160,10,34)

# ── Z6 SHRINE (x 160..184): steps up to the shrine and the finish
fill(160,184,0,14)
fill(168,171,14,16); fill(171,174,14,18); fill(174,184,14,20)
B(CP,163,16.5,0.4,4.5)
B(FIN,180,23,0.5,6)
zone("shrine",160,184,10,40)

# ── frame
B(WALL,-0.275,25,0.55,50); B(WALL,184.275,25,0.55,50)
B(KILL,92,-3,200,4)

# rock grid → merged rectangles (greedy: horizontal runs, then extend down rows with the same run)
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
L=dict(version=1,name="Sakura Pilgrimage",author="Built-in",startX=3.0,startY=11.0,theme="night",blocks=blocks+extra,zones=zones)
json.dump(L,open(sys.argv[1],'w'))
print(len(blocks),"rock blocks,",len(extra),"extras")
