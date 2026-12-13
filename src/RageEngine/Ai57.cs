// Rage Engine 0.57 - the game's own AI, made more human (it does the walking, turning and searching itself):
//   PATROLS   NPCs standing at a post get real waypoints - the game's own patrol walks them round a short loop near
//             their post and back, at its own pace, facing where they walk. About half of them; the rest keep guard.
//   NOISES    Things you throw hitting something, anything that breaks and the faction noisemakers are handed to the
//             game's own noise system, so the game's AI goes to investigate them (and still has to see you).
//   ROOMS     Dungeon rooms no longer share one alert: an NPC only knows where you are if he saw or heard you, or a
//             friend who can see you is fighting you.
//   KNOCKED OUT  A man knocked out or passed out is unconscious to the game too: his friends can't read your position
//             off him, and he doesn't move, talk or fight until he wakes.
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static GameObject patrolRoot57;
        static NavMeshPath path57;

        /// Once per NPC, a few seconds after he's spawned calm: maybe give him a patrol loop.
        void Patrol57(NpcState s, float now)
        {
            if (s.pat57Tried || !patrols54) return;
            var c = s.creature;
            if (c == null || c.isKilled || s.ally || now - s.trackedAt < 6f) return;
            if (!Calm54(s, out _)) return;
            s.pat57Tried = true;
            if (InWave57()) return;                                                   // wave fighters come straight at you
            BrainModulePatrol mp = null;
            { if (On("patrol57.module")) try { mp = c.brain.instance?.GetModule<BrainModulePatrol>(false); } catch (System.Exception __ge) { Fail42("patrol57.module", __ge); } }
            if (mp == null) return;                                                   // his brain has no patrol
            if (mp.waypoints != null && mp.waypoints.Length > 0) return;              // the game already patrols him
            if (Random.value > 0.55f) return;                                         // he keeps his post
            Vector3 home = c.transform.position;
            if (!NavMesh.SamplePosition(home, out var hh, 1.5f, NavMesh.AllAreas)) return;
            home = hh.position;
            var pts = new List<Vector3> { home };
            if (path57 == null) path57 = new NavMeshPath();
            float baseAng = Random.Range(0f, 360f);
            int want = Random.Range(2, 4);
            for (int k = 0; k < 10 && pts.Count <= want; k++)
            {
                float ang = baseAng + k * 137f, dist = Random.Range(4f, 11f);
                Vector3 p = home + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                if (!NavMesh.SamplePosition(p, out var h, 2f, NavMesh.AllAreas)) continue;
                if (Mathf.Abs(h.position.y - home.y) > 1.2f) continue;                // stays on his floor
                if (!NavMesh.CalculatePath(pts[pts.Count - 1], h.position, NavMesh.AllAreas, path57) || path57.status != NavMeshPathStatus.PathComplete) continue;
                bool close = false; foreach (var q in pts) if ((q - h.position).sqrMagnitude < 9f) close = true;
                if (!close) pts.Add(h.position);
            }
            if (pts.Count < 2) return;
            if (patrolRoot57 == null) patrolRoot57 = new GameObject("RageEngine_Patrols");
            var root = new GameObject("RageEngine_Patrol_" + c.GetInstanceID());
            root.transform.SetParent(patrolRoot57.transform, false);
            root.SetActive(false);                                                    // fields set before the waypoints wake up
            var wps = new WayPoint[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                var go = new GameObject("wp" + i);
                go.transform.SetParent(root.transform, false);
                go.transform.position = pts[i];
                go.transform.rotation = i == 0 ? Quaternion.LookRotation(Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized + Vector3.forward * 1e-4f) : Quaternion.identity;
                var wp = go.AddComponent<WayPoint>();
                wp.animationId = ""; wp.actionBehaviorTreeID = ""; wp.playAnimation = false;
                wp.turnToDirection = i == 0; wp.turnSpeedRatio = 0.6f;
                wp.waitMinMaxDuration = i == 0 ? new Vector2(6f, 16f) : new Vector2(2f, 7f);
                wps[i] = wp;
            }
            root.SetActive(true);
            bool ok = false;
            Guard("patrol57.set", () => { mp.waypoints = wps; mp.targetWaypointIndex = 0; ok = true; });
            if (!ok) { Object.Destroy(root); return; }
            s.wp57 = root;
            Log($"{WhoIs(s)}: patrols a {pts.Count}-point round near his post");
        }

        static void PatrolRelease57(NpcState s)
        {
            if (s.wp57 == null) return;
            var c = s.creature;
            if (c != null) Guard("patrol57.clear", () => { var mp = c.brain.instance?.GetModule<BrainModulePatrol>(false); if (mp != null) { mp.waypoints = new WayPoint[0]; mp.targetWaypointIndex = 0; } });
            Object.Destroy(s.wp57); s.wp57 = null;
        }

        static float waveCheck57 = -10f; static bool wave57;
        static bool InWave57()
        {
            float now = Time.time;
            if (now - waveCheck57 < 2f) return wave57;
            waveCheck57 = now; bool w = false;
            Guard("wave57", () => { foreach (var ws in WaveSpawner.instances) if (ws != null && ws.isRunning) { w = true; break; } });
            wave57 = w; return w;
        }

        // ================================================================== noises the game's AI investigates
        static float lastNoise57;
        internal static void Noise57(Vector3 pos, float volume)
        {
            if (!noises54 || !modEnabled) return;
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null) return;
            Guard("noise57", () => { if (NoiseManager.isActive) NoiseManager.AddNoise(pos, Mathf.Clamp01(volume), pc); });
            lastNoise57 = Time.time;
        }

        // ================================================================== no room-wide psychic alerts
        static FieldInfo shared57; static bool sharedLooked57;
        static readonly Dictionary<SpawnableArea, bool> roomOrig57 = new Dictionary<SpawnableArea, bool>();

        static void Room57(NpcState s)
        {
            var c = s.creature; if (c == null) return;
            SpawnableArea a = null; { if (On("room57.area")) try { a = c.currentArea; } catch (System.Exception __ge) { Fail42("room57.area", __ge); } }
            if (a == null) return;
            bool want = fov54 == "real";
            if (want ? roomOrig57.ContainsKey(a) : !roomOrig57.ContainsKey(a)) return;
            if (!sharedLooked57) { sharedLooked57 = true; { if (On("room57.field")) try { shared57 = typeof(SpawnableArea).GetField("_isSharedNPCAlert", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance); } catch (System.Exception __ge) { Fail42("room57.field", __ge); } } }
            if (shared57 == null) return;
            Guard("room57.set", () =>
            {
                if (want) { roomOrig57[a] = (bool)shared57.GetValue(a); shared57.SetValue(a, false); }
                else { shared57.SetValue(a, roomOrig57[a]); roomOrig57.Remove(a); }
            });
        }
        static void RoomsReset57() { roomOrig57.Clear(); }

        // ================================================================== knocked out = unconscious to the game
        static void Unconscious57(NpcState s)
        {
            var c = s.creature; if (c == null || c.brain == null) return;
            bool want = (s.knockedOut || s.passedOut) && !c.isKilled;
            if (want == s.unc57) return;
            s.unc57 = want;
            Guard("unc57", () => { c.brain.isUnconscious = want; if (want) c.brain.currentTarget = null; });
        }
    }
}
