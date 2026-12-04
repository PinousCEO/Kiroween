import sys
from PIL import Image
out = sys.argv[1]; names = sys.argv[2:]
cols = 2; W, H = 1000, 562
rows = (len(names) + cols - 1) // cols
sheet = Image.new('RGB', (W * cols, H * rows))
for i, f in enumerate(names):
    im = Image.open('QA/Play/%s.png' % f).convert('RGB').resize((W, H))
    sheet.paste(im, ((i % cols) * W, (i // cols) * H))
sheet.save(out, quality=88)
