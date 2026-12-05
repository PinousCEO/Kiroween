"""
Offline synthesiser — mirrors Sound.cs helpers.
Writes WAV files to QA/LanternGarden/sounds/. No playback.
"""
import struct, math, os, random

RATE = 44100
rng = random.Random(7)

def white():
    return rng.random()*2-1

def noise_buf(secs, low, high):
    n = int(secs * RATE)
    d = [white() for _ in range(n)]
    if high > 0:
        a = 1 - math.exp(-2*math.pi*high/RATE); y = 0.0
        for i in range(len(d)):
            y += a*(d[i]-y); d[i] = y
    if low > 0:
        a = 1 - math.exp(-2*math.pi*low/RATE); y = 0.0
        for i in range(len(d)):
            y += a*(d[i]-y); d[i] -= y
    return d

def ping(d, at, hz, decay, gain):
    start = int(at*RATE)
    phase = rng.random()*6.2831
    for i in range(start, len(d)):
        t = (i-start)/RATE
        e = math.exp(-t/max(decay, 1e-9))
        if e < 0.001: break
        d[i] += math.sin(phase + t*hz*6.2831)*e*gain

def thump(d, at, f_from, f_to, decay, gain):
    start = int(at*RATE); phase = 0.0
    for i in range(start, len(d)):
        t = (i-start)/RATE
        e = math.exp(-t/max(decay, 1e-9))
        if e < 0.001: break
        phase += (f_to + (f_from-f_to)*math.exp(-t*18))*6.2831/RATE
        d[i] += math.sin(phase)*e*gain

def burst(d, at, secs, low, high, gain):
    n = noise_buf(secs, low, high)
    start = int(at*RATE)
    for i in range(len(n)):
        if start+i >= len(d): break
        t = i/len(n)
        d[start+i] += n[i]*gain*min(1, t*60)*(1-t)**2

def normalize(d):
    peak = max(abs(v) for v in d) or 1e-6
    g = min(1, 0.92/peak)
    return [v*g for v in d]

def write_wav(path, d):
    d = normalize(d)
    samples = [max(-32768, min(32767, int(v*32767))) for v in d]
    s = struct.pack('<' + 'h'*len(samples), *samples)
    with open(path, 'wb') as f:
        f.write(b'RIFF')
        f.write(struct.pack('<I', 36+len(s)))
        f.write(b'WAVEfmt ')
        f.write(struct.pack('<IHHIIHH', 16, 1, 1, RATE, RATE*2, 2, 16))
        f.write(b'data')
        f.write(struct.pack('<I', len(s)))
        f.write(s)

out = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                   'QA', 'LanternGarden', 'sounds')
os.makedirs(out, exist_ok=True)

clips = {}

# ── Palm Bolt ──────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.18)
burst(d, 0, 0.06, 2000, 8000, 0.8); ping(d, 0, 1200, 0.04, 0.5)
clips['CastBolt'] = d

d = [0.0]*int(RATE*0.35)
thump(d, 0, 80, 30, 0.08, 1.0); burst(d, 0, 0.08, 600, 3000, 0.7)
clips['CastImpact'] = d

# ── Cinder Bloom ───────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.4)
burst(d, 0, 0.12, 500, 3000, 0.8); thump(d, 0, 90, 42, 0.09, 0.6)
clips['CastEmber'] = d

# ── Rime Needle ────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.2)
ping(d, 0, 2800, 0.025, 0.7); burst(d, 0, 0.04, 4000, 12000, 0.5)
clips['CastFrost'] = d

# ── Chain Lightning ────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.3)
for k, hz in enumerate([1200, 1800, 2400]):
    ping(d, k*0.012, hz, 0.015, 0.5)
clips['CastChain'] = d

# ── Wraith Lance ───────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.35)
n = noise_buf(0.2, 500, 3000)
for i in range(len(n)):
    t = i/len(n); d[i] += n[i]*t*(1-t)*4*0.8
thump(d, 0, 110, 55, 0.07, 0.6)
clips['CastLance'] = d

# ── Witchfire Fan ──────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.4)
for k in range(3):
    burst(d, k*0.03, 0.08, 600, 4000, 0.6)
clips['CastFan'] = d

# ── Hollow Nova ────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.6)
thump(d, 0, 50, 25, 0.3, 1.0)
n = noise_buf(0.6, 100, 800)
for i in range(len(d)):
    t = i/len(d); d[i] += n[i]*t*(1-t)*2*0.6
clips['CastNova'] = d

# ── Moon Glaive ────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.35)
ping(d, 0, 1600, 0.09, 0.8); burst(d, 0, 0.06, 800, 4000, 0.5)
clips['CastGlaive'] = d

