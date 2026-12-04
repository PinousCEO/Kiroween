import urllib.request as u, json, re, sys, os
p='Tools/grab3d.json'
if not os.path.exists(p):
    r = u.urlopen(u.Request('https://grab3d.com/api/v1/models.json', headers={'User-Agent': 'asset-survey/1.0'}), timeout=60).read()
    open(p,'wb').write(r)
d=json.load(open(p,encoding='utf-8'))
models=d['models'] if isinstance(d,dict) and 'models' in d else d
print(type(d), len(models), list(d.keys())[:10] if isinstance(d,dict) else '')
import collections
c=collections.Counter(m.get('category') for m in models); print(c)
keys=sys.argv[1:]
for m in models:
    text=(m['slug']+' '+' '.join(m.get('tags',[]))+' '+m.get('summary','')).lower()
    if any(k in text for k in keys):
        sp=m.get('specs',{})
        print(m['slug'],'|',m.get('category'),'|',m.get('tier'),'|',m.get('style'),'|',sp.get('triangles'),sp.get('texturePx'),sp.get('dimensionsMeters'),'|',m.get('summary','')[:150])
