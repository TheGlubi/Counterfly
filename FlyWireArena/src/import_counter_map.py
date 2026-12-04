"""Convert the supplied GoldSrc v30 BSP brush world to the arena's static mesh and collision format."""
import argparse, collections, hashlib, heapq, json, math, pathlib, re, struct
from functools import lru_cache

def convert(source, out):
    data=source.read_bytes()
    if struct.unpack_from('<i',data)[0]!=30: raise ValueError('Expected GoldSrc BSP 30')
    lumps=[data[offset:offset+size] for offset,size in struct.iter_unpack('<ii',data[4:124])]
    def rows(n,fmt): return list(struct.iter_unpack('<'+fmt,lumps[n]))
    entities=[dict(re.findall(r'"([^"]*)"\s*"([^"]*)"',s)) for s in re.findall(r'{([^}]*)}',lumps[0].decode('latin1'))]
    scale=26.
    planes=rows(1,'4fi'); verts=rows(3,'3f'); nodes=rows(5,'i2h6h2H');leaves=rows(10,'ii6h2H4B')
    edges=rows(12,'2H');surfs=rows(13,'i'); faces=rows(7,'HHiHH4Bi'); texinfos=rows(6,'8fii');models=rows(14,'9f7i')
    blockers=[models[0][9]]+[models[int(e['model'][1:])][9] for e in entities if e.get('classname')=='func_wall']
    def solid(x,y,z):
        for root in blockers:
            n=root
            while n>=0:
                plane,front,back=nodes[n][:3];a,b,c,d,_=planes[plane];n=front if a*x+b*y+c*z>=d else back
            if leaves[-n-1][0] in (-2,-6):return True
        return False
    textures=[];raw=lumps[2]
    for (off,) in struct.iter_unpack('<i',raw[4:4+4*struct.unpack_from('<i',raw)[0]]):
        if off<0: textures.append(('missing',1,1,b'\0',bytes([170,155,133])*256));continue
        name,w,h,o,*_=struct.unpack_from('<16s6I',raw,off);name=name.split(b'\0')[0].decode('latin1').lower()
        if o and w*h:
            palette=off+o+w*h*85//64+2;textures.append((name,w,h,raw[off+o:off+o+w*h],raw[palette:palette+768]))
        else:textures.append((name,1,1,b'\0',bytes([173,153,123])*256))
    faces_used=set();hidden_faces=set()
    def invisible(e):
        # The original game never draws these: texture/colour render modes at zero amount (invisible walls)
        # and additive effects such as light shafts. They keep their collision; only the art is left out.
        mode,amount=e.get('rendermode','0'),e.get('renderamt','255')
        return (mode in ('1','2') and amount=='0') or mode=='5'
    for e in [None]+[e for e in entities if e.get('classname') in ('func_wall','func_illusionary')]:
        model=models[0] if e is None else models[int(e['model'][1:])]
        span=range(model[-2],model[-2]+model[-1]);faces_used.update(span)
        if e is not None and invisible(e):hidden_faces.update(span)
    hidden=len(textures);textures.append(('\0hidden',1,1,b'\0',bytes(768)))
    triangles=[];materials=[];walk=collections.defaultdict(set);step=36
    for fi in sorted(faces_used):
        plane,side,start,n,ti,style,_,_,_,light=faces[fi];info=texinfos[ti];name,w,h,pix,pal=textures[info[8]]
        if name.startswith(('sky','clip','null','trigger','origin','hint','skip')):continue
        surf=[surfs[k][0] for k in range(start,start+n)];points=[verts[edges[abs(edge)][int(edge<0)]] for edge in surf]
        if len(points)<3:continue
        svec,tvec=info[:4],info[4:8]
        def uv(p,v):return sum(a*b for a,b in zip(v[:3],p))+v[3]
        min_s=math.floor(min(uv(p,svec) for p in points)/16);min_t=math.floor(min(uv(p,tvec) for p in points)/16)
        lw=math.ceil(max(uv(p,svec) for p in points)/16)-min_s+1
        lh=math.ceil(max(uv(p,tvec) for p in points)/16)-min_t+1
        normal=[a*(-1 if side else 1) for a in planes[plane][:3]]
        def style_at(p):
            u,v=uv(p,svec),uv(p,tvec);i=pix[(int(v)%h)*w+int(u)%w]*3
            if len(pal)<i+3:return (158,145,122)
            li=light+3*(max(0,min(lh-1,round(v/16)-min_t))*lw+max(0,min(lw-1,round(u/16)-min_s)))
            return tuple(min(255,int(pal[i+k]*(.38+.78*(lumps[8][li+k]/220.)**.6 if light>=0 and li+2<len(lumps[8]) else .88))) for k in range(3))
        for j in range(1,n-1):
            a,b,c=points[0],points[j],points[j+1]
            if normal[2]>.57:
                det=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1])
                if abs(det)>.01:
                    for ix in range(math.ceil(min(a[0],b[0],c[0])/step),math.floor(max(a[0],b[0],c[0])/step)+1):
                        for iy in range(math.ceil(min(a[1],b[1],c[1])/step),math.floor(max(a[1],b[1],c[1])/step)+1):
                            x,y=ix*step,iy*step;u=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/det;v=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/det
                            if u>=-.001 and v>=-.001 and u+v<=1.001:walk[ix,iy].add(round(u*a[2]+v*b[2]+(1-u-v)*c[2],1))
            # Subdivide on the original plane, retaining material and baked-light samples.
            stack=[(a,b,c,0)]
            while stack:
                aa,bb,cc,depth=stack.pop();ab=math.dist(aa,bb);bc=math.dist(bb,cc);ca=math.dist(cc,aa)
                if max(ab,bc,ca)>160 and depth<5:
                    if bc>=ab and bc>=ca:aa,bb,cc=bb,cc,aa
                    elif ca>=ab:aa,bb,cc=cc,aa,bb
                    m=tuple((x+y)/2 for x,y in zip(aa,bb));stack.extend([(aa,m,cc,depth+1),(m,bb,cc,depth+1)]);continue
                mid=tuple((x+y+z)/3 for x,y,z in zip(aa,bb,cc));color=style_at(mid)
                triangles.append((*[x/scale for p in (aa,bb,cc) for x in p],(color[0]<<16)|(color[1]<<8)|color[2]))
                if name.startswith('{') and color[2]>1.7*max(5,color[0],color[1]):triangles[-1]=(*triangles[-1][:9],0x7d8378)
                coords=[]
                for vertex in (aa,bb,cc):
                    u,v=uv(vertex,svec),uv(vertex,tvec)
                    lx=max(0,min(lw-1,round(u/16)-min_s));ly=max(0,min(lh-1,round(v/16)-min_t));li=light+3*(ly*lw+lx)
                    shade=tuple(min(255,round(255*(.38+.78*(lumps[8][li+k]/220.)**.6))) if light>=0 and li+2<len(lumps[8]) else 230 for k in range(3))
                    coords.extend((u/w,v/h,0xff000000|(shade[0]<<16)|(shade[1]<<8)|shade[2]))
                materials.append((hidden if fi in hidden_faces else info[8],*coords))
    positions=[];bins=collections.defaultdict(list)
    for (ix,iy),heights in walk.items():
        for z in sorted(heights):
            x,y=ix*step,iy*step
            if any(solid(x+dx,y+dy,z+h) for dx,dy in ((0,0),(15,0),(-15,0),(0,15),(0,-15)) for h in (15,47)):continue
            bins[ix,iy].append(len(positions));positions.append((x,y,z))
    def entity_region(e):
        m=models[int(e['model'][1:])];x,y,z,X,Y,Z=m[:6]
        return dict(X=(x+X)/2/scale,Y=(y+Y)/2/scale,Z=(z+Z)/2/scale,Radius=min(X-x,Y-y)/2/scale,HalfX=(X-x)/2/scale,HalfY=(Y-y)/2/scale,Low=z/scale,High=Z/scale)
    goals=[entity_region(e) for e in entities if e.get('classname')=='func_bomb_target']
    buys=[entity_region(e) for e in sorted((e for e in entities if e.get('classname')=='func_buyzone'),key=lambda e:e['team'])]
    def spawns(kind):
        result=[]
        for e in entities:
            if e.get('classname')!=kind:continue
            x,y,z=map(float,e['origin'].split())
            if any(math.hypot(x/scale-p['X'],y/scale-p['Y'])<1.72 for p in result):continue
            result.append(dict(X=x/scale,Y=y/scale,Z=z/scale,Radius=0))
            if len(result)==5:break
        return result
    attackers,defenders=spawns('info_player_deathmatch'),spawns('info_player_start')
    adj=[[] for _ in positions]
    for (ix,iy),local in bins.items():
        for i in local:
            x,y,z=positions[i]
            for offset in [(1,0),(0,1),(1,1),(1,-1)]:
                for j in bins.get((ix+offset[0],iy+offset[1]),[]):
                    X,Y,Z=positions[j]
                    if abs(z-Z)>36 or any(solid((x+X)/2+dx,(y+Y)/2+dy,(z+Z)/2+h) for dx,dy in ((0,0),(12,0),(-12,0),(0,12),(0,-12)) for h in (18,45)):continue
                    cost=math.dist(positions[i],positions[j]);adj[i].append((j,cost));adj[j].append((i,cost))
    nexts=[]
    for g in goals:
        dst=min(range(len(positions)),key=lambda i:math.dist(positions[i],tuple(g[k]*scale for k in 'XYZ')))
        dist=[float('inf')]*len(adj);nn=[-1]*len(adj);nn[dst]=dst;dist[dst]=0;queue=[(0,dst)]
        while queue:
            val,i=heapq.heappop(queue)
            if val!=dist[i]:continue
            for j,cost in adj[i]:
                d=val+cost
                if d<dist[j]:dist[j]=d;nn[j]=i;heapq.heappush(queue,(d,j))
        nexts.append(nn)
    out.mkdir(exist_ok=True,parents=True)
    with (out/'de_dust2_cs2.arena').open('wb') as f:
        def block(fmt,values):
            f.write(struct.pack('<i',len(values)));pack=struct.Struct('<'+fmt).pack
            for row in values:f.write(pack(*row))
        f.write(b'CFA1');block('4f',[(a,b,c,d/scale) for a,b,c,d,_ in planes]);block('3i',[n[:3] for n in nodes]);block('i',[(l[0],) for l in leaves]);block('i',[(n,) for n in blockers])
        block('9fI',triangles);block('3f2i',[(*(x/scale for x in p),nexts[0][i],nexts[1][i]) for i,p in enumerate(positions)])
    with (out/'de_dust2_cs2.materials').open('wb') as f:
        f.write(b'CFM1');f.write(struct.pack('<i',len(textures)))
        for name,w,h,pixels,pal in textures:
            f.write(struct.pack('<iii',w,h,2 if name=='\0hidden' else int(name.startswith('{'))));f.write(pixels);f.write(pal[:768].ljust(768,b'\0'))
        f.write(struct.pack('<i',len(materials)));pk=struct.Struct('<i2fI2fI2fI').pack
        for row in materials:f.write(pk(*row))
    metadata=dict(Schema='counterfly-map-1',Name='Dust II · CS2 edition',Geometry='Dust2',FlightCeiling=64,AttackerSpawns=attackers,DefenderSpawns=defenders,BuyRegions=buys,ObjectiveRegions=goals,SourceSHA256=hashlib.sha256(data).hexdigest(),AssetSHA256=hashlib.sha256((out/'de_dust2_cs2.arena').read_bytes()).hexdigest())
    (out/'counterfly.json').write_text(json.dumps(metadata,indent=2),encoding='utf-8')
    print(len(triangles),'triangles;',len(positions),'surface samples;',len(attackers),len(defenders),'spawns')
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('source',type=pathlib.Path);parser.add_argument('destination',type=pathlib.Path);a=parser.parse_args();convert(a.source,a.destination)
