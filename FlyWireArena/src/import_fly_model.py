"""Bake the Counterfly NeuroMechFly STL set into the game's upright articulated rig."""
import ast
import math
import pathlib
import struct
import sys

source, output = map(pathlib.Path, sys.argv[1:])
rig = {}
for line in (source / 'rigging.yaml').read_text().splitlines():
    if line and not line.startswith(' '):
        joint = line.strip(':')
        rig[joint] = {}
    elif line.lstrip().startswith(('pos:', 'quat:')):
        key, value = line.strip().split(':', 1)
        rig[joint][key] = ast.literal_eval(value)

parents = dict(c_head='c_thorax', c_rostrum='c_head', c_haustellum='c_rostrum',
               l_eye='c_head', l_pedicel='c_head', l_funiculus='l_pedicel',
               l_arista='l_funiculus', l_haltere='c_thorax', c_abdomen12='c_thorax',
               c_abdomen3='c_abdomen12', c_abdomen4='c_abdomen3',
               c_abdomen5='c_abdomen4', c_abdomen6='c_abdomen5')

def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])

def body_space(name, p):
    while name in parents:
        joint = rig[name]
        w,*v = joint['quat']
        t = cross(v,p)
        u = cross(v,t)
        p = tuple(p[i]+2*(w*t[i]+u[i])+joint['pos'][i] for i in range(3))
        name = parents[name]
    x,y,z = p
    return (.55*x-.76*z+.12,1.23*y,2.15+.69*x+.62*z)

def triangles(name):
    buf = (source/(name+'.stl')).read_bytes()
    rows = [tuple(tuple(round(v*1000,6) for v in row[j:j+3]) for j in (3,6,9))
            for row in struct.iter_unpack('<12fH',buf[84:])]
    pts = set(p for face in rows for p in face)
    spans = [(min(s),max(s)) for s in zip(*pts)]
    bins = 12 if name in ('c_head','c_thorax','l_eye') else 8
    groups = {}
    keys = {}
    for p in sorted(pts):
        key = tuple(int((v-lo)*bins/max(hi-lo,.000001)) for v,(lo,hi) in zip(p,spans))
        groups.setdefault(key,[]).append(p)
        keys[p] = key
    centers = {k:tuple(sum(a)/len(a) for a in zip(*v)) for k,v in groups.items()}
    faces = []
    used = set()
    for row in rows:
        ids = tuple(keys[v] for v in row)
        unordered = tuple(sorted(ids))
        if len(set(ids))==3 and unordered not in used:
            faces.append(tuple(centers[k] for k in ids))
            used.add(unordered)
    return faces,spans

parts = {}
for name in ['c_thorax',*parents,'l_wing',*(side+'_'+part for side in ['lf','lm','lh']
              for part in ['trochanterfemur','tibia','tarsus1','tarsus5'])]:
    rows,spans = triangles(name)
    if name=='l_wing':
        transform = lambda p:(p[1]/2.3,p[0]/2.3,p[2]/2.3)
        rgb = (201,212,201)
    elif name.startswith(('lf_','lh_','lm_')):
        length = max(.001,spans[2][1]-spans[2][0])
        transform = lambda p:((spans[2][1]-p[2])/length,p[0]/length,p[1]/length)
        rgb = (143,99,54)
    else:
        transform = lambda p:body_space(name,p)
        rgb = (181,61,37) if name=='l_eye' else (102,75,51) if name=='l_arista' else (185,139,86) if 'abdomen' in name else (171,125,69)
    key = 'body' if name in parents or name=='c_thorax' else name
    out = parts.setdefault(key,[])
    for row in rows:
        a,b,c = row
        normal = cross(tuple(y-x for x,y in zip(a,b)),tuple(y-x for x,y in zip(a,c)))
        lighting = .84+.20*sum(v*l for v,l in zip(normal,(.3,.4,.8)))/max(math.hypot(*normal),1e-14)
        if 'abdomen' in name and a[0]<spans[0][0]+.2*(spans[0][1]-spans[0][0]): lighting *= .66
        color = sum(min(255,round(v*lighting))<<s for v,s in zip(rgb,(16,8,0)))
        vertices = tuple(transform(p) for p in row)
        out.append((vertices,color))
        if key=='body' and name.startswith('l_'):
            out.append(([(x,-y,z) for x,y,z in reversed(vertices)],color))
output.parent.mkdir(parents=True,exist_ok=True)
with output.open('wb') as f:
    f.write(b'CFF1'+struct.pack('<i',len(parts)))
    for name,rows in parts.items():
        f.write(name.encode().ljust(24,b'\0')+struct.pack('<i',len(rows)))
        for face,color in rows:
            f.write(struct.pack('<9fI',*(v for p in face for v in p),color))
print(sum(map(len,parts.values())), 'facets in',len(parts),'rig components')
