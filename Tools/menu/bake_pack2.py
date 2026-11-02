# Q5 bag bake (owner 2026-11-02: "increase the intricacies of the backpack opening animation and interaction with the
# backpack overall to fit the model's design and pockets"; seam splits approved: "Yes, split seams" - nothing removed or
# moved, the closed bag looks identical).
# python3 bake_pack2.py <pack.glb> <out_dir>      (numpy + scipy, no Blender)
# The owner's Meshy "Wanderer's Pack" is split along its own seams into the parts that open:
#   lid       the rolled canvas top above the stitched hem, with its closure straps (hinge: the back fold)
#   strap_l/r the closure straps' front ends below the hem: buckle, keeper, tongue (they flick forward: the unbuckle)
#   pocket_fl/fr, pocket_sl/sr   each pocket's flap with its strap, keeper, buckle and tongue (hinge: the pocket's top edge)
#   body      everything else, unchanged
# Every triangle keeps its position, normal and UV; a part's faces are only moved out of the body's list. Where a part
# leaves the body, the opening is closed by a recessed patch (the mouth: a lined cavity; a strap's or flap's footprint: a
# shallow lined patch just behind the surface), so nothing shows through the closed bag. Each moving part also carries its
# underside (its faces reversed, drawn as lining), since the shader culls back faces.
# Output: pack3.bytes = "PAK2" + gzip(payload). Unity frame = glTF (x, y, -z), winding reversed, uv (u, 1 - v).
import sys, os, struct, gzip, json
import numpy as np
import segment as S

HEM = 0.405          # the stitched front hem (glTF y)
STRAP_END_TOP = .44  # the strap ends start just above the buckles
HINGE = (0.0, 0.74, -0.14)   # the back fold (glTF)
BUCKLE_TOP = -.355      # the front pockets' buckles reach up to y -.36 (glTF): their straps lift out above it
BUCKLE_TOP_SIDE = -.315 # the side pockets' buckles reach up to y -.32


def segment_parts(P, UV, I, alb):
    W = S.weld(P, I)
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    C = (a + b + c) / 3
    mat, col = S.classify(UV, I, alb)
    pairs = S.adjacency(W)
    n = len(I)
    x, y, z = C[:, 0], C[:, 1], C[:, 2]
    part = np.zeros(n, np.int8)
    soft = (mat != S.LEATHER) & (mat != S.METAL)
    fn = np.cross(b - a, c - a); fn /= np.maximum(1e-12, np.linalg.norm(fn, axis=1))[:, None]
    back = (y < HINGE[1]) & ((z < HINGE[2]) | ((fn[:, 2] < -.3) & (z < 0)))   # the back wall below the fold, both faces
    shoulder = z < -.32
    # the lid: everything above the hem (canvas, leather seams, rivets), not the back wall, not the shoulder straps
    lid = (y > HEM) & ~back & (z > -.30)
    hard = ~soft
    straps = hard & (np.abs(x) > .22) & (np.abs(x) < .46) & ~back & ~shoulder
    part[lid | (straps & (y >= STRAP_END_TOP))] = 1
    ends = straps & (y < STRAP_END_TOP) & (y > -.04) & (z > .30)
    part[ends & (x < 0)] = 6
    part[ends & (x > 0)] = 7
    # the pockets: canvas pieces inside the pocket box lying wholly above the flap's bottom edge, + the strap band
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    boxes = {
        2: dict(box=((-.56, -.02), (-.66, .02), (.45, 1.1)), band=lambda: hard & (x > -.36) & (x < -.20) & (z > .55)),
        3: dict(box=((.02, .56), (-.66, .02), (.45, 1.1)), band=lambda: hard & (x > .20) & (x < .36) & (z > .55)),
        4: dict(box=((-.95, -.58), (-.66, .02), (-.05, .60)), band=lambda: hard & (x < -.80) & (z > .05) & (z < .50), top=BUCKLE_TOP_SIDE),
        5: dict(box=((.58, .95), (-.66, .02), (-.05, .60)), band=lambda: hard & (x > .80) & (z > .05) & (z < .50), top=BUCKLE_TOP_SIDE),
    }
    flap_bottom = -.34
    for pid, bx in boxes.items():
        (x0, x1), (y0, y1), (z0, z1) = bx['box']
        inb = (x > x0) & (x < x1) & (y > y0) & (y < y1) & (z > z0) & (z < z1) & (part == 0)
        ok = inb & (mat == S.CANVAS)
        m = ok[pairs[:, 0]] & ok[pairs[:, 1]]
        g = coo_matrix((np.ones(m.sum()), (pairs[m, 0], pairs[m, 1])), shape=(n, n))
        _, lab = connected_components(g, directed=False)
        labs = np.unique(lab[ok])
        flap = np.zeros(n, bool)
        for L_ in labs:
            s = (lab == L_) & ok
            if s.sum() >= 150 and y[s].min() > flap_bottom: flap |= s
        st = bx['band']() & (y > bx.get('top', BUCKLE_TOP)) & (y < .02) & (part == 0)   # the strap down to its buckle: the buckle stays
        part[flap | st] = pid
    part = clean(part, pairs, n)
    part = islands(part, pairs, n, C, back, mat)
    return part, mat, W


