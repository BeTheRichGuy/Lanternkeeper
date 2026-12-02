"""Visible hesitations: >=30 ms runs where a moving unit's drawn speed (world, per real second) drops under 40% of its
Sim speed or goes backwards. Classified by cause: world slow-mo, a view-only offset (knockback/hit jitter), or other."""
import csv, math, sys
from collections import Counter
rows=[r for r in csv.DictReader(open(sys.argv[1])) if r.get('vsync') and r['town']=='0']
t0=float(rows[0]['t']); skip_t=float(sys.argv[2]) if len(sys.argv)>2 else 3.0
def iso(x,y): return ((x-y)*0.5, -(x+y)*0.25)
def f(r,k): return float(r[k])
def analyse(P, S, label, same=lambda a,b: True):
    runs=[]; cur=None; moving_time=0.0
    for a,b in zip(rows,rows[1:]):
        if f(b,'t')-t0<skip_t or not same(a,b) or b[S+'x']=='' or a[S+'x']=='' or b[P+'x']=='': 
            cur=None; continue
        sx,sy=f(b,P+'x')-f(b,P.replace(P,{'h':'hp','e':'ep'}[P])+'x'),f(b,P+'y')-f(b,{'h':'hp','e':'ep'}[P]+'y')
        simv=math.hypot(*iso(sx,sy))/0.1  # world units per sim second
        if simv<0.3 or simv>40: cur=None; continue
        udt=f(b,'udt'); moving_time+=udt
        dx=f(b,S+'x')-f(a,S+'x'); dy=f(b,S+'y')-f(a,S+'y')
        dirx,diry=iso(sx,sy); n=math.hypot(dirx,diry); dirx/=n; diry/=n
        along=(dx*dirx+dy*diry)/udt  # drawn speed along the walk, per real second
        r=along/simv
        if r<0.4:
            # cause: residual from the Sim lerp (view-only push) or world slow
            pa=(f(b,P+'x')*0+0)
            if cur is None: cur={'t':f(b,'t')-t0,'dur':0,'slow':0,'minr':9,'frames':0}
            cur['dur']+=udt; cur['frames']+=1; cur['minr']=min(cur['minr'],r)
            if f(b,'slow')<0.999: cur['slow']+=1
        else:
            if cur and cur['dur']>=0.03: runs.append(cur)
            cur=None
    cause=Counter()
    for c in runs:
        k='slow-mo' if c['slow']>=c['frames']/2 else ('pushed back' if c['minr']<-0.5 else 'stall')
        c['cause']=k; cause[k]+=1
    print(f"{label}: moving {moving_time:.1f}s, hesitations>=30ms: {len(runs)} ({len(runs)/max(1e-9,moving_time)*10:.1f} per 10 s moving)", dict(cause))
    durs=sorted(c['dur'] for c in runs)
    if durs: print('   duration ms p50 %.0f p90 %.0f max %.0f'%(durs[len(durs)//2]*1000,durs[len(durs)*9//10]*1000,durs[-1]*1000))
    for c in runs[:int(sys.argv[3]) if len(sys.argv)>3 else 8]: print('   t=%.2f dur=%.0fms minr=%.2f %s'%(c['t'],c['dur']*1000,c['minr'],c['cause']))
    return runs
analyse('h','hs','hero (sprite)')
analyse('e','es','enemy (sprite)', lambda a,b: a['eid']==b['eid'])
