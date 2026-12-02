"""Before/after charts as SVG (no matplotlib here): world speed (SlowScale) and the tracked enemy's drawn speed over time,
plus a video frame-difference curve (mean abs change of a 160x90 grey frame, 60 fps)."""
import csv, math, subprocess, sys
import numpy as np

out_dir = sys.argv[1]
W, H, PAD = 900, 150, 40

def load(path):
    rows = [r for r in csv.DictReader(open(path)) if r.get('vsync') and r['town'] == '0']
    t0 = float(rows[0]['t'])
    return rows, t0

def iso(x, y): return ((x - y) * 0.5, -(x + y) * 0.25)

def series(rows, t0):
    slow = [(float(r['t']) - t0, float(r['slow'])) for r in rows]
    spd = []
    for a, b in zip(rows, rows[1:]):
        if a['eid'] != b['eid'] or a['esx'] == '' or b['esx'] == '' or b['ex'] == '': continue
        sx, sy = float(b['ex']) - float(b['epx']), float(b['ey']) - float(b['epy'])
        simv = math.hypot(*iso(sx, sy)) / 0.1
        if simv < 0.3: continue
        d = math.hypot(float(b['esx']) - float(a['esx']), float(b['esy']) - float(a['esy'])) / float(b['udt'])
        spd.append((float(b['t']) - t0, min(3.0, d / simv)))
    return slow, spd

def poly(points, x0, x1, y0, y1, top, color):
    if not points: return ''
    pts = ' '.join(f"{PAD + (t - x0) / (x1 - x0) * (W - 2 * PAD):.1f},{top + H - (v - y0) / (y1 - y0) * H:.1f}" for t, v in points if x0 <= t <= x1)
    return f'<polyline fill="none" stroke="{color}" stroke-width="1.2" points="{pts}"/>'

def panel(title, top, lines, y0, y1, x0, x1):
    s = f'<text x="{PAD}" y="{top - 8}" font-size="13" fill="#222">{title}</text>'
    s += f'<rect x="{PAD}" y="{top}" width="{W - 2 * PAD}" height="{H}" fill="none" stroke="#bbb"/>'
    for v in (y0, (y0 + y1) / 2, y1):
        y = top + H - (v - y0) / (y1 - y0) * H
        s += f'<text x="{PAD - 4}" y="{y + 4}" font-size="10" text-anchor="end" fill="#666">{v:g}</text>'
    for t in range(int(x0), int(x1) + 1, 10):
        x = PAD + (t - x0) / (x1 - x0) * (W - 2 * PAD)
        s += f'<text x="{x}" y="{top + H + 12}" font-size="10" text-anchor="middle" fill="#666">{t}s</text>'
    for pts, col in lines: s += poly(pts, x0, x1, y0, y1, top, col)
    return s

def framediff(mkv):
    p = subprocess.run(['ffmpeg', '-loglevel', 'error', '-i', mkv, '-vf', 'scale=160:90,format=gray', '-f', 'rawvideo', '-'], capture_output=True)
    a = np.frombuffer(p.stdout, np.uint8).reshape(-1, 90, 160).astype(np.int16)
    d = np.abs(np.diff(a, axis=0)).mean(axis=(1, 2))
    return [(i / 60.0, float(v)) for i, v in enumerate(d)], d

svg = []
top = 40
for tag in ('before', 'after'):
    rows, t0 = load(f'{out_dir}/{tag}.csv')
    slow, spd = series(rows, t0)
    x1 = min(85.0, slow[-1][0])
    svg.append(panel(f'{tag}: world speed (SlowScale, black) and the tracked enemy drawn speed / Sim speed (orange, capped 3)', top, [(spd, '#e07b00'), (slow, '#111')], 0, 3, 3, x1))
    top += H + 50
for tag in ('before', 'after'):
    pts, d = framediff(f'{out_dir}/{tag}.mkv')
    lo = np.percentile(d, 5)
    svg.append(panel(f'{tag}: video frame difference (mean |Δ| of 160x90 grey, 60 fps, first 20 s); frames under 25% of median: {int((d < 0.25 * np.median(d)).sum())}', top, [(pts, '#2a6fb0')], 0, float(np.percentile(d, 99.5)), 0, 20))
    top += H + 50
open(f'{out_dir}/stutter_before_after.svg', 'w', encoding='utf-8').write(
    f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{top}" style="background:#fff;font-family:sans-serif">' + ''.join(svg) + '</svg>')
print('wrote', f'{out_dir}/stutter_before_after.svg')
