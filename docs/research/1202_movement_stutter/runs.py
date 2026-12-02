import csv, math, sys
from collections import Counter
rows=[r for r in csv.DictReader(open(sys.argv[1])) if r.get('vsync') and r['town']=='0']
t0=float(rows[0]['t'])
def runs(key_pos,key_prev,eid=False):
    seq=[]
    for r in rows:
        if int(r['ticks'])==0: continue
        if r[key_pos+'x']=='' : seq.append(None); continue
        s=math.hypot(float(r[key_pos+'x'])-float(r[key_prev+'x']),float(r[key_pos+'y'])-float(r[key_prev+'y']))
        seq.append((round(float(r['t'])-t0,2), s, r['eid'] if eid else 0))
    out=[]; cur=None
    for x in seq:
        if x is None: cur=None; continue
        m = x[1]>1e-4
        if cur and cur[0]==m and cur[3]==x[2]: cur[1]+=1
        else:
            if cur: out.append(tuple(cur))
            cur=[m,1,x[0],x[2]]
    if cur: out.append(tuple(cur))
    return out
for name,a,b,e in (('hero','h','hp',False),('enemy','e','ep',True)):
    rs=runs(a,b,e)
    # stops of 1-3 ticks sandwiched between moves of the same unit
    sand=[rs[i] for i in range(1,len(rs)-1) if not rs[i][0] and rs[i-1][0] and rs[i+1][0] and rs[i-1][3]==rs[i][3]==rs[i+1][3]]
    print(name,'move runs',Counter(r[1] for r in rs if r[0]).most_common(12))
    print(name,'stop runs between moves (ticks)',sorted(Counter(r[1] for r in sand).items()))
    print(' first ones (t, ticks):',[(r[2],r[1]) for r in sand[:20]])
# hitch timing
h=[(float(r['t'])-t0,float(r['udt'])) for r in rows]
big=[t for t,u in h if u>0.009]
print('hitches >9ms per 10 s window',Counter(int(t//10)*10 for t in big))
print('rec window frames >9ms', sum(1 for t,u in h if u>0.009 and t<20+0), 'of', sum(1 for t,u in h if t<20))
