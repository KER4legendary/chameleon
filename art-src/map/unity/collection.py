"""Small hand-built props. All meshes rest on local z=0. One model per silhouette."""
from functools import lru_cache
from math import sin, cos, pi, tau
from geometry import Mesh, turn, tint
from village import BEAM as WOOD, IRON, GOLD, FRONT, lantern

RED='c84932'
BLUE='437c89'
GREEN='648e3b'
PINE='c38749'
WHITE='ffe7b0'
MINT='73b3a5'
INK='263743'
STEEL='989c99'
SAND='daaf6a'
SIDE=turn(0,pi/2)

NAMES = dict(
    Kettle='Чайник', Pan='Кастрюля', Boot='Сапог', Pillow='Подушка', Bucket='Ведро',
    Chair='Стул', Pack='Рюкзак', Lamp='Настольная лампа', Radio='Радио', Box='Коробка',
    Toy='Игрушечный робот', Quilt='Свёрнутый плед', Pot='Котелок', Mug='Кружка',
    Potatoes='Мешок картошки', Firewood='Связка дров', Seat='Складной стул', Flask='Термос',
    Bedroll='Спальный мешок', Case='Чемодан', Tin='Консервы', Lantern='Походный фонарь',
    Fuel='Канистра', Hammer='Молоток', Tools='Ящик инструментов', Axe='Топор', Coil='Катушка провода',
    Tyre='Покрышка', Tank='Баллон', Pallet='Поддон', Battery='Аккумулятор', Jack='Домкрат',
    Cone='Шишка', Fern='Папоротник', Amanita='Мухомор', Cep='Белый гриб', Leaves='Куча листьев',
    Bloom='Цветок', Driftwood='Коряга', Knoll='Кочка', Twigs='Куча веток', Lily='Кувшинка',
    Reed='Камыш', Pail='Рыболовное ведро', Basket='Корзина', Float='Поплавок', Net='Сеть',
    Pumpkin='Тыква', Cabbage='Капуста', Greens='Корзина овощей', Can='Лейка', Grain='Мешок зерна',
    Straw='Тюк соломы', Dummy='Пугало', Produce='Ящик овощей', Hive='Улей', Honey='Банка мёда',
    Smoker='Дымарь', Traffic='Дорожный конус', Torch='Фонарь', Helmet='Каска', Planter='Горшок',
    Cart='Вагонетка', Sawdust='Опилки', Milk='Бидон', Drum='Стальная бочка', Crate='Ящик')


def ring(n,r):
    for i in range(n):
        a=tau*i/n
        yield r*cos(a), r*sin(a), a


def arch(m,x,y,h,r,c):
    last=(x-r,y,h)
    for i in range(1,11):
        a=i*pi/10
        end=(x-r*cos(a),y,h+r*sin(a))
        m.beam(last,end,.021,c,n=6)
        last=end


