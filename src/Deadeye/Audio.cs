// Deadeye - sounds (real recordings: WAV files in the mod's Sounds folder, read at startup) and the Deadeye core.
using System;
using System.Collections.Generic;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Sfx
    {
        static readonly Dictionary<string, List<AudioClip>> clips = new Dictionary<string, List<AudioClip>>();
        static GameObject host; static AudioSource heart; static readonly List<AudioSource> oneShots = new List<AudioSource>();

        internal static void LoadAll(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return;
            string dir = Path.Combine(folder, "Sounds");
            if (!Directory.Exists(dir)) { DeadeyeScript.Log("no Sounds folder"); return; }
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
                catch (Exception e) { DeadeyeScript.Log("bad sound " + f + ": " + e.Message); }
            }
            DeadeyeScript.Log($"loaded {n} sounds");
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
            if (host == null) { host = new GameObject("Deadeye_Audio"); UnityEngine.Object.DontDestroyOnLoad(host); }
            return host;
        }

        /// In your head (not placed in the world).
        internal static void Play2D(string key, float vol, float pitch = 1f)
        {
            var clip = Pick(key); if (clip == null) return;
            DeadeyeScript.Guard("sound", () =>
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
            DeadeyeScript.Guard("sound", () =>
            {
                var go = new GameObject("Deadeye_SFX"); go.transform.position = pos;
                var src = go.AddComponent<AudioSource>();
                src.clip = clip; src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 40f;
                src.volume = vol; src.pitch = pitch * UnityEngine.Random.Range(0.96f, 1.04f); src.dopplerLevel = 0f;
                src.Play();
                UnityEngine.Object.Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.2f);
            });
        }

        /// The heartbeat loop: k = 0 silent .. 1 full.
        internal static void Heartbeat(float k)
        {
            float vol = k * DeadeyeScript.HeartVolume;
            if (vol <= 0.001f) { if (heart != null && heart.isPlaying) heart.Stop(); return; }
            if (heart == null)
            {
                var clip = Pick("DE_Heartbeat"); if (clip == null) return;
                heart = Host().AddComponent<AudioSource>();
                heart.clip = clip; heart.loop = true; heart.spatialBlend = 0f; heart.dopplerLevel = 0f; heart.ignoreListenerPause = true;
            }
            heart.volume = vol;
            if (!heart.isPlaying) heart.Play();
        }
    }

    /// The Deadeye core: with the temple tap it is Deadeye's own meter; with the game's slow-mo it is your focus.
    internal static class Core
    {
        internal static float Value = 1f;
        internal static float showUntil;

        static Mana M => Player.local != null && Player.local.creature != null ? Player.local.creature.mana : null;
        static bool FocusIsCore => DeadeyeScript.owner == DeadeyeScript.Owner.Game || (DeadeyeScript.owner == DeadeyeScript.Owner.None && !DeadeyeScript.UseTempleTap);

        internal static float Shown
        {
            get
            {
                if (FocusIsCore)
                {
                    var m = M; if (m == null) return 0f;
                    float max = m.MaxFocus; return max > 0f ? Mathf.Clamp01(m.currentFocus / max) : 0f;
                }
                return DeadeyeScript.InfiniteCore ? 1f : Value;
            }
        }

        internal static void Tick(bool active)
        {
            float dt = Time.unscaledDeltaTime;
            if (active && DeadeyeScript.owner == DeadeyeScript.Owner.Own) { if (!DeadeyeScript.InfiniteCore) Value -= dt / DeadeyeScript.CoreSeconds; }
            else if (!active) Value += dt / 60f;              // a full core refills on its own in a minute
            Value = Mathf.Clamp01(Value);
        }

        internal static void Add(float g)
        {
            showUntil = Time.unscaledTime + 2.5f;
            if (FocusIsCore) { var m = M; if (m != null) { float max = m.MaxFocus; if (max > 0f) m.currentFocus = Mathf.Min(max, m.currentFocus + g * max); } }
            else Value = Mathf.Clamp01(Value + g);
        }

        internal static void Spend(float g)
        {
            if (DeadeyeScript.InfiniteCore && !FocusIsCore) return;
            if (FocusIsCore) { var m = M; if (m != null) { float max = m.MaxFocus; if (max > 0f && !Mana.infiniteFocus) m.currentFocus = Mathf.Max(0f, m.currentFocus - g * max); } }
            else Value = Mathf.Max(0f, Value - g);
        }

        internal static void OnBegin() { showUntil = Time.unscaledTime + 1f; }
    }
}