def islands(part, pairs, n, C, back, mat, rounds=3):
    """Pieces that belong with what surrounds them: any piece of a label (body: under 20000 triangles, not the main body;
    a part: under 1000) whose border is at least 75% one other label takes that label (the body's back wall stays). Then
    every steel piece (buckle, rivet) goes whole to the label most of it has; the pockets' buckles stay on the body."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    a, b = pairs[:, 0], pairs[:, 1]
    for _ in range(rounds):
        changed = 0
        for L in range(8):
            s = part == L
            if not s.any(): continue
            m = s[a] & s[b]
            g = coo_matrix((np.ones(m.sum()), (a[m], b[m])), shape=(n, n))
            _, lab = connected_components(g, directed=False)
            labs, cnt = np.unique(lab[s], return_counts=True)
            lim = 20000 if L == 0 else 1000
            # border labels per piece
            e1 = s[a] & ~s[b]; e2 = s[b] & ~s[a]
            own = np.concatenate([lab[a[e1]], lab[b[e2]]]); other = np.concatenate([part[b[e1]], part[a[e2]]])
            if not len(own): continue
            key = own.astype(np.int64) * 8 + other
            ku, kc = np.unique(key, return_counts=True)
            tot = {}
            best = {}
            for k_, c_ in zip(ku.tolist(), kc.tolist()):
                pc, ol = divmod(k_, 8)
                tot[pc] = tot.get(pc, 0) + c_
                if c_ > best.get(pc, (0, -1))[0]: best[pc] = (c_, ol)
            size = dict(zip(labs.tolist(), cnt.tolist()))
            for pc, (c_, ol) in best.items():
                if size.get(pc, 1 << 30) >= lim or c_ < .75 * tot[pc]: continue
                piece = s & (lab == pc)
                if L == 0 and back[piece].mean() > .5: continue
                part[piece] = ol; changed += 1
        if not changed: break
    met = mat == S.METAL
    m = met[a] & met[b]
    g = coo_matrix((np.ones(m.sum()), (a[m], b[m])), shape=(n, n))
    _, lab = connected_components(g, directed=False)
    for L_ in np.unique(lab[met]):
        piece = met & (lab == L_)
        hist = np.bincount(part[piece], minlength=8)
        cx, cy, cz = C[piece].mean(0)
        pocket_buckle = cy < -.30 and cy > -.50 and (cz > .80 or abs(cx) > .80)
        part[piece] = 0 if pocket_buckle else int(hist.argmax())
    return part


def clean(part, pairs, n, iters=4, island=80):
    """Specks out: each triangle takes the label most of its three neighbours share (a few passes), then any part's
    connected piece under `island` triangles goes back to the body."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    a, b = pairs[:, 0], pairs[:, 1]
    for _ in range(iters):
        votes = np.zeros((n, 8), np.int16)
        np.add.at(votes, (a, part[b]), 1)
        np.add.at(votes, (b, part[a]), 1)
        best = votes.argmax(1).astype(np.int8)
        strong = votes.max(1) >= 2
        own = votes[np.arange(n), part] >= 1
        flip = strong & ~own & (best != part)
        part = np.where(flip, best, part).astype(np.int8)
    for pid in range(1, 8):
        s = part == pid
        if not s.any(): continue
        m = s[a] & s[b]
        g = coo_matrix((np.ones(m.sum()), (a[m], b[m])), shape=(n, n))
        _, lab = connected_components(g, directed=False)
        labs, cnt = np.unique(lab[s], return_counts=True)
        small = set(labs[cnt < island].tolist())
        if small:
            drop = s & np.isin(lab, list(small))
            part[drop] = 0
    return part


