# Q5 bag: segment the owner's Meshy "Wanderer's Pack" into the parts that open (owner 2026-11-02 approved seam splits:
# "Yes, split seams" - nothing removed or moved; the closed bag must look identical).
# Pure numpy/scipy (no Blender): python3 -I segment.py <pack.glb> <out_dir> [--render]
# glTF frame: x right, y up, z front (+z faces the viewer).
# Output: <out>/seg.npz  (per-triangle part id, material class) and <out>/seg_*.png (colour-coded views).
import sys, os, json, struct, io
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

PARTS = ['body', 'lid', 'pocket_fl', 'pocket_fr', 'pocket_sl', 'pocket_sr', 'strap_l', 'strap_r']
CANVAS, LEATHER, METAL, DARK = 0, 1, 2, 3


def load(p):
    b = open(p, 'rb').read()
    jl = struct.unpack('<I', b[12:16])[0]
    j = json.loads(b[20:20 + jl])
    bin0 = 20 + jl + 8
    CT = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
    NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}

    def acc(i):
        a = j['accessors'][i]; bv = j['bufferViews'][a['bufferView']]
        off = bin0 + bv.get('byteOffset', 0) + a.get('byteOffset', 0)
        n = a['count'] * NC[a['type']]
        arr = np.frombuffer(b, dtype=CT[a['componentType']], count=n, offset=off)
        return arr.reshape(a['count'], NC[a['type']]) if NC[a['type']] > 1 else arr

    pr = j['meshes'][0]['primitives'][0]
    P = acc(pr['attributes']['POSITION']).astype(np.float64)
    UV = acc(pr['attributes']['TEXCOORD_0']).astype(np.float64)
    I = acc(pr['indices']).astype(np.int64).reshape(-1, 3)
    from PIL import Image
    im = j['images'][0]; bv = j['bufferViews'][im['bufferView']]
    data = b[bin0 + bv.get('byteOffset', 0):bin0 + bv.get('byteOffset', 0) + bv['byteLength']]
    alb = np.asarray(Image.open(io.BytesIO(data)).convert('RGB'))
    return P, UV, I, alb


def weld(P, I):
    key = np.round(P * 1e5).astype(np.int64)
    _, wid, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    return inv.reshape(-1)[I]   # welded vertex ids per triangle corner


def classify(UV, I, alb):
    """Material per triangle from the albedo at its three corners and centre (median)."""
    H, W, _ = alb.shape
    def sample(uv):
        x = np.clip((uv[:, 0] % 1) * W, 0, W - 1).astype(int)
        y = np.clip((uv[:, 1] % 1) * H, 0, H - 1).astype(int)   # glTF uv origin is top-left (v runs down the image)
        return alb[y, x].astype(np.float32)
    cs = [sample(UV[I[:, k]]) for k in range(3)] + [sample(UV[I].mean(1))]
    c = np.median(np.stack(cs, 0), 0) / 255.0
    r, g, bl = c[:, 0], c[:, 1], c[:, 2]
    mx = c.max(1); mn = c.min(1); sat = (mx - mn) / np.maximum(1e-6, mx)
    mat = np.full(len(I), CANVAS, np.int8)
    mat[(sat < .16) & (mx > .28)] = METAL                    # grey steel buckles and rivets
    mat[(r > g * 1.18) & (mx < .62) & (sat > .32)] = LEATHER  # red-brown leather
    mat[mx < .12] = DARK
    return mat, c


def adjacency(W):
    """Triangle pairs sharing a welded edge."""
    e = np.concatenate([W[:, [0, 1]], W[:, [1, 2]], W[:, [2, 0]]], 0)
    t = np.tile(np.arange(len(W)), 3)
    e = np.sort(e, 1)
    k = e[:, 0] * (int(e.max()) + 1) + e[:, 1]
    o = np.argsort(k, kind='stable'); k = k[o]; t = t[o]
    same = k[1:] == k[:-1]
    return np.stack([t[:-1][same], t[1:][same]], 1)


