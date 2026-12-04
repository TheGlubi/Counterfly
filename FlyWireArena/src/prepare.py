"""Build the full signed-source CSR from pinned FAFB v783 Codex tables. Python 3.10+, stdlib."""
import argparse
import csv
import gzip
import hashlib
import json
import sys
import urllib.request
import shutil
import struct
from array import array
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
BASE = 'https://storage.googleapis.com/flywire-data/codex/data/fafb/783/'
PRODUCTS = {
    'neurons': ('1733428446832038', '6a6b3759e635f0f35a677d169052362131ec61d95f55919298b55c43fce4e719'),
    'classification': ('1771945205700934', 'e946b552f4056dfc977707be0674609832c3f64332a22d69dc0d9615e7aae663'),
    'connections_no_threshold': ('1733428417714928', 'e40e028b47f9bfc9b6b5a8da534be307eaded1f716b9a39e2c4a586c9f7fc67e'),
}
CHANNELS = ['odor_left', 'odor_right', 'proximity_left', 'proximity_right', 'touch', 'nociceptive_proxy']

def digest(path):
    h = hashlib.sha256()
    with path.open('rb') as f:
        for block in iter(lambda: f.read(4 << 20), b''):
            h.update(block)
    return h.hexdigest()

def source_files(folder, download):
    files, records = {}, []
    for name, (generation, expected) in PRODUCTS.items():
        path = folder / (name + '.csv.gz')
        url = BASE + path.name + '?generation=' + generation
        if not path.exists() and download:
            folder.mkdir(exist_ok=True, parents=True)
            part = path.with_suffix('.partial')
            with urllib.request.urlopen(url, timeout=180) as response, part.open('wb') as out:
                shutil.copyfileobj(response, out)
            if digest(part) != expected:
                raise ValueError('Download hash differs for ' + name)
            part.replace(path)
        if not path.exists() or digest(path) != expected:
            raise ValueError('Missing or incorrect pinned file: ' + str(path))
        files[name] = path
        records.append(dict(product=name, url=url, generation=generation, sha256=expected, bytes=path.stat().st_size))
    return files, records

def table(path):
    with gzip.open(path, 'rt', newline='', encoding='utf8') as stream:
        yield from csv.DictReader(stream)

def write_array(f, code, values):
    data = array(code, values)
    if sys.byteorder != 'little':
        data.byteswap()
    data.tofile(f)

