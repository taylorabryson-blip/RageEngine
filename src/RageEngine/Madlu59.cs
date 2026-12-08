// Rage Engine 0.59 - for Blade & Sorcery 1.4 (the Madlu Update).
//   VOICES      Every line Rage Engine asks for is now the voice's own line. Nomad's voices have no "taunt", "pain" or
//               "choke" lines, so those asks played nothing - taunts were silent. They now use the closest real line
//               (a taunt is the voice's battle call, pain is its hurt cry, choking its grappled gasp). 1.4 loads
//               voices lazily, so a voice that isn't loaded yet is looked at again later instead of being remembered empty.
//   TAUNTS      An armed man brandishes his weapon at you while his free hand beckons you in; unarmed men beckon or
//               spread their arms. Gestures now move every frame, not 10x a second.
//   DODGING     The game's own dodge chance no longer cancels ours, high swings are read as head-height so the game
//               picks its duck, and a dodge that didn't start is tried once more as a plain step back.
//   HAND BREAKS Hold an arm or a leg and wrench it hard (or press the spell button, as before) and it snaps.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        // ================================================================== voices
        static readonly AnimationCurve Always59 = AnimationCurve.Constant(0f, 1f, 1f);
        static readonly Dictionary<string, string[]> Aliases59 = new Dictionary<string, string[]>
        {
            { "taunt", new[] { "enemyspotted", "attackmelee" } },
            { "pain", new[] { "hit" } },
            { "choke", new[] { "grappled", "muffled", "heavybreath" } },
            { "alert", new[] { "enemyspotted", "heardnoise" } },
            { "deathmuffled", new[] { "muffleddeath", "muffled" } },
        };

        /// The dialog id this voice really has for 'want' - the line itself if it has it, otherwise the closest one.
        /// null only if the voice has nothing close at all.
        internal static string Line59(BrainModuleSpeak speak, string want)
        {
            var vd = speak != null ? speak.voiceData : null;
            Aliases59.TryGetValue(want, out var alts);
            if (vd == null || vd.dialogs == null || vd.dialogs.Count == 0)
                return alts != null ? alts[Random.Range(0, alts.Length)] : want;                    // not loaded yet: every human voice has these
            foreach (var d in vd.dialogs) if (d != null && d.id != null && string.Equals(d.id, want, System.StringComparison.OrdinalIgnoreCase)) return d.id;
            if (alts == null) return null;
            int start = want == "taunt" ? (Random.value < 0.6f ? 0 : 1) : 0;                          // taunts: mostly the battle call, sometimes the war cry
            for (int k = 0; k < alts.Length; k++)
            {
                string a = alts[(start + k) % alts.Length];
                foreach (var d in vd.dialogs) if (d != null && d.id != null && string.Equals(d.id, a, System.StringComparison.OrdinalIgnoreCase)) return d.id;
            }
            return null;
        }

        // ================================================================== gestures every frame, armed taunt
        void Gestures59()
        {
            float now = Time.time;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.creature == null || s.creature.isKilled || s.despUntil43 <= now) continue;
                HoldGesture43(s, now);
                if (s.despPose43 == 7) Brandish59(s, now);
            }
        }

        /// Pose 7: the weapon hand raised and shaken at you, the free hand beckoning.
        void Brandish59(NpcState s, float now)
        {
            var c = s.creature; var ik = c.ragdoll.ik; var head = c.ragdoll.headPart;
            if (ik == null || head == null || s.despL43 == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd);
            foreach (var side in new[] { Side.Left, Side.Right })
            {
                if (Dead(s, side)) continue;
                var hand = Hand(c, side);
                if (hand == null || hand.grabbedHandle == null) continue;                               // the free hand beckons (HoldGesture43)
                float sg = side == Side.Left ? -1f : 1f;
                var a = side == Side.Left ? s.despL43 : s.despR43;
                float shake = Mathf.Sin(now * 13f) * 0.05f, pump = Mathf.Max(0f, Mathf.Sin(now * 4.5f)) * 0.1f;
                a.position = head.transform.position + Vector3.up * (0.05f + pump) + right * sg * 0.32f + fwd * (0.32f + shake);
                a.rotation = Quaternion.LookRotation(fwd + Vector3.up * 0.8f, -right * sg);
                ik.SetHandAnchor(side, a); ik.SetHandState(side, true, true);
            }
        }

        // ================================================================== dodge follow-up
        void DodgeCheck59(NpcState s, float now)
        {
            if (s.dodgeCheck59 <= 0f || now < s.dodgeCheck59) return;
            s.dodgeCheck59 = 0f;
            var c = s.creature; var d = s.def54;
            if (c == null || d == null || c.isKilled || c.brain == null) return;
            if (c.brain.isDodging) { Log($"{WhoIs(s)}: DODGES your swing ({(s.dodgeKind59 == 1 ? "ducks" : "slips it")})"); return; }
            Log($"{WhoIs(s)}: tried to dodge - no room"); return;                                   // 0.65: no blind step back (it walked men off ledges)
#pragma warning disable CS0162
            bool started = false;
            Guard("dodge59", () =>
            {
                bool en = d.dodgeEnabled; var curve = d.dodgeChanceCurve;
                d.dodgeEnabled = true; d.dodgeChanceCurve = Always59; d.nextAllowedDodgeTime = 0f;
                var pc = Player.local != null ? Player.local.creature : null;
                Vector3 from = pc != null ? pc.transform.position : c.transform.position - c.transform.forward;
                Vector3 dir = Vector3.ProjectOnPlane(c.transform.position - from, Vector3.up).normalized;
                var chest = ChestPart(c); float y = chest != null ? chest.transform.position.y : c.transform.position.y + 1.2f;
                d.TryToDodge(dir * 6f, y, dir);
                started = c.brain.isDodging;
                d.dodgeChanceCurve = curve; d.dodgeEnabled = en;
            });
            Log($"{WhoIs(s)}: {(started ? "jumps back from your swing" : "tried to dodge - no room to move")}");
#pragma warning restore CS0162
        }

        // ================================================================== bone breaks by hand
        /// A hard wrench on a limb you're holding: your hand moving fast against the part it hangs from.
        static bool Yank59(NpcState s, RagdollHand h, RagdollPart part, float now)
        {
            if (now - s.limbSnapUsed57 < 1.2f || h == null || h.physicBody == null || part == null) return false;
            int hi = h.side == Side.Left ? 0 : 1;
            if (now - s.limbGrabAt57[hi] < 0.25f) return false;                                          // a fresh grab isn't a wrench
            var parent = part.parentPart;
            Vector3 pv = parent != null && parent.physicBody != null ? parent.physicBody.velocity : Vector3.zero;
            Vector3 rel = h.physicBody.velocity - pv;
            float need = 3.4f * Mathf.Lerp(0.85f, 1.25f, Mathf.Clamp01(HpFrac(s.creature)));             // hurt men give way easier
            if (rel.magnitude < need) return false;
            // the pull has to work against the joint (bending or pulling it away), not just swing him along with you
            Vector3 joint = parent != null ? parent.transform.position : s.creature.transform.position + Vector3.up;
            Vector3 limb = part.transform.position - joint;
            if (limb.sqrMagnitude < 0.0001f) return false;
            float along = Vector3.Dot(rel.normalized, limb.normalized);
            return along > 0.35f || Mathf.Abs(along) < 0.55f;                                             // pulled out, or wrenched sideways
        }
    }
}
