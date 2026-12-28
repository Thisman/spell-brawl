"""Silhouette, stance and costume for each member of the roster."""
def waist(y,w,d):
    band(oval(y,w,d),oval(y+3.68,w-.3,d-.33),11,repeat=4)
    medallion(0,y+1.85,d+.22,2.77,2.05,'Gold',6,1.35)
    medallion(0,y+1.85,d+.34,1.73,1.14,'Umber',4)

def torso(i):
    if i==0:
        # Riveted boiler, with a telescoping steel waist and flywheel.
        shape([(35,11,7),(39,13,9),(45,11,8),(57,12,8)],'Metal',6)
        for h in (43,47,51):
            shape([(h,12,8.52),(h+1.5,12,8.52)],'DarkIron',None,8,caps=False)
        shape([(50,12,8),(55.5,17.4,11.52),(66,20,12),(70.32,16,10.43),(72.3,9,7)],'Brass',6,8,4)
        shape([(70,7.1,6.52),(76,6.7,6.53)],'Metal',6)
        for s in (-1,1):
            tube((s*10,66,-7),(s*11,77.66,-8),2.6,2.7,'DarkIron',6,6)
            tube((s*11,74,-8),(s*11,77,-8),3.12,3.31,'Copper',6,6)
        medallion(0,61,12.13,7.8,7.5,'DarkIron',8,3.22)
        medallion(0,61,12.45,6.8,6.78,'Bronzed')
        medallion(0,61,12.72,5.75,5.66,'Steel')
        medallion(0,61,12.86,3.8,3.75,'Pool')
        medallion(0,61,13,2.45,2.38,'Core',4)
        for s in (-1,1):
            medallion(12.61*s,65,9.71,1.52,1.51,'DarkIron',6,2.68)
            medallion(12.61*s,65,9.82,.9,.91,'Alloy',4)
    if i==1:
        # Round belly is supported on two splayed thighs.
        shape([(27,6.8,6,0,-1),(31,12.2,9.12),(38.54,16.2,12.74),
               (45,14.22,10.93),(52.2,10.04,8.8),(58.75,7.21,6.53)],'Reed',13,10)
        shape([(29,5.64,4.16,0,3.08),(34,10.21,6.72,0,5.06),(40,11.43,8.37,0,5.41),
               (46.66,9.22,7.32,0,4.6),(54.6,6.89,6.11,0,2.38)],'Lime',13,8)
        shape([(52,10,9),(54.32,13.16,10.23),(57.51,12.81,10.51),(60.84,8.74,7.35)],'Red',8)
        gem(10.43,54.44,6.34,3.11,2.98,2.62,'Scarlet',6)
        for j in (0,1):
            tuft((11,55,7-j*3),(17+j*4,40+j*7,6-j*4),3.3,3.07,'Red' if j else 'Wine')
        for s in (-1,1):
            tube((s*8.15,51,-3.3),(s*8.85,34,-8.16),1.83,1.48,'Hide',11,4)
        shape([(31,6.16,4.48,0,-11),(33,8,4.95,0,-11),(45,7.82,5,0,-10),(47.3,6.46,4.5,0,-10)],'Suede',13,6)
        shape([(40,8.12,5.52,0,-10.7),(45,8.25,5.36,0,-10.66)],'Hide',11,6)
    if i==2:
        # Robe hangs in a narrow A-line with a split front and a stole.
        shape([(34,13.5,9),(37,13.7,9.1),(54,8.14,6.73),(62,6.23,5.32),
               (73.66,10.89,7.48),(77.31,9.6,6.53),(80,4.25,4.36),(84,4.1,4.3)],
               ['Gold','Midblue','Midblue','Navy','Navy','Red','Skin'],8,10)
        for s in (-1,1):
            def ribbon(y,x,z,w):
                return [((x+q*w)*s,y,z-abs(x+q*w)*.23) for q in (-1,1)]
            a,b,c,d,e=[ribbon(*r) for r in [(32,5,10.55,2),(48,4.33,9.51,1.73),
                     (61,1.94,6.72,1.4),(74,4.61,8.75,1.62),(78.12,6,6.4,2)]]
            for p,q in zip((a,b,c,d),(b,c,d,e)):
                patch(p+q[::-1],9,[(0,0),(1,0),(1,1),(0,1)])
        waist(57,8.63,7.34)
        shape([(74,12,8.45),(78,13.44,8.61),(82,6.6,5.86)],'Red',8,8)
        medallion(0,74.62,8.86,2.56,2.48,'Gold',8,1.64)
        medallion(0,74.62,9,1.46,1.64,'Teal',4)
    if i==3:
        # Squared suede vest, denim, neckerchief and an offset holster.
        shape([(40,8,6),(44,10,6.81),(50,9.4,6.21)],'Denim',2)
        shape([(47,10.43,7.77),(53,9.56,6.84),(64,13.54,8.98),
               (70,14.37,7.7),(72.4,9.51,6.29)],'Ivory',14,8)
        waist(46,11.11,8.22)
        strap=[(10.24,69.61,4.38),(7.13,65.6,7.83),(2.14,60.51,9.12),
               (-2.32,55.76,8.05),(-8.27,49.43,5.41)]
        for a,b in zip(strap,strap[1:]):
            tube(a,b,1.41,1.46,'Hide',11,4)
        tube((10.4,48,.67),(12.48,36,3.1),3.94,2.74,'Hide',11,6)
        rod((11.31,44,1),(14.67,53,-1.11),1.41,'DarkIron',2.11,5)
        shape([(69,4.73,4.86),(79,4.05,4)],'Skin')
        shape([(69.2,9.01,7.65),(72.41,10,7.81),(75.52,6.71,5.45)],'Red',8)
        tuft((0,72,8.08),(-.6,62,9.63),7.4,4.21,'Red')
        for j in range(5): spike(7.21,65.2,8.28,tau*j/5,.82,1.7,.8)
        medallion(7.21,65.2,8.65,1.19,1.19,'Gold',6,1.77)
    if i==4:
        # A flared box-pleated skirt over opaque tights. Laced bodice,
        # puffed shoulders, choker and a silver moon pendant.
        shape([(40,9,6.3),(48,6.91,5.3),(53,6.33,4.76),
               (60,8.65,6.25),(63.37,8.67,5.56),(65,4.51,3.3)],'Ivory',15)
        shape([(62.5,3.2,3.12),(69.44,3.05,3)],'Pale')
        shape([(64.72,3.58,3.53),(66.58,3.53,3.56)],'Black',None,caps=False)
        medallion(0,64.68,4,1.37,1.62,'Silver',4,1.72)
        def pleat(y,r,z):
            return [(x*(1-.18*(j%2)),v,k*(1-.18*(j%2))) for j,(x,v,k) in enumerate(oval(y,r,z,n=20))]
        a,b,c,d=pleat(33,16.16,11.1),pleat(34.56,16.47,11.13),pleat(36,15.88,10.94),pleat(49,7.7,5.77)
        strip(a,b,'Ash')
        strip(b,c,'Plum')
        band(c,d,8,'Onyx',4)
        shape([(47,8.3,6.17),(49.74,7.62,5.76)],'Black',6,8)
        medallion(0,48.42,6.45,1.99,1.96,'Silver',4,1.22)
        medallion(0,48.42,6.58,1.17,1.23,'Plum',4)
    finish('torso',(0,hips[i],0))

