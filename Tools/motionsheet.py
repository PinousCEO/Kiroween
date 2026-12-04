"""python Tools/motionsheet.py <strip> [cols] [first] [count] -> QA/_m_<strip>.jpg : consecutive frames of one staging."""
import sys, glob
from PIL import Image, ImageDraw

name = sys.argv[1]
cols = int(sys.argv[2]) if len(sys.argv) > 2 else 6
first = int(sys.argv[3]) if len(sys.argv) > 3 else 0
count = int(sys.argv[4]) if len(sys.argv) > 4 else 999
crop = sys.argv[5] if len(sys.argv) > 5 else ''
files = sorted(glob.glob('QA/Motion/%s-[0-9][0-9].png' % name))[first:first + count]
W = 2400 // cols
H = W * 9 // 16
rows = (len(files) + cols - 1) // cols
sheet = Image.new('RGB', (W * cols, H * rows))
d = ImageDraw.Draw(sheet)
for i, f in enumerate(files):
    im = Image.open(f).convert('RGB')
    if crop:
        x0, y0, x1, y1 = [float(v) for v in crop.split(',')]
        im = im.crop((int(x0 * im.width), int(y0 * im.height), int(x1 * im.width), int(y1 * im.height)))
    im = im.resize((W, H))
    sheet.paste(im, ((i % cols) * W, (i // cols) * H))
    d.text(((i % cols) * W + 6, (i // cols) * H + 4), f[-6:-4], fill=(255, 255, 0))
sheet.save('QA/_m_%s.jpg' % name, quality=85)
print(len(files), 'frames')
