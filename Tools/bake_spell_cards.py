"""Bake illustrated spell fronts with the game's fonts, prices and effect descriptions."""
from pathlib import Path
from math import pi, sin, cos, radians
import random
import re
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "BlackGate/Assets/BlackGate"
OUT = GAME / "Resources/RogueCards"
FONTS = GAME / "Art/UI"
OUT.mkdir(exist_ok=True)
code = (GAME/"Game/RogueGame.cs").read_text(encoding="utf-8-sig")
ids=[name.strip() for name in re.search(r"enum RogueAugment\s*\{([^}]+)\}",code).group(1).split(",")]
cards=re.findall(r'new Card\("([^"]+)","([^"]+)"(?:,SpellKind\.(\w+),(\d+))?\)',code)
palette={
    "Ember":("FIRE",(255,144,70)), "Frost":("FROST",(102,222,244)), "Chain":("STORM",(255,208,84)),
    "Recall":("GRAVITY",(188,148,255)), "Reservoir":("RESTORE",(76,227,196)), "Surge":("POWER",(252,141,177)),
    "Ward":("GUARD",(178,224,132)), "Lance":("HARPOON",(116,245,197)), "Fan":("REPEL",(255,166,75)),
    "Nova":("COLLAPSE",(255,131,192)), "Echo":("SOUL ORDNANCE",(180,155,255)), "Mine":("TRAP",(255,208,98)),
    "Leech":("SIPHON",(254,95,125)), "Aegis":("REFLECT",(144,217,255)), "Glaive":("RETURN",(132,246,214))
}
assert len(cards)==len(ids) and set(palette)==set(ids)
def font(name,px):return ImageFont.truetype(str(FONTS/("Plex"+name+".ttf")),px)
def blend(a,b,t):return tuple(round(a[i]*(1-t)+b[i]*t) for i in range(3))
def path(im,operations,fill,stroke=None,width=1):
    points=[]
    for op,values in operations:
        if op in ("M","L"):
            points.append(values)
        elif op=="C":
            x0,y0=points[-1]
            x1,y1,x2,y2,x3,y3=values
            for i in range(1,25):
                t=i/24; a=1-t
                points.append((a**3*x0+3*a*a*t*x1+3*a*t*t*x2+t**3*x3,a**3*y0+3*a*a*t*y1+3*a*t*t*y2+t**3*y3))
        elif op=="Z":
            points.append(points[0])
    d=ImageDraw.Draw(im)
    if fill: d.polygon(points,fill=fill)
    if stroke: d.line(points,fill=stroke,width=round(width),joint="curve")

def shape(im, coords, fill, stroke=None, width=1):
    ops=[("M",coords[0])]+[("L",pt) for pt in coords[1:]]+[("Z",())]
    path(im,ops,fill,stroke,width)
def star(d,x,y,r,c):
    d.polygon([(x,y-r),(x+r*.22,y-r*.18),(x+r*.7,y),(x+r*.17,y+r*.19),(x,y+r),(x-r*.18,y+r*.19),(x-r*.7,y),(x-r*.19,y-r*.18)],fill=c)
