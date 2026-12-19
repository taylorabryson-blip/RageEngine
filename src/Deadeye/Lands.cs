// Deadeye - where the West's people live. The Natives and the Frontier have their own places on the Crystal Hunt map (Native
// Canyon, Frontier Town - see Regions.cs) and fight there every time. Out in the game's own dungeons they turn up only now and
// then, and only where it makes sense: Native braves among the Wildfolk, outlaws among the bandits. Deadeye's own waves (the
// Gunslinger and Native containers) are always theirs, in any level.
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        public static ModOptionString[] landsValues = { new ModOptionString("Their lands, sometimes in dungeons", null, "lands"), new ModOptionString("Their lands only", null, "own"), new ModOptionString("Every dungeon", null, "every") };
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(6)]
        [ModOption("Where the West shows up", "Their lands, sometimes in dungeons: the Natives and the Frontier fight in their own places on the Crystal Hunt map, and now and then a dungeon's Wildfolk are Native braves or its bandits are outlaws. Their lands only: never in the game's dungeons. Every dungeon: every Wildfolk and bandit is one of them.", valueSourceName = nameof(landsValues), defaultValueIndex = 0)]
        public static string westLands = "lands";
    }

    internal static class Lands
    {
        static string rolledFor; static bool nativesHere, frontierHere;
        internal static string LevelId => Level.current != null && Level.current.data != null ? Level.current.data.id : null;
        internal static bool InNativeLand { get { var id = LevelId; return WestMap.In || (id != null && id.StartsWith("DeadeyeNative")); } }
        internal static bool InFrontierLand { get { var id = LevelId; return id != null && (id.StartsWith("DeadeyeFrontier") || id.IndexOf("Western", System.StringComparison.OrdinalIgnoreCase) >= 0); } }
        internal static bool InDungeon { get { var id = LevelId; return id != null && id.StartsWith("Dungeon") && id != "DungeonTutorial"; } }

        static float modeAt = -99f; static string modeId;
        /// The game mode being played ("Sandbox", "CrystalHunt"...), read from the game by name; null if it can't be read.
        internal static string GameMode
        {
            get
            {
                if (Time.unscaledTime - modeAt < 5f) return modeId;
                modeAt = Time.unscaledTime; modeId = null;
                const System.Reflection.BindingFlags A = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                try
                {
                    foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var ty = a.GetType("ThunderRoad.GameModeManager", false); if (ty == null) continue;
                        object inst = ty.GetField("instance", A)?.GetValue(null) ?? ty.GetProperty("instance", A)?.GetValue(null);
                        if (inst == null) break;
                        object gm = ty.GetField("currentGameMode", A)?.GetValue(inst) ?? ty.GetProperty("currentGameMode", A)?.GetValue(inst);
                        if (gm == null) break;
                        modeId = (gm.GetType().GetField("id", A)?.GetValue(gm) ?? gm.GetType().GetProperty("id", A)?.GetValue(gm)) as string;
                        break;
                    }
                    if (modeId == null && Level.current != null)
                    {
                        object m = Level.current.GetType().GetField("mode", A)?.GetValue(Level.current) ?? Level.current.GetType().GetProperty("mode", A)?.GetValue(Level.current);
                        var n = m?.GetType().GetField("name", A)?.GetValue(m) as string;
                        if (n == "Sandbox") modeId = "Sandbox";
                    }
                }
                catch { }
                return modeId;
            }
        }
        internal static bool InSandbox => GameMode != null && GameMode.IndexOf("Sandbox", System.StringComparison.OrdinalIgnoreCase) >= 0;

        static void Roll()
        {
            var id = LevelId ?? "";
            if (rolledFor == id) return;
            rolledFor = id;
            nativesHere = Random.value < 0.22f; frontierHere = Random.value < 0.2f;       // about one dungeon in five
            DeadeyeScript.Log($"lands: {id} - natives {(InNativeLand ? "(their land)" : nativesHere ? "sometimes: yes" : "no")}, frontier {(InFrontierLand ? "(their land)" : frontierHere ? "sometimes: yes" : "no")}");
        }
        /// Do this level's Wildfolk fight as Native braves?
        internal static bool WildfolkAreNatives
        {
            get
            {
                if (InNativeLand) return true;
                if (!InDungeon) return false;
                if (DeadeyeScript.westLands == "every") return true;
                if (DeadeyeScript.westLands == "own") return false;
                Roll(); return nativesHere;
            }
        }
        /// Do this level's bandits fight as men of the Frontier?
        internal static bool BanditsAreFrontier
        {
            get
            {
                if (InFrontierLand) return true;
                if (!InDungeon) return false;
                if (DeadeyeScript.westLands == "every") return true;
                if (DeadeyeScript.westLands == "own") return false;
                Roll(); return frontierHere;
            }
        }
        internal static string FactionName(int id)
        {
            var gd = Catalog.gameData; if (gd == null || gd.factions == null) return "";
            foreach (var f in gd.factions) if (f.id == id) return (f.name ?? "").ToLowerInvariant();
            return "";
        }
        internal static bool IsBandit(Creature c) { var n = FactionName(c.factionId); return n.Contains("bandit") || n.Contains("outlaw") || n.Contains("scaveng") || n.Contains("rogue"); }
        internal static bool IsWildfolk(Creature c) { var n = FactionName(c.factionId); return n.Contains("wild") || n.Contains("tribal") || n.Contains("gladiator") || n.Contains("native"); }
    }
}
