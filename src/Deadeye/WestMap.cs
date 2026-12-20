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
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(60)]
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
            DeadeyeScript.Guard("westmap.bring", BringLevelPieces);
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
            var bounds = new Bounds(origin + new Vector3(areaC.x, start.y, areaC.z), new Vector3(areaR * 2f, 70f, areaR * 2f));
            int count = 1; try { count = Mathf.Max(1, NavMesh.GetSettingsCount()); } catch { }
            for (int i = 0; i < Mathf.Min(count, 3); i++)
            {
                int idx = i;
                DeadeyeScript.Guard("westmap.navbuild", () =>
                {
                    var st = NavMesh.GetSettingsByIndex(idx);
                    // coarse enough to build in a moment on the headset (the default 1/3 of the agent radius is far too fine here)
                    st.overrideVoxelSize = true; st.voxelSize = Mathf.Max(0.2f, st.agentRadius * 0.66f);
                    st.overrideTileSize = true; st.tileSize = 128;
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
        // ------------------------------------------------------------------ 0.36: the level's own sandbox pieces come up with you
        // The map is built above the level it borrows (the Arena): its spawn book stand and its wave spawn points would be left far
        // below. They're found by their component names and moved onto the map - the book beside you, the spawn points round the
        // bowl - so the item book, the NPC book and waves all work on the map.
        static readonly System.Collections.Generic.HashSet<Transform> brought = new System.Collections.Generic.HashSet<Transform>();
        static void BringLevelPieces()
        {
            var sb = new System.Text.StringBuilder(); int books = 0, points = 0;
            Vector3 home = origin + start; Quaternion face = Quaternion.Euler(0f, yaw, 0f);
            foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>())
            {
                if (mb == null || (root != null && mb.transform.IsChildOf(root.transform))) continue;
                var tn = mb.GetType().Name;
                bool book = tn.Contains("ItemSpawner") && tn.StartsWith("UI") || tn.Contains("CreatureSpawner") && tn.StartsWith("UI") || tn.Contains("WaveSelector") || tn == "UIWaveSpawner" || tn.Contains("SpawnerBook") || tn == "Book";
                if (book)
                {
                    var t = mb.transform;                                                    // the stand: climb while it stays a small object
                    while (t.parent != null && t.parent.GetComponentsInChildren<Renderer>(true).Length < 40 && t.parent.parent != null) t = t.parent;
                    if (brought.Contains(t)) continue; brought.Add(t);
                    var at = home + face * new Vector3(1.6f + 0.9f * books, 0f, 1.8f);
                    if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var h, 10f, ~0, QueryTriggerInteraction.Ignore)) at = h.point;
                    t.position = at; t.rotation = Quaternion.LookRotation(home - at, Vector3.up) * Quaternion.Euler(0f, 0f, 0f);
                    books++; sb.Append(tn).Append(":").Append(t.name).Append(' ');
                }
                else if (tn == "WaveSpawner")
                {
                    if (brought.Contains(mb.transform)) continue; brought.Add(mb.transform);
                    mb.transform.position = home;
                    // its spawn points: any transform list on it
                    foreach (var f in mb.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                    {
                        if (!(f.GetValue(mb) is System.Collections.IList list)) continue;
                        int k = 0, n = list.Count;
                        foreach (var o in list)
                        {
                            Transform pt = o as Transform ?? (o as Component)?.transform;
                            if (pt == null) continue;
                            float a = (k++ + 0.5f) / Mathf.Max(1, n) * 360f;
                            var want = home + Quaternion.Euler(0f, a, 0f) * Vector3.forward * Random.Range(24f, 34f);
                            if (NavMesh.SamplePosition(want, out var nh, 8f, NavMesh.AllAreas)) want = nh.position;
                            else if (Physics.Raycast(want + Vector3.up * 60f, Vector3.down, out var rh, 120f, ~0, QueryTriggerInteraction.Ignore)) want = rh.point;
                            pt.position = want; pt.rotation = Quaternion.LookRotation(home - want); points++;
                        }
                    }
                    sb.Append("WaveSpawner ");
                }
            }
            DeadeyeScript.Log($"westmap: brought up {books} book piece(s), {points} wave spawn point(s): {sb}");
        }

        static bool navWarned;
        static void SpawnBrave(Creature me)
        {
            int chiefs = 0; foreach (var c in party) if (c != null && Natives.braves.TryGetValue(c, out var b0) && b0.role == Natives.Role.WarChief) chiefs++;
            float r = Random.value;
            string cont = r < 0.38f ? "DeadeyeNativeWarrior" : r < 0.58f ? "DeadeyeNativeEagle" : r < 0.66f ? "DeadeyeNativeEagleSpear" : r < 0.8f ? "DeadeyeNativeDogFighter" : r < 0.92f ? "DeadeyeNativeShaman" : chiefs == 0 ? "DeadeyeNativeChief" : "DeadeyeNativeWarrior";
            bool woman = Random.value < BountyHunters.FemaleShare() * 0.5f && cont == "DeadeyeNativeWarrior";
            // Deadeye's own creature for each kind of brave: the game always makes him with his own container
            string cid = woman ? "DeadeyeNativeWarriorWoman" : cont == "DeadeyeNativeEagle" ? "DeadeyeNativeEagleEye" : cont;
            var data = Catalog.GetData<CreatureData>(cid, false);
            if (data == null) { DeadeyeScript.Log("westmap: no creature " + cid); return; }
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
            for (int t = 0; t < 12 && !found; t++)                                        // no walkable map found: onto the ground anyway
            {
                var want = me.transform.position + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(18f, 32f);
                if (Physics.Raycast(want + Vector3.up * 60f, Vector3.down, out var rh, 120f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Angle(rh.normal, Vector3.up) < 25f)
                { pos = rh.point; found = true; if (!navWarned) { navWarned = true; DeadeyeScript.Log("westmap: no navmesh here - braves placed on the ground"); } }
            }
            if (!found) return;
            spawning = true;
            float rot = Quaternion.LookRotation(me.transform.position - pos).eulerAngles.y;
            DeadeyeScript.Guard("westmap.spawn", () => data.SpawnAsync(pos, rot, null, false, null, c =>
            {
                spawning = false;
                if (c != null) { party.Add(c); Natives.forced[c] = cont; }
            }));
            spawnStarted = Time.time; spawnData = null;
        }
    }
}
