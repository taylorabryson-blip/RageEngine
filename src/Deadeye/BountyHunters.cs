// Deadeye - bounty hunters: now and then, in any level you fight in (Crystal Hunt dungeons, outposts, sandbox maps - not Home or the
// menu), a party of armed bounty hunters turns up out of sight and comes for you. The lower your honor, the more often and the more
// of them; an honorable man rarely sees one. They are Frontier bounty hunters: always carrying iron, tougher, Deadeye bites them less.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AI;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(8)]
        [ModOption("Bounty hunters", "Now and then armed bounty hunters turn up in a level and come for you - more often, and more of them, the lower your honor.", defaultValueIndex = 1)]
        public static bool bountyHunters = true;
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(9)]
        [ModOption("Bounty hunters in sandbox", "Off: bounty hunters only come for you in Crystal Hunt. On: in sandbox too.", defaultValueIndex = 0)]
        public static bool bountyInSandbox = false;
    }

    internal static class BountyHunters
    {
        internal static readonly HashSet<Creature> called = new HashSet<Creature>();
        static float levelStart = -1f, nextCheck; static string level; static int hunterFaction = int.MinValue;

        static bool Playable(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            var l = id.ToLowerInvariant();
            return !(l.Contains("menu") || l.Contains("characterselection") || l == "home" || l.Contains("master"));
        }

        internal static void OnLevelUnload() { called.Clear(); levelStart = -1f; }

        internal static void Tick()
        {
            if (!DeadeyeScript.bountyHunters || DeadeyeScript.frontier == "off") return;
            if (!DeadeyeScript.bountyInSandbox && Lands.InSandbox) return;
            var pl = Player.local; var me = pl != null ? pl.creature : null;
            if (me == null || me.isKilled || pl.head == null) return;
            string id = Level.current != null && Level.current.data != null ? Level.current.data.id : null;
            float now = Time.time;
            if (id != level) { level = id; levelStart = now; nextCheck = now + 45f; }          // a quiet start in every level
            if (!Playable(id) || now < nextCheck) return;
            nextCheck = now + 60f;
            called.RemoveWhere(c => c == null || c.isKilled);
            if (called.Count > 0) return;                                                  // one party at a time
            // how likely, each minute: about 1 in 10 at even honor, 1 in 3 at rock bottom, 1 in 30 for a saint
            float h = Mathf.Clamp(Honor.Value, -1f, 1f);
            float chance = 0.10f + 0.25f * Mathf.Max(0f, -h) - 0.07f * Mathf.Max(0f, h);
            if (Random.value > chance) return;
            int n = 1 + (h < -0.3f ? 1 : 0) + (h < -0.7f ? 1 : 0) + (Random.value < 0.25f ? 1 : 0);
            Call(me, pl.head.transform, n);
        }

        /// The game's own male/female mix for NPCs (its setting), read by name; about a third if it can't be read.
        static float femaleShare = -1f;
        internal static float FemaleShare()
        {
            if (femaleShare >= 0f) return femaleShare;
            femaleShare = 0.35f;
            try
            {
                foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var ty = a.GetType("ThunderRoad.GameManager", false) ?? a.GetType("ThunderRoad.Options", false); if (ty == null) continue;
                    const System.Reflection.BindingFlags S = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                    foreach (var f in ty.GetFields(S))
                        if (f.FieldType == typeof(float) && f.Name.ToLowerInvariant().Contains("female")) { femaleShare = Mathf.Clamp01((float)f.GetValue(null)); DeadeyeScript.Log($"female share {femaleShare} ({ty.Name}.{f.Name})"); return femaleShare; }
                }
            }
            catch { }
            return femaleShare;
        }

        static void Call(Creature me, Transform head, int n)
        {
            var male = Catalog.GetData<CreatureData>("HumanMale", false); if (male == null) return;
            var female = Catalog.GetData<CreatureData>("HumanFemale", false);
            int placed = 0;
            for (int tries = 0; tries < 30 && placed < n; tries++)
            {
                // somewhere 14-24 m away, out of your sight, on ground they can walk
                Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 want = me.transform.position + dir * Random.Range(14f, 24f);
                if (!NavMesh.SamplePosition(want, out var hit, 5f, NavMesh.AllAreas)) continue;
                Vector3 p = hit.position;
                if (Mathf.Abs(p.y - me.transform.position.y) > 6f) continue;
                if (!Physics.Linecast(head.position, p + Vector3.up * 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;   // you'd see him appear
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(p, me.transform.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float yaw = Quaternion.LookRotation(me.transform.position - p).eulerAngles.y;
                placed++;
                var data = female != null && Random.value < FemaleShare() ? female : male;      // women ride for bounties too
                DeadeyeScript.Guard("bounty.spawn", () => data.SpawnAsync(p, yaw, null, true, null, c =>
                {
                    if (c == null) return;
                    called.Add(c);
                    DeadeyeScript.Guard("bounty.faction", () => { int f = Faction(me); if (f != int.MinValue && c.factionId != f) c.SetFaction(f); });
                }));
            }
            if (placed == 0) { nextCheck = Time.time + 20f; return; }                           // no good spot this time: try again soon
            Sfx.Play2D("DE_HonorDown", 0.55f, 0.65f);                                       // a low note: someone's come for the bounty
            DeadeyeScript.Guard("bounty.noise", () => NoiseManager.AddNoise(me.transform.position, 1f, me));   // they know where you are
            DeadeyeScript.Log($"bounty hunters: {placed} (honor {Honor.Value:0.00})");
        }

        /// A side that fights you: the game's outlaws/bandits/mercenaries if it has them, else any faction that attacks.
        static int Faction(Creature me)
        {
            if (hunterFaction != int.MinValue) return hunterFaction;
            var gd = Catalog.gameData; if (gd == null || gd.factions == null) return hunterFaction;
            foreach (var f in gd.factions)
            {
                var nm = (f.name ?? "").ToLowerInvariant();
                if (f.id != me.factionId && (nm.Contains("bandit") || nm.Contains("outlaw") || nm.Contains("merc") || nm.Contains("rogue"))) { hunterFaction = f.id; break; }
            }
            if (hunterFaction == int.MinValue)
                foreach (var f in gd.factions)
                    if (f.id != me.factionId && f.id > 1 && f.attackBehaviour != GameData.Faction.AttackBehaviour.Ignored && f.attackBehaviour != GameData.Faction.AttackBehaviour.Passive) { hunterFaction = f.id; break; }
            return hunterFaction;
        }
    }
}
