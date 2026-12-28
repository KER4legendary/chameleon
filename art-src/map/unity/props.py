"""Interactive covers and dressing. Gameplay targets are separate scene objects."""
from geometry import atan2, Mesh, turn, pick, rand, tint, cos, sin, tau, pi, hypot, V
from village import PLANK, BEAM, IRON, STEEL, GOLD, EDGE, RED, FRONT, box_collider
from land import place, height, road
from woods import stone
from unity_scene import asset


def wheel(m,x,y,z,r):
    m.hoop((x,y,z),r,.08,BEAM,FRONT)
    m.hoop((x,y,z),r+.073,.041,IRON,FRONT)
    for i in range(8):
        a=tau*i/8
        m.beam((x,y,z),(x+r*cos(a),y,z+r*sin(a)),.044,'d19852',n=5)
    m.beam((x,y-.144,z),(x,y+.144,z),.132,IRON)


def crate():
    m=Mesh()
    m.box((0,0,.59),(1.24,1.22,1.22),BEAM)
    for s in (-1,1):
        for i in range(5):
            m.box(((i-2)*.24,.61*s,.61),(.229,.072,1.17),pick(PLANK))
            m.box((.62*s,(i-2)*.24,.61),(.062,.226,1.17),pick(PLANK))
        for z in (.12,1.14):
            m.box((0,s*.668,z),(1.39,.11,.14),EDGE)
            m.box((s*.664,0,z),(.11,1.32,.14),EDGE)
        m.bar((-.5,s*.66,.14),(.5,s*.66,1.1),.124,'d08b4c')
    asset('PackingCrate',m)
    for i,(x,y) in enumerate([(-5.7,25),(-5.3,26.5),(11.7,24.3),(35,33),(-44,2),(-42.45,1.7),(-34,16),(22,-30)]):
        place('Supplies',f'Crate_{i}',x,y,'PackingCrate',rand(-29,29),collider=box_collider(1.34,1.3,1.19),r=.89)


def timber():
    m=Mesh()
    m.profile((0,0,0),[(-.21,.86),(.08,.75),(.39,.55),(.78,.58)],BEAM)
    for i in range(6):
        a=tau*i/6
        m.beam((.42*cos(a),.42*sin(a),.63),(.876*cos(a),.876*sin(a),-.08),.167,pick(PLANK),.104,n=6)
    m.beam((0,0,.76),(0,0,.81),.509,'eeb068',n=14)
    for r in (.19,.33):
        m.hoop((0,0,.809),r,.019,'b77942')
    asset('Stump',m)
    for i,(x,y) in enumerate([(-37,28),(-25,21),(-20,37),(-31,32),(17,-15),(34,-22),(23,-35),(-16,-4),(4,35),(-33,-31)]):
        place('Timber',f'cover_stump_{i+1:02}',x,y,'Stump',rand(0,359),rand(.85,1.19),
              box_collider(1.15,1.15,.82),('Пень','Bark','77462c'),r=.8)
    m=Mesh()
    m.beam((-1.64,0,0),(1.64,0,0),.455,'92532c',n=12)
    for j in range(9):
        a=tau*j/9
        m.beam((-1.53,.433*sin(a),.433*cos(a)),(1.52,.433*sin(a),.433*cos(a)),.054,pick(PLANK),n=5)
    for s in (-1,1):
        m.beam((1.62*s,0,0),(1.68*s,0,0),.39,'e6a559',n=12)
        m.hoop((1.679*s,0,0),.23,.019,'b66a36',turn(0,pi/2))
    for i,(x,y,a) in enumerate([(-33,22,21),(-24,28,-35),(22,34,72),(39,26,38),(31,18,15),
                                 (-13,-21,-36),(-5,-5,-23),(-40,-7,37)]):
        p=V([cos(a*pi/180),sin(a*pi/180)])*1.6
        rise=height(*(V([x,y])+p))-height(*(V([x,y])-p))
        tilted=Mesh()
        tilted.put(m,(0,0,.395),turn(0,-rise/3.2))
        place('Timber',f'cover_log_{i+1:02}',x,y,tilted,a,collider='mesh',mask=('Бревно','OakWood','a86638'),r=1.42)
    for i,(x,y,a) in enumerate([(-4.4,31.7,0),(14,-28,-27)]):
        stack=Mesh()
        for row in range(3):
            for j in range(4-row):
                u=(j-(3-row)*.5)*.62
                h=.31+row*.542
                stack.beam((u,-1,h),(u,1,h),.31,BEAM)
                stack.beam((u,-1.04,h),(u,-.99,h),.261,'ecad5d')
        place('Timber',f'cover_woodpile_{i+1:02}',x,y,stack,a,collider=box_collider(2.4,2,1.57),
              mask=('Поленница','OakWood','a86638'),r=1.8)


