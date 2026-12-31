"""What the bottle roughly looks like, without the game: python tools/preview.py <SPT 5 folder> <harness dump folder> <out.png> [aquamari|canister]
Rows: old look (0.1.1; for the Aquamari the vanilla one) over sky, room and dusk, then the new look over the same. Columns: moments of the drink.
Plain diffuse light and NO reflections: whatever shows here also shows in the game. Not a colour-exact picture."""
import sys; sys.path.insert(0, "H:/SPTMods/_spt5/DynamicBackpacks/tools")
import unity6, UnityPy, numpy as np
from UnityPy.helpers.MeshHelper import MeshHandler
from PIL import Image
KIND = sys.argv[4] if len(sys.argv) > 4 else "water"; AQ = KIND == "aquamari"; CA = KIND == "canister"; OPAQUE = float(sys.argv[5]) if len(sys.argv) > 5 else .75
R = sys.argv[1] + "/EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/weapons/usable_items/" + ("item_filterbottle/" if AQ else "item_drink_purewater/" if CA else "item_bottle/"); D = sys.argv[2] + "/"
for o in UnityPy.load(R + "client_assets.bundle").objects:
    if o.path_id == (3326096381391891814 if AQ else 1248738861734388781 if CA else -7188021754474068713):
        h = MeshHandler(o.read()); h.process(); V = np.array(h.m_Vertices)[:, :3]; N = np.array(h.m_Normals)[:, :3]; U = np.array(h.m_UV0)[:, :2]; T = np.array([x for s in h.get_triangles() for x in s]).reshape(-1)
for o in UnityPy.load(R + "../../../items/food/item_food_purewater/item_food_purewater_textures" if CA else R + "textures").objects:
    if o.type.name == "Texture2D" and o.read().m_Name.endswith("_D" if CA else "_diff"): TEX = np.array(o.read().image.convert("RGBA").resize((512, 512))).astype(float) / 255
VAN = TEX.copy()
if CA:      # Kind.CanisterPlastic
    TEX[..., 3] = .8 * np.clip((TEX[..., :3].mean(2) * 255 - 60) / 50, 0, 1) * np.clip((60 - (TEX[..., 2] - TEX[..., 0]) * 255) / 25, 0, 1)
if AQ:      # Kind.PlasticAt
    gu, gv = np.meshgrid((np.arange(512) + .5) / 512, 1 - (np.arange(512) + .5) / 512)
    lum = TEX[..., :3].mean(2) * 255; keep = np.clip((lum - 73) / 44, 0, 1)
    pr = (gv > .507) & (gv < .819) & (((gu > .3467) & (gu < .4443)) | ((gu > .747) & (gu < .8447)))
    pl = np.where(pr, keep, 1.) * ~((gu < .2056) | (gu > .9785) | (gv < .379)); pl[(gu > .0122) & (gu < .0469) & (gv > .2545)] = 1; pl[(gu - .9047) ** 2 + (gv - .2841) ** 2 < .0951 ** 2] = 1; TEX[..., 3] = pl * .8
W, H, F = 300, 260, .8
eye = np.array([0, 0, 1. if CA else .6]); sun = np.array([.4, .75, .53]); sun /= np.linalg.norm(sun)
def raster(p, n, uv):
    """front faces only, nearest wins: depth, normal, uv per pixel"""
    zb = np.full((H, W), 9.); nb = np.zeros((H, W, 3)); ub = np.zeros((H, W, 2)); d = eye[2] - p[:, 2]
    sx = W / 2 + p[:, 0] / d * .6 * F * 1000; sy = H / 2 - p[:, 1] / d * .6 * F * 1000
    for i in range(0, len(p), 3):
        x, y = sx[i:i+3], sy[i:i+3]; area = (x[1]-x[0])*(y[2]-y[0]) - (x[2]-x[0])*(y[1]-y[0])
        if np.dot(np.cross(p[i+1]-p[i], p[i+2]-p[i]), eye - p[i]) <= 0 or abs(area) < 1e-9: continue
        x0, x1, y0, y1 = max(0, int(x.min())), min(W, int(x.max()) + 2), max(0, int(y.min())), min(H, int(y.max()) + 2)
        if x0 >= x1 or y0 >= y1: continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        b = ((gx-x[0])*(y[2]-y[0]) - (x[2]-x[0])*(gy-y[0])) / area; c = ((x[1]-x[0])*(gy-y[0]) - (gx-x[0])*(y[1]-y[0])) / area; a = 1 - b - c
        z = a*d[i] + b*d[i+1] + c*d[i+2]; ok = (a >= -1e-6) & (b >= -1e-6) & (c >= -1e-6) & (z < zb[y0:y1, x0:x1])
        w = np.stack([a, b, c], -1); zb[y0:y1, x0:x1][ok] = z[ok]; nb[y0:y1, x0:x1][ok] = (w @ n[i:i+3])[ok]; ub[y0:y1, x0:x1][ok] = (w @ uv[i:i+3])[ok]
    return zb, nb, ub