def patch_holes(P, N, UV, I, W, part, pid_list, deep_pid):
    """Recessed patches where parts left the body. Returns new (positions, normals, uvs, flags, triangles) in glTF frame."""
    body = part == 0
    tri_w = W
    # edge -> (count over the whole mesh, count over the body)
    def edges_of(mask):
        t = tri_w[mask]
        e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]], 0)
        return e
    eb = edges_of(body)                       # directed, as the body faces wind them
    key = lambda e: np.minimum(e[:, 0], e[:, 1]) * (int(tri_w.max()) + 1) + np.maximum(e[:, 0], e[:, 1])
    kb = key(eb)
    ka = key(edges_of(np.ones(len(tri_w), bool)))
    ub, cb = np.unique(kb, return_counts=True)
    ua, ca = np.unique(ka, return_counts=True)
    whole = dict(zip(ua.tolist(), ca.tolist()))
    once = set(k for k, cnt in zip(ub.tolist(), cb.tolist()) if cnt == 1 and whole.get(k, 0) >= 2)
    bnd = eb[np.array([k in once for k in kb.tolist()])]
    # welded vertex -> a representative original vertex (position / uv)
    rep = np.zeros(int(tri_w.max()) + 1, np.int64)
    rep[tri_w.reshape(-1)] = I.reshape(-1)
    # chain the boundary into loops; the patch runs (b, a) so it faces the way the removed faces did
    nxt = {}
    for a_, b_ in bnd.tolist():
        nxt.setdefault(b_, []).append(a_)
    used = set()
    out_P, out_N, out_UV, out_F, out_T = [], [], [], [], []
    base = 0
    # which part touches a welded vertex (to choose the patch depth)
    vpart = np.zeros(int(tri_w.max()) + 1, np.int8)
    for pid in pid_list:
        vpart[tri_w[part == pid].reshape(-1)] = pid
    loops = 0
    groups = {}                                 # owner part id -> list of (V, N, UV, F, T)
    found = []
    for start in list(nxt.keys()):
        if start in used: continue
        loop = [start]; used.add(start)
        cur = start
        while True:
            cand = [v for v in nxt.get(cur, []) if v not in used or (v == start and len(loop) > 2)]
            if not cand: break
            v = cand[0]
            if v == start: break
            loop.append(v); used.add(v); cur = v
        if len(loop) < 3: continue
        loops += 1
        found.append(loop)
    mouth = max((l for l in found if np.bincount(vpart[l], minlength=8)[1:].argmax() + 1 == deep_pid), key=len, default=None)
    if mouth is not None:
        print('MOUTH loop', len(mouth), 'verts by part', np.bincount(vpart[mouth], minlength=8).tolist())
        # the strap ends hang from the hem, so the mouth's outline runs down round them: each such stretch, closed along the
        # hem, is that strap end's footprint (a canvas patch: it shows when the strap flicks, before the lid lifts)
        lab = vpart[mouth]
        n_ = len(mouth)
        for pid in ():   # (Q5c: superseded by strap_imprint)
            on = lab == pid
            if not on.any(): continue
            # smooth: a stretch may carry a few vertices of another label
            k = 3
            sm = np.array([on[[(i + d) % n_ for d in range(-k, k + 1)]].mean() > .5 for i in range(n_)])
            if sm.all(): continue
            start = int(np.flatnonzero(~sm)[0])
            order = [(start + i) % n_ for i in range(n_)]
            runs, cur = [], []
            for i in order:
                if sm[i]: cur.append(i)
                elif cur: runs.append(cur); cur = []
            if cur: runs.append(cur)
            for r in runs:
                if len(r) < 8: continue
                loop = [mouth[i] for i in r]
                lp = P[rep[loop]]
                nrm = N[rep[loop]].mean(0); nrm /= max(1e-9, np.linalg.norm(nrm))
                V, T = cavity(lp, nrm, .003)
                uv, fl = np.tile(canvas_uv(UV[rep[loop]]), (len(V), 1)), np.zeros(len(V), np.uint8)
                groups.setdefault(pid, []).append((V, np.tile(nrm, (len(V), 1)), uv, fl, T))
                print('  strap', pid, 'footprint from the mouth outline:', len(loop), 'verts')
    for loop in found:
        if loop is mouth: continue              # the mouth: the lined bowl covers it (bowl())
        owner = int(np.bincount(vpart[loop], minlength=8)[1:].argmax() + 1)
        pocket = owner in (2, 3, 4, 5)
        lp = P[rep[loop]]
        nrm = N[rep[loop]].mean(0); nrm /= max(1e-9, np.linalg.norm(nrm))
        V, T = cavity(lp, nrm, .05 if pocket else .02 if owner == deep_pid else .003)
        if owner in (6, 7): continue            # a strap end's footprint: strap_imprint covers it
        if pocket or owner == deep_pid:         # a pocket's inside, or a small gap the lid leaves: lining
            uv, fl = np.zeros((len(V), 2)), np.ones(len(V), np.uint8)
        else:                                   # a strap's footprint: the canvas around it, one tone
            uv, fl = np.tile(canvas_uv(UV[rep[loop]]), (len(V), 1)), np.zeros(len(V), np.uint8)
        groups.setdefault(owner, []).append((V, np.tile(nrm, (len(V), 1)), uv, fl, T))
    out = {}
    for g, lst in groups.items():
        Vs, Ns, Us, Fs, Ts, base = [], [], [], [], [], 0
        for V, Nn, U, Fl, T in lst:
            Vs.append(V); Ns.append(Nn); Us.append(U); Fs.append(Fl); Ts.append(T + base); base += len(V)
        out[g] = (np.concatenate(Vs), np.concatenate(Ns), np.concatenate(Us), np.concatenate(Fs), np.concatenate(Ts))
    return out, loops