def flood(seed, ok, pairs, n):
    """Connected component of `seed` over triangles where ok[], via pairs whose both ends are ok."""
    m = ok[pairs[:, 0]] & ok[pairs[:, 1]]
    a, b = pairs[m, 0], pairs[m, 1]
    g = coo_matrix((np.ones(len(a)), (a, b)), shape=(n, n))
    _, lab = connected_components(g, directed=False)
    return (lab == lab[seed]) & ok


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    P, UV, I, alb = load(src)
    W = weld(P, I)
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    C = (a + b + c) / 3
    fn = np.cross(b - a, c - a); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    mat, col = classify(UV, I, alb)
    pairs = adjacency(W)
    dots = np.einsum('ij,ij->i', fn[pairs[:, 0]], fn[pairs[:, 1]])
    smooth = pairs[dots > np.cos(np.radians(float(os.environ.get('CREASE_DEG', '38'))))]
    n = len(I)
    print('tris', n, 'canvas', int((mat == CANVAS).sum()), 'leather', int((mat == LEATHER).sum()),
          'metal', int((mat == METAL).sum()), 'dark', int((mat == DARK).sum()))
    part = np.zeros(n, np.int8)
    x, y, z = C[:, 0], C[:, 1], C[:, 2]

    def seed_near(p, allowed):
        d = np.linalg.norm(C - np.array(p), axis=1); d[~allowed] = 1e9
        return int(np.argmin(d))

    # --- the top flap with the bedroll: canvas above the front hem / sides, above the back fold
    top_ok = (mat != LEATHER) & (mat != METAL) & (y > .30) & ~((z < -.14) & (y < .74))
    s = seed_near((0, .9, .2), top_ok)
    lid = flood(s, top_ok, smooth, n)
    # its closure straps (leather + steel) from the back fold over the top and down the front to the tongue tips
    straps = ((mat == LEATHER) | (mat == METAL)) & (np.abs(x) > .22) & (np.abs(x) < .46) & (y > -.04) & \
             ~((z < -.14) & (y < .74)) & (z > -.40)
    part[lid | straps] = 1
    # the closure straps' front ends below the flap's hem (buckle, keeper, tongue): their own parts, riding on the flap; they
    # flick forward first (the unbuckle), then the flap swings back with them
    hem = float(os.environ.get('HEM_Y', '.42'))
    ends = straps & (y < hem) & (z > .30)
    part[ends & (x < 0)] = 6
    part[ends & (x > 0)] = 7

    # --- the pockets: each flap (canvas, from its centre, inside the pocket box) + its strap, keeper, buckle, tongue
    boxes = {
        2: dict(seed=(-.28, -.12, .9), box=((-.56, -.02), (-.30, .02), (.45, 1.1)), band=(-.36, -.20)),
        3: dict(seed=(.28, -.12, .9), box=((.02, .56), (-.30, .02), (.45, 1.1)), band=(.20, .36)),
        4: dict(seed=(-.86, -.12, .28), box=((-.95, -.58), (-.30, .02), (-.05, .60)), band=None),
        5: dict(seed=(.86, -.12, .28), box=((.58, .95), (-.30, .02), (-.05, .60)), band=None),
    }
    for pid, b_ in boxes.items():
        (x0, x1), (y0, y1), (z0, z1) = b_['box']
        inb = (x > x0) & (x < x1) & (y > y0) & (y < y1) & (z > z0) & (z < z1) & (part == 0)
        ok = inb & (mat == CANVAS)
        s = seed_near(b_['seed'], ok)
        flap = flood(s, ok, smooth, n)
        if b_['band'] is not None:
            bx0, bx1 = b_['band']
            st = ((mat == LEATHER) | (mat == METAL)) & (x > bx0) & (x < bx1) & (y > -.64) & (y < .02) & (z > .55) & (part == 0)
        else:
            sgn = -1 if pid == 4 else 1
            st = ((mat == LEATHER) | (mat == METAL)) & (sgn * x > .80) & (y > -.64) & (y < .02) & (z > .05) & (z < .50) & (part == 0)
        part[flap | st] = pid
    np.savez_compressed(os.path.join(out, 'seg.npz'), part=part, mat=mat)
    for pid, name in enumerate(PARTS):
        print('PART', name, int((part == pid).sum()))
    if '--render' in sys.argv:
        render(P, I, part, mat, col, out)


def render(P, I, part, mat, col, out, S=900):
    from PIL import Image
    pal = np.array([[0, 0, 0], [230, 60, 60], [60, 200, 90], [70, 120, 240], [230, 190, 40], [200, 80, 220], [40, 220, 220], [250, 140, 40]], float)
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    rng = np.random.default_rng(1)
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1) * .5
    NS = 2_500_000
    tri = rng.choice(len(I), NS, p=area / area.sum())
    r1 = np.sqrt(rng.random(NS)); r2 = rng.random(NS)
    pts = a[tri] * (1 - r1)[:, None] + b[tri] * (r1 * (1 - r2))[:, None] + c[tri] * (r1 * r2)[:, None]
    base = col[tri] * 255
    tint = np.where(part[tri][:, None] > 0, base * .45 + pal[part[tri]] * .55, base)
    views = {
        'front': (pts[:, 0], pts[:, 1], pts[:, 2]), 'left': (-pts[:, 2], pts[:, 1], -pts[:, 0]),
        'top': (pts[:, 0], -pts[:, 2], pts[:, 1]), 'back': (-pts[:, 0], pts[:, 1], -pts[:, 2]),
        'right': (pts[:, 2], pts[:, 1], pts[:, 0]),
    }
    tiles = []
    for name, (sx, sy, dep) in views.items():
        sc = (S - 40) / 2.0
        ix = ((sx + 1) * sc + 20).astype(int); iy = (S - ((sy + 1) * sc + 20)).astype(int)
        okp = (ix >= 0) & (ix < S) & (iy >= 0) & (iy < S)
        o = np.argsort(dep[okp])
        img = np.zeros((S, S, 3), np.uint8) + 18
        img[iy[okp][o], ix[okp][o]] = np.clip(tint[okp][o], 0, 255).astype(np.uint8)
        tiles.append(Image.fromarray(img))
    sheet = Image.new('RGB', (S * len(tiles), S))
    for i, t in enumerate(tiles): sheet.paste(t, (i * S, 0))
    sheet.save(os.path.join(out, 'seg_views.png'))
    print('RENDER', os.path.join(out, 'seg_views.png'))


if __name__ == '__main__':
    main()
