"""python grid.py <prefix> [step]  -> draws a labelled world-space grid over the bl_ortho renders."""
import sys

from PIL import Image, ImageDraw

prefix = sys.argv[1]
step = float(sys.argv[2]) if len(sys.argv) > 2 else 0.25
lines = open(prefix + '.txt').read().split('\n')
center = list(map(float, lines[0].split()[1:]))
res = int(lines[2].split()[1])
for line in lines[3:]:
    if not line.strip():
        continue
    t = line.split()
    name = t[0]
    o = (float(t[2]), float(t[3])); ax = {'x': (float(t[5]), float(t[6])), 'y': (float(t[8]), float(t[9])), 'z': (float(t[11]), float(t[12]))}
    im = Image.open('%s_%s.png' % (prefix, name)).convert('RGB')
    d = ImageDraw.Draw(im)

    def px(world):
        u = o[0] + sum((world[i] - center[i]) * ax['xyz'[i]][0] for i in range(3))
        v = o[1] + sum((world[i] - center[i]) * ax['xyz'[i]][1] for i in range(3))
        return u * res, (1 - v) * res

    for axis in range(3):
        a = 'xyz'[axis]
        if abs(ax[a][0]) + abs(ax[a][1]) < 1e-4:
            continue  # axis points at the camera
        other = [i for i in range(3) if i != axis and abs(ax['xyz'[i]][0]) + abs(ax['xyz'[i]][1]) > 1e-4][0]
        k = -40
        while k <= 40:
            val = k * step
            p = list(center); q = list(center)
            p[axis] = val; q[axis] = val
            p[other] = center[other] - 50; q[other] = center[other] + 50
            a0 = px(p); a1 = px(q)
            if -5 < min(a0[0], a1[0]) < res + 5 or -5 < min(a0[1], a1[1]) < res + 5:
                major = abs(val - round(val)) < 1e-6
                d.line([a0, a1], fill=(255, 90, 60) if major else (70, 150, 255), width=1)
                lx = min(max(a0[0], 2), res - 60) if abs(a0[0] - a1[0]) < 2 else 2
                ly = min(max(a0[1], 2), res - 14) if abs(a0[1] - a1[1]) < 2 else 2
                if abs(a0[0] - a1[0]) < 2:
                    d.text((a0[0] + 2, 2), '%s=%.2f' % (a, val), fill=(255, 255, 0))
                else:
                    d.text((2, a0[1] + 1), '%s=%.2f' % (a, val), fill=(255, 255, 0))
            k += 1
    im.save('%s_%s_grid.jpg' % (prefix, name), quality=90)
