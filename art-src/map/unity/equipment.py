"""Small vertex-coloured meshes for actions. Y is forward, Z up, dimensions in metres."""
from math import cos, sin, tau
import unity_scene as u
from geometry import Mesh, turn


def camera():
    m = Mesh()
    dark, teal, brass = '152532', '305059', 'f2b44d'
    m.box((0,0,0),(.235,.083,.132),teal,.016)
    m.box((0,0,.052),(.238,.088,.029),'d4d7b8',.008)
    for x in (-.099,.099):
        m.box((x,.008,-.009),(.044,.094,.115),dark,.012)
    m.box((0,-.045,-.007),(.136,.008,.083),dark)
    m.box((0,-.051,-.007),(.118,.005,.066),'59afa3',glow=72)
    m.box((.008,0,.074),(.081,.058,.046),dark)
    m.box((.008,.031,.076),(.067,.009,.027),'fffadc')
    m.beam((.084,0,.066),(.084,0,.079),.016,'cb452c')
    for z,r,c in [(.05,.057,brass),(.071,.052,dark),(.089,.047,teal),(.094,.042,brass),(.098,.036,dark)]:
        m.beam((0,.036,-.007),(0,z,-.007),r,c,n=18)
    m.ball((0,.099,-.007),(.03,.009,.03),'306393',14)
    m.ball((-.009,.109,.004),.008,'baf9ff',7,glow=140)
    return m


def flash():
    m = Mesh()
    m.ball((0,0,0),.78,'fffde1',10,glow=255)
    for j in range(10):
        a = tau*j/10
        r = 1.8 if j%2 else 1.35
        m.beam((0,0,0),(r*cos(a),0,r*sin(a)),.28,'ffedb9',.01,n=5,glow=255)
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
