"""Search Wikimedia Commons for freely licensed photographs and download previews.
usage: commons_search.py <outdir> <query> [<query> ...]"""
import json
import os
import re
import sys
import urllib.parse
import urllib.request as u

UA = {'User-Agent': 'BlackGate-prototype/1.0 (asset survey)'}
out = sys.argv[1]
os.makedirs(out, exist_ok=True)
seen = set()
index = []
for query in sys.argv[2:]:
    url = ('https://commons.wikimedia.org/w/api.php?action=query&format=json&generator=search&gsrnamespace=6&gsrlimit=40'
           '&gsrsearch=' + urllib.parse.quote(query) + '&prop=imageinfo&iiprop=url|size|extmetadata&iiurlwidth=640')
    data = json.load(u.urlopen(u.Request(url, headers=UA), timeout=40))
    for page in data.get('query', {}).get('pages', {}).values():
        info = page.get('imageinfo', [{}])[0]
        meta = info.get('extmetadata', {})
        lic = meta.get('LicenseShortName', {}).get('value', '')
        title = page.get('title', '')
        if title in seen or not re.search(r'\.(jpe?g|png)$', title, re.I):
            continue
        if not re.search(r'CC0|Public domain|PDM|CC BY', lic, re.I):
            continue
        if info.get('width', 0) < 1400:
            continue
        seen.add(title)
        n = len(index)
        try:
            raw = u.urlopen(u.Request(info['thumburl'], headers=UA), timeout=40).read()
            ext = '.png' if title.lower().endswith('.png') else '.jpg'
            open(os.path.join(out, '%02d%s' % (n, ext)), 'wb').write(raw)
        except Exception as e:  # noqa
            print('skip', title, e)
            continue
        artist = re.sub('<[^>]+>', '', meta.get('Artist', {}).get('value', ''))[:60]
        index.append({'n': n, 'title': title, 'license': lic, 'artist': artist, 'url': info['url'], 'page': info.get('descriptionurl'), 'size': [info.get('width'), info.get('height')]})
        print(n, lic, info.get('width'), 'x', info.get('height'), title[:80])
json.dump(index, open(os.path.join(out, 'index.json'), 'w', encoding='utf-8'), indent=1)
