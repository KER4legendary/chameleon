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


def sleeve():
    # Normalized elbow-to-wrist axis. The view stretches only the fabric along this axis.
    m=Mesh()
    along=turn(0,0,-pi/2)
    m.profile((0,0,0),[(0,.095),(.21,.089),(.36,.091),(.43,.078),(.54,.081),
                       (.66,.073),(.69,.077),(.75,.066),(.9,.061),(1,.052)],'466354',16,along)
    for start,length,r,col in [(.42,.055,.083,'395649'),(.66,.042,.077,'314a43'),
                               (.74,.22,.076,'243e39'),(.77,.03,.077,'76916a'),
                               (.87,.095,.075,'63321f'),(.95,.025,.073,'dfa846')]:
        m.beam((0,start,0),(0,start+length,0),r,col,r-.003,n=16)
    m.ball((0,.93,.069),(.011,.026,.008),'eeae4d',10)
    return m


def hand(right):
    # Sculpt at rest around a vertical handle. The last transform puts the palm back
    # in the shaft's grip frame, shared by both hands and the third-person net.
    m=Mesh()
    side=1 if right else -1
    hide, pad, piping, shadow='a05430','c47a44','f4c783','5c301f'
    def at(x,y,z):
        return (side*x,y,z)
    wrist=at(.075,-.066,-.03)
    m.ball(wrist,(.058,.057,.055),shadow,14)
    m.beam(wrist,at(.043,-.021,-.007),.052,hide,.05,n=14)
    m.ball(at(.043,-.014,-.002),(.039,.046,.069),hide,18)
    # Back-of-hand reinforcement with a stitched edge, brass rivets and knuckle guards.
    m.box(at(.057,-.048,-.002),(.052,.026,.108),shadow,.012,turn(.53*side))
    m.box(at(.057,-.053,-.002),(.047,.021,.096),pad,.01,turn(.53*side))
    for j in range(6):
        z=-.04+.014*j
        m.beam(at(.051,-.071,z),at(.051,-.071,z+.006),.0014,piping,n=5)
    for z in (-.032,.03):
        m.ball(at(.071,-.059,z),.006,'fad474',8)
    # Four distinct bent fingers. Each fingertip returns around the far side of the wood.
    for j in range(4):
        z=.045-.029*j
        r=[.0155,.016,.0148,.013][j]
        pts=[at(x,y,z+dz) for x,y,dz in [
            (.053,.001,0),(.034,.031,0),(.003,.039,-.002),(-.025,.028,-.004),(-.035+.002*j,.004,-.007)]]
        for i,point in enumerate(pts):
            color=pad if i<2 else hide if i==2 else shadow
            m.ball(point,r,color,9)
            if i:m.beam(pts[i-1],point,r,color,n=9)
        m.ball(at(.059,.013,z),(.011,.017,.012),'874125',8,turn(side*.45))
    # Opposing thumb lies diagonally across the near face of the grip.
    thumb=[at(.045,-.039,-.041),at(.019,-.044,-.022),at(-.013,-.042,.010),at(-.033,-.027,.032)]
    for i,point in enumerate(thumb):
        m.ball(point,.021,hide,12)
        if i:m.beam(thumb[i-1],point,.021,hide,n=12)
    m.ball(at(-.02,-.054,.02),(.019,.009,.014),pad,10,turn(0,side*.73))
    m.beam(at(.018,-.064,-.013),at(-.005,-.063,.01),.0018,piping,n=5)
    mesh=Mesh()
    mesh.put(m,(0,0,0),turn(pi,0,pi/2))
    if not right:return mesh
    # +Y shaft, +Z opening in authoring space. Ferrules mark both grip positions.
    m=mesh
    brass, dark, wood='e2ad5c','334747','b26c35'
    m.beam((0,-.122,0),(0,.395,0),.021,wood,.017,n=18)
    for y in (-.122,-.079,.069,.094,.23,.293):
        m.beam((0,y,0),(0,y+.012,0),.023,brass,n=18)
    m.beam((0,.307,0),(0,.386,0),.024,dark,.021,n=18)
    for s in (-1,1):
        m.beam((0,.346,0),(.08*s,.391,0),.011,brass,n=8)
    def ring(a,r,offset):
        return (r*cos(a),.54+r*sin(a)+offset*.29,offset)
    m.hoop((0,.54,0),.17,.012,brass,n=40,sides=8)
    m.hoop((0,.54,-.009),.168,.006,dark,n=40)
    levels=[(.168,0),(.157,-.052),(.131,-.109),(.099,-.158),(.061,-.196),(.011,-.219)]
    for i,(r,d) in enumerate(levels[:-1]):
        for j in range(16):
            a=tau*(j+(i%2)*.5)/16
            if i==0:
                m.ball(ring(a,r,0),.009,'fff0bf',7)
            for s in (-1,1):
                m.beam(ring(a,r,d),ring(a+s*tau/32,*levels[i+1]),.0024,'e0d9b3',n=4)
    m.ball((0,.476,-.219),.014,'a87c4b',9)
    return m


def fields():
    lines=[]
    for field,name,mesh in [('_photoBody','Field camera',camera()),('_flash','Shutter flash',flash()),
                            ('_glove','Hunter glove',hand(False)),('_handNet','Hunter hand net',hand(True)),
                            ('_sleeve','Hunter sleeve',sleeve())]:
        u.asset(name,mesh)
        lines.append('  '+field+': '+u.assets[name]+'\n')
    return ''.join(lines)
