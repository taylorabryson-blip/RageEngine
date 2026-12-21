// Rage Engine 0.34 - per-feature switches (player feedback) and a performance mode for older Quests.
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        [ModOptionCategory("Combat", 1), ModOptionOrder(8)]
        [ModOption("Pain voices", "Screams, groans and agony from Rage Engine.", defaultValueIndex = 1)]
        public static bool modVoices = true;

        public static bool fistFighting = false;                                  // 0.36: fisticuffs removed - unarmed NPCs are the game's again

        [ModOptionCategory("Gore", 3), ModOptionOrder(5)]
        [ModOption("Bones through skin", "Broken bones can push out through the skin.", defaultValueIndex = 1)]
        public static bool bonesOutOpt = true;

        [ModOptionCategory("Gore", 3), ModOptionOrder(7)]
        [ModOption("Face cave-in", "Repeated blows cave the face in.", defaultValueIndex = 1)]
        public static bool faceCaveOpt = true;

        [ModOptionCategory("Combat", 1), ModOptionOrder(3)]
        [ModOption("Knockouts", "A badly beaten man can be knocked out cold or pass out.", defaultValueIndex = 1)]
        public static bool knockouts = true;

        [ModOptionCategory("Gore", 3), ModOptionOrder(9)]
        [ModOption("Bruises", "Bruises and black eyes on the skin.", defaultValueIndex = 0)]
        public static bool bruiseMarks = false;

        public static ModOptionString[] perfValues = { new ModOptionString("Quality (Quest 3)", null, "q"), new ModOptionString("Balanced", null, "b"), new ModOptionString("Performance (Quest 2 / older)", null, "p") };
        [ModOptionCategory("Rage Engine", 0), ModOptionOrder(1)]
        [ModOption("Performance", "Fewer extras in big fights for a smoother frame rate.", valueSourceName = nameof(perfValues), defaultValueIndex = 1)]
        public static string perfMode = "b";

        internal static int PerfTracked => perfMode == "p" ? 6 : perfMode == "q" ? 20 : 12;
        internal static int PerfVoices => perfMode == "p" ? 6 : perfMode == "q" ? 14 : 10;
        internal static int PerfGorePieces => perfMode == "p" ? 12 : perfMode == "q" ? 60 : 30;
        internal static int PerfDecals => perfMode == "p" ? 25 : perfMode == "q" ? 70 : 45;
        internal static int PerfPainted => perfMode == "p" ? 3 : perfMode == "q" ? 6 : 4;
        internal static float PerfBodyFade => perfMode == "p" ? 60f : 0f;

        /// Head or neck cut off, or dead: no more voice.
        internal static bool Silent(NpcState s)
        {
            var c = s != null ? s.creature : null;
            if (c == null || c.isKilled || s.dying) return true;
            if (c.ragdoll == null) return false;
            foreach (var p in c.ragdoll.parts)
                if (p != null && p.isSliced && (p.type == RagdollPart.Type.Head || p.type == RagdollPart.Type.Neck)) return true;
            return false;
        }

        // the last hit HandleHit is working on
        static bool bareRaw34, projRaw34; static int hitFrame34 = -1;
        /// true only while the hit that set it is being handled (same frame)
        internal static bool bareHit34 => bareRaw34 && Time.frameCount == hitFrame34;
        internal static bool projectileHit34 => projRaw34 && Time.frameCount == hitFrame34;
        static void ClassifyHit34(CollisionInstance hit)
        {
            bool bareHit34 = false, projectileHit34 = false;
            hitFrame34 = Time.frameCount;
            try { Classify34(hit, ref bareHit34, ref projectileHit34); } finally { bareRaw34 = bareHit34; projRaw34 = projectileHit34; }
        }
        static void Classify34(CollisionInstance hit, ref bool bareHit34, ref bool projectileHit34)
        {
            var col = hit != null ? hit.sourceCollider : null;
            if (col == null) return;
            var it = col.GetComponentInParent<Item>();
            if (it != null) { projectileHit34 = it.mainHandler == null; return; }          // flying: arrow, bullet, thrown thing
            bareHit34 = col.GetComponentInParent<RagdollPart>() != null;                   // a fist, a foot, a body
        }
    }
}