def styled(im,k,accent):
    x,y=256,247; draw=ImageDraw.Draw(im)
    light=blend(accent,(255,251,213),.7); shade=blend(accent,(24,18,41),.51)
    dark=blend(accent,(25,18,44),.74)
    if k==0:
        # A tulip of flame, with separate copper and ivory tongues.
        path(im,[("M",(251,330)),("C",(178,312,177,259,205,215)),("C",(202,247,219,246,225,262)),("C",(234,241,216,217,246,181)),("C",(257,166,257,154,257,142)),("C",(308,190,289,222,300,241)),("C",(315,231,317,210,316,203)),("C",(354,277,315,327,265,330)),("Z",())],accent,light,3)
        path(im,[("M",(258,326)),("C",(223,308,215,287,228,259)),("C",(236,280,246,276,247,258)),("C",(256,229,267,222,273,209)),("C",(288,233,278,256,287,266)),("C",(293,261,298,257,304,248)),("C",(316,284,289,320,258,326)),("Z",())],light)
        path(im,[("M",(248,328)),("C",(246,301,262,292,264,265)),("C",(282,288,276,311,260,328)),("Z",())],shade)
    elif k==1:
        # Faceted spear cluster, fractured into distinct cold planes.
        for tip,base,width in [((155,210),(259,320),24),((346,197),(260,326),25),((276,135),(240,337),38)]:
            ax,ay=tip; bx,by=base; dx,dy=bx-ax,by-ay; l=(dx*dx+dy*dy)**.5
            nx,ny=-dy/l,dx/l; cx,cy=ax+dx*.64,ay+dy*.64
            left=(cx+nx*width,cy+ny*width); right=(cx-nx*width,cy-ny*width)
            shape(im,[tip,left,base,right],accent,light,2)
            shape(im,[tip,left,base],shade); shape(im,[tip,(cx+nx*8,cy+ny*8),base],light)
            draw.line((left,(cx,cy),right),fill=light,width=2)
        for a in [0,pi,pi*1.5]:star(draw,x+cos(a)*78,y+sin(a)*90,9,light)
    elif k==2:
        for sign,oy in [(1,-1),(-1,15)]:
            pts=[(256+sign*(px-256),py+oy) for px,py in [(272,146),(216,252),(252,248),(207,331),(300,224),(264,232),(308,148)]]
            shape(im,pts,shade,light,2)
        pts=[(277,133),(210,248),(247,243),(221,339),(311,214),(268,221),(301,139)]
        shape(im,pts,accent,light,3);shape(im,[(277,133),(210,248),(247,243),(222,334),(263,232),(239,236)],light)
        for a in [0,pi]:star(draw,x+cos(a)*85,y+8,9,light)
    elif k==3:
        # Gravitational lens with three folded luminous spiral arms.
        draw.ellipse((193,184,319,310),fill=(17,11,39),outline=shade,width=3)
        for phase in [0,2*pi/3,4*pi/3]:
            outer=[];inner=[]
            for j in range(76):
                t=j/75;angle=phase+t*4.6;r=111*(1-t)**.89+12;w=sin(pi*t)**.75*16
                outer.append((x+cos(angle)*r,y+sin(angle)*r*.89))
                inner.append((x+cos(angle)*(r-w),y+sin(angle)*(r-w)*.89+3))
            draw.polygon(outer+inner[::-1],fill=accent)
            draw.line(outer,fill=light,width=3)
        draw.ellipse((237,229,275,267),fill=(20,14,38),outline=light,width=2)
    elif k==4:
        shape(im,[(237,154),(276,154),(276,198),(310,244),(318,288),(294,316),(248,331),(203,311),(192,273),(204,242),(237,196)],shade,light,3)
        path(im,[("M",(204,259)),("C",(230,244,246,273,268,253)),("C",(281,243,295,242,308,250)),("L",(312,284)),("L",(288,312)),("L",(249,324)),("L",(208,304)),("Z",())],accent)
        draw.rounded_rectangle((230,153,284,168),4,fill=light)
        draw.rectangle((240,142,275,153),fill=shade,outline=light,width=2)
        draw.arc((204,226,286,308),105,204,fill=light,width=5)
        for bx,by,br in [(230,270,7),(262,279,3),(275,251,5),(249,238,4)]:
            draw.ellipse((bx-br,by-br,bx+br,by+br),outline=light,width=2)
    elif k==5:
        for i in range(4):
            path(im,[("M",(159+i*13,328-i*6)),("C",(209+i*9,310,278,243+i*5,308,190+i*5))],None,light if i==2 else shade,4-i*.5)
        star(draw,281,218,83,shade);star(draw,277,210,83,accent);star(draw,274,208,50,light)
        star(draw,191,209,17,accent);star(draw,318,285,18,light)
    elif k==6:
        outer=[(256,145),(331,180),(317,262),(294,300),(256,331),(220,307),(191,272),(179,183)]
        shape(im,outer,shade,light,4)
        shape(im,[(256,157),(318,186),(305,255),(285,291),(256,314),(256,157)],accent)
        draw.ellipse((219,198,296,275),fill=light)
        draw.ellipse((244,184,305,253),fill=shade)
        star(draw,286,202,12,light)
    elif ids[k]=="Lance":
        shape(im,[(169,329),(252,206),(340,151),(299,232)],accent,light,3)
        shape(im,[(169,329),(340,151),(299,232)],shade)
        draw.line([(165,336),(273,222),(328,165)],fill=light,width=4)
        shape(im,[(179,261),(221,277),(240,317),(224,306),(211,289)],accent,light,2)
        for px,py,r in [(193,231,8),(302,262,12),(192,309,5)]:star(draw,px,py,r,light)
    elif ids[k]=="Fan":
        for dx,dy in [(-88,31),(88,31),(0,0)]:
            tip=(x+dx,147+dy)
            path(im,[("M",(252,330)),("C",(252+dx*.5-23,275,tip[0]-25,tip[1]+53,*tip)),
                     ("C",(tip[0]-8,tip[1]+26,tip[0]+17,tip[1]+26,tip[0]+9,tip[1]+53)),
                     ("C",(tip[0]+35,tip[1]+42,262+dx*.54,273,259,330)),("Z",())],accent,light,2)
            draw.line([(255,318),(tip[0],tip[1]+28)],fill=light,width=3)
        star(draw,256,326,15,light)
    elif ids[k]=="Nova":
        draw.ellipse((163,151,349,337),outline=light,width=3)
        draw.arc((178,166,334,322),23,158,fill=accent,width=7)
        draw.arc((178,166,334,322),203,338,fill=accent,width=7)
        draw.ellipse((152,217,360,271),outline=accent,width=3)
        star(draw,256,242,76,accent);star(draw,256,242,44,light)
        star(draw,192,175,16,light);star(draw,322,310,13,light)
    elif ids[k]=="Echo":
        draw.ellipse((150,211,360,298),outline=accent,width=3)
        for cx,cy,r in [(174,242,19),(331,225,17),(250,259,43)]:
            draw.ellipse((cx-r,cy-r,cx+r,cy+r),fill=shade,outline=light,width=3)
            draw.arc((cx-r+4,cy-r//2,cx+r-4,cy+r//2),10,168,fill=accent,width=4)
            draw.line((cx,cy-r,cx+4,cy-r-9,cx+12,cy-r-13),fill=light,width=3)
            star(draw,cx+12,cy-r-14,r/4,light)
    elif ids[k]=="Mine":
        draw.arc((239,139,273,176),175,368,fill=light,width=5)
        shape(im,[(195,204),(224,175),(287,175),(317,204),(302,209),(289,294),
                  (256,323),(223,294),(209,209)],shade,light,4)
        shape(im,[(222,211),(290,211),(280,283),(256,301),(232,282)],dark,accent,3)
        shape(im,[(255,216),(269,246),(256,283),(242,249)],accent,light,3)
        draw.line([(196,204),(316,204)],fill=light,width=5)
        draw.line([(223,293),(289,293)],fill=accent,width=5)
        for px,py in [(186,253),(325,251)]:star(draw,px,py,12,light)
    elif ids[k]=="Leech":
        path(im,[("M",(303,149)),("C",(278,202,304,222,275,262)),("C",(238,302,186,274,199,231)),
                 ("C",(207,203,257,190,303,149)),("Z",())],accent,light,3)
        path(im,[("M",(295,167)),("C",(260,209,275,231,237,254))],None,light,5)
        for i in range(3):
            path(im,[("M",(273-i*7,278+i*3)),("C",(246,322+i*8,209,277+i*7,178+i*5,341-i*5))],
                 None,light if i==1 else accent,3)
        star(draw,315,247,12,light)
    elif ids[k]=="Glaive":
        path(im,[("M",(313,146)),("C",(154,137,122,306,300,336)),
            ("C",(212,292,223,202,313,146)),("Z",())],accent,light,4)
        path(im,[("M",(309,153)),("C",(212,159,166,275,283,323))],None,light,4)
        path(im,[("M",(171,298)),("C",(95,261,352,139,348,217)),
            ("C",(348,235,334,245,317,258))],None,light,3)
        star(draw,315,259,15,light);star(draw,171,298,8,accent)
    elif ids[k]=="Aegis":
        outer=[(256,141),(324,189),(324,269),(256,337),(188,269),(188,189)]
        inner=[(256,165),(306,199),(305,260),(256,310),(207,261),(206,198)]
        shape(im,outer,accent,light,4);shape(im,inner,dark,light,2)
        shape(im,[(256,165),(306,199),(305,228),(216,269),(207,261),(206,245)],shade)
        for a,b in [((224,256),(282,197)),((246,258),(281,222))]: draw.line([a,b],fill=light,width=5)
        for px,py in [(255,143),(188,189),(323,268),(256,337)]:star(draw,px,py,8,light)
def card(k):
    w,h=512,768; rng=random.Random(200+k); marker,a=palette[ids[k]]; gold=(214,180,119)
    name,description,spell,cost=cards[k]
    yy,xx=np.mgrid[:h,:w];r=np.sqrt(((xx-254)/225)**2+((yy-225)/265)**2)
    vign=(np.maximum(0,1-r)*.32 + np.maximum(0,1-yy/h)*.10)[:,:,None]
    pigment=np.array([24,20,38])+vign*np.array(a)+np.random.default_rng(k+1).normal(0,1.65,(h,w,1))
    im=Image.fromarray(np.clip(pigment,0,255).astype(np.uint8));d=ImageDraw.Draw(im)
    def border(inset,cut,c,width):
        l,t=inset,inset;r,b=w-inset,h-inset
        pts=[(l+cut,t),(r-cut,t),(r,t+cut),(r,b-cut),(r-cut,b),(l+cut,b),(l,b-cut),(l,t+cut)]
        d.line(pts+[pts[0]],fill=c,width=width)
    border(9,26,gold,3);border(16,22,blend(a,gold,.45),1)
    # Fine rays converge behind the central medallion, bounded above the text panel.
    for i in range(42):
        angle=i*2*pi/42;rr=rng.uniform(136,160)
        d.line([(256+cos(angle)*rr,247+sin(angle)*rr*.92),(256+cos(angle)*165,247+sin(angle)*165*.92)],fill=blend(a,(28,24,43),.68),width=1)
    for r in [129,134]:
        d.ellipse((256-r,247-r*.92,256+r,247+r*.92),outline=blend(a,(43,29,50),.46),width=2 if r==129 else 1)
    for j in range(97):
        sx=rng.randint(31,481);sy=rng.randint(75,405)
        if ((sx-256)/115)**2+((sy-247)/110)**2<1:continue
        star(d,sx,sy,rng.choice([2,2,3,4,6]),blend(a,(73,58,83),rng.uniform(.15,.78)))
    styled(im,k,a)
    d.text((256,40),marker,font=font('Mono-SemiBold',22),anchor='mt',fill=blend(a,(255,246,213),.44))
    star(d,132,50,6,gold);star(d,380,50,6,gold)
    # The lower register prints like ivory stock; colour and texture stay independent of room light.
    ramp=np.clip(.32 + .4*(xx/w) - .32*(yy/h),0,1)
    paper=(np.array([222,204,167])+ramp[:,:,None]*np.array([31,28,26])+np.random.default_rng(400+k).normal(0,1.25,(h,w,1))).astype(np.uint8)
    mask=Image.new('L',(w,h));md=ImageDraw.Draw(mask)
    md.polygon([(22,421),(67,411),(136,416),(197,425),(256,441),(315,425),(376,416),(445,411),(490,421),(490,704),(465,726),(46,726),(22,704)],fill=255)
    im.paste(Image.fromarray(paper),mask=mask);d=ImageDraw.Draw(im)
    for points in [[(23,420),(67,409),(136,414),(197,423),(256,439)],[(256,439),(315,423),(376,414),(445,409),(490,420)]]:
        d.line(points,fill=gold,width=4)
    title=font('SansCondensed-SemiBold',57)
    while d.textlength(name,font=title)>433:title=font('SansCondensed-SemiBold',title.size-1)
    d.text((256,466),name,font=title,anchor='mt',fill=(43,32,43))
    for size in range(30,20,-1):
        bodyfont=font('Sans-Medium',size)
        lines=[]
        for word in description.split():
            if not lines or d.textlength(lines[-1]+' '+word,font=bodyfont)>425:lines.append(word)
            else:lines[-1]+=' '+word
        if len(lines)<=3:break
    assert len(lines)<=3,(name,description)
    for n,line in enumerate(lines):
        d.text((256,553+n*36),line,anchor='mt',font=bodyfont,fill=(54,40,50))
    cost=f'{cost} MP' if spell else 'PASSIVE'
    d.line((80,672,193,672),fill=(141,115,80),width=2);d.line((319,672,432,672),fill=(141,115,80),width=2)
    d.text((256,660),cost,font=font('Mono-SemiBold',26),anchor='mt',fill=(68,46,49))
    for x in [37,475]:
        d.line([(x,439),(x,668)],fill=(157,127,92),width=1)
    im.save(OUT/(ids[k]+'.png'),optimize=True)
if __name__=="__main__":
    import argparse
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only",nargs="+",choices=ids,help="Regenerate only these card faces.")
    selected=parser.parse_args().only
    if selected:
        for name in selected:card(ids.index(name))
        raise SystemExit(0)
for k in range(len(cards)):card(k)
for mode,phrase in [('Hands','POINT OR LOOK AT A CARD, THEN PINCH'),('Desktop','CLICK A SPELL   /   1   2   3')]:
    im=Image.new('RGB',(768,78),(33,24,47));d=ImageDraw.Draw(im)
    d.rounded_rectangle((4,4,763,73),21,outline=(211,176,121),width=3)
    d.text((384,38),phrase,anchor='mm',font=font('Mono-SemiBold',26),fill=(249,226,188))
    im.save(OUT/(mode+'.png'),optimize=True)

for n,numeral in enumerate(("I","II","III"),1):
    im=Image.new("RGB",(192,52),(46,31,47));d=ImageDraw.Draw(im)
    d.rectangle((1,1,190,50),outline=(230,189,114),width=3)
    d.text((96,25),"RANK "+numeral,anchor="mm",font=font("Mono-SemiBold",29),fill=(255,236,193))
    im.save(OUT/("Rank"+str(n)+".png"),optimize=True)
