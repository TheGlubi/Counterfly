"""Bake downloaded weapon models (.glb) into the game's flat-coloured mesh format (CFF1).

Usage: import_weapons.py data/weapons/source data/weapons/weapons.mesh

Each model is turned so its barrel points along +x with the top up, scaled to the game's weapon size
(rifles 2.28 units long, pistols 1.6 before the game's pistol scale) and placed like the built-in
weapons: bore line near z=.35, grip near x=0. Material base colours are converted to sRGB and lit
with the same fixed light as the fly model. Textures are not used (these models have none).
"""
import json
import math
import pathlib
import struct
import sys

source, output = map(pathlib.Path, sys.argv[1:])
# Part name -> (file, length, rear x). Rifles reach from the stock at x=-.96; pistols from the grip.
WEAPONS = {
    'm4a1': ('m4a1.glb', 2.28, -.96),
    'akm': ('akm.glb', 2.28, -.96),
    'glock17': ('glock17.glb', 1.6, -.45),
    'usp': ('usp.glb', 1.6, -.45),
}
COMPONENTS = {5120: 'b', 5121: 'B', 5122: 'h', 5123: 'H', 5125: 'I', 5126: 'f'}
WIDTH = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}


def read_glb(path):
    data = path.read_bytes()
    magic, version, length = struct.unpack_from('<4sII', data)
    if magic != b'glTF' or version != 2 or length > len(data):
        raise ValueError(f'{path.name}: not a glTF 2 binary')
    offset, doc, binary = 12, None, b''
    while offset + 8 <= length:
        size, kind = struct.unpack_from('<II', data, offset)
        chunk = data[offset + 8:offset + 8 + size]
        if kind == 0x4E4F534A:
            doc = json.loads(chunk)
        elif kind == 0x004E4942:
            binary = chunk
        offset += 8 + size
    if doc is None:
        raise ValueError(f'{path.name}: no JSON chunk')
    return doc, binary


def accessor(doc, binary, index):
    a = doc['accessors'][index]
    view = doc['bufferViews'][a['bufferView']]
    fmt = COMPONENTS[a['componentType']]
    width = WIDTH[a['type']]
    item = struct.calcsize('<' + fmt) * width
    stride = view.get('byteStride', item)
    start = view.get('byteOffset', 0) + a.get('byteOffset', 0)
    if start + stride * (a['count'] - 1) + item > len(binary):
        raise ValueError('accessor outside the binary chunk')
    return [struct.unpack_from('<' + fmt * width, binary, start + i * stride) for i in range(a['count'])]


def matmul(a, b):
    return [[sum(a[r][k] * b[k][c] for k in range(4)) for c in range(4)] for r in range(4)]


def local_matrix(node):
    if 'matrix' in node:
        m = node['matrix']
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    tx, ty, tz = node.get('translation', (0, 0, 0))
    qx, qy, qz, qw = node.get('rotation', (0, 0, 0, 1))
    sx, sy, sz = node.get('scale', (1, 1, 1))
    rot = [[1 - 2 * (qy * qy + qz * qz), 2 * (qx * qy - qz * qw), 2 * (qx * qz + qy * qw)],
           [2 * (qx * qy + qz * qw), 1 - 2 * (qx * qx + qz * qz), 2 * (qy * qz - qx * qw)],
           [2 * (qx * qz - qy * qw), 2 * (qy * qz + qx * qw), 1 - 2 * (qx * qx + qy * qy)]]
    return [[rot[0][0] * sx, rot[0][1] * sy, rot[0][2] * sz, tx],
            [rot[1][0] * sx, rot[1][1] * sy, rot[1][2] * sz, ty],
            [rot[2][0] * sx, rot[2][1] * sy, rot[2][2] * sz, tz],
            [0, 0, 0, 1]]


def apply(m, p):
    return tuple(m[r][0] * p[0] + m[r][1] * p[1] + m[r][2] * p[2] + m[r][3] for r in range(3))


def srgb(linear):
    v = 1.055 * max(0.0, min(1.0, linear)) ** (1 / 2.4) - .055 if linear > .0031308 else 12.92 * max(0.0, linear)
    return v


def triangles(doc, binary):
    """World-space triangles with their material's base colour."""
    out = []
    identity = [[1, 0, 0, 0], [0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1]]
    scene = doc.get('scenes', [{}])[doc.get('scene', 0)]
    stack = [(n, identity) for n in scene.get('nodes', range(len(doc.get('nodes', []))))]
    while stack:
        index, parent = stack.pop()
        node = doc['nodes'][index]
        world = matmul(parent, local_matrix(node))
        stack.extend((child, world) for child in node.get('children', []))
        if 'mesh' not in node:
            continue
        for prim in doc['meshes'][node['mesh']]['primitives']:
            if prim.get('mode', 4) != 4:
                continue
            points = [apply(world, p) for p in accessor(doc, binary, prim['attributes']['POSITION'])]
            ids = [i[0] for i in accessor(doc, binary, prim['indices'])] if 'indices' in prim else list(range(len(points)))
            material = doc.get('materials', [{}])[prim['material']] if 'material' in prim else {}
            base = material.get('pbrMetallicRoughness', {}).get('baseColorFactor', [.8, .8, .8, 1])
            rgb = tuple(srgb(c) for c in base[:3])
            for k in range(0, len(ids) - 2, 3):
                out.append(((points[ids[k]], points[ids[k + 1]], points[ids[k + 2]]), rgb))
    return out


