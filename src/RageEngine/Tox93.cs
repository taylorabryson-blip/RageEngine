// Rage Engine 0.93 - four more oils.
//   CARDIOTOXIN (pink)    every cut strains his heart: the first makes it flutter (he gasps, clutches his chest), the
//                         second throws it out of rhythm (staggers, arms go weak, sweating pale), the third stops it.
//   CLOTTING   (dark red) his blood thickens and clots in his lungs: coughing, then gasping, on his knees, then he
//                         suffocates.
//   NECROSIS   (black)    the wound dies and the rot spreads out from it; after a while the limb it's in goes dead.
//   CAPSAICIN  (orange)   it gets in his eyes: they stream and shut, he paws at his face and swings blind.
// "Toxins can kill" off: the lethal ones stop short and wear off.
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        void TickTox93(NpcState s, Tox tox, float t, bool fx, float now, Vector3 wound)
        {
            var c = s.creature; var head = c.ragdoll.headPart; var chest = ChestPart(c);
            switch (tox)
            {
                case Tox.Cardiotoxin:
                {
                    int n = s.cardio93;
                    if (n >= 1 && s.toxStage < 1 && t > 1.5f)
                    {
                        s.toxStage = 1; Speak(s, "choke"); s.fatigue = Mathf.Max(s.fatigue, 0.6f);
                        if (chest != null) { StartClutch(s, chest, chest.transform.position + c.transform.forward * 0.1f, null, false, false); if (s.clutching) s.clutchUntil = now + 2f; }
                        Log($"{WhoIs(s)}: cardiotoxin - his heart flutters");
                    }
                    if (n >= 2 && s.toxStage < 2)
                    {
                        s.toxStage = 2; s.weakArmLUntil = s.weakArmRUntil = now + 20f;
                        Log($"{WhoIs(s)}: cardiotoxin - arrhythmia");
                    }
                    if (s.toxStage >= 2 && fx && Random.value < 0.35f) { s.stumbleUntil = now + 0.7f; s.stumbleDir = Random.insideUnitSphere; s.stumbleDir.y = 0f; SetMelee(s, false, now + 0.7f); Speak(s, "choke"); }
                    if (n >= 3 && s.toxStage < 3)
                    {
                        s.toxStage = 3;
                        if (toxinsKill) { if (On("organs93")) try { OrganHit93(s, "RE_Organ_Heart", "stopped by cardiotoxin"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } }
                        else { AllowFall(s, 3f); Sink(s, now); Log($"{WhoIs(s)}: cardiotoxin - collapses"); }
                    }
                    if (t > 60f) { s.cardio93 = 0; EndToxin(s, "the cardiotoxin wears off"); }
                    break;
                }
                case Tox.Clotting:
                    if (fx && t > 3f) { s.bloodInAirway = true; s.nextCoughTime = Mathf.Min(s.nextCoughTime > 0f ? s.nextCoughTime : float.MaxValue, now + Random.Range(0.6f, 1.6f)); }
                    if (t > 9f && s.toxStage < 1) { s.toxStage = 1; s.breathless93 = true; Speak(s, "choke"); Log($"{WhoIs(s)}: clotting - blood clotting in his lungs"); }
                    if (s.toxStage >= 1) { s.fatigue = 1f; SetMelee(s, false, now + 0.3f); if (fx && Random.value < 0.4f) SpitBlood(s, 1); }
                    if (t > 18f && s.toxStage < 2) { s.toxStage = 2; s.cantStand = true; Sink(s, now); var neck = PartOf(c, RagdollPart.Type.Neck); if (neck != null) StartClutch(s, neck, neck.transform.position, null, false, true); }
                    if (t > 30f && s.toxStage < 3) { s.toxStage = 3; if (toxinsKill) { if (On("organs93")) try { Die93(s, 0f, "suffocated - clotting"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } } }
                    if (!toxinsKill && t > 45f) { s.breathless93 = false; s.cantStand = false; EndToxin(s, "the clotting passes"); }
                    break;
                case Tox.Necrosis:
                    if (fx)
                    {
                        float r = Mathf.Min(0.14f, 0.02f + t * 0.004f);
                        { if (On("tox.paint")) try { SkinPaint.Paint(c, wound + Random.insideUnitSphere * r, r, new Color(0.08f, 0.07f, 0.04f, 0.6f), GoreTex.Pick("bruise_deep") ?? TexGen.Bruise(), false, Random.Range(0f, 360f)); } catch (System.Exception __ge) { Fail42("tox.paint", __ge); } }
                        if (Random.value < 0.3f) Stamp(c, wound + Random.insideUnitSphere * r * 0.5f, r * 0.5f, "torn_flesh", 0.7f);
                        s.pain = Mathf.Max(s.pain, 0.6f);
                    }
                    if (t > 16f && s.toxStage < 1 && s.toxPart != null)
                    {
                        s.toxStage = 1; var pt = s.toxPart.type;
                        if (Has(pt, RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand)) KillArm(s, Side.Left);
                        else if (Has(pt, RagdollPart.Type.RightArm | RagdollPart.Type.RightHand)) KillArm(s, Side.Right);
                        else if (Has(pt, LegParts)) { s.legWounded = true; s.buckleLegs |= LimbOf(pt); s.buckleUntil = float.MaxValue; }
                        else { s.bleedRate += 0.5f * bleedingRate; Weak93(s, 0.6f); }
                        Scream(s, true);
                        Log($"{WhoIs(s)}: necrosis - the {pt} is dead");
                    }
                    if (t > 40f) EndToxin(s, "the necrosis stops spreading");
                    break;
                case Tox.Capsaicin:
                    s.eyesShutUntil = now + 0.5f;
                    if (t < 25f)
                    {
                        if (head != null && fx)
                        {
                            if (Random.value < 0.5f) { StartClutch(s, head, head.transform.position + head.transform.forward * 0.08f, null, true, false); if (s.clutching) s.clutchUntil = now + 1.2f; }
                            { if (On("tox.paint")) try { SkinPaint.Paint(c, head.transform.position + head.transform.forward * 0.08f + Vector3.up * 0.03f, 0.05f, new Color(0.85f, 0.2f, 0.15f, 0.35f), TexGen.Bruise()); } catch (System.Exception __ge) { Fail42("tox.paint", __ge); } }
                            if (Random.value < 0.3f) Scream(s, false);
                        }
                        s.drunk = Mathf.Max(s.drunk, 0.35f);
                        if (fx && Random.value < 0.5f) SetMelee(s, false, now + 0.8f);      // he can't see what to hit
                    }
                    else EndToxin(s, "can see again");
                    break;
            }
        }
    }
}
