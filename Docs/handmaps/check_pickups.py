import json,sys
for f in sys.argv[1:]:
    d=json.load(open(f)); G=[b for b in d['blocks'] if b['type']==0]
    def inside(x,y,pad=0.0):
        return [b for b in G if b['x']-b['w']/2-pad<x<b['x']+b['w']/2+pad and b['y']-b['h']/2-pad<y<b['y']+b['h']/2+pad]
    for b in d['blocks']:
        if b['type']==14:
            hit=inside(b['x'],b['y'],0.35)
            # height above nearest floor below
            y=b['y']; fl=None
            while y>-2:
                y-=0.25
                if inside(b['x'],y): fl=y; break
            h=b['y']-fl if fl is not None else 99
            flag='IN ROCK' if hit else ('HIGH %.1f'%h if h>2.6 else '')
            if flag: print(f.split('/')[-1],'coin',b['x'],b['y'],flag)
        if b['type']==12:
            for yy in range(int(b['y']-b['h']/2),int(b['y']+b['h']/2)):
                for xx in (b['x']-b['w']/2+0.05,b['x'],b['x']+b['w']/2-0.05):
                    if inside(xx,yy+0.5): print('wind overlaps rock',xx,yy)
print('checked')
