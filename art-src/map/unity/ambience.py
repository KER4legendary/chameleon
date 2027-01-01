"""Rebuild non-musical CC0 camp loops from the originals listed in docs/AUDIO.md.
Usage: python ambience.py /directory/with/downloads (requires NumPy and ffmpeg).
"""
from pathlib import Path
import re
import subprocess
import sys
import numpy as np
from unity_scene import P, guid


def loop(source, name, channels, fade, gain):
    rate = 48000
    pcm = subprocess.check_output(['ffmpeg','-v','error','-i',str(source),'-ac',str(channels),
                                   '-ar',str(rate),'-f','f32le','-'])
    samples = np.frombuffer(pcm,'<f4').reshape(-1,channels)
    n = round(rate * fade)
    assert len(samples) > 2*n
    # Overlap the two ends, then start playback in the intact middle of the recording.
    angle = np.linspace(0, np.pi/2, n)[:,None]
    seam = samples[-n:]*np.cos(angle) + samples[:n]*np.sin(angle)
    sound = np.vstack((samples[n:-n],seam))*gain
    if name == 'Fireplace':
        # The source lasts under three seconds. Layer two cycles at slightly different
        # speeds so the same pair of pops only recurs after eight passes.
        short = sound[:,0]
        index = np.arange(len(short)*8)
        slow = np.interp(index*.875, np.arange(len(short)), short, period=len(short))
        sound = (.8*np.tile(short,8) + .55*np.roll(slow,len(short)//3))[:,None]
    sound *= min(1., .8 / np.abs(sound).max())
    path = P/'Audio'/(name+'.ogg')
    subprocess.run(['ffmpeg','-v','error','-y','-f','f32le','-ar',str(rate),'-ac',str(channels),
                    '-i','-','-c:a','libvorbis','-q:a','5',str(path)],input=sound.astype('<f4').tobytes(),check=True)
    meta = path.with_suffix('.ogg.meta')
    if not meta.exists():
        settings = (P/'Audio/Grove.ogg.meta').read_text()
        if channels == 1:
            settings = settings.replace('forceToMono: 0','forceToMono: 1').replace('3D: 0','3D: 1')
        meta.write_text(re.sub('guid: .*','guid: '+guid(path),settings))


if __name__ == '__main__':
    folder = Path(sys.argv[1])
    loop(folder/'birds-isaiah658_0.ogg','ForestBirds',2,1.35,1.28)
    loop(folder/'atmosbasement.mp3_.flac','MineDrops',1,.55,1.65)
    loop(folder/'fire-1.wav','Fireplace',1,.18,1.3)
