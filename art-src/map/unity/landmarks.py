"""Gameplay geometry, in local coordinates relative to the eight approach markers."""
from math import sin, cos, pi
from geometry import Mesh, turn, tint
from land import height, place
from sites import SITES
from collection import model, WOOD, PINE, INK, WHITE, GOLD, STEEL, MINT, BLUE, GREEN, RED, IRON, SAND, FRONT
from village import lantern
from quarters import awning, table


def garden():
    m=Mesh()
    for i in range(3):
        x=(i-1)*1.484
        m.box((x,.114,.074),(.989,2.994,.179),'79432c',.084)
        for s in (-1,1):
            m.box((x+s*.512,.114,.096),(.05,3.04,.201),PINE)
        for j in range(4):
            y=.694*j-.989

            if i==1:
                for k in (-1,1):
                    m.beam((x+k*.398,y,.081),(x+k*.398,y,.28),.026,'fa7926',.091)
                    for a in range(3):m.ball((x+k*.398+.071*(a-1),y,.366),(.061,.039,.127),GREEN,6,turn(0,(a-1)*.52))
            if i==2:
                m.beam((x,y,.11),(x,y,.867),.021,WOOD)
                for k in range(5):
                    m.ball((x+.134*cos(k),y+.13*sin(k),.291+.103*k),(.151,.073,.043),GREEN,7,turn(k))
                    m.ball((x-.149*cos(k),y-.151*sin(k),.264+.102*k),.094,RED,7)
    for s in (-1,1):
        m.box((s*2.694,.1,.414),(.074,3.68,.112),WOOD)
        for j in range(11):m.box((s*2.694,.343*j-1.6,.393),(.08,.191,.834),PINE)
        # Cold frame with narrow translucent-looking blue panes and a pitched roof.
        m.bar((1.484+s*.59,.907,1.116),(1.484,.907,1.474),.063,MINT)
        for j in (-1,0,1):
            y=.94+j*.69
            m.box((1.484+s*.59,y,.581),(.059,.062,1.132),MINT)
            m.bar((1.484+s*.59,y,1.116),(1.484,y,1.474),.053,MINT)
        m.box((1.484+s*.298,.947,1.299),(.682,1.46,.032),BLUE,rot=turn(0,s*.532))
    m.beam((-2.27,1.15,.237),(-2.41,1.43,1.32),.036,WOOD)
    m.box((-2.27,1.15,.24),(.22,.064,.348),IRON)
    return m,[((s*2.69,.1,.463),(.113,3.68,.925)) for s in (-1,1)]+[((1.484,.94,.691),(1.2,1.47,1.38))]


def mine():
    m=Mesh()
    for j in range(15):
        y=(j-7)*.605
        z=height(32,y+4)+1.56
        m.box((0,y,z+.016),(1.431,.178,.047),WOOD)
        for s in (-1,1):
            start,end=y-.31,y+.31
            m.bar((s*.48,start,height(32,4+start)+1.609),(s*.48,end,height(32,4+end)+1.609),.063,STEEL)
    for y in (-2.96,0,2.96):
        m.box((0,y,2.849),(3.48,.21,.23),PINE)
        for s in (-1,1):
            m.box((s*1.48,y,1.406),(.205,.237,2.87),WOOD)
            m.bar((s*1.48,y,2.107),(s*.88,y,2.846),.151,PINE)
            if s==1:lantern(m,1.206,y,2.07)
    for s in (-1,1):
        for j in range(7):
            y=j-3
            m.ball((s*2.18,y,1.68),(.784,.894,1.846),['80766c','605d60','91877e'][j%3],8,rough=.089)
            m.ball((s*1.055,y,3.76),(1.569,.746,.99),'77716a',8,rough=.123)
        m.put(model('Crate'),(s*1.042,s*3.794,.021),scale=.623)
        m.beam((s*1.041,s*3.52,.092),(s*.927,s*3.421,1.232),.046,PINE)
        m.beam((s*.681,s*3.421,1.232),(s*1.297,s*3.421,1.232),.076,STEEL,.023)
    return m,[((0,0,3.624),(4.79,6.6,1.62))]+[((s*1.964,0,1.76),(1.27,6.6,3.83)) for s in (-1,1)]


def apiary():
    m=Mesh()
    awning(m,4.22,3.55)
    table(m,0,1.143,.918)
    for i in range(3):
        m.put(model('Hive'),(-1.447,i*1.16-1.179,0),turn(-pi*.43),.824)
        m.put(model('Honey'),(-.744+.179*i,1.154,.92),scale=.55)
        for s in (-1,1):
            m.box((1.51+s*.296,.461+i*.093,.48),(.056,.055,.921),PINE)
            m.box((1.51,.461+i*.093,.485+s*.42),(.644,.055,.044),SAND)
    m.put(model('Box'),(.466,1.24,0))
    m.box((.374,1.68,1.882),(.546,.129,.73),WHITE)
    for s in (-1,1):m.bar((.374+s*.251,1.68,2.179),(.374+s*.416,1.67,1.582),.155,WHITE)
    m.put(model('Helmet'),(.371,1.674,2.214),scale=.746)
    return m,[((0,1.143,.455),(1.87,.76,.912)),((-1.447,0,.411),(.815,3.12,.824))]