@lru_cache(None)
def model(key):
    m=Mesh()
    ball,box,tube,disc,hoop=m.ball,m.box,m.beam,m.profile,m.hoop
    def body(shape,c,n=12):
        disc((0,0,0),shape,c,n)
    def band(z,r,c=GOLD,t=.018):
        hoop((0,0,z),r,t,c)
    def handle(z,w,c=WOOD):
        for s in (-1,1):
            tube((s*w,0,z),(s*w,0,z+.11),.027,c)
        tube((-w,0,z+.11),(w,0,z+.11),.033,c)
    if key in ('Bucket','Pail','Pot','Pan','Mug'):
        c=dict(Bucket=BLUE,Pail=MINT,Pot=IRON,Pan=RED,Mug=WHITE)[key]
        h=.36 if key in ('Pan','Pot') else .49
        r=.32 if key in ('Pan','Pot') else .265
        body([(0,r*.78),(.045,r*.85),(h-.03,r),(h,r*.96),(h-.04,r*.9),(.068,r*.72)],c)
        band(h,r,STEEL)
        band(.05,r*.86)
        if key=='Mug':
            hoop((r,0,.26),.153,.038,RED,FRONT)
            band(.42,r,RED)
        elif key=='Pan':
            for s in (-1,1): hoop((s*.36,0,.29),.088,.025,INK,FRONT)
            ball((0,0,h),(.31,.31,.06),STEEL)
            ball((0,0,h+.075),.056,INK)
        else:
            arch(m,0,0,h-.065,r+.018,INK)
            if key=='Pail':
                band(.3,.25,WHITE)
                tube((-.13,-.09,.08),(.19,.04,.57),.043,RED)
    elif key in ('Kettle','Can'):
        c=BLUE if key=='Kettle' else MINT
        body([(0,.19),(.06,.262),(.21,.291),(.36,.22),(.39,.17)],c)
        tube((.17,0,.13),(.47,0,.398),.103,c,.045)
        if key=='Can':
            tube((.46,0,.39),(.55,0,.48),.045,GOLD,.113)
            hoop((-.25,0,.24),.176,.031,INK,FRONT)
        else:
            disc((0,0,.39),[(0,.19),(.046,.16),(.07,.06)],GOLD)
            ball((0,0,.482),.045,INK)
            arch(m,0,0,.31,.205,WOOD)
    elif key=='Boot':
        box((0,-.08,.04),(.32,.54,.08),INK)
        ball((0,-.109,.141),(.164,.274,.123),WOOD)
        disc((0,.062,.1),[(0,.15),(.317,.16),(.383,.19),(.4,.14),(.32,.12)],WOOD)
        hoop((0,.062,.402),.171,.028,GOLD)
        for i in range(3): box((0,-.088,.216+i*.053),(.17,.032,.022),WHITE)
    elif key in ('Pillow','Bedroll','Quilt','Net','Coil'):
        if key=='Pillow':
            box((0,0,.134),(.74,.49,.268),WHITE,.13)
            box((0,0,.13),(.75,.5,.035),SAND,.016)
        elif key=='Bedroll':
            box((0,0,.115),(.73,1.52,.23),BLUE,.112)
            for i in range(6):box((0,-.61+.19*i,.203),(.69,.204,.122),MINT,.06)
            ball((0,.537,.19),(.36,.278,.154),SAND)
        else:
            c=dict(Quilt=RED,Net=GREEN,Coil=IRON)[key]
            tube((-.38,0,.23),(.38,0,.23),.23,c)
            for s in (-1,1):
                hoop((s*.24,0,.23),.236,.031,WOOD,SIDE)
                hoop((s*.383,0,.23),.136,.021,WHITE,SIDE)
                if key=='Coil':tube((s*.36,0,.23),(s*.41,0,.23),.295,PINE)
            if key!='Quilt':
                for i in range(11): hoop((.06*i-.3,0,.23),.232,.013,SAND if key=='Net' else RED,SIDE,10,4)
                if key=='Net':
                    for x,y,a in ring(9,.244):tube((-.37,x,.23+y),(.37,x,.23+y),.012,WHITE,n=5)
    elif key in ('Chair','Seat'):
        c=PINE if key=='Chair' else MINT
        for s in (-1,1):
            x=s*.285
            for sign in (-1,1):
                m.bar((x,sign*.285,0),(x,sign*(.24 if key=='Chair' else -.26),.52),.066,WOOD)
            m.bar((x,.23,.49),(x,.32,1.04),.064,WOOD)
            ball((x*1.12,0,.26),.043,STEEL)
        box((0,0,.52),(.644,.608,.098),c)
        box((0,.299,.92),(.61,.08,.24),c,rot=turn(0,0,-.184))
    elif key in ('Pack','Case','Tools','Box','Fuel','Battery','Radio','Toy'):
        c=dict(Pack=GREEN,Case=WOOD,Tools=RED,Box=SAND,Fuel=RED,Battery=INK,Radio=BLUE,Toy=GOLD)[key]
        w,d,h=dict(Pack=(.55,.37,.69),Toy=(.4,.28,.39),Fuel=(.44,.245,.59),
                   Radio=(.57,.225,.346),Battery=(.55,.39,.363)).get(key,(.763,.433,.485))
        box((0,0,h/2),(w,d,h),c,.114 if key=='Pack' else .046)
        if key in ('Tools','Case','Pack','Fuel','Radio'):handle(h-.013,w*.18,INK)
        if key in ('Tools','Case','Battery','Box'):
            box((0,0,h-.067),(w+.026,d+.03,.102),tint(c,1.13))
            for s in (-1,1):
                if key=='Battery':ball((s*.175,0,h),.049,RED if s<0 else STEEL)
                else:box((s*.253,0,h*.5),(.057,d+.046,h+.02),GOLD if key=='Box' else INK)
            box((0,-d*.52,h*.6),(.129,.043,.1),WHITE)
        if key=='Pack':
            box((0,-.2,.219),(.398,.145,.286),PINE,.065)
            box((0,-.178,.529),(.51,.083,.194),GREEN)
            for s in (-1,1):
                box((s*.145,-.223,.459),(.063,.053,.283),SAND)
                hoop((.142*s,.165,.353),.192,.031,WOOD,SIDE)
        if key=='Fuel':
            for s in (-1,1): m.bar((-.149,-.13,.14),(.149,-.13,.32+s*.17),.029,GOLD)
            tube((.149,0,.56),(.149,0,.65),.058,INK)
        if key=='Radio':
            for x,r in ((-.12,.13),(.141,.061)):
                tube((x,-.105,.172),(x,-.14,.172),r,INK)
                hoop((x,-.144,.172),r,.011,WHITE,FRONT)
            tube((.2,0,.32),(.306,0,.624),.012,STEEL)
        if key=='Toy':
            box((0,0,.484),(.48,.32,.266),RED)
            for s in (-1,1):
                ball((s*.098,-.163,.495),.053,WHITE)
                ball((s*.098,-.199,.495),.027,INK)
                ball((s*.24,0,.235),(.068,.095,.132),BLUE)
                box((s*.127,-.048,.025),(.188,.266,.11),BLUE)
            tube((0,0,.56),(0,0,.72),.018,INK)
            ball((0,0,.73),.061,GOLD)
    elif key in ('Lantern','Torch','Lamp'):
        if key=='Lantern': lantern(m,0,0,.314)
        else:
            body([(0,.184),(.059,.16),(.11,.055),(.4,.035)],INK)
            ball((0,0,.461),.118,'ffdb68',glow=172)
            if key=='Lamp':disc((0,0,.41),[(0,.257),(.274,.135)],'ee8646',14,glow=71)
            else:
                for h in (.344,.578):band(h,.132,IRON,.029)
                arch(m,0,0,.57,.131,WOOD)
    elif key in ('Flask','Tin','Honey','Tank','Milk','Smoker','Drum'):
        r,h,c=dict(Flask=(.124,.521,RED),Tin=(.15,.282,STEEL),Honey=(.16,.31,'e6911c'),
                   Tank=(.238,.96,BLUE),Milk=(.256,.676,STEEL),Smoker=(.167,.42,STEEL),Drum=(.397,.968,BLUE))[key]
        body([(0,r*.87),(.055,r),(h*.82,r),(h,r*(.62 if key in ('Tank','Milk','Honey') else .96))],c)
        band(.047,r,IRON)
        if key=='Tank':
            tube((0,0,h),(0,0,h+.137),.054,IRON)
            band(h+.133,.104,RED)
        elif key=='Smoker':
            tube((0,0,h),(.126,0,h+.21),r,.046)
            box((-.196,0,.203),(.117,.254,.32),WOOD,rot=turn(0,-.264))
        else:
            tube((0,0,h-.012),(0,0,h+.06),r*(.78 if key in ('Honey','Milk') else 1),GOLD if key=='Honey' else IRON)
            box((0,-r,h*.5),(r*1.2,.027,h*.33),WHITE)
            for i in range(2):band(h*(.23+.534*i),r,RED if key=='Tin' else GOLD)
    elif key in ('Hammer','Axe','Jack'):
        if key=='Jack':
            box((0,0,.042),(.55,.28,.084),IRON)
            for s in (-1,1):
                m.bar((0,0,.083),(s*.224,0,.26),.075,RED)
                m.bar((0,0,.436),(s*.224,0,.26),.075,RED)
            tube((-.333,0,.26),(.333,0,.26),.027,STEEL)
            box((0,0,.45),(.211,.178,.05),IRON)
        else:
            tube((-.438,0,.068),(.257,0,.068),.054,WOOD,.04)
            box((.213,0,.087),(.153,.372,.15),IRON)
            if key=='Axe':box((.201,.19,.087),(.278,.127,.158),STEEL)
            else:tube((.214,-.154,.083),(.214,-.238,.083),.082,STEEL)
    elif key=='Tyre':
        for y in (-.071,.071):hoop((0,y,.411),.312,.108,INK,FRONT,20)
        for x,z,a in ring(20,.405):box((x,0,.411+z),(.057,.29,.078),IRON,.013,turn(0,-a))
    elif key in ('Pallet','Crate','Produce','Hive','Cart'):
        if key=='Pallet':
            for j in range(3):box(((j-1)*.434,0,.076),(.115,.884,.152),WOOD)
            for j in range(6):box((0,(j-2.5)*.156,.173),(1.13,.14,.08),PINE)
        elif key=='Hive':
            for j,c in enumerate((BLUE,MINT,SAND)):
                box((0,0,.146+j*.251),(.82,.749,.253),c)
                box((0,-.378,.112+j*.251),(.27,.066,.059),INK)
            for s in (-1,1):box((s*.233,0,.864),(.544,.926,.088),RED,rot=turn(0,s*.389))
        else:
            cart=key=='Cart'
            z=.342 if cart else .036
            c=IRON if cart else PINE
            box((0,0,z),(.978,.721,.089),c)
            for s in (-1,1):
                for i in range(3):
                    box((0,.337*s,z+.094+i*.124),(.98,.062,.11),c)
                    box((.454*s,0,z+.094+i*.124),(.06,.673,.118),c)
                for t in (-1,1):
                    box((s*.415,t*.338,z+.194),(.085,.09,.416),STEEL if cart else WOOD)
                    if cart:tube((s*.304,t*.294,.188),(s*.304,t*.431,.188),.188,INK)
            if key=='Crate':box((0,0,.46),(1,.748,.073),PINE)
            if key=='Produce' or cart:
                for i in range(8):
                    ball((.206*(i%4-1.5),.22*(i//4-.5),z+.335),.137,STEEL if cart else [RED,GREEN,GOLD][i%3],8,rough=.1)
    elif key in ('Basket','Greens','Potatoes','Grain','Straw'):
        if key=='Straw':
            box((0,0,.314),(.98,.69,.628),SAND,.114)
            for s in (-1,1):box((s*.31,0,.316),(.043,.702,.635),WOOD)
        elif key in ('Potatoes','Grain'):
            body([(0,.245),(.11,.32),(.399,.348),(.59,.23),(.672,.263 if key=='Potatoes' else .108)],SAND,10)
            band(.552,.254,WOOD)
            if key=='Potatoes':
                for x,y,a in ring(6,.145):ball((x,y,.665),(.107,.102,.127),PINE,8,turn(a,.27))
            else: ball((0,0,.695),(.189,.16,.104),WHITE)
        else:
            body([(0,.213),(.31,.359),(.36,.352),(.29,.31),(.051,.19)],PINE)
            for i in range(5):band(.065+i*.069,.243+i*.029,SAND)
            arch(m,0,0,.32,.345,WOOD)
            if key=='Greens':
                for x,y,a in ring(7,.179): ball((x,y,.37),.117,RED if a>3 else GREEN)
    elif key in ('Cep','Amanita'):
        body([(0,.121),(.07,.154),(.36,.082),(.44,.114)],WHITE)
        ball((0,0,.409),(.314,.314,.087),SAND)
        ball((0,0,.482),(.335,.335,.188),RED if key=='Amanita' else '854424')
        if key=='Amanita':
            for x,y,a in ring(8,.233):ball((x,y,.613),(.051,.042,.024),WHITE,7,turn(a,.5))
            ball((0,0,.668),(.061,.061,.018),WHITE)
    elif key in ('Pumpkin','Cabbage'):
        for x,y,a in ring(9,.194):
            ball((x,y,.275),(.197,.155,.264),tint('f17e27' if key=='Pumpkin' else '83b453',1+.09*sin(3*a)),9,turn(a,.13))
        if key=='Pumpkin':tube((0,0,.426),(.053,0,.653),.075,GREEN,.045)
        else:ball((0,0,.351),(.26,.26,.26),'aaca60',10,rough=.12)
    elif key in ('Bloom','Lily','Reed','Planter','Fern'):
        h=.041 if key=='Lily' else .63
        if key=='Lily':ball((0,0,0),(.526,.471,.055),GREEN)
        if key=='Planter':body([(0,.153),(.271,.211),(.319,.227)],'b45b36')
        if key in ('Lily','Bloom'):
            if key=='Bloom':tube((0,0,0),(0,0,h),.026,GREEN)
            for x,y,a in ring(7,.144):
                ball((x,y,h+.068),(.141,.086,.055),WHITE if key=='Lily' else 'b579d7',7,turn(a,-.42))
            ball((0,0,h+.11),.104,GOLD)
        else:
            for x,y,a in ring(7,.372):
                if key=='Reed':
                    end=(x*.74,y*.74,.84+.257*sin(a*3))
                    tube((x*.26,y*.26,0),end,.028,GREEN,n=5)
                    tube(end,(end[0],end[1],end[2]+.272),.068,WOOD,n=6)
                elif key=='Fern':
                    tube((0,0,0),(x,y,.542),.017,GREEN,n=5)
                    for i in range(4):
                        k=.437+i*.179
                        for s in (-1,1):ball((k*x-s*y*.164,k*y+s*x*.164,k*.535),(.135,.047,.042),'5b9e46',6,turn(a+s*.82,-.42))
                else:ball((.52*x,.52*y,.406),(.228,.083,.066),GREEN,7,turn(a,-.533))
    elif key in ('Cone','Leaves','Knoll','Sawdust'):
        c=dict(Cone=WOOD,Leaves='94622c',Knoll='648536',Sawdust=SAND)[key]
        if key=='Cone':
            ball((0,0,.19),(.12,.12,.19),WOOD)
            for i in range(4):
                for x,y,a in ring(6,.093-.01*i):ball((x,y,.089+i*.073),(.076,.056,.059),PINE,6,turn(a,.53))
        else:
            ball((0,0,.094),(.492,.466,.151),c,9,rough=.17)
            for i,(x,y,a) in enumerate(ring(17,.328)):
                k=.52+.43*cos(i*4)
                ball((k*x,k*y,.262-.079*k),(.176,.099,.034),[GOLD,RED,PINE][i%3] if key=='Leaves' else tint(c,.82+.23*sin(i)),6,turn(a,.12))
    elif key in ('Firewood','Twigs','Driftwood'):
        if key=='Firewood':
            for y,z in ((-.12,.124),(.12,.124),(0,.322)):
                tube((-.39,y,z),(.39,y,z),.118,WOOD)
                tube((-.41,y,z),(-.39,y,z),.106,SAND)
            for s in (-1,1):hoop((s*.211,0,.195),.262,.027,GOLD,SIDE)
        elif key=='Twigs':
            for j in range(9):tube((-.386,.23*cos(j),.035+j*.011),(.396,.22*sin(j),.039+j*.011),.033,WOOD,.017,n=6)
        else:
            tube((-.56,0,.086),(.361,.081,.238),.09,WOOD,.16)
            tube((.19,.073,.22),(.52,-.193,.46),.077,WOOD,.028)
            tube((-.11,.034,.14),(-.173,.047,.409),.055,PINE,.025)
    elif key=='Dummy':
        tube((0,0,0),(0,0,1.58),.062,WOOD)
        tube((-.65,0,1.079),(.65,0,1.079),.054,WOOD)
        box((0,0,.94),(.467,.209,.542),BLUE)
        ball((0,0,1.431),.236,SAND)
        for s in (-1,1):
            box((s*.349,0,1.077),(.327,.167,.206),BLUE)
            ball((s*.085,-.219,1.444),.031,INK)
        disc((0,0,1.581),[(0,.384),(.049,.34),(.061,.23),(.167,.18)],PINE)
    elif key=='Helmet':
        ball((0,0,.105),(.273,.251,.2),GOLD)
        ball((0,-.091,.084),(.295,.292,.039),GOLD)
        box((0,0,.198),(.064,.493,.234),GOLD)
    elif key in ('Traffic','Float'):
        if key=='Traffic':box((0,0,.046),(.516,.516,.092),INK)
        else:tube((0,0,0),(0,0,.641),.021,INK)
        body([(.082,.2 if key=='Traffic' else .044),(.267,.14),(.565,.048)],'ec5f32')
        disc((0,0,.279),[(0,.151),(.127,.109)],WHITE)
    else:
        raise KeyError(key)
    bottom=min(p[:,2].min() for p,n,c,f in m.parts)
    for p,n,c,f in m.parts:p[:,2]-=bottom
    return m