def movable():
    m=Mesh()
    m.profile((0,0,0),[(0,.48),(.27,.554),(.78,.577),(1.26,.548),(1.49,.491)],'a55d2d')
    for j in range(11):
        a=tau*j/11
        m.box((.539*cos(a),.539*sin(a),.727),(.063,.282,1.405),pick(PLANK),.026,turn(a))
    for z,r in [(.15,.55),(.74,.58),(1.31,.545)]:
        m.hoop((0,0,z),r,.073,IRON)
    m.hoop((0,0,1.489),.466,.043,'e1a45c')
    asset('CooperBarrel',m)
    for i,(x,y) in enumerate([(11.1,16.45),(-20,-18),(road(27)-2.36,27),(road(-15.5)-2.64,-15.5)]):
        place('Supplies',f'cover_barrel_{i+1:02}',x,y,'CooperBarrel',collider=box_collider(1.05,1.06,1.52),
              mask=('Бочка','OakWood','a86638'),r=.64)
    for i,(x,y) in enumerate([(42,24),(5.5,-5)]):
        m=Mesh()
        m.box((0,0,.76),(1.65,1.06,.22),BEAM)
        for s in (-1,1):
            m.box((0,s*.51,1.097),(1.88,.125,.6),STEEL,rot=turn(0,0,-s*.26))
            m.box((s*.85,0,1.097),(.127,1.04,.6),STEEL,rot=turn(0,s*.24))
            m.bar((1.14,.29*s,.495),(-1.75,.39*s,.885),.129,BEAM)
            m.bar((-.49,.35*s,.019),(-.49,.35*s,.81),.123,BEAM)
        wheel(m,1.02,0,.49,.42)
        if i==0:
            side=Mesh()
            side.put(m,(0,.7,.62),turn(0,0,pi/2))
            m=side
        place('Supplies',f'cover_wheelbarrow_{i+1:02}',x,y,m,-22,collider=box_collider(2.2,1.21,1.19),
              mask=('Тачка','Zinc','7a7772'),r=1.1)
    m=Mesh()
    for i in range(5):
        m.box((0,(i-2)*.41,1.05),(3.43,.395,.148),pick(PLANK))
    for s in (-1,1):
        for j in range(3):
            m.box((0,s*.98,1.24+j*.37),(3.48,.154,.302),pick(PLANK))
            m.box((s*1.64,0,1.24+j*.37),(.16,2.13,.302),pick(PLANK))
        for x in (-1.34,1.34): m.box((x,s*1.06,1.59),(.174,.167,1.361),BEAM)
        m.bar((-3.75,.73*s,.07),(-.27,.73*s,1.11),.144,BEAM)
        wheel(m,.28,1.23*s,.89,.81)
    place('South gate','cover_cart_01',19,-29,m,-22,collider=box_collider(3.43,2.5,2.05),
          mask=('Телега','OakWood','a86638'),r=2)
    m=Mesh()
    for j in range(11):
        t=(j-5)/5
        w=1.68-.98*t*t
        m.box((t*1.94,0,.105+t*t*.19),(.404,w,.14),pick(PLANK))
        for s in [-1,1]:
            m.box((t*1.94,w*.5*s,.41+t*t*.19),(.54,.158,.64),BEAM,rot=turn(-s*t*.464))
            m.box((t*1.94,w*.5*s,.738+t*t*.19),(.54,.218,.14),'ce8d4a',rot=turn(-s*t*.464))
    for x in [-2.08,-1.09,.5,2.08]:
        m.box((x,0,.578+.07*x*x),(.32,1.63-.23*x*x,.114),pick(PLANK))
    from collection import model
    m.put(model('Net'),(-.35,0,.187),scale=.699)
    for s in (-1,1):
        m.beam((1.184,s*.68,.861),(-1.707,s*.71,.879),.042,'e9ba62')
        m.box((-1.579,s*.702,.887),(.612,.161,.064),BEAM)
    place('Pond','cover_boat_01',-23.6,-24.8,m,37,collider=box_collider(4.19,1.42,.84),
          mask=('Лодка','OakWood','a86638'),r=2.14,z=-.34)


