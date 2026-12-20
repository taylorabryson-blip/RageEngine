// Rage Engine 0.56 - fixes from the 0.55 play test.
//   VOICES       NPCs use the creature's own gender (not its name) to pick male / female voices; male-only recordings
//                (breathing, retching, gasps) are pitched up for women.
//   SENSES       "Realistic" (the new default): the game's own detection, made human - narrower view, crouching hides you
//                much better, they lose interest faster, allies take longer to pick up a target you haven't shown them,
//                and they hear less far. The mod's own noises no longer go through walls: a sound behind a wall only
//                reaches someone if there's a short walking route to it (a door), and quieter.
//   DEBUG        "Show NPC senses": a cone for how far and how wide each NPC sees, and a ring on the floor for how far he
//                hears. Green = calm, yellow = suspicious, red = he knows you're there.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AI;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {

        // ------------------------------------------------------------------ two copies installed
        /// Two Rage Engine folders in Mods (an old one left behind) run twice: double health bars, double senses,
        /// double gore - and they fight each other. The older copy switches itself off and says so.
        static void CheckDuplicates56()
        {
            if (ModManager.loadedMods == null) return;
            var mine = myModData; var copies = new List<ModManager.ModData>();
            foreach (var m in ModManager.loadedMods)
            {
                if (m == null) continue;
                bool re = m.Name == "Rage Engine" || (m.folderName ?? "").IndexOf("RageEngine", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!re && m.assemblyPaths != null) foreach (var a in m.assemblyPaths) if (a != null && a.EndsWith("RageEngine.dll", System.StringComparison.OrdinalIgnoreCase)) { re = true; break; }
                if (re) copies.Add(m);
            }
            if (copies.Count < 2) return;
            var names = new List<string>(); foreach (var m in copies) names.Add($"{m.folderName} ({m.ModVersion})");
            Debug.Log("[RageEngine] TWO COPIES INSTALLED: " + string.Join(", ", names));
            ModManager.ModData newest = null;
            foreach (var m in copies) if (newest == null || string.CompareOrdinal(m.ModVersion ?? "", newest.ModVersion ?? "") > 0) newest = m;
            if (mine != null && newest != null && !ReferenceEquals(mine, newest) && (mine.fullPath ?? "") != (newest.fullPath ?? ""))
            {
                modEnabled = false;
                Notify($"Two Rage Engine folders are installed:\n{string.Join("\n", names)}\nThe old one ({mine.folderName}) has switched itself off - delete it from Mods.");
            }
        }

        // ------------------------------------------------------------------ voices
        internal static bool IsFemale56(Creature c)
        {
            if (c == null) return false;
            bool f = false;
            Guard("gender", () => { if (c.data != null) f = c.data.gender == CreatureData.Gender.Female || (c.data.id != null && c.data.id.IndexOf("Female", System.StringComparison.OrdinalIgnoreCase) >= 0); });
            return f || c.name.IndexOf("Female", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
        /// Male-only recordings played on a woman: up about three semitones.
        internal static float FemaleLift56(Creature c) => IsFemale56(c) ? 1.2f : 1f;

        // ------------------------------------------------------------------ sound through walls
        static NavMeshPath path56;
        static readonly RaycastHit[] wallHits56 = new RaycastHit[8];

        /// The game has him on its own patrol route (so our rounds leave him alone).
        static bool GamePatrol56(NpcState s) { int st = -1; { if (On("patrol56")) try { st = (int)s.creature.brain.state; } catch (System.Exception __ge) { Fail42("patrol56", __ge); } } return st == (int)Brain.State.Patrol; }

        // ------------------------------------------------------------------ organs that matter
        /// Most of what spills out is for the look - he can live through it. A heart out kills him in a second or two;
        /// a lung out and he's drowning: hard breathing, then dead within half a minute.
        void VitalOut56(NpcState s, string organ)
        {
            var c = s.creature; if (c == null || c.isKilled) return;
            if (organ == "RE_Organ_Heart")
            {
                float wait = Random.Range(0.8f, 2f);
                s.finalKill = true; s.cantStand = true;
                Log($"{WhoIs(s)}: heart out - dead in {wait:0.0}s");
                { if (On("heart56")) try { RageEngineScript.instance.StartCoroutine56(wait, () => { if (c != null && !c.isKilled) Guard("kill", () => c.Kill()); }); } catch (System.Exception __ge) { Fail42("heart56", __ge); } }
            }
            else if (organ == "RE_Organ_Lung")
            {
                s.bleedRate += 1.2f * bleedingRate; s.bloodInAirway = true; s.fatigue = 1f;
                float wait = Random.Range(12f, 28f);
                Log($"{WhoIs(s)}: lung out - drowning, dead in about {wait:0}s");
                { if (On("lung56")) try { RageEngineScript.instance.StartCoroutine56(wait, () => { if (c != null && !c.isKilled) { if (s.creature == c) s.finalKill = true; Guard("kill", () => c.Kill()); } }); } catch (System.Exception __ge) { Fail42("lung56", __ge); } }
            }
        }

        // a delayed call without a MonoBehaviour of our own (ThunderScript has none): checked from the frame
        static readonly List<(float at, System.Action fn)> later56 = new List<(float, System.Action)>();
        internal void StartCoroutine56(float delay, System.Action fn) => later56.Add((Time.time + delay, fn));
        static void TickLater56()
        {
            if (later56.Count == 0) return;
            float now = Time.time;
            for (int i = later56.Count - 1; i >= 0; i--)
                if (now >= later56[i].at) { var fn = later56[i].fn; later56.RemoveAt(i); { if (On("later56")) try { fn(); } catch (System.Exception __ge) { Fail42("later56", __ge); } } }
        }




    }
}
