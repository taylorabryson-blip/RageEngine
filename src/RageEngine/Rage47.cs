// Rage Engine 0.47 - spawn fix: NPCs spawned on top of each other (the book's spawn point) push apart hard as the
// physics separates them. That used to read as real hits - body slams, and the other NPC's weapon "stabbing" him -
// so freshly spawned NPCs bled, screamed and collapsed like they'd lost their bones. Now, for the first seconds after
// an NPC appears, nothing but you can hurt him or knock him about, and NPC bodies bumping each other never count.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        const float SpawnGrace47 = 3.5f;

        /// true = ignore this hit/contact on s.
        bool Ignore47(NpcState s, CollisionInstance hit)
        {
            var col = hit != null ? hit.sourceCollider : null;
            var c = s.creature;
            Creature from = null; Item item = null;
            if (col != null)
            {
                item = col.GetComponentInParent<Item>();
                if (item != null)
                {
                    var h = item.mainHandler;
                    from = h != null && h.ragdoll != null ? h.ragdoll.creature : null;
                    if (from == null && item.handlers != null) foreach (var hh in item.handlers) if (hh != null && hh.creature != null) { from = hh.creature; break; }
                }
                else from = col.GetComponentInParent<Creature>();
            }
            if (from == c) return true;                                                           // his own weapon or body
            bool byPlayer = from != null && from.isPlayer || item != null && item.lastHandler != null && item.lastHandler.creature != null && item.lastHandler.creature.isPlayer;
            if (byPlayer) return false;
            float now = Time.time;
            bool fresh = now - s.trackedAt < SpawnGrace47;
            if (from != null && TryGet(from, out var o) && now - o.trackedAt < SpawnGrace47) fresh = true;
            if (fresh) return true;                                                                // spawn overlap / separation
            if (from != null && item == null && from.ragdoll != null && from.ragdoll.state == Ragdoll.State.Standing) return true;   // two NPCs bumping
            return false;
        }
    }
}

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        // ================================================================== settings
        public static ModOptionString[] modeValues = { new ModOptionString("Rage Engine + dynamic organs", null, "all"), new ModOptionString("Rage Engine (no organs)", null, "noorgans"), new ModOptionString("Dynamic organs only", null, "organs") };
        [ModOptionCategory("Rage", 0), ModOptionOrder(1)]
        [ModOption("Mode", "Everything; Rage Engine without the organs falling out; or ONLY the dynamic organs (deep cuts spill guts and organs) with the rest of Rage Engine switched off.", valueSourceName = nameof(modeValues), defaultValueIndex = 0)]
        public static string rageMode = "all";
        internal static bool OrgansOn => rageMode != "noorgans";
        internal static bool OrgansOnly => rageMode == "organs";

        public static ModOptionString[] loadoutValues = { new ModOptionString("Game default", null, "0"), new ModOptionString("Mixed (some switch it up)", null, "1"), new ModOptionString("Anything in the game", null, "2") };
        [ModOptionCategory("NPCs", 2), ModOptionOrder(10)]
        [ModOption("NPC weapons", "What NPCs carry - in waves, dungeons, anywhere. Game default: their faction's own weapons. Mixed: about 4 in 10 swap their faction's weapon for any melee weapon in the game (mods included). Anything: every NPC does.", valueSourceName = nameof(loadoutValues), defaultValueIndex = 0)]
        public static string npcWeapons = "0";                                                   // 0.56: faction weapons by default

        // ================================================================== dynamic organs (also the whole of "organs only")
        static readonly Dictionary<Creature, float> gutted47 = new Dictionary<Creature, float>();   // creatures are pooled: forget after 3 min
        static readonly Dictionary<Creature, float> chestOpen47 = new Dictionary<Creature, float>();

        /// Organs-only mode: hits go straight here, nothing else in Rage Engine runs.
        void OrganOnlyHit47(CollisionInstance hit)
        {
            var part = hit.damageStruct.hitRagdollPart;
            if (part == null || part.ragdoll == null) return;
            var c = part.ragdoll.creature;
            if (c == null || c.isPlayer) return;
            var col = hit.sourceCollider; var it = col != null ? col.GetComponentInParent<Item>() : null;
            if (it != null && it.mainHandler != null && it.mainHandler.ragdoll != null && it.mainHandler.ragdoll.creature == c) return;   // his own weapon
            Organs47(null, c, part, hit, HitSeverity(hit));
        }

        /// Deep cuts and huge blows open the body: a low belly cut spills the guts (they hang from the wound), a deep chest
        /// cut drops lung / heart pieces, a crushing blast throws organs out. s may be null (organs-only mode).
        void Organs47(NpcState s, Creature c, RagdollPart part, CollisionInstance hit, float severity)
        {
            if (!OrgansOn || ExternalGore || !Has(part.type, RagdollPart.Type.Torso)) return;
            var dt = hit.damageStruct.damageType;
            bool cut = dt == DamageType.Slash || dt == DamageType.Pierce && severity >= 1.2f;
            bool blast = dt == DamageType.Blunt && severity >= 3f;
            if (dt == DamageType.Slash && severity >= 0.6f || dt == DamageType.Pierce && severity >= 0.9f) AddWound49(c, part, hit.contactPoint);   // 0.49: you can reach in
            if (!cut && !blast) return;
            if (s != null && projectileHit34 && !blast) return;
            var chest = ChestPart(c) ?? part;
            Vector3 p = hit.contactPoint;
            bool low = Vector3.Dot(p - chest.transform.position, c.transform.up) <= 0.02f;
            Vector3 outDir = Vector3.ProjectOnPlane(p - chest.transform.position, c.transform.up);
            if (outDir.sqrMagnitude < 1e-4f) outDir = c.transform.forward; outDir.Normalize();
            if (cut && low && OrganAt49(c, chest, p, 1) == null) return;                                // 0.61: a hip or flank cut has no guts behind it
            if (cut && low && severity >= 0.9f && !(s != null ? s.gutsOut44 : gutted47.TryGetValue(c, out float gt) && Time.time - gt < 180f))
            {
                if (Random.value > 0.5f + 0.25f * (severity - 0.9f)) return;
                gutted47[c] = Time.time;
                if (s != null) s.gutsOut44 = true;
                SpillGuts47(s, c, part, p, severity);
                return;
            }
            if (cut && !low && severity >= 1.1f)
            {
                chestOpen47.TryGetValue(c, out float last);
                if (Time.time - last < 6f || Random.value > 0.45f + 0.2f * (severity - 1.1f)) return;
                chestOpen47[c] = Time.time;
                Stamp(c, p, 0.07f, "rib_wound", 1f);
                string o = OrganAt49(c, chest, p, Region49(c, chest, p));                              // 0.49: what's actually behind the cut
                if (o == null) { Stamp(c, p, 0.06f, "torn_flesh", 1f); return; }                       // 0.61: nothing behind a shoulder
                SpawnGoreModels(p + outDir * 0.05f, outDir + Vector3.down * 0.35f, o, 1, organMat44(o), 0.9f, c);   // 0.53: out of the body like 0.48
                if (s != null) { if (On("vital56")) try { VitalOut56(s, o); } catch (System.Exception __ge) { Fail42("vital56", __ge); } }                                    // 0.56: losing a heart or lung kills
                Sfx.Play("NRE_GoreTear", part.transform, 1f); Sfx.Play("NRE_Squelch", part.transform, 0.8f, 0.9f);
                if (s != null) { s.bleedRate += 0.4f * bleedingRate; s.pain = 1f; Scream(s, true); }
                Log($"{c.name}: chest cut open - {o.Substring(9).ToLower()} out");
                return;
            }
            if (blast)
            {
                chestOpen47.TryGetValue(c, out float last);
                if (Time.time - last < 6f) return;
                chestOpen47[c] = Time.time;
                int n = perfMode == "p" ? 2 : 3;
                for (int i = 0; i < n; i++)
                {
                    Vector3 q = p + Random.insideUnitSphere * 0.08f;                                     // 0.61: only what's around the blow
                    string o = OrganAt49(c, chest, i == 0 ? p : q, Region49(c, chest, q));
                    if (o == null) continue;
                    SpawnGoreModels(p + outDir * 0.05f, outDir + Random.insideUnitSphere * 0.5f, o, 1, organMat44(o), 1.1f, c);
                    if (s != null && i == 0) { var oo = o; { if (On("vital56")) try { VitalOut56(s, oo); } catch (System.Exception __ge) { Fail42("vital56", __ge); } } }
                }
                Stamp(c, p, 0.09f, "torn_flesh", 1f);
                Sfx.Play("NRE_GoreTear", part.transform, 1f);
                Log($"{c.name}: blown open");
            }
        }

        void SpillGuts47(NpcState s, Creature c, RagdollPart part, Vector3 p, float severity)
        {
            int n = perfMode == "p" ? 14 : 26;                                                  // 0.56: a real length of gut (about 2 m), not a short rope
            while (guts44.Count > 0 && (guts44.Count >= 3 || guts44[0] == null)) { if (guts44[0] != null) Object.Destroy(guts44[0]); guts44.RemoveAt(0); }
            var root = new GameObject("RageEngine_Guts");
            var mesh = BoneModels.Get("RE_Organ_Gut"); var mat = organMat44("RE_Organ_Gut");
            var segs = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                var g = new GameObject("Seg"); g.transform.SetParent(root.transform, false);
                if (mesh != null) { g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                g.transform.localScale = Vector3.one * Random.Range(0.85f, 1.05f);
                segs[i] = g.transform;
            }
            var ch = root.AddComponent<GutChain44>();
            ch.anchor = part.transform; ch.local = part.transform.InverseTransformPoint(p); ch.segs = segs; ch.seg = 0.075f; ch.tearAt = Time.time + Random.Range(20f, 40f);
            guts44.Add(root); Object.Destroy(root, 90f);
            Stamp(c, p, 0.08f, "torn_flesh", 1f);
            Sfx.Play("NRE_GoreTear", part.transform, 1f); Sfx.Play("NRE_Squelch", part.transform, 0.9f);
            for (int i = 0; i < 3; i++) { if (On("blood")) try { RageEngineScript.Blood(part.transform); } catch (System.Exception __ge) { Fail42("blood", __ge); } }
            if (s != null)
            {
                s.bleedRate += 0.6f * bleedingRate; s.pain = 1f;
                StartClutch(s, part, p, null, false, true); if (s.clutching) s.clutchUntil = Time.time + 5f;
                Scream(s, true);
            }
            {
                // 0.56: more of what's in a belly comes with it - stomach, liver, spleen, kidney, bladder by where the cut is
                var ch2 = ChestPart(c) ?? part; Vector3 ov = Vector3.ProjectOnPlane(p - ch2.transform.position, c.transform.up); if (ov.sqrMagnitude < 1e-4f) ov = c.transform.forward; ov.Normalize();
                int extra = severity >= 1.3f ? 2 : 1; if (perfMode == "p") extra = 1;
                string first = OrganAt49(c, ch2, p, 1, true); if (first == "RE_Organ_Gut") first = "RE_Organ_Intestine";
                for (int k = 0; k < extra; k++)
                {
                    Vector3 q = p + Random.insideUnitSphere * 0.06f;                                     // 0.61: its neighbours, not any organ
                    string o = k == 0 ? first : OrganAt49(c, ch2, q, 1);
                    if (o == null || o == "RE_Organ_Heart" || o == "RE_Organ_Lung" || o == "RE_Organ_Gut") continue;
                    var oo = o; { if (On("organ49")) try { Organ49(oo, q, ov, c, 0.5f); } catch (System.Exception __ge) { Fail42("organ49", __ge); } }
                }
            }
            Log($"{c.name}: GUTTED - his insides come out");
        }

        // ================================================================== NPC weapons (waves, dungeons, anywhere)
        static List<ItemData> melee47, oneHand47;
        static void BuildWeaponPool47()
        {
            melee47 = new List<ItemData>(); oneHand47 = new List<ItemData>();
            var list = Catalog.GetDataList(Category.Item);
            if (list == null) return;
            foreach (var cd in list)
            {
                if (!(cd is ItemData d) || d.type != ItemData.Type.Weapon || d.id == null || d.id.StartsWith("RE_") || d.moduleAI == null) continue;
                if (d.moduleAI.primaryClass != ItemModuleAI.WeaponClass.Melee) continue;
                string id = d.id.ToLowerInvariant();
                if (id.Contains("training") || id.Contains("test") || id.Contains("throw") || id.Contains("broken") || id.Contains("debug")) continue;
                melee47.Add(d);
                if (d.moduleAI.weaponHandling != ItemModuleAI.WeaponHandling.TwoHanded) oneHand47.Add(d);
            }
            Debug.Log($"[RageEngine] NPC weapons: {melee47.Count} melee weapons in the game ({oneHand47.Count} one-handed)");
        }

        void Loadout47(NpcState s, float now)
        {
            if (s.loadoutDone47 || npcWeapons == "0" || now - s.trackedAt < 1.2f) return;
            s.loadoutDone47 = true;
            var c = s.creature;
            if (c.isKilled || s.ally || c.ragdoll.state != Ragdoll.State.Standing) return;
            if (npcWeapons == "1" && Random.value > 0.4f) return;
            if (melee47 == null) BuildWeaponPool47();
            if (melee47 == null || melee47.Count == 0) return;
            var r = Hand(c, Side.Right); var l = Hand(c, Side.Left);
            var held = r != null && r.grabbedHandle != null ? r.grabbedHandle.item : null;
            if (held == null || held.data == null || held.data.type != ItemData.Type.Weapon) return;              // unarmed stays unarmed
            var pick = melee47[Random.Range(0, melee47.Count)];
            if (pick == held.data) return;
            bool twoHanded = pick.moduleAI != null && pick.moduleAI.weaponHandling == ItemModuleAI.WeaponHandling.TwoHanded;
            var offItem = l != null && l.grabbedHandle != null ? l.grabbedHandle.item : null;
            Swap47(s, r, Side.Right, held, pick);
            if (offItem != null && offItem.data != null && offItem.data.type == ItemData.Type.Weapon)
            {
                if (twoHanded) Guard("off.drop", () => { l.UnGrab(false); offItem.Despawn(); });
                else if (Random.value < 0.5f && oneHand47.Count > 0) Swap47(s, l, Side.Left, offItem, oneHand47[Random.Range(0, oneHand47.Count)]);
            }
        }

        void Swap47(NpcState s, RagdollHand hand, Side side, Item old, ItemData pick)
        {
            var c = s.creature;
            pick.SpawnAsync(item =>
            {
                if (item == null) return;
                if (s.creature != c || c.isKilled || hand == null) { { if (On("despawn")) try { item.Despawn(); } catch (System.Exception __ge) { Fail42("despawn", __ge); } } return; }
                var handle = side == Side.Right && item.mainHandleRight != null ? item.mainHandleRight
                           : side == Side.Left && item.mainHandleLeft != null ? item.mainHandleLeft
                           : item.handles != null && item.handles.Count > 0 ? item.handles[0] : null;
                if (handle == null) { { if (On("despawn")) try { item.Despawn(); } catch (System.Exception __ge) { Fail42("despawn", __ge); } } return; }
                Guard("swap", () =>
                {
                    if (hand.grabbedHandle != null) hand.UnGrab(false);
                    if (old != null) old.Despawn();
                    s.lastGrabbed = item; s.lastGrabTime = Time.time;
                    hand.Grab(handle, true);
                });
                Log($"{WhoIs(s)}: carries a {item.data?.id}");
            }, hand.transform.position, hand.transform.rotation, null, false);
        }

        // ================================================================== smarter NPCs
        void Smart47(NpcState s, float now)
        {
            var c = s.creature;
            if (c.isKilled || s.knockedOut || s.surrendered || s.ally || c.ragdoll.state != Ragdoll.State.Standing) return;
            // ---- skilled fighters step back out of a big incoming swing
            if (Dodge57(s, now)) { s.nextDodge47 = now + 1.5f; return; }                       // 0.57: the game's own dodge animations
            if (now >= s.nextDodge47 && s.prof43 >= 0.5f && IncomingSwing43(c))
            {
                s.nextDodge47 = now + Random.Range(1.5f, 3f);
                if (Random.value < (s.prof43 - 0.4f) * 0.6f * (1f - s.wear44 * 0.8f))
                {
                    var pc = Player.local != null ? Player.local.creature : null;
                    if (pc != null) { ShoveBodyQuiet(s, Vector3.ProjectOnPlane(c.transform.position - pc.transform.position, Vector3.up).normalized, 0.9f); Log($"{WhoIs(s)}: steps back out of your swing"); }
                }
            }
            // ---- disarmed: picks a weapon up off the floor if one's right by him (0.61: not every time, and he reaches down for it)
            if (now >= s.nextPickup47 && !HasRealWeapon42(s) && s.pickup61 == null)
            {
                s.nextPickup47 = now + Random.Range(3.5f, 6f);
                Side side = HandUsable(s, Side.Right) ? Side.Right : Side.Left;
                var hand = Hand(c, side);
                if (Random.value < 0.55f && hand != null && hand.grabbedHandle == null && HandUsable(s, side) && Item.allActive != null)
                {
                    Item best = null; float bd = 0.95f * 0.95f;
                    foreach (var it in Item.allActive)
                    {
                        if (it == null || it.data == null || it.data.type != ItemData.Type.Weapon || it.IsHanded() || it.holder != null || it.isTelekinesisGrabbed || it.physicBody == null || it.data.id == null || it.data.id.StartsWith("RE_") || IsGun60(it)) continue;
                        Vector3 off = it.transform.position - c.transform.position;
                        if (off.y > 1.2f || off.y < -0.5f) continue;                                     // not on a shelf, not down a drop
                        float d2 = Vector3.ProjectOnPlane(off, Vector3.up).sqrMagnitude;
                        if (d2 < bd) { bd = d2; best = it; }
                    }
                    if (best != null) { s.pickup61 = best; s.pickupSide61 = side; s.pickupAt61 = now; Log($"{WhoIs(s)}: reaches down for the {best.data.id}"); }
                }
            }
            if (s.pickup61 != null) { if (On("pickup")) try { PickupStep47(s); } catch (System.Exception __ge) { Fail42("pickup", __ge); } }
            // ---- tells his friends where you are
            if (now >= s.nextShare47 && now - s.seenAt < 1f)
            {
                s.nextShare47 = now + 2f;
                for (int i = 0; i < MaxTracked; i++)
                {
                    var o = pool[i];
                    if (o == s || !o.active || o.creature == null || o.creature.isKilled || o.creature.factionId != c.factionId || now - o.seenAt < 2f) continue;
                    if ((o.creature.transform.position - c.transform.position).sqrMagnitude > 12f * 12f) continue;
                    o.seenAt = now - 0.5f; o.seenPos = s.seenPos; o.lookAt = s.seenPos;
                }
            }
        }

        /// 0.61: he steps up to it, bends down and his hand goes to the grip - the weapon doesn't fly to him.
        void PickupStep47(NpcState s)
        {
            var it = s.pickup61; var c = s.creature; float now = Time.time;
            var hand = Hand(c, s.pickupSide61);
            var ik = c.ragdoll.ik;
            bool quit = it == null || it.IsHanded() || it.holder != null || it.isTelekinesisGrabbed || HasRealWeapon42(s) || hand == null || hand.grabbedHandle != null
                        || c.ragdoll.state != Ragdoll.State.Standing || now - s.pickupAt61 > 3.5f || s.despUntil43 > now;
            Handle handle = null;
            if (!quit)
            {
                handle = s.pickupSide61 == Side.Right && it.mainHandleRight != null ? it.mainHandleRight : s.pickupSide61 == Side.Left && it.mainHandleLeft != null ? it.mainHandleLeft : it.handles != null && it.handles.Count > 0 ? it.handles[0] : null;
                if (handle == null) quit = true;
            }
            if (quit) { EndPickup61(s); return; }
            Vector3 grip = handle.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(grip - c.transform.position, Vector3.up);
            // a step in if it's a little out of reach, and turn to face it
            if (flat.sqrMagnitude > 0.01f) c.transform.rotation = Quaternion.RotateTowards(c.transform.rotation, Quaternion.LookRotation(flat), 16f);
            SetMelee(s, false, now + 0.5f);
            // bend: the chest goes down toward it, the hand reaches for the grip
            var chest = ChestPart(c);
            float bend = Mathf.Clamp01((now - s.pickupAt61) / 0.5f);
            if (ik != null)
            {
                if (s.pickupAnchor61 == null) { s.pickupAnchor61 = new GameObject("RageEngine_Reach").transform; s.pickupAnchor61.position = hand.transform.position; s.pickupAnchor61.rotation = hand.transform.rotation; }
                s.pickupAnchor61.position = Vector3.Lerp(s.pickupAnchor61.position, grip + Vector3.up * 0.04f, 0.18f);
                s.pickupAnchor61.rotation = Quaternion.Slerp(s.pickupAnchor61.rotation, handle.transform.rotation, 0.15f);
                ik.SetHandAnchor(s.pickupSide61, s.pickupAnchor61); ik.SetHandState(s.pickupSide61, true, true);
            }
            float reach = (hand.transform.position - grip).magnitude;
            if (reach < 0.22f || reach < 0.4f && now - s.pickupAt61 > 1.6f)
            {
                s.lastGrabbed = it; s.lastGrabTime = now;
                { if (On("pickup.grab")) try { hand.Grab(handle, true); } catch (System.Exception __ge) { Fail42("pickup.grab", __ge); } }
                Log($"{WhoIs(s)}: picks up the {it.data.id}");
                EndPickup61(s);
            }
        }

        void EndPickup61(NpcState s)
        {
            s.pickup61 = null;
            var ik = s.creature != null && s.creature.ragdoll != null ? s.creature.ragdoll.ik : null;
            if (ik != null && s.despUntil43 <= Time.time && !s.gunAiming60) Guard("pickup.ik", () => { ik.SetHandAnchor(s.pickupSide61, null); ik.SetHandState(s.pickupSide61, false, false); });
            if (s.pickupAnchor61 != null) { Object.Destroy(s.pickupAnchor61.gameObject); s.pickupAnchor61 = null; }
        }
    }
}
