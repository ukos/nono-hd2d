import json, sys, numpy as np, subprocess, os
SR = 32000
S = json.load(open("songs.json", encoding="utf-8"))
def fr(m): return 440.0 * 2 ** ((m - 69) / 12)
def env(n, dur, vol, hold):
    t = np.arange(n) / SR
    e = np.zeros(n)
    a = 0.012
    up = t < a; e[up] = vol * t[up] / a
    if hold:
        s = max(0.012, dur - 0.09)
        mid = (t >= a) & (t < s); e[mid] = vol
        dn = (t >= s) & (t < dur); e[dn] = vol * (0.0008 / vol) ** ((t[dn] - s) / (dur - s))
    else:
        dn = (t >= a) & (t < dur); e[dn] = vol * (0.0008 / vol) ** ((t[dn] - a) / (dur - a))
    return e
def wave(kind, f, n):
    ph = (np.arange(n) / SR * f) % 1.0
    if kind == "square": return np.where(ph < 0.5, 1.0, -1.0)
    return 4 * np.abs(ph - 0.5) - 1.0
def add(buf, t0, sig):
    i = int(t0 * SR); j = min(len(buf), i + len(sig))
    if i < len(buf): buf[i:j] += sig[:j - i]
def tone(buf, m, t, dur, kind, vol, hold=False):
    n = int((dur + 0.05) * SR); add(buf, t, wave(kind, fr(m), n) * env(n, dur, vol, hold))
rng = np.random.default_rng(3)
def kick(buf, t):
    n = int(0.16 * SR); tt = np.arange(n) / SR
    f = 120 * (42 / 120) ** np.minimum(tt / 0.1, 1.0); ph = np.cumsum(f) / SR
    e = 0.16 * (0.0008 / 0.16) ** np.minimum(tt / 0.14, 1.0)
    add(buf, t, np.sin(2 * np.pi * ph) * e)
def noise(buf, t, dur, vol):
    n = int((dur + 0.02) * SR); tt = np.arange(n) / SR
    add(buf, t, (rng.random(n) * 2 - 1) * vol * (0.0008 / vol) ** np.minimum(tt / dur, 1.0))
def stepsToNext(arr, i, ln):
    for k in range(1, 9):
        if arr[(i + k) % ln]: return k
    return 8
def render_song(S_, loops=3):
    stepDur = 60 / S_["bpm"] / 2; spb = S_.get("spb", 8); ln = S_.get("len", 64)
    total = stepDur * ln * loops + 3.0
    buf = np.zeros(int(total * SR))
    t = 0.0
    for lp in range(loops):
        for step in range(ln):
            bar, s = step // spb, step % spb
            m = S_["mel"][step]
            if m:
                if S_.get("hold"): tone(buf, m, t, stepDur * stepsToNext(S_["mel"], step, ln), "square", 0.042, True)
                else: tone(buf, m, t, stepDur * S_.get("sus", 1.7), "square", 0.042)
            bp = S_["bassPat"][s]
            if bp: tone(buf, S_["bassRoot"][bar] + (7 if bp == 2 else 12 if bp == 3 else 0), t, stepDur * S_.get("bsus", 1.4), "triangle", 0.075)
            if S_.get("mel2"):
                m2 = S_["mel2"][step]
                if m2:
                    if S_.get("hold"): tone(buf, m2, t, stepDur * stepsToNext(S_["mel2"], step, ln), "square", 0.024, True)
                    else: tone(buf, m2, t, stepDur * S_.get("sus", 1.7), "square", 0.024)
            if S_.get("pad") and (s == 0 or s == spb // 2):
                for pn in S_["pad"][bar]: tone(buf, pn, t, stepDur * 3.8, "triangle", 0.015)
            if S_.get("drmK") and S_["drmK"][s]: kick(buf, t)
            if S_.get("drmS") and S_["drmS"][s]: noise(buf, t, 0.09, 0.05)
            if S_.get("drmH") and S_["drmH"][s]: noise(buf, t, 0.03, 0.026)
            t += stepDur
    dry = buf * 0.9
    wet = S_.get("echo", 0)
    if wet:
        d = int(0.23 * SR)
        # 簡易（ブロック処理）: 遅延ごとに低域通過した反響を足す
        out = dry.copy(); tap = dry.copy()
        for k in range(1, 9):
            tap = np.concatenate([np.zeros(d), tap[:-d]]) * 0.34
            # 一次ローパス
            out += wet * tap
        dry = out
    L = int(round(stepDur * ln * SR))
    seg = dry[L:2 * L].copy()
    pk = np.max(np.abs(seg)); seg *= 0.7 / max(pk, 1e-6)
    return seg
if __name__ == "__main__":
    os.makedirs("out", exist_ok=True)
    names = sys.argv[1:] or ["labyrinth"]
    import soundfile as sf
    for nme in names:
        seg = render_song(S[nme])
        sf.write(f"out/{nme}.wav", seg.astype(np.float32), SR)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", f"out/{nme}.wav", "-c:a", "libvorbis", "-q:a", "2", f"out/{nme}.ogg"])
        print(nme, len(seg) / SR, "s", os.path.getsize(f"out/{nme}.ogg") // 1024, "KB")
