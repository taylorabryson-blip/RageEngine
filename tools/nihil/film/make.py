# renders every scene with draw, puts the captions on, mixes the mod's sounds, encodes one mp4
import json, subprocess, sys, wave, numpy as np, cairocffi as cairo
W, H, FPS = 1280, 720, 24
OUT = '/home/claude/n3d/out'
meta = json.load(open(f'{OUT}/meta_all.json'))
CHARGED = {'title', 'charge', 'vortex', 'slam', 'swallow', 'hole', 'matter', 'liberation', 'rise', 'yank', 'end'}

def caption(fr, sc, t, length):
    s = cairo.ImageSurface.create_for_data(memoryview(fr), cairo.FORMAT_RGB24, W, H) if False else None
    surf = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H); c = cairo.Context(surf)
    k = min(1, max(0, (t - .35) / .35)) * min(1, max(0, (length - t) / .3))
    if k <= 0: return None
    big = sc['name'] in ('title', 'end')
    if big:
        c.select_font_face('Inter', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD); c.set_font_size(78)
        e = c.text_extents(sc['title']); x = (W - e[2]) / 2; y = H * .2 + 30
        c.set_source_rgba(0, 0, 0, .55 * k); c.move_to(x + 3, y + 3); c.show_text(sc['title'])
        c.set_source_rgba(.96, .96, .98, k); c.move_to(x, y); c.show_text(sc['title'])
        c.select_font_face('Inter', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_NORMAL); c.set_font_size(27)
        e = c.text_extents(sc['sub']); x = (W - e[2]) / 2; y += 52
        c.set_source_rgba(0, 0, 0, .6 * k); c.move_to(x + 2, y + 2); c.show_text(sc['sub'])
        c.set_source_rgba(.85, .85, .88, k); c.move_to(x, y); c.show_text(sc['sub'])
    else:
        g = cairo.LinearGradient(0, H - 170, 0, H); g.add_color_stop_rgba(0, 0, 0, 0, 0); g.add_color_stop_rgba(1, 0, 0, 0, .7 * k)
        c.set_source(g); c.rectangle(0, H - 170, W, 170); c.fill()
        c.set_source_rgba(.9, .9, .93, .9 * k); c.rectangle(56, H - 104, 4, 62); c.fill()
        c.select_font_face('Inter', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD); c.set_font_size(40)
        c.set_source_rgba(.97, .97, .99, k); c.move_to(76, H - 70); c.show_text(sc['title'])
        c.select_font_face('Inter', cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_NORMAL); c.set_font_size(22)
        c.set_source_rgba(.82, .82, .86, k); c.move_to(78, H - 40); c.show_text(sc['sub'])
    surf.flush(); a = np.ndarray((H, W, 4), np.uint8, surf.get_data()).copy()
    return a

def mix(events, total, out):
    sr = 48000; buf = np.zeros(int(total * sr) + sr, np.float32); cache = {}
    for (st, name, vol) in events:
        if name not in cache:
            with wave.open(f'/tmp/demo/NihilForce/Sounds/{name}.wav') as w:
                d = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(np.float32) / 32768
                if w.getnchannels() == 2: d = d.reshape(-1, 2).mean(1)
                if w.getframerate() != sr: d = np.interp(np.linspace(0, len(d) - 1, int(len(d) * sr / w.getframerate())), np.arange(len(d)), d)
                cache[name] = d.astype(np.float32)
        d = cache[name]; i = int(st * sr); n = min(len(d), len(buf) - i); buf[i:i + n] += d[:n] * vol
    buf = np.clip(buf / max(1.0, np.abs(buf).max() / 0.89), -1, 1)
    with wave.open(out, 'w') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr); w.writeframes((buf * 32767).astype(np.int16).tobytes())

if __name__ == '__main__':
    target = sys.argv[1]
    enc = subprocess.Popen(['ffmpeg', '-y', '-loglevel', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-',
                            '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '18', '-pix_fmt', 'yuv420p', f'{OUT}/video.mp4'], stdin=subprocess.PIPE)
    events = []; t0 = 0.
    for sc in meta:
        n = sc['frames']; length = n / FPS
        for (t, name, vol) in sc['snd']: events.append((t0 + t, name, vol))
        if sc['name'] in CHARGED:
            for k in range(int(length / 4.5) + 1): events.append((t0 + k * 4.5, 'NF_Hum', .22))
        d = subprocess.Popen(['/home/claude/n3d/draw', f'{OUT}/{sc["name"]}.bin', str(W), str(H)], stdout=subprocess.PIPE)
        for i in range(n):
            raw = d.stdout.read(W * H * 3)
            if len(raw) < W * H * 3: break
            fr = np.frombuffer(raw, np.uint8).reshape(H, W, 3).copy()
            cap = caption(fr, sc, i / FPS, length)
            if cap is not None:
                a = cap[..., 3:4].astype(np.uint16); rgb = cap[..., 2::-1].astype(np.uint16)       # premultiplied BGRA
                fr = (fr.astype(np.uint16) * (255 - a) // 255 + rgb).clip(0, 255).astype(np.uint8)
            enc.stdin.write(fr.tobytes())
        d.wait(); t0 += length; print(sc['name'], 'done', flush=True)
    enc.stdin.close(); enc.wait()
    mix(events, t0, f'{OUT}/audio.wav')
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', f'{OUT}/video.mp4', '-i', f'{OUT}/audio.wav', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '160k', '-shortest', target], check=True)
    print('total', t0)
