"""Rebuild the 112 cue from three CC0 field recordings. See docs/AUDIO.md."""
from pathlib import Path
import subprocess
import sys
import wave

import numpy as np


RATE = 24000
OUTPUT = Path(__file__).resolve().parents[3] / 'Assets/_Project/Audio/Siren.wav'


def decode(path):
    pcm = subprocess.check_output([
        'ffmpeg', '-v', 'error', '-i', str(path), '-af', 'highpass=f=85',
        '-ac', '1', '-ar', str(RATE), '-f', 'f32le', '-'
    ])
    return np.frombuffer(pcm, '<f4')


def section(source, start, end, fade_in=.008, fade_out=.02):
    a, b = round(start * RATE), round(end * RATE)
    if b > len(source):
        raise ValueError(f'Expected a recording at least {end} seconds long')
    part = source[a:b].copy()
    n, m = round(fade_in * RATE), round(fade_out * RATE)
    part[:n] *= np.linspace(0, 1, n)
    part[-m:] *= np.linspace(1, 0, m)
    return part


def police_call(folder):
    pickup = decode(folder / '422651_6227951-hq.mp3')
    keys = decode(folder / '76927_1045209-hq.mp3')
    cruiser = decode(folder / '159755_221578-hq.mp3')

    # The handset recording has keys 1 through 9 followed by 0.
    one = section(keys, .325, .515)
    two = section(keys, 1.155, 1.345)
    # Stop before the officer speaks. Ride the gain down as the car approaches.
    siren = section(cruiser, 10.32, 13.86, .16, .55)
    t = np.arange(len(siren)) / RATE
    db = np.interp(t, [0, .6, 1.55, 2.15, 2.53, 3.54], [4, 3, 0, -2, -10, -10])
    siren *= 10 ** (db / 20)
    call = np.concatenate((
        section(pickup, .065, .43, .01, .07) * 3.4,
        one, one * .93, two * 1.12,
        np.zeros(round(.08 * RATE)), siren
    ))
    call *= min(1., .8 / np.max(np.abs(call)))
    with wave.open(str(OUTPUT), 'wb') as audio:
        audio.setparams((1, 2, RATE, 0, 'NONE', 'NONE'))
        audio.writeframes(np.rint(call * 32767).astype('<i2').tobytes())


if __name__ == '__main__':
    police_call(Path(sys.argv[1]))
