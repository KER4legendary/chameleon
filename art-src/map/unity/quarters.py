"""Interior, fire pit, joinery and travelling gear. Moving leaves are independent pivots."""
from math import sin, cos, pi
from geometry import Mesh, turn
from collection import model, WOOD, PINE, INK, WHITE, GOLD, STEEL, MINT, BLUE, GREEN, RED, IRON, SAND, FRONT
from land import place, height
from village import box_collider


def tent_kit(m,trim):
    for s in (-1,1):
        for j in range(4):
            m.beam((s*(.53+.31*j),-1.84,1.79-.38*j),(s*(.5+.31*j),1.85,1.84-.38*j),.031,trim)
        for t in (-1,1):
            m.beam((s*1.49,t*1.64,.52),(s*2.35,t*1.76,.03),.023,SAND)
            m.beam((s*2.35,t*1.76,-.15),(s*2.35,t*1.76,.21),.041,WOOD)
        m.box((s*1.02,0,.043),(1.05,3.54,.064),INK)
        m.put(model('Bedroll'),(s*.95,.224,.076),scale=1.1)
    m.put(model('Pack'),(.92,-1.23,.063),scale=.87)
    m.put(model('Boot'),(-1,-1.19,.06))
    m.put(model('Box'),(0,1.46,.01))
    m.put(model('Flask'),(-.623,-1.17,.063),scale=.72)


def table(m,x,y,h):
    m.box((x,y,h-.05),(1.87,.76,.1),PINE)
    for dx in (-.79,.79):
        for dy in (-.27,.27):m.box((x+dx,y+dy,h/2),(.083,.088,h),WOOD)


def awning(m,w,d,z=2.57):
    for s in (-1,1):
        for t in (-1,1):
            m.box((s*w/2,t*d/2,z*.5),(.122,.122,z),WOOD)
            m.bar((s*w/2,t*d/2,z-.57),(s*(w*.5-.43),t*d/2,z-.12),.096,PINE)
        m.box((s*w/2,0,z-.112),(.166,d+.52,.16),WOOD)
    for i in range(9):
        m.box(((i-4)*(w+.56)/9,0,z),((w+.57)/9,d+.55,.141),RED if i%2 else 'b54c32',.033,turn(0,0,.065))


def string_lights(m,a,b,h):
    def p(i):return (a+i*(b-a)/12,0,h-.51*sin(i*pi/12))
    for i in range(12):
        m.beam(p(i),p(i+1),.019,INK,n=5)
        x,y,z=p(i)
        m.ball((x,0,z-.098),(.081,.081,.123),[GOLD,MINT,WHITE,RED][i%4],7,glow=210)


def camp():
    m=Mesh()
    for i in range(13):
        a=i*2.4
        m.beam((.72*cos(a),.72*sin(a),.19),(.17*cos(a),.17*sin(a),.26),.125,'382828')
        m.ball((.653*cos(a),.653*sin(a),.271),(.093,.066,.059),'ff5b21',7,glow=241)
    m.beam((-.687,0,2.284),(.687,0,2.284),.053,IRON)
    m.beam((0,0,1.69),(0,0,1.732),.403,'ed8b2f',n=19)
    for s in (-1,1): m.beam((s*.422,0,1.61),(0,0,2.24),.029,INK)
    place('Camp','Embers and stew',0,18,m)
    m=Mesh()
    awning(m,3.48,1.92,2.79)
    for i in range(4):
        m.box(((i-1.5)*.49,.89,1.29),(.47,.065,1.72),PINE)
    for i in range(5):
        x=i*.346-.69
        m.beam((x,.791,1.5),(x,.791,1.985),.019,STEEL)
        m.beam((x,.789,1.448),(x,.789,1.638),.051,RED if i%2 else GOLD)
        m.ball((x,.782,1.743),.039,INK)
    m.box((1.22,.911,1.638),(.286,.081,1.214),STEEL)
    for i in range(11):m.box((1.063,.908,1.1+i*.091),(.099,.064,.076),STEEL,rot=turn(0,.71))
    m.put(model('Coil'),(-1.164,.413,1.27),scale=.65)

    m.put(model('Tools'),(-.1,-.11,0))
    for i in range(17):
        m.box((1.34*cos(4.2*i),-.79-.347*sin(i),.031),(.173,.06,.021),SAND,rot=turn(i))
    place('Camp','Tool shelter',12,18,m,-10,collider='mesh')
    m=Mesh()
    for x in (-3,3):m.beam((x,0,-.17),(x,0,3.04),.086,WOOD)
    string_lights(m,-3,3,3)
    place('Camp','Festival bulbs',-.4,13.2,m,angle=-6)
    m=Mesh()
    for i in range(16):
        x,y=.16*(-1)**i+2.17*sin(i*.112),8.43+i*.422
        m.box((x,y,height(x,y)+.016),(.14,.258,.019),'91633f',rot=turn(-.37+.11*(-1)**i))
        m.box((x-.047,y-.16,height(x,y)+.014),(.12,.068,.017),'91633f')
    place('Camp','Boot prints',0,0,m,z=0,shadows=False)