d = [0.0]*int(RATE*0.4)
ping(d, 0, 1800, 0.14, 0.6); ping(d, 0.05, 2200, 0.1, 0.35)
clips['GlaiveReturn'] = d

# ── Lantern Mine ───────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.15)
ping(d, 0, 3200, 0.018, 0.7); burst(d, 0, 0.03, 2000, 8000, 0.4)
clips['CastMine'] = d

d = [0.0]*int(RATE*1.0)
ping(d, 0.0, 800, 0.08, 0.5); ping(d, 0.4, 800, 0.08, 0.4)
clips['MineArmed'] = d

d = [0.0]*int(RATE*1.5)
thump(d, 0, 150, 38, 0.33, 1.0); burst(d, 0, 0.09, 0, 520, 1.3)
burst(d, 0.004, 0.03, 600, 3200, 0.5)
for k in range(60):
    at = rng.random()**0.5*1.0
    ping(d, at, 1900+rng.random()*8200, 0.02+rng.random()*0.11,
        (0.1+rng.random()*0.3)*(1-at/1.2))
clips['MineDetonate'] = d

# ── Soul Siphon ────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.4)
p = 0.0
for i in range(len(d)):
    t = i/len(d); f = 1200-400*t; p += f*6.2831/RATE
    d[i] = math.sin(p)*math.exp(-t*4)*0.6
clips['CastLeech'] = d

# ── Mirror Aegis ───────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.5)
for k, hz in enumerate([1760, 2200, 2640]):
    ping(d, k*0.022, hz, 0.09, 0.5)
clips['CastAegis'] = d

d = [0.0]*int(RATE*0.4)
thump(d, 0, 110, 55, 0.07, 0.8); burst(d, 0, 0.05, 1500, 6000, 0.5)
clips['AegisBlock'] = d

d = [0.0]*int(RATE*0.2)
burst(d, 0, 0.06, 2000, 9000, 0.8); ping(d, 0, 1600, 0.03, 0.5)
clips['AegisReflect'] = d

# ── Soul Bombs (Echo) ──────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.25)
thump(d, 0, 135, 70, 0.06, 0.8); ping(d, 0.02, 900, 0.07, 0.5)
clips['BombGrab'] = d

d = [0.0]*int(RATE*0.3)
n = noise_buf(0.2, 200, 1200)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*t*(1-t)*4*0.8
clips['BombThrow'] = d

d = [0.0]*int(RATE*1.2)
thump(d, 0, 150, 38, 0.33, 1.0); burst(d, 0, 0.09, 0, 800, 1.2)
for k in range(8):
    ping(d, 0.05+rng.random()*0.4, 1200+rng.random()*4000,
        0.015+rng.random()*0.05, 0.25)
clips['BombBurst'] = d

# ── Gravity Well (Recall) ─────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.7)
phase = 0.0
for i in range(len(d)):
    t = i/len(d); f = 50+70*t; phase += f*6.2831/RATE
    d[i] = math.sin(phase)*(t**0.5)*(1-t*0.3)*0.6
clips['RecallCharge'] = d

d = [0.0]*int(RATE*0.9)
phase = 0.0
for i in range(len(d)):
    t = i/len(d); f = 50+120*t; phase += f*6.2831/RATE
    d[i] = math.sin(phase)*(t**0.5)*(1-t*0.2)*0.6
ping(d, 0.5, 1200, 0.07, 0.5)
clips['RecallPull'] = d

# ── Enemies ───────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.9)
p1 = p2 = 0.0
for i in range(len(d)):
    t = i/len(d); f = 400+200*t*(1+0.05*math.sin(t*180))
    p1 += f*6.2831/RATE; p2 += f*1.3*6.2831/RATE
    env = min(1, t*10)*(1-t)**0.7
    d[i] = (math.sin(p1+1.5*math.sin(p2))*0.5)*env
clips['GhostWail'] = d

d = [0.0]*int(RATE*0.4)
thump(d, 0, 100, 48, 0.07, 0.9)
n = noise_buf(0.2, 600, 2000)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*t*(1-t)*2*0.5
clips['PumpkinBounce'] = d

d = [0.0]*int(RATE*0.4)
n = noise_buf(0.3, 2000, 8000)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*(1-t)*0.7
clips['WraithScythe'] = d

d = [0.0]*int(RATE*0.25)
thump(d, 0, 90, 44, 0.05, 0.7); burst(d, 0, 0.04, 400, 2500, 0.5)
clips['EnemyHit'] = d

d = [0.0]*int(RATE*0.5)
ping(d, 0, 440, 0.12, 0.5); ping(d, 0.07, 294, 0.14, 0.4)
n = noise_buf(0.4, 200, 2000)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*(1-t)*0.3
clips['EnemyDie'] = d

