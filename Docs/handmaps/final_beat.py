# T7 SUPER ROUND «Пол по бите» (Beat Floor) — the FRAME of the arena (Resources/Levels/final_beat.json).
# The 3 tiers × 12 tiles (2 u, tops y = 12 / 6 / 0, x 0..24) are spawned at runtime by BeatFloor.cs (they blink and drop
# on the music beat); here only the walls (BeatFloor moves them off the Ground layer → no wall-jump climbing), the spike
# pit under the bottom tier (fall = out) and the decor.
#
#   y 12  [▮▮▮▮▮▮▮▮▮▮▮▮]   pink   (start)
#   y  6  [▮▮▮▮▮▮▮▮▮▮▮▮]   gold
#   y  0  [▮▮▮▮▮▮▮▮▮▮▮▮]   teal
#   y -4  ^^^^^^^^^^^^^^   spikes = out
import json, sys
G,P,MH,MV,BNC,SPD,WLL,KZ=range(8)
B=[]
def blk(t,x0,y0,x1,y1,**k): B.append(dict(type=t,x=(x0+x1)/2,y=(y0+y1)/2,w=x1-x0,h=y1-y0,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=''))
W=24
blk(G,-1.5,-6,0,22); blk(G,W,-6,W+1.5,22)     # side walls
blk(G,-1.5,-7,W+1.5,-6)                        # pit bottom
blk(KZ,0,-6,W,-4)                              # spikes: the bottom tier is the last floor
decor=[dict(piece='buildings_3',x=12,y=-4,scale=1.1,depth=0.6),
       dict(piece='trees_4',x=2,y=-4,scale=0.8,depth=0.45),dict(piece='trees_4',x=22,y=-4,scale=0.8,depth=0.45),
       dict(piece='props_5',x=0.8,y=12,scale=0.6,depth=0.3),dict(piece='props_5',x=23.2,y=12,scale=0.6,depth=0.3)]
lvl={'name':'Финал: Пол по бите','theme':'night','startX':12.0,'startY':13.0,'blocks':B,'zones':[],'decor':decor}
json.dump(lvl,open(sys.argv[1],'w'),ensure_ascii=False,indent=1); print(len(B),'blocks')