def orient(rows, length, rear):
    """Barrel along +x, top up (+z), right-handed, sized and placed like the built-in weapons."""
    pts = [p for tri, _ in rows for p in tri]
    lo = [min(p[i] for p in pts) for i in range(3)]
    hi = [max(p[i] for p in pts) for i in range(3)]
    span = [h - l for l, h in zip(lo, hi)]
    fwd = max(range(3), key=lambda i: span[i])
    # A gun seen from the side is taller than it is thick: up is the larger of the other two spans.
    up = max((i for i in range(3) if i != fwd), key=lambda i: span[i])

    def height_at(end):
        cut = lo[fwd] + span[fwd] * (.12 if end == 0 else .88)
        slab = [p[up] for p in pts if (p[fwd] <= cut if end == 0 else p[fwd] >= cut)]
        return (min(slab), max(slab)) if slab else (0, 0)

    low_end, high_end = height_at(0), height_at(1)
    # The muzzle end is the thinner one.
    sign_f = 1 if (high_end[1] - high_end[0]) <= (low_end[1] - low_end[0]) else -1
    muzzle = high_end if sign_f > 0 else low_end
    # The bore line sits in the upper half: the grip and magazine hang below it.
    sign_u = 1 if (muzzle[0] + muzzle[1]) / 2 >= (lo[up] + hi[up]) / 2 else -1
    f = [0, 0, 0]
    f[fwd] = sign_f
    u = [0, 0, 0]
    u[up] = sign_u
    # The game's frame is x forward, y left, z up: left = up x forward keeps it right-handed.
    s = [u[1] * f[2] - u[2] * f[1], u[2] * f[0] - u[0] * f[2], u[0] * f[1] - u[1] * f[0]]

    def frame(p):
        return (sum(p[i] * f[i] for i in range(3)), sum(p[i] * s[i] for i in range(3)), sum(p[i] * u[i] for i in range(3)))

    turned = [(tuple(frame(p) for p in tri), rgb) for tri, rgb in rows]
    # Straighten a model that is slightly yawed: the turn about the up axis with the narrowest top view.
    sample = [p for tri, _ in turned for p in tri][::7]

    def width(angle):
        c, s_ = math.cos(angle), math.sin(angle)
        ys = [-p[0] * s_ + p[1] * c for p in sample]
        return max(ys) - min(ys)

    yaw = min((math.radians(d / 2) for d in range(-70, 71)), key=width)
    c, s_ = math.cos(yaw), math.sin(yaw)
    turned = [(tuple((p[0] * c + p[1] * s_, -p[0] * s_ + p[1] * c, p[2]) for p in tri), rgb) for tri, rgb in turned]
    tp = [p for tri, _ in turned for p in tri]
    tlo = [min(p[i] for p in tp) for i in range(3)]
    thi = [max(p[i] for p in tp) for i in range(3)]
    scale = length / (thi[0] - tlo[0])
    mid_y = (tlo[1] + thi[1]) / 2

    def place(p):
        return (rear + (p[0] - tlo[0]) * scale, (p[1] - mid_y) * scale, .43 - (thi[2] - p[2]) * scale)

    return [(tuple(place(p) for p in tri), rgb) for tri, rgb in turned], (sign_f, sign_u, 'xyz'[fwd], 'xyz'[up])


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


parts = {}
for name, (file, length, rear) in WEAPONS.items():
    path = source / file
    if not path.exists():
        print(f'{file}: missing, skipped')
        continue
    doc, binary = read_glb(path)
    rows, how = orient(triangles(doc, binary), length, rear)
    faces = []
    for (a, b, c), rgb in rows:
        normal = cross(tuple(y - x for x, y in zip(a, b)), tuple(y - x for x, y in zip(a, c)))
        size = math.hypot(*normal)
        if size < 1e-12:
            continue
        light = .84 + .20 * sum(v * l for v, l in zip(normal, (.3, .4, .8))) / size
        # Lift the near-black gunmetal a little so the weapons read against the map.
        color = sum(min(255, round((34 + 205 * v) * light)) << shift for v, shift in zip(rgb, (16, 8, 0)))
        faces.append(((a, b, c), color))
    parts[name] = faces
    print(f'{name}: {len(faces)} faces, barrel along {"+" if how[0] > 0 else "-"}{how[2]}, top {"+" if how[1] > 0 else "-"}{how[3]}')

output.parent.mkdir(parents=True, exist_ok=True)
with output.open('wb') as f:
    f.write(b'CFF1' + struct.pack('<i', len(parts)))
    for name, rows in parts.items():
        f.write(name.encode().ljust(24, b'\0') + struct.pack('<i', len(rows)))
        for face, color in rows:
            f.write(struct.pack('<9fI', *(v for p in face for v in p), color))
