// Rage Engine 0.56 - what each faction weapon does on a hit (on top of how it cuts):
//   Blackwake Saber   - deep cuts that keep bleeding
//   Briarhook Axe     - the hooked bit trips him when it catches a leg; the thorns tear
//   King's Oath       - every hit shakes his nerve
//   Iron Chancellor   - a solid blow knocks him off his feet
//   Observer's Edge   - the cut dulls him: slow, drowsy, sloppy
//   Redstone Glaive   - the long blade shoves him back a step
//   Ashen Talon       - a poisoned edge: wounds that will not close
//   Tidebreaker       - a thrust drives him back off balance
//   Azure Saber       - breaks his guard, so he can't parry for a moment
//   Khopesh           - the hook rips the weapon out of his hand (hit the arm or hand)
//   Sandworm Fang     - (0.57, Khar-Tib) the Dust-amber half blinds him for a moment; the worm teeth tear
//   Gutter Cleaver    - (0.57b, Outlaws) chops deep and knocks him back
//   Thornspine Spear  - (0.57b, Wildfolk) the barbs stay in: he bleeds and limps
//   Veilcutter        - (0.57b, The Eye) puts visions in his head
using ThunderRoad;
using UnityEngine;
using Effect = ThunderRoad.BrainModuleHitReaction.PushBehaviour.Effect;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static readonly object ThornSlow57 = new object();
        void Perk56(NpcState s, CollisionInstance hit, RagdollPart part, RagdollPart.Type t, float severity)
        {
            var c = s.creature;
            if (c == null || c.isKilled || s.ally) return;
            var col = hit.sourceCollider;
            var it = col != null ? col.GetComponentInParent<Item>() : null;
            if (it == null || it.data == null || it.data.id == null || !it.data.id.StartsWith("RE_") || !IsWeapon55(it.data.id)) return;
            float now = Time.time;
            if (now < s.perkAt56) return;                               // one swing = one effect
            var type = hit.damageStruct.damageType;
            bool sharp = type == DamageType.Slash || type == DamageType.Pierce;
            if (severity < 0.35f) return;                               // a graze does nothing extra
            Vector3 away = hit.impactVelocity.sqrMagnitude > 0.1f ? hit.impactVelocity.normalized : -hit.contactNormal;
            away.y = 0f; if (away.sqrMagnitude < 0.01f) away = -c.transform.forward; away.Normalize();
            bool standing = !c.isKilled && c.ragdoll != null && c.ragdoll.state != Ragdoll.State.Destabilized && c.ragdoll.state != Ragdoll.State.Inert;
            bool done = true;
            switch (it.data.id)
            {
                case "RE_Blackwake_Outlaw":
                    if (!sharp) { done = false; break; }
                    s.bleedRate += 0.35f * bleedingRate; break;
                case "RE_Briarhook_Wildfolk":
                    s.bleedRate += 0.15f * bleedingRate;
                    if (standing && Has(t, RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot) && severity > 0.6f)
                        Stagger(s, away, Effect.Destabilize, t);
                    break;
                case "RE_KingsOath_Eraden":
                    Morale51(s, 0.22f, "King's Oath"); break;
                case "RE_Chancellor_Eraden":
                    if (!standing) { done = false; break; }
                    Stagger(s, away, severity > 1.1f ? Effect.Destabilize : Effect.StaggerFull, t); break;
                case "RE_Observer_Eye":
                    if (!sharp) { done = false; break; }
                    Envenom(s, Tox.Sedative, 0.35f, part, hit.contactPoint); break;
                case "RE_Glaive_Rakta":
                    if (!standing) { done = false; break; }
                    Stagger(s, away, Effect.StaggerMedium, RagdollPart.Type.Torso); break;
                case "RE_AshenTalon_Rakta":
                    if (!sharp) { done = false; break; }
                    Envenom(s, Tox.Hemotoxin, 0.3f, part, hit.contactPoint); break;
                case "RE_Tidebreaker_Sentari":
                    if (!standing || type != DamageType.Pierce) { done = false; break; }
                    Stagger(s, away, severity > 1f ? Effect.Destabilize : Effect.StaggerMedium, RagdollPart.Type.Torso); break;
                case "RE_Azure_Sentari":
                    s.guardBreakUntil54 = Mathf.Max(s.guardBreakUntil54, now + 2.5f); s.nextDefense = now + 2.5f; break;
                case "RE_Khopesh_KharTib":
                {
                    var hand = Has(t, RagdollPart.Type.LeftArm | RagdollPart.Type.LeftHand) ? c.handLeft : Has(t, RagdollPart.Type.RightArm | RagdollPart.Type.RightHand) ? c.handRight : null;
                    if (hand == null || hand.grabbedHandle == null || severity < 0.6f) { done = false; break; }
                    var hh = hand;
                    { if (On("khopesh")) try { hh.UnGrab(false); } catch (System.Exception __ge) { Fail42("khopesh", __ge); } }
                    break;
                }
                case "RE_SandwormFang_KharTib":                                                 // 0.57: Dust-amber in the eyes, worm teeth tear
                    s.bleedRate += 0.25f * bleedingRate;
                    if (sharp && Has(t, RagdollPart.Type.Head | RagdollPart.Type.Neck | RagdollPart.Type.Torso))
                    {
                        s.eyesShutUntil = Mathf.Max(s.eyesShutUntil, now + 3f); UpdateVision(s);
                        SetMelee(s, false, now + 1.2f); s.lookAt = c.transform.position + Vector3.down; s.lookUntil = now + 1.5f;
                        { if (On("fang.later")) try { StartCoroutine56(3.1f, () => { if (s.creature == c) UpdateVision(s); }); } catch (System.Exception __ge) { Fail42("fang.later", __ge); } }
                    }
                    break;
                case "RE_GutterCleaver_Outlaw":                                                 // 0.57b: chops deep, knocks him back
                    s.bleedRate += 0.4f * bleedingRate;
                    if (standing) Stagger(s, away, severity > 1f ? Effect.StaggerFull : Effect.StaggerMedium, t);
                    break;
                case "RE_Thornspine_Wildfolk":                                                  // 0.57b: barbs stay in: bleeds and limps
                    if (type != DamageType.Pierce) { done = false; break; }
                    s.bleedRate += 0.3f * bleedingRate;
                    { var cc = c; Guard("thorn.slow", () => { cc.locomotion.globalMoveSpeedMultiplier.Remove(ThornSlow57); cc.locomotion.globalMoveSpeedMultiplier.Add(ThornSlow57, 0.65f); });
                      StartCoroutine56(7f, () => Guard("thorn.slow.off", () => { if (cc != null) cc.locomotion.globalMoveSpeedMultiplier.Remove(ThornSlow57); })); }
                    break;
                case "RE_Veilcutter_Eye":                                                       // 0.57b: visions
                    if (!sharp) { done = false; break; }
                    ApplyCompound(s, Comp.Hallucinatory, 0.4f, hit.contactPoint);
                    break;
                default: done = false; break;
            }
            if (done)
            {
                s.perkAt56 = now + 0.8f; Log($"{WhoIs(s)}: {it.data.displayName} effect");
                // 0.57: you feel it land - a kick in the hand and the weapon's own sound
                var hh = it.mainHandler; if (hh != null && hh.creature != null && hh.creature.isPlayer) Haptics.Pulse(hh.side, 0.8f, 2);
                string snd = it.data.id == "RE_Chancellor_Eraden" || it.data.id == "RE_Khopesh_KharTib" ? "NRE_MetalBang"
                           : it.data.id == "RE_Tidebreaker_Sentari" || it.data.id == "RE_Glaive_Rakta" ? "NRE_HeavyImpact"
                           : it.data.id == "RE_Observer_Eye" || it.data.id == "RE_AshenTalon_Rakta" || it.data.id == "RE_KingsOath_Eraden" ? "NRE_Fuse"
                           : it.data.id == "RE_SandwormFang_KharTib" || it.data.id == "RE_Thornspine_Wildfolk" ? "NRE_BoneCrunch"
                           : it.data.id == "RE_Veilcutter_Eye" ? "NRE_Fuse" : it.data.id == "RE_GutterCleaver_Outlaw" ? "NRE_HeavyImpact" : "NRE_GoreTear";
                Sfx.PlayAt(snd, hit.contactPoint, 0.55f);
            }
        }
    }
}