def build(folder, download):
    files, records = source_files(folder, download)
    data = ROOT / 'data'
    neurons = list(table(files['neurons']))
    ids = [r['root_id'] for r in neurons]
    indices = {uid:i for i,uid in enumerate(ids)}
    assert len(indices) == len(ids) == 139255 and all(str(int(x)) == x for x in ids)
    classes = {r['root_id']:r for r in table(files['classification'])}
    if classes.keys() - indices.keys():
        raise ValueError('Annotation IDs outside the pinned neuron roster')
    sign = [1 if r['nt_type'] in ('ACH','DA','SER','OCT') else -1 if r['nt_type'] in ('GABA','GLUT') else 0 for r in neurons]
    adj = [array('Q') for _ in ids]
    anatomy = rows = differing_nt = 0
    by_nt = Counter()
    with gzip.open(files['connections_no_threshold'], 'rt', newline='') as f:
        reader = csv.reader(f)
        assert next(reader) == ['pre_root_id','post_root_id','neuropil','syn_count','nt_type']
        for pre,post,region,count,nt in reader:
            a,b,w = indices[pre], indices[post], int(count)
            if not 0 < w < 2**32:
                raise ValueError('Invalid synapse count')
            if nt not in ('ACH','GABA','GLUT','DA','SER','OCT'):
                raise ValueError('Unrecognized regional transmitter '+nt)
            adj[a].append((b << 33) | (w << 1) | int(nt in ('GABA','GLUT')))
            anatomy += w
            rows += 1
            by_nt[nt] += 1
            differing_nt += (nt != neurons[a]['nt_type'])
    offsets, posts, counts = array('i',[0]), array('i'), array('i')
    signed = array('i')
    seen = bytearray(len(ids))
    for a,row in enumerate(adj):
        last = -1
        for item in sorted(row):
            b, w = item >> 33, (item >> 1) & 0xffffffff
            effective = -w if item & 1 else w
            if b == last:
                counts[-1] += w
                signed[-1] += effective
            else:
                posts.append(b)
                counts.append(w)
                signed.append(effective)
                seen[b] = seen[a] = 1
                last = b
        offsets.append(len(posts))
        adj[a] = None
    assert anatomy == sum(counts)
    # Sample reproducibly across each annotation class; favor no particular arena behavior.
    pools = []
    mech = []
    for channel in CHANNELS:
        cls = 'olfactory' if 'odor' in channel else 'visual' if 'proximity' in channel else 'mechanosensory'
        side = channel.split('_')[-1] if cls != 'mechanosensory' else None
        eligible = sorted(i for i,uid in enumerate(ids) if classes.get(uid,{}).get('super_class')=='sensory'
                          and classes[uid]['class']==cls and (side is None or classes[uid]['side']==side)
                          and sign[i]==1 and neurons[i]['nt_type']=='ACH' and offsets[i+1]>offsets[i])
        if cls=='mechanosensory':
            eligible=eligible[::2] if channel=='touch' else eligible[1::2]
        pools.append([eligible[k*len(eligible)//64] for k in range(64)])
    used = set().union(*pools)
    reads = []
    mapping = []
    for channel,srcs in zip(CHANNELS,pools):
        strengths=Counter()
        for i in srcs:
            for k in range(offsets[i],offsets[i+1]):
                strengths[posts[k]] += signed[k]
        selected=[i for i,w in sorted(strengths.items(),key=lambda p:(-p[1],p[0])) if i not in used and w>0][:16]
        assert len(selected)==16
        used.update(selected)
        reads.append(selected)
        for role,group in [('drive',srcs),('readout',selected)]:
            for i in group:
                r=classes.get(ids[i],{})
                mapping.append([channel,role,ids[i],r.get('super_class',''),r.get('class',''),r.get('side',''),
                                neurons[i]['nt_type'], strengths[i] if role=='readout' else ''])
    with (data/'mappings.csv').open('w',newline='') as f:
        writer=csv.writer(f)
        writer.writerow(['channel','role','root_id','super_class','class','side','nt_type','signed_synapse_sum_from_channel'])
        writer.writerows(mapping)
    graph=data/'graph.bin'
    part=graph.with_suffix('.tmp')
    with part.open('wb') as f:
        f.write(b'FWA783A2'+struct.pack('<iiq',len(ids),len(posts),anatomy))
        write_array(f,'Q',map(int,ids))
        write_array(f,'b',sign)
        for arr in (offsets,posts,counts,signed):
            write_array(f,'i',arr)
        for group in pools+reads:
            write_array(f,'i',group)
    part.replace(graph)
    manifest=dict(dataset='FlyWire FAFB adult female brain',release=783,source_files=records,
                  data_license='CC BY-NC 4.0', terms='https://flywire.ai/guidelines',
                  citations=['https://doi.org/10.1038/s41586-024-07558-y','https://doi.org/10.1038/s41586-024-07686-5'],
                  neurons=len(ids),directed_pairs=len(posts),anatomical_synapses=anatomy,regional_rows=rows,
                  isolates=seen.count(0),omitted_neurons=0,missing_classification=len(indices.keys()-classes.keys()),
                  nt_neuron_counts=dict(Counter(r['nt_type'] or 'unknown' for r in neurons)),
                  edge_row_nt_counts=dict(by_nt),edge_rows_with_nt_different_from_neuron=differing_nt,
                  preprocessing='Keep every neuron and positive count from the unthresholded Buhmann product. Sum over neuropils per ordered pre/post pair, including self-loops. Weight basis is a separate sum of row counts signed using regional nt_type: GABA/GLUT negative, all other known classes positive. Every row has a transmitter assignment. Neuron nt_type is used only for input selection.',
                  graph_sha256=digest(graph),mapping_sha256=digest(data/'mappings.csv'))
    (data/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
    print(json.dumps(manifest,indent=2))

if __name__=='__main__':
    p=argparse.ArgumentParser()
    p.add_argument('--source',type=Path,default=ROOT/'data/source')
    p.add_argument('--download',action='store_true')
    args=p.parse_args()
    build(args.source,args.download)
