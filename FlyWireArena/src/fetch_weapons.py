"""Download the Bomb Defusal weapon models from Sketchfab (all CC Attribution) into data/weapons/source.

Usage: fetch_weapons.py data/weapons/source
The Sketchfab API token comes from the SKETCHFAB_TOKEN environment variable or the file ~/.sketchfab-token
(Sketchfab: Settings > Password & API). It is only sent to api.sketchfab.com and never written anywhere.
Afterwards: import_weapons.py data/weapons/source data/weapons/weapons.mesh
"""
import json
import os
import pathlib
import sys
import urllib.request

MODELS = {
    'm4a1': '8cab1cbeb82c4396a154f9fc8771417b',     # Low-Poly M4a1 by TastyTony
    'akm': '849b7cdf8622487485febc40db89e734',      # Low-Poly AKM by TastyTony
    'glock17': 'aeb171380b2b490c80aa04b4ee1a9366',  # Glock-17 by Nikitos (5Nikitos5)
    'usp': 'fea998682de9465087c108ae6bee56fc',      # Low-Poly HK USP by TastyTony
}

target = pathlib.Path(sys.argv[1])
token = os.environ.get('SKETCHFAB_TOKEN') or (pathlib.Path.home() / '.sketchfab-token').read_text().strip()


def get(url, auth=False):
    request = urllib.request.Request(url, headers={'Authorization': 'Token ' + token} if auth else {})
    with urllib.request.urlopen(request, timeout=60) as response:
        return response.read()


target.mkdir(parents=True, exist_ok=True)
credits = []
for name, uid in MODELS.items():
    info = json.loads(get(f'https://api.sketchfab.com/v3/models/{uid}'))
    link = json.loads(get(f'https://api.sketchfab.com/v3/models/{uid}/download', auth=True))
    data = get(link['glb']['url'])
    (target / f'{name}.glb').write_bytes(data)
    credits.append({'file': f'{name}.glb', 'bytes': len(data), 'name': info['name'], 'author': info['user']['displayName'],
                    'username': info['user']['username'], 'license': info['license']['label'], 'url': info['viewerUrl']})
    print(f"{name}: {len(data):,} bytes - {info['name']} by {info['user']['displayName']} ({info['license']['label']})")
(target.parent / 'credits.json').write_text(json.dumps(credits, indent=2), encoding='utf-8')
