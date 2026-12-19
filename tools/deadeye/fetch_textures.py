"""Fetch CC0 photo-scanned PBR textures from Poly Haven for the Deadeye maps (desert, sandstone, canyon rock, dry ground, scrub).
Runs in CI (the build box can reach polyhaven.com). Writes out/tex/<id>_{diff,nor_gl,rough,disp}_2k.jpg/png + list.txt."""
import json, os, urllib.request, time
OUT = "out/tex"; os.makedirs(OUT, exist_ok=True)
UA = {"User-Agent": "Deadeye-mod-builder/1.0"}
def get(u):
    for a in range(4):
        try: return urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=60).read()
        except Exception as e: print("retry", u, e); time.sleep(3)
    raise RuntimeError(u)
assets = json.loads(get("https://api.polyhaven.com/assets?t=textures"))
want = ("sand", "desert", "sandstone", "cliff", "canyon", "rock", "dry", "arid", "gravel", "dirt", "ground", "soil", "pebble", "mud")
pick = []
lines = []
for k, v in assets.items():
    tags = set(t.lower() for t in v.get("tags", [])) | set(c.lower() for c in v.get("categories", []))
    lines.append(f"{k}\t{v.get('name')}\t{','.join(sorted(tags))}")
    if any(any(w in t for w in want) for t in tags) or any(w in k for w in want): pick.append(k)
open(os.path.join(OUT, "list.txt"), "w").write("\n".join(sorted(lines)))
print(len(pick), "picked")
ONLY = [x for x in os.environ.get("TEX_IDS", "").split(",") if x]
RES = "2k" if ONLY else "1k"
MAPS = (("Diffuse", "diff"), ("nor_gl", "nor_gl"), ("Rough", "rough")) if ONLY else (("Diffuse", "diff"),)
if ONLY: pick = ONLY
for k in sorted(pick):
    try:
        f = json.loads(get(f"https://api.polyhaven.com/files/{k}"))
        for mp, key in MAPS:
            m = f.get(mp) or {}
            res = m.get(RES)
            if not res: continue
            ent = res.get("jpg") or res.get("png")
            if not ent: continue
            url = ent["url"]; ext = url.rsplit(".", 1)[1]
            open(os.path.join(OUT, f"{k}_{key}_{RES}.{ext}"), "wb").write(get(url))
        print("ok", k)
    except Exception as e: print("skip", k, e)
