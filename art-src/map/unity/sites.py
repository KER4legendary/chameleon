"""Centres, approach paths and work pads. Map coordinates are east, north."""
from math import hypot

SITES = {
    'Garden': (0,32),
    'Mine': (32,4),
    'Apiary': (-27,10),
    'Mill': (21,-7),
    'Fishery': (-30,-9.6),
    'Scrapyard': (0,-31),
    'Glade': (-29,-2),
    'Lookout': (-11,4),
}

PATHS = [
    [(0,31),(0,30),(-6,29),(-11,30)],
    [(32,10),(29,13),(24,10),(20,7),(14,7)],
    [(32,-2),(27,-6),(21,-7),(18,-10),(10,-14)],
    [(-27,10),(-23,12),(-16,10),(-8,9),(-5,9)],
    [(-30,-10),(-29,-2),(-27,10),(-30,18)],
    [(0,-31),(3,-28),(10,-27),(19,-24),(24,-24)],
    [(-11,4),(-7,4),(-4,6)],
]


def pad(x,y,z,smooth):
    # A shallow cutting with two continuous ramps under a rock cap.
    if 28 < x < 36 and -4 < y < 12:
        k = smooth((3.7-abs(x-32))/1.85)*smooth((8-abs(y-4))/4.7)
        return z*(1-k)-1.56*k
    if -33 < x < -27 and -12 < y < -7:
        return z*(1-smooth((3-abs(x+30))/.85)*smooth((2.35-abs(y+9.6))/.72))
    if -16 < x < -6 and -5 < y < 10:
        return z*(1-smooth((5-abs(x+11))/1.5)*smooth((7-abs(y-2))/2))
    if 17 < x < 25 and -11 < y < -3:
        return z*(1-smooth((4-max(abs(x-21),abs(y+7)))/1.3))
    if -31 < x < -23 and 6 < y < 14:
        return z*(1-smooth((4-max(abs(x+27),abs(y-10)))/1.3))
    if abs(x)<4 and abs(y+31)<4:
        return z*(1-smooth((4-max(abs(x),abs(y+31)))/1.3))
    if abs(x)<3.6 and abs(y-32)<2.6:
        return z*(1-smooth((min(3.6-abs(x),2.6-abs(y)))/.85))
    return z


def trails(x,y,np):
    d=np.full_like(x, 100.)
    for line in PATHS:
        for (a,b),(c,e) in zip(line,line[1:]):
            dx,dy=c-a,e-b
            t=np.clip(((x-a)*dx+(y-b)*dy)/(dx*dx+dy*dy),0,1)
            d=np.minimum(d,np.hypot(x-a-dx*t,y-b-dy*t))
    return d


def building(x,y):
    # Avoid plant tufts in the inhabited pads, tunnel cutting and ladder runs.
    return (any(abs(x-a)<2.78 and abs(y-b)<2.66 for a,b in SITES.values()) or
            abs(x-32)<3.15 and -2.7<y<10.7 or abs(x+11)<2.3 and -4.85<y<4.2 or
            abs(x+30)<1.17 and -17.5<y<-10 or
            any(hypot(x-a,y-b)<2.55 for a,b in [(-19,16),(6,6),(13,-20)]))
