import json
from PIL import Image, ImageDraw, ImageFont
L=json.load(open('m6.json')); bl=L['blocks']
xs=[b['x']-b['w']/2 for b in bl]+[b['x']+b['w']/2 for b in bl]
ys=[b['y']-b['h']/2 for b in bl if b['type'] not in (7,8)]+[b['y']+b['h']/2 for b in bl if b['type']!=8]
x0,x1,y0,y1=min(xs)-3,max(xs)+3,max(min(ys),-12)-2,max(ys)+3
S=min(2400/(x1-x0),1300/(y1-y0)); W,H=int((x1-x0)*S),int((y1-y0)*S)+70
tx=lambda x:(x-x0)*S; ty=lambda y:H-(y-y0)*S
src=Image.open('m6.png').convert('RGB')
F=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial Bold.ttf',30)
f=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial Bold.ttf',22)
d=ImageDraw.Draw(src)
acts=[(0,60,"1 TOWN",(255,200,120)),(60,98,"2 ROOFS | CELLAR",(255,150,150)),(98,112,"",(255,200,120)),(112,182,"3 RICE TERRACES",(150,255,150)),
      (182,252,"4 BAMBOO",(120,230,160)),(252,318,"5 SHRINE RUINS",(255,170,230)),(318,388,"6 CAVE GATE",(170,190,255))]
for a,b,t,c in acts:
    d.line([(tx(a),60),(tx(a),H)],fill=(255,255,255),width=1)
    if t: d.text(((tx(a)+tx(b))/2,75),t,fill=c,font=f,anchor='mm',stroke_width=3,stroke_fill=(0,0,0))
def num(n,x,y,txt):
    X,Y=tx(x),ty(y); d.ellipse([X-14,Y-14,X+14,Y+14],fill=(255,80,140),outline=(255,255,255),width=2)
    d.text((X,Y),str(n),fill='white',font=f,anchor='mm')
notes=[(1,20,20,"pits, crates, low hop"),(2,80,26,"roof: fast/risky; cellar: safe"),(3,132,22,"crumbling bridge"),
 (4,152,30,"updraft: coins"),(5,200,36,"bamboo poles"),(6,222,40,"hop the root under spikes"),(7,238,34,"moving raft"),
 (8,258,34,"rotten floor crumbles"),(9,280,48,"wall-kick climb"),(10,302,56,"zipline shortcut"),(11,349,32,"low spiked ceiling"),(12,384,34,"FINISH")]
for n,x,y,t in notes: num(n,x,y,t)
half=src.width//2
top=src.crop((0,0,half,src.height)).resize((half*2,src.height*2))
bot=src.crop((half,0,src.width,src.height)).resize((half*2,src.height*2))
leg=Image.new('RGB',(half*2,330),(14,10,24)); g=ImageDraw.Draw(leg)
for i,(n,x,y,t) in enumerate(notes):
    g.text((30+(i%3)*800,20+(i//3)*75),f"{n}. {t}",fill='white',font=F)
out=Image.new('RGB',(half*2,top.height*2+leg.height)); out.paste(top,(0,0)); out.paste(bot,(0,top.height)); out.paste(leg,(0,top.height*2))
out.save('m6_annot.png'); print(out.size)