# ── Wave / mana ───────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*1.0)
ping(d, 0, 523, 0.5, 0.8); ping(d, 0, 1047, 0.3, 0.3); ping(d, 0.03, 784, 0.4, 0.4)
clips['WaveStart'] = d

d = [0.0]*int(RATE*1.2)
for k, hz in enumerate([523, 659, 784, 1047]):
    ping(d, k*0.07, hz, 0.55, 0.55)
clips['WaveEnd'] = d

d = [0.0]*int(RATE/3)
ping(d, 0, 196, 0.07, 0.7); ping(d, 0.11, 147, 0.1, 0.6)
clips['ManaDry'] = d

d = [0.0]*int(RATE*0.35)
ping(d, 0, 659, 0.1, 0.5); ping(d, 0.07, 880, 0.08, 0.4)
clips['ManaRestore'] = d

# ── Draft ─────────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*0.6)
for k, hz in enumerate([440, 660, 880]):
    ping(d, k*0.055, hz, 0.14, 0.5)
burst(d, 0.1, 0.06, 2000, 8000, 0.3)
clips['CardReveal'] = d

d = [0.0]*int(RATE*0.4)
ping(d, 0, 587, 0.16, 0.5); ping(d, 0.05, 880, 0.2, 0.4)
ping(d, 0.05, 1760, 0.08, 0.12); thump(d, 0, 140, 70, 0.04, 0.4)
clips['CardSelect'] = d

d = [0.0]*int(RATE*0.5)
thump(d, 0.02, 60, 34, 0.09, 0.5); ping(d, 0, 220, 0.14, 0.4)
clips['TitleBeat'] = d

# ── Boss ──────────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*2.0)
thump(d, 0, 40, 20, 0.6, 1.0); ping(d, 0.1, 220, 0.9, 0.5)
n = noise_buf(1.0, 50, 400)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*(1-t)*0.3
clips['BossAppear'] = d

d = [0.0]*int(RATE*0.9)
phase = 0.0
n = noise_buf(0.9, 80, 1200)
for i in range(len(d)):
    t = i/len(d); f = 60+120*t; phase += f*6.2831/RATE
    d[i] = (math.sin(phase)*0.4 + n[i]*0.4)*t*(1-t*0.3)
clips['BossWindup'] = d

d = [0.0]*int(RATE*2.8)
burst(d, 0, 0.2, 2200, 13000, 1.2)
for k in range(80):
    at = rng.random()**0.4*2.0
    ping(d, at, 1800+rng.random()*9000, 0.02+rng.random()*0.12,
        (0.1+rng.random()*0.35)*(1-at/2.5))
thump(d, 0, 100, 44, 0.25, 0.8)
clips['BossGlassBreak'] = d

d = noise_buf(1.8, 55, 620)
grit = noise_buf(1.8, 900, 3800)
for i in range(len(d)):
    t = i/len(d)
    drag = min(1, t*5)*(1-t)**0.5*(0.5+0.5*abs(math.sin(t*17)))
    d[i] = (d[i]*2.5 + grit[i]*0.3)*drag
thump(d, 1.2, 70, 36, 0.14, 0.7)
clips['BossSwipe'] = d

d = [0.0]*int(RATE*0.5)
ping(d, 0, 2200, 0.04, 0.7); thump(d, 0, 110, 55, 0.07, 0.5)
clips['BossHit'] = d

d = [0.0]*int(RATE*0.3)
burst(d, 0, 0.07, 1500, 6000, 0.6); ping(d, 0.03, 1760, 0.04, 0.4)
clips['BossDodge'] = d

# ── Outcome ───────────────────────────────────────────────────────────────────
d = [0.0]*int(RATE*2.0)
freqs = [261.6, 329.6, 392.0, 523.3, 659.3]
for k, hz in enumerate(freqs):
    ping(d, k*0.11, hz, 0.55, 0.6); ping(d, k*0.11, hz*2, 0.3, 0.15)
clips['Victory'] = d

d = [0.0]*int(RATE*1.0)
ping(d, 0, 220, 0.25, 0.7); ping(d, 0.18, 147, 0.3, 0.6)
n = noise_buf(0.8, 100, 1200)
for i in range(len(n)):
    if i >= len(d): break
    t = i/len(n); d[i] += n[i]*(1-t)*0.3
clips['Defeat'] = d

d = [0.0]*int(RATE*0.4)
ping(d, 0, 587, 0.12, 0.5); ping(d, 0.05, 880, 0.14, 0.4)
ping(d, 0.05, 1760, 0.06, 0.1); thump(d, 0, 140, 70, 0.03, 0.3)
clips['NewRun'] = d

# ── Write ─────────────────────────────────────────────────────────────────────
for name, data in clips.items():
    write_wav(os.path.join(out, name + '.wav'), data)

print("OK", len(clips), "clips ->", out)
