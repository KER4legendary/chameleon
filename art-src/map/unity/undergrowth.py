"""Small batches on the forest floor. No collider, behaviour or network identity per plant."""
from random import Random
from math import hypot, sin, cos, tau
from geometry import Mesh, turn, tint
from land import height, bank, ravine, road_dist, free, place
from collection import model, WOOD, PINE, GREEN, SAND
from sites import SITES


def grow():
    rng=Random(5491)
    pick=rng.choice
    for i in range(-2,2):
        for j in range(-2,2):
            floor,wind=Mesh(),Mesh()
            for k in range(65):
                x,y=i*25+rng.uniform(0,25),j*25+rng.uniform(0,25)
                if (bank(x,y)<.6 or not free(x,y,.4) or road_dist(x,y)<2.4 or
                    hypot(x,y-20)<11.5 or ravine(x,y)[0]<2.7 or
                    any(hypot(x-a,y-b)<4 for a,b in SITES.values())): continue
                forest=sin(x*.34)+cos(y*.26)>-.19
                if not forest and k%3: continue
                z=height(x,y)
                if k%10==0:
                    # Splintered stumps, dry limbs, spreading roots and moss cushions.
                    h=rng.uniform(.36,1.67)
                    floor.beam((x,y,z-.24),(x+.14,y,z+h),.29,WOOD,.179,n=7)
                    for dx in (-.123,.07,.159):
                        floor.beam((x+dx,y,z+h-.18),(x+.15+dx,y,z+h+rng.uniform(.091,.39)),.092,PINE,.012,n=5)
                    for a in range(5):
                        floor.beam((x,y,z+.23),(x+.78*cos(a),y+.78*sin(a),z-.09),.12,WOOD,.047,n=5)
                        floor.ball((x+.25*cos(a),y+.26*sin(a),z+.11),(.2,.19,.139),GREEN,6,rough=.14)
                elif forest and k%4==0:
                    floor.put(model(pick(['Knoll','Twigs','Leaves','Driftwood','Cone','Cep','Amanita'])),
                              (x,y,z-.025),turn(k),rng.uniform(.48,.97))
                elif forest and k%7==0:
                    wind.put(model('Fern'),(x,y,z-.024),turn(k),rng.uniform(.55,1.31))
                for l in range(6):
                    a=rng.uniform(0,tau)
                    u,v=x+rng.uniform(-1,1),y+rng.uniform(-1,1)
                    h=height(u,v)
                    if k%3==0:
                        floor.ball((u,v,h+.014),(.14,.079,.024 if l%3 else .074),
                                   pick(['c48b37','cf6530','948678','8e9f26']),6,turn(a))
                    else:
                        size=rng.uniform(.3,.96) if forest else rng.uniform(.14,.36)
                        c=pick(['7b9936','a0b340','668c32'] if k%7 else ['cd9c46','c4a456'])
                        wind.beam((u,v,h-.07),(u+.207*cos(a),v+.207*sin(a),h+size),.047,c,.007,n=4)
                        if l==0 and k%4==1:
                            flower=pick(['f4ae29','b48eef','ff8377'])
                            for t in range(5):
                                wind.ball((u+.207*cos(a)+.082*cos(t*1.257),v+.207*sin(a)+.082*sin(t*1.257),
                                           h+size),(.084,.057,.044),flower,5,turn(t*1.257))
            for m,paint in [(floor,'Paint'),(wind,'Foliage')]:
                if m.size:place('Forest floor',f'Brush_{i}_{j}_{paint}',0,0,m,z=0,mat=paint,shadows=False)
