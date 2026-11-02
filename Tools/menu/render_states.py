# Front + three-quarter views of pack PAK2 in given states: each "~kind.group" piece shows only while its group part is open
# (the rule BagStage uses). python3 render_states.py <pack.bytes> <glb> <out.png>
import sys, numpy as np
from PIL import Image, ImageDraw
from render_pak2 import load_pak2, albedo, rot, splat
parts = load_pak2(sys.argv[1]); alb = albedo(sys.argv[2])
names = [p['name'] for p in parts]
def world(open_of):
    M = {}; out = []
    for i, p in enumerate(parts):
        if p['parent'] < 0: R, t = np.eye(3), np.zeros(3)
        else:
            k = open_of.get(p['name'], 0.0) if not p['name'].startswith('~') else 0.0
            Rl = rot(p['axis'], p['deg'] * k)
            Rp, tp = M[p['parent']]
            R = Rp @ Rl; t = Rp @ (p['pivot'] - Rl @ p['pivot']) + tp
        M[i] = (R, t); out.append((p['P'] @ R.T) + t)
    return out
def front(P): return P[:, 0], P[:, 1], -P[:, 2], -P[:, 5]
def tq(P):
    a = np.radians(30); x = P[:, 0] * np.cos(a) + P[:, 2] * np.sin(a); z = -P[:, 0] * np.sin(a) + P[:, 2] * np.cos(a)
    nz = -P[:, 3] * np.sin(a) + P[:, 5] * np.cos(a); return x, P[:, 1], -z, -nz
states = [('shut', {}), ('straps flicked', {'strap_l': 1, 'strap_r': 1}),
          ('open + pockets', {'strap_l': 1, 'strap_r': 1, 'lid': 1, 'pocket_fl': 1, 'pocket_fr': 1, 'pocket_sl': 1, 'pocket_sr': 1})]
tiles = []
for label, st in states:
    Pw = world(st)
    show = [(not p['name'].startswith('~')) or st.get(p['name'].split('.', 1)[1], 0) > 0 for p in parts]
    sel = [p for p, s in zip(parts, show) if s]; Pws = [w for w, s in zip(Pw, show) if s]
    sheet = splat(sel, Pws, alb, [('front', front), ('tq', tq)], S=620, NS=2_600_000)
    d = ImageDraw.Draw(sheet); d.text((8, 6), label, fill=(255, 220, 120))
    tiles.append(sheet)
out = Image.new('RGB', (tiles[0].width, sum(t.height for t in tiles)))
y = 0
for t in tiles: out.paste(t, (0, y)); y += t.height
out.save(sys.argv[3]); print('saved', out.size)