def mill():
    m=Mesh()
    awning(m,4.689,3.493)
    table(m,0,1.15,.959)
    m.beam((-.071,1.11,1.044),(.07,1.11,1.044),.372,STEEL,n=20)
    for i in range(15):
        a=i*pi/15
        m.box((0,1.11+.372*cos(a),1.044+.372*sin(a)),(.09,.078,.073),INK,rot=turn(0,0,a+.31))
    for j in range(4):
        for i in range(4-j):
            x,y,z=-1.87+(i+j*.5)*.394,0,.198+j*.332
            m.beam((x,-1.69,z),(x,-.232,z),.194,WOOD)
            m.beam((x,-1.71,z),(x,-1.67,z),.155,SAND)
        for i in range(4):
            m.box((1.24+i*.264,.12,.065+j*.131),(.255,2.84,.12),PINE)
    m.put(model('Axe'),(1.639,.778,.534),turn(.52))
    m.put(model('Cart'),(1.66,-2.14,0),turn(.47),.87)
    for i in range(25):m.box((.52+.42*sin(i),.66*cos(i*4),.024),(.146,.041,.046),SAND,rot=turn(i))
    return m,[((0,1.15,.474),(1.856,.76,.948)),((0,1.11,1.196),(.15,.83,.493)),((-1.28,-.96,.506),(1.59,1.47,1.01)),((1.62,.12,.26),(1.067,2.84,.52))]


def fishery():
    m=Mesh()
    awning(m,3.75,2.79)
    for i in range(8):
        m.box((0,1.395,i*.298+.148),(3.81,.16,.29),PINE)
        for s in (-1,1):m.box((s*1.87,0,i*.298+.148),(.146,2.784,.29),WOOD)
    table(m,0,.862,.956)
    m.put(model('Chair'),(-1.347,.264,0),turn(-.69))
    m.put(model('Net'),(.38,.852,.96))
    lantern(m,1.58,-1.15,1.82)
    # Door jambs face the pier. Leave a full-width walking line along the centre.
    for s in (-1,1):
        m.box((s*1.61,-1.34,1.17),(.442,.12,2.38),PINE)
    for i in range(7):
        m.beam((-.664+i*.199,1.19,1.35),(-.425+i*.199,1.19,2.276),.012,SAND,n=5)
        m.beam((-.617,1.19,1.386+i*.135),(.646,1.19,1.386+i*.135),.012,SAND,n=5)
    for j in range(19):
        m.box((0,-1.596-j*.313,.039),(1.84,.306,.122),PINE if j%2 else WOOD,.024)
    for y in (-1.84,-4.71,-7.07):
        for s in (-1,1):
            m.beam((.845*s,y,-.934),(.845*s,y,.534),.091,WOOD)
            m.hoop((.845*s,y,.369),.096,.034,SAND)
    for i in range(2):
        m.beam((.791,-5.61-.321*i,.131),(1.81,-7.39-i,.731),.036,WOOD,.009)
        m.beam((1.81,-7.39-i,.731),(1.81,-7.39-i,-.29),.006,WHITE)
        m.put(model('Float'),(1.81,-7.39-i,-.373),scale=.35)
    boxes=[((0,1.395,1.34),(3.81,.16,2.68)),((0,.862,.476),(1.87,.76,.952)),
           ((0,-4.41,.006),(1.84,5.97,.176)),((-1.347,.264,.51),(.61,.63,1.02))]
    for s in (-1,1):
        boxes.extend([((s*1.87,0,1.32),(.146,2.784,2.64)),((s*1.61,-1.34,1.17),(.442,.12,2.38))])
        for y in (-1.84,-4.71,-7.07):
            boxes.append(((.845*s,y,-.2),(.182,.182,1.47)))
    return m,boxes


def junk():
    m=Mesh()
    m.box((-1.72,.81,.974),(1,.854,1.948),'948b67',.125,turn(0,-.116))
    for j in range(3):
        m.box((-1.79,.356,.41+j*.504),(.81,.196,.091),'864732')
        m.box((1.59,.13+.132*j,.631),(.991,.084,1.57),['a25432',IRON,STEEL][j],rot=turn(0,.27, .362))
    m.box((-1.201,.15,.864),(.103,.824,1.66),'b27a47',rot=turn(.46))
    m.box((0,1.54,.373),(.975,.648,.746),INK)
    m.box((0,1.224,.391),(.798,.094,.595),MINT,.044,turn(0,.094))
    m.beam((0,1.54,.721),(.298,1.54,1.094),.023,IRON)
    for j in range(3):
        m.put(model('Tyre'),(-1.618,-1.021+j*.383,0),scale=.886)
        m.put(model('Pallet'),(1.398,1.689,j*.224))
    m.put(model('Hammer'),(1.44,1.71,.658))
    return m,[((-1.653,.65,1),(1.08,1.22,2)),((0,1.54,.37),(.978,.647,.74)),((1.58,.44,.66),(1.13,.685,1.32))]


