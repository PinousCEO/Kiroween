import json, urllib.request as u, sys, concurrent.futures as cf
d=json.load(open('Tools/grab3d.json',encoding='utf-8'))
ms={m['slug']:m for m in d['models']}
names=sys.argv[1:]
def fetch(n):
    m=ms[n]
    url=m['media']['thumbnail']
    try:
        data=u.urlopen(u.Request(url,headers={'User-Agent':'asset-survey/1.0'}),timeout=40).read()
        open('Tools/thumbs/'+n+'.webp','wb').write(data)
    except Exception as e: print(n,'ERR',e)
with cf.ThreadPoolExecutor(6) as e: list(e.map(fetch,names))
for n in names[:6]:
    m=ms[n]
    print(n, m['specs'].get('movingParts'), [(f['format'],f['variant'],f['file'],f['bytes']) for f in m['files']])
    print('   ', {k:v for k,v in m.items() if k not in('files','media','name','specs','origin','summary','tags')})
