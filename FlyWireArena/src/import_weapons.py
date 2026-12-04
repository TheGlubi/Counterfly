"""Bake downloaded Counter-Strike 2 weapon .glb models into the arena's low-poly weapon set.

usage: import_weapons.py <dir with *_counter_strike_2.glb> <output dir> [preview.png]

Each weapon is decimated, coloured per triangle from its base-colour texture, turned so the
muzzle points along +x (z up) and pivoted at the grip. Writes weapons.mesh (CFW1) + NOTICE.txt.
"""
import io, json, pathlib, struct, sys
import numpy as np
from PIL import Image, ImageDraw
import fast_simplification
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

src, out = map(pathlib.Path, sys.argv[1:3])
preview = pathlib.Path(sys.argv[3]) if len(sys.argv) > 3 else None

# name -> (display name, in-game length, triangle budget)
SPEC = {
    'ak47': ('AK-47', 2.4, 1500), 'm4a1s': ('M4A1-S', 2.4, 1500), 'galil_ar': ('Galil AR', 2.4, 1500),
    'aug': ('AUG', 2.4, 1500), 'awp': ('AWP', 3.0, 1500), 'g3sg1': ('G3SG1', 2.8, 1500),
    'm249': ('M249', 2.7, 1800), 'negev': ('Negev', 2.7, 1800), 'mp5sd': ('MP5-SD', 1.9, 1300),
    'mp7': ('MP7', 1.8, 1200), 'mp9': ('MP9', 1.7, 1200), 'bizon': ('PP-Bizon', 1.9, 1300),
    'cz75a': ('CZ75-Auto', 1.05, 900), 'deagle': ('Desert Eagle', 1.15, 900), 'dual_elite': ('Dual Berettas', 1.2, 1100),
}

def node_matrix(n):
    if 'matrix' in n:
        return np.array(n['matrix'], float).reshape(4, 4).T
    m = np.eye(4)
    if 'scale' in n: m = np.diag([*n['scale'], 1]) @ m
    if 'rotation' in n:
        x, y, z, w = n['rotation']
        r = np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)], [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                      [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])
        m = np.block([[r, np.zeros((3, 1))], [np.zeros((1, 3)), 1]]) @ m
    if 'translation' in n:
        t = np.eye(4); t[:3, 3] = n['translation']; m = t @ m
    return m

def load(path):
    f = path.read_bytes()
    jl, = struct.unpack('<I', f[12:16]); j = json.loads(f[20:20+jl])
    off = 20 + jl; bl, = struct.unpack('<I', f[off:off+4]); blob = f[off+8:off+8+bl]
    def view(i):
        v = j['bufferViews'][i]; return blob[v.get('byteOffset', 0):v.get('byteOffset', 0)+v['byteLength']]
    def acc(i):
        a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]
        dt = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}[a['componentType']]
        n = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
        stride = v.get('byteStride') or np.dtype(dt).itemsize * n
        base = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        raw = np.frombuffer(blob, np.uint8, count=stride * a['count'], offset=base) if stride != np.dtype(dt).itemsize * n else None
        if raw is None: return np.frombuffer(blob, dt, count=a['count'] * n, offset=base).reshape(a['count'], n)
        return np.stack([np.frombuffer(raw[k*stride:k*stride+np.dtype(dt).itemsize*n].tobytes(), dt) for k in range(a['count'])])
    def texture(mi):
        bc = j['materials'][mi].get('pbrMetallicRoughness', {}).get('baseColorTexture')
        if not bc: return None, 0, j['materials'][mi].get('pbrMetallicRoughness', {}).get('baseColorFactor', [.5, .5, .5, 1])
        img = j['images'][j['textures'][bc['index']]['source']]
        im = Image.open(io.BytesIO(view(img['bufferView']))).convert('RGB')
        return np.asarray(im, float), bc.get('texCoord', 0), None
    P, F, UV, MAT = [], [], [], []
    mats = {}
    def walk(ni, parent):
        n = j['nodes'][ni]; m = parent @ node_matrix(n)
        if 'mesh' in n:
            for prim in j['meshes'][n['mesh']]['primitives']:
                mi = prim.get('material', 0)
                if mi not in mats: mats[mi] = texture(mi)
                tex, tc, _ = mats[mi]
                p = acc(prim['attributes']['POSITION']).astype(float)
                p = (np.c_[p, np.ones(len(p))] @ m.T)[:, :3]
                idx = acc(prim['indices']).reshape(-1, 3).astype(np.int64) if 'indices' in prim else np.arange(len(p)).reshape(-1, 3)
                uv = acc(prim['attributes']['TEXCOORD_%d' % tc]).astype(float) if tex is not None else np.zeros((len(p), 2))
                base = sum(len(x) for x in P)
                P.append(p); UV.append(uv); F.append(idx + base); MAT.append(np.full(len(idx), mi))
        for c in n.get('children', []): walk(c, m)
    for r in j['scenes'][j.get('scene', 0)]['nodes']: walk(r, np.eye(4))
    return j, np.vstack(P), np.vstack(UV), np.vstack(F), np.concatenate(MAT), mats

def sample(tex, uv):
    h, w, _ = tex.shape
    x = (uv[:, 0] % 1.0) * (w - 1); y = (uv[:, 1] % 1.0) * (h - 1)
    acc = 0
    for dx, dy in ((0, 0), (-3, 0), (3, 0), (0, -3), (0, 3)):
        acc = acc + tex[np.clip((y + dy).astype(int), 0, h-1), np.clip((x + dx).astype(int), 0, w-1)]
    return acc / 5

