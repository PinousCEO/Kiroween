import urllib.request as u, json, re, sys
def get(url, raw=False):
    r = u.urlopen(u.Request(url, headers={'User-Agent': 'asset-survey/1.0'}), timeout=25).read()
    return r if raw else r.decode('utf-8', 'replace')
for path in ['/api/v1/models.json', '/api/v1/index.json', '/api/v1/', '/developers/']:
    try:
        s = get('https://grab3d.com' + path)
        print(path, len(s), s[:300].replace('\n', ' '))
        if path.endswith('models.json') or path.endswith('index.json'):
            open('Tools/grab3d.json', 'w', encoding='utf-8').write(s)
            break
    except Exception as e:
        print(path, 'ERR', e)
