import json
d=json.load(open('Tools/grab3d.json',encoding='utf-8'))
ms=d['models']
print('--- characters/creatures')
for m in ms:
    if m.get('category') in('characters','creatures'):
        sp=m.get('specs',{})
        print(m['slug'],'|',m.get('style'),'|',sp.get('triangles'),sp.get('texturePx'),'|',m.get('summary','')[:110])
print('--- realistic non-creature')
import collections
print(collections.Counter((m.get('style'),m.get('tier')) for m in ms))
for m in ms:
    t=(m['slug']+' '+' '.join(m.get('tags',[]))).lower()
    if m.get('style')=='realistic' and m.get('category') not in('food','vehicles','animals','sports','music','nature'):
        print(m['slug'],'|',m.get('category'),'|',m.get('specs',{}).get('triangles'),'|',m.get('summary','')[:90])
print('--- statue')
for m in ms:
    t=(m['slug']+' '+' '.join(m.get('tags',[]))+m.get('summary','')).lower()
    if any(k in t for k in['statue','sculpture','bust ','angel','effigy','idol']):
        print(m['slug'],'|',m.get('category'),m.get('style'),'|',m.get('specs',{}).get('triangles'),'|',m.get('summary','')[:100])
m=[x for x in ms if x['slug']=='horror-monster'][0]
print(json.dumps(m,indent=1)[:5000])
