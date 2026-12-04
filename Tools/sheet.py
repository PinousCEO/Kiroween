from PIL import Image
import glob,os,sys
fs=sorted(glob.glob(sys.argv[1]))
W=int(sys.argv[3]) if len(sys.argv)>3 else 400
cols=4
rows=(len(fs)+cols-1)//cols
sheet=Image.new('RGB',(W*cols,W*rows))
for i,f in enumerate(fs):
    im=Image.open(f).convert('RGB'); im.thumbnail((W,W)); sheet.paste(im,((i%cols)*W,(i//cols)*W))
    print(i,os.path.basename(f))
sheet.save(sys.argv[2],quality=88)