def bake(name):
    j, P, UV, F, MAT, mats = load(src / (name + '_counter_strike_2.glb'))
    title, length, budget = SPEC[name]
    # keep the main body: drop detached pieces (dual elite's second pistol, stray parts)
    _, inv = np.unique(np.round(P, 4), axis=0, return_inverse=True); inv = inv.ravel()
    fv = inv[F]; nv = inv.max() + 1
    g = coo_matrix((np.ones(len(F) * 2), (np.r_[fv[:, 0], fv[:, 1]], np.r_[fv[:, 1], fv[:, 2]])), shape=(nv, nv))
    _, comp = connected_components(g, directed=False); fc = comp[fv[:, 0]]
    area = np.array([np.ptp(P[F[fc == c]].reshape(-1, 3), axis=0).sum() if (fc == c).any() else 0 for c in range(comp.max() + 1)])
    keep_c = np.where(area >= (.2 if name == 'm249' else .06) * area.max())[0]
    keep = np.isin(fc, keep_c)
    if name == 'dual_elite':   # two pistols side by side along x: keep one
        cx = P[F][:, :, 0].mean(1); keep = cx < np.median(cx)
    F, MAT = F[keep], MAT[keep]
    # glTF is Y-up. Length axis = longer horizontal extent, muzzle = slimmer end.
    ext = P.max(0) - P.min(0); la = 2 if name == 'dual_elite' else (0 if ext[0] > ext[2] else 2)
    t = P[:, la]; lo, hi = t.min(), t.max(); span = hi - lo
    def height(mask): return np.ptp(P[mask, 1]) if mask.any() else 0
    front_is_hi = height(t > hi - .18 * span) < height(t < lo + .18 * span)
    fwd = np.zeros(3); fwd[la] = 1 if front_is_hi else -1
    up = np.array([0, 1., 0]); left = np.cross(up, fwd)
    R = np.stack([fwd, left, up])             # rows = game x,y,z axes expressed in glTF space
    G = P @ R.T
    G *= length / np.ptp(G[:, 0])
    # pivot: 35% from the back, muzzle height, centred sideways
    xs = G[:, 0]; x0 = xs.min() + .35 * np.ptp(xs)
    muz = xs > xs.max() - .1 * np.ptp(xs); z0 = G[muz, 2].mean(); y0 = G[:, 1].mean()
    G -= [x0, y0, z0]
    # decimate
    target = max(0., 1 - budget / len(F))
    pts, faces = fast_simplification.simplify(G, F.astype(np.int32), target_reduction=target, agg=5)
    for _ in range(3):
        if len(faces) <= 1.15 * budget: break
        pts, faces = fast_simplification.simplify(pts, faces.astype(np.int32), target_reduction=1 - budget / len(faces), agg=7)
    # colour each new face from the nearest original face
    cen_old = G[F].mean(1); cen_new = pts[faces].mean(1)
    _, nn = cKDTree(cen_old).query(cen_new)
    cols = np.zeros((len(faces), 3))
    uvf = UV[F].mean(1)
    for mi, (tex, tc, factor) in mats.items():
        sel = MAT[nn] == mi
        if not sel.any(): continue
        cols[sel] = sample(tex, uvf[nn[sel]]) if tex is not None else np.array(factor[:3]) * 255
    extras = j['asset'].get('extras', {})
    # the CS textures are dark metal: lift them so the shapes read in the arena's flat lighting
    cols = 255 * (np.clip(cols, 0, 255) / 255) ** .6 * .85 + 22
    return title, pts, faces, np.clip(cols, 0, 255).astype(int), extras

order = list(SPEC)
records, notes = [], []
for name in order:
    title, pts, faces, cols, extras = bake(name)
    print('%-11s %5d tris' % (name, len(faces)))
    records.append((name, pts, faces, cols))
    notes.append('%s (%s): "%s" by %s, %s, %s' % (title, name, extras.get('title', '?'),
                 extras.get('author', '?').split(' (')[0], extras.get('license', '?').split(' (')[0], extras.get('source', '?')))

out.mkdir(parents=True, exist_ok=True)
with open(out / 'weapons.mesh', 'wb') as f:
    f.write(b'CFW1'); f.write(struct.pack('<i', len(records)))
    for name, pts, faces, cols in records:
        f.write(name.encode().ljust(24, b'\0')); f.write(struct.pack('<i', len(faces)))
        for tri, c in zip(faces, cols):
            for v in tri: f.write(struct.pack('<fff', *pts[v]))
            f.write(struct.pack('<i', (0xff << 24 | int(c[0]) << 16 | int(c[1]) << 8 | int(c[2])) - (1 << 32)))
(out / 'NOTICE.txt').write_text(
    'Weapon models for Counterfly: low-poly bakes (decimated, per-triangle colours from the base texture)\n'
    'of 3D models by blazitt, licensed CC-BY-4.0 (https://creativecommons.org/licenses/by/4.0/).\n'
    'Changes: decimated, recoloured per triangle, re-oriented and re-scaled. Weapon designs belong to their owner.\n\n'
    + '\n'.join(notes) + '\n')

if preview:
    W, H = 640, 220; sheet = Image.new('RGB', (W * 3, H * 5), (40, 44, 48))
    for k, (name, pts, faces, cols) in enumerate(records):
        im = Image.new('RGB', (W, H), (40, 44, 48)); d = ImageDraw.Draw(im)
        order_ = np.argsort(pts[faces][:, :, 1].mean(1))[::-1]; s = 190
        for fi in order_:
            tri = pts[faces[fi]]
            d.polygon([(W/2 + p[0] * s, H/2 - p[2] * s) for p in tri], fill=tuple(cols[fi]))
        d.line([(W/2, 0), (W/2, H)], fill=(255, 0, 0)); d.text((6, 6), name + ' (red line = grip pivot, muzzle right)', fill=(255, 255, 255))
        sheet.paste(im, ((k % 3) * W, (k // 3) * H))
    sheet.save(preview)
