"""Download the CC0 source assets used by BLACK GATE into Art/src. Re-runnable: existing files are skipped."""
import concurrent.futures as cf
import json
import os
import sys
import urllib.request as u

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Art', 'src')
UA = {'User-Agent': 'BlackGate-prototype/1.0'}

GRAB3D = {
    'man-base-character': ['rigged'],
    'werewolf': ['rigged'],
    'horror-monster': ['full'],
}
PH_MODELS = ['hanging_industrial_lamp', 'caged_hanging_light', 'industrial_caged_sconce', 'modular_industrial_pipes_01',
             'modular_airduct_rectangular_01', 'metal_office_desk', 'wheelchair_01', 'old_bed_frame', 'power_box_01',
             'security_camera_01', 'large_iron_gate', 'television_02', 'worn_metal_rack', 'metal_stool_03']
PH_TEXTURES = ['damaged_plaster', 'dirty_concrete', 'concrete_floor_damaged_01', 'long_white_tiles', 'worn_tile_floor',
               'worn_mossy_plasterwall', 'metal_plate_02', 'rusty_painted_metal', 'rusty_metal_04', 'rock_boulder_dry',
               'concrete_wall_008']


def get(url):
    return u.urlopen(u.Request(url, headers=UA), timeout=120).read()


def save(url, path):
    if os.path.exists(path) and os.path.getsize(path) > 0:
        return
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = get(url)
    with open(path + '.part', 'wb') as f:
        f.write(data)
    os.replace(path + '.part', path)
    print('ok', os.path.relpath(path, ROOT), len(data), flush=True)


def jobs():
    out = []
    for slug, variants in GRAB3D.items():
        meta = json.loads(get('https://grab3d.com/api/v1/models/%s.json' % slug))
        out.append((meta['origin']['licenseUrl'], os.path.join(ROOT, 'grab3d', slug + '-LICENSE.txt')))
        for v in variants:
            files = meta['rigged']['files'] if v == 'rigged' else meta['files']
            f = next(x for x in files if x['format'] == 'glb' and x['variant'] == 'full')
            out.append((f['url'], os.path.join(ROOT, 'grab3d', f['file'])))
    for name in PH_MODELS:
        meta = json.loads(get('https://api.polyhaven.com/files/' + name))
        g = meta['gltf']['2k']['gltf']
        base = os.path.join(ROOT, 'ph_models', name)
        out.append((g['url'], os.path.join(base, name + '.gltf')))
        for rel, inc in g.get('include', {}).items():
            out.append((inc['url'], os.path.join(base, rel.replace('/', os.sep))))
    for name in PH_TEXTURES:
        meta = json.loads(get('https://api.polyhaven.com/files/' + name))
        for key, suffix in (('Diffuse', 'diff'), ('nor_gl', 'nor'), ('arm', 'arm')):
            if key in meta:
                out.append((meta[key]['2k']['jpg']['url'], os.path.join(ROOT, 'ph_textures', '%s_%s.jpg' % (name, suffix))))
            else:
                print('missing map', name, key, list(meta.keys()))
    return out


if __name__ == '__main__':
    todo = jobs()
    print('files', len(todo), flush=True)
    failed = 0

    def run(job):
        global failed
        try:
            save(*job)
        except Exception as e:  # noqa
            failed += 1
            print('FAIL', job[0], e, flush=True)

    with cf.ThreadPoolExecutor(6) as ex:
        list(ex.map(run, todo))
    print('DONE failed=%d' % failed)
    sys.exit(1 if failed else 0)
