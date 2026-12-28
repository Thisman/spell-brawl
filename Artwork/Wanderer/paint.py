"""Bake the shared fighter material in Blender. Pixel coordinates start at bottom left."""
import numpy as np

# Dye-independent, point-sampled materials. Each brush paints its own UV island.
sheet = np.ones((256,256,4),dtype='f')
sheet[:,:,:3] = 154/255

def linear(hexcolor):
    c = np.array(list(bytes.fromhex(hexcolor)))/255
    return np.where(c<.04045,c/12.92,((c+.055)/1.055)**2.4)

# Character motifs are painted in local UV space with a single texel step.
# Each 64-square cell has a two pixel gutter on all sides.
def tile(index, size, brush):
    x,y = index%4*64,index//4*64
    for j in range(64):
        for i in range(64):
            u,v = [max(0,min(size-1,int((p-2)*size/60))) for p in (i,j)]
            col = brush(u,v)
            sheet[y+j,x+i,:3] = linear(col)*154/255 if isinstance(col,str) else col*154/255

def brass(x,y):
    # Visor, engraved lattice and rivets.
    a = int(abs(x-15.5))
    if (a in (12,13) and y in (13,24)): return 'ffe29f'
    if 13<=y<=22 and a < 15-abs(y-18)//2:
        if y in (13,22): return '6b3b26'
        return '241e2a' if y<21 else '4b3941'
    if 4<=y<=10 and a in (1,4,7): return '4a2822'
    if y in (11,23,28): return 'fff0b0'
    if y in (3,12,27): return 'ac501d'
    return ('995128','d07b29','faa03f','ffd471','ffe8a4')[min(4,max(0,int(4.2-a*.14-abs(y-23)*.1)))]

def frog(x,y):
    a = int(abs(x-15.5))
    if a==2 and 17<=y<=18: return '2a481b'
    lip = 11 + (a>7) + (a>11) + (a>13)
    if a<=14 and y==lip: return '22241a'
    if y<lip:
        if y==lip-1: return 'b7be58'
        return 'ecf487' if a<11 else 'd7dd69'
    if 10<=a<=12 and 15<=y<=16: return 'ef9550'
    if (a+y*7)%29<2 and y>=22: return '427734'
    if y==lip+1 or a<5 and y==19: return 'afdd45'
    return '77b933' if a<13 else '529737'