def fist(i,x,y,z):
    c=['Metal','Reed','Skin','Hide','Black'][i]
    k=[1.36,.98,.89,1,.78][i]
    rings=[oval(y+h*k,r*k,d*k,x,z-.56) for h,r,d in
           [(-3.35,2.16,2.32),(-2.39,3.33,3.62),(2.65,3.66,3.67),(3.48,2.28,2.47)]]
    strip(rings[0],rings[1],c)
    band(rings[1],rings[2],12,c,repeat=2)
    strip(rings[2],rings[3],c)
    face(rings[0][::-1],c)
    face(rings[3],c)
    rod((x+1.66*k,y+2.56*k,z-1.6*k),(x+2.61*k,y+.8*k,z+1.62*k),1.51*k,c,1.17*k,5)

def arm(i,s):
    cast=s<0
    x,y,z=shoulders[i]
    p=(x*s,y,z)
    q=[(25*s,54,1),(18*s,42,1),(14*s,60,-.4),(17*s,55,.6),(12*s,50,1)][i]
    hand=grips[i] if cast else [(26,41,3),(19.83,30,4),(14,46,3),(17,42,4),(12,39,2)][i]
    if i==0:
        gem(*p,7.65,7.04,8.62,'DarkIron',8)
        shape([(63,9.07,8.96,x*s,0),(69,9.2,8.85,x*s,0),(73.4,6.04,6.67,x*s,0)],'Alloy',6)
        tube(p,q,5.18,4.1,'Steel',6)
        gem(*q,5.46,5.94,5.68,'DarkIron',6)
        tube(q,hand,6.2,4.45,'Alloy',6)
    elif i==1:
        tube(p,q,3.4,2.29,'Vine',13)
        gem(*q,3.14,3.13,3.25,'Jade',6)
        tube(q,hand,3.17,2.11,'Reed',13)
    elif i==2:
        gem(*p,5.36,4.32,6,'Midblue',6)
        tube(p,q,4.82,3.4,'Navy',8)
        tube(q,hand,3.71,5.42,'Midblue',8)
    elif i==3:
        gem(*p,5.05,4.82,5.27,'Tunic',6)
        tube(p,q,5.01,3.56,'Tunic',2)
        tube(q,hand,3.98,2.22,'Skin',13)
        tube(q,Vector(q).lerp(Vector(p),.28),4.6,4.27,'Fleece',13)
    else:
        gem(*p,4.91,4.88,5.44,'Onyx',7)
        tube(p,q,2.41,1.94,'Pale',13,6)
        tube(q,hand,2.25,1.74,'Black',8,6)
        for j in range(3):
            a=Vector(q).lerp(Vector(hand),.15+.22*j)
            b=Vector(q).lerp(Vector(hand),.24+.22*j)
            rod(a,b,2.4-.12*j,'Plum',n=6,caps=False)
    wrist=Vector(q).lerp(Vector(hand),.76)
    r=[5.55,2.91,6.68,3.52,2.37][i]
    tube(wrist,Vector(q).lerp(Vector(hand),.9),r,r*.94,'Silver' if i==4 else 'Ivory',6 if i==4 else 9,6)
    if cast:
        fist(i,*hand)
    else:
        X,Y,Z=hand
        if i==1:
            gem(X,Y,Z,3.3,3,3.5,'Reed',6)
            for k in (-1,0,1):
                dest=(X+3.4*k,Y-5.8+abs(k)*1.6,Z+2-k)
                rod(hand,dest,1.32,'Reed',1.04,5)
                gem(*dest,1.61,1.47,1.58,'Lime')
        else:
            c=['Metal',None,'Skin','Hide','Black'][i]
            k=[1.37,1,.93,1,.76][i]
            shape([(Y-8*k,1.28*k,2.02*k,X-1,Z+2),(Y-5*k,2.19*k,3.33*k,X,Z+.65),
                   (Y-1,2.53*k,3.62*k,X,Z),(Y+2.05*k,1.92*k,2.14*k,X,Z)],c,12,6)
            rod((X,Y,Z+2),(X-2.32*k,Y-4.77*k,Z+3.72*k),1.31*k,c,.91*k,5)
    finish('cast' if cast else 'swing',p)

