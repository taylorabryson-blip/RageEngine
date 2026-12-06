// Nihil Force - sounds (real recordings: WAV files in the mod's Sounds folder, read at startup).
using System;
using System.Collections.Generic;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Nihil
{
    internal static class Sfx
    {
        static readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        static GameObject host; static AudioSource heart; static readonly List<AudioSource> oneShots = new List<AudioSource>();

        internal static void LoadAll(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return;
            string dir = Path.Combine(folder, "Sounds");
            if (!Directory.Exists(dir)) { NihilScript.Log("no Sounds folder"); return; }
            int n = 0;
            foreach (var f in Directory.GetFiles(dir, "*.wav"))
            {
                try
                {
                    var c = FromWav(File.ReadAllBytes(f), Path.GetFileNameWithoutExtension(f)); if (c == null) continue;
                    string name = c.name; int us = name.LastIndexOf('_');
                    string key = us > 0 && int.TryParse(name.Substring(us + 1), out _) ? name.Substring(0, us) : name;
                    if (!clips.TryGetValue(key, out var l)) clips[key] = l = new List<AudioClip>();
                    l.Add(c); n++;
                }
                catch (Exception e) { NihilScript.Log("bad sound " + f + ": " + e.Message); }
            }
            NihilScript.Log($"loaded {n} sounds");
        }

        static AudioClip FromWav(byte[] d, string name)
        {
            if (d.Length < 44 || d[0] != 'R' || d[8] != 'W') return null;
            int p = 12, ch = 1, rate = 44100, bits = 16, fmt = 1, dataPos = -1, dataLen = 0;
            while (p + 8 <= d.Length)
            {
                int size = BitConverter.ToInt32(d, p + 4);
                if (d[p] == 'f' && d[p + 1] == 'm' && d[p + 2] == 't') { fmt = BitConverter.ToInt16(d, p + 8); ch = BitConverter.ToInt16(d, p + 10); rate = BitConverter.ToInt32(d, p + 12); bits = BitConverter.ToInt16(d, p + 22); }
                else if (d[p] == 'd' && d[p + 1] == 'a' && d[p + 2] == 't' && d[p + 3] == 'a') { dataPos = p + 8; dataLen = Math.Min(size, d.Length - dataPos); break; }
                p += 8 + size + (size & 1);
            }
            if (dataPos < 0) return null;
            int bp = bits / 8, total = dataLen / bp;
            var s = new float[total];
            for (int i = 0; i < total; i++) { int o = dataPos + i * bp; s[i] = fmt == 3 ? BitConverter.ToSingle(d, o) : BitConverter.ToInt16(d, o) / 32768f; }
            var clip = AudioClip.Create(name, total / ch, ch, rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        static AudioClip Pick(string key) => clips.TryGetValue(key, out var l) && l.Count > 0 ? l[UnityEngine.Random.Range(0, l.Count)] : null;

        static GameObject Host()
        {
            if (host == null) { host = new GameObject("Nihil_Audio"); UnityEngine.Object.DontDestroyOnLoad(host); }
            return host;
        }

        /// In your head (not placed in the world).
        internal static void Play2D(string key, float vol, float pitch = 1f)
        {
            var clip = Pick(key); if (clip == null) return;
            NihilScript.Guard("sound", () =>
            {
                oneShots.RemoveAll(a => a == null || !a.isPlaying);
                if (oneShots.Count >= 6) return;
                var src = Host().AddComponent<AudioSource>();
                src.clip = clip; src.spatialBlend = 0f; src.volume = vol; src.pitch = pitch; src.dopplerLevel = 0f; src.ignoreListenerPause = true;
                src.Play(); oneShots.Add(src);
                UnityEngine.Object.Destroy(src, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
            });
        }

        /// At a spot in the world.
        internal static void PlayAt(string key, Vector3 pos, float vol, float pitch = 1f)
        {
            var clip = Pick(key); if (clip == null) return;
            NihilScript.Guard("sound", () =>
            {
                var go = new GameObject("Nihil_SFX"); go.transform.position = pos;
                var src = go.AddComponent<AudioSource>();
                src.clip = clip; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 40f;
                src.volume = vol; src.pitch = pitch * UnityEngine.Random.Range(0.96f, 1.04f); src.dopplerLevel = 0f;
                src.Play();
                UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
            });
        }

        /// The void's hum while Nihil is charged: louder with charge, lower and heavier while it pulls someone in.
        static AudioSource hum;
        internal static void Hum(float charge, float pull)
        {
            float vol = Mathf.Clamp01(charge) * 0.55f + pull * 0.35f;
            if (vol <= 0.001f) { if (hum != null && hum.isPlaying) hum.Stop(); return; }
            if (hum == null)
            {
                var clip = Pick("NF_Hum"); if (clip == null) return;
                hum = Host().AddComponent<AudioSource>();
                hum.clip = clip; hum.loop = true; hum.spatialBlend = 0f; hum.dopplerLevel = 0f;
            }
            hum.volume = vol; hum.pitch = 1f - pull * 0.25f;
            if (!hum.isPlaying) hum.Play();
        }
    }
}
