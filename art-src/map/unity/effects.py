"""Small shared effects meshes and original, non-musical mono foley."""
from math import sin,cos
import re,wave
import numpy as np
from geometry import Mesh,turn
import unity_scene as u
from collection import GREEN, RED, SAND, GOLD, WHITE, INK

SOUNDS=['RollTyre','BucketClang','LampSwitch','LeafRush','PondGlide','Spring','ToyChirp','RollingWood',
        'Rattle','Burlap','BootTap','GardenRustle','MineDrip','EmptyFrames','SawTeeth','WaterLap',
        'ScrapCreak','Spores','RopeCreak']


def audio():
    rate=24000
    rng=np.random.default_rng(77491)
    for i,(name,freq) in enumerate(zip(SOUNDS,[148,718,423,110,358,274,943,79,936,350,181,171,834,322,118,279,706,503,302])):
        duration=[.95,1.31,.155,.86,1.3,.366,.413,1.21,.246,.517,.268,1.9,1.56,1.12,1.57,2.38,1.53,1.807,1.414][i]
        t=np.arange(int(rate*duration))/rate
        phase=2*np.pi*freq*t
        x=t/duration
        noise=rng.normal(size=len(t))
        fine=np.convolve(noise,np.ones(6)/3,'same')
        low=np.convolve(noise,np.hanning(96)/5,'same')
        a=np.sin(phase)+.67*np.sin(phase*1.471)+.28*np.sin(phase*2.914)
        if i in (0,7,10,13):a=(low*.62+a*.31)*np.exp(-7*((x*[7,4,2,3][(0,7,10,13).index(i)])%1))
        if i in (3,9,11):a=(fine*.43+noise*.084+low)*(.52+.439*np.sin(31*x))
        if i in (4,15,17):a=(low+.11*fine)*(.56+.37*np.sin(12*x))
        if i in (5,6,12):a=np.sin(phase*(.92+.19*np.sin(5*x)))*np.sin(x*np.pi)**2
        if i in (14,16,18):a=.27*fine+np.sin(phase+np.sin((16+i)*t)*7)*(.52+.43*np.sin(24*t))
        if i==14:a*=np.abs(np.sin(36*t))
        a*=np.minimum(1,t*185)*np.minimum(1,(1-x)*22)*np.exp(-(5 if i in (1,2,8,12) else 1.7)*x)
        path=u.P/'Audio'/(name+'.wav')
        with wave.open(str(path),'wb') as out:
            out.setparams((1,2,rate,len(a),'NONE','not compressed'))
            out.writeframes((a*(24100/max(abs(a)))).astype('<i2').tobytes())
        meta=path.with_suffix('.wav.meta')
        if not meta.exists():
            meta.write_text(re.sub('guid: .*','guid: '+u.guid(path),(u.P/'Audio/Steps.wav.meta').read_text()))


def script():
    import equipment
    bits=[]
    def add(name,m):
        u.asset(name,m)
        bits.append('  - '+u.assets[name]+'\n')
    m=Mesh()
    for s in (-1,1):
        m.ball((s*.092,0,0),(.09,.083,.101),WHITE)
        m.ball((s*.092,.067,0),.049,INK)
        m.ball((s*.093,.109,.019),.016,WHITE,6)
    add('Peek eyes',m)
    m=Mesh()
    last=(0,-.153,0)
    for j in range(10):
        p=(.145*sin(j*.47),.03*j,.046+.14*(1-cos(j*.55)))
        m.beam(last,p,.045-j*.003,GREEN,n=7)
        last=p
    add('Curl',m)
    m=Mesh()
    for s in (-1,1):
        m.ball((s*.096,0,.048),(.058,.096,.061),GREEN)
        for j in range(3):m.ball((s*.096+.042*(j-1),.093,.031),(.021,.052,.022),GREEN,6)
    add('Little feet',m)
    m=Mesh()
    m.ball((0,0,0),(.135,.067,.027),'dc8c26',6)
    m.beam((-.144,0,.023),(.083,0,.023),.008,SAND,n=5)
    add('Loose leaf',m)
    m=Mesh()
    m.hoop((0,0,0),.512,.017,'9ae6df',n=19,sides=4)
    add('Wake',m)
    for name,c,glow in [('Foam','bfedfa',67),('Smoke','bec0b4',0),('Spark','ffb729',255),('Dust','c39965',0),('Spore','ffebb0',181)]:
        m=Mesh()
        m.ball((0,0,0),.091,c,7,glow=glow)
        add(name,m)
    return u.script('Camp/WorldEffects',equipment.fields()+'  _paint: '+u.material('Paint')+'\n  _bits:\n'+''.join(bits)+
                    '  _sounds:\n'+''.join('  - '+u.ref(u.P/'Audio'/(key+'.wav'),8300000,3)+'\n' for key in SOUNDS))


if __name__=='__main__':audio()
