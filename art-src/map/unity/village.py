"""Joinery, props and set dressing for the camp."""
from geometry import Mesh, turn, pick, rand, tint, cos, sin, tau, pi, hypot, V, atan2
from land import place, height, creek
from woods import stone

PLANK=['aa6735','b97c41','a86638','c28a49','a9642e']
BEAM='714028'
EDGE='66361f'
IRON='494047'
STEEL='7a7772'
GOLD='e2a344'
GLOW='ffb32a'
RED='c33b20'
FRONT=turn(0,0,pi/2)


def box_collider(x,y,h):
    return [((0,0,h*.5),(x,y,h))]


def lantern(m,x,y,z):
    m.box((x,y,z),(.32,.33,.51),GLOW,.05,glow=252)
    for s in (-1,1):
        m.box((x,y,z+s*.27),(.45,.44,.087),IRON)
        m.beam((x+s*.15,y-.16,z-.27),(x+s*.15,y-.16,z+.27),.027,IRON,n=5)
    m.hoop((x,y,z+.38),.107,.023,IRON,FRONT,9)


def door(m,y,h,w=1.6):
    m.box((0,y,h*.48),(w,.27,h),EDGE)
    for j in range(5):
        m.box(((j-2)*w*.19,y-.15,h*.48),(w*.18,.12,h*.96),pick(PLANK),.036)
    for s in (-1,1):
        m.box((s*(w*.5+.07),y-.07,h*.49),(.19,.36,h*1.04),BEAM)
        m.box((0,y-.22,h*(.5+s*.31)),(w,.09,.16),BEAM)
        m.box((-w*.33,y-.295,h*(.5+s*.31)),(.45,.067,.11),IRON)
    m.box((0,y-.11,h+.09),(w+.59,.42,.26),pick(PLANK))
    m.ball((w*.32,y-.33,h*.47),.115,GOLD)
    lantern(m,w*.5+.48,y-.36,h*.77)


def cabin():
    m=Mesh()
    for i in range(9):
        z=.21+i*.4
        for sign in (-1,1):
            m.beam((sign*2.82,-2.54,z),(sign*2.82,2.52,z),.246,pick(PLANK),n=10)
            m.beam((sign*1.16,-2.24,z),(sign*3.11,-2.24,z),.243,pick(PLANK))
        m.beam((-3,2.26,z),(3,2.26,z),.24,pick(PLANK))
    m.box((0,.61,1.8),(5.5,3.8,3.6),BEAM)
    for s in (-1,1):
        m.box((s*2.03,-2.498,1.91),(1.34,.12,1.43),EDGE)
        for u in (-1,1):
            for v in (-1,1):
                m.box((s*2.03+u*.284,-2.57,1.91+v*.317),(.49,.089,.54),'ffb230',glow=226)
        m.box((s*2.03,-2.63,1.19),(1.52,.38,.16),BEAM)
    door(m,-1.34,2.49)
    for i in range(3):
        m.box((0,-2.11-i*.51,.25-.091*i),(2.39,.65,.19),pick(PLANK))
    for j in range(5):
        m.box((0,0,3.55+.326*j),(6.1-j*.99,5.21,.39),pick(PLANK))
    # Curved gable. Each course of red shingles overlaps the one below it.
    for sign in [-1,1]:
        for j in range(7):
            x0,x1=.5*j,.5*(j+1)
            def roof(x): return 5.32-.21*x-.092*x*x
            a,b=roof(x0),roof(x1)
            rot=turn(0,sign*atan2(a-b,.5))
            m.box((sign*(x0+.25),0,(a+b)*.5),(.75,5.97,.27),BEAM,.067,rot)
            for k in range(8):
                m.box((sign*(x0+.25),-.01+(k-3.5)*.732,(a+b)*.5+.18),
                      (hypot(a-b,.5)+.057,.72,.19),pick(['b45834','ae4c30','a0472e','c26740']),.051,rot)
    m.beam((0,-3.04,5.52),(0,3.04,5.52),.16,'7b3626')
    for i in range(5):
        m.box((-1.86,.94,4.87+i*.319),(.81,.8,.324),pick(['88736a','a18c7c','93796f']))
    m.box((-1.86,.94,6.43),(1.06,1.04,.24),STEEL)
    m.box((-1.86,.94,6.558),(.57,.53,.04),'372b29')
    place('Camp','Log cabin',0,25,m,collider=[((0,.62,1.86),(5.95,3.77,3.88))]+
          [((s*2.04,-1.85,1.85),(1.77,1.51,3.85)) for s in (-1,1)],r=3.46)
    m=Mesh()
    m.box((0,0,.62),(1.15,1.13,1.24),'585557',.139)
    m.box((0,-.584,.61),(.99,.112,1.06),'858078')
    m.box((0,-.66,.61),(.85,.052,.89),'5e5a56')
    m.hoop((0,-.73,.61),.232,.057,'bfbbb1',FRONT)
    for i in range(3):
        a=tau*i/3
        m.beam((0,-.73,.61),(.23*cos(a),-.73,.61+.23*sin(a)),.04,'c5b7a4')
    place('Camp','Safe',3.5,24,m,angle=11,collider=box_collider(1.16,1.15,1.25),r=.85)


