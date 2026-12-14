using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Honor, like Red Dead: how you conduct yourself, kept between sessions.
    ///   Loses honor: killing a man who's knocked out, killing an ally, attacking the Baron.
    ///   Gains honor: sparing a man - you put him down with non-fatal hits and he's still breathing 8 seconds later.
    ///   Killing him after that takes the honor back (and more).
    ///   High honor: your Deadeye core refills faster.  Low honor: your shots in Deadeye hit harder.
    /// The honor bar shows (in view, low) whenever it changes: red for low, white for high, with your honor icon on it.
    internal static class Honor
    {
        internal static float Value;                       // -1 (outlaw) .. 1 (honorable)
        static bool loaded;
        static readonly Dictionary<Creature, bool> wasOut = new Dictionary<Creature, bool>();
        static readonly HashSet<Creature> knockedOut = new HashSet<Creature>();
        static readonly Dictionary<Creature, float> playerHitAt = new Dictionary<Creature, float>();   // when you last hurt him
        static readonly Dictionary<Creature, float> downSince = new Dictionary<Creature, float>();
        static readonly HashSet<Creature> spared = new HashSet<Creature>();                             // already counted as spared
        static float lastBaron;

        static string FilePath => string.IsNullOrEmpty(DeadeyeScript.modFolder) ? null : Path.Combine(DeadeyeScript.modFolder, "Deadeye_honor.txt");
        static void Load()
        {
            if (loaded) return; loaded = true;
            try { var p = FilePath; if (p != null && File.Exists(p)) float.TryParse(File.ReadAllText(p).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out Value); }
            catch { }
            Value = Mathf.Clamp(Value, -1f, 1f);
        }
        static void Save() { try { var p = FilePath; if (p != null) File.WriteAllText(p, Value.ToString("0.000", CultureInfo.InvariantCulture)); } catch { } }
        internal static void Reset() { Load(); Value = 0f; Save(); Show(0f); }

        internal static bool On => DeadeyeScript.honorSystem;
        /// High honor: the core refills up to 30% faster.
        internal static float RefillBonus => On && Value > 0.25f ? 1f + 0.4f * (Value - 0.25f) : 1f;
        /// Low honor: your shots in Deadeye hit up to 20% harder.
        internal static float DamageBonus => On && Value < -0.25f ? 1f + 0.27f * (-Value - 0.25f) : 1f;

        internal static void Change(float d, string why)
        {
            if (!On || d == 0f) return;
            Load();
            Value = Mathf.Clamp(Value + d, -1f, 1f); Save();
            DeadeyeScript.Log($"honor {(d > 0 ? "+" : "")}{d:0.00} ({why}) = {Value:0.00}");
            Show(d);
            if (DeadeyeScript.honorSounds) Sfx.Play2D(d > 0 ? "DE_HonorUp" : "DE_HonorDown", 0.8f);
        }

        // ------------------------------------------------------------------ what counts
        /// Called as a hit lands (before the game applies it): remember if he was already down.
        internal static void BeforeHit(Creature c)
        {
            if (!On || c == null) return;
            bool o = false; try { o = c.brain != null && c.brain.isUnconscious; } catch { }
            wasOut[c] = o;
            if (wasOut.Count > 128) wasOut.Clear();
        }
        internal static void OnPlayerHit(Creature c)
        {
            if (!On || c == null || c.data == null) return;
            playerHitAt[c] = Time.unscaledTime; if (playerHitAt.Count > 128) playerHitAt.Clear();
            var id = (c.data.id ?? "").ToLowerInvariant();
            if (id.Contains("baron") && Time.unscaledTime - lastBaron > 15f) { lastBaron = Time.unscaledTime; Change(-0.15f, "attacked the Baron"); }
        }
        internal static void OnKilled(Creature c, bool byPlayer)
        {
            if (!On || c == null || !byPlayer) return;
            knockedOut.Remove(c); downSince.Remove(c);
            var me = Player.local != null ? Player.local.creature : null;
            if (spared.Remove(c)) { Change(-0.06f, "killed a man you had spared"); return; }   // takes the mercy back, and then some
            if (me != null && c.factionId == me.factionId) { Change(-0.08f, "killed an ally"); return; }
            if (wasOut.TryGetValue(c, out var o) && o) { Change(-0.04f, "killed a man who couldn't fight back"); }
        }
        /// Every few seconds: who's lying knocked out right now.
        static float nextScan;
        static void ScanKnockedOut()
        {
            if (Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 2f;
            var all = Creature.allActive; if (all == null) return;
            foreach (var c in all)
            {
                if (c == null || c.isPlayer || c.isKilled) continue;
                bool o = false; try { o = c.brain != null && c.brain.isUnconscious; } catch { }
                if (!o) { downSince.Remove(c); continue; }
                knockedOut.Add(c);
                // you put him down without killing him - he's still breathing 8 seconds later: that's mercy, right away
                if (!downSince.ContainsKey(c)) downSince[c] = Time.unscaledTime;
                bool yours = playerHitAt.TryGetValue(c, out var hitAt) && Time.unscaledTime - hitAt < 30f;
                if (yours && !spared.Contains(c) && Time.unscaledTime - downSince[c] > 8f) { spared.Add(c); Change(0.03f, "spared a man"); }
            }
        }
        /// Leaving a level: every man you knocked out and let live is mercy.
        internal static void OnLevelUnload()
        {
            if (!On) { knockedOut.Clear(); return; }
            knockedOut.Clear(); wasOut.Clear(); downSince.Clear(); spared.Clear(); playerHitAt.Clear();   // mercy is counted as it happens now
        }

        // ------------------------------------------------------------------ the honor bar
        static GameObject root; static Transform bar, marker, sign; static Material barMat, hiMat, loMat, plusMat, minusMat, markMat, signMat;
        static float showUntil, fade, signUntil; static float lastDelta; static Vector3 fwd = Vector3.forward;
        static void Show(float d) { showUntil = Time.unscaledTime + 4.5f; if (d != 0f) { lastDelta = d; signUntil = Time.unscaledTime + 2.5f; } }

        static Material Mat(string tex, int queue)
        {
            var sh = Shader.Find("UI/Default"); if (sh == null) return null;
            var m = new Material(sh) { name = "Deadeye_Honor", renderQueue = queue };
            m.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            var t = Visuals.LoadTexture(tex); if (t != null) m.mainTexture = t;
            return m;
        }
        static Transform Quad(string name, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            go.transform.SetParent(root.transform, false); return go.transform;
        }
        static string builtIcons;
        static bool Build()
        {
            if (root != null && builtIcons != DeadeyeScript.honorIcons) { Object.Destroy(root); root = null; }   // icon style changed: rebuild
            if (root != null) return true;
            bool animals = DeadeyeScript.honorIcons == "animals";
            barMat = Mat("DE_Honor_Bar.png", 4030); hiMat = Mat(animals ? "DE_Honor_Deer.png" : "DE_Honor_High.png", 4031); loMat = Mat(animals ? "DE_Honor_Wolf.png" : "DE_Honor_Low.png", 4031);
            builtIcons = DeadeyeScript.honorIcons;
            plusMat = Mat("DE_Honor_Plus.png", 4031); minusMat = Mat("DE_Honor_Minus.png", 4031);
            if (barMat == null || hiMat == null) return false;
            markMat = new Material(hiMat); signMat = new Material(plusMat);
            root = new GameObject("Deadeye_HonorBar"); Object.DontDestroyOnLoad(root);
            bar = Quad("Bar", barMat); marker = Quad("Icon", markMat); sign = Quad("Sign", signMat);
            return true;
        }

        internal static void Tick()
        {
            Load();
            if (On) ScanKnockedOut();
            var pl = Player.local; Transform cam = pl != null && pl.head != null && pl.head.cam != null ? pl.head.cam.transform : null;
            bool want = On && DeadeyeScript.honorBar != "off" && cam != null &&
                        (Time.unscaledTime < showUntil || (DeadeyeScript.honorBar == "deadeye" && DeadeyeScript.state == DeadeyeScript.State.Active));
            fade = Mathf.MoveTowards(fade, want ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            if (fade <= 0.01f) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (!Build()) return;
            if (!root.activeSelf) root.SetActive(true);
            // low in your view, following gently
            fwd = Vector3.Slerp(fwd, cam.forward, Time.unscaledDeltaTime * 5f);
            Vector3 f = fwd.normalized, r = Vector3.Cross(Vector3.up, f).normalized; if (r.sqrMagnitude < 0.01f) r = cam.right;
            Vector3 u = Vector3.Cross(f, r);
            Vector3 c = cam.position + f * 1.0f - u * 0.47f + r * 0.13f;              // well below and to the right of the Deadeye core, never touching it
            var rot = Quaternion.LookRotation((c - cam.position).normalized, u);
            const float W = 0.42f, H = W * 108f / 1512f;                            // Red Dead's brush stroke, 1512 x 108
            root.transform.SetPositionAndRotation(c, rot);
            bar.localPosition = Vector3.zero; bar.localRotation = Quaternion.identity; bar.localScale = new Vector3(W, H, 1f);
            // the line runs from 5% to 94% of the stroke
            float t = (Value + 1f) * 0.5f, x = Mathf.Lerp(0.0496f, 0.9398f, t) - 0.5f;
            marker.localPosition = new Vector3(x * W, 0f, -0.002f); marker.localRotation = Quaternion.identity; marker.localScale = Vector3.one * H * 1.25f;
            markMat.mainTexture = (Value >= 0f ? hiMat : loMat).mainTexture;
            bool signOn = Time.unscaledTime < signUntil;
            sign.gameObject.SetActive(signOn);
            if (signOn)
            {
                signMat.mainTexture = (lastDelta > 0f ? plusMat : minusMat).mainTexture;
                sign.localPosition = new Vector3(-W * 0.5f - H * 0.5f, 0f, -0.002f); sign.localRotation = Quaternion.identity; sign.localScale = Vector3.one * H * 1.1f;
                signMat.color = new Color(1f, 1f, 1f, fade * Mathf.Clamp01((signUntil - Time.unscaledTime) * 2f));
            }
            barMat.color = new Color(1f, 1f, 1f, fade * 0.95f); markMat.color = new Color(1f, 1f, 1f, fade);
        }
    }
}
