"""The inside of the purified water canister, for Core/Cavity.cs: per height, the distance from an axis to the wall, all round.
  python tools/measure_canister.py <SPT 5 folder>
The can is the same left and right, so only the half from the front (-Y) over +X to the back (+Y) is written. Narrowest of what is
near each direction, 1.5 mm in; the slope down to the handle is taken right across, so the shape has no hollows."""
import sys; sys.path.insert(0, "H:/SPTMods/_spt5/DynamicBackpacks/tools")
import unity6, UnityPy, numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
R = sys.argv[1] + "/EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/weapons/usable_items/item_drink_purewater/client_assets.bundle"
for o in UnityPy.load(R).objects:
    if o.type.name == "Mesh" and o.read().m_Name == "item_drink_purewater_LOD0":
        h = MeshHandler(o.read()); h.process(); P = np.array(h.m_Vertices)[:, :3][np.array([x for s in h.get_triangles() for x in s])]
CY, HALF = -.045, 20        # axis, steps in half a turn
def cut(z):
    out = []
    for q in P:
        d = q[:, 2] - z; s = d > 0
        if s.all() or not s.any(): continue
        e = [q[i] + (q[(i+1) % 3] - q[i]) * (d[i] / (d[i] - d[(i+1) % 3])) for i in range(3) if s[i] != s[(i+1) % 3]]; out.append((e[0][:2], e[1][:2]))
    return np.array(out)
def wall(g, a):
    d = np.array([np.cos(a), np.sin(a)]); n = np.array([-d[1], d[0]]); A = (g - (0, CY)) @ n; B = (g - (0, CY)) @ d
    k = A[:, 0] * A[:, 1] <= 0; t = B[k, 0] + (B[k, 1] - B[k, 0]) * (A[k, 0] / (A[k, 0] - A[k, 1] + 1e-15)); t = t[t > .01]; return t.min() if len(t) else np.nan
rows = []
for z in (-.1745, -.1635, -.151, -.1385, -.126, -.08, -.03, .02, .049, .0615, .074, .0865, .099, .1115, .116):
    g = np.concatenate([cut(z + e) for e in (-.0004, .0004)]); row = []
    slope = np.nanmin([wall(g, np.pi / 2 + e) for e in (-.03, 0, .03)]) + CY       # how far back the wall is at the middle
    for i in range(HALF + 1):
        a = -np.pi / 2 + np.pi * i / HALF
        r = np.nanmin([wall(g, b) for m in (a, np.pi - a) for b in m + np.linspace(-.07, .07, 9)])
        if np.sin(a) > .01: r = min(r, (slope - CY) / np.sin(a))
        row.append(r - .0015)
    rows.append((z, row))
low, above, over = (np.array(r[1]) for r in rows[:3])       # the feet pinch in above the base: go on inwards from there instead
rows[0] = (rows[0][0], np.minimum(low, above - (over - above) * .011 / .0125))
for z, row in rows: print(f"            {z:.4f}f, " + ", ".join(f"{r:.4f}f" for r in row) + ",")
