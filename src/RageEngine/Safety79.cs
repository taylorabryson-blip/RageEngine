// Rage Engine 0.79 - nobody gets launched across the map or lost off it, and every hit shows blood.
//  - No launches: a body part going faster than any man could be thrown is slowed to a believable speed at once.
//  - No vanishing: if an NPC suddenly ends up far from where he just was (thrown through a wall, dropped through the
//    floor) he's put back where he last stood.
//  - Red mist: a gunshot, a thrown rock, a heavy blow - a puff of fine blood hangs in the air where it hit, then fades.
//    Thrown things that hit hard splash blood on him and the floor too.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        sealed class Guard79 { public Vector3 good; public Quaternion rot; public float goodAt, okUntil; }
        static readonly Dictionary<NpcState, Guard79> guard79 = new Dictionary<NpcState, Guard79>();
        /// A Rage Engine move that really does put him somewhere else (blink power, rescue to your floor).
        internal static void AllowMove79(NpcState s) { if (s != null) { if (!guard79.TryGetValue(s, out var g)) guard79[s] = g = new Guard79(); g.okUntil = Time.time + 1.5f; } }

        static bool lowMemHooked86;
        /// 0.86: the headset is running out of memory - clear away everything of ours that can go before the game crashes.
        void OnLowMemory86()
        {
            int n = goreModels.Count + puffs79.Count + fibres71.Count;
            foreach (var g in goreModels) if (g != null) Object.Destroy(g); goreModels.Clear();
            foreach (var p in puffs79) if (p.t != null) Object.Destroy(p.t.gameObject); puffs79.Clear();
            for (int i = fibres71.Count - 1; i >= 0; i--) KillFibre71(i);
            var keys = new List<NpcState>(bodies78.Keys); foreach (var k in keys) Clear78(k);
            try { Resources.UnloadUnusedAssets(); System.GC.Collect(); } catch { }
            Log($"low memory: cleared {n} gore pieces and {keys.Count} opened bodies");
        }

        void TickSafety79()
        {
            float now = Time.time;
            if (!lowMemHooked86) { lowMemHooked86 = true; try { Application.lowMemory += OnLowMemory86; } catch { } }
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.creature == null || s.creature.ragdoll == null || s.creature.ragdoll.parts == null) continue;
                var c = s.creature;
                // ---- no launches
                bool thrownByYou = now - s.heldAt49 < 1.5f;
                float cap = thrownByYou ? 16f : 11f;
                bool fixedOne = false;
                foreach (var p in c.ragdoll.parts)
                {
                    if (p == null || p.physicBody == null) continue;
                    var v = p.physicBody.velocity;
                    if (v.sqrMagnitude > cap * cap)
                    {
                        // falling is fine; flying sideways or up isn't
                        Vector3 h = new Vector3(v.x, Mathf.Max(0f, v.y), v.z);
                        if (h.sqrMagnitude > cap * cap) { p.physicBody.velocity = new Vector3(v.x, Mathf.Min(v.y, cap * 0.4f), v.z).normalized * (cap * 0.55f); fixedOne = true; }
                    }
                    if (p.physicBody.angularVelocity.sqrMagnitude > 30f * 30f) p.physicBody.angularVelocity = p.physicBody.angularVelocity.normalized * 12f;
                }
                if (fixedOne) { physicsFixes++; if (debugLog) Log($"{WhoIs(s)}: launch stopped"); }
                // ---- 0.83: never sunk into the floor - a standing man whose feet are under the ground is lifted back up
                if (now > s.floorCheck83 && c.ragdoll.state == Ragdoll.State.Standing && !c.isKilled)
                {
                    s.floorCheck83 = now + 0.5f;
                    Vector3 fp = c.transform.position;
                    if (Physics.Raycast(fp + Vector3.up * 1.2f, Vector3.down, out var gh, 1.6f, ~0, QueryTriggerInteraction.Ignore)
                        && gh.collider != null && gh.collider.GetComponentInParent<Creature>() == null && gh.collider.attachedRigidbody == null
                        && gh.point.y > fp.y + 0.18f && gh.point.y < fp.y + 0.45f && gh.normal.y > 0.7f)
                    {
                        AllowMove79(s);
                        { if (On("safety.floor")) try { c.Teleport(new Vector3(fp.x, gh.point.y + 0.02f, fp.z), c.transform.rotation); } catch (System.Exception __ge) { Fail42("safety.floor", __ge); } }
                        Log($"{WhoIs(s)}: was sunk {gh.point.y - fp.y:0.00} m into the floor - lifted out");
                    }
                }
                // ---- no vanishing off the map
                if (!guard79.TryGetValue(s, out var g)) { guard79[s] = g = new Guard79 { good = c.transform.position, rot = c.transform.rotation, goodAt = now }; continue; }
                Vector3 at = c.transform.position;
                bool calm = c.ragdoll.state == Ragdoll.State.Standing && !c.isKilled;
                if (calm && now - g.goodAt > 0.5f) { g.good = at; g.rot = c.transform.rotation; g.goodAt = now; continue; }
                if (now < g.okUntil) { g.good = at; g.goodAt = now; continue; }
                float away = Vector3.Distance(at, g.good);
                bool fell = at.y < g.good.y - 12f && !thrownByYou && now - s.heldAt49 > 4f;
                bool flung = away > 18f && now - g.goodAt < 4f && now - s.heldAt49 > 4f;
                if (fell || flung)
                {
                    var dest = g.good + Vector3.up * 0.15f; var rot = g.rot;
                    foreach (var p in c.ragdoll.parts) if (p != null && p.physicBody != null) { p.physicBody.velocity = Vector3.zero; p.physicBody.angularVelocity = Vector3.zero; }
                    { if (On("safety.back")) try { c.Teleport(dest, rot); } catch (System.Exception __ge) { Fail42("safety.back", __ge); } }
                    g.okUntil = now + 0.5f;
                    Log($"{WhoIs(s)}: {(fell ? "fell out of the world" : "was flung " + away.ToString("0") + " m")} - put back where he was");
                }
            }
        }
        void Forget79(NpcState s) => guard79.Remove(s);

        // ------------------------------------------------------------------ red mist
        sealed class Puff79 { public Transform t; public MeshRenderer r; public Vector3 vel; public float born, life, size; }
        static readonly List<Puff79> puffs79 = new List<Puff79>();
        static Material mistMat79; static Texture2D mistTex79; static MaterialPropertyBlock mpb79;
        static Material MistMat79()
        {
            if (mistMat79 != null) return mistMat79;
            if (mistTex79 == null)
            {
                const int N = 64; mistTex79 = new Texture2D(N, N, TextureFormat.RGBA32, false);
                float ox = Random.value * 50f, oy = Random.value * 50f;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f - 0.5f, N / 2f - 0.5f)) / (N / 2f);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (0.55f + 0.45f * Mathf.PerlinNoise(ox + x * 0.18f, oy + y * 0.18f));
                    // fine droplets in the haze
                    if (Mathf.PerlinNoise(ox + x * 0.9f, oy + y * 0.9f) > 0.72f) a = Mathf.Min(1f, a * 1.8f + 0.1f * (1f - d));
                    mistTex79.SetPixel(x, y, new Color(0.45f, 0.02f, 0.03f, a));
                }
                mistTex79.Apply();
            }
            return mistMat79 = Mats.MakeTextured(mistTex79, null, new Color(0.55f, 0.03f, 0.04f, 1f), 0.6f, true);
        }

        /// A puff of fine blood in the air at a hit, blown along dir.
        internal static void Mist79(Vector3 at, Vector3 dir, float power)
        {
            if (ExternalGore || NoBlood67) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(3 + 4 * power), 3, 9);
            while (puffs79.Count + n > 48 && puffs79.Count > 0) { if (puffs79[0].t != null) Object.Destroy(puffs79[0].t.gameObject); puffs79.RemoveAt(0); }
            var mat = MistMat79(); var mesh = Quad();
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("RageEngine_Mist");
                go.transform.position = at + Random.insideUnitSphere * 0.02f;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                Vector3 d = (dir.normalized * 0.8f + Random.insideUnitSphere * 0.7f).normalized;
                puffs79.Add(new Puff79 { t = go.transform, r = r, vel = d * Random.Range(0.4f, 1.3f) * (0.6f + 0.4f * power), born = Time.time, life = Random.Range(0.35f, 0.7f), size = Random.Range(0.05f, 0.11f) * (0.7f + 0.3f * power) });
            }
        }

        void TickMist79()
        {
            if (puffs79.Count == 0) return;
            var cam = Camera.main; Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            if (mpb79 == null) mpb79 = new MaterialPropertyBlock();
            float now = Time.time, dt = Time.deltaTime;
            for (int i = puffs79.Count - 1; i >= 0; i--)
            {
                var p = puffs79[i];
                float t = (now - p.born) / p.life;
                if (p.t == null || t >= 1f) { if (p.t != null) Object.Destroy(p.t.gameObject); puffs79.RemoveAt(i); continue; }
                p.vel *= Mathf.Exp(-4f * dt); p.vel += Vector3.down * 0.4f * dt;
                p.t.position += p.vel * dt;
                if (cam != null) p.t.rotation = Quaternion.LookRotation(p.t.position - cp);
                p.t.localScale = Vector3.one * p.size * (0.5f + 1.3f * t);
                float a = (1f - t) * (1f - t) * 0.85f;
                mpb79.SetColor("_BaseColor", new Color(0.55f, 0.03f, 0.04f, a)); mpb79.SetColor("_Color", new Color(0.55f, 0.03f, 0.04f, a));
                p.r.SetPropertyBlock(mpb79);
            }
        }

        /// Blood for any solid hit: a shot, something thrown, a heavy blow. Thrown things that hit hard splash him and
        /// the floor as well.
        void ImpactBlood79(NpcState s, CollisionInstance hit, RagdollPart part, float severity, bool gun)
        {
            if (ExternalGore || NoBlood67 || hit == null) return;
            var c = s.creature;
            Vector3 p = hit.contactPoint, v = hit.impactVelocity;
            Vector3 dir = v.sqrMagnitude > 0.01f ? v.normalized : -hit.contactNormal;
            var it = hit.sourceCollider != null ? hit.sourceCollider.GetComponentInParent<Item>() : null;
            bool thrown = !gun && it != null && it.mainHandler == null && v.magnitude > 4f;
            if (gun) { Mist79(p, -dir * 0.6f + Random.insideUnitSphere * 0.2f, 0.8f); return; }        // back-spatter toward you
            if (thrown && severity > 0.4f)
            {
                float pw = Mathf.Clamp(severity, 0.6f, 2f);
                Mist79(p, -dir + Vector3.up * 0.3f, pw);
                Stamp(c, p, 0.05f + 0.04f * pw, "blood_splatter", 0.85f, true);
                if (pw > 1f) BloodAt62(p, -dir + Random.insideUnitSphere * 0.4f, part.transform);
                if (pw > 1.2f) { if (On("impact.floor")) try { GroundBlood(p + Vector3.ProjectOnPlane(dir + Random.insideUnitSphere * 0.4f, Vector3.up).normalized * Random.Range(0.3f, 0.9f), "blood_ground_splat", Random.Range(0.3f, 0.5f), c); } catch (System.Exception __ge) { Fail42("impact.floor", __ge); } }
                return;
            }
            // 0.86: blades and blows bleed you can see
            var dt = hit.damageStruct.damageType;
            bool head = part != null && Has(part.type, RagdollPart.Type.Head | RagdollPart.Type.Neck);
            if (dt == DamageType.Pierce || dt == DamageType.Slash)
            {
                if (severity < 0.25f) return;
                float pw = Mathf.Clamp(severity, 0.5f, 1.6f);
                Mist79(p, -dir + Random.insideUnitSphere * 0.4f, pw * 0.8f);
                BloodAt62(p, (-dir + hit.contactNormal + Random.insideUnitSphere * 0.3f).normalized, part.transform);
                Stamp(c, p, 0.04f + 0.03f * pw, "blood_splatter", 0.8f, true);
                if (head && dt == DamageType.Pierce)
                {
                    // a blade in the head or neck: it pours
                    AddBleed62(s, part, p, 0.9f, true);
                    BloodBurst78(p, -dir + Vector3.up * 0.3f, part.transform, 0.9f, c);
                }
                return;
            }
            if (dt == DamageType.Blunt && severity > 0.6f)
            {
                float pw = Mathf.Clamp(severity, 0.6f, 2f);
                Mist79(p, -dir + Vector3.up * 0.2f, pw * 0.6f);
                if (head) { Stamp(c, p, 0.035f * pw, "blood_splatter", 0.75f, true); if (pw > 1f) BloodAt62(p, (hit.contactNormal + Vector3.down * 0.3f).normalized, part.transform); }
                if (pw > 1.3f) { if (On("blunt.floor")) try { GroundBlood(p + Vector3.ProjectOnPlane(-dir + Random.insideUnitSphere * 0.4f, Vector3.up).normalized * Random.Range(0.3f, 0.8f), "blood_ground_splat", Random.Range(0.25f, 0.45f), c); } catch (System.Exception __ge) { Fail42("blunt.floor", __ge); } }
            }
        }
    }
}
