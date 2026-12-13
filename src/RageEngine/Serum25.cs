// Rage Engine 0.25.3 - serums that just work, and you can SEE them working.
//   EYE COLOUR    every serum, super serum, custom serum, toxin and the Loyalty Serum tints the NPC's eyes while it
//                 is in him (super serum > custom serum > toxin > serum > loyalty). It goes back when it wears off.
//   STATUS MARK   a small glowing marker above his head in the same colour, pulsing while it works. The moment a
//                 needle (or an oiled blade) gets it into him the marker flares and a puff of that colour comes off
//                 the injection site. Option: Serums > Status indicators.
//   REGENERATION  Night Soldier, Hero X and Phoenix really regenerate: step by step the spine, broken legs and arms,
//                 ribs, bleeding, jaw/nose/eyes heal (a green flash at the spot), then the blood and bruises clear
//                 and he gets back up. While a regenerating serum is in him his spine can't be broken.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static readonly Color AllyEyes = new Color(0.3f, 0.75f, 1f);
        static readonly Dictionary<int, Material> puffMats = new Dictionary<int, Material>();
        static readonly Color RegenGreen = new Color(0.35f, 1f, 0.45f);

        // ------------------------------------------------------------------ injection moment
        void MarkInjected(NpcState s, Color col, Vector3 site)
        {
            if (s == null || s.creature == null) return;
            col.a = 1f;
            s.injectColor = col;
            s.injectFlashUntil = Time.time + 1.2f;
            if (bioIndicators) { if (On("inject.puff")) try { Puff(site, col, 14, 0.35f); } catch (System.Exception __ge) { Fail42("inject.puff", __ge); } }
        }

        /// One-shot puff of glowing particles (cleans itself up).
        static void Puff(Vector3 at, Color col, int count, float speed)
        {
            if (Application.platform == RuntimePlatform.Android) return;          // 0.28.3: no runtime particles on Quest (crash)
            var go = new GameObject("RageEngine_Puff");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.duration = 0.3f; main.loop = false; main.startLifetime = 0.7f; main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f); main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.maxParticles = count; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.04f;
            // 0.26: the colour is in the material too - on shaders that ignore particle colour the puff came out WHITE
            int pk = Mathf.RoundToInt(col.r * 15f) | Mathf.RoundToInt(col.g * 15f) << 4 | Mathf.RoundToInt(col.b * 15f) << 8;
            if (!puffMats.TryGetValue(pk, out var pm) || pm == null) puffMats[pk] = pm = GlowMat(new Color(col.r, col.g, col.b, 1f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = pm;
            ps.Emit(count);
            Object.Destroy(go, 2f);
        }

        // ------------------------------------------------------------------ what is in him right now
        static bool ActiveTint(NpcState s, float now, out Color col)
        {
            col = Color.white;
            Comp? x = null, other = null;
            foreach (var f in s.bioFx) { if (IsSerum(f.comp)) x = f.comp; else other = f.comp; }
            if (x.HasValue) { col = XEyes[(int)x.Value - (int)Comp.NightSoldier]; return true; }
            if (s.labUntil > now && !string.IsNullOrEmpty(s.labSerum)) { col = s.labColor.a > 0f ? s.labColor : Color.gray; return true; }
            if (s.tox >= 0 && s.tox < ToxColor.Length) { col = ToxColor[s.tox]; return true; }
            if (other.HasValue) { col = CompLiquid[(int)other.Value]; return true; }
            if (s.ally) { col = AllyEyes; return true; }
            return false;
        }

        internal static bool RegenActive(NpcState s)
        {
            if (s == null || xRegen <= 0f) return false;
            foreach (var f in s.bioFx) if (f.comp == Comp.NightSoldier || f.comp == Comp.HeroX || f.comp == Comp.Phoenix) return true;
            return false;
        }

        /// 0.57: what's in him can kill him (lethal poisons, killer serums) - he gets the skull.
        static bool Deadly57(NpcState s)
        {
            if (s.tox >= 0)
            {
                var t = (Tox)s.tox;
                if (t == Tox.Neurotoxin || t == Tox.Paralytic || t == Tox.Hemotoxin || t == Tox.Acid) return true;
            }
            foreach (var f in s.bioFx) if (f.comp == Comp.Rot || f.comp == Comp.Neurostatic || f.comp == Comp.MotorShutdown) return true;
            return false;
        }

        // ------------------------------------------------------------------ 0.1 s tick
        void TickSerum25(NpcState s, float now)
        {
            var c = s.creature;
            if (c == null) return;
            bool has = ActiveTint(s, now, out var col);
            if (c.isKilled) has = has && s.ally;                                           // a dead man's eyes go back
            // ---- eye colour
            float key = has ? Mathf.Round(col.r * 255f) * 65536f + Mathf.Round(col.g * 255f) * 256f + Mathf.Round(col.b * 255f) : -2f;
            if (key != s.eyeTintKey)
            {
                s.eyeTintKey = key;
                var cc = col; var orig = s.irisOrig;
                { if (On("eyetint")) try { c.SetColor(has ? new Color(cc.r, cc.g, cc.b, 1f) : orig, Creature.ColorModifier.EyesIris, true); } catch (System.Exception __ge) { Fail42("eyetint", __ge); } }
            }
            // ---- status marker
            bool flash = now < s.injectFlashUntil;
            bool want = bioIndicators && !c.isKilled && (has || flash) && c.ragdoll.headPart != null;
            if (!want) { if (s.fxMark != null) { Object.Destroy(s.fxMark); s.fxMark = null; } if (s.fxMarkMat56 != null) { Object.Destroy(s.fxMarkMat56); s.fxMarkMat56 = null; } }
            else
            {
                Color mc = flash ? s.injectColor : col;
                // 0.57: a 3D icon - a skull when what's in him can kill him, a drop for everything else
                bool deadly = !flash && Deadly57(s);
                if (s.fxMark != null && s.fxSkull57 != deadly && BoneModels.Get(deadly ? "RE_Icon_Skull" : "RE_Icon_Drop") != null) { Object.Destroy(s.fxMark); s.fxMark = null; }
                if (s.fxMark == null)
                {
                    var mesh = BoneModels.Get(deadly ? "RE_Icon_Skull" : "RE_Icon_Drop");
                    GameObject go;
                    if (mesh != null) { go = new GameObject("RageEngine_StatusMark"); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r0 = go.AddComponent<MeshRenderer>(); r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                    else { go = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(go.GetComponent<Collider>()); go.name = "RageEngine_StatusMark"; }
                    s.fxMark = go; s.fxSkull57 = deadly; s.fxIcon57 = mesh != null;
                }
                var mr = s.fxMark.GetComponent<MeshRenderer>();
                // 0.56: the marker owns ONE material and is recoloured in place. 0.55 destroyed and replaced the
                // (shared, cached) material every frame on the Quest while it was still being drawn - the injection crash.
                var want56 = new Color(mc.r, mc.g, mc.b, 1f);
                if (s.fxMarkMat56 == null) { s.fxMarkMat56 = new Material(GlowMat(want56)) { name = "RageEngine_StatusMark" }; s.fxMarkCol56 = want56; }
                else if (s.fxMarkCol56 != want56) { s.fxMarkCol56 = want56; var mm = s.fxMarkMat56; { if (On("mark.col")) try { BoneMesh.Recolour(mm, want56, 0.9f); } catch (System.Exception __ge) { Fail42("mark.col", __ge); } } }
                if (mr.sharedMaterial != s.fxMarkMat56) mr.sharedMaterial = s.fxMarkMat56;
                float pulse = flash ? 1.6f + 1.2f * (s.injectFlashUntil - now) : 1f + 0.22f * Mathf.Sin(now * 7f);
                if (now < s.regenGlowUntil) pulse *= 1.3f;
                s.fxMark.transform.position = c.ragdoll.headPart.transform.position + Vector3.up * (0.34f + 0.015f * Mathf.Sin(now * 2.2f));
                var cam = Camera.main;
                if (s.fxIcon57)
                {   // the model is real size (about 4 cm): it bobs and turns slowly to face you
                    s.fxMark.transform.localScale = Vector3.one * (1.15f + 0.12f * (pulse - 1f));
                    Vector3 toCam = cam != null ? Vector3.ProjectOnPlane(cam.transform.position - s.fxMark.transform.position, Vector3.up) : Vector3.forward;
                    if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.forward;
                    s.fxMark.transform.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up) * Quaternion.Euler(0f, 25f * Mathf.Sin(now * 1.3f), 0f);
                }
                else
                {
                    s.fxMark.transform.localScale = Vector3.one * 0.055f * pulse;
                    if (cam != null) s.fxMark.transform.rotation = Quaternion.LookRotation(s.fxMark.transform.position - cam.transform.position);
                }
            }
            // ---- regeneration
            if (!c.isKilled && RegenActive(s)) TickRegen25(s, now);
        }

        // ------------------------------------------------------------------ regeneration
        void TickRegen25(NpcState s, float now)
        {
            if (now < s.nextRegenStep) return;
            s.nextRegenStep = now + Mathf.Clamp(2.5f / Mathf.Max(0.3f, xRegen), 1f, 8f);
            var c = s.creature;
            var chest = ChestPart(c);
            Vector3 at = chest != null ? chest.transform.position : c.transform.position;
            string healed = null;

            if (s.spineBroken || s.paralysed)
            {
                s.spineBroken = s.paralysed = false;
                s.limpParts &= s.brokenParts;                                               // only genuinely broken limbs stay limp
                Guard("regen.spine", () => { c.locomotion.globalMoveSpeedMultiplier.Remove(InjuryHandler); RestoreMuscles(s); c.ragdoll.ResetPinForce(); if (s.limpParts != 0) MakeLimp(s, s.limpParts); });
                if (s.meleeOff) SetMelee(s, true, 0f);
                healed = "spine";
            }
            else if (s.brokenParts != 0 || s.limpParts != 0 || s.leftArmDead || s.rightArmDead)
            {
                var before = s.brokenParts | s.limpParts;
                bool la = s.leftArmDead, ra = s.rightArmDead;
                RestoreOneLimb(s);
                if ((s.brokenParts | s.limpParts) != before || la != s.leftArmDead || ra != s.rightArmDead)
                {
                    healed = "a broken limb";
                    var p = AnyPartOf(c, before & ~(s.brokenParts | s.limpParts));
                    if (p != null) at = p.transform.position;
                }
                else { s.brokenParts = 0; s.limpParts = 0; s.leftArmDead = s.rightArmDead = false; Guard("regen.pins", () => { RestoreMuscles(s); c.ragdoll.ResetPinForce(); }); healed = "his limbs"; }
            }
            else if (s.ribsBroken > 0) { s.ribsBroken = Mathf.Max(0, s.ribsBroken - 2); healed = "ribs"; { if (On("regen.rib")) try { c.locomotion.globalMoveSpeedMultiplier.Remove(RibHandler); } catch (System.Exception __ge) { Fail42("regen.rib", __ge); } } }
            else if (s.bleedRate > 0.02f || s.legWounded || s.throatCutUntil > now || s.gutImpaled)
            {
                s.bleedRate = 0f; s.bleedAccum = 0f; s.legWounded = false; s.throatCutUntil = 0f; s.gutImpaled = false; s.bloodInAirway = false;
                { if (On("regen.wounds")) try { c.locomotion.globalMoveSpeedMultiplier.Remove(WoundHandler); } catch (System.Exception __ge) { Fail42("regen.wounds", __ge); } }
                healed = "the wounds close";
            }
            else if (s.jawBroken || s.noseBroken || s.gouged != 0 || HasBlackEye(s))
            {
                if (s.jawBroken && c.jaw != null) c.jaw.localRotation = s.jawRest;
                s.jawBroken = s.jawTorn = false;
                Guard("regen.jaw", () => { var speak = c.brain.instance.GetModule<BrainModuleSpeak>(false); if (speak != null) speak.moveMouth = true; });
                s.noseBroken = false;
                if (s.gouged != 0) { if (On("regen.eyes")) try { RestoreGouged(s); } catch (System.Exception __ge) { Fail42("regen.eyes", __ge); } }
                System.Array.Clear(s.blackEye, 0, s.blackEye.Length);
                { if (On("regen.face")) try { HeadDeform.Restore(c); } catch (System.Exception __ge) { Fail42("regen.face", __ge); } }
                if (c.ragdoll.headPart != null) at = c.ragdoll.headPart.transform.position;
                healed = "the face";
            }
            else if (!s.regenClean)
            {
                // fully healed: the blood and bruises clear
                s.regenClean = true;
                Guard("regen.decals", () => { if (c.revealDecals != null) foreach (var d in c.revealDecals) if (d != null) d.Reset(); });
                { if (On("regen.skin")) try { SkinPaint.Restore(c); } catch (System.Exception __ge) { Fail42("regen.skin", __ge); } }
                foreach (var b in s.bruises) if (b.go != null) Object.Destroy(b.go);
                s.bruises.Clear(); s.bruiseSpots.Clear(); s.woundSpots.Clear(); s.swellCount = 0;
                ClearKnots(s);
                foreach (var g in s.boneMeshes) if (g != null) Object.Destroy(g);
                s.boneMeshes.Clear();
                healed = "the blood and bruises";
            }

            if (healed != null)
            {
                if (healed != "the blood and bruises") s.regenClean = false;
                s.pain = Mathf.Min(s.pain, 0.2f); s.shock = 0f; s.shockDeathAt = 0f; s.daze = 0f;
                s.regenGlowUntil = now + 0.8f;
                if (bioIndicators) { if (On("regen.puff")) try { Puff(at, RegenGreen, 18, 0.25f); } catch (System.Exception __ge) { Fail42("regen.puff", __ge); } }
                Log($"{WhoIs(s)}: REGENERATES - {healed}");
            }

            // a regenerating body gets back up
            bool clearRules = !s.spineBroken && !Has(s.brokenParts, LegParts);
            if (clearRules && (s.cantStand || s.bioSetCantStand) && !s.knockedOut && s.tox < 0) { s.cantStand = false; s.bioSetCantStand = false; s.buckleLegs = 0; }
            if (clearRules && !s.cantStand && !s.knockedOut && s.knockedOutUntil <= 0f && c.ragdoll.state != Ragdoll.State.Standing && s.tox < 0)
            {
                s.stayDown = 0f;
                Guard("regen.getup", () => { SetCancelGetUp(s, false); c.locomotion.allowMove = true; if (c.ragdoll.state == Ragdoll.State.Inert) c.ragdoll.SetState(Ragdoll.State.Destabilized); });
            }
        }

        static bool HasBlackEye(NpcState s) { foreach (var e in s.blackEye) if (e > 0) return true; return false; }

        static RagdollPart AnyPartOf(Creature c, RagdollPart.Type t)
        {
            if (t == 0 || c.ragdoll == null) return null;
            foreach (var p in c.ragdoll.parts) if (p != null && Has(t, p.type)) return p;
            return null;
        }

        /// From Gore: a regenerating body's spine doesn't break - it cracks and he shrugs it off.
        bool SpineShrug(NpcState s, RagdollPart part, Vector3 point)
        {
            if (!RegenActive(s)) return false;
            if (Time.time < s.nextSpineShrug) return true;
            s.nextSpineShrug = Time.time + 1.5f;
            Sfx.PlayAt("NRE_BoneCrunch", point, 0.7f);
            s.pain = Mathf.Min(1f, s.pain + 0.3f);
            { if (On("shrug")) try { Stagger(s, part.transform.position - point, BrainModuleHitReaction.PushBehaviour.Effect.StaggerMedium, part.type); } catch (System.Exception __ge) { Fail42("shrug", __ge); } }
            if (bioIndicators) { if (On("shrug.puff")) try { Puff(point, RegenGreen, 10, 0.2f); } catch (System.Exception __ge) { Fail42("shrug.puff", __ge); } }
            Log($"{WhoIs(s)}: spine-breaking blow - the serum holds it together");
            return true;
        }
    }
}