CANVAS_ALB = None


def canvas_uv(uvl, lit=False):
    """The loop UV whose albedo is closest to the loop's median colour (the canvas around a strap's footprint). lit: the
    median of the brighter half only (the texture paints a shadow along the straps; the cloth under a strap is not in it)."""
    if CANVAS_ALB is None: return uvl[0]
    H, W_, _ = CANVAS_ALB.shape
    px = np.clip((uvl[:, 0] % 1) * W_, 0, W_ - 1).astype(int); py = np.clip((uvl[:, 1] % 1) * H, 0, H - 1).astype(int)
    col = CANVAS_ALB[py, px].astype(np.float32)
    if lit:
        lum = col @ np.array([.2126, .7152, .0722], np.float32)
        col_ref = col[lum >= np.median(lum)]
        med = np.median(col_ref, 0)
    else:
        med = np.median(col, 0)
    return uvl[int(np.argmin(np.linalg.norm(col - med, axis=1)))]


def earclip(Q):
    """Ear clipping of a simple 2D polygon Q (m, 2), counter-clockwise. Returns triangles (index triples); a fan closes
    whatever is left if no ear is found (a self-touching outline)."""
    idx = list(range(len(Q))); T = []
    def cross(o, a_, b_): return (a_[0] - o[0]) * (b_[1] - o[1]) - (a_[1] - o[1]) * (b_[0] - o[0])
    guard = 0
    while len(idx) > 3 and guard < 4 * len(Q) * len(Q):
        found = False
        m = len(idx)
        for k in range(m):
            i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % m]
            a_, b_, c_ = Q[i0], Q[i1], Q[i2]
            if cross(a_, b_, c_) <= 1e-12: continue
            others = [j for j in idx if j not in (i0, i1, i2)]
            if others:
                R = Q[others]
                d1 = (b_[0] - a_[0]) * (R[:, 1] - a_[1]) - (b_[1] - a_[1]) * (R[:, 0] - a_[0])
                d2 = (c_[0] - b_[0]) * (R[:, 1] - b_[1]) - (c_[1] - b_[1]) * (R[:, 0] - b_[0])
                d3 = (a_[0] - c_[0]) * (R[:, 1] - c_[1]) - (a_[1] - c_[1]) * (R[:, 0] - c_[0])
                if np.any((d1 >= 0) & (d2 >= 0) & (d3 >= 0)): continue
            T.append((i0, i1, i2)); idx.pop(k); found = True
            break
        guard += 1
        if not found: break
    if len(idx) == 3: T.append(tuple(idx))
    elif len(idx) > 3:
        for k in range(1, len(idx) - 1): T.append((idx[0], idx[k], idx[k + 1]))
    return T