def light(nb): return .45 + .55 * np.clip(nb @ sun, 0, 1)
def load(f):
    a = np.loadtxt(D + f, ndmin=2); return (a[:, :3], a[:, 3:]) if a.size else (np.zeros((0, 3)), np.zeros((0, 3)))
def tex(ub): return TEX[np.clip(((1 - ub[..., 1] % 1) * 512).astype(int), 0, 511), np.clip((ub[..., 0] % 1 * 512).astype(int), 0, 511)]
OLD = dict(water=((.42, .72, .88), .45), top=((.72, .92, 1), .675), edge=None, plastic=((1.25,)*3, .3 / .8))
NEW = dict(water=((.16, .47, .9), .6), top=((.42, .74, 1), .81), edge=((.82, .93, 1), .85), plastic=((1.1, 1.2, 1.28), .45 / .8))
if CA: NEW["edge"] = None; NEW["plastic"] = ((1., 1., 1.), OPAQUE / .8)
cols = []
edge = None if CA else load("edge.txt")
for at in ("1.5", "7", "14", "17.5") if CA else ("1.5", "3.6", "4.5", "5.2"):
    r = np.array([float(x) for x in open(D + at + "_row.txt").read().split()]); M = np.stack([r[9:12], r[12:15], r[15:18]], 1)
    side = np.cross([0, 1, 0], [r[15], 0, r[17]]); side /= np.linalg.norm(side); view = np.stack([-np.cross(side, [0, 1, 0]), [0, 1, 0], side])   # seen from the side
    if np.linalg.det(view) < 0: view[0] *= -1
    Q = view @ M
    def put(p, n, uv=None): return raster((p - (0, 0, .09 * AQ)) @ Q.T, n @ Q.T, uv if uv is not None else np.zeros((len(p), 2)))
    layers = dict(top=put(*load(at + "_top.txt")), water=put(*load(at + "_wall.txt")))
    if not CA: e = eye @ Q + (0, 0, .09 * AQ); to = e - edge[0]; f = np.clip((to * edge[1]).sum(1) / np.linalg.norm(to, axis=1), 0, 1); ez = edge[0][:, 2]; f = 1 - (1 - f) * (np.clip((ez - .006) / .006, 0, 1) * np.clip(np.maximum(ez - .160, .134 - ez) / .006, 0, 1) if AQ else np.clip((ez + .128) / .02, 0, 1)); layers["edge"] = put(*edge, np.stack([f, f], 1))
    layers["body"] = put(V[T], N[T], U[T])
    if AQ: a8 = np.loadtxt(D + "inside.txt"); layers["inside"] = put(a8[:, :3], a8[:, 3:6], a8[:, 6:])
    pair = []
    for look in (OLD, NEW):
        for back, lit in ((1.6, 1), (.6, 1), (.18, .3)):      # sky, a room, dusk
            g = np.linspace(.62, .38, H)[:, None, None] * np.ones((H, W, 3)) * back; g[:, ::25] *= .8; g = np.clip(g, 0, 1); img = g.copy()
            zb, nb, ub = layers["body"]; t = tex(ub); lab = (zb < 9) & (t[..., 3] < .4)
            if AQ and look is NEW:
                z, n, u = layers["inside"]; ti = tex(u); on = (z < 9) & (ti[..., 3] < .4); img[on] = (ti[..., :3] * light(n)[..., None] * lit)[on]
            for k in ("top", "water", "edge"):
                if look[k] is None: continue
                z, n, u = layers[k]
                c, a = look[k]; a = np.full((H, W), a)
                c = np.array(c)
                if k == "edge": m = 1 - u[..., 0]; a = a * m * m * (.6 + .4 * m); s = np.clip((u[..., 0] - .12) / .23, 0, 1); c = c * (.22 + .78 * s * s * (3 - 2 * s))[..., None]
                a = np.where(z < 9, a, 0)[..., None]; img = img * (1 - a) + c * light(n)[..., None] * lit * a
            if (AQ or CA) and look is OLD:
                img = np.where((zb < 9)[..., None], VAN[np.clip(((1 - ub[..., 1] % 1) * 512).astype(int), 0, 511), np.clip((ub[..., 0] % 1 * 512).astype(int), 0, 511)][..., :3] * light(nb)[..., None] * lit, g); pair.append(img); continue
            c, a = look["plastic"]; a = np.where((zb < 9) & ~lab, t[..., 3] * a, 0)[..., None]; img = img * (1 - a) + np.clip(t[..., :3] * np.array(c), 0, 1.3) * light(nb)[..., None] * lit * a
            img[lab] = (t[..., :3] * light(nb)[..., None] * lit)[lab]; pair.append(img)
    cols.append(np.concatenate(pair, 0))
Image.fromarray((np.clip(np.concatenate(cols, 1), 0, 1) * 255).astype(np.uint8)).save(sys.argv[3]); print("saved", sys.argv[3])
