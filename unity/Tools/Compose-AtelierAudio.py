"""Render the original village, dungeon and photo scores and material sounds as PCM WAV."""
from array import array
from functools import lru_cache
from math import exp, pi, sin, sqrt, tanh
from pathlib import Path
from random import Random
import sys
import wave

RATE = 24000
TAU = 2 * pi
AUDIO = Path(__file__).resolve().parents[1] / "Assets/Audio"


def save(path, channels, samples):
    peak = max(abs(value) for value in samples) or 1
    pcm = array("h", (round(value * 22500 / peak) for value in samples))
    if sys.byteorder != "little":
        pcm.byteswap()
    with wave.open(str(path), "wb") as file:
        file.setparams((channels, 2, RATE, 0, "NONE", "not compressed"))
        file.writeframes(pcm.tobytes())


@lru_cache(maxsize=192)
def note(pitch, length, voice):
    freq = 440 * 2 ** ((pitch - 69) / 12)
    sound = array("f")
    for i in range(round(RATE * length)):
        t = i / RATE
        phase = TAU * freq * t
        final = min(1, (length - t) / .09)
        if voice == "bow":
            v = (sin(phase) + .31*sin(2*phase) + .12*sin(3*phase)) * min(1,t/.18) * exp(-.75*t)
        elif voice == "glass":
            v = (sin(phase) + .26*sin(2.01*phase)*exp(-t*3) + .1*sin(3.98*phase)) * min(1,t/.012)*exp(-2.4*t)
        else:
            v = (sin(phase) + .36*sin(2*phase)*exp(-5*t) + .16*sin(3*phase)*exp(-8*t)) * min(1,t/.008)*exp(-3.1*t)
        sound.append(v * final)
    return sound


def score(name, bpm, roots, intervals, melody, voice):
    beat = 60 / bpm
    frames = round(len(roots) * 4 * beat * RATE)
    mix = array("f",[0]) * (2 * frames)

    def play(at, pitch, beats, timbre, level, pan):
        sound = note(pitch, round(beats*beat, 4), timbre)
        for delay, gain, position in ((0,1,pan),(.29,.14,1-pan)):
            start = round((at*beat + delay)*RATE)
            left, right = level*gain*sqrt(1-position), level*gain*sqrt(position)
            for i, sample in enumerate(sound):
                k = 2*((start+i) % frames)
                mix[k] += left*sample
                mix[k+1] += right*sample

    for bar, root in enumerate(roots):
        start = bar*4
        chord = [root+i for i in intervals[bar % len(intervals)]]
        play(start, root-12, 3.9, "bow", .36, .48)
        play(start+.04, chord[2], 3.5, "bow", .12, .28)
        for i, step in enumerate(melody[bar % len(melody)]):
            if step is not None:
                play(start+i*.5, chord[step % len(chord)] + 12*(step//len(chord)),
                     1.8 if voice=="glass" else 1.1, voice, .33 if i%2==0 else .24, .65)
        play(start+2.5, chord[1], 1.35, "pluck", .18, .22)
    save(AUDIO / "BGM" / ("bgm_"+name+"_loop.wav"), 2, mix)


def sound(name, modes, length, noise, seed):
    rng = Random(seed)
    signal = array("f")
    last = 0
    for i in range(round(RATE*length)):
        t = i/RATE
        new = rng.uniform(-1,1)
        hiss = (new-last)*noise*exp(-37*t)
        last = new
        body = sum(amp*sin(TAU*freq*t)*exp(-decay*t) for freq,amp,decay in modes)
        signal.append(tanh(body+hiss) * min(1,t/.004,(length-t)/.035))
    save(AUDIO / "SFX" / ("sfx_"+name+".wav"), 1, signal)


if __name__ == "__main__":
    score("village", 92, (55,60,57,62,55,52,60,62), ((0,4,7,11),(0,4,7,9),(0,3,7,10),(0,4,7,9)),
          ((3,None,4,2,None,1,2,None),(2,3,None,1,4,None,2,1),(1,None,3,4,2,None,1,None),(2,1,None,0,None,2,None,None)), "pluck")
    score("dungeon", 76, (50,50,46,48,50,53,46,45), ((0,3,7,10),(0,5,7,12)),
          ((0,None,None,2,1,None,0,None),(0,None,2,None,None,1,None,3),(0,2,None,None,1,None,2,None)), "bow")
    score("photo", 68, (60,57,53,55,60,64,53,55), ((0,4,7,11),(0,3,7,10),(0,4,7,9),(0,2,7,12)),
          ((4,None,None,3,None,None,2,None),(None,2,None,None,3,None,None,None),(1,None,None,None,4,None,3,None)), "glass")
    for i in range(2):
        sound("footstep_wood_"+str(i+1), [(135+i*12,.8,32),(370+i*16,.3,48)], .22,.10,10+i)
        sound("footstep_bridge_"+str(i+1), [(88+i*7,.8,19),(284+i*12,.43,25),(579,.16,31)], .32,.14,20+i)
    sound("snack", [(480,.5,25),(720,.3,21),(970,.19,14)], .28,.13,31)
    sound("furniture_place", [(102,.8,17),(246,.5,27),(490,.21,43)], .32,.13,41)
    sound("furniture_turn", [(340,.35,27),(518,.49,25),(696,.18,36)], .21,.09,42)