def cavity(lp, nrm, depth, m_max=96):
    """Close a hole: a wall from the outline (lp, n x 3) down `depth` against `nrm` to a simplified ring (<= m_max points,
    pulled 6% toward the centre), and an ear-clipped floor. Every face looks back out along nrm (seen from outside)."""
    n_ = len(lp)
    cen = lp.mean(0)
    u = np.cross(nrm, [0, 1, 0] if abs(nrm[1]) < .9 else [1, 0, 0]); u /= np.linalg.norm(u)
    v = np.cross(nrm, u)
    Q2 = np.stack([(lp - cen) @ u, (lp - cen) @ v], 1)
    area = .5 * np.sum(Q2[:, 0] * np.roll(Q2[:, 1], -1) - np.roll(Q2[:, 0], -1) * Q2[:, 1])
    order = np.arange(n_) if area >= 0 else np.arange(n_)[::-1]
    lp = lp[order]; Q2 = Q2[order]
    m = min(m_max, n_)
    sel = np.unique(np.linspace(0, n_, m, endpoint=False).astype(int))
    m = len(sel)
    ring = cen + (lp[sel] - cen) * .94 - nrm * depth
    V = np.concatenate([lp, ring])
    T = []
    # the wall: zip the n-point outline to the m-point ring
    r = np.searchsorted(sel, np.arange(n_), side='right') - 1      # each outline point's ring point (sel[0] == 0)
    for i in range(n_):
        i2 = (i + 1) % n_
        T.append((i, i2, n_ + r[i]))
        if r[i2] != r[i]: T.append((i2, n_ + r[i2], n_ + r[i]))
    for t in earclip(Q2[sel] * .94):
        T.append((n_ + t[0], n_ + t[1], n_ + t[2]))
    T = np.array(T, np.int64)
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    fn = np.cross(b - a, c - a)
    nwall = len(T) - (m - 2 if m >= 3 else 0)
    want = np.tile(nrm, (len(T), 1))
    mid = (a + b + c) / 3
    radial = cen - mid; radial -= np.outer(radial @ nrm, nrm)
    want[:nwall] = radial[:nwall] + nrm * 1e-3          # a wall faces the hole's middle
    flip = np.einsum('ij,ij->i', fn, want) < 0
    T[flip] = T[flip][:, [0, 2, 1]]
    return V, T


