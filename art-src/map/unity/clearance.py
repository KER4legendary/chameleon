"""Exclude new pads and prop envelopes from all return and fly positions."""
from math import hypot, sin, cos, tau
from land import height, free, ravine, bank
from sites import building


def available(x,y,margin):
    from placement import footprints
    return (not building(x,y) and
            all(hypot(x-u,y-v)>r+margin for u,v,r in footprints))


def relocate(points):
    # Preserve the old list and slot order. Replace only positions consumed by a new building.
    taken=[(x,y) for x,y,z in points]
    result=[]
    for i,(x,y,z) in enumerate(points):
        if available(x,y,.84):
            result.append((x,y,z))
            continue
        for j in range(1,361):
            a=j*2.39996323
            r=.66+(j//16)*.247
            u,v=round(x+r*cos(a),3),round(y+r*sin(a),3)
            if not free(u,v,1.25) or not available(u,v,1.03):continue
            if (v<-8 and bank(u,v)<2.3) or ravine(u,v)[0]<3.22:continue
            if hypot(u-7.5,v-22)<8 or (abs(u)<5 and v>=22):continue
            if any(k!=i and hypot(u-ox,v-oy)<2 for k,(ox,oy) in enumerate(taken)):continue
            from expansion import EVIDENCE_SPOTS
            if any(hypot(u-ox,v-oy)<2.5 for _,ox,oy,_ in EVIDENCE_SPOTS):continue
            taken[i]=(u,v)
            result.append((u,v,height(u,v)))
            break
        else: raise ValueError(('return clearance',x,y))
    return result
