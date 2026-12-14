// Deadeye - lights up enemies on their actual bodies: the whole body glows, lethal zones (head, neck, chest) in red,
// injury zones (arms, legs) in yellow. Each zone is a copy of the NPC's own skinned meshes drawn over him with an unlit
// colour; in a zone's copy, every bone outside the zone is swapped for a zero-size stand-in, so those parts shrink away and
// only the zone is left. No mesh data is read, so it works on any NPC, clothes and armour included.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Rendering;

namespace Deadeye
{
    internal static class Highlight
    {
        enum Zone { None = 0, Lethal = 1, Injury = 2 }

        sealed class Copy { public SkinnedMeshRenderer src, glow, lethal, injury, lethalHalo, injuryHalo; }
        sealed class Lit
        {
            public Creature c; public readonly List<Copy> copies = new List<Copy>();
            public readonly List<Transform> stubs = new List<Transform>();
            public bool visible; public float nextLos; public float weight; public bool walled;   // walled: sensed through a wall (Adaptive Eyesight)     // weight: fades in/out
            public bool solidBuilt;
            public readonly List<GlowPart> glows = new List<GlowPart>();
            public readonly List<Visuals.Quad> organQ = new List<Visuals.Quad>();
            public readonly List<Visuals.Quad> spotQ = new List<Visuals.Quad>();       // tiers 1-2: glowing spots, not organs
        }
        sealed class GlowPart { public RagdollPart part; public RagdollPart child; public Zone zone; public float width; public Visuals.Quad q; }

        static readonly Dictionary<Creature, Lit> lit = new Dictionary<Creature, Lit>();
        static Material glowMat, lethalMat, injuryMat, haloMat;
        static bool builtThisScan;
        static readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        const int MaxLit = 6;                                  // Quest 2: the six nearest enemies in view
        static float nextScan;

