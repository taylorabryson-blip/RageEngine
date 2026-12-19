"""Runs in GitHub Actions (the runner can reach the web). Collects real Native American recordings for Deadeye's Native lands:
  - Library of Congress, Omaha Powwow Project (1983, recorded at the Omaha tribal powwow in Macy, Nebraska): full powwow songs
    sung by Omaha drum groups - the music of Native Canyon and the Natives' fights
  - freesound.org: recordings of war cries / whoops for the Dog Fighters (candidates; picked by hand afterwards)
Everything lands in out/audio/ with manifest.json (title, source page, licence/rights line, file)."""
import json, os, re, sys, time, urllib.request, urllib.parse, functools
print = functools.partial(print, flush=True)
T0 = time.time(); BUDGET = 24 * 60
OUT = 'out/audio'; os.makedirs(OUT, exist_ok=True)
UA = {'User-Agent': 'Mozilla/5.0 (Deadeye mod build; contact via github.com/taylorabryson-blip/RageEngine)'}
man = []
def get(url, binary=False, tries=2):
    if time.time() - T0 > BUDGET: return None
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=25) as r:
                b = r.read(); return b if binary else b.decode('utf-8', 'replace')
        except Exception as e:
            print('  fail', url, e); time.sleep(3 + 4 * i)
    return None
def mp3s(o, out):
    if isinstance(o, dict):
        for v in o.values(): mp3s(v, out)
    elif isinstance(o, list):
        for v in o: mp3s(v, out)
    elif isinstance(o, str) and o.lower().endswith('.mp3') and o.startswith('http'): out.append(o)

# ---------------- Library of Congress: Omaha Powwow Project songs
def loc():
    seen = 0; items = []
    for q in ['https://www.loc.gov/collections/omaha-indian-music/?fo=json&c=100&q=song&fa=online-format:audio',
              'https://www.loc.gov/search/?fo=json&c=100&q=omaha+powwow+song&fa=online-format:audio']:
        url = q
        for page in range(3):
            t = get(url)
            if not t: break
            try: d = json.loads(t)
            except Exception: print('  not json', url); break
            for r in d.get('results', []):
                title = r.get('title') or ''; date = str(r.get('date') or '')
                rid = r.get('id') or r.get('url') or ''
                if not rid or rid in [x[0] for x in items]: continue
                items.append((rid, title, date))
            nxt = (d.get('pagination') or {}).get('next')
            if not nxt: break
            url = nxt
    print('LoC items found:', len(items))
    # prefer the 1983 powwow recordings (full drum groups), then everything else (the 1890s cylinders are very noisy)
    items.sort(key=lambda x: (0 if '1983' in x[2] else 1, x[1]))
    for rid, title, date in items:
        if seen >= 24 or time.time() - T0 > BUDGET * 0.6: break
        tl = title.lower()
        if 'commentary' in tl or 'interview' in tl or 'speech' in tl or 'talk' in tl: continue   # songs only, not people talking about them
        if not (date.startswith('1983-08') or 'powwow' in tl): continue                      # the Omaha powwow itself (August 1983)
        if not ('song' in tl or 'dance' in tl): continue
        u = rid if rid.startswith('http') else 'https://www.loc.gov' + rid
        u = u.split('?')[0].rstrip('/') + '/?fo=json'
        time.sleep(4)                                                                         # the LoC allows only a few requests a minute
        t = get(u)
        if not t: time.sleep(30); continue
        try: d = json.loads(t)
        except Exception: continue
        found = []; mp3s(d.get('resources', d), found)
        if not found: continue
        f = f'loc_{seen:02d}.mp3'; b = get(found[0], binary=True)
        if not b or len(b) < 20000: continue
        open(os.path.join(OUT, f), 'wb').write(b)
        item = d.get('item', {}) or {}
        man.append({'file': f, 'title': title, 'date': date, 'source': u.replace('?fo=json', ''), 'media': found[0],
                    'rights': ' '.join(item.get('rights', []) if isinstance(item.get('rights'), list) else [str(item.get('rights', ''))])[:300],
                    'contributors': item.get('contributor_names', item.get('contributors', []))})
        print('  got', f, title, date); seen += 1; time.sleep(1)

# ---------------- freesound: war cries (preview mp3s are public)
def freesound():
    ids = []
    for q in ['war cry native american', 'war whoop', 'native american war cry', 'lulu trill', 'indian war cry', 'powwow singing', 'war chant']:
        t = get('https://freesound.org/search/?q=' + urllib.parse.quote(q) + '&s=Rating+desc')
        if not t: continue
        for m in re.finditer(r'/people/([^/"]+)/sounds/(\d+)/', t):
            k = (m.group(1), m.group(2))
            if k not in ids: ids.append(k)
    print('freesound candidates:', len(ids))
    n = 0
    for user, sid in ids[:45]:
        page = get(f'https://freesound.org/people/{user}/sounds/{sid}/')
        if not page: continue
        pm = re.search(r'https://cdn\.freesound\.org/previews/[^"]*-hq\.mp3', page)
        if not pm: continue
        title = (re.search(r'<title>(.*?)</title>', page, re.S) or [None, ''])[1].strip()
        lic = 'CC0' if 'publicdomain/zero' in page else 'CC BY 4.0' if 'licenses/by/4.0' in page else 'CC BY 3.0' if 'licenses/by/3.0' in page else 'CC BY-NC' if 'by-nc' in page else 'unknown'
        desc = re.search(r'<div[^>]*id="soundDescriptionSection"[^>]*>(.*?)</div>', page, re.S)
        b = get(pm.group(0), binary=True)
        if not b: continue
        f = f'fs_{sid}.mp3'; open(os.path.join(OUT, f), 'wb').write(b)
        man.append({'file': f, 'title': title, 'user': user, 'source': f'https://freesound.org/s/{sid}/', 'licence': lic,
                    'description': re.sub('<[^>]+>', ' ', desc.group(1))[:400] if desc else ''})
        n += 1; time.sleep(0.5)
    print('freesound got', n)

loc(); freesound()
json.dump(man, open(os.path.join(OUT, 'manifest.json'), 'w'), indent=1)
print('total files', len(man))
