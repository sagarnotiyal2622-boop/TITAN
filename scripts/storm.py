"""Mix thunder at the last hardening cue into the original advanced score (16-bit stereo)."""
import array
import json
import math
import pathlib
import random
import sys
import wave

root = pathlib.Path(__file__).resolve().parent.parent
peak = json.loads((root / 'assets/cues.json').read_text())['deepen']['peak']
rng = random.Random(405)
with wave.open(sys.argv[1], 'rb') as source:
    assert source.getnchannels() == 2 and source.getsampwidth() == 2
    rate = source.getframerate()
    pcm = array.array('h', source.readframes(source.getnframes()))
low = mid = high = 0.
for i in range(len(pcm) // 2):
    t = i / rate - peak
    n = rng.uniform(-1, 1)
    low += .014 * (n - low)
    mid += .055 * (n - mid)
    high += .33 * (n - high)
    for ch in range(2):
        d = t - ch * .009
        strike = sum(math.exp(-45*(d-s)) for s in (-.41, -.14, 0, .076, .24) if d >= s)
        echo = sum(math.exp(-3.9*(d-s)) * min(1, 55*(d-s)) for s in (0., .115, .31, .59) if d > s)
        rumble = (1.42*low + .65*mid + .061*math.sin(2*math.pi*(96-12*d)*d)) * echo
        rise = max(0, 1-abs(d+.45)/.45)
        thunder = (.08*n + .17*high)*strike + rumble + rise*.23*mid
        end = min(1., (len(pcm)//2-i)/(.18*rate))
        pcm[2*i+ch] = int(28100*math.tanh(pcm[2*i+ch]/31000 + thunder*end))
with wave.open(sys.argv[2], 'wb') as out:
    out.setparams((2, 2, rate, 0, 'NONE', 'not compressed'))
    out.writeframes(pcm.tobytes())

