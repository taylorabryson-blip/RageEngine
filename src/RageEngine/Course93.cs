// Rage Engine 0.93 - every syringe has a course now, not a flat buff:
//   ONSET   the body takes the dose: super serums seize him for a second or two and he roars as it takes hold; veins in
//           the serum's colour bulge out from the needle.
//   COST    while it runs, the body pays: nosebleeds, eyes bleeding, twitches that drop his guard, frost breath, steam,
//           coughing blood, stumbles - each compound its own.
//   CRASH   how it ends: the overload serums can blow his heart if he's beaten low when they burn out (organ rules).
// New super serums: Second Heart, Hemophage, Feral, Glass Titan. New serums: Blood Boil, Marionette.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        enum Cost93 { None, Nosebleed, EyeBleed, Twitch, Stagger, Frost, Steam, CoughBlood, Seize, Gasp, Roar }
        enum Crash93Kind { None, Collapse, Heart, Exhausted }

        /// compound -> (running cost, seconds between, crash)
        static (Cost93 cost, float every, Crash93Kind crash) CourseOf93(Comp c)
        {
            switch (c)
            {
                case Comp.Neurostatic: return (Cost93.Twitch, 5f, Crash93Kind.None);
                case Comp.Verdant: return (Cost93.CoughBlood, 11f, Crash93Kind.None);
                case Comp.CryoSleep: return (Cost93.Frost, 2.5f, Crash93Kind.None);
                case Comp.AdrenalSurge: return (Cost93.Nosebleed, 9f, Crash93Kind.Exhausted);
                case Comp.Hallucinatory: return (Cost93.Gasp, 7f, Crash93Kind.None);
                case Comp.MotorShutdown: return (Cost93.Stagger, 6f, Crash93Kind.None);
                case Comp.NightSoldier: return (Cost93.EyeBleed, 14f, Crash93Kind.Collapse);
                case Comp.HeroX: return (Cost93.None, 0f, Crash93Kind.None);
                case Comp.AdrenalOverload: return (Cost93.Nosebleed, 8f, Crash93Kind.Heart);
                case Comp.Titan: return (Cost93.Stagger, 16f, Crash93Kind.Heart);
                case Comp.Phantom: return (Cost93.Nosebleed, 12f, Crash93Kind.Exhausted);
                case Comp.Phoenix: return (Cost93.Steam, 5f, Crash93Kind.None);
                case Comp.Ravager: return (Cost93.CoughBlood, 12f, Crash93Kind.Exhausted);
                case Comp.Overmind: return (Cost93.EyeBleed, 10f, Crash93Kind.Collapse);
                case Comp.Colossus: return (Cost93.Stagger, 18f, Crash93Kind.Heart);
                case Comp.IronSkin: return (Cost93.None, 0f, Crash93Kind.None);
                case Comp.Bloodhound: return (Cost93.Nosebleed, 20f, Crash93Kind.None);
                case Comp.Painless: return (Cost93.None, 0f, Crash93Kind.None);
                case Comp.StaticCharge: return (Cost93.Twitch, 6f, Crash93Kind.None);
                case Comp.Featherweight: return (Cost93.Stagger, 14f, Crash93Kind.None);
                case Comp.Rot: return (Cost93.CoughBlood, 9f, Crash93Kind.None);
                case Comp.DeepSleep: return (Cost93.None, 0f, Crash93Kind.None);
                case Comp.Juggernaut: return (Cost93.Stagger, 15f, Crash93Kind.Heart);
                case Comp.BerserkerKing: return (Cost93.Roar, 10f, Crash93Kind.Exhausted);
                case Comp.Wraith: return (Cost93.Twitch, 9f, Crash93Kind.Collapse);
                case Comp.Hivemind: return (Cost93.EyeBleed, 12f, Crash93Kind.Collapse);
                case Comp.BoneLord: return (Cost93.Seize, 14f, Crash93Kind.None);
                case Comp.Magnet: return (Cost93.Twitch, 10f, Crash93Kind.None);
                case Comp.Lazarus: return (Cost93.CoughBlood, 13f, Crash93Kind.Collapse);
                case Comp.GravityWell: return (Cost93.Nosebleed, 10f, Crash93Kind.Exhausted);
                case Comp.Mirror: return (Cost93.EyeBleed, 15f, Crash93Kind.None);
                case Comp.Vampire: return (Cost93.Gasp, 11f, Crash93Kind.Collapse);
                case Comp.Shockwave: return (Cost93.None, 0f, Crash93Kind.Exhausted);      // pays per blast (ShockCost93)
                case Comp.SecondHeart93: return (Cost93.Stagger, 20f, Crash93Kind.None);   // arrhythmia
                case Comp.Hemophage93: return (Cost93.None, 0f, Crash93Kind.None);         // pays in clots (below)
                case Comp.Feral93: return (Cost93.Roar, 9f, Crash93Kind.Exhausted);
                case Comp.GlassTitan93: return (Cost93.None, 0f, Crash93Kind.Heart);       // pays in bones (BrittleHit93)
                case Comp.BloodBoil93: return (Cost93.Steam, 2f, Crash93Kind.Collapse);
                case Comp.Marionette93: return (Cost93.Twitch, 1.6f, Crash93Kind.None);
            }
            return (Cost93.None, 0f, Crash93Kind.None);
        }

        static bool Super93(Comp c) => IsSerum(c);

        /// Every TickBio, for every active compound.
        void Course93(NpcState s, BioFx f, float t, float k, float dt, ref float tough, ref float pain, ref float balance, ref float speed, ref float dmgTaken,
                      ref float react, ref float painCap, ref float regen, ref float strength, ref float flinch, ref bool noQuit, ref bool angry)
        {
            var c = s.creature; float now = Time.time;
            var (cost, every, _) = CourseOf93(f.comp);
            // ---- onset
            if (!f.on93)
            {
                f.on93 = true; f.next93 = now + Mathf.Max(3f, every * Random.Range(0.6f, 1f));
                Veins93(s, CompLiquid[(int)f.comp], Super93(f.comp) ? 0.07f : 0.045f);
                if (Super93(f.comp))
                {   // it takes hold of him
                    Convulse(s, 0.45f); SetMelee(s, false, now + 1.6f);
                    s.onsetRoar93 = now + Random.Range(1.2f, 1.8f);
                    Log($"{WhoIs(s)}: {CompName[(int)f.comp]} takes hold - seizing");
                }
                else if (f.comp != Comp.DeepSleep && f.comp != Comp.Painless) { Speak(s, "pain"); }
            }
            if (s.onsetRoar93 > 0f && now >= s.onsetRoar93) { s.onsetRoar93 = 0f; Scream(s, true); }
            if (t < 20f && Random.value < 0.08f) Veins93(s, CompLiquid[(int)f.comp], Mathf.Min(0.12f, 0.04f + t * 0.004f));   // still spreading
            // ---- the new compounds
            switch (f.comp)
            {
                case Comp.SecondHeart93:
                    strength *= 1f + 0.3f * k; tough *= 1.2f; s.bleedRate = Mathf.Max(0f, s.bleedRate - 0.08f * dt); noQuit = true;
                    break;
                case Comp.Hemophage93:
                    tough *= 1.15f; flinch *= 0.7f;
                    if (s.bleedRate > 0.05f)
                    {
                        if (s.bleedRate > 0.25f) f.n93++;                                     // a real wound sealed - another clot
                        s.bleedRate *= 0.35f;
                        if (f.n93 >= 5 && f.stage == 0) { f.stage = 1; Stroke93(s); }
                    }
                    break;
                case Comp.Feral93:
                    strength *= 1f + 0.4f * k; speed *= 1.3f; painCap = 0f; flinch *= 0.4f; noQuit = true; angry = true; react *= 1.2f;
                    if (now >= f.next93 - every * 0.5f && Random.value < 0.2f) { if (On("feral")) try { Feral93(s); } catch (System.Exception __ge) { Fail42("feral", __ge); } }
                    break;
                case Comp.GlassTitan93:
                    strength *= 1f + 0.6f * k; tough *= 1.6f; dmgTaken *= 0.7f; speed *= 0.9f; balance *= 2f; flinch *= 0.3f; noQuit = true;
                    break;
                case Comp.BloodBoil93:
                {
                    float heat = Mathf.Clamp01(t / 30f) * k;
                    speed *= 1f + 0.15f * (1f - heat) - 0.4f * heat; react *= 1f - 0.4f * heat; balance *= 1f - 0.5f * heat;
                    s.drunk = Mathf.Max(s.drunk, 0.9f * heat); s.fatigue = Mathf.Max(s.fatigue, heat);
                    if (t > 32f / Mathf.Max(0.5f, k) && f.stage == 0) { f.stage = 1; s.cantStand = true; s.bioSetCantStand = true; Sink(s, now); Speak(s, "choke"); Log($"{WhoIs(s)}: heatstroke - collapses"); }
                    break;
                }
                case Comp.Marionette93:
                    react *= 0.6f; balance *= 0.7f;
                    if (Random.value < 0.15f) { if (On("marionette")) try { Jerk93(s, 1.5f + 2f * k); } catch (System.Exception __ge) { Fail42("marionette", __ge); } }
                    break;
            }
            // ---- the running cost
            if (cost != Cost93.None && now >= f.next93)
            {
                f.next93 = now + every * Random.Range(0.8f, 1.3f);
                { if (On("cost93")) try { Cost(s, cost); } catch (System.Exception __ge) { Fail42("cost93", __ge); } }
            }
        }

        /// From EndFx: how it ends.
        void Crash93(NpcState s, BioFx f)
        {
            var c = s.creature; if (c == null || c.isKilled) return;
            var (_, _, crash) = CourseOf93(f.comp);
            switch (crash)
            {
                case Crash93Kind.Collapse:
                    s.fatigue = 1f; AllowFall(s, 3f); Sink(s, Time.time); Speak(s, "pain");
                    Log($"{WhoIs(s)}: {CompName[(int)f.comp]} burns out - he collapses");
                    break;
                case Crash93Kind.Exhausted:
                    s.fatigue = 1f; s.exert54 = 1f; s.drunk = Mathf.Max(s.drunk, 0.5f); SetMelee(s, false, Time.time + 3f); Cost(s, Cost93.Nosebleed);
                    Log($"{WhoIs(s)}: {CompName[(int)f.comp]} burns out - spent");
                    break;
                case Crash93Kind.Heart:
                    if (HpFrac(c) < 0.3f && Random.value < 0.6f) { if (On("organs93")) try { OrganHit93(s, "RE_Organ_Heart", $"gave out ({CompName[(int)f.comp]} crash)"); } catch (System.Exception __ge) { Fail42("organs93", __ge); } }
                    else { s.fatigue = 1f; Cost(s, Cost93.Gasp); }
                    break;
            }
        }

        // ------------------------------------------------------------------ the pieces
        void Cost(NpcState s, Cost93 cost)
        {
            var c = s.creature; if (c == null || c.isKilled || s.knockedOut) return;
            var head = c.ragdoll != null ? c.ragdoll.headPart : null;
            float now = Time.time;
            switch (cost)
            {
                case Cost93.Nosebleed:
                    if (head != null) { Stamp(c, head.transform.position + head.transform.forward * 0.09f - head.transform.up * 0.02f, 0.025f, "blood_drip", 0.9f, false, 0f); { if (On("blood")) try { RageEngineScript.Blood(head.transform); } catch (System.Exception __ge) { Fail42("blood", __ge); } } }
                    s.wipeNose93 = now; break;
                case Cost93.EyeBleed: s.eyeBloodUntil = now + 6f; if (head != null) Stamp(c, head.transform.position + head.transform.forward * 0.08f + Vector3.up * 0.03f, 0.03f, "blood_drip", 0.85f, false, 0f); break;
                case Cost93.Twitch: Convulse(s, 0.2f); SetMelee(s, false, now + 0.6f); break;
                case Cost93.Stagger: s.stumbleUntil = now + 0.8f; s.stumbleDir = Random.insideUnitSphere; s.stumbleDir.y = 0f; SetMelee(s, false, now + 0.8f); { var ch = ChestPart(c); if (ch != null) { StartClutch(s, ch, ch.transform.position + c.transform.forward * 0.1f, null, false, false); if (s.clutching) s.clutchUntil = now + 1f; } } break;
                case Cost93.Frost: if (head != null) Puff(head.transform.position + head.transform.forward * 0.12f, new Color(0.85f, 0.95f, 1f), 8, 0.3f); break;
                case Cost93.Steam: Puff((head != null ? head.transform.position : c.transform.position + Vector3.up * 1.6f) + Vector3.up * 0.1f, new Color(0.95f, 0.95f, 0.95f), 10, 0.5f); break;
                case Cost93.CoughBlood: SpitBlood(s, 1); Speak(s, "choke"); break;
                case Cost93.Seize: Convulse(s, 0.4f); SetMelee(s, false, now + 1.2f); Sfx.Play("NRE_BoneCrunch", c.ragdoll.rootPart != null ? c.ragdoll.rootPart.transform : c.transform, 0.7f, 0.9f); break;
                case Cost93.Gasp: Speak(s, "choke"); s.fatigue = Mathf.Max(s.fatigue, 0.7f); break;
                case Cost93.Roar: Scream(s, true); break;
            }
        }

        /// Veins in a colour, out from where the needle went in.
        void Veins93(NpcState s, Color col, float r)
        {
            if (!bioVisuals || s.bioSite == null) return;
            var c = s.creature;
            Vector3 at = s.bioSite.transform.TransformPoint(s.bioSiteLocal) + Random.insideUnitSphere * r * 0.6f;
            col.a = 0.55f;
            SkinPaint.Paint(c, at, r, col, GoreTex.Pick("poison_veins") ?? TexGen.Bruise(), false, Random.Range(0f, 360f));
        }

        /// Hemophage: too many clots - one lets go in his head. An arm goes dead and he staggers.
        void Stroke93(NpcState s)
        {
            KillArm(s, Random.value < 0.5f ? Side.Left : Side.Right);
            s.daze = Mathf.Max(s.daze, 0.8f); s.drunk = Mathf.Max(s.drunk, 0.6f);
            Speak(s, "choke"); SetMelee(s, false, Time.time + 3f);
            Log($"{WhoIs(s)}: Hemophage - a clot breaks loose: stroke, an arm goes dead");
        }

        /// Feral: no weapons, and whoever is closest is the enemy.
        void Feral93(NpcState s)
        {
            var c = s.creature;
            foreach (var h in new[] { c.handLeft, c.handRight }) if (h != null && h.grabbedHandle != null) { var hh = h; Guard("feral.drop", () => hh.UnGrab(false)); }
            s.rushUntil = Mathf.Max(s.rushUntil, Time.time + 2f);
            Creature near = null; float nd = 2.5f * 2.5f;
            var pc = Player.local != null ? Player.local.creature : null;
            float pd = pc != null ? (pc.transform.position - c.transform.position).sqrMagnitude : float.MaxValue;
            for (int i = 0; i < MaxTracked; i++)
            {
                var o = pool[i];
                if (o == s || !o.active || o.creature == null || o.creature.isKilled) continue;
                float d = (o.creature.transform.position - c.transform.position).sqrMagnitude;
                if (d < nd && d < pd) { nd = d; near = o.creature; }
            }
            if (near != null) { var nn = near; Guard("feral.target", () => { if (c.brain != null) c.brain.currentTarget = nn; }); }
        }

        /// Marionette: an arm or leg jerks on its own.
        void Jerk93(NpcState s, float force)
        {
            var c = s.creature; if (c.ragdoll == null) return;
            foreach (var h in new[] { c.handLeft, c.handRight }) if (h != null && h.grabbedHandle != null && Random.value < 0.3f) { var hh = h; Guard("jerk.drop", () => hh.UnGrab(false)); }
            var parts = c.ragdoll.parts; if (parts == null || parts.Count == 0) return;
            for (int tries = 0; tries < 4; tries++)
            {
                var p = parts[Random.Range(0, parts.Count)];
                if (p == null || p.physicBody == null || !Has(p.type, ArmParts | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand)) continue;
                p.physicBody.AddForce(Random.onUnitSphere * force, ForceMode.VelocityChange);
                break;
            }
        }

        /// Shockwave: every blast costs him. The third bursts the veins in an arm.
        void ShockCost93(NpcState s, BioFx f)
        {
            f.n93++;
            Cost(s, Cost93.Nosebleed);
            s.stumbleUntil = Time.time + 0.6f;
            if (f.n93 == 3) { KillArm(s, Random.value < 0.5f ? Side.Left : Side.Right); Scream(s, true); Log($"{WhoIs(s)}: Shockwave - third blast bursts the veins in his arm"); }
        }

        /// Glass Titan: a heavy blunt hit snaps the bone.
        void BrittleHit93(NpcState s, RagdollPart part, Vector3 point, float speed, DamageType dt)
        {
            if (dt != DamageType.Blunt || speed < 3f || !HasFx(s, Comp.GlassTitan93)) return;
            if (LimbOf(part.type) == 0) return;
            { if (On("fracture")) try { Fracture(s, part, point, 1f, Random.value < 0.5f); } catch (System.Exception __ge) { Fail42("fracture", __ge); } }
            Sfx.Play("NRE_BoneCrunch", part.transform, 1f, 1.2f);
            Log($"{WhoIs(s)}: Glass Titan - the bone shatters");
        }
    }
}
