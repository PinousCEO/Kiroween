import sys, glob
from PIL import Image, ImageDraw
kind = sys.argv[1]
files = sorted(glob.glob('QA/Look/cal-%s-*.png' % kind), key=lambda f: float(f.split('-')[-1][:-4]))
cols = int(sys.argv[2]) if len(sys.argv) > 2 else 4; W = 2400 // cols; H = W * 9 // 16
rows = (len(files) + cols - 1) // cols
sheet = Image.new('RGB', (W * cols, H * rows)); d = ImageDraw.Draw(sheet)
for i, f in enumerate(files):
    sheet.paste(Image.open(f).convert('RGB').resize((W, H)), ((i % cols) * W, (i // cols) * H))
    d.text(((i % cols) * W + 6, (i // cols) * H + 4), f.split('-')[-1][:-4], fill=(255, 255, 0))
sheet.save('QA/_cal_%s.jpg' % kind, quality=88)
