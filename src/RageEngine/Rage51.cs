// Rage Engine 0.51 (0.90: the NPC Spawner, NPC life moments, throat punches, slams and map rescue were cut)
//   HANGING JAWS     jaw hits add up; enough and the jaw breaks, more and it tears loose and hangs open, swinging.
//   KNIFE LINES      an NPC pulling a knife says something (voice-pack threat / taunt lines).
//   MORALE           terror toxins and hallucinogens break the weak: they run or come at you cornered.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ThunderRoad;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        // ================================================================== switches (modular)
        [ModOptionCategory("NPCs", 2), ModOptionOrder(41)]
        [ModOption("Keep NPCs standing", "Healthy NPCs stay on their feet (they only drop when dying or very low). Off = the game decides.", defaultValueIndex = 1)]
        public static bool keepStanding51 = true;

        [ModOptionCategory("NPC AI", 3), ModOptionOrder(1)]
        [ModOption("Smart NPCs", "Dodging, picking weapons up off the floor, telling each other where you are.", defaultValueIndex = 1)]
        public static bool smart51 = true;

        [ModOptionCategory("NPC AI", 3), ModOptionOrder(9)]
        [ModOption("Knife pulls", "Unarmed NPCs getting beaten pull a knife (and say something).", defaultValueIndex = 1)]
        public static bool knives51 = true;

        [ModOptionCategory("You", 4), ModOptionOrder(20)]
        [ModOption("Chokes", "Hold his throat to choke him out (two hands = faster). Press the trigger while holding his neck to snap it.", defaultValueIndex = 1)]
        public static bool chokes51 = true;

        [ModOptionCategory("Gore", 1), ModOptionOrder(30)]
        [ModOption("Hanging jaws", "Enough damage to the jaw breaks it; more and it tears loose and hangs.", defaultValueIndex = 1)]
        public static bool hangJaws51 = true;

        // ================================================================== voice lines by pattern (voice-pack aware)
        static readonly Dictionary<string, Regex> rx51 = new Dictionary<string, Regex>();
        static readonly Dictionary<(VoiceData, string), string[]> lines51 = new Dictionary<(VoiceData, string), string[]>();
        /// Plays a line from this NPC's voice pack whose id matches the pattern; else the fallback dialog id.
        internal static void SayLike51(NpcState s, string pattern, string fallback)
        {
            Guard("say51", () =>
            {
                var speak = s.creature.brain.instance?.GetModule<BrainModuleSpeak>(false);
                if (speak == null) return;
                var vd = speak.voiceData;
                if (vd != null && vd.dialogs != null)
                {
                    if (!rx51.TryGetValue(pattern, out var rx)) rx51[pattern] = rx = new Regex(pattern, RegexOptions.IgnoreCase);
                    if (!lines51.TryGetValue((vd, pattern), out var ids))
                    {
                        var l = new List<string>();
                        foreach (var d in vd.dialogs) if (d != null && !string.IsNullOrEmpty(d.id) && rx.IsMatch(d.id)) l.Add(d.id);
                        lines51[(vd, pattern)] = ids = l.ToArray();
                    }
                    if (ids.Length > 0) { speak.Play(ids[Random.Range(0, ids.Length)], true, false); return; }
                }
                if (!string.IsNullOrEmpty(fallback)) speak.Play(fallback, true, false);
            });
        }
        internal static void KnifeLine51(NpcState s) => SayLike51(s, "knife|blade|cut|stab|threat|insult|taunt|gonna|kill", "taunt");

        // ================================================================== jaw: damage adds up, breaks, then hangs
        void Jaw51(NpcState s, RagdollPart part, CollisionInstance hit, float severity)
        {
            var c = s.creature;
            if (!hangJaws51 || c.jaw == null || !Has(part.type, RagdollPart.Type.Head)) return;
            if (hit.damageStruct.damageType != DamageType.Blunt || severity < 0.25f) return;
            Vector3 p = hit.contactPoint;
            bool low = p.y < part.transform.position.y - 0.01f || (p - c.jaw.position).sqrMagnitude < 0.08f * 0.08f;
            if (!low) return;
            s.jawDmg51 += severity / Mathf.Max(0.7f, Tough33(s));
            if (!s.jawBroken && s.jawDmg51 >= 2.4f)
            {
                s.jawBroken = true; s.jawSkew = Random.Range(-12f, 12f); s.jawRest = c.jaw.localRotation;
                Guard("jaw", () => { var speak = c.brain.instance.GetModule<BrainModuleSpeak>(false); if (speak != null) speak.moveMouth = false; });
                Sfx.Play("NRE_BoneSnap_Jaw", c.jaw, 1f); Sfx.Play("NRE_BoneCrunch", c.jaw, 0.7f);
                s.pain = Mathf.Min(1f, s.pain + 0.5f);
                if (!ExternalGore) RageEngineScript.Blood(c.jaw);
                Log($"{WhoIs(s)}: JAW BROKEN (damage added up: {s.jawDmg51:0.0})");
            }
            if (s.jawBroken && !s.jawTorn && s.jawDmg51 >= 3.8f)
            {
                s.jawTorn = true;
                s.jawSkew = Mathf.Sign(s.jawSkew == 0f ? 1f : s.jawSkew) * Random.Range(8f, 14f);
                s.bleedRate += 0.4f * bleedingRate;
                Sfx.Play("NRE_GoreTear", c.jaw, 0.9f); Sfx.Play("NRE_BoneCrunch", c.jaw, 1f, 0.9f);
                if (!ExternalGore) { RageEngineScript.Blood(c.jaw); RageEngineScript.Blood(c.jaw); }
                Scream(s, true);
                Log($"{WhoIs(s)}: JAW HANGING LOOSE");
            }
        }

        // ================================================================== morale (toxins / serums)
        void Morale51(NpcState s, float hit, string why)
        {
            var t = s.personality.type;
            float k = t == PersonalityType.Nervous ? 1.5f : t == PersonalityType.Cautious ? 1.2f : t == PersonalityType.Aggressive ? 0.5f : t == PersonalityType.Confident ? 0.7f : 1f;
            if (Tank(s) || s.will44) k *= 0.5f;
            s.morale51 -= hit * k * 0.6f * (1.3f - HpFrac(s.creature) * 0.6f);         // 0.82: harder to break
            Log($"{WhoIs(s)}: morale {s.morale51:0.00} ({why})");
            if (s.morale51 > 0f || s.ally) return;
            s.morale51 = 0.6f;
            if (Random.value < 0.5f || !HasRealWeapon42(s)) { { if (On("surrender")) try { EnterSurrender(s); } catch (System.Exception __ge) { Fail42("surrender", __ge); } } Log($"{WhoIs(s)}: GIVES UP ({why})"); }
            else if (Random.value < 0.3f) { Panic(s, Random.Range(3f, 6f)); FearVoice49(s, true); Log($"{WhoIs(s)}: RUNS ({why})"); }
            else { AddTag(s, Tag.Anger, 8f, 1f); s.rushUntil = Mathf.Max(s.rushUntil, Time.time + 2.5f); Speak(s, "taunt"); Log($"{WhoIs(s)}: cornered - comes at you ({why})"); }   // 0.82
        }

        static readonly List<(Creature c, float at, int life)> disarm51 = new List<(Creature, float, int)>();   // 0.54: life = who it was meant for
        static void TickDisarm51()
        {
            for (int i = disarm51.Count - 1; i >= 0; i--)
            {
                var (c, at, life) = disarm51[i];
                if (c == null || !Same54(c, life)) { disarm51.RemoveAt(i); continue; }
                if (Time.time < at) continue;
                disarm51.RemoveAt(i);
                foreach (var nh in new[] { c.handLeft, c.handRight })
                {
                    var item = nh != null && nh.grabbedHandle != null ? nh.grabbedHandle.item : null;
                    if (item == null) continue;
                    var hh = nh; var ii = item;
                    Guard("disarm", () => { hh.UnGrab(false); ii.Despawn(); });
                }
            }
        }

        // ================================================================== per frame
        void Frame51()
        {
            if (disarm51.Count > 0) TickDisarm51();
        }
    }
}
