// Rage Engine 0.70 - "Rage Engine AI" master switch. Off = Rage Engine stops touching how NPCs think, move and fight,
// so another AI mod can drive them: gore, wounds, bleeding, injuries, serums, toxins, items, maps and waves all stay.
// Every AI setting goes back to the game's own while it's off, and to what you had when it comes back on
// (your choices in the menu aren't changed or saved over).
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("NPC AI", 3), ModOptionOrder(0)]
        [ModOption("Rage Engine AI", "Off: Rage Engine leaves NPC behaviour alone - no smarter fighting, dodging, senses, patrols, fist fighting, gunmen, taunts, fear or NPC life - so you can use another AI mod with it. Gore, wounds, bleeding, injuries, items, maps and waves all still work.", defaultValueIndex = 1)]
        public static bool aiOn70 = true;

        static bool aiApplied70 = true;
        static Dictionary<string, object> aiSaved70;
        // the On() systems that are behaviour, not gore
        static readonly HashSet<string> AiSystems70 = new HashSet<string> { "rnas", "adapt", "awareness", "defense", "groundfight", "invite", "steady" };
        internal static bool AiBlocked70(string feature) => !aiOn70 && AiSystems70.Contains(feature);

        static readonly string[] AiFields70 = { nameof(defense54), nameof(exhaustion54), nameof(dodge57), nameof(patrols54), nameof(noises54), nameof(fov54), nameof(hear54),
            nameof(desperation), nameof(taunts49), nameof(fearVoices49), nameof(smart51), nameof(knives51), nameof(vary55), nameof(npcGuns60), nameof(npcWeapons), nameof(brawl63), nameof(keepStanding51) };
        static readonly Dictionary<string, object> AiOff70 = new Dictionary<string, object> {
            { nameof(defense54), false }, { nameof(exhaustion54), false }, { nameof(dodge57), false }, { nameof(patrols54), false }, { nameof(noises54), false },
            { nameof(fov54), "game" }, { nameof(hear54), "game" }, { nameof(desperation), "0" }, { nameof(taunts49), false }, { nameof(fearVoices49), false },
            { nameof(smart51), false }, { nameof(knives51), false }, { nameof(vary55), "off" }, { nameof(npcGuns60), "0" }, { nameof(npcWeapons), "0" },
            { nameof(brawl63), false }, { nameof(keepStanding51), false } };

        static readonly Dictionary<string, System.Reflection.FieldInfo> fields70 = new Dictionary<string, System.Reflection.FieldInfo>();
        /// 0.77: settings fields looked up once, not every frame.
        internal static System.Reflection.FieldInfo Field70(string n)
        {
            if (!fields70.TryGetValue(n, out var f)) fields70[n] = f = typeof(RageEngineScript).GetField(n, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return f;
        }

        /// Per frame: hold the AI settings at the game's own while the switch is off; put them back when it comes on.
        void Ai70()
        {
            var t = typeof(RageEngineScript);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            if (aiOn70 && aiApplied70) return;                                                            // 0.77: nothing to do (almost always)
            if (!aiOn70)
            {
                if (aiApplied70)
                {
                    aiSaved70 = new Dictionary<string, object>();
                    foreach (var n in AiFields70) { var f = Field70(n); if (f != null) aiSaved70[n] = TrueValue72(n, f.GetValue(null)); }
                    aiApplied70 = false;
                    Debug.Log("[RageEngine] Rage Engine AI off - NPC behaviour left to the game (and any AI mod)");
                    foreach (var s in pool) if (s != null && s.active) ReleaseAi70(s);
                }
                foreach (var kv in AiOff70) { var f = Field70(kv.Key); if (f != null && !Equals(f.GetValue(null), kv.Value)) f.SetValue(null, kv.Value); }
            }
            else if (!aiApplied70)
            {
                aiApplied70 = true;
                if (aiSaved70 != null) foreach (var kv in aiSaved70) { if (HeldByOther72(null, kv.Key)) continue; var f = Field70(kv.Key); if (f != null) f.SetValue(null, kv.Value); }
                Debug.Log("[RageEngine] Rage Engine AI back on");
            }
        }

        /// Lets go of anything Rage Engine was doing to his behaviour right now.
        void ReleaseAi70(NpcState s)
        {
            Guard("ai70.release", () =>
            {
                if (s.gunAiming60) StopAim60(s);
                if (s.gunMoveSet61) GunMove61(s, null);
                if (s.phantom != null) DropPhantom(s);
                if (s.pickup61 != null) EndPickup61(s);
                SetMelee(s, true, 0f);
            });
        }
    }
}