def strap_imprint(P, N, UV, I, W, part, pid, mat):
    """What a strap end leaves on the bag when it flicks out: its own front surface laid flat on the front panel just under
    where it sat (the plane through the body vertices along its edge, 2 mm in), in the canvas tone around it. It covers the
    whole patch the strap hid, and stays behind the strap until the strap moves. Returns (below the hem, above the hem):
    the part above the hem plugs the lid's notch and rides the lid (review 2026-11-02: on the body it stood over the open
    rim). The tone and the panel's normal come from the body's canvas a few rings out from the strap's edge (on the seam
    itself the texels are half leather)."""
    mask = part == pid
    bodyT = part == 0
    a, b, c = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    fn = np.cross(b - a, c - a)
    nw = int(W.max()) + 1
    sv = np.zeros(nw, bool); sv[W[mask].reshape(-1)] = True
    bv = np.zeros(nw, bool); bv[W[bodyT].reshape(-1)] = True
    edge = sv & bv
    rb = np.zeros(nw, np.int64); rb[W[bodyT].reshape(-1)] = I[bodyT].reshape(-1)     # welded -> a body-side vertex
    # three rings of body vertices out from the edge, on canvas triangles
    reach = edge.copy()
    for _ in range(6):
        touch = bodyT & reach[W].any(1)
        reach[W[touch].reshape(-1)] = True
    canvasT = bodyT & (mat == S.CANVAS)
    onc = np.zeros(nw, bool); onc[W[canvasT].reshape(-1)] = True
    ring = np.flatnonzero(reach & ~edge & onc)
    if len(ring) < 8: ring = np.flatnonzero(reach & ~edge)
    nrm = N[rb[ring]].mean(0); nrm /= max(1e-9, np.linalg.norm(nrm))
    cen = P[rb[np.flatnonzero(edge)]].mean(0)
    tone = canvas_uv(UV[rb[ring]], lit=True)
    face = mask & (np.einsum('ij,j->i', fn, nrm) > 0)          # the strap's front-facing triangles
    cy = (a[:, 1] + b[:, 1] + c[:, 1]) / 3
    out = []
    for sel in (face & (cy <= HEM), face & (cy > HEM)):
        tris = I[sel]
        if not len(tris):
            out.append(None); continue
        used, inv = np.unique(tris.reshape(-1), return_inverse=True)
        V = P[used]
        V = V - np.outer((V - cen) @ nrm, nrm) - nrm * .002     # onto the panel's plane, 2 mm in
        out.append((V, np.tile(nrm, (len(V), 1)), np.tile(tone, (len(V), 1)), np.zeros(len(V), np.uint8),
                    inv.reshape(-1, 3)))
    return out[0], out[1]


def bowl(P, I, part):
    """The mouth's lined bowl: an open-topped cup just inside the body under the hem, its rim the body's own cross-section
    there (1% outside it, so its wall meets the body wall right at the cut and no gap shows), its floor 0.34 below. Faces
    inward (seen from above); every vertex lining."""
    body_v = np.unique(I[part == 0].reshape(-1))
    Pb = P[body_v]
    band = Pb[np.abs(Pb[:, 1] - (HEM - .015)) < .01]
    band = band[~((band[:, 2] < HINGE[2]) & (band[:, 1] < HINGE[1]) & (band[:, 2] < -.30))]   # not the shoulder straps
    cx, cz = np.median(band[:, 0]), np.median(band[:, 2])
    ang = np.arctan2(band[:, 2] - cz, band[:, 0] - cx)
    K = 48
    rim = []
    for k in range(K):
        t0 = -np.pi + 2 * np.pi * k / K
        d = np.abs(np.angle(np.exp(1j * (ang - t0))))
        sel = d < np.pi / K * 1.5
        r = np.max(np.hypot(band[sel, 0] - cx, band[sel, 2] - cz)) if sel.any() else .4
        rim.append((cx + np.cos(t0) * r * .985, cz + np.sin(t0) * r * .985))   # just inside the wall (the wall's lining covers the rest)
    rim = np.array(rim)
    y0, y1 = HEM - .015, HEM - .34
    top = np.stack([rim[:, 0], np.full(K, y0), rim[:, 1]], 1)
    low = np.stack([cx + (rim[:, 0] - cx) * .82, np.full(K, y1), cz + (rim[:, 1] - cz) * .82], 1)
    cen = np.array([[cx, y1 - .02, cz]])
    V = np.concatenate([top, low, cen])
    T = []
    for k in range(K):
        j = (k + 1) % K
        T += [(k, K + k, j), (j, K + k, K + j)]        # the wall, facing in
        T.append((K + k, 2 * K, K + j))                 # the floor, facing up
    T = np.array(T, np.int64)
    a, b, c = V[T[:, 0]], V[T[:, 1]], V[T[:, 2]]
    fn = np.cross(b - a, c - a)
    # each triangle must face the axis / up (into the cup): flip any that do not
    mid = (a + b + c) / 3
    inward = np.stack([cx - mid[:, 0], np.zeros(len(T)), cz - mid[:, 2]], 1)
    inward[2::3] = [0, 1, 0]
    flip = np.einsum('ij,ij->i', fn, inward) < 0
    T[flip] = T[flip][:, [0, 2, 1]]
    N = np.zeros_like(V); N[:, 1] = 1
    return V, N, np.zeros((len(V), 2)), np.ones(len(V), np.uint8), T


