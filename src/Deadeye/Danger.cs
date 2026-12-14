// Deadeye - danger sense. Deadeye replaces your slow-mo, so it also does what slow-mo is for: when an enemy draws a bow on you or
// levels a gun at you, Deadeye kicks in for a moment and shows the line his shot will take - a red line from his weapon - so you
// can step out of it. Costs a little core; won't fire again for a few seconds. Setting: "Danger sense".
using System;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(16)]
        [ModOption("Danger sense", "When an enemy draws a bow or aims a gun at you, Deadeye kicks in for a moment and shows his line of fire. Needs Starts on its own.", defaultValueIndex = 1)]
        public static bool dangerSense = true;

        static float nextDanger, dangerReady;
        static void Danger(Creature me, float now)
        {
            Lines.Tick(now);
            if (!dangerSense || Level < 1 || now < nextDanger) return;
            nextDanger = now + 0.1f;
            var head = Player.local.head; if (head == null) return;
            Vector3 hp = head.transform.position;
            foreach (var c in Creature.allActive)
            {
                if (c == null || c.isPlayer || c.isKilled || c.factionId == me.factionId || c.brain == null) continue;
                if ((c.transform.position - hp).sqrMagnitude > 40f * 40f) continue;
                if (c.brain.isUnconscious) continue;
                foreach (var h in new[] { c.handRight, c.handLeft })
                {
                    var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null; if (it == null) continue;
                    Vector3 o, d; bool aiming;
                    if (Guns.IsGun(it)) { Guns.Barrel(it, out o, out d); aiming = Vector3.Angle(d, hp - o) < 7f; }
                    else if (Bow(it, out o, out d)) aiming = Vector3.Angle(d, hp - o) < 12f;
                    else continue;
                    if (!aiming) continue;
                    Lines.Show(c, it, o, d);
                    if (state == State.Idle && now >= dangerReady)
                    {
                        dangerReady = now + 5f;
                        StartOwn("danger sense: " + (c.data != null ? c.data.id : "enemy") + " is aiming at you", 1.6f);
                        Core.Use(0.25f);
                    }
                }
            }
        }

        // a drawn bow: the item has a bow string pulled back (found by name, so it works with modded bows too)
        static readonly Dictionary<Type, MemberInfo> pullMember = new Dictionary<Type, MemberInfo>();
        static readonly Dictionary<Item, List<MonoBehaviour>> bowStrings = new Dictionary<Item, List<MonoBehaviour>>();
        static bool Bow(Item it, out Vector3 o, out Vector3 d)
        {
            o = it.transform.position; d = it.transform.forward;
            if (!bowStrings.TryGetValue(it, out var strings))
            {
                strings = new List<MonoBehaviour>();
                foreach (var m0 in it.GetComponentsInChildren<MonoBehaviour>())
                    if (m0 != null && m0.GetType().Name.IndexOf("BowString", StringComparison.OrdinalIgnoreCase) >= 0) strings.Add(m0);
                if (bowStrings.Count > 128) bowStrings.Clear();
                bowStrings[it] = strings;
            }
            foreach (var mb in strings)
            {
                if (mb == null) continue;
                var t = mb.GetType();
                if (!pullMember.TryGetValue(t, out var m))
                {
                    m = null;
                    foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                        if (f.FieldType == typeof(float) && f.Name.IndexOf("pull", StringComparison.OrdinalIgnoreCase) >= 0) { m = f; break; }
                    if (m == null)
                        foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                            if (p.PropertyType == typeof(float) && p.CanRead && p.Name.IndexOf("pull", StringComparison.OrdinalIgnoreCase) >= 0) { m = p; break; }
                    pullMember[t] = m;
                }
                float pull = 0f;
                try { pull = m is FieldInfo fi ? (float)fi.GetValue(mb) : m is PropertyInfo pi ? (float)pi.GetValue(mb) : 0f; } catch { }
                if (pull < 0.45f) return false;
                // the arrow flies from the string through the bow: string -> grip
                o = mb.transform.position; Vector3 grip = it.transform.position;
                d = (grip - o).sqrMagnitude > 0.001f ? (grip - o).normalized : it.transform.forward;
                return true;
            }
            return false;
        }

        /// The red lines: one per weapon, following his aim, fading after a moment.
        static class Lines
        {
            sealed class L { public LineRenderer lr; public Item it; public Creature c; public Vector3 o, d; public float until; }
            static readonly List<L> lines = new List<L>();
            internal static void Show(Creature c, Item it, Vector3 o, Vector3 d)
            {
                L l = lines.Find(x => x.it == it);
                if (l == null)
                {
                    var go = new GameObject("Deadeye_DangerLine");
                    var lr = go.AddComponent<LineRenderer>(); lr.sharedMaterial = Visuals.LineMat; lr.positionCount = 2; lr.useWorldSpace = true;
                    lr.numCapVertices = 2; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                    l = new L { lr = lr, it = it, c = c }; lines.Add(l);
                }
                l.o = o; l.d = d; l.until = Time.unscaledTime + 1.6f;
            }
            internal static void Tick(float now)
            {
                for (int i = lines.Count - 1; i >= 0; i--)
                {
                    var l = lines[i];
                    if (l.lr == null || now > l.until + 0.4f || l.it == null) { if (l.lr != null) UnityEngine.Object.Destroy(l.lr.gameObject); lines.RemoveAt(i); continue; }
                    // keep following his aim while he holds it
                    if (Guns.IsGun(l.it)) Guns.Barrel(l.it, out l.o, out l.d);
                    float len = 30f;
                    foreach (var hit in Physics.RaycastAll(l.o, l.d, 30f, ~0, QueryTriggerInteraction.Ignore))      // stops at the first thing that isn't him or his gun
                    {
                        if (hit.distance >= len) continue;
                        var hc = hit.collider; if (hc == null) continue;
                        if (hc.GetComponentInParent<Item>() == l.it || (l.c != null && hc.GetComponentInParent<Creature>() == l.c)) continue;
                        len = hit.distance;
                    }
                    float a = Mathf.Clamp01((l.until + 0.4f - now) / 0.4f);
                    var col = LethalColor(); col.a = 0.85f * a;
                    l.lr.SetPosition(0, l.o); l.lr.SetPosition(1, l.o + l.d * len);
                    l.lr.startWidth = 0.012f; l.lr.endWidth = 0.03f;
                    l.lr.startColor = col; var e = col; e.a *= 0.35f; l.lr.endColor = e;
                }
            }
        }
    }
}
