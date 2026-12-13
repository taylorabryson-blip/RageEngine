// Rage Engine 0.72 - an on/off switch at the top of every settings tab, so each part of the mod can be cut out on its own:
//   Rage  -> "Rage Engine enabled" (everything)      NPC AI -> "Rage Engine AI" (0.70)
//   Gore  -> "Gore & blood from" (full / no blood / no gore)
//   NPCs  -> "Rage Engine NPCs"                       You    -> "Rage Engine player moves"
// While a tab is off its settings are held at the game's own, and come back as you left them when it's switched on
// (nothing you picked in the menu is overwritten or saved over).
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("NPCs", 2), ModOptionOrder(0)]
        [ModOption("Rage Engine NPCs", "Off: Rage Engine leaves NPC bodies and gear alone - no extra HP, voices, weapons, guns, fist fighting, knockouts, balance, fire or concussions. Everything else still works.", defaultValueIndex = 1)]
        public static bool npcsOn72 = true;

        [ModOptionCategory("You", 4), ModOptionOrder(0)]
        [ModOption("Rage Engine player moves", "Off: no organ ripping, chokes, throat punches or gravity slams from Rage Engine - your hands work like the game's own.", defaultValueIndex = 1)]
        public static bool youOn72 = true;

        sealed class Section72
        {
            public string name; public System.Func<bool> on; public Dictionary<string, object> off;
            public bool applied = true; public Dictionary<string, object> saved;
        }

        static readonly Section72[] sections72 = {
            new Section72 { name = "NPCs", on = () => npcsOn72, off = new Dictionary<string, object> {
                { nameof(npcHealth), 0f }, { nameof(modVoices), false }, { nameof(npcWeapons), "0" }, { nameof(npcGuns60), "0" }, { nameof(brawl63), false },
                { nameof(knockouts), false }, { nameof(stayOnFeet), 1f }, { nameof(keepStanding51), false }, { nameof(putOutFire50), false }, { nameof(brain50), false } } },
            new Section72 { name = "player moves", on = () => youOn72, off = new Dictionary<string, object> {
                { nameof(ripOrgans49), false }, { nameof(chokes51), false }, { nameof(throatPunch51), false }, { nameof(slams51), false } } },
            new Section72 { name = "gore", on = () => !ExternalGore, off = new Dictionary<string, object> {
                { nameof(headPop65), false }, { nameof(gunLimbs68), false }, { nameof(holes69), false }, { nameof(bonesOutOpt), false }, { nameof(faceCaveOpt), false },
                { nameof(bruiseMarks), false }, { nameof(lightningScars50), false }, { nameof(burnToAsh50), false }, { nameof(vomit67), false }, { nameof(hangJaws51), false },
                { nameof(headCrush), false }, { nameof(ownBlood), false }, { nameof(ripOrgans49), false } } },
        };

        /// Per frame, after the AI switch: hold each switched-off tab at the game's own; restore it when it comes back.
        void Sections72Tick()
        {
            var t = typeof(RageEngineScript);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static;
            foreach (var sec in sections72)
            {
                if (sec.applied && sec.on()) continue;                                                     // 0.77: on and untouched - nothing to do
                if (!sec.on())
                {
                    if (sec.applied)
                    {
                        sec.saved = new Dictionary<string, object>();
                        foreach (var n in sec.off.Keys) { var f = Field70(n); if (f != null) sec.saved[n] = TrueValue72(n, f.GetValue(null)); }
                        sec.applied = false;
                        Debug.Log("[RageEngine] Rage Engine " + sec.name + " off");
                        if (sec.name == "NPCs") foreach (var s in pool) if (s != null && s.active) ReleaseAi70(s);
                    }
                    foreach (var kv in sec.off) { var f = Field70(kv.Key); if (f != null && !Equals(f.GetValue(null), kv.Value)) f.SetValue(null, kv.Value); }
                }
                else if (!sec.applied)
                {
                    sec.applied = true;
                    // a field two switches share (organ ripping) only comes back once neither holds it
                    if (sec.saved != null) foreach (var kv in sec.saved) { if (HeldByOther72(sec, kv.Key)) continue; var f = Field70(kv.Key); if (f != null) f.SetValue(null, kv.Value); }
                    Debug.Log("[RageEngine] Rage Engine " + sec.name + " back on");
                }
            }
        }

        /// What you actually picked for a setting, even if another switch is holding it right now.
        internal static object TrueValue72(string field, object current)
        {
            if (!aiApplied70 && aiSaved70 != null && aiSaved70.TryGetValue(field, out var a)) return a;
            foreach (var o in sections72) if (!o.applied && o.saved != null && o.saved.TryGetValue(field, out var v)) return v;
            return current;
        }

        static bool HeldByOther72(Section72 me, string field)
        {
            if (!aiApplied70 && aiSaved70 != null && aiSaved70.ContainsKey(field)) return true;
            foreach (var o in sections72) if (o != me && !o.applied && o.off.ContainsKey(field)) return true;
            return false;
        }
    }
}
