// Rage Engine 0.50 (0.90: lightning scars, ash, gravity slams, throat punches and wave music were cut)
//   FIRE         burning NPCs try to put themselves out - patting, staggering, dropping to roll. Most manage it; slow,
//                weak, drunk or badly hurt ones don't. Burns leave char on the skin.
//   BRAIN        head hits add up. A damaged brain is slower and dumber: pauses, forgets to attack, stumbles, confused face.
//   CONCUSSION   one huge head blow: a minute or two of drunk, dazed fighting.
//   TEETH        a real crack sound and more blood from the mouth.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        // ================================================================== settings


        [ModOptionCategory("NPCs", 2), ModOptionOrder(30)]
        [ModOption("Put out fires", "Burning NPCs try to put themselves out. Most manage it; slow, weak or badly hurt ones don't.", defaultValueIndex = 1)]
        public static bool putOutFire50 = true;

        [ModOptionCategory("NPCs", 2), ModOptionOrder(31)]
        [ModOption("Brain damage & concussions", "Head hits add up: a damaged brain fights slower and dumber. One huge blow = a concussion (drunk, dazed).", defaultValueIndex = 1)]
        public static bool brain50 = true;


        // ================================================================== Realism style: everything on, real pain
        internal static bool RealismOn => style == "realism";
        static void Realism50()
        {
            desperation = "3"; injuryEffects = "3"; rageMode = "all"; goreSource = "rage";
            ownBlood = bonesOutOpt = faceCaveOpt = knockouts = bruiseMarks = modSfx = modVoices = true;
            ripOrgans49 = punchThrough49 = true;
            putOutFire50 = brain50 = true;
            Guard("realism.ui", () =>
            {
                SetOptionUi44("Desperation", "3"); SetOptionUi44("Injury effects", "3"); SetOptionUi44("Mode", "all"); SetOptionUi44("Gore & blood from", "rage");
                foreach (var n in new[] { "Mod blood spray", "Bones through skin", "Face cave-in & skull bits", "Knockouts & passing out", "Bruise marks", "Mod sound effects", "Mod voices",
                                          "Rip organs out by hand", "Punch through chest", "Put out fires", "Brain damage & concussions" })
                    SetOptionUi44(n, true);
            });
            Debug.Log("[RageEngine] Realism style: every setting on, injury effects heavy, desperation intense, real pain");
        }

        // ================================================================== hits (from Rage42Hit)
        void Hit50(NpcState s, RagdollPart part, CollisionInstance hit, float severity)
        {
            var c = s.creature;
            if (c.isKilled || part == null) return;
            var t = part.type; var dt = hit.damageStruct.damageType; float now = Time.time;
            if (dt == DamageType.Energy) { s.energyAt50 = now; s.energyPt50 = hit.contactPoint; s.energyPart50 = part; s.energyBig50 = severity >= 0.5f; }
            if (RealismOn && severity >= 0.3f)                                                    // real pain: every solid hit really hurts
            {
                s.pain = Mathf.Min(1f, s.pain + 0.12f * Mathf.Clamp(severity, 0.3f, 2.5f));
                if (severity >= 1.2f) AddTag(s, Tag.Agony, 3f, 0.7f);
            }
            bool head = Has(t, RagdollPart.Type.Head);
            if (brain50 && head)
            {
                float add = dt == DamageType.Blunt ? 0.08f * Mathf.Clamp(severity, 0.2f, 3f) : dt == DamageType.Pierce ? 0.3f * Mathf.Clamp(severity, 0.5f, 2f) : 0.03f * severity;
                add /= Mathf.Max(0.7f, Tough33(s));
                s.brain50 = Mathf.Min(1f, s.brain50 + add);
                if (dt == DamageType.Blunt && severity >= 1.4f && now >= s.concussUntil50)
                {
                    s.concussUntil50 = now + Random.Range(60f, 120f);
                    s.drunk = Mathf.Max(s.drunk, 1.0f); s.daze = Mathf.Max(s.daze, 1.2f);
                    SetMelee(s, false, now + 2.5f);
                    Speak(s, "pain");
                    Log($"{WhoIs(s)}: CONCUSSED ({severity:0.0})");
                }
            }
            { if (On("jaw51")) try { Jaw51(s, part, hit, severity); } catch (System.Exception __ge) { Fail42("jaw51", __ge); } }
            if (severity >= 0.6f && !Has(t, RagdollPart.Type.Head)) { s.wounds51++; s.lastWoundPart51 = part; }
        }


        /// Teeth knocked out (Gore25/Gore26): the crack and more blood.
        internal void TeethFx50(NpcState s, Transform mouth, int n)
        {
            var c = s.creature; if (mouth == null) return;
            Sfx.Play("NRE_ToothCrack", mouth, 1f, Random.Range(0.95f, 1.1f));
            if (ExternalGore) return;
            { if (On("toothblood")) try { Spray28(mouth.position, c.transform.forward + Vector3.down * 0.35f, new Color(0.55f, 0.03f, 0.03f), 10 + n * 6, 1.6f); } catch (System.Exception __ge) { Fail42("toothblood", __ge); } }
            for (int i = 0; i < Mathf.Min(3, 1 + n / 2); i++) { if (On("blood")) try { RageEngineScript.Blood(mouth); } catch (System.Exception __ge) { Fail42("blood", __ge); } }
            Stamp(c, mouth.position - Vector3.up * 0.04f, 0.045f, "blood_drip", 0.95f);
            Stamp(c, mouth.position - Vector3.up * 0.09f, 0.06f, "blood_drip", 0.85f);
            s.bleedRate += 0.05f * n * bleedingRate;
        }

        // ================================================================== per NPC (from Tick43, every ~0.1 s)
        void Tick50(NpcState s, float now)
        {
            var c = s.creature;
            { if (On("fire50")) try { Fire50(s, now); } catch (System.Exception __ge) { Fail42("fire50", __ge); } }
            if (c.isKilled) return;
            // ---- brain damage / concussion: a dumber, slower fighter
            if (brain50 && (s.brain50 > 0.12f || now < s.concussUntil50))
            {
                bool conc = now < s.concussUntil50;
                float floor = Mathf.Max(s.brain50 * 0.6f, conc ? 0.55f : 0f);
                if (s.drunk < floor) s.drunk = floor;
                if (now >= s.nextDumb50)
                {
                    s.nextDumb50 = now + Random.Range(2.5f, 5f);
                    float k = Mathf.Max(s.brain50, conc ? 0.5f : 0f);
                    if (Random.value < k * 0.6f && c.ragdoll.state == Ragdoll.State.Standing && !s.impaled49)
                    {
                        SetMelee(s, false, now + Random.Range(1.2f, 2.8f) * (0.6f + k));
                        { if (On("face")) try { c.brain.instance?.GetModule<BrainModuleExpression>(false)?.SetFaceExpression(FaceAnimator.Expression.Confusion, 0, null); } catch (System.Exception __ge) { Fail42("face", __ge); } }
                        if (Random.value < 0.5f) ShoveBodyQuiet(s, Vector3.ProjectOnPlane(Random.onUnitSphere, Vector3.up).normalized, 0.35f);
                        if (Random.value < 0.3f) Speak(s, "pain");
                    }
                }
            }
        }

        // ================================================================== fire
        static Burning BurningOf(Creature c)
        {
            var list = c.Statuses;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++) if (list[i] is Burning b) return b;
            return null;
        }

        void Fire50(NpcState s, float now)
        {
            var c = s.creature;
            object b = StatusNamed53(c, "Burning");                                   // 0.53: by type name - works on this game version
            bool lit = b != null && Get53(b, "isIgnited", true);
            if (lit)
            {
                if (s.fireAt50 <= 0f) s.fireAt50 = now;
                s.burnTime50 += 0.1f;
                if (!ExternalGore && now >= s.nextChar50 && s.charMarks50 < 16)
                {
                    s.nextChar50 = now + Random.Range(0.6f, 1.3f);
                    var parts = c.ragdoll.parts; var rp = parts[Random.Range(0, parts.Count)];
                    if (rp != null) { Stamp(c, rp.transform.position + Random.insideUnitSphere * 0.05f, Random.Range(0.09f, 0.16f), "char", 0.95f); s.charMarks50++; }
                }
            }
            if (c.isKilled)
            {
                return;
            }
            if (!lit)
            {
                if (s.fireAt50 > 0f) { s.fireAt50 = 0f; s.fireDecided50 = false; if (s.despPose43 == 6) s.despUntil43 = now; }
                return;
            }
            if (!putOutFire50 || s.knockedOut || s.passedOut || s.impaled49) return;
            // every few seconds he gets another go at it: quick, strong, healthy men usually manage; the weak, drunk,
            // blinded and badly hurt often don't - and the fire keeps sticking to them
            if (!s.fireDecided50 || now >= s.fireOutAt50 + 0.5f && !s.fireWins50)
            {
                s.fireDecided50 = true;
                float chance = 0.5f + 0.3f * HpFrac(c) + (s.will44 ? 0.1f : 0f) + (Tank(s) ? 0.1f : 0f) - Mathf.Min(0.4f, s.drunk * 0.3f) - (s.blind42 ? 0.2f : 0f) - Mathf.Min(0.3f, s.brain50 * 0.4f);
                s.fireWins50 = Random.value < Mathf.Clamp(chance, 0.15f, 0.9f);
                s.fireOutAt50 = now + Random.Range(2f, 4f) / Mathf.Max(0.5f, HpFrac(c) + 0.3f);
                s.fireRoll50 = s.fireWins50 && Random.value < 0.3f;
                FearVoice49(s, true);
                Log($"{WhoIs(s)}: ON FIRE - {(s.fireWins50 ? (s.fireRoll50 ? "drops and rolls" : "beats it out") : "can't get it out")}");
            }
            if (s.fireRoll50)
            {
                if (c.ragdoll.state == Ragdoll.State.Standing) { AllowFall(s, 3f); { if (On("drop")) try { c.ragdoll.SetState(Ragdoll.State.Destabilized); } catch (System.Exception __ge) { Fail42("drop", __ge); } } }
                var ch = ChestPart(c); if (ch != null && ch.physicBody != null) ch.physicBody.angularVelocity += c.transform.forward * 0.6f;
            }
            else if (c.ragdoll.state == Ragdoll.State.Standing)
            {
                if (s.despUntil43 < now + 0.2f) Gesture43(s, 6, 0.8f);                      // beating at the flames
                if (Random.value < 0.35f) ShoveBodyQuiet(s, Vector3.ProjectOnPlane(Random.onUnitSphere, Vector3.up).normalized, 0.6f);   // moving, staggering about
                if (Random.value < 0.1f) SetMelee(s, false, now + 0.6f);
            }
            if (now >= s.nextFearVoice49) FearVoice49(s);
            if (s.fireWins50 && now >= s.fireOutAt50)
            {
                { if (On("putout")) try { ClearStatus53(c, b); } catch (System.Exception __ge) { Fail42("putout", __ge); } }
                s.fireAt50 = 0f; s.fireDecided50 = false;
                if (s.despPose43 == 6) s.despUntil43 = now;
                Log($"{WhoIs(s)}: put the fire out");
            }
        }
    }
}
