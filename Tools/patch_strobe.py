G = 'BlackGate/Assets/BlackGate/'
p = G + 'World/Figures.cs'
s = open(p, encoding='utf-8').read()
pairs = [
    ("k.hips = new Vector3(0.07f, floor + 0.86f, 1.58f); k.up = new Vector3(0, 0.84f, -0.54f); k.curl = 20;",
     "k.hips = new Vector3(0.07f, floor + 0.74f, 1.62f); k.up = new Vector3(0, 0.8f, -0.6f); k.curl = 24;"),
    ("k.hips = new Vector3(-0.06f, floor + 0.8f, 1.1f); k.up = new Vector3(0, 0.7f, -0.71f); k.curl = 22;",
     "k.hips = new Vector3(-0.06f, floor + 0.66f, 1.14f); k.up = new Vector3(0, 0.66f, -0.75f); k.curl = 26;"),
]
for a, b in pairs:
    assert a in s, a[:60]
    s = s.replace(a, b, 1)
open(p, 'w', encoding='utf-8').write(s)
print('strobe ok')