def to_unity(P_, N_, UV_, T_):
    P2 = np.stack([P_[:, 0], P_[:, 1], -P_[:, 2]], 1)
    N2 = np.stack([N_[:, 0], N_[:, 1], -N_[:, 2]], 1)
    UV2 = np.stack([UV_[:, 0], 1 - UV_[:, 1]], 1)
    T2 = T_[:, [0, 2, 1]]
    return P2, N2, UV2, T2


def part_mesh(P, N, UV, I, mask, underside):
    tris = I[mask]
    used, inv = np.unique(tris.reshape(-1), return_inverse=True)
    T = inv.reshape(-1, 3)
    Pp, Np, UVp = P[used], N[used], UV[used]
    F = np.zeros(len(used), np.uint8)
    if underside:
        nV = len(used)
        # the underside keeps the outer normals: the outline's inverted hull (TEXCOORD1) stays the surface's own
        Pp = np.concatenate([Pp, Pp]); Np = np.concatenate([Np, Np]); UVp = np.concatenate([UVp, UVp])
        F = np.concatenate([F, np.ones(nV, np.uint8)])
        T = np.concatenate([T, T[:, [0, 2, 1]] + nV])
    return Pp, Np, UVp, F, T


def pivot_of(Pp, mode):
    if mode == 'top':                    # the top edge's middle: highest 3% of the part's vertices
        y = Pp[:, 1]; s = y >= np.quantile(y, .97)
        return Pp[s].mean(0)
    return np.array(mode, float)


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    P, UV, I, alb = S.load(src)
    # normals from the GLB
    import json as _j, struct as _s
    b = open(src, 'rb').read(); jl = _s.unpack('<I', b[12:16])[0]; j = _j.loads(b[20:20 + jl]); bin0 = 20 + jl + 8
    a = j['accessors'][j['meshes'][0]['primitives'][0]['attributes']['NORMAL']]; bv = j['bufferViews'][a['bufferView']]
    N = np.frombuffer(b, np.float32, a['count'] * 3, bin0 + bv.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, 3).astype(np.float64)
    global CANVAS_ALB
    CANVAS_ALB = alb
    part, mat, W = segment_parts(P, UV, I, alb)
    names = ['body', 'lid', 'pocket_fl', 'pocket_fr', 'pocket_sl', 'pocket_sr', 'strap_l', 'strap_r']
    for pid, nm in enumerate(names): print('PART', nm, int((part == pid).sum()))
    groups, loops = patch_holes(P, N, UV, I, W, part, list(range(1, 8)), deep_pid=1)
    print('PATCH loops', loops, {names[g]: len(v[4]) for g, v in groups.items()})
    bV, bN, bUV, bF, bT = bowl(P, I, part)
    print('BOWL verts', len(bV), 'tris', len(bT))
    # (name, parent, pivot (glTF), axis (Unity frame), open degrees)
    spec = {
        'body': (-1, (0, 0, 0), (1, 0, 0), 0),
        'lid': (0, HINGE, (1, 0, 0), 118),
        'pocket_fl': (0, 'top', (1, 0, 0), 112), 'pocket_fr': (0, 'top', (1, 0, 0), 112),
        'pocket_sl': (0, 'top', (0, 0, -1), 108), 'pocket_sr': (0, 'top', (0, 0, 1), 108),
        'strap_l': (1, 'top', (1, 0, 0), 38), 'strap_r': (1, 'top', (1, 0, 0), 38),
    }
    pivots = {}
    for pid, nm in enumerate(names):
        mask = part == pid
        pivots[nm] = pivot_of(P[I[mask]].reshape(-1, 3), spec[nm][1]) if pid != 0 else np.zeros(3)
    pieces = []          # (name, parent index, pivot glTF, axis, deg, (P, N, UV, F, T) glTF)
    for pid, nm in enumerate(names):
        Pp, Np, UVp, F, T = part_mesh(P, N, UV, I, part == pid, underside=False)
        parent, _, axis, deg = spec[nm]
        pieces.append((nm, parent, pivots[nm], axis, deg, (Pp, Np, UVp, F, T)))
    def reversed_lining(mask):
        Pp, Np, UVp, F, T = part_mesh(P, N, UV, I, mask, underside=False)
        return Pp, Np, UVp, np.ones(len(Pp), np.uint8), T[:, [0, 2, 1]]   # the same triangles turned inward, lining
    # each moving part's underside rides its hinge (parent: the part itself, its pivot)
    for pid in range(1, 8):
        nm = names[pid]
        pieces.append(('~under.' + nm, pid, pivots[nm], (1, 0, 0), 0, reversed_lining(part == pid)))
    # the open mouth: the bowl + the wall's inside above it (all round, not the shoulder straps), with the lid
    a_, b_, c_ = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
    Cy = (a_[:, 1] + b_[:, 1] + c_[:, 1]) / 3; Cz = (a_[:, 2] + b_[:, 2] + c_[:, 2]) / 3
    inner = (part == 0) & (Cy > HEM - .04) & (Cy < HINGE[1] + .02) & (Cz > -.30)
    iP, iN, iUV, iF, iT = reversed_lining(inner)
    mP = np.concatenate([iP, bV]); mN = np.concatenate([iN, bN]); mUV = np.concatenate([iUV, bUV])
    mF = np.concatenate([iF, bF]); mT = np.concatenate([iT, bT + len(iP)])
    print('MOUTH wall lining tris', len(iT), '+ bowl', len(bT))
    pieces.append(('~mouth.lid', 0, np.zeros(3), (1, 0, 0), 0, (mP, mN, mUV, mF, mT)))
    # what each part leaves on the body: a pocket's lined inside, a strap end's canvas footprint, the lid's small gaps
    for g, (V, Nn, U, Fl, T) in sorted(groups.items()):
        pieces.append(('~cave.' + names[g], 0, np.zeros(3), (1, 0, 0), 0, (V, Nn, U, Fl, T)))
    for g in (6, 7):
        low, high = strap_imprint(P, N, UV, I, W, part, g, mat)
        if low is not None:
            pieces.append(('~cave.' + names[g], 0, np.zeros(3), (1, 0, 0), 0, low))
        if high is not None:   # above the hem: it plugs the lid's notch, so it rides the lid
            pieces.append(('~cave.' + names[g], 1, pivots['lid'], (1, 0, 0), 0, high))
        print('IMPRINT', names[g], 'below the hem', 0 if low is None else len(low[4]), 'above', 0 if high is None else len(high[4]))
    payload = bytearray()
    payload += struct.pack('<i', len(pieces))
    for nm, parent, pv, axis, deg, (Pp, Np, UVp, F, T) in pieces:
        Pu, Nu, UVu, Tu = to_unity(Pp, Np, UVp, T)
        pvu = np.array([pv[0], pv[1], -pv[2]])
        nb = nm.encode()
        payload += struct.pack('<B', len(nb)) + nb
        payload += struct.pack('<i3f3ff', parent, *pvu, *axis, deg)
        payload += struct.pack('<i', len(Pu))
        payload += Pu.astype('<f4').tobytes() + Nu.astype('<f4').tobytes() + UVu.astype('<f4').tobytes()
        payload += F.astype(np.uint8).tobytes()
        payload += struct.pack('<i', Tu.size) + Tu.astype('<i4').tobytes()
        print('OUT', nm, 'parent', parent, 'verts', len(Pu), 'tris', len(Tu), 'pivot', np.round(pvu, 3).tolist(), 'deg', deg)
    raw = bytes(payload)
    with open(os.path.join(out, 'pack3.bytes'), 'wb') as f:
        f.write(b'PAK2'); f.write(gzip.compress(raw, 6))
    print('DONE raw', len(raw), 'gz', os.path.getsize(os.path.join(out, 'pack3.bytes')))
    np.savez_compressed(os.path.join(out, 'seg2.npz'), part=part, mat=mat)


if __name__ == '__main__':
    main()
