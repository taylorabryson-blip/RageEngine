// Deadeye - the shaman's poison, in Rage Engine's toxin look (its coated-blade bead and drips, redone here). He works his herbs into
// his blades and arrowheads (a puff of herb dust as he does):
//   - his knives and the arrows he looses carry a glossy bead of green poison at the tip that keeps dripping
//   - poisoned, your sight swims: a sickly green creeps in from the edges and pulses with each burn, your heart pounds,
//     and every stack (up to three) makes it worse - until it wears off
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class ShamanPoison
    {
        static readonly Color Venom = new Color(0.35f, 0.95f, 0.15f, 1f);
        sealed class Coat { public Transform bead; public Vector3 tipLocal; public float nextDrip; }
        static readonly Dictionary<Item, Coat> coats = new Dictionary<Item, Coat>();
        static Material venomMat; static float nextScan;

        static Material Mat()
        {
            if (venomMat != null) return venomMat;
            var sh = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            venomMat = new Material(sh) { name = "Deadeye_Venom" };
            venomMat.color = Venom; venomMat.SetColor("_BaseColor", Venom);
            venomMat.SetFloat("_Smoothness", 0.95f); venomMat.SetFloat("_Glossiness", 0.95f);
            venomMat.SetColor("_EmissionColor", Venom * 0.35f); venomMat.EnableKeyword("_EMISSION");   // a faint, sickly glow
            return venomMat;
        }

        /// A glossy bead of venom on the weapon's tip (the far end along its pointing direction).
        static void CoatItem(Item it)
        {
            if (it == null || coats.ContainsKey(it) || Mat() == null) return;
            var fwdT = it.flyDirRef != null ? it.flyDirRef : it.transform; Vector3 fwd = fwdT.forward;
            Bounds b = default; bool any = false;
            foreach (var r in it.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled || r.name.StartsWith("Deadeye_")) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            Vector3 tip = any ? b.center + fwd * (Mathf.Abs(fwd.x) * b.extents.x + Mathf.Abs(fwd.y) * b.extents.y + Mathf.Abs(fwd.z) * b.extents.z) * 0.92f : it.transform.position + fwd * 0.2f;
            var c = new Coat { tipLocal = it.transform.InverseTransformPoint(tip), nextDrip = Time.time + Random.Range(0.2f, 1f) };
            var bead = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(bead.GetComponent<Collider>());
            bead.name = "Deadeye_VenomBead"; bead.transform.SetParent(it.transform, true);
            bead.transform.position = tip - fwd * 0.03f; bead.transform.rotation = Quaternion.LookRotation(fwd);
            var ls = it.transform.lossyScale;
            bead.transform.localScale = new Vector3(0.016f / Mathf.Max(0.01f, ls.x), 0.016f / Mathf.Max(0.01f, ls.y), 0.075f / Mathf.Max(0.01f, ls.z));
            var mr = bead.GetComponent<MeshRenderer>(); mr.sharedMaterial = venomMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.bead = bead.transform; coats[it] = c;
            Herbs(tip);
        }

        /// Called every frame from Natives.Tick: coat the shamans' knives and arrows, and let the venom drip.
        internal static void Tick(IEnumerable<Creature> shamans)
        {
            float now = Time.time;
            if (now >= nextScan)
            {
                nextScan = now + 1f;
                var list = new List<Creature>(shamans);
                if (list.Count > 0)
                {
                    foreach (var s in list)
                    {
                        if (s == null || s.isKilled) continue;
                        foreach (var h in new[] { s.handLeft, s.handRight })
                        {
                            var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                            if (it != null && Blade(it)) CoatItem(it);
                        }
                        foreach (var hol in s.GetComponentsInChildren<Holder>())
                        {
                            object items = null; try { items = hol.GetType().GetField("items")?.GetValue(hol); } catch { }
                            if (items is System.Collections.IEnumerable l) foreach (var x in l) if (x is Item it && Blade(it)) CoatItem(it);
                        }
                    }
                    // arrows the shamans loosed
                    var all = Item.allActive;
                    if (all != null)
                        foreach (var it in all)
                        {
                            if (it == null || it.data == null || coats.ContainsKey(it)) continue;
                            var id = (it.data.id ?? "").ToLowerInvariant(); if (!id.Contains("arrow")) continue;
                            var lh = it.lastHandler != null ? it.lastHandler.creature : null;
                            if (lh != null && list.Contains(lh)) CoatItem(it);
                        }
                }
                var dead = new List<Item>(); foreach (var kv in coats) if (kv.Key == null || kv.Value.bead == null) dead.Add(kv.Key);
                foreach (var d in dead) coats.Remove(d);
            }
            foreach (var kv in coats)
            {
                var it = kv.Key; var c = kv.Value;
                if (it == null || c.bead == null || now < c.nextDrip) continue;
                c.nextDrip = now + Random.Range(0.7f, 1.6f);
                if (Player.local != null && Player.local.head != null && (it.transform.position - Player.local.head.transform.position).sqrMagnitude > 20f * 20f) continue;
                var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(drop.GetComponent<Collider>());
                drop.name = "Deadeye_VenomDrip"; drop.transform.position = it.transform.TransformPoint(c.tipLocal);
                drop.transform.localScale = Vector3.one * Random.Range(0.006f, 0.01f);
                var mr = drop.GetComponent<MeshRenderer>(); mr.sharedMaterial = venomMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rb = drop.AddComponent<Rigidbody>(); rb.mass = 0.001f; rb.velocity = Vector3.down * 0.2f;
                Object.Destroy(drop, 1.2f);
            }
        }
        /// He rubs his herbs into the blade: a little cloud of green-brown herb dust drifts off it.
        static void Herbs(Vector3 at)
        {
            if (Player.local == null || Player.local.head == null || (at - Player.local.head.transform.position).sqrMagnitude > 15f * 15f) return;
            for (int i = 0; i < 10; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(d.GetComponent<Collider>()); d.name = "Deadeye_Herbs";
                d.transform.position = at + Random.insideUnitSphere * 0.05f; d.transform.localScale = Vector3.one * Random.Range(0.004f, 0.009f);
                var mr = d.GetComponent<MeshRenderer>(); mr.sharedMaterial = HerbMat(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rb = d.AddComponent<Rigidbody>(); rb.mass = 0.0005f; rb.useGravity = false; rb.drag = 2f;
                rb.velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.05f, 0.25f), Random.Range(-0.15f, 0.15f));
                Object.Destroy(d, Random.Range(0.8f, 1.6f));
            }
        }
        static Material herbMat;
        static Material HerbMat()
        {
            if (herbMat != null) return herbMat;
            var sh = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            herbMat = new Material(sh) { name = "Deadeye_Herbs" }; var col = new Color(0.32f, 0.42f, 0.16f); herbMat.color = col; herbMat.SetColor("_BaseColor", col);
            return herbMat;
        }
        static bool Blade(Item it)
        {
            var n = ((it.data != null ? it.data.id : "") ?? "").ToLowerInvariant();
            return n.Contains("dagger") || n.Contains("knife") || n.Contains("arrow") || n.Contains("claw") || n.Contains("spear");
        }
        internal static void OnLevelUnload() { coats.Clear(); }

        // ------------------------------------------------------------------ what a shaman does in a fight
        //   Dart (all): a blowgun dart at you - it poisons, and it fights your Deadeye: an apprentice's drains your core,
        //               an elder's drains more and holds Deadeye down for 4 s, a great shaman's knocks you out of it and holds it 8 s.
        //   Blessing (all): he whispers over his braves - for 12 s they take less damage and move a little faster.
        //   Smoke (elders and up): he throws a handful of burning herbs - near it, your sight goes dizzy and sick for 6 s.
        //   War song (great shamans): he raises a chant - every brave near him fights harder for 15 s, and you hear it.
        sealed class Dart { public Transform t; public Vector3 from, to; public float t0, t1; public int tier; }
        static readonly List<Dart> darts = new List<Dart>();
        internal static float dizzyUntil;
        static bool Sees(Creature s, Vector3 eye)
        {
            var h = s.ragdoll != null && s.ragdoll.headPart != null ? s.ragdoll.headPart.transform.position : s.transform.position + Vector3.up * 1.6f;
            if (!Physics.Linecast(h, eye, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.GetComponentInParent<Creature>() != null || hit.distance > Vector3.Distance(h, eye) - 0.4f;
        }
        internal static void Act(Natives.Brave b, float d, float now, bool deadeye)
        {
            var c = b.c; var pl = Player.local; if (c == null || pl == null || pl.head == null) return;
            Vector3 eye = pl.head.transform.position;
            if (now >= b.nextDart && d > 3.5f && d < 16f && Sees(c, eye))
            {
                b.nextDart = now + (b.tier == 3 ? Random.Range(8f, 12f) : Random.Range(11f, 16f));
                var hand = c.handRight != null ? c.handRight.transform.position : c.transform.position + Vector3.up * 1.4f;
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(go.GetComponent<Collider>()); go.name = "Deadeye_ShamanDart";
                go.transform.localScale = new Vector3(0.012f, 0.06f, 0.012f);
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = Mat(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Vector3 to = eye - Vector3.up * 0.25f;
                darts.Add(new Dart { t = go.transform, from = hand, to = to, t0 = Time.time, t1 = Time.time + Vector3.Distance(hand, to) / 28f, tier = b.tier });
                Sfx.PlayAt("DE_Whoosh", hand, 0.6f, 1.4f);
            }
            if (now >= b.nextBlessing && d < 25f)
            {
                b.nextBlessing = now + Random.Range(18f, 26f);
                int n = Bless(c, 15f, 12f, 0.8f, 1.12f);
                if (n > 0) { Sfx.PlayAt("DE_ShamanWhisper", c.transform.position, 1f, 0.9f); Herbs(c.transform.position + Vector3.up * 1.2f); }
            }
            if (b.tier >= 2 && now >= b.nextSmoke && d < 9f)
            {
                b.nextSmoke = now + Random.Range(20f, 30f);
                Herbs(c.transform.position + Vector3.up * 1.4f); Herbs(Vector3.Lerp(c.transform.position, eye, 0.5f));
                Sfx.PlayAt("DE_ShamanSpell", c.transform.position, 0.9f, 0.8f);
                dizzyUntil = Time.time + 6f; Natives.AddPoison(1);
            }
            if (b.tier >= 3 && now >= b.nextSong && d < 30f)
            {
                b.nextSong = now + Random.Range(40f, 55f);
                Bless(c, 20f, 15f, 0.7f, 1.18f);
                Sfx.PlayAt("DE_NativeWarCry", c.transform.position, 1f, 0.92f); Sfx.PlayAt("DE_ShamanSpell", c.transform.position, 0.8f, 0.7f);
                DeadeyeScript.Log("natives: a great shaman raises his war song");
            }
        }
        static int Bless(Creature s, float r, float secs, float dmg, float speed)
        {
            int n = 0; float now = Time.unscaledTime;
            foreach (var o in Natives.All)
            {
                if (o.c == null || o.c.isKilled || o.c == s || Vector3.Distance(o.c.transform.position, s.transform.position) > r) continue;
                o.blessedUntil = now + secs; o.blessing = Mathf.Min(o.blessing, dmg); if (o.c.animator != null) o.c.animator.speed = speed; n++;
            }
            return n;
        }
        internal static void TickDarts()
        {
            float now = Time.time; var pl = Player.local;
            for (int i = darts.Count - 1; i >= 0; i--)
            {
                var d = darts[i];
                if (d.t == null) { darts.RemoveAt(i); continue; }
                float k = Mathf.InverseLerp(d.t0, d.t1, now);
                Vector3 p = Vector3.Lerp(d.from, d.to, k); d.t.position = p; d.t.rotation = Quaternion.FromToRotation(Vector3.up, d.to - d.from);
                if (k < 1f) continue;
                Object.Destroy(d.t.gameObject); darts.RemoveAt(i);
                if (pl == null || pl.head == null || Vector3.Distance(pl.head.transform.position - Vector3.up * 0.25f, d.to) > 0.9f) continue;   // you moved: it missed
                Sfx.Play2D("DE_Strike", 0.7f, 1.3f); Natives.AddPoison(1);
                if (d.tier == 1) Core.Value = Mathf.Max(0f, Core.Value - 0.25f);
                else if (d.tier == 2) { Core.Value = Mathf.Max(0f, Core.Value - 0.45f); DeadeyeScript.nerfUntil = Time.unscaledTime + 4f; }
                else { Core.Value = Mathf.Max(0f, Core.Value - 0.35f); DeadeyeScript.KnockOut(); DeadeyeScript.nerfUntil = Time.unscaledTime + 8f; }
                Core.showUntil = Time.unscaledTime + 2.5f;
                DeadeyeScript.Log($"a shaman's dart (tier {d.tier}) hit you");
            }
        }

        // ------------------------------------------------------------------ poisoned: your sight swims green
        static Transform veil; static Material veilMat; static float shown;
        internal static void View(int stacks, float until, float lastTick)
        {
            var pl = Player.local; var cam = pl != null && pl.head != null && pl.head.cam != null ? pl.head.cam.transform : null;
            float now = Time.time; bool dizzy = now < dizzyUntil; bool on = ((stacks > 0 && now < until) || dizzy) && cam != null;
            float want = on ? Mathf.Clamp01(0.35f + 0.2f * stacks + (dizzy ? 0.35f : 0f)) : 0f;
            shown = Mathf.MoveTowards(shown, want, Time.unscaledDeltaTime * (on ? 1.5f : 0.6f));
            if (shown <= 0.001f) { if (veil != null && veil.gameObject.activeSelf) veil.gameObject.SetActive(false); return; }
            if (veil == null)
            {
                var sh = Shader.Find("UI/Default"); if (sh == null) return;
                var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[128 * 128];
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                {
                    float dx = (x - 63.5f) / 63.5f, dy = (y - 63.5f) / 63.5f; float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float e = Mathf.Clamp01((r - 0.35f) / 0.65f); e = e * e * (3 - 2 * e);       // clear in the middle, thick at the edges
                    px[y * 128 + x] = new Color32(255, 255, 255, (byte)(e * 255));
                }
                tex.SetPixels32(px); tex.Apply();
                veilMat = new Material(sh) { name = "Deadeye_PoisonVeil", renderQueue = 4890, mainTexture = tex };
                veilMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(go.GetComponent<Collider>()); go.name = "Deadeye_PoisonVeil";
                var r0 = go.GetComponent<Renderer>(); r0.sharedMaterial = veilMat; r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Object.DontDestroyOnLoad(go); veil = go.transform;
            }
            if (!veil.gameObject.activeSelf) veil.gameObject.SetActive(true);
            veil.SetPositionAndRotation(cam.position + cam.forward * 0.3f, cam.rotation * Quaternion.Euler(0f, 0f, dizzy ? Mathf.Sin(now * 0.9f) * 25f : 0f));
            veil.localScale = dizzy ? new Vector3(0.75f + 0.08f * Mathf.Sin(now * 1.7f), 0.75f + 0.08f * Mathf.Cos(now * 1.3f), 1f) : new Vector3(0.75f, 0.75f, 1f);
            // pulses with each burn, and breathes slowly in between
            float burn = Mathf.Clamp01(1f - (now - lastTick) / 0.45f);
            float a = shown * (0.75f + 0.12f * Mathf.Sin(now * 2.6f)) + 0.3f * burn * shown;
            veilMat.color = new Color(Venom.r * 0.55f, Venom.g * 0.85f, Venom.b * 0.3f, Mathf.Clamp01(a));
        }
    }
}
