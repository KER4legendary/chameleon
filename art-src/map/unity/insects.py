"""Small camp flies. Each perch is serialized once. Clients animate the same three shared meshes."""
from math import hypot, sin, cos, tau
from geometry import Mesh, turn
from land import height, free, bank, ravine
import unity_scene as u


def perches():
    from clearance import available
    # The first ten spots form a short trail by the five chameleon starts.
    points=[(-26,33),(-22,30),(-31,-10),(-27,-8),(-31,-34),(-27,-31),
            (25,-29),(22,-26),(33,24),(36.76,18.42),
            (-34,20),(-26,12),(-21,20),(-12,23),(-9,33),(-2,35),
            (-12,14),(-6,13),(2,13),(9,20),(4.35,28.1),(-5.45,23.05),
            (19,29),(26,32),(39,7),(27,9),(20,18),(22,1),(29,-9),(38,-15),
            (-34,3),(-17,5),(-8,2),(2,4),(8,-3),(-4,-9),(-14,-6),(-16,-16),
            (-5,-22),(4,-17),(15,-15),(25,-18),(10,-29),(-10,-33),
            (-16,-39),(3,-40),(18,-39),(30,-41),(39,-36),(37,-25)]
    found=[]
    for i,(x,y) in enumerate(points):
        for step in range(289):
            r=.34*((step+7)//8)
            a=tau*step/8+.27*int(step/8)
            u0,v=x+r*cos(a),y+r*sin(a)
            if not available(u0,v,.67) or not free(u0,v,.86) or min((hypot(px-u0,py-v) for px,py,pz in found),default=100)<3.15:continue
            if (v<-8 and bank(u0,v)<1.9) or (5<u0<23 and v>-10 and ravine(u0,v)[0]<2.7):continue
            z=height(u0,v)
            if any(abs(height(u0+dx,v+dy)-z)>.51 for dx,dy in [(1,0),(0,1),(-1,0),(0,-1)]):continue
            found.append((u0,v,z+.76+.045*(i%4)))
            break
        else:raise ValueError(('blocked fly',x,y))
    return found


def script():
    m=Mesh()
    dark='1b2c39'
    m.ball((0,-.041,0),(.085,.126,.084),dark,10)
    m.ball((0,-.071,.004),(.089,.070,.087),'ffc12f',10,glow=154)
    m.ball((0,-.131,0),(.059,.046,.057),'ffea66',8,glow=224)
    m.ball((0,.062,.007),(.091,.077,.081),'244153',10)
    for s in [-1,1]:
        m.ball((.058*s,.094,.025),(.049,.05,.058),'ef5735',8,glow=90)
        m.ball((.067*s,.135,.043),.016,'ffffc5',6,glow=218)
        m.beam((.028*s,.087,.07),(.061*s,.115,.118),.007,dark,n=5)
        m.ball((.061*s,.115,.118),.012,'ffd94c',6,glow=186)
        for j in [-1,1]:
            m.beam((s*.052,j*.04,-.01),(s*.098,j*.064,-.074),.008,dark,n=5)
    u.asset('MeadowFly',m)
    m=Mesh()
    m.ball((.104,-.041,0),(.119,.061,.012),'a0ece5',8,turn(-.37),glow=143)
    m.ball((.133,-.031,.006),(.069,.024,.009),'ecffff',8,turn(-.28),glow=195)
    u.asset('FlyWing',m)
    m=Mesh()
    m.beam((0,0,0),(0,1,0),.018,'ee5772',.012,n=7)
    m.ball((0,1,0),(.033,.035,.033),'ff95a0',8)
    u.asset('TongueTip',m)
    return u.script('Camouflage/FlyHunt',
        '  _body: '+u.assets['MeadowFly']+'\n  _wing: '+u.assets['FlyWing']+
        '\n  _tongue: '+u.assets['TongueTip']+'\n  _paint: '+u.material('Paint')+
        '\n  _spots:\n'+''.join('  - '+u.vec(p)+'\n' for p in perches()))
