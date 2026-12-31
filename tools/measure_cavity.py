"""The inside radius of the vanilla bottle per height, for Core/Cavity.cs: rays from the axis to the first wall.
  python tools/measure_cavity.py <SPT 5 folder>"""
import sys; sys.path.insert(0, "H:/SPTMods/_spt5/DynamicBackpacks/tools")
import unity6, UnityPy, numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
R = sys.argv[1] + "/EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/weapons/usable_items/item_bottle/client_assets.bundle"
for o in UnityPy.load(R).objects:
    if o.path_id == -7188021754474068713:      # item_water_bottle_LOD0, the hands' body
        h = MeshHandler(o.read()); h.process()
        v = np.array(h.m_Vertices)[:, :3]; t = np.array([x for s in h.get_triangles() for x in s])
A, B, C = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]; e1, e2 = B - A, C - A
def inside(z, a):
    d = np.array([np.cos(a), np.sin(a), 0]); p = np.cross(d, e2); det = (e1 * p).sum(1); ok = abs(det) > 1e-14
    iv = np.where(ok, 1 / np.where(ok, det, 1), 0); s = np.array([0, 0, z]) - A
    U = (s * p).sum(1) * iv; q = np.cross(s, e1); V = (q * d).sum(1) * iv; T = (e2 * q).sum(1) * iv
    hit = ok & (U >= -1e-6) & (V >= -1e-6) & (U + V <= 1 + 1e-6) & (T > 1e-6); return T[hit].min() if hit.any() else np.nan
for z in np.arange(-.1500, .1610, .0025):
    r = [inside(z, a) for a in np.linspace(0, 2 * np.pi, 40, endpoint=False) + .013]
    print(f"{z:+.4f} narrowest {np.nanmin(r):.4f} widest {np.nanmax(r):.4f}")
