"""Original 96 bpm pulse score and mono cues. No sample libraries required."""
from pathlib import Path
import numpy as np
from scipy.signal import butter, sosfilt
import wave

ROOT=Path(__file__).resolve().parents[3]
RATE=24000
audio=ROOT/'Assets/_Project/Audio'
rng=np.random.default_rng(413)
names=['Shutter','Deposit','Key','Food','Siren','Knock','Safe','Launch','Explosion','Steps','Twitch','Pursuit','CabinHinge']


def t(duration):
    return np.arange(round(duration*RATE))/RATE


def tone(freq, length, decay=4, end=None):
    x=t(length)
    slide=0 if end is None else .5*(end-freq)*x/length
    phase=2*np.pi*x*(freq+slide)
    return (np.sin(phase)+.19*np.sin(2*phase))*np.exp(-decay*x/length)*np.minimum(1,x*220)


def hiss(seconds, bottom, top, decay):
    x=t(seconds)
    return sosfilt(butter(3,[bottom,top],fs=RATE,btype='bandpass',output='sos'),rng.normal(size=x.size))*np.exp(-x*decay)


def layer(song, offset, part, gain=1):
    index=round(offset*RATE)
    np.add.at(song,(np.arange(len(part))+index)%len(song),gain*part)


def save(name, seconds, events):
    # Keep the original RNG sequence for the remaining cues, but preserve the edited foley.
    if name in ('Steps', 'Shutter') and (audio/(name+'.wav')).exists():
        return
    song=t(seconds)*0
    for event in events: layer(song,*event)
    if name!='Pursuit':
        song[:24]*=np.linspace(0,1,24)
        song[-200:]*=np.linspace(1,0,200)
    song=np.tanh(song*.9)
    with wave.open(str(audio/(name+'.wav')),'wb') as f:
        f.setparams((1,2,RATE,0,'NONE','NONE'))
        f.writeframes((song*26000/max(.01,abs(song).max())).astype('<i2').tobytes())


def generate():
    audio.mkdir(exist_ok=True)
    save('Steps',.26,[(0,tone(132,.12,4,43),.66),(.003,hiss(.23,190,1700,23),1.45),(.022,hiss(.15,3000,7250,28),.38)])
    save('Twitch',.35,[(0,hiss(.3,2400,6700,14)),(.05,tone(1080,.16,4,340),.24),(.08,hiss(.17,1250,3500,17),.7)])
    save('Shutter',.32,[(0,hiss(.08,650,8200,75)),(.01,tone(840,.059,3,121),.85),(.074,hiss(.18,230,6800,44),1.4),(.078,tone(460,.16,5,120))])
    save('Knock',.82,[(i,tone(680,.29,5),.5) for i in [0,.16,.42]]+[(i,hiss(.08,270,4400,56)) for i in [0,.16,.42]])
    save('Key',.8,[(i*.11,tone(f,.53),.5) for i,f in enumerate((660,880,1320))])
    save('Safe',.67,[(0,hiss(.36,370,3100,22)),(.24,tone(255,.32,4,65)),(.27,hiss(.37,40,1200,12))])
    save('Launch',.35,[(0,tone(160,.22,3,1200)),(.03,hiss(.31,1700,6500,13))])
    save('Deposit',.85,[(i*.12,tone(f,.47),.55) for i,f in enumerate((392,493.88,587.33,783.99))])
    save('Food',.5,[(0,tone(552,.3,2,114)),(.26,tone(250,.2,3,660))])
    save('Siren',1.64,[(i*.39,tone(550 if i%2 else 760,.42,1.3,585 if i%2 else 800),.53) for i in range(4)])
    save('Explosion',1.08,[(0,tone(170,.6,5,29)),(0,hiss(1,40,1700,6),2.6),(.07,hiss(.68,700,4000,10))])
    pulse=[]
    for bar,root in enumerate([2,2,10,7,2,5,10,9]):
        for n in range(8):
            beat=(bar*8+n)*.3125
            if n%2==0:
                pulse.append((beat,tone(96,.23,5,32),.28))
                pulse.append((beat,tone(55*2**((root+3+(7 if n==6 else 0))/12),.59,3),.4))
            pulse.append((beat,hiss(.11,5300,9400,52),.038 if n%2 else .072))
            if n in [1,3,4,7]:
                note=55*2**((root+27+[0,7,12,7][[1,3,4,7].index(n)])/12)
                pulse.extend([(beat,tone(note,.4,4),.088),(beat+.469,tone(note,.55,4),.039)])
    save('Pursuit',20,pulse)


if __name__=='__main__':
    generate()
