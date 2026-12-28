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
    leather, seam = '803e27', 'db9253'
    m.beam((sign*.115,-.27,-.157),(0,-.038,-.014),.082,'395547',.065,n=12)
    m.beam((sign*.024,-.093,-.055),(0,-.04,-.019),.073,'213b36',.072,n=12)
    m.beam((sign*.007,-.055,-.032),(0,-.04,-.019),.074,'9d914e',.071,n=12)
    m.ball((0,0,0),(.065,.09,.061),leather,12)
    for j in range(4):
        z=.045-.027*j
        x=sign*(.008-.006*j)
        m.beam((x+sign*.042,.031,z),(x-sign*.024,.071,z+.002),.018,leather,.016,n=8)
        m.ball((x-sign*.024,.071,z+.002),(.016,.017,.016),seam)
    m.beam((-sign*.04,-.012,-.018),(-sign*.047,.045,.039),.026,leather,.022)
    if not right:
        return m
    # Offset hoop and taper the bag away from the reticle.
    m.beam((0,-.128,-.046),(0,.39,.151),.019,'ad6530',.016,n=12)
    for i in range(5):
        d=.097+.012*i
        m.beam((0,d,d*.38),(0,d+.01,d*.38+.004),.021,'e6b560')
    m.beam((0,.34,.132),(0,.428,.166),.025,'465854',.021)
    rot=turn(0,0,.96)
    def ring(a,r,offset):
        return rot @ [r*cos(a),r*sin(a),offset]+[0,.506,.32]
    m.hoop((0,.506,.32),.187,.014,'db9749',rot,24)
    levels=[(.182,0),(.168,-.065),(.147,-.129),(.118,-.18),(.077,-.218),(.009,-.238)]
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
