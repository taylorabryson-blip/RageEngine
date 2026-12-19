using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Honor, like Red Dead: how you conduct yourself, kept between sessions.
    ///   Loses honor: killing a man who's knocked out, killing an ally, attacking the Baron, looting the dead (taking a weapon or
    ///   anything a dead man was carrying), hacking at a body that's already dead.
    ///   Gains honor: sparing a man - you put him down with non-fatal hits and he's still breathing 8 seconds later;
    ///   finishing a dungeon or a fight (more for harder ones); and a clean run - you left a level without one dishonorable act.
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
        /// 1 high honor, -1 low honor, 0 in between.
        internal static int Standing => !On ? 0 : Value >= 0.25f ? 1 : Value <= -0.25f ? -1 : 0;
        /// Low honor's edge for an aggressive fighter - bloodthirst: every man you kill hands back some Deadeye core and a little health.
        internal static void Bloodthirst(Creature c)
        {
            if (Standing >= 0 || c == null) return;
            var me = Player.local != null ? Player.local.creature : null; if (me == null || c.factionId == me.factionId) return;
            float k = Mathf.Clamp01((-Value - 0.25f) / 0.75f);
            Core.Add(0.05f + 0.07f * k);
            me.currentHealth = Mathf.Min(me.maxHealth, me.currentHealth + me.maxHealth * (0.03f + 0.04f * k));
        }
        internal static float DamageBonus => On && Value < -0.25f ? 1f + 0.27f * (-Value - 0.25f) : 1f;

        internal static void Change(float d, string why)
        {
            if (!On || d == 0f) return;
            Load();
            d *= 2f;                                                                   // 0.35: every deed moves the bar twice as far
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
            if (o) { if (!downAt.ContainsKey(c)) downAt[c] = Time.unscaledTime; } else downAt.Remove(c);
            if (downAt.Count > 128) downAt.Clear();
            if (wasOut.Count > 128) wasOut.Clear();
        }
        internal static void OnPlayerHit(Creature c)
        {
            if (!On || c == null || c.data == null) return;
            playerHitAt[c] = Time.unscaledTime; if (playerHitAt.Count > 128) playerHitAt.Clear();
            var id = (c.data.id ?? "").ToLowerInvariant();
            if (id.Contains("baron") && Time.unscaledTime - lastBaron > 15f) { lastBaron = Time.unscaledTime; Dishonor(-0.15f, "attacked the Baron"); }
        }
        // ---- the dead: what they carried, and what's done to them
        static readonly HashSet<Item> deadMens = new HashSet<Item>();
        static readonly Dictionary<Creature, float> corpseHits = new Dictionary<Creature, float>();
        static readonly Dictionary<Creature, int> lootedFrom = new Dictionary<Creature, int>();
        static readonly Dictionary<Item, Creature> ownerOf = new Dictionary<Item, Creature>();
        static int levelKills, levelDishonor, levelSpared; static float levelStart;
        static readonly HashSet<Creature> levelFoes = new HashSet<Creature>(); static bool levelNoticed; static int levelBrutal;
        static readonly Dictionary<Creature, float> downAt = new Dictionary<Creature, float>();
        static readonly List<float> killTimes = new List<float>(); static float lastBloodbath = -99f;
        static readonly List<(Creature c, float at)> brutalCheck = new List<(Creature, float)>();
        static void Dishonor(float d, string why) { levelDishonor++; Change(d, why); }
        static void NoteDeadMansItems(Creature c)
        {
            void Add(Item it) { if (it == null || deadMens.Count > 256) return; deadMens.Add(it); ownerOf[it] = c; }
            foreach (var h in new[] { c.handLeft, c.handRight }) if (h != null && h.grabbedHandle != null) Add(h.grabbedHandle.item);
            foreach (var hol in c.GetComponentsInChildren<Holder>(true))
            {
                object items = null; try { items = hol.GetType().GetField("items", BindingFlags.Public | BindingFlags.Instance)?.GetValue(hol); } catch { }
                if (items is System.Collections.IEnumerable list) foreach (var x in list) if (x is Item it) Add(it);
            }
        }
        /// You struck a body that was already dead.
        internal static void CorpseHit(Creature c)
        {
            if (!On || c == null) return;
            float now = Time.unscaledTime;
            if (corpseHits.TryGetValue(c, out var last) && now - last < 4f) return;      // one count per flurry
            corpseHits[c] = now; if (corpseHits.Count > 64) corpseHits.Clear();
            Dishonor(-0.02f, "desecrated a body");
        }
        static void CheckLooting()
        {
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null || deadMens.Count == 0) return;
            foreach (var h in new[] { pc.handLeft, pc.handRight })
            {
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it == null || !deadMens.Remove(it)) continue;
                ownerOf.TryGetValue(it, out var from); ownerOf.Remove(it);
                int n = 0; if (from != null) { lootedFrom.TryGetValue(from, out n); lootedFrom[from] = n + 1; }
                if (n < 3) Dishonor(-0.02f, "looted the dead");                       // at most three counts per body
            }
        }
        /// Leaving a level you fought through: honor for finishing it, more for harder ones; a clean run adds more.
        static void Finished()
        {
            var lvl = Level.current; var id = lvl != null && lvl.data != null ? (lvl.data.id ?? "") : "";
            var low = id.ToLowerInvariant();
            if (low.Contains("menu") || low.Contains("characterselection") || low == "home") return;
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null || pc.isKilled || Time.unscaledTime - levelStart < 60f) return;
            if (levelKills < 5 && levelFoes.Count < 3) return;                        // nothing was fought here
            float diff = Difficulty(lvl);
            bool dungeon = low.Contains("dungeon");
            try { var pi = typeof(Level).GetProperty("IsDungeon", BindingFlags.Public | BindingFlags.Static); if (pi != null && pi.GetValue(null) is bool b && b) dungeon = true; } catch { }
            float gain = 0.02f * (1f + 0.5f * diff) * (dungeon ? 1.5f : 1f);
            Change(Mathf.Min(gain, 0.08f), dungeon ? "cleared a dungeon" : "won the fight");
            if (levelDishonor == 0 && (levelSpared > 0 || levelKills >= 8)) Change(0.02f, "a noble run: no dishonor");
            // professionalism: the fewer men you took out, the more honor - most of all if nobody ever saw you
            if (DeadeyeScript.honorProfessional && levelFoes.Count >= 3)
            {
                if (levelKills == 0) Change(levelNoticed ? 0.06f : 0.10f, levelNoticed ? "cleared it without taking a life" : "a ghost: unseen, and nobody died");
                else if (levelKills <= 2) Change(0.03f, "a light touch: hardly anyone died");
            }
        }
        static float Difficulty(Level lvl)
        {
            if (lvl == null) return 1f;
            try
            {
                var opts = lvl.GetType().GetField("options", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(lvl) as System.Collections.IDictionary;
                if (opts != null)
                    foreach (System.Collections.DictionaryEntry kv in opts)
                    {
                        var k = (kv.Key?.ToString() ?? "").ToLowerInvariant();
                        if (!k.Contains("difficulty") && !k.Contains("tier") && !k.Contains("length")) continue;
                        if (float.TryParse(kv.Value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return Mathf.Clamp(f, 0f, 4f);
                    }
            }
            catch { }
            return 1f;
        }

        internal static void OnKilled(Creature c, bool byPlayer)
        {
            if (On && c != null) NoteDeadMansItems(c);
            if (!On || c == null || !byPlayer) return;
            var me0 = Player.local != null ? Player.local.creature : null;
            if (me0 == null || c.factionId != me0.factionId) levelKills++;
            knockedOut.Remove(c); downSince.Remove(c);
            var me = Player.local != null ? Player.local.creature : null;
            if (DeadeyeScript.honorBrutal && (me0 == null || c.factionId != me0.factionId))
            {
                brutalCheck.Add((c, Time.unscaledTime + 0.5f));                     // a moment later: did he lose his head, or a limb?
                float now = Time.unscaledTime; killTimes.Add(now); killTimes.RemoveAll(k => now - k > 15f);
                if (killTimes.Count >= 9 && now - lastBloodbath > 30f) { lastBloodbath = now; killTimes.Clear(); Dishonor(-0.04f, "a bloodbath: nine men in fifteen seconds"); }
            }
            if (spared.Remove(c)) { Dishonor(-0.06f, "killed a man you had spared"); return; }   // takes the mercy back, and then some
            if (me != null && c.factionId == me.factionId) { Dishonor(-0.08f, "killed an ally"); return; }
            // 0.35: only a man who'd been lying out cold a while - a shot that lands as he drops is a clean kill
            if (wasOut.TryGetValue(c, out var o) && o && downAt.TryGetValue(c, out var t0) && Time.unscaledTime - t0 > 3f) { Dishonor(-0.04f, "killed a man who couldn't fight back"); }
        }
        /// Every few seconds: who's lying knocked out right now.
        static float nextScan;
        static void CheckBrutal()
        {
            for (int i = brutalCheck.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < brutalCheck[i].at) continue;
                var c = brutalCheck[i].c; brutalCheck.RemoveAt(i);
                if (c == null || c.ragdoll == null || c.ragdoll.parts == null || levelBrutal >= 6) continue;
                bool head = c.ragdoll.headPart != null && c.ragdoll.headPart.isSliced, limb = false;
                foreach (var p in c.ragdoll.parts) if (p != null && p.isSliced) limb = true;
                if (head || limb) { levelBrutal++; Dishonor(head ? -0.03f : -0.02f, head ? "a brutal kill: took his head off" : "a brutal kill: cut him apart"); }
            }
        }
        static void ScanKnockedOut()
        {
            if (Time.unscaledTime < nextScan) return; nextScan = Time.unscaledTime + 2f;
            var all = Creature.allActive; if (all == null) return;
            foreach (var c in all)
            {
                if (c == null || c.isPlayer || c.isKilled) continue;
                var pcx = Player.local != null ? Player.local.creature : null;
                if (pcx != null && c.factionId != pcx.factionId)
                {
                    if (levelFoes.Count < 256) levelFoes.Add(c);
                    try { if (c.brain != null && c.brain.currentTarget == pcx) levelNoticed = true; } catch { }
                }
                bool o = false; try { o = c.brain != null && c.brain.isUnconscious; } catch { }
                if (!o) { downSince.Remove(c); continue; }
                knockedOut.Add(c);
                // you put him down without killing him - he's still breathing 8 seconds later: that's mercy, right away
                if (!downSince.ContainsKey(c)) downSince[c] = Time.unscaledTime;
                bool yours = playerHitAt.TryGetValue(c, out var hitAt) && Time.unscaledTime - hitAt < 30f;
                if (yours && !spared.Contains(c) && Time.unscaledTime - downSince[c] > 8f) { spared.Add(c); levelSpared++; Change(0.03f, "spared a man"); }
            }
        }
        /// Leaving a level: every man you knocked out and let live is mercy.
        internal static void OnLevelUnload()
        {
            if (On) DeadeyeScript.Guard("honor.finished", Finished);
            levelKills = 0; levelDishonor = 0; levelSpared = 0; levelStart = Time.unscaledTime; levelFoes.Clear(); levelNoticed = false; levelBrutal = 0; killTimes.Clear(); brutalCheck.Clear();
            deadMens.Clear(); ownerOf.Clear(); lootedFrom.Clear(); corpseHits.Clear();
            if (!On) { knockedOut.Clear(); return; }
            knockedOut.Clear(); wasOut.Clear(); downSince.Clear(); spared.Clear(); playerHitAt.Clear();   // mercy is counted as it happens now
        }

        // ------------------------------------------------------------------ the honor bar
        static GameObject root; static Transform bar, marker, sign; static Material barMat, hiMat, loMat, plusMat, minusMat, markMat, signMat;
        static float shown = -9f;
        static float showUntil, fade, signUntil; static float lastDelta; static Vector3 fwd = Vector3.forward;
        static void Show(float d) { showUntil = Time.unscaledTime + 6f; if (d != 0f) { lastDelta = d; signUntil = Time.unscaledTime + 2.5f; } }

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
            if (On) { ScanKnockedOut(); CheckLooting(); if (brutalCheck.Count > 0) CheckBrutal(); }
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
            // 0.35: the mark slides to its new place and swells as it goes, so every change is easy to see
            if (shown < -2f) shown = Value;
            shown = Mathf.MoveTowards(shown, Value, Time.unscaledDeltaTime * 0.25f);
            float pulse = 1f + 0.45f * Mathf.Clamp01((signUntil - Time.unscaledTime) / 2.5f) * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f));
            float t = (shown + 1f) * 0.5f, x = Mathf.Lerp(0.0496f, 0.9398f, t) - 0.5f;
            marker.localPosition = new Vector3(x * W, 0f, -0.002f); marker.localRotation = Quaternion.identity; marker.localScale = Vector3.one * H * 1.25f * pulse;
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
