// Rage Engine 0.93 - what losing an organ does to him. Every way an organ goes - ripped out by hand, torn out by a
// punch-through, spilled from a wound, shot or stabbed through - comes here, so the rules are the same every time:
//   HEART   out or destroyed: dead, there and then.          BRAIN   destroyed: dead.
//   AORTA   bleeds out in seconds.                            TRACHEA  can't breathe: chokes, dead in ~10 s.
//   LUNG    one: drowning in blood - coughing, gasping, no wind, slower; dies in under a minute. Both: suffocates.
//   LIVER   massive bleeding: pale, weak, shock - dead in ~20 s.  SPLEEN  bleeds out in under a minute.
//   KIDNEY  one: doubled over, bleeding; both: shock, dead in ~40 s.
//   STOMACH / BOWEL  agony, doubled over, vomits blood, weak; two of them gone and he won't last.
//   ESOPHAGUS  gags, vomits blood.   PANCREAS / GALLBLADDER / BLADDER / ADRENAL / THYROID  pain and bleeding.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [System.Flags]
        internal enum Org93
        {
            None = 0, Heart = 1, LungR = 2, LungL = 4, Liver = 8, KidneyR = 16, KidneyL = 32, Spleen = 64, Stomach = 128,
            Bowel = 256, Aorta = 512, Brain = 1024, Trachea = 2048, Esophagus = 4096, Minor = 8192,
        }

        static Org93 Bit93(string name, NpcState s)
        {
            switch (name)
            {
                case "RE_Organ_Heart": return Org93.Heart;
                case "RE_Organ_Lung": return (s.organs93 & (int)Org93.LungR) != 0 ? Org93.LungL : Org93.LungR;   // a second "lung" from a wound is the other one
                case "RE_Organ_LungL": return Org93.LungL;
                case "RE_Organ_Liver": return Org93.Liver;
                case "RE_Organ_Kidney": return (s.organs93 & (int)Org93.KidneyR) != 0 ? Org93.KidneyL : Org93.KidneyR;
                case "RE_Organ_KidneyL": return Org93.KidneyL;
                case "RE_Organ_Spleen": return Org93.Spleen;
                case "RE_Organ_Stomach": return Org93.Stomach;
                case "RE_Organ_Intestine": case "RE_Organ_Colon": case "RE_Organ_Gut": case "RE_Organ_Appendix": return Org93.Bowel;
                case "RE_Organ_Aorta": return Org93.Aorta;
                case "RE_Organ_Brain": return Org93.Brain;
                case "RE_Organ_Trachea": return Org93.Trachea;
                case "RE_Organ_Esophagus": return Org93.Esophagus;
                default: return name != null && name.StartsWith("RE_Organ_") ? Org93.Minor : Org93.None;
            }
        }

        /// He will be dead in `seconds` (0 = now) unless he already is. Never shortened by a later, slower cause.
        void Die93(NpcState s, float seconds, string why)
        {
            var c = s.creature; if (c == null || c.isKilled) return;
            if (HasFx(s, Comp.SecondHeart93) && ((s.organs93 | s.organsHit93) & (int)Org93.Heart) != 0 && !s.secondHeartUsed93)
            {   // 0.93 serum: a second heart keeps him going a little longer, once
                s.secondHeartUsed93 = true; seconds = Mathf.Max(seconds, 18f);
                Log($"{WhoIs(s)}: Second Heart - still standing on borrowed time ({seconds:0}s)");
            }
            if (s.organDieAt93 > 0f && s.organDieAt93 <= Time.time + seconds) return;
            s.organDieAt93 = Time.time + seconds;
            s.finalKill = true;
            if (seconds <= 0.05f)
            {
                s.dying = false; AllowFallAlways(s, 6f);
                { if (On("kill")) try { c.Kill(); } catch (System.Exception __ge) { Fail42("kill", __ge); } }
            }
            else pendingKill49.Add((c, Time.time + seconds, LifeOf54(c)));
            Log($"{WhoIs(s)}: {why} - {(seconds <= 0.05f ? "dead" : $"dead in {seconds:0}s")}");
        }

        /// The organ is gone from him (out, torn loose, or hanging out of the wound).
        internal void OrganLost93(NpcState s, string name, string how)
        {
            if (s == null || s.creature == null || s.creature.isKilled) return;
            var o = Bit93(name, s); if (o == Org93.None) return;
            bool first = (s.organs93 & (int)o) == 0 || o == Org93.Minor || o == Org93.Bowel;
            s.organs93 |= (int)o;
            if (!first) return;
            var c = s.creature; var chest = ChestPart(c);
            s.pain = 1f;
            switch (o)
            {
                case Org93.Heart: Die93(s, 0f, $"heart {how}"); return;
                case Org93.Brain: Die93(s, 0f, $"brain {how}"); return;
                case Org93.Aorta: s.bleedRate += 6f * bleedingRate; Die93(s, Random.Range(3f, 5f), $"aorta {how}"); break;
                case Org93.Trachea: Suffocate93(s, Random.Range(8f, 12f), $"windpipe {how}"); break;
                case Org93.LungR: case Org93.LungL:
                    if ((s.organs93 & (int)(Org93.LungR | Org93.LungL)) == (int)(Org93.LungR | Org93.LungL)) Suffocate93(s, Random.Range(6f, 9f), "both lungs gone");
                    else { Drown93(s); Die93(s, Random.Range(35f, 55f), $"lung {how}"); }
                    break;
                case Org93.Liver: s.bleedRate += 2.5f * bleedingRate; s.shock = Mathf.Max(s.shock, 0.7f); Weak93(s, 0.55f); Die93(s, Random.Range(15f, 25f), $"liver {how}"); break;
                case Org93.Spleen: s.bleedRate += 1.6f * bleedingRate; Weak93(s, 0.7f); Die93(s, Random.Range(35f, 55f), $"spleen {how}"); break;
                case Org93.KidneyR: case Org93.KidneyL:
                    s.bleedRate += 1f * bleedingRate; Weak93(s, 0.75f);
                    if ((s.organs93 & (int)(Org93.KidneyR | Org93.KidneyL)) == (int)(Org93.KidneyR | Org93.KidneyL)) { s.shock = Mathf.Max(s.shock, 0.8f); Die93(s, Random.Range(30f, 45f), "both kidneys gone"); }
                    break;
                case Org93.Stomach: case Org93.Bowel:
                    s.bleedRate += 0.7f * bleedingRate; Weak93(s, 0.7f); BloodVomit93(s);
                    if ((s.organs93 & (int)Org93.Stomach) != 0 && (s.organs93 & (int)Org93.Bowel) != 0) Die93(s, Random.Range(50f, 80f), "gutted");
                    break;
                case Org93.Esophagus: s.bleedRate += 0.6f * bleedingRate; BloodVomit93(s); Speak(s, "choke"); break;
                default: s.bleedRate += 0.4f * bleedingRate; break;
            }
            if (chest != null) { StartClutch(s, chest, chest.transform.position + c.transform.forward * 0.1f, null, false, true); if (s.clutching) s.clutchUntil = Time.time + Random.Range(3f, 5f); }
            Scream(s, true);
            { if (On("agony")) try { Agony90(s); } catch (System.Exception __ge) { Fail42("agony", __ge); } }
            Log($"{WhoIs(s)}: {name.Replace("RE_Organ_", "")} {how}");
        }

        /// The organ is still in him but a bullet, blade or fist went through it.
        internal void OrganHit93(NpcState s, string name, string how)
        {
            if (s == null || s.creature == null || s.creature.isKilled || name == null) return;
            var o = Bit93(name, s); if (o == Org93.None) return;
            if ((s.organsHit93 & (int)o) != 0 && o != Org93.Minor) { s.bleedRate += 0.2f * bleedingRate; return; }
            s.organsHit93 |= (int)o;
            switch (o)
            {
                case Org93.Heart: s.bleedRate += 4f * bleedingRate; s.cantStand = true; Die93(s, Random.Range(1.5f, 3f), $"heart {how}"); break;   // a heart shot through stops
                case Org93.Brain: Die93(s, 0f, $"brain {how}"); break;
                case Org93.Aorta: s.bleedRate += 4f * bleedingRate; Die93(s, Random.Range(5f, 9f), $"aorta {how}"); break;
                case Org93.Trachea: Speak(s, "choke"); s.bloodInAirway = true; s.nextCoughTime = Time.time + 0.6f; break;
                case Org93.LungR: case Org93.LungL: Drown93(s); break;
                case Org93.Liver: s.bleedRate += 1.4f * bleedingRate; Weak93(s, 0.8f); break;
                case Org93.Spleen: s.bleedRate += 1f * bleedingRate; break;
                case Org93.Stomach: case Org93.Bowel: case Org93.Esophagus: s.bleedRate += 0.4f * bleedingRate; if (Random.value < 0.5f) BloodVomit93(s); break;
                default: s.bleedRate += 0.3f * bleedingRate; break;
            }
            Log($"{WhoIs(s)}: {name.Replace("RE_Organ_", "")} {how}");
        }

        // ------------------------------------------------------------------ how it shows
        void Drown93(NpcState s)
        {
            s.bloodInAirway = true; s.nextCoughTime = Time.time + Random.Range(0.5f, 1.2f);
            s.fatigue = 1f; s.breathless93 = true; Speak(s, "choke");
        }
        void Suffocate93(NpcState s, float seconds, string why)
        {
            Drown93(s); s.suffocating93 = true;
            var c = s.creature;
            var neck = c.ragdoll != null && c.ragdoll.headPart != null ? c.ragdoll.headPart.parentPart ?? c.ragdoll.headPart : null;
            if (neck != null) { StartClutch(s, neck, neck.transform.position, null, false, true); if (s.clutching) s.clutchUntil = Time.time + seconds; }
            SetMelee(s, false, Time.time + seconds);
            Die93(s, seconds, why);
        }
        static void Weak93(NpcState s, float k)
        {
            s.weak93 = Mathf.Min(s.weak93 <= 0f ? 1f : s.weak93, k);
            s.weakArmLUntil = Mathf.Max(s.weakArmLUntil, Time.time + 4f); s.weakArmRUntil = Mathf.Max(s.weakArmRUntil, Time.time + 4f);
        }
        void BloodVomit93(NpcState s)
        {
            s.nextBloodVomit93 = Time.time + Random.Range(0.4f, 1.2f);
        }

        /// 1 Hz-ish, from TickNpc42: the breathing, the blood coming up, the weakness.
        void TickOrgans93(NpcState s, float now)
        {
            if (s.organs93 == 0 && s.organsHit93 == 0) return;
            var c = s.creature; if (c == null || c.isKilled || now < s.organNext93) return;
            s.organNext93 = now + Random.Range(0.8f, 1.4f);
            var mouth = c.ragdoll != null && c.ragdoll.headPart != null ? c.ragdoll.headPart.transform : null;
            if (s.breathless93)
            {
                s.fatigue = 1f; s.exert54 = Mathf.Max(s.exert54, 0.9f);
                if (mouth != null && Random.value < (s.suffocating93 ? 0.8f : 0.4f)) { if (On("blood")) try { RageEngineScript.Blood(mouth); } catch (System.Exception __ge) { Fail42("blood", __ge); } }
                if (Random.value < 0.25f) Speak(s, "choke");
            }
            if (s.nextBloodVomit93 > 0f && now >= s.nextBloodVomit93)
            {
                s.nextBloodVomit93 = Random.value < 0.4f ? now + Random.Range(6f, 12f) : 0f;
                if (mouth != null) for (int i = 0; i < 3; i++) { if (On("blood")) try { RageEngineScript.Blood(mouth); } catch (System.Exception __ge) { Fail42("blood", __ge); } }
                Speak(s, "choke"); SetMelee(s, false, now + 1.2f);
            }
            if (s.weak93 > 0f && s.weak93 < 1f)
            {
                if (Random.value < 0.3f) { s.weakArmLUntil = Mathf.Max(s.weakArmLUntil, now + 1.5f); s.weakArmRUntil = Mathf.Max(s.weakArmRUntil, now + 1.5f); }
                s.daze = Mathf.Max(s.daze, (1f - s.weak93) * 0.5f);
            }
        }
    }
}
