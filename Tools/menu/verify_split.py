# Every triangle of the owner's pack appears exactly once in pack3 (Unity frame), same corners and UVs, facing the same way.
import sys, numpy as np, segment as S
from render_pak2 import load_pak2
P, UV, I, alb = S.load(sys.argv[1])
parts = load_pak2(sys.argv[2])
def canon(T3, U3):
    # T3: (n,3,3) corner positions, U3: (n,3,2); rotate each triangle so its smallest corner key comes first (keeps winding)
    q = np.round(T3 * 1e4).astype(np.int64)
    k = q[:, :, 0] * 1_000_003 ** 2 + q[:, :, 1] * 1_000_003 + q[:, :, 2]
    r = np.argmin(k, 1)
    idx = (r[:, None] + np.arange(3)[None]) % 3
    q = np.take_along_axis(q, idx[:, :, None], 1)
    u = np.round(np.take_along_axis(U3, idx[:, :, None], 1) * 1e4).astype(np.int64)
    rows = np.concatenate([q.reshape(len(q), -1), u.reshape(len(u), -1)], 1).astype(np.uint64)
    h = np.zeros(len(rows), np.uint64)
    with np.errstate(over='ignore'):
        for j in range(rows.shape[1]):
            h = h * np.uint64(1099511628211) + rows[:, j] * np.uint64(0x9E3779B97F4A7C15) + np.uint64(j + 1)
    return h
# the original in the Unity frame: (x, y, -z), winding [0,2,1], uv (u, 1-v)
Pu = np.stack([P[:, 0], P[:, 1], -P[:, 2]], 1); Uu = np.stack([UV[:, 0], 1 - UV[:, 1]], 1)
Iu = I[:, [0, 2, 1]]
A = canon(Pu[Iu], Uu[Iu])
B, extra, lin = [], 0, 0
for p in parts:
    T = p['T']; F = p['F'][T].max(1)
    outer = F == 0
    lin += int((~outer).sum())
    if outer.any(): B.append(canon(p['P'][T[outer]], p['UV'][T[outer]]))
B = np.concatenate(B)
ua, ca = np.unique(A, return_counts=True); ub, cb = np.unique(B, return_counts=True)
inB = np.isin(ua, ub); inA = np.isin(ub, ua)
print('original tris', len(A), 'distinct', len(ua), '| pack3 outer tris', len(B), 'lining tris', lin)
print('original tris missing from pack3:', int((~inB).sum()))
print('pack3 outer tris not in the original (the strap footprints):', int(cb[~inA].sum()))
cb_d = dict(zip(ub[inA].tolist(), cb[inA].tolist()))
dup = sum(1 for k, c in zip(ua.tolist(), ca.tolist()) if cb_d.get(k, 0) != c)
print('original tris whose count differs in pack3:', dup)
