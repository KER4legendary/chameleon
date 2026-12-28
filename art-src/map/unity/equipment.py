"""Small vertex-coloured meshes for actions. Y is forward, Z up, dimensions in metres."""
from math import cos, sin, tau, pi
import unity_scene as u
from geometry import Mesh, turn


def camera():
    m = Mesh()
    dark, teal, brass = '152532', '168582', 'ffb53c'
    cream, red = 'ffedb9', 'f04436'
    m.box((0,0,0),(.72,.19,.355),teal,.052)
    for z in (-.148,.148):
        m.box((0,0,z),(.727,.201,.066),brass,.019)
    for side in (-1,1):
        x=.327*side
        m.box((x,.01,0),(.104,.214,.296),dark,.042)
        for z in (-.074,0,.074):
            m.box((x,.11,z),(.088,.032,.024),'41616a',.01)
        # Rear hand grips and red strap lugs.
        m.box((side*.103,-.113,-.035),(.064,.061,.142),dark,.023)
        m.hoop((side*.39,0,.084),.044,.012,red,turn(0,0,pi/2))
    m.beam((.302,0,.174),(.302,0,.226),.048,red,n=16)
    # A huge telescopic lens with a flared hood.
    front=turn(0,0,-pi/2)
    for a,b,r,end,c in [(.09,.137,.164,.164,dark),(.137,.16,.152,.147,cream),
                        (.16,.247,.134,.125,dark),(.247,.27,.15,.15,brass),
                        (.27,.349,.145,.186,dark),(.349,.366,.189,.189,brass),
                        (.366,.375,.168,.168,dark)]:
        m.beam((0,a,-.013),(0,b,-.013),r,c,end,n=26)
    for i in range(4):
        m.hoop((0,.169+i*.021,-.013),.135-.002*i,.009,'41616a',front,24)
    m.ball((0,.377,-.013),(.143,.039,.143),'214383',24)
    m.ball((0,.394,-.013),(.106,.038,.106),'188ab3',20)
    m.ball((.017,.416,-.021),(.072,.023,.072),dark,18)
    m.ball((-.047,.43,.042),(.038,.011,.029),'d4fcff',10,glow=200)
    m.ball((-.079,.42,-.01),.013,'ffffff',8,glow=255)
    # Cross-eyed viewfinders, one higher than the other.
    for side in (-1,1):
        x=.207*side
        z=.193+.022*side
        m.ball((x,0,z),.105,dark,16)
        m.ball((x,.046,z),.094,cream,16)
        m.ball((x-.037*side,.125,z-.012),.049,dark,14)
        m.ball((x-.037*side-.015,.165,z+.005),.014,'ffffff',8,glow=155)
    # Pop-up flash. Keep the centre of the diffuser in sync with WorldEffects.DrawCamera.
    m.box((0,0,.226),(.1,.085,.12),dark,.012)
    m.box((0,0,.316),(.245,.148,.154),red,.033)
    m.box((0,.074,.316),(.216,.022,.119),dark,.009)
    m.box((0,.089,.316),(.188,.014,.091),'fffbd7',.006,glow=165)
    # A very pleased face on the back of the camera, visible to the photographer.
    m.box((0,-.076,.316),(.178,.019,.106),dark,.008)
    for x in (-.046,.046):
        m.box((x,-.089,.332),(.019,.01,.036),'8effc6',.004,glow=205)
    for i in range(-2,3):
        m.box((.017*i,-.089,.289+.003*i*i),(.018,.009,.012),'8effc6',.003,glow=205)
    for x in (-.238,.238):
        for i,c in enumerate([red,cream,brass]):
            m.beam((x,-.095,.079-.074*i),(x,-.116,.079-.074*i),.024,c)
    return m


def flash():
    m = Mesh()
    m.ball((0,0,0),(.59,.29,.59),'ffffff',16,glow=255)
    for j in range(16):
        a = tau*j/16
        r = 1.94 if j%4==0 else 1.51 if j%2==0 else .97
        m.beam((0,0,0),(r*cos(a),0,r*sin(a)),.26,'fffbd8' if j%2==0 else 'ffb326',.008,n=6,glow=255)
        if j%2:
            x,z=1.38*cos(a),1.38*sin(a)
            for dx,dz in ((.13,0),(0,.2)):
                m.ball((x,0,z),(.034+dx,.033,.034+dz),'fff4b0',6,glow=255)
    return m


