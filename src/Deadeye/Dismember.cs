// Deadeye - marked shots that take him apart.
//   LIMBS   Hit a hand-placed mark dead on (within 8 cm) and the arm or leg comes off with any weapon. Otherwise put enough marks
//           on one limb and hit them: a shotgun needs 1 mark, a blade 2, a pistol 3
//           (hands and feet: one fewer). Marks count for 4 seconds, so a fan of shots at one arm does it.
//   EYES    A marked shot to the eye shoots it out (with Rage Engine installed; without it, the shot still kills).
//   HEAD    A shotgun with a mark on his head blows it apart (Rage Engine's head pop; without it, his head comes off).
// The limb comes off through the game's own slicing, so Rage Engine adds its gore on top by itself.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(12)]
        [ModOption("Dismemberment", "Marked shots take limbs off, shoot eyes out, and a shotgun blows the head apart. Works with Rage Engine's gore.", defaultValueIndex = 1)]
        public static bool dismember = true;
    }

    internal static class Dismember
    {
        sealed class Tally { public int n; public float last; }
        static readonly Dictionary<RagdollPart, Tally> tally = new Dictionary<RagdollPart, Tally>();

        static bool Limb(RagdollPart.Type t) => (t & (RagdollPart.Type.LeftArm | RagdollPart.Type.RightArm | RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand
                                                   | RagdollPart.Type.LeftLeg | RagdollPart.Type.RightLeg | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot)) != 0;
        static bool Small(RagdollPart.Type t) => (t & (RagdollPart.Type.LeftHand | RagdollPart.Type.RightHand | RagdollPart.Type.LeftFoot | RagdollPart.Type.RightFoot)) != 0;

        /// What the player is fighting with: 2 = shotgun, 1 = other gun, 0 = blade or thrown thing.
        static int Weapon(bool gun)
        {
            var pc = Player.local != null ? Player.local.creature : null;
            var g = pc != null ? Guns.HeldGun(pc) : null;
            if (g != null && Guns.Pellets(g)) return 2;
            if (gun || g != null) return 1;
            return 0;
        }

        /// Called for every hit on one of your marks. Returns true if it took something off (the caller still deals its damage).
        internal static bool OnMarkedHit(Creature c, RagdollPart part, Vector3 contact, Vector3 dir, string spot, bool gun, bool precise = false, bool marked = true)
        {
            if (!DeadeyeScript.dismember || c == null || part == null) return false;
            int w = Weapon(gun);
            // the head: a shotgun blows it apart
            if (!marked && !Limb(part.type)) return false;                          // unmarked: only limbs
            if (w == 2 && (spot == "Head" || spot == "Eye" || spot == "Brain"))
                return HeadPop(c, contact, dir);
            // an eye: shot out
            if (spot == "Eye") return PopEye(c, contact);
            // limbs: enough marks on the same one and it's gone
            if (!Limb(part.type) || part.isSliced) return false;
            float now = Time.unscaledTime;
            if (!tally.TryGetValue(part, out var t) || now - t.last > 4f) tally[part] = t = new Tally();
            t.n++; t.last = now;
            // any gun - pistols too - takes a marked limb in one shot; unmarked it takes two (one for a hand or foot); a blade needs two marks
            int need = precise ? 1 : marked ? (w >= 1 ? 1 : 2 - (Small(part.type) ? 1 : 0)) : (2 - (Small(part.type) ? 1 : 0));
            if (t.n < Mathf.Max(1, need)) return false;
            tally.Remove(part);
            bool ok = false;
            DeadeyeScript.Guard("dismember.slice", () => { if (!part.sliceAllowed) part.sliceAllowed = true; ok = part.TrySlice(); });   // limbs only: let it come off
            if (ok) { Visuals.Impact(contact, DeadeyeScript.LethalColor(), 0.12f, 1f, -dir); Sfx.PlayAt("DE_Crit", contact, 1f, 0.8f); DeadeyeScript.Log($"marked shots took off his {part.type}"); }
            if (tally.Count > 64) tally.Clear();
            return ok;
        }

        // ------------------------------------------------------------------ Rage Engine, if it's installed (found by reflection, nothing required)
        static Type re; static FieldInfo reInst, reStates; static MethodInfo rePopEye, reHeadPop, reClutch, reBleed; static bool looked;
        static void Look()
        {
            if (looked) return; looked = true;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { re = a.GetType("RageEngine.RageEngineScript", false); } catch { }
                if (re != null) break;
            }
            if (re == null) { DeadeyeScript.Log("dismemberment: Rage Engine not found, using the game's own"); return; }
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            reInst = re.GetField("instance", all); reStates = re.GetField("byCreature", all);
            rePopEye = re.GetMethod("PopEye42", all); reHeadPop = re.GetMethod("HeadPop49", all);
            reClutch = re.GetMethod("StartClutch", all); reBleed = re.GetMethod("AddBleed62", all);
            DeadeyeScript.Log($"dismemberment: Rage Engine found (eyes {(rePopEye != null ? "yes" : "no")}, head pop {(reHeadPop != null ? "yes" : "no")})");
        }
        static bool RageState(Creature c, out object inst, out object state)
        {
            inst = state = null; Look();
            if (reInst == null || reStates == null) return false;
            inst = reInst.GetValue(null); if (inst == null) return false;
            var d = reStates.GetValue(inst) as IDictionary; if (d == null || !d.Contains(c)) return false;
            state = d[c]; return state != null;
        }

        /// A marked shot he lives through: the wound bleeds straight away and he grabs it (Rage Engine's own bleeding and clutch,
        /// so its gore - or the blood mod it hands gore to - shows it). Without Rage Engine the game's own blood is what you get.
        internal static void Wound(Creature c, RagdollPart part, Vector3 point, bool vital)
        {
            if (c == null || c.isKilled || part == null) return;
            if (!RageState(c, out var inst, out var st)) return;
            if (reBleed != null) DeadeyeScript.Guard("wound.bleed", () => reBleed.Invoke(inst, new object[] { st, part, point, vital ? 0.6f : 0.35f, vital }));
            if (reClutch != null && !(part.type == RagdollPart.Type.LeftHand || part.type == RagdollPart.Type.RightHand))
                DeadeyeScript.Guard("wound.clutch", () => reClutch.Invoke(inst, new object[] { st, part, point, null, false, false }));
        }

        static bool PopEye(Creature c, Vector3 contact)
        {
            if (rePopEye == null && looked) return false;
            if (!RageState(c, out var inst, out var st) || rePopEye == null || c.allEyes == null) return false;
            int best = -1; float bd = 0.06f;
            for (int i = 0; i < c.allEyes.Count; i++)
            {
                var e = c.allEyes[i]; if (e == null) continue;
                float d = Vector3.Distance(e.transform.position, contact);
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) return false;
            bool ok = false;
            DeadeyeScript.Guard("dismember.eye", () => { rePopEye.Invoke(inst, new object[] { st, best, false, "shot out in Deadeye" }); ok = true; });
            return ok;
        }

        static bool HeadPop(Creature c, Vector3 contact, Vector3 dir)
        {
            var head = c.ragdoll != null ? c.ragdoll.headPart : null; if (head == null) return false;
            if (RageState(c, out var inst, out var st) && reHeadPop != null)
            {
                bool ok = false;
                DeadeyeScript.Guard("dismember.headpop", () => { reHeadPop.Invoke(inst, new object[] { st, head, contact, dir }); ok = true; });
                if (ok) return true;
            }
            // no Rage Engine: the head comes off at the neck
            RagdollPart neck = null;
            foreach (var p in c.ragdoll.parts) if (p != null && p.type == RagdollPart.Type.Neck) { neck = p; break; }
            var cut = neck ?? head;
            bool sliced = false;
            DeadeyeScript.Guard("dismember.decap", () => sliced = cut.sliceAllowed && cut.TrySlice());
            return sliced;
        }
    }
}
