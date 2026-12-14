// Rage Engine 0.57 - Update 5 dodging, back. The game still has its dodge animations (back, sideways, and ducking or
// leaning away by how high the blow comes) and the code to pick one; it just hardly ever uses them now. Here a fighter
// who sees your weapon coming fast at him gets a chance to use one: ducks a high swing, leans out of a mid one, steps
// aside from a thrust or jumps back - the game's own move, picked by the game's own rules from your weapon's height
// and direction. Skilled men dodge more, tired, hurt, drunk or cornered men less, and never twice in a row.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("NPC AI", 3), ModOptionOrder(4)]
        [ModOption("Dodging (Update 5)", "Fighters who see your weapon coming duck under high swings, lean or step out of the way, or jump back - with the game's own dodge animations. Skilled men dodge more, tired and hurt men less.", defaultValueIndex = 1)]
        public static bool dodge57 = true;

        /// 10x a second for NPCs fighting you, from Smart47.
        bool Dodge57(NpcState s, float now)
        {
            if (!dodge57 || now < s.dodgeAt57 || s.def54 == null) return false;
            var c = s.creature;
            if (c.isKilled || s.knockedOut || s.passedOut || c.ragdoll.state != Ragdoll.State.Standing || s.cantStand || Has(s.brokenParts, LegParts) || s.lostLeg) return false;
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null) return false;
            var chest = ChestPart(c); Vector3 at = chest != null ? chest.transform.position : c.transform.position + Vector3.up * 1.2f;
            // your weapon (or fist) coming at him fast
            Vector3 v = Vector3.zero, p = Vector3.zero; bool seen = false;
            foreach (var h in new[] { pc.handLeft, pc.handRight })
            {
                if (h == null) continue;
                Vector3 hp = h.transform.position, hv = h.physicBody != null ? h.physicBody.velocity : Vector3.zero;
                var it = h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it != null && it.physicBody != null) { hv = it.physicBody.velocity; hp = it.transform.position + (it.flyDirRef != null ? it.flyDirRef.forward : it.transform.forward) * 0.35f; }
                // 0.86: a real swing or punch, close, coming at him - not your hands just moving near him (that set men
                // ducking over and over, sinking into the floor every time you got close)
                if (hv.magnitude < (it != null ? 4.5f : 5.5f) || (hp - at).sqrMagnitude > 1.4f * 1.4f || Vector3.Dot(hv.normalized, (at - hp).normalized) < 0.6f) continue;
                if (hv.sqrMagnitude > v.sqrMagnitude) { v = hv; p = hp; seen = true; }
            }
            if (!seen) return false;
            // he has to be looking your way to see it coming
            Vector3 look = c.centerEyes != null ? c.centerEyes.forward : c.transform.forward;
            if (Vector3.Dot(Vector3.ProjectOnPlane(look, Vector3.up).normalized, Vector3.ProjectOnPlane(p - at, Vector3.up).normalized) < 0.3f) return false;
            s.dodgeAt57 = now + 1.2f;                                                    // one decision per swing
            float skill = Mathf.Clamp01(s.prof43), tired = Mathf.Clamp01(s.exert54);
            float chance = 0.18f + 0.45f * skill - 0.35f * tired - 0.3f * Mathf.Clamp01(s.pain) - 0.4f * Mathf.Clamp01(s.drunk) - (s.wear44 * 0.3f);
            var t = s.personality != null ? s.personality.type : PersonalityType.Calm;
            if (t == PersonalityType.Nervous || t == PersonalityType.Cautious) chance += 0.08f;
            if (now - s.lastDodge57 < 2.5f) chance *= 0.3f;                              // not twice in a row
            if (Random.value > Mathf.Clamp(chance, 0f, 0.45f)) return false;
            var d = s.def54; bool done = false;
            Guard("dodge57", () =>
            {
                Vector3 cf = Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized, cr = Vector3.Cross(Vector3.up, cf);
                Vector3 cp = c.transform.position;
                if (!GroundAt65(cp - cf * 1.3f) || !GroundAt65(cp + cr * 1.1f) || !GroundAt65(cp - cr * 1.1f)) { done = false; return; }   // 0.65: no dodging off an edge
                bool en = d.dodgeEnabled, side = d.sideDodgeEnabled;
                var curve = d.dodgeChanceCurve; float spd = d.dodgeSpeed;
                d.dodgeEnabled = true; d.sideDodgeEnabled = true; d.nextAllowedDodgeTime = 0f;
                d.dodgeChanceCurve = Always59;                                            // 0.59: we already rolled the chance - the game's own roll on top made it rare
                if (spd < 1.15f) d.dodgeSpeed = Mathf.Lerp(1.1f, 1.35f, skill);           // quick enough to beat the blade
                // a high swing (head height) is aimed a touch higher, so the game picks its duck rather than a step back
                float head = c.ragdoll.headPart != null ? c.ragdoll.headPart.transform.position.y : at.y + 0.45f;
                float hy = at.y;                                                          // 0.86: no ducking - the game's duck sinks them into the floor; they lean or step instead
                d.TryToDodge(v, hy, (at - p).normalized);
                done = c.brain.isDodging;
                d.dodgeChanceCurve = curve; d.dodgeSpeed = spd;
                d.dodgeEnabled = en; d.sideDodgeEnabled = side;
                if (!done) { s.dodgeCheck59 = now + 0.15f; done = true; s.dodgeKind59 = p.y > at.y + 0.2f ? 1 : 0; }   // the animator starts it next frame - checked then
            });
            if (!done) return false;
            s.lastDodge57 = now; s.dodgeAt57 = now + Random.Range(1.2f, 2.2f);
            Exert54(s, 0.08f);
            Log($"{WhoIs(s)}: DODGES your swing ({(p.y > at.y + 0.25f ? "ducks" : p.y < at.y - 0.4f ? "jumps back" : "slips it")})");
            return true;
        }
    }
}