def hand(right):
    m = Mesh()
    sign = 1 if right else -1
    # Origin is the centre of the shaft. Both gloves live in the same forward frame.
    # The left sleeve runs back across the chest from the forward grip.
    leather, seam, lining = '884224', 'e7ae6a', '502819'
    sleeve = (.14,-.265,-.26) if right else (-.52,-.41,-.32)
    cuff = (sign*.09,-.082,-.066)
    wrist = (sign*.053,-.017,-.027)
    m.beam(sleeve,cuff,.092,'36554b',.067,n=16)
    m.ball(cuff,.079,'36554b',12)
    m.beam(cuff,wrist,.079,'203c36',.072,n=16)
    for t,col in [(.1,'4c7161'),(.24,'21352f'),(.78,'b68a44'),(.92,'dbad5e')]:
        def edge(u):return tuple(a+(b-a)*u for a,b in zip(cuff,wrist))
        m.beam(edge(t),edge(t+.09),.079-.005*t,col,n=16)
    # Padded palm, reinforcement panel, brass snap and stitched edging.
    m.ball((sign*.043,0,-.008),(.035,.077,.054),leather,16)
    m.ball((sign*.063,0,.008),(.017,.062,.041),lining,12)
    m.ball((sign*.075,-.029,.026),(.008,.012,.012),'d5a24d',10)
    for j in range(7):
        y=-.043+.013*j
        m.beam((sign*.066,y,.041),(sign*.066,y+.006,.041),.0018,seam,n=5)
    # Each padded finger wraps over the top, then around the far side of the handle.
    for j in range(4):
        y=.042-.028*j
        r=.0148-.0006*j
        points=[(sign*x,y+i*.001,z) for i,(x,z) in enumerate(
            [(.048,.019),(.021,.039),(-.012,.037),(-.034,.014),(-.031,-.013)])]
        for i,pos in enumerate(points):
            c=leather if i<3 else lining
            m.ball(pos,r,c,8)
            if i: m.beam(points[i-1],pos,r,c,n=8)
        m.beam((sign*.017,y-.008,.053),(sign*.017,y+.008,.053),.0016,seam,n=5)
    thumb=[(sign*.04,-.029,-.032),(sign*.01,-.008,-.041),
           (-sign*.014,.024,-.036),(-sign*.032,.045,-.019)]
    for i,pos in enumerate(thumb):
        m.ball(pos,.019,leather,10)
        if i:m.beam(thumb[i-1],pos,.019,leather,n=10)
    if not right:
        return m
    m.beam((0,-.14,0),(0,.467,0),.021,'b26c35',.017,n=16)
    for y in [-.135,-.082,.08,.157,.316,.38]:
        m.beam((0,y,0),(0,y+.014,0),.023,'e2ad5c',n=16)
    m.beam((0,.388,0),(0,.465,0),.025,'465854',.021,n=16)
    # XY ring opens upwards (+Z in authoring space), bag hangs below the rim.
    def ring(a,r,offset):
        return (r*cos(a),.65+r*sin(a),offset)
    m.hoop((0,.65,0),.20,.013,'db9749',n=36)
    m.hoop((0,.65,-.009),.197,.006,'674634',n=36)
    levels=[(.197,0),(.184,-.065),(.157,-.129),(.118,-.18),(.077,-.218),(.009,-.238)]
    for i,(r,d) in enumerate(levels[:-1]):
        for j in range(16):
            a=tau*(j+(i%2)*.5)/16
            for side in (-1,1):
                m.beam(ring(a,r,d),ring(a+side*tau/32,*levels[i+1]),.0028,'d4cda0',n=4)
    return m


def fields():
    lines=[]
    for field,name,mesh in [('_photoBody','Field camera',camera()),('_flash','Shutter flash',flash()),
                            ('_glove','Hunter glove',hand(False)),('_handNet','Hunter hand net',hand(True))]:
        u.asset(name,mesh)
        lines.append('  '+field+': '+u.assets[name]+'\n')
    return ''.join(lines)
