# M19 SUPER ROUND "Пилорама" (Sawmill Dojo) — HAND-DESIGNED block layout (type, x0,y0,x1,y1) in world units.
# 4 → 1: no lava. Saws come in hand-written waves (SawDodge.cs WAVES): rollers along the floor (jump),
# drop-saws that fall through a red-marked column and roll off to a wall, bouncing saws; everything speeds up
# (Beat.Rate 1 → 2.4). Hand-placed movers: a rail saw sweeping each side deck, a turning saw arm over the
# centre stage. Touch a blade = out. Last one standing wins.
#
#        x: 0    3        9   11.5         18.5   21       27    30
#   y 8.5 |              (  SAW ARM hub  )                       |
#   y 5   |               [===== stage =====]                      |
#   y 2.5 |  [=deck= <rail>]              [<rail> =deck=]       |
#   y 0   |_____________________ floor (rollers) ____________________|
#   walls both sides = wall-jump (rollers turn into the wall slot and vanish)
import json, sys
G,P,MH,MV,BNC,SPD,WLL,KZ,CP,FIN,ROPE,SAW,WIND,CRB,COIN,ZIP,SH,BO,FLOOD=range(19)
GATE,BARRIER,SEESAW,WINDMILL,PUSHER,CRUSHER,SAWARM,SAWRAIL=range(19,27)
B=[]
def blk(t,x0,y0,x1,y1,**k): B.append(dict(type=t,x=(x0+x1)/2,y=(y0+y1)/2,w=x1-x0,h=y1-y0,speed=k.get('speed',2.0),distance=k.get('distance',3.2),colorHex=''))
def plat(t,x0,x1,top,**k): blk(t,x0,top-0.5,x1,top,**k)
W=30
blk(G,-1,-3,W+1,0)                           # dojo floor
blk(WLL,-1,0,0,20); blk(WLL,W,0,W+1,20)      # side walls (wall-jump)
blk(G,-1,20,W+1,21)                          # roof beam: nobody escapes above the drop-saws
# side decks (top 2.5): reachable with one jump from the floor; a rail saw sweeps each (period 4.8 s, opposite phase)
plat(P,2.5,9.5,2.5); plat(P,20.5,27.5,2.5)
blk(SAWRAIL,3.2,3.05,8.8,3.15,speed=4.8,distance=0.0)
blk(SAWRAIL,21.2,3.05,26.8,3.15,speed=-4.8,distance=2.4)
# centre stage (top 5): from a deck edge (1.5 u gap, 2.5 up); the saw arm's blades graze it
plat(P,11,19,5)
blk(SAWARM,12.4,5.9,17.6,11.1,speed=0.9,distance=2)    # hub (15,8.5), radius 2.6, 2 blades
# small perches high on the walls (wall-jump reward, a drop-saw lane still reaches them)
plat(P,0,1.6,8); plat(P,W-1.6,W,8)
decor=[dict(piece='buildings_3',x=15,y=0,scale=1.0,depth=0.55),
       dict(piece='props_5',x=1.5,y=0,scale=0.7,depth=0.3),dict(piece='props_5',x=28.5,y=0,scale=0.7,depth=0.3),
       dict(piece='props_0',x=6,y=3,scale=0.4,depth=0.25),dict(piece='props_1',x=24,y=3,scale=0.4,depth=0.25),
       dict(piece='trees_4',x=4,y=10,scale=0.7,depth=0.45),dict(piece='trees_4',x=26,y=10,scale=0.7,depth=0.45)]
lvl={'name':'Финал: Пилорама','theme':'dawn','startX':15.0,'startY':0.5,'blocks':B,'zones':[],'decor':decor}
json.dump(lvl,open(sys.argv[1],'w'),ensure_ascii=False,indent=1); print(len(B),'blocks')
