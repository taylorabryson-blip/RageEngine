#!/usr/bin/env python3
# Rage Engine 0.90 - more real agony: pain screams, shrieks, groans, whimpers and moans for men and women, cut from
# real recordings at build time (Freesound previews). Each recording is split where the voice stops, the usable
# takes are normalised and added to the mod's existing voice pools (NRE_ScreamM/F, NRE_PainM/F) and the new agony
# pools (NRE_AgonyM/F - the long moans and whimpers of a man who's badly hurt or poisoned).
import os, re, subprocess, sys, urllib.request, glob
S = sys.argv[1]            # dist/RageEngine/Sounds
CRED = sys.argv[2]         # credits file to append to
UA = {"User-Agent": "Mozilla/5.0"}
SRC = [
    # page, pool, max takes, min len, max len, credit
    ("https://freesound.org/s/325548/", "NRE_ScreamM", 6, 0.5, 3.2, "\"Man screaming.wav\" by Archeos https://freesound.org/s/325548/"),
    ("https://freesound.org/s/530471/", "NRE_ScreamM", 5, 0.6, 3.5, "\"male scream pain torture.wav\" by martian https://freesound.org/s/530471/"),
    ("https://freesound.org/s/180351/", "NRE_ScreamM", 1, 0.5, 3.0, "\"Shriek male\" by jorickhoofd https://freesound.org/s/180351/"),
    ("https://freesound.org/s/344681/", "NRE_AgonyM", 8, 0.8, 4.5, "\"Pain part 2: groan, torture, suffering\" by kentspublicdomain https://freesound.org/s/344681/ - CC0"),
    ("https://freesound.org/s/482818/", "NRE_ScreamF", 3, 0.4, 3.5, "\"R21-30-Woman Screams.wav\" by craigsmith https://freesound.org/s/482818/"),
    ("https://freesound.org/s/30279/", "NRE_ScreamF", 2, 0.5, 3.5, "\"screams and pain\" (three women) https://freesound.org/s/30279/"),
    ("https://freesound.org/s/482820/", "NRE_AgonyF", 5, 0.6, 4.5, "\"R21-34-Woman Whimpers.wav\" by craigsmith https://freesound.org/s/482820/"),
    ("https://freesound.org/s/482819/", "NRE_AgonyF", 4, 0.6, 4.5, "\"R21-31-Woman Moans.wav\" by craigsmith https://freesound.org/s/482819/"),
    ("https://freesound.org/s/482820/", "NRE_PainF", 3, 0.3, 1.4, "\"R21-34-Woman Whimpers.wav\" by craigsmith https://freesound.org/s/482820/"),
]

def get(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=60).read()

def run(*a):
    return subprocess.run(a, capture_output=True, text=True)

def segments(wav, total):
    r = run("ffmpeg", "-nostdin", "-i", wav, "-af", "silencedetect=n=-34dB:d=0.22", "-f", "null", "-")
    starts = [float(x) for x in re.findall(r"silence_start: ([\d.]+)", r.stderr)]
    ends = [float(x) for x in re.findall(r"silence_end: ([\d.]+)", r.stderr)]
    segs, t = [], 0.0
    for a, b in zip(starts, ends + [total]):
        if a - t > 0.05: segs.append((t, a))
        t = b
    if total - t > 0.05: segs.append((t, total))
    return segs

def loud(wav, a, d):
    r = run("ffmpeg", "-nostdin", "-ss", str(a), "-t", str(d), "-i", wav, "-af", "volumedetect", "-f", "null", "-")
    m = re.search(r"mean_volume: ([-\d.]+) dB", r.stderr)
    return float(m.group(1)) if m else -99.0

added = []
for i, (page, pool, n, lo, hi, credit) in enumerate(SRC):
    try:
        html = get(page).decode("utf-8", "ignore")
        m = re.search(r"https://cdn\.freesound\.org/previews/[^\"']*-hq\.mp3", html)
        if not m: print("MISSING preview:", page); continue
        mp3 = f"/tmp/ag{i}.mp3"; wav = f"/tmp/ag{i}.wav"
        open(mp3, "wb").write(get(m.group(0)))
        run("ffmpeg", "-nostdin", "-loglevel", "error", "-y", "-i", mp3, "-ac", "1", "-ar", "22050", wav)
        total = float(run("ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", wav).stdout.strip() or 0)
        cands = []
        for a, b in segments(wav, total):
            d = b - a
            if d < lo: continue
            d = min(d, hi)
            cands.append((loud(wav, a, d), a, d))
        cands.sort(reverse=True)
        k = len(glob.glob(os.path.join(S, pool + "_*.wav")))
        took = 0
        for lv, a, d in cands[:n]:
            k += 1
            out = os.path.join(S, f"{pool}_{k}.wav")
            fade = min(0.2, d * 0.25)
            run("ffmpeg", "-nostdin", "-loglevel", "error", "-y", "-ss", f"{max(0, a - 0.04):.3f}", "-t", f"{d + 0.08:.3f}", "-i", wav,
                "-af", f"loudnorm=I=-16:TP=-1.5,afade=t=in:d=0.02,afade=t=out:st={max(0.01, d + 0.08 - fade):.3f}:d={fade:.3f}",
                "-ar", "22050", "-c:a", "pcm_s16le", out)
            if os.path.exists(out): took += 1; added.append(os.path.basename(out))
        print(f"{pool}: {took} takes from {page}")
        if took: open(CRED, "a").write(f"{pool} (+{took}): {credit}\n")
    except Exception as e:
        print("MISSING:", page, e)
print("added", len(added), " ".join(added))
