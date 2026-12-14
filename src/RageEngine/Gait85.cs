// Rage Engine 0.85 - progressive balance and gait. This is a layer on top of the existing physical-state system
// (Posture.cs: s.balance, Steady/Unsteady/Stumbling/Down/GettingUp/Shaky, balance reflexes, stumbles, falls) - not a
// second controller. It reads how steady he is from everything that already feeds s.balance (hits, broken and cut
// legs, choking, dying, drunk, daze) plus his ongoing condition (leg damage, pain, blood loss, fatigue), and turns it
// into how he walks:
//   Normal      - untouched.
//   Unsteady    - small corrective side-steps now and then, a little sway in the chest and head, slightly slower.
//   Staggering  - irregular steps that pull him off his line, arms out, head lolling, clearly slower.
//   Severe      - big lurches and knee dips, emergency catches; running or turning hard can put him down.
//   Recovery    - after getting up or catching himself the sway dies away over a few seconds.
// A hurt leg gives him a limp: every step on it he dips toward that side.
// Each correction is picked from several (lurch left/right, back-step, catch-step forward, knee dip, chest twist)
// and never the same one twice in a row. Running makes it worse and harder to recover; men far from you are
// updated less often. It talks to RNAS through the Unbalanced / Staggered / Recovering tags, and stands aside for
// anything with priority - down, held, impaled, choking, mid-punch, the adrenaline rush.
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("NPCs", 2), ModOptionOrder(30)]
        [ModOption("Hurt men walk hurt", "Men who are hurt, dazed, bleeding or knocked off balance walk like it: they sway, side-step, stagger, limp on a bad leg, and can go down if they push it.", defaultValueIndex = 1)]
        public static bool gait85 = true;

        enum Gait85 { Normal, Unsteady, Staggering, Severe, Recovery }

        /// How unsteady he is, 0..1: this moment's balance plus what's wrong with him.
        static float Instability85(NpcState s)
        {
            float shaken = 1f - Mathf.Clamp01(s.balance);
            float legs = 0f;
            try { legs = 1f - Mathf.Min(LegStrength(s, Side.Left), LegStrength(s, Side.Right)); } catch { }
            float chronic = 0.45f * legs + 0.2f * Mathf.Clamp01(s.pain * painIntensity) + 0.25f * Mathf.Clamp01(s.daze) + 0.15f * s.fatigue
                            + (s.bleedRate > 1f ? 0.15f : 0f) + (1f - HpFrac(s.creature)) * 0.15f;
            if (Pumped(s)) chronic *= 0.4f;
            return Mathf.Clamp01(Mathf.Max(shaken, chronic * 0.85f));
        }

        void TickGait85(NpcState s, float dt)
        {
            if (!gait85) return;
            var c = s.creature; var rag = c.ragdoll;
            float now = Time.time;
            bool standing = rag.state == Ragdoll.State.Standing;
            // priority: other systems own him right now
            if (!standing || c.isKilled || s.knockedOut || s.impaled49 || s.stumbleUntil > 0f || s.punchPhase != 0 || now - s.heldAt49 < 1f || s.surrendered)
            { s.gaitSpeed85 = 1f; return; }
            float i = Instability85(s);
            var lvl = s.posture == Posture.Shaky ? Gait85.Recovery : i < 0.18f ? Gait85.Normal : i < 0.4f ? Gait85.Unsteady : i < 0.68f ? Gait85.Staggering : Gait85.Severe;
            if ((int)lvl != s.gait85)
            {
                s.gait85 = (int)lvl;
                if (debugLog) Log($"{WhoIs(s)}: gait {lvl} ({i:0.00})");
            }
            // RNAS: the state is told, it doesn't decide
            if (lvl == Gait85.Unsteady || lvl == Gait85.Staggering || lvl == Gait85.Severe) AddTag(s, Tag.Unbalanced, 0.6f, i);
            if (lvl == Gait85.Staggering || lvl == Gait85.Severe) AddTag(s, Tag.Staggered, 0.6f, i);
            if (lvl == Gait85.Recovery) AddTag(s, Tag.Recovering, 0.6f, 1f);
            s.gaitSpeed85 = lvl == Gait85.Severe ? 0.5f : lvl == Gait85.Staggering ? 0.68f : lvl == Gait85.Unsteady ? 0.88f : lvl == Gait85.Recovery ? 0.85f : 1f;
            if (lvl == Gait85.Normal && !LegHurt85(s)) return;

            // how far from you: near men every beat, far men rarely, very far not at all
            var pc = Player.local != null ? Player.local.creature : null;
            float d2 = pc != null ? (pc.transform.position - c.transform.position).sqrMagnitude : 0f;
            if (d2 > 40f * 40f) return;
            if (now < s.gaitNext85) return;
            float lod = d2 > 18f * 18f ? 2.5f : 1f;

            var pb = c.locomotion != null ? c.locomotion.physicBody : null;
            Vector3 v = pb != null ? Vector3.ProjectOnPlane(pb.velocity, Vector3.up) : Vector3.zero;
            float spd = v.magnitude;
            bool moving = spd > 0.4f, running = spd > 2.6f;
            Vector3 fw = moving ? v / spd : c.transform.forward, rt = Vector3.Cross(Vector3.up, fw);

            // limp: every step on the bad leg he dips toward it
            if (LegHurt85(s) && moving)
            {
                s.gaitNext85 = now + Mathf.Lerp(0.62f, 0.42f, Mathf.Clamp01(spd / 3f)) * lod;
                s.gaitSide85 = -s.gaitSide85; if (s.gaitSide85 == 0) s.gaitSide85 = 1;
                bool badLeft = LegStrength(s, Side.Left) < LegStrength(s, Side.Right);
                bool onBad = (s.gaitSide85 < 0) == badLeft;
                if (onBad)
                {
                    ShoveBodyQuiet(s, badLeft ? -rt : rt, 0.18f + 0.25f * i);
                    Loosen(s, badLeft ? RagdollPart.Type.LeftLeg : RagdollPart.Type.RightLeg, 0.45f, 0.25f);
                }
                if (lvl == Gait85.Normal) return;
            }
            else s.gaitNext85 = now + Random.Range(0.35f, 0.9f) * (lvl == Gait85.Severe ? 0.6f : lvl == Gait85.Staggering ? 0.8f : lvl == Gait85.Recovery ? 1.3f : 1.6f) * lod;

            // turning hard on bad balance: his feet don't keep up
            if (moving && s.gaitHeading85 != Vector3.zero && i > 0.35f && Vector3.Angle(s.gaitHeading85, fw) > 55f) MaybeStumble(s, s.gaitHeading85, 0.9f + i);
            s.gaitHeading85 = fw;

            float k = lvl == Gait85.Severe ? 1f : lvl == Gait85.Staggering ? 0.65f : lvl == Gait85.Unsteady ? 0.35f : 0.25f;
            if (running) k *= 1.4f;
            if (lvl == Gait85.Normal) return;

            // a correction - never the same one twice running
            int pick = Random.Range(0, 5); if (pick == s.gaitLast85) pick = (pick + 1 + Random.Range(0, 4)) % 5; s.gaitLast85 = pick;
            var chest = ChestPart(c);
            switch (pick)
            {
                case 0: ShoveBodyQuiet(s, -rt, 0.3f * k + 0.05f); break;                                                   // lurch left
                case 1: ShoveBodyQuiet(s, rt, 0.3f * k + 0.05f); break;                                                    // lurch right
                case 2: ShoveBodyQuiet(s, -fw, 0.22f * k + 0.05f); break;                                                  // back-step
                case 3: ShoveBodyQuiet(s, fw, 0.28f * k + 0.05f); break;                                                   // catch-step forward
                case 4: if (lvl >= Gait85.Staggering) Stagger(s, fw, BrainModuleHitReaction.PushBehaviour.Effect.StaggerLight, RagdollPart.Type.Torso); else ShoveBodyQuiet(s, Random.value < 0.5f ? rt : -rt, 0.2f * k); break;   // knee dip
            }
            // the upper body fights to stay over the feet
            if (chest != null && chest.physicBody != null) chest.physicBody.AddForce((Random.value < 0.5f ? rt : -rt) * (0.6f + 1.6f * k) + fw * Random.Range(-0.5f, 0.5f) * k, ForceMode.Impulse);
            Loosen(s, RagdollPart.Type.Head | RagdollPart.Type.Neck, 0.25f + 0.35f * k, 0.35f);
            if (lvl >= Gait85.Staggering) Loosen(s, ArmParts, 0.3f * k, 0.3f);
            // pushing it while badly off balance: he goes down
            if (lvl == Gait85.Severe && running && i > 0.8f && Random.value > s.balanceStability * 0.7f)          // 0.87: only pushing it hard on bad legs puts him down
            {
                AllowFallHurt(s, 1.5f); Fall(s, fw, 1.1f);
                Log($"{WhoIs(s)}: couldn't stay on his feet ({(running ? "running" : "staggering")})");
            }
        }

        static bool LegHurt85(NpcState s)
        {
            try { return Mathf.Min(LegStrength(s, Side.Left), LegStrength(s, Side.Right)) < 0.65f || s.legWounded; } catch { return false; }
        }
    }
}
