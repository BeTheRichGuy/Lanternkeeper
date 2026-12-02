"""Reads a StutterProbe CSV and prints where on-screen motion stops or jumps, and why."""
import csv, math, sys, statistics as st
from collections import Counter

rows = []
with open(sys.argv[1]) as f:
    for r in csv.DictReader(f):
        if r.get('vsync') is None: continue  # torn last line
        rows.append(r)

def fl(r, k):
    v = r.get(k, '')
    return float(v) if v not in ('', None) else None

rows = [r for r in rows if r.get('town') == '0']
skip = int(sys.argv[2]) if len(sys.argv) > 2 else 0
rows = rows[skip:]
print('frames', len(rows), 'seconds', round(fl(rows[-1], 't') - fl(rows[0], 't'), 1), 'vsync', rows[-1]['vsync'])
udt = [fl(r, 'udt') for r in rows]
med = st.median(udt)
print(f'frame time median {med*1000:.2f} ms, mean {st.mean(udt)*1000:.2f}, stdev {st.pstdev(udt)*1000:.2f}, max {max(udt)*1000:.1f}')
for lim in (1.25, 1.5, 2.0):
    n = sum(1 for u in udt if u > med * lim)
    print(f'  frames > {lim}x median: {n} ({100*n/len(udt):.2f}%)')
slow = sum(1 for r in rows if fl(r, 'slow') < 0.999)
print('frames under slow-mo/hit-stop', slow)
gc = [int(r['gc0']) for r in rows]
print('gen0 GCs', gc[-1] - gc[0])
tk = [int(r['ticks']) for r in rows]
print('ticks per frame', sorted(Counter(tk).items()))
gaps, last = [], None
for i, n in enumerate(tk):
    if n > 0:
        if last is not None: gaps.append(i - last)
        last = i
print('frames between ticks', sorted(Counter(gaps).items()))

def motion(pos, prev, gx, gy, label):
    """Per-frame step of the drawn position while the Sim says the unit is moving, against its normal step."""
    data = []
    for i in range(1, len(rows)):
        a, b = rows[i - 1], rows[i]
        if label == 'enemy' and a['eid'] != b['eid']: continue
        px, py, qx, qy = fl(b, pos + 'x'), fl(b, pos + 'y'), fl(b, prev + 'x'), fl(b, prev + 'y')
        if px is None or qx is None: continue
        sim_step = math.hypot(px - qx, py - qy)
        if sim_step < 1e-4 or sim_step > 2: continue
        x0, y0, x1, y1 = fl(a, gx), fl(a, gy), fl(b, gx), fl(b, gy)
        if x0 is None or x1 is None: continue
        sd = fl(b, 'simdt')
        if sd <= 0: continue
        d = math.hypot(x1 - x0, y1 - y0)
        data.append((i, d / (sim_step / 0.1 * sd)))
    if not data: print(label, 'no moving frames'); return []
    m = st.median(n for _, n in data)
    ev = []
    for i, n in data:
        r = n / m
        if r < 0.25: ev.append((i, 'stop', r))
        elif r > 2.0: ev.append((i, 'jump', r))
    nz = sum(1 for e in ev if e[1] == 'stop'); nj = len(ev) - nz
    print(f'{label}: moving frames {len(data)}, stalled (<25% of normal step) {nz} ({100*nz/len(data):.2f}%), jumps (>2x) {nj} ({100*nj/len(data):.2f}%)')
    rs = sorted(n / m for _, n in data)
    print(f'   step ratio p5 {rs[len(rs)//20]:.2f} p50 {rs[len(rs)//2]:.2f} p95 {rs[len(rs)*19//20]:.2f}')
    return ev

ev_h = motion('h', 'hp', 'hgx', 'hgy', 'hero-interp')
ev_hs = motion('h', 'hp', 'hsx', 'hsy', 'hero-sprite')
ev_e = motion('e', 'ep', 'esx', 'esy', 'enemy')

def ctx(events, n=15):
    for i, kind, r in events[:n]:
        b = rows[i]
        print(f"  f{b['frame']} {kind} r={r:.2f} udt={float(b['udt'])*1000:.1f}ms dt={float(b['dt'])*1000:.1f} slow={b['slow']} ticks={b['ticks']} alpha={b['alpha']}")
print('hero sprite events'); ctx(ev_hs)
print('enemy events'); ctx(ev_e)

steps = [math.hypot(fl(r, 'hx') - fl(r, 'hpx'), fl(r, 'hy') - fl(r, 'hpy')) for r in rows if int(r['ticks']) > 0]
stall = sum(1 for k in range(1, len(steps) - 1) if steps[k] < 1e-4 and steps[k - 1] > 0.05 and steps[k + 1] > 0.05)
print(f'sim hero ticks seen {len(steps)}: one-tick stops between moving ticks {stall}')
print('hero step sizes', sorted(Counter(round(s, 2) for s in steps).items())[:30])