def leg(i,s):
    x=[6.88,5,4.33,5.1,4.33][i]*s
    h=(x,hips[i],-1.5 if i==1 else 0)
    k=[(8*s,22,0),(11.4*s,20,6.6),(5.16*s,31,0),(6.1*s,26,.76),(4.65*s,24,.4)][i]
    f=[(8.81*s,4.11,0),(8.5*s,3,-2),(5.8*s,4.15,0),(6.7*s,4,0),(4.92*s,4,0)][i]
    a,b,c=k
    if i==0:
        tube(h,k,5.63,4.64,'Metal',6)
        shape([(28,5.9,5.87,a,0),(35,6.15,6.28,a,0)],'Bronze',6)
    elif i==1:
        shape([(17.15,4.9,5,a,6),(22,7.42,7.36,a,5),
               (28.86,7.74,7.48,s*9,2),(35.36,5.8,5.66,s*7,0)],'Jade',13)
    else:
        w=[0,0,3.83,5.08,4.03][i]
        shape([(b-2,w*.68,w*.8,a,c),(b+4,w*.78,w*.9,a,c),(hips[i]-6,w,w*1.07,x,0),
               (hips[i]+2,w*.88,w*.95,x,0)],['','','Black','Denim','Black'][i],2)
    finish('thigh'+str(int(s>0)),h)
    X,Y,Z=f
    if i==1:
        tube(k,f,3.65,2.32,'Vine',13)
        gem(X,3,Z+4,5.88,3.02,6.58,'Reed',7)
        for j in (-1,0,1):
            p=(X+5.33*j,1.57,12-abs(j)*3)
            rod((X,2.54,1),p,2.22,'Reed',1.58,5)
            gem(*p,2.59,1.56,2.66,'Lime',5)
    else:
        color=['Steel',None,'Hide','Suede','Onyx'][i]
        w=[6.95,0,3.48,4.42,4.18][i]
        if i==0:
            gem(*k,6.03,5.6,6,'DarkIron',6)
            medallion(a,b,5.97,3.6,3.62,'Gold',6,2.8)
        shape([(Y,w*.82,w*.77,X,0),(9,w*.81,w*.81,X,0),(b-6,w,w,a,c),(b+1,w*.86,w*.84,a,c)],color,6 if i==0 else 3 if i==3 else 2)
        shape([(b-5,w*1.03,w*1.03,a,c),(b-2,w*1.07,w*1.04,a,c)],'Ivory' if i!=4 else 'Plum',9 if i!=4 else 6)
        sole=3.46 if i in (0,4) else 1.66
        d=9.6 if i==0 else 7.72
        shape([(0,w*1.04,d,X,2.56),(sole,w*1.08,d*1.04,X,2.56),(sole+2.37,w,d*.96,X,2.43),
               (8,w*.74,w*.78,X,0)],['DarkIron',color,'Alloy' if i==0 else color],6 if i in (0,4) else 2)
        if i==4:
            for y in (8,12,16):
                medallion(X,y,4.3,2.46,.63,'Silver',4,1.34)
    finish('shin'+str(int(s>0)),k)

def cape(i):
    def row(y,w,z,curve):
        return [(w*j/4,y+curve*abs(j)/4,z+.18*j*j-(j%2)*1.67) for j in range(-4,5)]
    a,b,c=([row(69,12,-10,-1),row(62,16,-14,-2),row(44,17,-16,5)] if i==1 else
           [row(79,9,-7,-1),row(69,12,-10,-1),row(13,17,-15,6)])
    for p,q,lo,hi in [(c,b,0,.8),(b,a,.8,1)]:
        for j in range(8):
            u,v=j/8,(j+1)/8
            patch([p[j],p[j+1],q[j+1],q[j]],8,[(u,lo),(v,lo),(v,hi),(u,hi)],'King' if i==1 else 'Wine')
    finish('cape'+str(i),(0,a[4][1],a[4][2]))

for i,name in enumerate(names):
    lod=name+'/'
    groups=[collection(name,False)]
    if i<2: creature(i)
    else: human(i)
    torso(i)
    for side in (-1,1):
        arm(i,side)
        leg(i,side)
lod='Mantles/'
groups=[collection('Mantles',False)]
for i in [1,3]: cape(i)
