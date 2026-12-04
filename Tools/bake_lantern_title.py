"""Extract the animated surfaces from chosen concept 05. Requires Pillow, numpy and OpenCV."""
from pathlib import Path
import re
import uuid

import cv2 as cv
import numpy as np
from PIL import Image


cv.setNumThreads(1)
cv.setRNGSeed(5)
ROOT = Path(__file__).resolve().parents[1]
RESOURCE = ROOT / 'BlackGate/Assets/BlackGate/Resources/RogueOpening'
OUT = RESOURCE / 'Title05'
ORIGINAL = ROOT / 'Art/References/GhostHouse-05/title-source.png'
rgb = np.asarray(Image.open(ORIGINAL).convert('RGB'))
height, width = rgb.shape[:2]
assert (width, height) == (1672, 941)
yy, xx = np.mgrid[:height, :width].astype(np.float32)

RECTS = {
    'Lantern': (205, 154, 625, 814),
    'Lettering': (884, 158, 1454, 620),
    'Mascot': (1075, 65, 1295, 191),
    'Plaque': (872, 620, 1488, 789),
}


def polygon(points):
    mask = np.zeros((height, width), np.uint8)
    cv.fillPoly(mask, [np.asarray(points, dtype=np.int32)], 255, cv.LINE_AA)
    return mask


def grow(img, pixels):
    k = cv.getStructuringElement(cv.MORPH_ELLIPSE, (pixels * 2 + 1,) * 2)
    return cv.dilate(img, k)


def blur(img, radius):
    return cv.GaussianBlur(img, (0, 0), radius)


def matte(points, name, tolerance):
    """Trim an artist-defined contour to the image edges with a small trimap."""
    x, y, r, b = RECTS[name]
    seed = polygon(points)[y:b, x:r]
    trimap = np.where(seed > 127, cv.GC_PR_FGD, cv.GC_PR_BGD).astype(np.uint8)
    trimap[grow(seed, tolerance) == 0] = cv.GC_BGD
    trimap[grow(255 - seed, tolerance) == 0] = cv.GC_FGD
    cv.grabCut(rgb[y:b, x:r].copy(), trimap, None, None, None, 4, cv.GC_INIT_WITH_MASK)
    mask = np.zeros((height, width), np.uint8)
    mask[y:b, x:r] = (trimap & 1) * 255
    return blur(mask, .58)


# The hook is part of the court; the two straps and everything below rotate.
lantern = matte([
    (392,156),(423,156),(423,181),(436,181),(437,161),(455,158),(456,182),
    (466,187),(469,192),(469,205),(458,214),(486,232),(508,244),(515,252),
    (517,262),(511,270),(504,272),(502,280),(548,308),(606,346),
    (613,350),(614,361),(610,371),(598,375),(598,381),(585,387),
    (554,641),(558,647),(564,664),(565,675),(540,683),(516,704),(499,721),
    (464,727),(476,733),(475,740),(460,745),(451,752),(455,763),(453,778),
    (442,791),(430,803),(413,789),(403,779),(399,768),(400,754),(409,745),
    (384,742),(377,737),(379,729),(393,725),(349,721),(333,710),(316,691),
    (305,682),(276,677),(275,671),(281,651),(291,645),(294,641),(266,441),
    (254,384),(241,381),(239,376),(220,372),(216,367),(215,353),(218,343),
    (235,337),(310,292),(330,281),(333,272),(322,268),(321,256),(325,247),
    (355,229),(384,211),(371,206),(369,199),(369,193),(377,186),(393,181)
], 'Lantern', 5)

plaque = matte([
    (927,633),(1433,633),(1436,646),(1443,657),(1452,665),(1469,671),
    (1469,690),(1477,699),(1468,706),(1468,730),(1452,734),(1444,741),
    (1438,750),(1435,759),(1433,770),(927,770),(924,756),(919,747),
    (911,738),(902,734),(891,731),(891,707),(883,700),(891,692),
    (891,671),(905,667),(915,659),(923,648)
], 'Plaque', 5)

