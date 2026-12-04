import os
import urllib.request as u

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'BlackGate', 'Assets', 'BlackGate', 'Art', 'UI')
os.makedirs(OUT, exist_ok=True)
BASE = 'https://github.com/google/fonts/raw/main/ofl/'
FILES = {
    'PlexMono-Regular.ttf': ['ibmplexmono/IBMPlexMono-Regular.ttf'],
    'PlexMono-Medium.ttf': ['ibmplexmono/IBMPlexMono-Medium.ttf'],
    'PlexMono-SemiBold.ttf': ['ibmplexmono/IBMPlexMono-SemiBold.ttf'],
    'PlexSans-Regular.ttf': ['ibmplexsans/IBMPlexSans-Regular.ttf', 'ibmplexsanscondensed/IBMPlexSansCondensed-Regular.ttf'],
    'PlexSans-Medium.ttf': ['ibmplexsans/IBMPlexSans-Medium.ttf', 'ibmplexsanscondensed/IBMPlexSansCondensed-Medium.ttf'],
    'PlexSansCondensed-SemiBold.ttf': ['ibmplexsanscondensed/IBMPlexSansCondensed-SemiBold.ttf'],
    'OFL-PlexMono.txt': ['ibmplexmono/OFL.txt'],
    'OFL-PlexSans.txt': ['ibmplexsanscondensed/OFL.txt'],
}
for name, candidates in FILES.items():
    for c in candidates:
        try:
            data = u.urlopen(u.Request(BASE + c, headers={'User-Agent': 'BlackGate-prototype/1.0'}), timeout=60).read()
            open(os.path.join(OUT, name), 'wb').write(data)
            print('ok', name, len(data), c)
            break
        except Exception as e:
            print('miss', c, e)
