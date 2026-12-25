"""Warm late-afternoon sun, shared with the terrain shadow baker, and lamp fixtures."""
from math import sin,cos,radians
import re
import unity_scene as u
from land import height
from sunlight import PITCH, YAW


def sky(text):
    p,a=radians(PITCH/2),radians(YAW/2)
    q=f'x: {sin(p)*cos(a):.8g}, y: {cos(p)*sin(a):.8g}, z: {-sin(p)*sin(a):.8g}, w: {cos(p)*cos(a):.8g}'
    text=re.sub(r'x: 0.40821794, y: [^}]+',q,text)
    text=text.replace('m_Color: {r: 1, g: 0.94, b: 0.8, a: 1}','m_Color: {r: 1, g: 0.865, b: 0.654, a: 1}')
    text=text.replace('m_Intensity: 1\n','m_Intensity: 1.12\n',1).replace('m_Strength: 0.78','m_Strength: 0.89')
    text=text.replace('m_LinearFogStart: 104','m_LinearFogStart: 59').replace('m_LinearFogEnd: 300','m_LinearFogEnd: 285')
    text=text.replace('m_FogColor: {r: 1, g: 0.86, b: 0.62','m_FogColor: {r: 0.94, g: 0.816, b: 0.633')
    text=text.replace('m_AmbientMode: 0','m_AmbientMode: 1').replace('m_Sun: {fileID: 0}','m_Sun: {fileID: 294222687}')
    for suffix,col in [('Sky','0.59, g: 0.674, b: 0.814'),('Equator','0.45, g: 0.482, b: 0.527'),('Ground','0.336, g: 0.265, b: 0.223')]:
        text=re.sub('  m_Ambient'+suffix+'Color: .*','  m_Ambient'+suffix+'Color: {r: '+col+', a: 1}',text)
    return text


def point(name,xyz,rgb,intensity,reach):
    u.node('Lighting',name,xyz)
    parts=u.nodes[-1][-2]
    base=u.template(108,294222687,'###').replace('294222686','1545761934')
    base=base.replace('  m_Type: 1\n','  m_Type: 2\n')
    r,g,b=rgb
    base=re.sub('  m_Color: .*',f'  m_Color: {{r: {r}, g: {g}, b: {b}, a: 1}}',base)
    base=re.sub('  m_Intensity: .*',f'  m_Intensity: {intensity}',base)
    base=re.sub('  m_Range: .*',f'  m_Range: {reach}',base)
    base=base.replace('m_Shadows:\n    m_Type: 2','m_Shadows:\n    m_Type: 0')
    parts.extend([(108,base),(114,u.template(114,294222689,'###').replace('294222686','1545761934'))])
    return u.local(u.nodes[-1][-1]+2)


def install():
    lamps=[
        point('Firelight',(0,18,1.05),(1,.465,.143),3.12,6.35),
        point('Porch lantern',(1.11,22.05,2.025),(1,.638,.242),1.54,3.54),
        point('Hearth',(-1.82,27.18,1.07),(1,.411,.109),1.64,2.48),
        point('Opaline pendant',(.14,26.176,2.66),(1,.794,.487),2.69,4.27),
        point('Desk lamp',(-.557,28.015,1.582),(1,.792,.407),.81,1.43)]
    for i,(x,y,yaw) in enumerate([(-19,16,24),(6,6,-29),(13,-20,42)]):
        a=radians(yaw)
        lamps.append(point('Tent lantern '+str(i+1),(x+2.118*sin(a),y-2.118*cos(a),height(x,y)+1.69),(1,.636,.215),1.47,3.49))
    u.node('Lighting','Camp lighting')
    u.nodes[-1][-2].append(u.script('Camp/CampLighting','  _lamps:\n'+''.join('  - '+item+'\n' for item in lamps)))