mascot = matte([
    (1125,172),(1128,164),(1136,157),(1147,155),(1151,142),(1159,123),
    (1172,111),(1185,102),(1199,99),(1210,98),(1222,100),(1231,105),
    (1241,115),(1246,126),(1249,148),(1252,158),(1257,165),(1260,166),
    (1270,163),(1279,165),(1285,171),(1285,179),(1281,182),(1277,180),
    (1273,185),(1269,182),(1266,184),(1263,182),(1263,173),(1255,174),
    (1245,172),(1218,170),(1192,169),(1162,169),(1161,176),(1156,179),
    (1151,175),(1148,181),(1143,179),(1140,170),(1131,170)
], 'Mascot', 3)
rays = polygon([(1077,113),(1082,107),(1110,117),(1115,124),(1104,124),(1081,119)])
rays |= polygon([(1098,82),(1105,76),(1111,79),(1129,106),(1124,108),(1101,89)])
rays |= polygon([(1137,72),(1143,68),(1149,73),(1149,96),(1144,97)])
r, g, b = rgb.astype(np.float32).transpose(2,0,1)
ray_colour = np.clip((r-g-11)/25,0,1) * np.clip((r-93)/50,0,1)
mascot = np.maximum(mascot, (rays * ray_colour).astype(np.uint8))

# The gold type and violet ribbons are different pigments; keep the gaps in
# the glyphs clear so motion reveals the actual arcade through both O's.
type_region = polygon([(994,157),(1390,166),(1394,268),(1381,279),(1396,279),
    (1393,348),(1450,357),(1448,391),(1375,406),(1401,406),(1400,461),
    (1375,472),(1374,518),(1348,529),(1136,521),(963,539),(958,520),
    (1014,458),(1000,424),(983,398),(973,386),(984,351),(985,280),
    (1002,268),(996,204)])
divider_region = polygon([(968,574),(1137,572),(1159,568),(1175,543),(1189,566),
                         (1214,573),(1388,575),(1387,591),(1194,596),(1176,617),
                         (1165,594),(1130,595),(966,591)])
gold = np.clip((r - 78)/47,0,1)*np.clip((r-g+3)/16,0,1)
letters = ((np.maximum(type_region, divider_region)/255) * gold * (255-mascot)).astype(np.uint8)

# Tight bounds on each painted filament avoid catching purple shadows in the building.
ribbon_region = polygon([(1029,228),(1033,247),(995,266),(955,279),(943,297),
    (982,329),(983,352),(968,346),(975,336),(926,306),(921,292),(934,269),
    (968,250)])
ribbon_region |= polygon([(979,360),(980,368),(944,378),(925,390),(925,408),
    (954,431),(1026,453),(1024,465),(967,453),(917,435),(893,415),(892,396),
    (903,382),(935,367)])
ribbon_region |= polygon([(1362,437),(1398,447),(1438,474),(1447,492),
    (1434,520),(1413,535),(1371,552),(1331,551),(1280,544),(1220,531),
    (1174,527),(1123,539),(1102,553),(1131,556),(1123,565),(1093,563),
    (1084,554),(1104,536),(1174,513),(1231,507),(1298,523),(1362,537),
    (1388,533),(1415,519),(1424,497),(1418,477),(1398,460),(1365,447)])
purple = np.clip((r-g-3)/17,0,1) * np.clip((b-g-7)/16,0,1)
letters = np.maximum(letters, (purple*ribbon_region).astype(np.uint8))


def mix(base, other, alpha):
    a = np.clip(alpha.astype(np.float32) / 255, 0, 1)[:,:,None]
    return np.uint8(np.clip(base * (1-a) + other * a, 0, 255))


def clean_chamber():
    # Reproject neighboring amber glass into the central arched pane. The
    # interior bevels and the spokes at the foot remain original ironwork.
    interior = polygon([(428,365),(458,366),(485,386),(501,411),(502,418),
        (519,421),(501,595),(494,604),(475,619),(464,628),(414,625),
        (402,615),(381,602),(376,599),(368,421),(382,419),(390,399),(411,377)])
    # Pick real grain from the unobstructed glass at its native pixel pitch.
    # Rebuilding the lighting separately avoids stretching a bevel across it.
    fine = rgb.astype(np.float32)-blur(rgb.astype(np.float32),5.5)
    rng=np.random.default_rng(5)
    grain=np.zeros((height,width,3),np.float32)
    coverage=np.zeros((height,width),np.float32)
    window=np.outer(np.hanning(26),np.hanning(26)).astype(np.float32)
    for y0 in range(349,645,13):
        for x0 in range(352,535,13):
            vx=int(rng.integers(300,312)); vy=int(rng.integers(445,552))
            chip=fine[vy:vy+26,vx:vx+26]
            chip=np.rot90(chip,int(rng.integers(4)))
            grain[y0:y0+26,x0:x0+26] += np.clip(chip,-42,58)*window[:,:,None]
            coverage[y0:y0+26,x0:x0+26] += window
    grain /= np.maximum(coverage, .01)[:,:,None]
    top=np.array((132,89,62),np.float32);bottom=np.array((235,163,89),np.float32)
    warm=np.clip((yy-394)/242,0,1)**1.2
    glow=14*np.exp(-((xx-432)/58)**2-((yy-613)/58)**2)
    gold_glass=np.clip(top+(bottom-top)*warm[:,:,None]+grain*.88+glow[:,:,None],0,255)
    # Leave clear edge glass, including the original depth at the top of the arch.
    dist = cv.distanceTransform(interior, cv.DIST_L2, 5)
    a = np.clip(dist*.22,0,1)*(interior/255)
    return mix(rgb,gold_glass, np.uint8(255*a))


