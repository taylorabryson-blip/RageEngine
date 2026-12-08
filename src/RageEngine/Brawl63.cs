// Rage Engine 0.64 - NPCs fight with their fists (and feet).
//   An NPC with nothing in his hands and no weapon at his feet squares up and fights barehanded: the game's own AI drives
//   it, with a fighting stance made for fists - quick jabs, hooks and crosses from both hands, real guards, ripostes.
//   His fists and feet land on you as punches and kicks (damage, sound, a buzz in your hands).
//   If you have Maurer's Punching and Kicking mod installed, they use its punch and kick animations instead - Rage Engine
//   doesn't need it, it just uses it when it's there.
//   The moment a real weapon is in his hand, the fists come down and he fights with that.
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("NPCs", 2), ModOptionOrder(12)]
        [ModOption("NPC fist fighting", "Unarmed NPCs square up and fight with their fists and feet instead of running off to find a weapon. With Maurer's Punching and Kicking mod installed they use its punch and kick animations.", defaultValueIndex = 1)]
        public static bool brawl63 = true;

        static ItemData fists63;
        static bool fistsReady63, maurer63;

        /// Our fists, set to Maurer's stance if his mod is loaded.
        static ItemData Fists63()
        {
            if (fistsReady63) return fists63;
            fistsReady63 = true;
            fists63 = FindItem(d => d.id == "RE_Fists");
            maurer63 = FindItem(d => d.id == "PUNCHANDKICKITEM") != null;
            if (fists63 != null && maurer63)
                Guard("brawl63.maurer", () =>
                {
                    var ai = fists63.moduleAI;
                    if (ai == null) return;
                    var f = ai.GetType().GetField("defaultStanceInfo");
                    var info = f?.GetValue(ai);
                    info?.GetType().GetField("stanceDataID")?.SetValue(info, "MAURERSSTANCENEW");
                    if (info != null && info.GetType().IsValueType) f.SetValue(ai, info);
                    if (ai.GetType().GetField("stanceInfosByOffhand")?.GetValue(ai) is System.Collections.IList list)
                        for (int i = 0; i < list.Count; i++)
                        {
                            var si = list[i]; var sf = si?.GetType().GetField("stanceDataID");
                            if (sf == null) continue;
                            sf.SetValue(si, "MAURERSSTANCENEW"); if (si.GetType().IsValueType) list[i] = si;
                        }
                });
            Debug.Log($"[RageEngine] NPC fist fighting: {(fists63 != null ? "ready" : "RE_Fists missing")}{(maurer63 ? " - using Maurer's punch and kick animations" : "")}");
            return fists63;
        }

        /// 10x a second per NPC.
        void Brawl63(NpcState s, float now)
        {
            var c = s.creature;
            bool can = brawl63 && !c.isKilled && !s.knockedOut && !s.surrendered && !s.fleeing && !s.ally && !s.blind42
                       && c.ragdoll.state == Ragdoll.State.Standing && c.brain != null && c.brain.instance != null && c.brain.instance.isActive
                       && (HandUsable(s, Side.Left) || HandUsable(s, Side.Right));
            if (!can || HasRealWeapon42(s)) { s.bareSince63 = 0f; if (s.phantom != null && !s.throwing) DropPhantom(s); return; }
            if (s.phantom != null) { if (!InHand(c, s.phantom)) DropPhantom(s); return; }
            if (s.phantomPending || s.pickup61 != null) return;
            if (s.bareSince63 <= 0f) { s.bareSince63 = now; return; }
            var pc = Player.local != null ? Player.local.creature : null;
            bool fighting = pc != null && !pc.isKilled && (s.inCombat || now - s.seenAt < 5f || c.brain.currentTarget == pc);   // 0.65: any fight
            if (!fighting || now - s.bareSince63 < 1f || now - s.phantomAskedAt < 2f) return;
            if (FindLoose(c, 0.95f, true) != null && now - s.bareSince63 < 3f) return;                    // a weapon right at his feet: that first
            if (Fists63() != null) phantomData = fists63;
            Log($"{WhoIs(s)}: puts his fists up{(maurer63 ? " (Maurer's moves)" : "")}");
            EquipPhantom(s);
        }
    }
}
