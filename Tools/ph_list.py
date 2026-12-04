import urllib.request as u, json, sys
def get(url): return json.load(u.urlopen(u.Request(url,headers={'User-Agent':'BlackGate-prototype/1.0'}),timeout=40))
for t in ['models','textures']:
    d=get('https://api.polyhaven.com/assets?t='+t)
    json.dump(d,open('Tools/ph_'+t+'.json','w'))
    print(t,len(d))
m=json.load(open('Tools/ph_models.json'))
for k,v in sorted(m.items()):
    print(k,'|',','.join(v.get('categories',[])[:4]),'|',','.join(v.get('tags',[])[:6]))
