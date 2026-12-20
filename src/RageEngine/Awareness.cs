// Rage Engine 0.19 / 0.90 - personality traits, flinching and pain on the face.
// 0.90: senses, hearing, eye tracking, idle life, relationships and surrender were cut (performance). The stimulus
// bus and the surrender hooks are kept as empty calls so the systems that still call them don't change.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    internal enum Stim : byte { Impact, Scream, Death, Clash, Gunshot, Explosion, NearMiss, Noise }

    public sealed partial class RageEngineScript
    {
        static void RollTraits(NpcState s)
        {
            var p = s.personality.type;
            float R(float a, float b) => Random.Range(a, b);
            s.trConfidence = Mathf.Clamp01((p == PersonalityType.Confident ? 0.75f : p == PersonalityType.Nervous ? 0.25f : p == PersonalityType.Aggressive ? 0.65f : 0.5f) + R(-0.2f, 0.2f));
            s.trAggression = Mathf.Clamp01((p == PersonalityType.Aggressive ? 0.8f : p == PersonalityType.Cautious ? 0.3f : p == PersonalityType.Nervous ? 0.35f : 0.5f) + R(-0.2f, 0.2f));
            s.trAwareness = Mathf.Clamp01((p == PersonalityType.Cautious ? 0.75f : p == PersonalityType.Nervous ? 0.7f : 0.5f) + R(-0.2f, 0.2f));
            s.trLoyalty = Mathf.Clamp01(R(0.2f, 0.9f));
            s.trPatience = Mathf.Clamp01((p == PersonalityType.Calm ? 0.75f : p == PersonalityType.Aggressive ? 0.25f : 0.5f) + R(-0.2f, 0.2f));
            s.trRisk = Mathf.Clamp01((p == PersonalityType.Aggressive || p == PersonalityType.Unpredictable ? 0.7f : p == PersonalityType.Cautious || p == PersonalityType.Nervous ? 0.25f : 0.5f) + R(-0.2f, 0.2f));
            if (s.brave) { s.trConfidence = Mathf.Min(1f, s.trConfidence + 0.2f); s.trRisk = Mathf.Min(1f, s.trRisk + 0.15f); }
            s.voicePitch = Random.Range(0.9f, 1.1f) * (IsFemale56(s.creature) ? 1.04f : 1f);
            s.guardStyle = Random.Range(0, 3);
            s.punchPrefJab = Random.Range(0.25f, 0.6f);
            s.idlePhase = Random.Range(0f, 10f);
        }

        internal static void Emit(Vector3 pos, float radius, Stim kind, Creature source = null, int tag = 0) { }
        void AlliesSeeHurt(NpcState s, float severity) { }
        bool WantsToSurrender(NpcState s) => false;
        void EnterSurrender(NpcState s) { }
        void TickSurrender(NpcState s, float now) { }
        void ExitSurrender(NpcState s) { s.surrendered = false; }
        void SurrenderBetrayed(NpcState s) { }
        static int CountBits(int v) { int n = 0; while (v != 0) { n += v & 1; v >>= 1; } return n; }

        void Flinch(NpcState s, Vector3 from, float amp)
        {
            var c = s.creature;
            if (c.ragdoll.state != Ragdoll.State.Standing || s.punchPhase != 0 || Pumped(s) || s.shocked || s.knockedOut) return;
            var head = c.ragdoll.headPart;
            if (head == null) return;
            Vector3 away = head.transform.position - from; away.y *= 0.3f;
            if (away.sqrMagnitude < 1e-4f) away = -c.transform.forward;
            away.Normalize();
            head.physicBody?.AddForce((away + Vector3.down * 0.25f) * (1.2f + 3f * amp), ForceMode.Impulse);
            var chest = ChestPart(c);
            chest?.physicBody?.AddForce(away * (0.8f + 2.2f * amp), ForceMode.Impulse);
            Loosen(s, RagdollPart.Type.Head | RagdollPart.Type.Neck | RagdollPart.Type.Torso, 0.3f + 0.3f * amp, 0.25f + 0.2f * amp);
            s.coreUntil = Mathf.Max(s.coreUntil, Time.time + 0.4f);
            if (amp > 0.6f && !RealWeapon(c, Side.Left) && !RealWeapon(c, Side.Right) && s.guardUntil <= 0f) RaiseGuard(s, head);
            if (amp > 0.85f) SetMelee(s, false, Time.time + 0.4f);
            if (debugLog && amp > 0.4f) Log($"{WhoIs(s)} flinches ({amp:0.00})");
        }

        static void RestoreEyes(NpcState s)
        {
            var c = s.creature;
            if (c == null || c.allEyes == null || s.eyeRest == null) return;
            for (int e = 0; e < c.allEyes.Count && e < s.eyeRest.Length; e++) if (c.allEyes[e] != null) c.allEyes[e].transform.localRotation = s.eyeRest[e];
            s.eyeRest = null;
        }

        void LateUpdateFaces()
        {
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                if (!s.active || s.faceSmr == null || s.faceShape < 0) continue;
                float w = s.creature.isKilled ? 0f : Mathf.Clamp01(s.pain * s.painSensitivity + TagIntensity(s, Tag.Fear) * 0.15f) * 100f;
                s.faceSmr.SetBlendShapeWeight(s.faceShape, Mathf.Lerp(s.faceSmr.GetBlendShapeWeight(s.faceShape), w, 0.1f));
            }
        }
    }
}