def cleaned_court():
    # The original in-engine capture has this very bridge, rose window, parapet
    # and porch. Register it to the painter's lens using the rose, door and
    # bridge as controls. This restores *geometry*, including when all the
    # pieces are hidden on frame zero.
    # Registration points below belong to the camera photograph used to paint
    # the approved title. The combat court can change independently.
    native = np.asarray(Image.open(ORIGINAL.with_name('title-court-source.jpg')).convert('RGB'))
    def register(values, marks, native_marks):
        return np.interp(values,marks,native_marks).astype(np.float32)
    tx,ty=xx*.5,yy*.5
    # Survey in half-size plate coordinates. These are the keystone and foot of
    # the first unobscured arch, right nave, window tracery and paving seam.
    prex=register(tx,[0,110,185,251,310,365,384,427,475,540,600,646,720,742,764,801,836],
                     [0,110,174,218,287,367,416,478,536,569,600,631,692,722,750,804,836])
    archy=register(ty,[0,48,72,90,148,205,241,289,356,421,471],
                      [0,62,86,105,174,244,256,282,332,397,455])
    basey=register(ty,[0,40,85,139,193,232,255,287,356,421,471],
                      [0,31,79,142,184,236,259,283,343,411,465])
    # Select the plane across the two opaque column shafts. An interpolation
    # across open sky would visibly bend the bridge cornice.
    west=np.clip((tx-373)/4,0,1)*np.clip((602-tx)/3,0,1)
    prey=basey*(1-west)+archy*west
    sx = ((2*prex-5)/3.36*(native.shape[1]/676)).astype(np.float32)
    sy = ((2*prey+36)/3.18*(native.shape[0]/380)).astype(np.float32)
    donor = cv.remap(native,sx,sy,cv.INTER_LINEAR,borderMode=cv.BORDER_REFLECT_101)
    donor = blur(donor,1.45).astype(np.float32)
    # Compensate the hard shadow cast by the nave into the center of the native paving.
    pavement=np.clip((yy-512)/55,0,1)
    # The baked shadow edge in the source is at x=338 in the 676 px survey.
    # Compensate it in the registered source frame, before the dusk grade.
    measured=np.median(native[:,int(.508*native.shape[1]):int(.538*native.shape[1])],axis=1)-np.median(native[:,int(.46*native.shape[1]):int(.489*native.shape[1])],axis=1)
    measured=cv.GaussianBlur(measured.astype(np.float32).reshape(-1,1,3),(1,0),12).reshape(-1,3)
    correction=measured[np.clip(sy.astype(np.int32),0,native.shape[0]-1)]
    shadow_comp=np.clip((1138-2*prex)/4.5,0,1)*np.clip((2*prex-742)/215,0,1)
    donor+=np.clip(correction,-3,65)*(pavement*shadow_comp)[:,:,None]
    # The illustration is softer and duskier than ungraded game color.
    tone = donor @ np.array([[.77,.085,.08],[.10,.76,.12],[.085,.105,.80]],np.float32)
    tone += np.array([3,5,15],np.float32)
    body = polygon([(981,53),(1292,47),(1393,142),(1412,259),(1428,325),
        (1461,349),(1460,453),(1460,537),(1408,608),(1450,616),
        (1495,648),(1500,756),(1461,787),(910,786),(867,759),(867,632),
        (924,582),(942,541),(877,443),(871,370),(908,348),(902,266),(977,213)])
    def spread(mask, size):
        dist=cv.distanceTransform((mask==0).astype(np.uint8),cv.DIST_L2,5)
        f=np.clip(1-dist/size,0,1)
        return f*f*(3-2*f)
    rhs=spread(body,57)
    lhs=spread(lantern>60,33)
    # The pivot still belongs to the rigid bracket, including the small curl above it.
    lhs *= np.clip((yy-151)/7,0,1)
    weight=np.maximum(rhs,lhs)
    # Estimate grade only from untouched masonry, never from the purple sign,
    # bright lantern or its cast shadow. Match at the outer feathered seam.
    known = np.float32(weight<.06)
    known *= np.clip((xx-176)/35,0,1)
    delta=rgb.astype(np.float32)-tone
    sample=blur(known,38)
    local=blur(delta*known[:,:,None],38)/np.maximum(.025,sample[:,:,None])
    local*=np.minimum(1,sample/.12)[:,:,None]
    tone += np.clip(local,-30,30)
    # A large, soft vignette sets off the gold lettering while the real
    # capitals, stone joints and paving stay visible underneath it.
    vignette=np.exp(-((xx-1176)/355)**4-((yy-360)/295)**4)
    tone = tone*(1-.24*vignette[:,:,None])+vignette[:,:,None]*np.array((0,0,4))
    # Paving visible beneath the plaque comes from this exact illustration.
    # Project the foreground pavement back in perspective, easing its grading
    # into the distant steps at the original horizon.
    floor_y=822+(yy-616)*.65
    floor_x=1020+(xx-1020)*1.05+62
    floor=cv.remap(rgb,floor_x.astype(np.float32),floor_y.astype(np.float32),cv.INTER_LINEAR,borderMode=cv.BORDER_REFLECT_101).astype(np.float32)
    fog=np.clip((853-yy)/290,0,1)
    floor=floor*(1-.36*fog[:,:,None])+fog[:,:,None]*np.array((13,15,22))
    # The floor margins still reveal the original balustrades and stairs.
    lane=np.clip((xx-775)/150,0,1)*np.clip((1600-xx)/140,0,1)
    floor_weight=np.clip((yy-600)/80,0,1)*lane
    tone=tone*(1-floor_weight[:,:,None])+floor*floor_weight[:,:,None]
    sill=cv.remap(rgb,xx-135,yy+32,cv.INTER_LINEAR,borderMode=cv.BORDER_REFLECT_101)
    cap=np.clip((yy-690)/57,0,1)*lhs
    tone=tone*(1-cap[:,:,None])+sill*cap[:,:,None]
    return mix(rgb,np.clip(tone,0,255),np.uint8(weight*255))


