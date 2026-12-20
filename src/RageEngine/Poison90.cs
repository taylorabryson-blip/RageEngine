// Rage Engine 0.90 - poison you can see. A toxin in the blood (a coated blade, a toxin oil) or a harmful serum
// (Neurostatic, Verdant, Hallucinatory, Motor Shutdown, Rot) turns the veins dark: they show first round the
// wound or the needle, then spread out over the body part by part, up the neck and into the face. While it works on
// him he fits: hands and head jerk, the body seizes, his face twists - harder the further it has spread.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        const int PoisonMarks90 = 14;

        static bool Harmful90(Comp c) => c == Comp.Neurostatic || c == Comp.Verdant || c == Comp.Hallucinatory || c == Comp.MotorShutdown || c == Comp.Rot;

        /// Where it went in (and how strong it is), or false if nothing poisonous is in him.
        static bool Poisoned90(NpcState s, out RagdollPart site, out Vector3 local, out float strength)
        {
            site = null; local = Vector3.zero; strength = 0f;
            if (s.tox >= 0) { site = s.toxPart; local = s.toxLocal; strength = Mathf.Clamp(s.toxDose, 0.4f, 1.5f); }
            foreach (var f in s.bioFx)
                if (Harmful90(f.comp))
                {
                    if (site == null) { site = s.bioSite; local = s.bioSiteLocal; }
                    strength = Mathf.Max(strength, Mathf.Clamp(f.dose, 0.4f, 1.5f));
                }
            return strength > 0f;
        }

        void TickPoison90(NpcState s, float now)
        {
            var c = s.creature;
            if (c == null || c.ragdoll == null || c.ragdoll.parts == null) return;
            if (!Poisoned90(s, out var site, out var local, out float k)) return;
            if (site == null) site = ChestPart(c);
            if (site == null) return;
            // ---- the veins: a new patch every second or two, spreading out from where it went in
            if (!ExternalGore && now >= s.poisonShow90 && s.poison90 < PoisonMarks90)
            {
                s.poisonShow90 = now + Random.Range(0.9f, 1.8f) / k;
                Vector3 origin = site.transform.TransformPoint(local);
                Vector3 at; float r;
                if (s.poison90 < 1f) { at = origin; r = 0.07f; }
                else
                {
                    // the next part out: the nearest one to the spot that the spread hasn't reached yet
                    float reach = 0.2f + 0.09f * s.poison90;
                    RagdollPart pick = null; float best = float.MaxValue;
                    foreach (var p in c.ragdoll.parts)
                    {
                        if (p == null || p.isSliced) continue;
                        float d = (p.transform.position - origin).magnitude + Random.Range(0f, 0.12f);
                        if (d > reach) continue;
                        float score = Mathf.Abs(d - reach * 0.75f);
                        if (score < best) { best = score; pick = p; }
                    }
                    if (pick == null) pick = site;
                    at = pick.transform.position + Random.insideUnitSphere * 0.05f;
                    r = Random.Range(0.08f, 0.12f);
                    // late on it reaches the neck and the face
                    if (s.poison90 >= PoisonMarks90 - 4 && c.ragdoll.headPart != null && Random.value < 0.5f) { at = c.ragdoll.headPart.transform.position + Random.insideUnitSphere * 0.04f; r = 0.07f; }
                }
                { if (On("poison.veins")) try { Stamp(c, at, r, "poison_veins", Mathf.Lerp(0.55f, 0.9f, Mathf.Clamp01(k))); } catch (System.Exception __ge) { Fail42("poison.veins", __ge); } }
                s.poison90 += 1f;
            }
            // ---- fitting
            if (c.isKilled || s.knockedOut || Tank(s) || now < s.nextConvulse) return;
            float spread = Mathf.Clamp01(s.poison90 / PoisonMarks90);
            s.nextConvulse = now + Random.Range(1.4f, 3.2f) / (0.6f + spread);
            float amp = (0.25f + 0.6f * spread) * Mathf.Clamp(k, 0.5f, 1.3f);
            { if (On("poison.fit")) try
                {
                    Convulse(s, amp);
                    var head = c.ragdoll.headPart;
                    if (head != null && head.physicBody != null) head.physicBody.AddForce(Random.onUnitSphere * 1.6f * amp, ForceMode.VelocityChange);
                    Loosen(s, RagdollPart.Type.Head | RagdollPart.Type.Neck | RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm, 0.35f + 0.4f * amp, 0.3f + 0.3f * amp);
                    if (amp > 0.45f) SetMelee(s, false, now + 0.6f + amp);
                    c.brain.instance?.GetModule<BrainModuleExpression>(false)?.SetFaceExpression(FaceAnimator.Expression.Pain, 0, null);
                    if (spread > 0.35f && Random.value < 0.35f) Agony90(s);
                }
                catch (System.Exception __ge) { Fail42("poison.fit", __ge); } }
        }

        // ================================================================== 0.90: agony - a badly hurt man moans, groans and whimpers
        /// Real recorded agony (NRE_AgonyM / NRE_AgonyF), the pain voices if those didn't come with the build.
        internal static void Agony90(NpcState s)
        {
            if (!screaming || !modVoices || s.creature == null || s.creature.isKilled || Silent(s) || Time.time < s.nextScream) return;
            s.nextScream = Time.time + Random.Range(3f, 6f);
            bool female = IsFemale56(s.creature);
            string clip = (female ? "NRE_AgonyF" : "NRE_AgonyM");
            if (!Sfx.Has(clip)) clip = female ? "NRE_PainF" : "NRE_PainM";
            if (Sfx.Has(clip)) Sfx.Play(clip, Mouth(s.creature), 0.9f, s.voicePitch);
        }

        void TickAgony90(NpcState s, float now)
        {
            var c = s.creature;
            if (c.isKilled || s.knockedOut || s.passedOut || now < s.nextScream) return;
            bool bad = HasTag(s, Tag.Agony) || s.dismembered || s.pain > 0.8f || HpFrac(c) < 0.25f || (s.tox >= 0 && s.poison90 > 3f);
            if (!bad) return;
            if (Random.value < 0.35f) Agony90(s);
            else s.nextScream = now + Random.Range(1f, 2f);
        }
    }
}
