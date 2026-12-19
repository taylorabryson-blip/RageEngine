// Deadeye - the Natives mark their land: in Native Canyon, skulls on stakes (the user's deer skull) stand along the edges of the
// ground around where you arrive. Decoration only - no colliders, so nobody's path is blocked. Placed on the level's own navmesh,
// near its edges, never in the middle of the fight.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AI;

namespace Deadeye
{
    internal static class Dress
    {
        static string doneFor; static float tryAt; static readonly List<GameObject> placed = new List<GameObject>();

        internal static void Tick()
        {
            var lid = (Lands.LevelId ?? "") + (WestMap.In ? "/map" : "");
            if (lid == doneFor) return;
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc == null || Time.unscaledTime < tryAt) return;
            tryAt = Time.unscaledTime + 2f;
            foreach (var g in placed) if (g != null) Object.Destroy(g);
            placed.Clear();
            doneFor = lid;
            if (!DeadeyeScript.gearOn || !Lands.InNativeLand) return;
            Gear.NoteDonor(pc);
            if (!Gear.Prop("Prop_SkullStake", out var mesh, out var mat)) return;
            Vector3 at = pc.transform.position; int n = 0;
            for (int tries = 0; tries < 80 && n < 7; tries++)
            {
                var want = at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(7f, 26f);
                if (!NavMesh.SamplePosition(want, out var hit, 4f, NavMesh.AllAreas)) continue;
                if (!NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) || edge.distance > 1.6f) continue;   // at the edge of the ground
                bool near = false; foreach (var g in placed) if (g != null && (g.transform.position - edge.position).sqrMagnitude < 25f) near = true;
                if (near) continue;
                var go = new GameObject("Deadeye_SkullStake");
                go.transform.position = edge.position - Vector3.up * 0.15f;
                Vector3 look = at - edge.position; look.y = 0f;
                go.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward) * Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(-25f, 25f), Random.Range(-4f, 4f));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                placed.Add(go); n++;
            }
            DeadeyeScript.Log($"dress: {n} skull stakes in {lid}");
        }
    }
}