def save_asset(name, color, mask):
    box = RECTS[name]
    # Write straight alpha. Preserve the original edge colors, including
    # fractional coverage of letter serifs, before Unity's alpha dilation.
    alpha = Image.fromarray(mask).crop(box)
    tile = Image.fromarray(color).crop(box).convert('RGBA')
    tile.putalpha(alpha)
    tile.save(OUT/(name+'.png'), compress_level=6)


def meta(path, template, transparent=False):
    dest = Path(str(path)+'.meta')
    if dest.exists():
        text=dest.read_text(encoding='utf8')
    else:
        text = Path(str(template)+'.meta').read_text(encoding='utf8')
        guid = uuid.uuid5(uuid.NAMESPACE_URL,'kiroween/'+path.relative_to(ROOT).as_posix()).hex
        text = re.sub(r'(?m)^guid: [a-f0-9]+$', 'guid: '+guid, text)
    if transparent:
        text = re.sub(r'(?m)^  alphaUsage: \d+', '  alphaUsage: 1', text)
        text = text.replace('alphaIsTransparency: 0', 'alphaIsTransparency: 1')
        # Keep printed glyph edges and thin chains sharp, including on desktop.
        text = re.sub(r'(?m)^(    textureCompression:) \d+', r'\1 0', text)
    dest.write_text(text, encoding='utf8')


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True)
    Image.fromarray(cleaned_court()).save(OUT/'Court.jpg',quality=95,subsampling=0)
    save_asset('Lantern',clean_chamber(),lantern)
    for name, alpha in [('Plaque',plaque),('Mascot',mascot),('Lettering',letters)]:
        save_asset(name,rgb,alpha)
    meta(OUT,RESOURCE)
    template = RESOURCE / 'CourtStandby.jpg'
    meta(OUT/'Court.jpg',template)
    for name in RECTS:
        meta(OUT/(name+'.png'),template,True)
