// Rage Engine 0.52: NPC health bars - floating over heads, always facing you.
//   Health bars: Off / Enemies / Everyone / Only when hurt
//   Bar style:   Classic (framed, damage chip) / Slim (thin line) / Segmented (10 blocks) / Souls (wide, yellow chip lag)
//   Bar color:   By health (green -> red) / Red / Orange / Blue / White
//   Bar size:    Small / Normal / Large
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        public static ModOptionString[] barShowValues = { new ModOptionString("Off", null, "off"), new ModOptionString("Only when hurt", null, "hurt"), new ModOptionString("Enemies", null, "enemies"), new ModOptionString("Everyone", null, "all") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(60)]
        [ModOption("Health bars", "Health bars over NPCs' heads.", valueSourceName = nameof(barShowValues), defaultValueIndex = 0)]
        public static string barShow52 = "off";

        public static ModOptionString[] barStyleValues = { new ModOptionString("Classic", null, "classic"), new ModOptionString("Slim", null, "slim"), new ModOptionString("Segmented", null, "seg"), new ModOptionString("Souls", null, "souls"), new ModOptionString("Warlord", null, "warlord") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(61)]
        [ModOption("Bar style", "Classic: framed with a damage chip. Slim: a thin line. Segmented: 10 blocks. Souls: wide, with a slow yellow damage trail. Warlord: a heavy gold-trimmed bar that pulses when he's nearly dead.", valueSourceName = nameof(barStyleValues), defaultValueIndex = 0)]
        public static string barStyle52 = "classic";

        public static ModOptionString[] barColorValues = { new ModOptionString("By health", null, "hp"), new ModOptionString("Red", null, "red"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Blue", null, "blue"), new ModOptionString("White", null, "white"), new ModOptionString("Green", null, "green"), new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Purple", null, "purple"), new ModOptionString("Pink", null, "pink"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("By faction", null, "faction"), new ModOptionString("Rainbow", null, "rainbow") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(62)]
        [ModOption("Bar color", "By health fades green to red as they get hurt. By faction: each faction's own colour. Rainbow: slowly cycles.", valueSourceName = nameof(barColorValues), defaultValueIndex = 0)]
        public static string barColor52 = "hp";

        public static ModOptionString[] barSizeValues = { new ModOptionString("Small", null, "0.7"), new ModOptionString("Normal", null, "1"), new ModOptionString("Large", null, "1.4") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(63)]
        [ModOption("Bar size", "", valueSourceName = nameof(barSizeValues), defaultValueIndex = 1)]
        public static string barSize52 = "1";

        public static ModOptionString[] barNumValues56 = { new ModOptionString("Health", null, "hp"), new ModOptionString("Health / max", null, "max"), new ModOptionString("Off", null, "off") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(64)]
        [ModOption("Bar number", "The NPC's health as a number inside his bar.", valueSourceName = nameof(barNumValues56), defaultValueIndex = 0)]
        public static string barNum56 = "hp";

        sealed class Bar52
        {
            public GameObject root; public Transform frame, bg, chip, fill, num, trim; public readonly List<Transform> ticks = new List<Transform>();
            public Mesh numMesh; public string numKey;
            public string style, size; public float chipHp = 1f, shownHp = 1f, deadAt = -1f, lastHp = 1f, hurtAt = -100f; public int life;   // 0.54: whose bar
            public MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        }
        static readonly Dictionary<Creature, Bar52> bars52 = new Dictionary<Creature, Bar52>();
        static Material barMat52;

        static Material BarMat52()
        {
            if (barMat52 != null) return barMat52;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null || !sh.isSupported) sh = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            barMat52 = new Material(sh) { name = "RageEngine_Bar", renderQueue = 3100 };
            return barMat52;
        }

        static void Tint52(Transform t, MaterialPropertyBlock mpb, Color c)
        {
            var r = t.GetComponent<Renderer>(); if (r == null) return;
            r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb);
        }

        static Transform Quad52(Transform parent, string name)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = BarMat52(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            q.transform.SetParent(parent, false);
            return q.transform;
        }

        static void Build52(Bar52 b)
        {
            if (b.root != null) Object.Destroy(b.root);
            if (b.numMesh != null) Object.Destroy(b.numMesh);
            b.ticks.Clear(); b.num = null; b.numMesh = null; b.numKey = null;
            b.style = barStyle52; b.size = barSize52;
            b.root = new GameObject("RageEngine_HealthBar");
            var t = b.root.transform;
            b.frame = Quad52(t, "frame"); b.bg = Quad52(t, "bg"); b.chip = Quad52(t, "chip"); b.fill = Quad52(t, "fill");
            if (b.style == "seg") for (int i = 1; i < 10; i++) b.ticks.Add(Quad52(t, "tick"));
            if (b.style == "warlord") { b.trim = Quad52(t, "trim"); for (int i = 1; i < 4; i++) b.ticks.Add(Quad52(t, "tick")); }   // 0.59: gold trim, quarter marks
            else b.trim = null;
        }

        static void Dims52(string style, out float w, out float h, out float pad)
        {
            switch (style)
            {
                case "slim": w = 0.42f; h = 0.014f; pad = 0.004f; break;
                case "seg": w = 0.46f; h = 0.05f; pad = 0.008f; break;
                case "souls": w = 0.62f; h = 0.034f; pad = 0.006f; break;
                case "warlord": w = 0.58f; h = 0.048f; pad = 0.012f; break;
                default: w = 0.46f; h = 0.055f; pad = 0.009f; break;
            }
        }

        static Color FillColor52(float hp, Creature c = null)
        {
            switch (barColor52)
            {
                case "green": return new Color(0.2f, 0.78f, 0.25f);
                case "yellow": return new Color(0.98f, 0.85f, 0.15f);
                case "gold": return new Color(0.85f, 0.65f, 0.2f);
                case "purple": return new Color(0.55f, 0.25f, 0.9f);
                case "pink": return new Color(0.98f, 0.4f, 0.7f);
                case "cyan": return new Color(0.15f, 0.85f, 0.9f);
                case "crimson": return new Color(0.55f, 0.02f, 0.08f);
                case "rainbow": return Color.HSVToRGB(Mathf.Repeat(Time.time * 0.12f + (c != null ? (c.GetInstanceID() & 255) / 255f : 0f), 1f), 0.8f, 0.95f);
                case "faction": return FactionColor59(c, hp);
                case "red": return new Color(0.78f, 0.06f, 0.06f);
                case "orange": return new Color(0.95f, 0.45f, 0.05f);
                case "blue": return new Color(0.15f, 0.45f, 0.95f);
                case "white": return new Color(0.92f, 0.92f, 0.92f);
                default: return Color.HSVToRGB(Mathf.Lerp(0f, 0.33f, Mathf.Clamp01(hp * 1.15f - 0.05f)), 0.85f, 0.85f);
            }
        }

        void LateUpdateBars52()
        {
            if (barShow52 == "off" || !modEnabled)
            {
                if (bars52.Count > 0) { foreach (var kv in bars52) if (kv.Value.root != null) Object.Destroy(kv.Value.root); bars52.Clear(); }
                return;
            }
            Transform cam = Player.local != null && Player.local.head != null ? Player.local.head.transform : (Camera.main != null ? Camera.main.transform : null);
            if (cam == null) return;
            float now = Time.time, dt = Time.deltaTime;
            float.TryParse(barSize52, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float k); if (k <= 0f) k = 1f;
            // tracked NPCs
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.creature == null) continue;
                var c = s.creature;
                if (bars52.TryGetValue(c, out var old) && old.life != s.life54) { if (old.root != null) Object.Destroy(old.root); bars52.Remove(c); }   // 0.54: a new person gets a new, full bar
                if (!bars52.TryGetValue(c, out var b)) { b = new Bar52 { life = s.life54 }; bars52[c] = b; }
                if (b.root == null || b.style != barStyle52 || b.size != barSize52) Build52(b);
                float hp = c.isKilled ? 0f : Mathf.Clamp01(HpFrac(c));
                if (hp < b.lastHp - 0.001f) b.hurtAt = now;
                b.lastHp = hp;
                if (c.isKilled) { if (b.deadAt < 0f) b.deadAt = now; } else b.deadAt = -1f;
                var head = c.ragdoll != null ? c.ragdoll.headPart : null;
                Vector3 pos = (head != null ? head.transform.position : c.transform.position + Vector3.up * 1.7f) + Vector3.up * 0.32f * Mathf.Lerp(1f, k, 0.5f);
                float dist = Vector3.Distance(cam.position, pos);
                bool show = dist < 22f && (b.deadAt < 0f || now - b.deadAt < 1.2f);
                if (barShow52 == "enemies" && s.ally) show = false;
                if (barShow52 == "hurt" && hp > 0.995f && now - b.hurtAt > 6f) show = false;
                if (b.root.activeSelf != show) b.root.SetActive(show);
                if (!show) continue;
                // animate: fill eases, chip trails (souls: slow and yellow)
                b.shownHp = Mathf.MoveTowards(b.shownHp, hp, dt * 2.5f);
                bool souls = b.style == "souls", lord = b.style == "warlord";
                if (b.chipHp < b.shownHp) b.chipHp = b.shownHp;
                else if (now - b.hurtAt > (souls || lord ? 0.8f : 0.35f)) b.chipHp = Mathf.MoveTowards(b.chipHp, b.shownHp, dt * (souls ? 0.35f : lord ? 0.5f : 0.9f));
                Dims52(b.style, out float w, out float h, out float pad);
                var t = b.root.transform;
                t.position = pos;
                t.rotation = Quaternion.LookRotation(pos - cam.position, Vector3.up);
                float sc = k * Mathf.Clamp(dist / 4f, 0.8f, 2.2f);                       // readable far away, not huge close up
                t.localScale = Vector3.one * sc;
                b.frame.localPosition = new Vector3(0f, 0f, 0.002f); b.frame.localScale = new Vector3(w + pad * 2f, h + pad * 2f, 1f);
                b.bg.localPosition = new Vector3(0f, 0f, 0.0015f); b.bg.localScale = new Vector3(w, h, 1f);
                b.chip.localScale = new Vector3(Mathf.Max(0.0001f, w * b.chipHp), h, 1f); b.chip.localPosition = new Vector3(-w * 0.5f + w * b.chipHp * 0.5f, 0f, 0.001f);
                b.fill.localScale = new Vector3(Mathf.Max(0.0001f, w * b.shownHp), h, 1f); b.fill.localPosition = new Vector3(-w * 0.5f + w * b.shownHp * 0.5f, 0f, 0.0005f);
                int marks = b.ticks.Count + 1;
                for (int j = 0; j < b.ticks.Count; j++) { b.ticks[j].localScale = new Vector3(marks == 4 ? 0.003f : 0.004f, marks == 4 ? h * 0.5f : h, 1f); b.ticks[j].localPosition = new Vector3(-w * 0.5f + w * (j + 1) / marks, marks == 4 ? -h * 0.25f : 0f, 0f); }
                float fade = b.deadAt > 0f ? Mathf.Clamp01(1f - (now - b.deadAt) / 1.2f) : 1f;
                Tint52(b.frame, b.mpb, b.style == "slim" ? new Color(0f, 0f, 0f, 0.6f * fade) : new Color(0.02f, 0.02f, 0.02f, 0.85f * fade));
                Tint52(b.bg, b.mpb, new Color(0.12f, 0.03f, 0.03f, 0.9f * fade));
                Tint52(b.chip, b.mpb, souls ? new Color(0.95f, 0.75f, 0.15f, fade) : b.style == "warlord" ? new Color(0.95f, 0.35f, 0.1f, 0.9f * fade) : new Color(0.95f, 0.95f, 0.95f, 0.85f * fade));
                float pulse = b.style == "warlord" && b.shownHp < 0.25f && b.shownHp > 0f ? 0.7f + 0.3f * Mathf.Abs(Mathf.Sin(now * 6f)) : 1f;
                Tint52(b.fill, b.mpb, FillColor52(b.shownHp, c) * new Color(pulse, pulse, pulse, fade));
                if (b.trim != null)
                {
                    b.trim.localPosition = new Vector3(0f, 0f, 0.0025f); b.trim.localScale = new Vector3(w + pad * 2f + 0.012f, h + pad * 2f + 0.012f, 1f);
                    Tint52(b.trim, b.mpb, new Color(0.78f, 0.6f, 0.22f, 0.95f * fade));
                }
                foreach (var tk in b.ticks) Tint52(tk, b.mpb, new Color(0.02f, 0.02f, 0.02f, fade));
                { if (On("bar.num")) try { Number56(b, c, h, fade); } catch (System.Exception __ge) { Fail42("bar.num", __ge); } }
            }
            // clean up bars whose NPC is gone or no longer tracked
            if (Time.frameCount % 30 == 0)
            {
                List<Creature> gone = null;
                foreach (var kv in bars52)
                    if (kv.Key == null || !byCreature.ContainsKey(kv.Key)) { if (kv.Value.root != null) Object.Destroy(kv.Value.root); if (kv.Value.numMesh != null) Object.Destroy(kv.Value.numMesh); (gone ??= new List<Creature>()).Add(kv.Key); }
                if (gone != null) foreach (var g in gone) bars52.Remove(g);
            }
        }
            // ------------------------------------------------------------------ 0.56: the number inside the bar
        // A 5x7 pixel font built as one small mesh per bar (rebuilt only when the number changes) - same unlit material as
        // the bar, so nothing new has to render on the Quest.
        static readonly string[] Font56 = {
            "01110100011001110101110011000101110", "00100011000010000100001000010001110", "01110100010000100010001000100011111",
            "11111000100010000010000011000101110", "00010001100101010010111110001000010", "11111100001111000001000011000101110",
            "00110010001000011110100011000101110", "11111000010001000100010000100001000", "01110100011000101110100011000101110",
            "01110100011000101111000010001001100", "00001000100010000100010001000100000" };   // 0-9, '/'

        static void Number56(Bar52 b, Creature c, float h, float fade)
        {
            if (barNum56 == "off" || b.style == "slim") { if (b.num != null) b.num.gameObject.SetActive(false); return; }
            int hp = c.isKilled ? 0 : Mathf.CeilToInt(Mathf.Max(0f, c.currentHealth)), mx = Mathf.CeilToInt(Mathf.Max(1f, c.maxHealth));
            string txt = barNum56 == "max" ? hp + "/" + mx : hp.ToString();
            if (b.num == null)
            {
                var go = new GameObject("num"); go.transform.SetParent(b.root.transform, false);
                b.numMesh = new Mesh { name = "RageEngine_BarNumber" };
                go.AddComponent<MeshFilter>().sharedMesh = b.numMesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = BarMat52(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                b.num = go.transform;
            }
            if (!b.num.gameObject.activeSelf) b.num.gameObject.SetActive(true);
            if (txt != b.numKey)
            {
                b.numKey = txt;
                var v = new List<Vector3>(); var t = new List<int>();
                float cell = 1f, gap = 1f; float width = txt.Length * (5f * cell + gap) - gap;
                float x0 = -width * 0.5f;
                for (int k = 0; k < txt.Length; k++)
                {
                    int g = txt[k] == '/' ? 10 : txt[k] - '0'; if (g < 0 || g > 10) continue;
                    string bits = Font56[g];
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                        {
                            if (bits[row * 5 + col] != '1') continue;
                            float px = x0 + k * (5f * cell + gap) + col * cell, py = 3.5f - row - 1f;
                            int i0 = v.Count;
                            v.Add(new Vector3(px, py, 0f)); v.Add(new Vector3(px, py + cell, 0f)); v.Add(new Vector3(px + cell, py + cell, 0f)); v.Add(new Vector3(px + cell, py, 0f));
                            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2); t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
                        }
                }
                b.numMesh.Clear(); b.numMesh.SetVertices(v); b.numMesh.SetTriangles(t, 0); b.numMesh.RecalculateNormals(); b.numMesh.RecalculateBounds();
            }
            float px7 = h * 0.62f / 7f;                                                            // glyphs fill most of the bar's height
            b.num.localPosition = new Vector3(0f, 0f, -0.0008f);                                   // in front of the fill
            b.num.localRotation = Quaternion.identity;                                               // same facing as the bar's quads (wound clockwise toward you)
            b.num.localScale = new Vector3(px7, px7, 1f);
            Tint52(b.num, b.mpb, new Color(1f, 1f, 1f, fade));
        }

        /// 0.59: each faction's colour for the bar (1 Eraden, 2 Outlaws, 3 Wildfolk, 4 Eye, 5 Rakta, 6 Sentari, 7 Khar-Tib, Madlu).
        static Color FactionColor59(Creature c, float hp)
        {
            int f = c != null ? FactionOf56(c) : 0;
            if (f == 0 && c != null && (FactionName28(c.factionId) ?? "").ToLowerInvariant().Contains("madlu")) return new Color(0.2f, 0.85f, 0.75f);
            switch (f)
            {
                case 1: return new Color(0.25f, 0.45f, 0.9f);
                case 2: return new Color(0.85f, 0.45f, 0.12f);
                case 3: return new Color(0.3f, 0.7f, 0.2f);
                case 4: return new Color(0.6f, 0.25f, 0.85f);
                case 5: return new Color(0.8f, 0.08f, 0.1f);
                case 6: return new Color(0.1f, 0.55f, 0.75f);
                case 7: return new Color(0.9f, 0.72f, 0.3f);
                default: return Color.HSVToRGB(Mathf.Lerp(0f, 0.33f, Mathf.Clamp01(hp * 1.15f - 0.05f)), 0.85f, 0.85f);
            }
        }
    }
}