def camp():
    cabin()
    m=Mesh()
    for sign in [-1,1]:
        for x in [-1.34,1.34]:
            m.box((x,sign*1.19,1.53),(.17,.18,3.12),IRON)
        for z in [.13,2.94]:
            m.box((0,sign*1.19,z),(2.82,.18,.19),IRON)
            m.box((sign*1.34,0,z),(.18,2.49,.19),IRON)
        for i in range(8):
            m.beam((sign*1.33,-1.04+i*.3,.1),(sign*1.33,-1.04+i*.3,3),.054,STEEL,n=6)
        for i in range(9):
            x=(i-4)*.293
            m.beam((x,sign*1.19,.15),(x,sign*1.19,2.9),.056,STEEL,n=7)
            if sign==1: m.beam((x,-1.19,2.96),(x,1.19,2.96),.046,STEEL,n=6)
    for s in (-1,1):
        m.box((s*.66,-1.22,1.36),(.118,.135,2.58),'332f31')
    m.box((0,-1.22,2.67),(1.43,.14,.12),'332f31')
    m.box((.65,-1.38,1.4),(.39,.2,.39),GOLD)
    m.hoop((.65,-1.36,1.64),.134,.043,IRON,FRONT)
    m.box((0,0,.08),(2.75,2.48,.2),BEAM)
    place('Camp','Iron cage',7,22,m,-16,collider=box_collider(2.78,2.53,3.15),r=1.86)
    m=Mesh()
    for j in range(4):
        m.box((0,(j-1.5)*.34,1.19),(2.85,.338,.16),pick(PLANK))
        m.box(((j%2-.5)*2.22,(j//2-.5)*.86,.6),(.22,.24,1.19),BEAM)
    for i in range(2):
        m.profile((.92-i*.51,.26,1.27),[(0,.16),(.12,.19),(.42,.165),(.5,.086),(.63,.074)],['527775','8e4632'][i])
    m.box((-.83,0,1.32),(.72,.46,.085),'dda85e',.034,turn(-.16))
    m.box((-.61,0,1.43),(.52,.079,.12),STEEL,.03,turn(.65))
    place('Camp','Workbench',12,18,m,-10,collider=box_collider(2.84,1.36,1.26),r=1.28)
    m=Mesh()
    for s in (-1,1):
        m.beam((s*2.05,0,-.18),(s*2.05,0,2.77),.129,BEAM)
        m.beam((s*2.05,0,2.56),(0,0,2.21),.032,'dcc288')
    for i,c in enumerate(['ebdcad','b15b40','759598']):
        x=(i-1)*1.03
        for j in range(6):
            m.box((x+(j-2.5)*.155,.054*cos(j*pi),1.85+.17*abs(x)),(.174,.114,1.01+.12*cos(j*2)),tint(c,.93+.07*(j%2)))
        for s in [-1,1]:
            m.box((x+s*.28,-.05,2.3+.16*abs(x)),(.067,.12,.19),'e4ab58')
    place('Camp','Laundry',-8,28,m,14,collider=[((x,0,1.32),(.24,.24,2.72)) for x in [-2.05,2.05]],r=2)
    m=Mesh()
    m.ball((0,0,.045),(1.18,1.17,.097),'584235')
    for i in range(11):
        a=i*tau/11
        stone(m,(1.12*cos(a),1.12*sin(a),.18),.397)
    for j in range(3):
        a=tau*j/3+pi/2
        m.beam((1.37*cos(a),1.37*sin(a),0),(-.16*cos(a),-.16*sin(a),2.85),.084,BEAM)
        d=V([cos(a+pi),sin(a+pi),0])*2.67+[0,0,.33]
        u=V([sin(a),-cos(a),0])*1.26
        m.beam(d-u,d+u,.34,'8c4f27')
        for s in [-1,1]:
            m.beam(d+s*u,d+s*u*1.026,.298,'e0a65d')
    for i in range(10):
        a=i*tau/10
        x,y=.49*cos(a),.49*sin(a)
        m.profile((x,y,.11),[(0,.14),(.21,.24),(.48,.168),(rand(.75,1.04),.024)],'ff6511',8,turn(a,.21),glow=226)
    m.ball((0,0,.57),(.49,.47,.68),'ffe351',glow=255)
    m.beam((0,0,1.62),(0,0,2.57),.04,IRON)
    m.profile((0,0,1.07),[(0,.24),(.08,.38),(.37,.47),(.59,.43),(.63,.45)],'3e3535')
    m.hoop((0,0,1.72),.445,.046,STEEL)
    place('Camp','Campfire',0,18,m,collider=box_collider(1.89,1.89,1.05),r=2.3)


def fence(name,coords):
    m=Mesh()
    for x,y in coords:
        z=height(x,y)
        m.box((x,y,z+.76),(.27,.29,1.75),pick(PLANK),.056,turn(rand(-.2,.2)))
        m.box((x,y,z+1.57),(.31,.32,.091),BEAM)
    for (x,y),(u,v) in zip(coords,coords[1:]):
        for h in [.56,1.27]:
            m.bar((x,y,height(x,y)+h),(u,v,height(u,v)+h),.18,BEAM,.215)
    place('Fences',name,0,0,m,z=0,collider='mesh')


def tower():
    m=Mesh()
    for x in (-1,1):
        for y in (-1,1):
            m.bar((x*1.98,y*1.98,-.25),(x*1.56,y*1.56,8.24),.4,BEAM)
            m.bar((x*1.64,y*1.64,8.1),(x*1.64,y*1.64,11.06),.26,pick(PLANK))
        for z in (1,4.34):
            m.bar((1.82*x,-1.71,z),(1.82*x,1.71,z+3.16),.24,pick(PLANK))
            m.bar((-1.71,1.82*x,z),(1.71,1.82*x,z+3.16),.24,pick(PLANK))
        for h in (4.38,7.88,9.21):
            m.box((0,x*1.78,h),(3.96,.21,.23),BEAM)
            m.box((x*1.78,0,h),(.21,3.96,.23),BEAM)
        for i in range(7):
            u=(i-3)*.51
            if x>0 or abs(u)>.77: m.box((u,x*1.78,8.65),(.11,.11,1.1),pick(PLANK))
            m.box((x*1.78,u,8.65),(.11,.11,1.1),pick(PLANK))
        m.bar((.69*x,-5.43,-.82),(.69*x,-1.79,8.21),.19,BEAM)
        for j in range(5):
            m.box((x*(.25+j*.523),0,12.41-(j+.5)*.355),(.722,4.9,.215),
                  pick(['a14a2a','bb6031','974429']),.065,turn(0,x*.59))
    for i in range(18):
        t=i/17
        m.bar((-.73,-5.43+3.64*t,-.73+8.8*t),(.73,-5.43+3.64*t,-.73+8.8*t),.153,'dca161')
    for i in range(10):
        m.box((0,(i-4.5)*.41,8.045),(4.1,.405,.21),pick(PLANK))
    m.beam((1.87,1.55,8.1),(1.87,1.55,12.67),.081,BEAM)
    for i in range(10):
        m.box((2.02+i*.255,1.55+.24*sin(.71*i),11.78-.17*sin(.57*i)),(.31,.109,.98),RED,.04,turn(.57*cos(.71*i)))
    lantern(m,-1.55,-1.78,10.19)
    place('Ridge','Watchtower',32,34,m,-21,collider='mesh',r=3.1)
    fence('Lookout rail',[(21,36),(24,38),(27,39),(31,39.6),(35,39),(39,37),(41,34),(42,31)])
    fence('South gate L',[(23,-40),(26,-39.4),(28,-39)])
    fence('South gate R',[(31,-38.5),(32.8,-39.5)])


def vehicle():
    m=Mesh()
    m.box((0,0,1.18),(5.9,2.64,1.59),'aa6b34',.36)
    m.box((-.13,0,2.27),(5.55,2.56,1.61),'d0b47a',.39)
    m.box((-.13,0,3.015),(5.49,2.56,.418),'a78d65',.2)
    for s in (-1,1):
        m.box((s*2.65-.13,0,2.27),(.123,2.14,.91),'354448',.06)
        m.box((s*2.89,0,.61),(.27,2.58,.22),STEEL)
        m.box((0,s*1.323,1.56),(5.52,.083,.086),'e7bd72')
        for x in (-1.84,-.14,1.55):
            m.box((x,s*1.278,2.28),(1.54,.12,1.04),BEAM)
            m.box((x,s*1.335,2.28),(1.38,.074,.9),'33454a')
            m.box((x+.38,s*1.347,2.32),(.063,.076,.78),'627375',rot=turn(0,.27))
        for x in (-1.85,1.85):
            m.beam((x,s*1.01,.57),(x,s*1.46,.57),.595,'302828',n=14)
            m.beam((x,s*1.45,.57),(x,s*1.51,.57),.31,'998675')
            m.ball((x,s*1.51,.57),(.16,.047,.16),BEAM)
        for i in range(13):
            m.ball((rand(-2.51,2.51),s*1.317,rand(.87,1.54)),(rand(.07,.215),.049,.101),'78412a',6)
        for x in (-2.89,2.89):
            m.ball((x,.86*s,1.18),(.124,.18,.213),RED if x<0 else 'ebc377')
    for i in range(23):
        m.ball((rand(-2.31,2.31),rand(-1,1),3.22),(rand(.08,.26),.125,.024),'945028',6)
    for i in range(54):
        t=i/54
        x=-1.38+.35*sin(t*16)+rand(-.28,.28)
        y=min(1.,t*2)
        m.ball((x,-1.34*y,3.18-max(0,t-.45)*4.3),(.235,.116,.166),pick(['667f29','91ac36','829438']),6)
    place('West','Overgrown van',-38,-38,m,-21,collider=box_collider(5.96,2.75,3.19),r=3.22)


def roadside():
    m=Mesh()
    m.ball((0,.17,-.05),(3.1,2.64,2.81),'758730',14,rough=.037)
    m.ball((0,-1.83,1.04),(1.74,.56,1.54),EDGE,14)
    door(m,-2.31,1.96,1.85)
    for i in range(9):
        a=pi*i/8
        stone(m,(1.83*cos(a),-2.11,2.21*sin(a)),.449)
    place('West','Burrow',-40,5,m,17,collider=box_collider(4.5,4.14,2.56),r=3)
    vehicle()
    m=Mesh()
    for s in [-1,1]:
        m.bar((-1.94,.56*s,.01),(1.94,.56*s,.01),.192,BEAM)
    for j in range(9):
        m.box(((j-4)*.423,0,.154),(.403,1.68+rand(-.14,.13),.16),pick(PLANK),.036,turn(rand(-.04,.04)))
    for x in [-1.59,1.59]:
        for y in [-.63,.63]:
            m.beam((x,y,-.68),(x,y,.42),.134,BEAM)
            m.hoop((x,y,.34),.141,.033,'d9a24e')
    a=atan2(creek(-11.9)-creek(-12.1),.2)+pi/2
    place('Pond','Plank bridge',-12,-30,m,a*180/pi,collider=[((0,0,.13),(4.16,1.69,.2))],r=2,z=-.04)
    m=Mesh()
    m.box((0,0,1),(.26,.26,2.1),BEAM)
    m.box((0,0,2.15),(.91,1.14,.84),RED,.19)
    m.beam((0,-.55,2.42),(0,.55,2.42),.46,'d73c20',n=16)
    m.box((0,-.589,2.24),(.64,.04,.16),'472025')
    m.box((0,-.598,2.05),(.71,.064,.089),'ffa553')
    m.beam((.5,0,2.26),(.5,0,3.23),.048,IRON)
    m.box((.5,.19,3.12),(.077,.43,.273),'ed4429')
    place('South gate','Police mailbox',30,-38,m,-29,collider=box_collider(.88,1.01,2.81),r=.62)
    for i,(x,y) in enumerate([(31,-42),(-34,13),(-47,-11),(17,-1),(7,30),(-20,-22)]):
        m=Mesh()
        m.beam((0,0,-.13),(0,0,2.25),.11,BEAM)
        m.box((0,0,1.9),(1.57,.14,.53),pick(PLANK))
        m.box((.74,0,1.9),(.385,.14,.385),pick(PLANK),.051,turn(0,.79))
        m.box((0,-.091,1.9),(.88,.04,.083),'ead39e')
        for s in [-1,1]:
            m.box((.32,-.091,1.9+.077*s),(.28,.04,.074),'ead39e',.02,turn(0,.61*s))
        place('Wayfinding',f'Waypost_{i}',x,y,m,rand(-30,20),collider=box_collider(.23,.23,2.26),r=.3)
