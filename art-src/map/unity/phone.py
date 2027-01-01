"""Outdoor emergency telephone. Local -Y is the player's side, Z is up."""
from math import cos, sin, tau, pi
from geometry import Mesh, turn
from land import place
from village import box_collider, FRONT


def call_box():
    m = Mesh()
    dark, blue, teal, red = '172c38', '295270', '278790', 'de3628'
    brass, cream, cyan = 'f7b348', 'fff3c9', '64e5ff'
    # Anchored steel post, enamel housing, contrasting back and overhanging rain hood.
    m.box((0,0,.045),(.6,.48,.19),dark,.052)
    m.box((0,0,.44),(.33,.25,.71),blue,.035)
    for x in (-.232,.232):
        for y in (-.166,.166):
            m.beam((x,y,.131),(x,y,.155),.031,brass,n=6)
    for z in (.19,.48):
        m.box((0,0,z),(.35,.273,.051),brass,.012)
    m.box((0,0,1.04),(.78,.39,1.04),red,.089)
    m.box((0,-.196,1.025),(.7,.057,.9),dark,.031)
    m.box((0,-.222,1.025),(.64,.041,.84),teal,.021)
    m.box((0,.202,1.09),(.628,.038,.49),dark,.019)
    m.box((0,0,1.55),(.93,.65,.112),dark,.048)
    m.box((0,0,1.609),(.894,.634,.048),red,.022)
    m.box((0,-.311,1.526),(.708,.055,.061),cream,.018,glow=170)
    for x in (-.285,.285):
        for z in (.65,1.4):
            m.beam((x,-.238,z),(x,-.259,z),.014,brass)
    # Backlit 112 on both sides.
    def digits(x,y,z,k):
        for i in (-1,0):
            m.box((x+i*.105*k,y,z),(.023*k,.018,.162*k),cream,.005,glow=126)
        for i in (-1,1):
            m.box((x+(.100+i*.033)*k,y,z+i*.037*k),(.021*k,.018,.084*k),cream,.004,glow=126)
        for h in (-.074,0,.074):
            m.box((x+.100*k,y,z+h*k),(.087*k,.018,.021*k),cream,.004,glow=126)
    m.box((.112,-.254,1.283),(.326,.038,.209),dark,.021)
    digits(.103,-.279,1.28,.92)
    digits(0,.23,1.09,2.1)
    m.box((.112,-.255,.966),(.316,.063,.382),dark,.023)
    for i in range(3):
        for j in range(4):
            m.box((.112+(i-1)*.09,-.301,1.09-j*.082),(.076,.056,.067),
                  brass if j==3 and i!=1 else cream,.015)
    m.box((.112,-.266,.701),(.236,.044,.036),dark,.01)
    # Hanging handset, grille perforations and coiled cord.
    m.box((-.165,-.265,1.051),(.196,.061,.686),red,.029)
    m.box((-.165,-.36,1.052),(.103,.091,.55),dark,.042)
    for side in (-1,1):
        z=1.05+side*.248
        m.beam((-.165,-.28,z),(-.165,-.402,z),.111,dark,.084,n=16)
        m.beam((-.165,-.38,z),(-.165,-.393,z),.096,brass,n=16)
        for j in range(6):
            a=tau*j/6
            m.ball((-.165+.045*sin(a),-.404,z+.045*cos(a)),.009,blue,7)
    last=(-.165,-.344,.74)
    for i in range(1,73):
        t=i/72
        point=(-.165+.21*t+.018*sin(9*tau*t),-.344+.105*t+.016*cos(9*tau*t),.74-.344*sin(pi*t))
        m.beam(last,point,.011,dark,n=5)
        last=point
    # Always lit. The lamp must never reveal the team's progress.
    m.beam((0,0,1.633),(0,0,1.706),.157,dark,n=16)
    m.profile((0,0,1.70),[(0,.124),(.12,.111),(.164,.089),(.183,.042)],cyan,n=16,glow=230)
    m.hoop((0,0,1.704),.133,.014,brass)
    from expansion import EVIDENCE_SPOTS
    _,x,z,yaw = EVIDENCE_SPOTS[2]
    place('South gate','Police phone',x,z,m,yaw,collider=box_collider(.81,.65,1.82),bake_shadow=False)