def mushroom(x,y):
    dots = [(6,14,4),(20,28,5),(21,6,3),(33,16,5),(46,8,3),(50,25,5),(60,14,2)]
    for i,j,r in dots:
        d=((x-i)**2+(y-j)**2)**.5
        if d<r: return 'fff0bb' if y>j-r*.58 else 'fac790'
        if d<r+1 and y<j: return 'bc341d'
    return ('9a201b','cc211c','eb3719','f04722','ff5d30','ff7247')[min(5,y//6)]

def fabric(x,y):
    # Top light on folds, shadow at the hem, double embroidered border.
    f = abs((x-3)%10-5)
    if y in (1,4,5): return 1.18
    if y<7: return .34
    return (.43,.62,.78,.9,1,1.14)[f]*(.62 if y>25 else .83 if y<11 else 1)

def trim(x,y):
    if y<3 or y>28: return '381f23'
    if y in (3,6,25,28): return 'ffd36b'
    if abs(abs(x%16-8)*2-abs(y-16))<2: return 'd48636'
    if (x%16 in (7,8)) and y in (15,16): return 'ffdf94'
    return '894427' if y<13 else 'af6222'

def face_tone(x,y):
    # Brows and orbital shadows are painted at the same scale as fabric.
    a=abs(x-15.5)
    if a>13: return .49
    if y>24: return .53
    if 2<a<9 and 18<=y-a//4<=19: return .21
    if 2<a<9 and 12<=y<=18: return .59
    if 8<a<11 and 10<=y<=13: return .8
    if a<=1 and 10<=y<=17: return 1.15
    if 2<a<6 and 8<=y<=10: return .82
    return (.62,.85,1.04,1.09)[max(0,min(3,3-int((a+abs(15-y)*.34)//4)))]

def twill(x,y):
    a=abs(x-15.5)
    diagonal=(x+2*y)%13
    k=int(clamp_index(5-(a+abs(y-19)*.41)//4))
    if (y<8 or 14<y<21) and diagonal in (0,1) and a>5: k=max(0,k-2)
    if a>13 and y%3: return .36
    return (.39,.57,.72,.92,1.03,1.15)[k]

def suede(x,y):
    a=abs(x-15.5)
    if y<4 or a>14: return .39
    if 18<y<=26 and abs(y-21-a*.43)<1.02: return .63
    if 16<y<26 and abs(y-19-a*.43)<1.02: return 1.34
    if 19<y<25 and a<1: return 1.18
    return twill(x,y)

def feathers(x,y):
    row = y//10
    k = (x+row*4)%8
    v = y%10-abs(k-4)
    if v<0: return .52
    if k==4 and v>1: return 1.2
    return .76 if k>4 else 1

def silk(x,y):
    # Stair-stepped highlights and a painted contact shadow at the seams.
    u=abs(15-x)
    k=y//4+u//3
    grade=5-(u+abs(y-19)*.55)//5-(k%5==1)
    return (.40,.57,.75,.93,1.08,1.29)[int(clamp_index(grade))]

def clamp_index(v):
    return min(5,max(0,v))

def forged(x,y):
    a=abs(x-16)
    if a>=14 or y in (0,1,28,29): return .26
    if a==13 or y in (2,30): return 1.26
    if a in (9,10) and y in (5,6,23,24): return .34
    if a in (9,10) and y==7: return 1.22
    return (.47,.64,.76,1,1.2,1.38)[int(clamp_index(5-(abs(x-11)+abs(y-21)*.6)//5))]

def vest(x,y):
    a=abs(x-15.5)
    if a<=max(1,(y-16)*.45):
        return 'ccb284' if (x+y)%8 else 'eed19c'
    if a<max(2,(y-16)*.45+1): return '53292d'
    if a<4 and y%6 in (2,3) and x<15: return 'ffc657'
    if 5<a<12 and 13<y<16: return '602b21' if y==14 else 'cb8044'
    return '85442b' if y<9 else 'a45931' if a>6 else 'b96d3c'

def corset(x,y):
    a=abs(x-15.5)
    if y<4 or y>28: return '201a31'
    if a<4 and abs(y%8-4)-1<a<abs(y%8-4)+.6: return 'da82e5'
    if a<5: return '321b31'
    if a<6: return '211528'
    return '703572' if a<11 else '4e2559'

def knuckles(x,y):
    # Four finger ridges across one faceted surface.
    h=(y+x//9)%8
    return (.23,.47,.77,.94,1.11,1.17,1,.85)[h]*(.69 if 13<x<16 or x<2 else 1)

def leather(x,y):
    if y<3 or y>28: return '271931'
    if y in (3,27): return 'eda545'
    if (x+2*y)%16<3: return '432337'
    if (x+2*y)%16<5: return 'b46e3b'
    return '77422e'

for i,brush in enumerate([face_tone,twill,suede],1):
    tile(i,32,brush)
for i,brush in enumerate([brass,frog,forged,mushroom,fabric,trim,feathers,leather,knuckles,silk,vest,corset],4):
    tile(i,32,brush)
# Lamp and pupils use constant dye swatches. Keep texel (2,1) neutral.
atlas = bpy.data.images.new('Heroes',width=256,height=256,alpha=False)
atlas.colorspace_settings.name = 'Non-Color'
atlas.pixels.foreach_set(sheet.ravel())
atlas.pack()
atlas.use_fake_user = True
atlas.filepath_raw = '//Heroes.png'

def swatch(index,u,v):
    return ((64*(index%4)+2.5+59*u)/256,(64*(index//4)+2.5+59*v)/256)