        static Material Make(string n, int queue, bool additive = false)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            bool urp = sh != null && sh.isSupported;
            if (!urp) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = "Deadeye_" + n, renderQueue = queue };
            if (urp)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 2f);                                   // back faces off
                m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);    // only where the NPC is actually seen
            }
            return m;
        }

        static void Ensure()
        {
            if (glowMat != null) return;
            // drawn after the darkened world (queue 4000) so they stay bright
            // red-hot: the zones add light instead of covering the body, and a slightly puffed-out copy around them glows past the edges
            glowMat = Make("Glow", 4010); injuryMat = Make("Injury", 4011, true); lethalMat = Make("Lethal", 4012, true); haloMat = Make("Halo", 4013, true);
        }

        static bool Skip(SkinnedMeshRenderer r)
        {
            if (r == null || r.sharedMesh == null) return true;
            string n = r.name.ToLowerInvariant();
            return n.Contains("eye") || n.Contains("lash") || n.Contains("brow") || n.Contains("teeth") || n.Contains("tongue") || n.Contains("deadeye");
        }

        // ------------------------------------------------------------------ build the copies for one NPC
        static RagdollPart Chest(Ragdoll rd)
        {
            RagdollPart chest = null;
            foreach (var p in rd.parts) if (p != null && p.type == RagdollPart.Type.Torso && (chest == null || p.transform.position.y > chest.transform.position.y)) chest = p;
            return chest;
        }

        static Zone ZoneOfPart(RagdollPart p, RagdollPart chest)
        {
            var t = p.type;
            if (t == RagdollPart.Type.Head || t == RagdollPart.Type.Neck) return Zone.Lethal;
            if (t == RagdollPart.Type.Torso) return Zone.None;
            return Zone.Injury;
        }

        /// Glow look: a soft radial glow over every body part, stretched along arms and legs.
        static Lit Build(Creature c)
        {
            var rd = c.ragdoll; if (rd == null || rd.parts == null) return null;
            var L = new Lit { c = c };
            var chest = Chest(rd);
            foreach (var p in rd.parts)
            {
                if (p == null) continue;
                RagdollPart child = null;
                foreach (var q in rd.parts) if (q != null && q.parentPart == p && q.type == p.type) { child = q; break; }      // the next segment of the same limb
                if (child == null && (p.type == RagdollPart.Type.LeftArm || p.type == RagdollPart.Type.RightArm || p.type == RagdollPart.Type.LeftLeg || p.type == RagdollPart.Type.RightLeg))
                    foreach (var q in rd.parts) if (q != null && q.parentPart == p) { child = q; break; }                  // forearm -> hand, shin -> foot
                float w;
                switch (p.type)
                {
                    case RagdollPart.Type.Head: w = 0.34f; break;
                    case RagdollPart.Type.Neck: w = 0.2f; break;
                    case RagdollPart.Type.Torso: w = 0.46f; break;
                    case RagdollPart.Type.LeftLeg: case RagdollPart.Type.RightLeg: w = 0.24f; break;
                    case RagdollPart.Type.LeftFoot: case RagdollPart.Type.RightFoot: w = 0.15f; break;
                    case RagdollPart.Type.LeftHand: case RagdollPart.Type.RightHand: w = 0.17f; break;
                    default: w = 0.2f; break;
                }
                L.glows.Add(new GlowPart { part = p, child = child, zone = ZoneOfPart(p, chest), width = w });
            }
            if (DeadeyeScript.ZoneSolid) DeadeyeScript.Guard("highlight.solid", () => BuildSolid(L));
            return L.glows.Count > 0 ? L : null;
        }

        /// Solid look: copies of the NPC's own meshes, one per zone.
        static void BuildSolid(Lit L)
        {
            L.solidBuilt = true;
            var c = L.c; var rd = c.ragdoll; if (rd == null || rd.parts == null) return;
            Ensure();
            // which body part owns each mesh bone
            var owner = new Dictionary<Transform, Zone>();
            RagdollPart chest = null;
            foreach (var p in rd.parts) if (p != null && p.type == RagdollPart.Type.Torso && (chest == null || p.transform.position.y > chest.transform.position.y)) chest = p;
            foreach (var p in rd.parts)
            {
                if (p == null || p.meshBone == null) continue;
                Zone z;
                var t = p.type;
                if (t == RagdollPart.Type.Head || t == RagdollPart.Type.Neck) z = Zone.Lethal;
                else if (t == RagdollPart.Type.Torso) z = Zone.None;
                else z = Zone.Injury;
                owner[p.meshBone] = z;
            }
            if (owner.Count == 0) return;

            var stubFor = new Dictionary<Transform, Transform>();
            var puffFor = new Dictionary<Transform, Transform>();
            Transform Puff(Transform bone)
            {
                if (puffFor.TryGetValue(bone, out var s)) return s;
                var go = new GameObject("Deadeye_Puff");
                s = go.transform; s.SetParent(bone, false); s.localPosition = Vector3.zero; s.localRotation = Quaternion.identity; s.localScale = Vector3.one * 1.09f;
                puffFor[bone] = s; L.stubs.Add(s);
                return s;
            }
            Transform Stub(Transform bone)
            {
                if (stubFor.TryGetValue(bone, out var s)) return s;
                var go = new GameObject("Deadeye_Stub");
                s = go.transform; s.SetParent(bone, false); s.localPosition = Vector3.zero; s.localRotation = Quaternion.identity; s.localScale = Vector3.zero;
                stubFor[bone] = s; L.stubs.Add(s);
                return s;
            }
            Zone ZoneOf(Transform b)
            {
                for (var t = b; t != null && t != c.transform; t = t.parent) if (owner.TryGetValue(t, out var z)) return z;
                return Zone.None;
            }

            foreach (var src in c.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (Skip(src)) continue;
                var bones = src.bones; if (bones == null || bones.Length == 0) continue;
                var zones = new Zone[bones.Length];
                bool anyL = false, anyI = false;
                for (int i = 0; i < bones.Length; i++) { zones[i] = bones[i] != null ? ZoneOf(bones[i]) : Zone.None; anyL |= zones[i] == Zone.Lethal; anyI |= zones[i] == Zone.Injury; }

                var cp = new Copy { src = src };
                cp.glow = Clone(src, bones, glowMat);
                if (anyL)
                {
                    var b = new Transform[bones.Length];
                    for (int i = 0; i < bones.Length; i++) b[i] = zones[i] == Zone.Lethal || bones[i] == null ? bones[i] : Stub(bones[i]);
                    cp.lethal = Clone(src, b, lethalMat);
                    var hb = new Transform[bones.Length];
                    for (int i = 0; i < bones.Length; i++) hb[i] = bones[i] == null ? null : zones[i] == Zone.Lethal ? Puff(bones[i]) : Stub(bones[i]);
                    // (no halo copy: two extra skinned meshes per body part cost too much on Quest)
                }
                if (anyI)
                {
                    var b = new Transform[bones.Length];
                    for (int i = 0; i < bones.Length; i++) b[i] = zones[i] == Zone.Injury || bones[i] == null ? bones[i] : Stub(bones[i]);
                    cp.injury = Clone(src, b, injuryMat);
                    var hb = new Transform[bones.Length];
                    for (int i = 0; i < bones.Length; i++) hb[i] = bones[i] == null ? null : zones[i] == Zone.Injury ? Puff(bones[i]) : Stub(bones[i]);
                    
                }
                L.copies.Add(cp);
            }
        }

        static SkinnedMeshRenderer Clone(SkinnedMeshRenderer src, Transform[] bones, Material mat)
        {
            var go = new GameObject("Deadeye_" + mat.name);
            var t = go.transform; t.SetParent(src.transform.parent, false);
            t.localPosition = src.transform.localPosition; t.localRotation = src.transform.localRotation; t.localScale = src.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = src.sharedMesh;
            r.rootBone = src.rootBone;
            r.bones = bones;
            int n = Mathf.Max(1, src.sharedMesh.subMeshCount);
            var mats = new Material[n]; for (int i = 0; i < n; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            r.updateWhenOffscreen = false;
            r.quality = src.quality;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        static void Destroy(Lit L)
        {
            foreach (var cp in L.copies)
            {
                if (cp.glow != null) Object.Destroy(cp.glow.gameObject);
                if (cp.lethal != null) Object.Destroy(cp.lethal.gameObject);
                if (cp.injury != null) Object.Destroy(cp.injury.gameObject);
                if (cp.lethalHalo != null) Object.Destroy(cp.lethalHalo.gameObject);
                if (cp.injuryHalo != null) Object.Destroy(cp.injuryHalo.gameObject);
            }
            foreach (var s in L.stubs) if (s != null) Object.Destroy(s.gameObject);
            foreach (var gp in L.glows) if (gp.q != null) { Visuals.Put(gp.q); gp.q = null; }
            foreach (var q in L.organQ) Visuals.Put(q); L.organQ.Clear();
            foreach (var q in L.spotQ) Visuals.Put(q); L.spotQ.Clear();
        }

        internal static void Forget(Creature c)
        {
            if (c == null || !lit.TryGetValue(c, out var L)) return;
            Destroy(L); lit.Remove(c);
        }
        internal static void ClearAll()
        {
            foreach (var L in lit.Values) Destroy(L);
            lit.Clear();
        }

        internal static bool IsVisible(Creature c) => c != null && lit.TryGetValue(c, out var L) && L.visible;

        // ------------------------------------------------------------------ every frame
        internal static void Late(bool active, float fade)
        {
            var pl = Player.local;
            if (pl == null || pl.creature == null || pl.head == null || pl.head.cam == null) return;
            var cam = pl.head.cam.transform; float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            int level = DeadeyeScript.Level;

            if (active && now >= nextScan) { nextScan = now + 0.12f; builtThisScan = false; Scan(pl, cam); }

            Color g = DeadeyeScript.GlowColor(), le = DeadeyeScript.LethalColor(), inj = DeadeyeScript.InjuryColor(), cr = DeadeyeScript.CriticalColor();
            bool body = DeadeyeScript.bodyGlow;                 // off: no glowing bodies, only the fatal spots
            if (!body) g.a = 0f;
            bool glowOn = g.a > 0f;
            bool limbs = level >= 2 && body;                    // yellow injury zones from tier 2 (and only with the body glow on)
            List<Creature> dead = null;
            foreach (var kv in lit)
            {
                var L = kv.Value; var c = kv.Key;
                if (c == null || c.isKilled || !c.gameObject.activeInHierarchy) { (dead ??= new List<Creature>()).Add(c); continue; }
                float want = active && L.visible ? 1f : 0f;
                L.weight = Mathf.MoveTowards(L.weight, want, dt * 5f);
                float w = L.weight * fade;
                bool show = w > 0.01f;
                bool solid = DeadeyeScript.ZoneSolid;
                if (solid && show && !L.solidBuilt && !builtThisScan && (builtThisScan = true)) DeadeyeScript.Guard("highlight.solid", () => BuildSolid(L));
                // knocked out: a slow-breathing pale blue, always shown (even with Body glow off) so you can tell at a glance
                bool out_ = false; DeadeyeScript.Guard("highlight.ko", () => out_ = c.brain != null && c.brain.isUnconscious);
                Color ko = new Color(0.45f, 0.62f, 1f, 0.55f + 0.25f * Mathf.Sin(now * 1.6f));
                // glow look
                foreach (var gp in L.glows)
                {
                    bool on = show && !solid && gp.part != null && gp.part.transform != null && !gp.part.isSliced;
                    Color col = out_ ? ko : limbs && gp.zone == Zone.Injury ? inj : g;          // the head is not painted red - only the organs are
                    if (L.walled && !out_) col = Intent(c);
                    else if (!out_ && Frontier.Resistant(c, out float res) && res >= 0.7f) col = new Color(0.45f, 0.75f, 1f, 0.7f);   // Deadeye barely touches him: cold blue                                     // behind a wall: red = after you, yellow = on guard, white = calm
                    if (on && col.a <= 0f) on = false;
                    if (!on) { if (gp.q != null) { Visuals.Put(gp.q); gp.q = null; } continue; }
                    if (gp.q == null) gp.q = Visuals.Get(2);
                    Vector3 a = gp.part.transform.position, b = gp.child != null && gp.child.transform != null ? gp.child.transform.position : a;
                    if (gp.part.type == RagdollPart.Type.LeftFoot || gp.part.type == RagdollPart.Type.RightFoot)
                    {
                        Vector3 toe = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized;
                        a -= toe * 0.05f; b = a + toe * 0.27f;                                   // heel to toes
                    }
                    float len = Vector3.Distance(a, b);
                    Vector3 mid = (a + b) * 0.5f, up = len > 0.02f ? (b - a) / len : Vector3.up;
                    float h = Mathf.Max(gp.width, len * 1.35f);
                    float k = gp.zone == Zone.Injury && limbs ? 0.95f : 0.75f;
                    Vector3 toCam = (cam.position - mid).normalized;
                    Visuals.PlacePatch(gp.q, mid + toCam * (gp.width * 0.55f), gp.width * 1.15f, h * 1.1f, up, new Color(col.r, col.g, col.b, k * w), cam);
                }
                DrawOrgans(L, show && level >= 1, le, cr, level, w, cam, now);
                foreach (var cp in L.copies)
                {
                    if (cp.src == null) continue;
                    bool srcOn = cp.src.enabled && cp.src.gameObject.activeInHierarchy;
                    Set(cp.glow, show && solid && srcOn && glowOn, new Color(g.r, g.g, g.b, 0.6f * w), cp.src);
                    float flick = 0.9f + 0.1f * Mathf.Sin(now * 9f + c.GetInstanceID());       // heat shimmer
                    Set(cp.lethal, false, Hot(le, 1.0f * w * flick), cp.src);
                    Set(cp.injury, show && solid && srcOn && limbs, Hot(inj, 0.8f * w * flick), cp.src);
                    Set(cp.lethalHalo, false, new Color(le.r, le.g * 0.6f, le.b * 0.5f, 0.35f * w * flick), cp.src);
                    Set(cp.injuryHalo, show && solid && srcOn && limbs, new Color(inj.r, inj.g * 0.8f, inj.b * 0.5f, 0.25f * w * flick), cp.src);
                }
            }
            if (dead != null) foreach (var c in dead) { if (lit.TryGetValue(c, out var L)) Destroy(L); lit.Remove(c); }
        }

        static readonly List<Anatomy.Organ> organs = new List<Anatomy.Organ>();
        /// The vital points: heart, lungs, liver, stomach, spleen, kidneys, guts, brain, eyes, throat - each a hot glowing spot.
        /// What a man sensed through a wall is up to: red - he's after you, yellow - he's on guard, white - he's calm.
        static Color Intent(Creature c)
        {
            var me = Player.local != null ? Player.local.creature : null;
            bool hunting = false, guard = false;
            DeadeyeScript.Guard("highlight.intent", () => { var b = c.brain; if (b != null) { hunting = me != null && b.currentTarget == me; guard = b.currentTarget != null || b.isAttacking || b.isDefending; } });
            return hunting ? new Color(1f, 0.12f, 0.08f, 0.75f) : guard ? new Color(1f, 0.85f, 0.2f, 0.7f) : new Color(0.95f, 0.95f, 0.95f, 0.6f);
        }

        static void DrawOrgans(Lit L, bool on, Color le, Color cr, int level, float w, Transform cam, float now)
        {
            if (L.walled) on = false;                                                        // through walls you sense the man, not his insides
            if (!on) { foreach (var q in L.organQ) Visuals.Put(q); L.organQ.Clear(); foreach (var q in L.spotQ) Visuals.Put(q); L.spotQ.Clear(); return; }
            Anatomy.Organs(L.c, organs);
            if (level < 2) organs.RemoveAll(o => o.name != "Brain" && o.name != "Heart");   // tier 1: head and heart only
            if (level < 3 || !DeadeyeScript.showOrgans)
            {
                // like Red Dead: before the third tier you see where to shoot - a glowing spot - not the organ itself
                foreach (var q in L.organQ) Visuals.Put(q); L.organQ.Clear();
                organs.RemoveAll(o => o.name == "Guts" || o.name == "Stomach" || o.name == "Spleen");
                while (L.spotQ.Count < organs.Count) L.spotQ.Add(Visuals.Get(2));
                while (L.spotQ.Count > organs.Count) { Visuals.Put(L.spotQ[L.spotQ.Count - 1]); L.spotQ.RemoveAt(L.spotQ.Count - 1); }
                for (int i = 0; i < organs.Count; i++)
                {
                    var o = organs[i];
                    Vector3 toCam = (cam.position - o.pos).normalized;
                    float pull = o.torso ? 0.15f : o.name == "Brain" ? 0.1f : 0.02f;
                    float size = o.name == "Eye" ? 0.05f : o.name == "Throat" ? 0.07f : o.name == "Brain" || o.name == "Heart" ? 0.13f : 0.1f;
                    float pulse = 1f + 0.15f * Mathf.Sin(now * 4f + i);
                    var col = Color.Lerp(Anatomy.Sure(o.name) ? le : cr, new Color(1f, 0.95f, 0.8f), 0.2f); col.a = w;
                    Visuals.PlacePatch(L.spotQ[i], o.pos + toCam * pull, size * pulse, size * pulse, cam.up, col, cam);
                }
                return;
            }
            foreach (var q in L.spotQ) Visuals.Put(q); L.spotQ.Clear();
            while (L.organQ.Count < organs.Count) L.organQ.Add(Visuals.Get(6));
            while (L.organQ.Count > organs.Count) { Visuals.Put(L.organQ[L.organQ.Count - 1]); L.organQ.RemoveAt(L.organQ.Count - 1); }
            for (int i = 0; i < organs.Count; i++)
            {
                var o = organs[i];
                var q = L.organQ[i];
                var m = Visuals.OrganMat(o.name);
                if (q.r.sharedMaterial != m) q.r.sharedMaterial = m;
                Vector3 toCam = (cam.position - o.pos).normalized;
                float pull = o.torso ? 0.13f : o.name == "Brain" ? 0.07f : 0.01f;                  // onto the skin in front of it
                float beat = o.name == "Heart" ? 1f + 0.12f * Mathf.Pow(Mathf.Abs(Mathf.Sin(now * 3.6f)), 6f) : 1f;
                // red = always fatal, orange = might be fatal
                var col = Color.Lerp(Anatomy.Sure(o.name) ? le : cr, new Color(1f, 0.95f, 0.8f), 0.12f); col.a = w;
                OrganSize(o.name, out float ow, out float oh, out float side);
                Visuals.PlacePatch(q, o.pos + toCam * pull, ow * beat, oh * beat, o.up.sqrMagnitude > 0.1f ? o.up : cam.up, col, cam);
                // the art shows the organ's outer side on the right: flip it when that side is on your left
                if (side != 0f && o.lateral.sqrMagnitude > 0.1f)
                {
                    Vector3 screenRight = Vector3.Cross(o.up, -toCam);
                    if (Vector3.Dot(o.lateral, screenRight) * side < 0f) { var sc = q.t.localScale; sc.x = -sc.x; q.t.localScale = sc; }
                }
            }
        }

        /// Real sizes in metres (the art includes a little glow), and which side of the art faces away from the body's middle.
        static void OrganSize(string n, out float w, out float h, out float side)
        {
            side = 0f;
            switch (n)
            {
                // measured from the BodyParts3D models the art was rendered from (plus the glow around them)
                case "Heart": w = 0.164f; h = 0.22f; side = 1f; break;
                case "Lung": w = 0.17f; h = 0.367f; side = 1f; break;
                case "Liver": w = 0.282f; h = 0.246f; side = -1f; break;
                case "Stomach": w = 0.201f; h = 0.17f; side = 1f; break;
                case "Spleen": w = 0.08f; h = 0.11f; side = 1f; break;
                case "Kidney": w = 0.086f; h = 0.146f; side = 1f; break;
                case "Guts": w = 0.309f; h = 0.39f; break;
                case "Brain": w = 0.189f; h = 0.23f; break;
                case "Throat": w = 0.037f; h = 0.167f; break;
                case "Eye": w = 0.038f; h = 0.0275f; break;
                default: w = h = 0.1f; break;
            }
        }

        /// Red-hot: a white-hot core blended into the zone color.
        static Color Hot(Color c, float a) { var h = Color.Lerp(c, new Color(1f, 0.92f, 0.75f), 0.18f); h.a = a; return h; }

        static void Set(SkinnedMeshRenderer r, bool on, Color col, SkinnedMeshRenderer src)
        {
            if (r == null) return;
            if (r.enabled != on) r.enabled = on;
            if (!on) return;
            r.GetPropertyBlock(mpb); mpb.SetColor("_BaseColor", col); mpb.SetColor("_Color", col); r.SetPropertyBlock(mpb);
            // faces move with blend shapes: copy them so the overlay sits exactly on the face
            var m = src.sharedMesh; int n = m != null ? m.blendShapeCount : 0;
            for (int i = 0; i < n; i++) r.SetBlendShapeWeight(i, src.GetBlendShapeWeight(i));
        }

        // ------------------------------------------------------------------ who gets lit: enemies you can see, any distance
        static void Scan(Player pl, Transform cam)
        {
            var all = Creature.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward;
            int me = pl.creature.factionId;
            // nearest first, so the ones closest to you always get lit
            var order = new List<Creature>();
            foreach (var c0 in all) if (c0 != null && !c0.isPlayer && !c0.isKilled) order.Add(c0);
            order.Sort((a, b) => (a.transform.position - cp).sqrMagnitude.CompareTo((b.transform.position - cp).sqrMagnitude));
            foreach (var c in order)
            {
                if (c == null || c.isPlayer || c.isKilled || !c.loaded || c.factionId == me || c.ragdoll == null || c.ragdoll.headPart == null) continue;
                Vector3 hp = c.ragdoll.headPart.transform.position, d = hp - cp; float dist = d.magnitude;
                bool inView = Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) > 0.2f;
                lit.TryGetValue(c, out var L);
                if (L == null)
                {
                    if (!inView || lit.Count >= MaxLit) continue;
                    if (builtThisScan) continue; builtThisScan = true;
                    DeadeyeScript.Guard("highlight.build", () => { L = Build(c); });
                    if (L == null) continue;
                    lit[c] = L;
                }
                if (!inView) { L.visible = false; continue; }
                if (now() >= L.nextLos) { L.nextLos = now() + 0.25f; L.visible = Sight.Clear(cp + fwd * 0.25f, c, dist, out L.walled); }
            }
        }
        static float now() => Time.unscaledTime;
    }

    /// Can you see this NPC? Checks the head and the chest, so half-cover still counts.
    internal static class Sight
    {
        internal static bool Clear(Vector3 from, Creature c, float dist) => Clear(from, c, dist, out _);
        internal static bool Clear(Vector3 from, Creature c, float dist, out bool walled)
        {
            walled = false;
            if (c.ragdoll == null || c.ragdoll.headPart == null) return false;
            if (Line(from, c.ragdoll.headPart.transform.position, c, dist)) return true;
            foreach (var p in c.ragdoll.parts)
                if (p != null && (p.type == RagdollPart.Type.Torso || p.type == RagdollPart.Type.LeftHand || p.type == RagdollPart.Type.RightHand || p.type == RagdollPart.Type.LeftFoot || p.type == RagdollPart.Type.RightFoot)
                    && Line(from, p.transform.position, c, dist)) return true;
            // Adaptive Eyesight: a man behind a wall is sensed only when he's close enough
            if (DeadeyeScript.HuntersSight && dist <= DeadeyeScript.EyesightRadius) { walled = true; return true; }
            return false;
        }
        static bool Line(Vector3 from, Vector3 to, Creature c, float dist)
        {
            if (!Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            if (hit.distance > Vector3.Distance(from, to) - 0.5f) return true;
            // only the level itself counts as cover: bodies, weapons and loose items don't hide him
            if (hit.collider.GetComponentInParent<Creature>() != null) return true;
            if (hit.collider.GetComponentInParent<Item>() != null) return true;
            return false;
        }
    }
}
