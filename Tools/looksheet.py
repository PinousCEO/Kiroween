import sys
from PIL import Image
names = sys.argv[2:]
cols = 3 if len(names) > 4 else 2
W, H = (800, 450) if cols == 3 else (1100, 619)
rows = (len(names) + cols - 1) // cols
sheet = Image.new('RGB', (W * cols, H * rows))
for i, f in enumerate(names):
    im = Image.open('QA/Look/%s.png' % f).convert('RGB').resize((W, H))
    sheet.paste(im, ((i % cols) * W, (i // cols) * H))
sheet.save(sys.argv[1], quality=86)
