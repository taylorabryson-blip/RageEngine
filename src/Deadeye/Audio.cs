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

        internal static bool Has(string key) => clips.TryGetValue(key, out var l) && l.Count > 0;
        static AudioClip Pick(string key) => clips.TryGetValue(key, out var l) && l.Count > 0 ? l[UnityEngine.Random.Range(0, l.Count)] : null;

        static GameObject Host()
        {
            if (host == null) { host = new GameObject("Deadeye_Audio"); UnityEngine.Object.DontDestroyOnLoad(host); }
            return host;
        }

        /// While Deadeye is on: a hawk crying somewhere far off every few seconds, under the heartbeat.
        static float nextHawk;
        internal static void Ambient(bool on)
        {
            float now = Time.unscaledTime;
            if (!on || DeadeyeScript.RdrSounds) { nextHawk = now + UnityEngine.Random.Range(1.2f, 2.5f); return; }
            if (now < nextHawk) return;
            nextHawk = now + UnityEngine.Random.Range(5f, 10f);
            Play2D("DE_Hawk", 0.5f, UnityEngine.Random.Range(0.88f, 1.02f));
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
            bool rdr = DeadeyeScript.RdrSounds;
            float vol = k * DeadeyeScript.HeartVolume * (rdr ? 0.8f : 1f);
            if (vol <= 0.001f) { if (heart != null && heart.isPlaying) heart.Stop(); return; }
            string want = rdr ? "DE_RdrLoop" : "DE_Heartbeat";                  // Red Dead: Arthur's ticking Deadeye drone
            if (heart != null && heart.clip != null && !heart.clip.name.StartsWith(want)) { UnityEngine.Object.Destroy(heart); heart = null; }
            if (heart == null)
            {
                var clip = Pick(want); if (clip == null) return;
                heart = Host().AddComponent<AudioSource>();
                heart.clip = clip; heart.loop = true; heart.spatialBlend = 0f; heart.dopplerLevel = 0f; heart.ignoreListenerPause = true;
            }
            heart.volume = vol;
            if (!heart.isPlaying) heart.Play();
        }
    }

    /// The Deadeye core: its own meter (shown on your wrist next to health and focus). It drains while Deadeye is on;
    /// kills and critical hits (Cold Blood) refill it, and it slowly refills by itself.
    internal static class Core
    {
        internal static float Value = 1f;
        internal static float showUntil;
        // the yellow bar: extra Deadeye from Snake Oil taken on a full bar; burns first and fades when its time is up
        internal static float Over, overUntil;
        // a Cigar: drains at half rate, marks cost half, for a while
        internal static float boostUntil;
        internal static bool Boosted => Time.unscaledTime < boostUntil;

        internal static void Tick(bool active)
        {
            if (DeadeyeScript.infiniteDeadeye) { Value = 1f; return; }      // debug: never runs out
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            if (Over > 0f && now > overUntil) Over = Mathf.MoveTowards(Over, 0f, dt * 0.5f);
            if (active)
            {
                float drain = dt / Mathf.Max(1f, DeadeyeScript.CoreSeconds) * (Boosted ? 0.5f : 1f) * (DeadeyeScript.SlowAndSteady ? 0.7f : 1f);
                if (Over > 0f) { float take = Mathf.Min(Over, drain); Over -= take; drain -= take; }
                Value -= drain;
            }
            else Value += dt / 75f * (DeadeyeScript.FasterReactions ? 3f : 1f) * Honor.RefillBonus;   // high honor refills faster   // Faster Reactions: refills three times as fast
            Value = Mathf.Clamp01(Value);
        }

        internal static void Add(float g) { showUntil = Time.unscaledTime + 2.5f; Value = Mathf.Clamp01(Value + g); }

        /// Spend part of the bar (in segments). False if there isn't enough.
        internal static bool Spend(float segments)
        {
            if (DeadeyeScript.infiniteDeadeye) return true;
            float f = segments / Mathf.Max(1, DeadeyeScript.Segments);
            if (Over + Value < f) return false;
            float fromOver = Mathf.Min(Over, f); Over -= fromOver; Value = Mathf.Clamp01(Value - (f - fromOver));
            showUntil = Time.unscaledTime + 1.5f;
            return true;
        }

        /// Snake Oil: fills the bar; on a full bar it adds the yellow bar (half a bar more, for 60 seconds).
        /// Take part of the bar (in segments) even if there isn't that much left - what's left goes.
        internal static void Use(float segments)
        {
            if (DeadeyeScript.infiniteDeadeye) return;
            showUntil = Time.unscaledTime + 2.5f;
            float f = segments / Mathf.Max(1, DeadeyeScript.Segments);
            float fromOver = Mathf.Min(Over, f); Over -= fromOver; Value = Mathf.Clamp01(Value - (f - fromOver));
        }

        internal static void SnakeOil()
        {
            showUntil = Time.unscaledTime + 4f;
            if (Value < 0.999f) Value = 1f;
            else { Over = Mathf.Min(0.5f, Over + 0.5f); overUntil = Time.unscaledTime + 60f; }
        }
    }
}