def glade():
    m=Mesh()
    for i in range(23):
        x,y=2.62*cos(i*2.4),2.52*sin(i*2.4)
        z=height(-29+x,-2+y)-height(-29,-2)
        m.ball((x,y,z),(.64,.457,.167),'618435',8,rough=.151)
        m.put(model(['Amanita','Bloom','Fern','Cep'][i%4]),(x,y,z+.046),turn(i),.57+.32*sin(i))
    for x,y,s in [(-1.6,.84,3.091),(-.871,1.43,2.153),(1.56,1.28,2.81)]:
        cap=Mesh()
        cap.put(model('Amanita'),(0,0,0))
        for p,n,c,f in cap.parts:
            if c[0,0]>145:c[:,3]=87
        m.put(cap,(x,y,height(-29+x,-2+y)-height(-29,-2)-.14),scale=s)
    m.beam((-2,-1.041,.131),(-.42,-1.991,.186),.246,WOOD)
    return m,[((x,y,.631),(.611,.61,1.38)) for x,y in [(-1.6,.84),(-.871,1.43),(1.56,1.28)]]


def lookout():
    m=Mesh()
    m.beam((0,.951,-.187),(0,.951,6.34),.557,WOOD,.391)
    for i in range(6):
        x,y=1.387*cos(i),.941+1.348*sin(i)
        m.beam((0,.95,4.76),(x,y,6.17),.247,WOOD,.127)
        m.ball((x,y,6.708+.47*sin(i*4)),(1.759,1.69,1.34),tint(GREEN,.89+.12*sin(i)),9,rough=.095)
    for i in range(14):m.box((0,(i-6.5)*.27,2.904),(4.38,.266,.192),PINE)
    for s in (-1,1):
        m.bar((0,.954,.746),(s*1.94,.941,2.831),.178,WOOD)
        m.box((s*2.103,0,3.521),(.109,3.88,1.041),WOOD)
        m.box((s*1.904,1.72,4.076),(.128,.128,2.197),PINE)
        m.box((s*1.904,-.069,4.076),(.128,.128,2.197),PINE)
        m.box((s*.971,.892,5.28),(2.17,2.336,.146),RED,rot=turn(0,s*.196))
    for j in range(7):m.box((0,1.789,3.15+j*.296),(4.104,.094,.283),PINE)
    m.put(model('Crate'),(1.316,.79,3.003))
    lantern(m,-1.789,.015,4.349)
    # Continuous ramp collision avoids step-offset differences between roles.
    for j in range(21):
        m.box((0,-1.89-(j+.5)*.21,2.924-j*.143),(1.352,.24,.122),WOOD)
    for s in (-1,1):
        m.beam((s*.66,-1.89,3.83),(s*.66,-6.32,.82),.037,SAND)
        for i in range(4):
            m.beam((s*.661,-1.89-i*1.47,3-i),(s*.661,-1.89-i*1.47,3.856-i),.044,PINE)
    m.beam((-1.24,-1.8,5.12),(-1.24,-1.8,.051),.041,SAND)
    m.beam((1.36,-1.76,5.184),(1.36,-8.51,2.162),.041,SAND)
    m.beam((1.36,-8.51,-.39),(1.36,-8.51,2.257),.086,WOOD)
    return m,[((0,.951,3.08),(.926,.93,6.18)),((0,0,2.901),(4.38,3.78,.198)),
              ((0,1.789,4.12),(4.104,.122,2.24)),((0,.92,5.21),(4,2.26,.158))]+[
              ((s*2.103,0,3.521),(.109,3.88,1.041)) for s in (-1,1)]


def build():
    for key,make in zip(SITES,[garden,mine,apiary,mill,fishery,junk,glade,lookout]):
        x,y=SITES[key]
        m,boxes=make()
        if make in (apiary,mill,fishery):
            boxes.append(((0,0,2.566),(4,3.52,.158)))
        place('Landmarks',key,x,y,m,collider=boxes)
    # The second boat is moored off the west side, outside the pier walking line.
    place('Pond','Moored skiff',-31.96,-14.603,'cover_boat_01',81,.739,z=-.369,mat='Float',collider='mesh')
    # Build the ramp from a single closed beveled slab along local north.
    from math import atan, hypot
    m=Mesh()
    m.box((0,-4.095,1.397),(1.353,hypot(4.41,3)+.21,.171),WOOD,.016,turn(0,0,atan(3/4.41)))
    place('Landmarks','Ramp',-11,4,m,z=0,collider='mesh')
    m=Mesh()
    for j in range(3):
        m.beam((-.57,-.41+j*.311,-.096),(.78,-.31+j*.311,.057),.114,WOOD,.086)
        m.put(model('Reed'),(.79-j*.71,.032,-.082),turn(j),.647)
    for i,(x,y) in enumerate([(-34,-17),(-25,-20),(-29,-25)]):
        place('Pond','Floating island '+str(i),x,y,m,angle=31*i,z=-.312,mat='Float')
