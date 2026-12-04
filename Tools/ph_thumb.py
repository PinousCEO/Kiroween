import urllib.request as u, sys, concurrent.futures as cf
def f(n):
    try:
        d=u.urlopen(u.Request('https://cdn.polyhaven.com/asset_img/thumbs/%s.png?width=400&height=400'%n,headers={'User-Agent':'BlackGate-prototype/1.0'}),timeout=40).read()
        open('Tools/ph/%s.png'%n,'wb').write(d)
    except Exception as e: print(n,e)
with cf.ThreadPoolExecutor(8) as e: list(e.map(f,sys.argv[1:]))
