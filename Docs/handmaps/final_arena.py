# E3 FINAL survival arena "Sakura Crater" — HAND-DESIGNED block layout (type, x0,y0,x1,y1) in world units.
# Lava rises from the bottom (Flood), crumble tiers don't come back in the final, a saw sweeps the centre,
# spikes on the floor centre. Last racer standing wins.
import json, sys
G,P,MH,MV,BNC,SPD,WLL,KZ,CP,FIN,ROPE,SAW,WIND,CRB,COIN,ZIP,SH,BO,FLOOD=range(19)
B=[]
def blk(t,x0,y0,x1,y1,**k): B.append(dict(type=t,x=(x0+x1)/2,y=(y0+y1)/2,w=x1-x0,h=y1-y0,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=''))
def plat(t,x0,x1,top,**k): blk(t,x0,top-0.5,x1,top,**k)
W=30
blk(G,-1,-3,W+1,0)                          # crater floor
blk(WLL,-1,0,0,25); blk(WLL,W,0,W+1,25)    # crater walls (wall-jump)
blk(BNC,1.2,0,3.2,0.5); blk(BNC,26.8,0,28.8,0.5)   # quick escape pads in the corners
blk(KZ,13.5,0,16.5,0.6)                     # spikes: nobody camps the centre floor
# y=3
plat(P,4,8,3); plat(CRB,11,14,3); plat(CRB,16,19,3); plat(P,22,26,3)
# y=6
plat(CRB,1,5,6); plat(MH,12.5,17.5,6,distance=2.5,speed=1.6); plat(CRB,25,29,6)
# y=9  (saw sweeps the solid centre platform)
plat(CRB,5,9,9); plat(P,12,18,9); plat(CRB,21,25,9)
blk(SAW,14.4,9.8,15.6,11.0,distance=2.6,speed=1.4)
# y=12
plat(CRB,1,6,12); plat(CRB,9.5,13,12); plat(CRB,17,20.5,12); plat(CRB,24,29,12)
# y=15
plat(P,6,10,15); plat(P,20,24,15)
# y=18 summit (crumbles) → y=21 last perch
plat(CRB,11,19,18); plat(P,13.5,16.5,21)
# rising lava over the whole crater (distance>=1 → lava); speed = base rise, accelerates in the final
blk(FLOOD,0,-0.5,W,22.6,speed=0.42,distance=1.5)
lvl={'name':'Финал: Кратер','theme':'oni','startX':15.0,'startY':0.5,'blocks':B,'zones':[]}
json.dump(lvl,open(sys.argv[1],'w'),ensure_ascii=False,indent=1); print(len(B),'blocks')