def wild():
    for i,(x,y,r) in enumerate([(22,28,2.3),(26,26,1.62),(30,21,1.84),(36,22,2.37),
                                  (42,33,1.84),(38,42,1.83),(-34,-10,1.54),(7,-34,1.71)]):
        m=Mesh()
        stone(m,(0,0,.26*r),r)
        stone(m,(r*.66,-r*.27,.17*r),r*.56)
        m.ball((-.24*r,.06*r,.79*r),(.73*r,.61*r,.215*r),'829438',9,turn(.4,-.23),.16)
        place('Boulders',f'cover_rock_{i+1:02}',x,y,m,rand(0,340),collider='mesh',
              mask=('Валун','Stone','8d847b'),r=r)
    for i,(x,y,n) in enumerate([(-45,19,4),(-31,41,5),(-26,-6,5),(3,42,6),(43,-19,4)]):
        m=Mesh()
        for j in range(n):
            x0,y0=.91*cos(j*tau/n),.91*sin(j*tau/n)
            h=rand(.41,.96)
            m.beam((x0,y0,-.17),(x0,y0,h),.176,'f3deb3',.119)
            m.ball((x0,y0,h),(.445,.445,.299),RED)
            for k in range(5):
                m.ball((x0+.267*cos(k*tau/5),y0+.267*sin(k*tau/5),h+.231),(.083,.075,.04),'fff9d8',5)
        place('Shrubs',f'cover_mushrooms_{i+1:02}',x,y,m,collider=box_collider(1.96,1.92,.74),
              mask=('Грибы','Vermilion','c94025'),r=1.26)
    m=Mesh()
    m.beam((-1.53,0,1.39),(1.53,0,1.39),1.45,'e3a442',n=19)
    for j in range(37):
        a=tau*j/37
        m.beam((-1.54,1.41*cos(a),1.39+1.41*sin(a)),(1.54,1.41*cos(a),1.39+1.41*sin(a)),.122,
               pick(['edbb49','ffd36c','eeb345']),n=5)
    for s in (-1,1):
        m.hoop((s*.87,0,1.39),1.535,.058,'b87e34',turn(0,pi/2),24)
        for j in range(4):
            m.hoop((s*1.53,0,1.39),.28+j*.298,.054,'ffd465',turn(0,pi/2),19)
    asset('HayRoll',m)
    for i,(x,y) in enumerate([(24,-16),(29,-17.5),(28,-12.7)]):
        place('South gate',f'cover_hay_{i+1:02}',x,y,'HayRoll',rand(21,51),1,
              box_collider(3,2.74,2.79),('Стог','Straw','ecb04a'),r=1.82)


def traps():
    m=Mesh()
    m.hoop((0,0,.07),.67,.08,IRON)
    m.box((0,0,.068),(1.32,.19,.075),BEAM)
    m.beam((0,0,.05),(0,0,.135),.23,STEEL)
    for i in range(13):
        a=tau*i/13
        m.beam((.65*cos(a),.65*sin(a),.09),(.51*cos(a),.51*sin(a),.28),.082,'bcb8ae',.023,n=5)
    asset('Snare',m)
    for i,(x,y) in enumerate([(-6,18),(3,10.5),(9,15),(25,-25),(5,-10),(29,-37),(-26,-12)]):
        place('Traps',f'trap_{i+1:02}',x,y,'Snare',r=.7)
    for i,(x,y) in enumerate([(-30,35),(-35,-12.2),(-35,-34.8),(28,-32),(35,28),(0,23)]):
        angle=-65 if i==0 else atan2(x,20-y)*180/pi
        place('Spawns',f'Chameleon_{i+1}' if i<5 else 'Poacher',x,y,angle=angle,r=1.22,
              z=height(x,y)+(.36 if i==5 else .21))