def room():
    # Keep the central rug, door sweep and the four original targets unobstructed.
    m=Mesh()
    table(m,0,0,.918)
    m.box((-.474,0,.936),(.52,.324,.038),SAND)
    m.ball((-.474,0,1.04),(.221,.134,.109),'c47b36')
    for i in range(3):m.ball((-.563+i*.085,0,1.132),(.023,.097,.022),WHITE)
    for i in range(4):
        m.profile((-.073,-.1,.924+i*.027),[(0,.089),(.052,.15)],WHITE)
        m.ball((-.073+.063*cos(i),-.1+.058*sin(i),1.099),.059,RED if i%2 else GREEN)
    m.beam((-.071,.243,.916),(-.071,.243,1.17),.081,GREEN)
    m.beam((-.071,.243,1.1),(-.071,.243,1.284),.042,GREEN)
    for j in range(2):
        x=(j-.5)*.41
        m.beam((x,.242,2.14),(x,.242,2.52),.023,WOOD)
        m.beam((x,.22,2.103),(x,.28,2.103),.184,IRON)
    place('Interior','Kitchen',2.147,26.695,m,-90,z=.3,collider=box_collider(1.87,.76,.916))
    m=Mesh()
    m.box((0,0,.337),(.474,.465,.674),WOOD)
    for h in (.177,.481):
        m.box((0,-.231,h),(.396,.061,.23),PINE)
        m.ball((0,-.283,h),.037,GOLD)
    for j in range(3):m.box((0,0,.704+j*.05),(.39,.207,.051),[MINT,INK,RED][j],rot=turn(j*.209))
    place('Interior','Bedside drawers',-.958,26.635,m,z=.30,collider=box_collider(.474,.465,.816))
    m=Mesh()
    for i in range(4):
        m.ball((.12*i-.18,-.21+.182*i,.62),(.363,.068,.058),'bc4732',8,turn(i*.24))

    place('Interior','Wool folds',-1.87,26.072,m,z=.30)
    # A roll-up panel never sweeps through the room. A player can stand behind it.
    m=Mesh()
    for s in (-1,1):m.box((s*.501,0,1.159),(.084,.87,2.32),WOOD)
    m.box((0,-.398,1.159),(1.04,.086,2.314),INK)
    m.box((0,0,2.247),(1.136,.955,.178),PINE)
    m.box((0,.384,1.884),(.996,.113,.622),PINE)
    for x in (-.194,.194):m.ball((x,.453,1.88),.038,GOLD)
    walls=[((s*.501,0,1.159),(.084,.87,2.32)) for s in (-1,1)]
    walls+=[((0,-.398,1.159),(1.04,.086,2.314)),((0,0,1.986),(1,.87,.788))]
    place('Interior','Wardrobe',-1.948,23.552,m,z=.3,collider=walls)
    m=Mesh()
    for i in range(8):m.box((0,0,.098+i*.196),(.924,.081,.197),PINE if i%2 else 'ab6c39',.021)
    m.box((0,.073,.74),(.229,.072,.062),GOLD)
    place('Interior','Wardrobe panel',-1.948,23.996,m,z=.3,collider=box_collider(.92,.08,1.57))
    for i,x in enumerate((-.47,.086,.642)):
        m=Mesh()
        m.box((0,0,0),(.534,.255,.142),WOOD)
        m.box((0,-.139,0),(.521,.047,.142),PINE)
        m.ball((0,-.192,0),.035,GOLD)
        m.box((0,0,.073),(.31,.18,.018),WHITE)
        place('Interior','Letter drawer '+str(i),x,27.757,m,z=1.002)
    m=Mesh()
    for s in (-1,1):
        for v in (-1,1):m.box((0,s*.341,v*.294),(.075,.647,.531),'ffe5a0',glow=67)
    m.box((0,0,0),(.118,1.429,.064),WOOD)
    m.box((0,0,0),(.118,.058,1.191),WOOD)
    place('Interior','Sliding sash',2.647,26.649,m,z=2.094,collider=[((0,0,0),(.098,1.42,1.19))])
    # A shallow food cupboard over the trunk. The tambour retracts into the top rail.
    m=Mesh()
    for h in (0,.432,.871):m.box((0,0,h),(.434,1.165,.056),PINE)
    for s in (-1,1):m.box((0,s*.556,.436),(.433,.063,.862),WOOD)
    m.box((.195,0,.433),(.038,1.09,.842),INK)
    for row in (0,1):
        for j in range(4):
            y=(j-1.5)*.24
            z=row*.432+.046
            m.beam((0,y,z),(0,y,z+.285),.102,[MINT,RED,WHITE,GREEN][(j+row)%4])
            m.beam((0,y,z+.285),(0,y,z+.327),.093,GOLD)
            m.box((-.095,y,z+.158),(.018,.137,.073),SAND)
    place('Interior','Kitchen shelves',2.354,24.778,m,z=1.547)
    m=Mesh()
    for j in range(9):m.box((0,0,.05+j*.095),(.055,1.07,.091),PINE if j%2 else WOOD,.013)
    m.box((-.037,0,.088),(.066,.306,.054),GOLD)
    place('Interior','Kitchen shutter',2.101,24.778,m,z=1.552)
    for name,length,c in [('Minute',.221,INK),('Hour',.151,RED)]:
        m=Mesh()
        m.bar((0,0,0),(0,0,length),.026,c)
        place('Interior',name,1.84,23.183,m,z=2.264)
    m=Mesh()
    for i in range(3):
        m.hoop((i*.19,0,0),.039,.012,GOLD,FRONT)
        m.box((i*.19,0,-.082),(.024,.022,.129),GOLD)
        m.box((i*.19+.027,0,-.132),(.074,.029,.035),GOLD)
    place('Interior','Key hooks',-1.02,24.126,m,z=1.65)
