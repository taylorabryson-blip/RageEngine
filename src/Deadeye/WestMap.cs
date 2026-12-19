// Deadeye - Native Lands: a map made from the user's own terrain scans, built by the mod when you go there - no Unity build.
//   The ground is the user's desert landscape (mesas cut by canyons, 200 x 200 m), the user's Canyonlands rock arches stand in the
//   basin, the user's mountains ring the horizon. Solid ground you walk on, a navmesh so NPCs walk and fight on it, invisible walls at
//   the edge, and Native war parties that keep coming. Real Omaha powwow songs play the whole time.
// How to get there: the "Native Lands" level in the sandbox level list (group Deadeye), or Extras > Native Lands > Go there from any
// level. The map is built high above the level you're in and you're moved onto it; Leave puts you back.
// Data: mod/Deadeye/Maps/NativeLands (made by tools/deadeye/map_native.py).
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ThunderRoad;
using UnityEngine;
using UnityEngine.AI;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        const string CatMap = "Deadeye - Native Lands";
        public static ModOptionString[] goValues = { new ModOptionString("Go there", null, "go") };
        public static ModOptionString[] leaveValues = { new ModOptionString("Leave", null, "leave") };
        [ModOptionButton, ModOptionCategory(CatMap, 2), ModOptionOrder(1)]
        [ModOption("Native Lands", "A map made from real terrain scans: a desert basin of mesas and canyons, the Canyonlands arches, mountains all around. Native war parties keep coming; real powwow songs play.", valueSourceName = nameof(goValues), saveValue = false)]
        public static void GoNativeLands(string _) { Guard("westmap.go", () => WestMap.Go("NativeLands")); }
        [ModOptionButton, ModOptionCategory(CatMap, 2), ModOptionOrder(2)]
        [ModOption("Leave the map", "Back to where you were.", valueSourceName = nameof(leaveValues), saveValue = false)]
        public static void LeaveNativeLands(string _) { Guard("westmap.leave", WestMap.Leave); }
        [ModOptionCategory(CatMap, 2), ModOptionOrder(3)]
        [ModOption("War parties", "Native braves keep coming while you're on the map (about four at a time; a war chief now and then).", defaultValueIndex = 1)]
        public static bool mapWarParties = true;
    }

    internal static class WestMap
    {
        static GameObject root; static string built; static Vector3 origin, start; static float yaw, killY = -60f, wall = 98f, ring = 0f;
        static Vector3 back; static Quaternion backRot; static bool inMap; static float settleUntil, nextCheck, nextSpawn;
        static readonly List<NavMeshDataInstance> nav = new List<NavMeshDataInstance>();
        static readonly List<Creature> party = new List<Creature>();
        static bool spawning; static float spawnStarted; static CreatureData spawnData; static string spawnOld;
        internal static bool In => inMap && root != null;
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        internal static void Go(string name)
        {
            var pl = Player.local; var pc = pl != null ? pl.creature : null; if (pc == null) return;
            if (root == null || built != name) { if (!Build(name, pc.transform.position)) return; }
            if (!inMap) { back = pc.transform.position; backRot = pc.transform.rotation; }
            inMap = true; settleUntil = Time.time + 4f; nextSpawn = Time.time + 6f;
            Physics.SyncTransforms();
            pl.Teleport(origin + start + Vector3.up * 0.2f, Quaternion.Euler(0f, yaw, 0f), false, true);
            DeadeyeScript.Log($"westmap: you're in {name}");
        }
        internal static void Leave()
        {
            var pl = Player.local; if (!inMap || pl == null) return;
            inMap = false;
            foreach (var c in party) if (c != null && !c.isKilled) DeadeyeScript.Guard("westmap.despawn", () => c.Despawn(0f));
            party.Clear();
            pl.Teleport(back, backRot, false, true);
        }

        static int GroundLayer()
        {
            int def = LayerMask.NameToLayer("Default"); if (def < 0) def = 0;
            try
            {
                var loco = Player.local != null ? Player.local.locomotion : null; if (loco == null) return def;
                int mask = loco.groundMask.value;
                int cap = loco.capsuleCollider != null ? loco.capsuleCollider.gameObject.layer : loco.gameObject.layer;
                bool Ok(int l) => (mask & (1 << l)) != 0 && !Physics.GetIgnoreLayerCollision(cap, l);
                if (Ok(def)) return def;
                for (int l = 0; l < 32; l++) if (Ok(l)) return l;
            }
            catch { }
            return def;
        }

        static bool Build(string name, Vector3 near)
        {
            string path = Path.Combine(DeadeyeScript.modFolder ?? "", "Maps", name, name + ".txt");
            if (!File.Exists(path)) { DeadeyeScript.Log("westmap: no " + path); return false; }
            if (root != null) Object.Destroy(root);
            foreach (var n in nav) DeadeyeScript.Guard("westmap.nav", () => n.Remove()); nav.Clear();
            Gear.NoteDonor(Player.local != null ? Player.local.creature : null);
            int layer = GroundLayer();
            origin = new Vector3(Mathf.Round(near.x), Mathf.Round(near.y) + 400f, Mathf.Round(near.z));
            root = new GameObject("Deadeye_Map_" + name); root.transform.position = origin;
            var sources = new List<NavMeshBuildSource>();
            Vector3 areaC = Vector3.zero; float areaR = 70f; int meshes = 0;
            foreach (var raw in File.ReadAllLines(path))
            {
                if (raw.Length < 3 || raw[0] == '#') continue;
                var p = raw.Split(' ');
                try
                {
                    switch (p[0])
                    {
                        case "START": start = new Vector3(F(p[1]), F(p[2]), F(p[3])); yaw = F(p[4]); break;
                        case "KILL": killY = F(p[1]); break;
                        case "WALL": wall = F(p[1]); break;
                        case "RING": ring = F(p[1]); break;
                        case "AREA": areaC = new Vector3(F(p[1]), 0f, F(p[2])); areaR = F(p[3]); break;
                        case "MESH":
                        {
                            var pos = new Vector3(F(p[2]), F(p[3]), F(p[4])); var rot = Quaternion.Euler(0f, F(p[5]), 0f); float sc = F(p[6]);
                            if (!Gear.Static("Maps/" + name, p[1], out var mesh, out var mat)) break;
                            var go = new GameObject(p[1]); go.layer = layer;
                            go.transform.SetParent(root.transform, false); go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = Vector3.one * sc;
                            go.AddComponent<MeshFilter>().sharedMesh = mesh;
                            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            meshes++;
                            if (p.Length > 7 && p[7] != "-" && Gear.Static("Maps/" + name, p[7], out var col, out _, true, false))
                            {
                                var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = col;
                                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = col, transform = go.transform.localToWorldMatrix, area = 0 });
                            }
                            break;
                        }
                    }
                }
                catch (System.Exception e) { DeadeyeScript.Log($"westmap: bad line '{raw}': {e.Message}"); }
            }
            // invisible walls at the edge of the ground: a ring round the canyon, or a square
            if (ring > 0f)
            {
                const int N = 32; float seg = 2f * Mathf.PI * ring / N + 1.5f;
                for (int k = 0; k < N; k++)
                {
                    float a = k * 360f / N;
                    var w = new GameObject("Wall"); w.layer = layer; w.transform.SetParent(root.transform, false);
                    w.transform.localRotation = Quaternion.Euler(0f, a, 0f); w.transform.localPosition = w.transform.localRotation * Vector3.forward * (ring + 1f);
                    w.AddComponent<BoxCollider>().size = new Vector3(seg, 400f, 2f);
                }
            }
            else for (int k = 0; k < 4; k++)
            {
                var w = new GameObject("Wall"); w.layer = layer; w.transform.SetParent(root.transform, false);
                bool x = k < 2; float s = k % 2 == 0 ? 1f : -1f;
                w.transform.localPosition = x ? new Vector3(s * (wall + 1f), 0f, 0f) : new Vector3(0f, 0f, s * (wall + 1f));
                w.AddComponent<BoxCollider>().size = x ? new Vector3(2f, 300f, wall * 2f + 4f) : new Vector3(wall * 2f + 4f, 300f, 2f);
            }
            // the navmesh, around where the fighting is
            int ok = 0;
            var bounds = new Bounds(origin + new Vector3(areaC.x, start.y, areaC.z), new Vector3(areaR * 2f, 120f, areaR * 2f));
            int count = 1; try { count = Mathf.Max(1, NavMesh.GetSettingsCount()); } catch { }
            for (int i = 0; i < count; i++)
            {
                int idx = i;
                DeadeyeScript.Guard("westmap.navbuild", () =>
                {
                    var st = NavMesh.GetSettingsByIndex(idx);
                    var data = NavMeshBuilder.BuildNavMeshData(st, sources, bounds, Vector3.zero, Quaternion.identity);
                    if (data == null) return;
                    var inst = NavMesh.AddNavMeshData(data);
                    if (inst.valid) { nav.Add(inst); ok++; }
                });
            }
            built = name; Physics.SyncTransforms();
            DeadeyeScript.Log($"westmap: {name} built at {origin} - {meshes} meshes, {sources.Count} solid, navmesh for {ok} agent type(s), layer {layer}");
            return true;
        }

        // ------------------------------------------------------------------ every frame
        internal static void Tick()
        {
            if (root == null)
            {
                if (nav.Count > 0) { foreach (var n in nav) DeadeyeScript.Guard("westmap.nav", () => n.Remove()); nav.Clear(); }
                inMap = false; built = null; party.Clear();
                // the Native Lands level in the sandbox list: go straight onto the map when it loads
                if (Lands.LevelId == "DeadeyeNativeLands" && Player.local != null && Player.local.creature != null && Time.time > nextCheck)
                { nextCheck = Time.time + 2f; Go("NativeLands"); }
                return;
            }
            if (!inMap) return;
            var pl = Player.local; var pc = pl != null ? pl.creature : null; if (pc == null) return;
            float now = Time.time;
            // just arrived: on the ground, not in it
            if (now < settleUntil && pc.transform.position.y < origin.y + start.y - 0.8f) { pl.Teleport(origin + start + Vector3.up * 0.6f, Quaternion.Euler(0f, yaw, 0f), false, false); return; }
            if (pc.transform.position.y < origin.y + killY) pl.Teleport(origin + start + Vector3.up * 0.3f, Quaternion.Euler(0f, yaw, 0f), false, true);
            // anyone who falls off the world is gone
            for (int i = party.Count - 1; i >= 0; i--)
            {
                var c = party[i];
                if (c == null || c.isKilled) { party.RemoveAt(i); continue; }
                if (c.transform.position.y < origin.y + killY) { DeadeyeScript.Guard("westmap.fall", () => { c.Kill(); c.Despawn(5f); }); party.RemoveAt(i); }
            }
            if (spawning && now - spawnStarted > 10f) { spawning = false; if (spawnData != null) containerField?.SetValue(spawnData, spawnOld); }   // a spawn that never answered
            if (DeadeyeScript.mapWarParties && DeadeyeScript.natives && !spawning && now >= nextSpawn && party.Count < 4) { nextSpawn = now + Random.Range(3f, 7f); SpawnBrave(pc); }
        }

        // ------------------------------------------------------------------ the war parties: Deadeye's own Native containers
        static readonly System.Reflection.FieldInfo containerField = typeof(CreatureData).GetField("containerID");
        static void SpawnBrave(Creature me)
        {
            int chiefs = 0; foreach (var c in party) if (c != null && Natives.braves.TryGetValue(c, out var b0) && b0.role == Natives.Role.WarChief) chiefs++;
            float r = Random.value;
            string cont = r < 0.38f ? "DeadeyeNativeWarrior" : r < 0.58f ? "DeadeyeNativeEagle" : r < 0.66f ? "DeadeyeNativeEagleSpear" : r < 0.8f ? "DeadeyeNativeDogFighter" : r < 0.92f ? "DeadeyeNativeShaman" : chiefs == 0 ? "DeadeyeNativeChief" : "DeadeyeNativeWarrior";
            bool woman = Random.value < BountyHunters.FemaleShare() * 0.5f && cont != "DeadeyeNativeChief";
            var data = Catalog.GetData<CreatureData>(woman ? "HumanFemale" : "HumanMale", false) ?? Catalog.GetData<CreatureData>("HumanMale", false);
            if (data == null || containerField == null) return;
            // somewhere 22-40 m away on the navmesh, ideally out of sight
            Vector3 pos = Vector3.zero; bool found = false;
            for (int t = 0; t < 20 && !found; t++)
            {
                var want = me.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(22f, 40f);
                if (!NavMesh.SamplePosition(want, out var hit, 6f, NavMesh.AllAreas)) continue;
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(hit.position, me.transform.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                pos = hit.position; found = true;
            }
            if (!found) return;
            string old = containerField.GetValue(data) as string;
            containerField.SetValue(data, cont); spawning = true;
            float rot = Quaternion.LookRotation(me.transform.position - pos).eulerAngles.y;
            DeadeyeScript.Guard("westmap.spawn", () => data.SpawnAsync(pos, rot, null, true, null, c =>
            {
                containerField.SetValue(data, old); spawning = false;
                if (c != null) party.Add(c);
            }));
            spawnStarted = Time.time; spawnData = data; spawnOld = old;
        }
    }
}
