// Deadeye - extra things that light up in Deadeye:
//   Eagle Eyes (tier 3): things you can throw nearby, and treasure chests (through walls).
//   Golems: the dungeon golem isn't an NPC, but Deadeye works on him too: his crystals (weak points) glow red and can be marked,
//   and everything you throw or shoot at a mark on him locks on.
using System;
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Extras
    {
        struct Glow { public Transform t; public Vector3 local; public Color col; public float size; }
        static readonly List<Glow> glows = new List<Glow>();
        static readonly List<Visuals.Quad> quads = new List<Visuals.Quad>();
        static float nextScan, nextHeavy;
        static readonly List<Transform> chests = new List<Transform>(), golemSpots = new List<Transform>();
        internal static List<Transform> GolemSpots => golemSpots;
        static Type golemType, crystalType; static bool typesLooked;

        internal static void Late(bool active, float fade)
        {
            var pl = Player.local;
            if (!active || fade < 0.05f || pl == null || pl.head == null || pl.head.cam == null || DeadeyeScript.Level < 1) { Clear(); return; }
            var cam = pl.head.cam.transform; float now = Time.unscaledTime;
            if (now >= nextScan) { nextScan = now + 0.4f; Scan(pl, cam, now); }
            while (quads.Count < glows.Count) quads.Add(Visuals.Get(2));
            while (quads.Count > glows.Count) { Visuals.Put(quads[quads.Count - 1]); quads.RemoveAt(quads.Count - 1); }
            for (int i = 0; i < glows.Count; i++)
            {
                var g = glows[i];
                if (g.t == null) { quads[i].r.enabled = false; continue; }
                Vector3 p = g.t.TransformPoint(g.local);
                float pulse = 0.85f + 0.15f * Mathf.Sin(now * 4f + i);
                var c = g.col; c.a = fade * pulse;
                Visuals.PlacePatch(quads[i], p + (cam.position - p).normalized * 0.05f, g.size, g.size, cam.up, c, cam);
            }
        }

        static void Clear()
        {
            foreach (var q in quads) Visuals.Put(q);
            quads.Clear(); glows.Clear();
        }

        static void Scan(Player pl, Transform cam, float now)
        {
            glows.Clear();
            // the golem and his crystals
            if (!typesLooked) { typesLooked = true; golemType = Find("ThunderRoad.Golem"); crystalType = Find("ThunderRoad.GolemCrystal"); }
            if (now >= nextHeavy)
            {
                nextHeavy = now + 2f;
                golemSpots.Clear(); chests.Clear();
                DeadeyeScript.Guard("golem.find", () =>
                {
                    if (crystalType != null)
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(crystalType)) if (o is Component c && c.gameObject.activeInHierarchy) golemSpots.Add(c.transform);
                    if (golemSpots.Count == 0 && golemType != null)
                        foreach (var o in UnityEngine.Object.FindObjectsOfType(golemType))
                            if (o is Component g)
                                foreach (var t in g.GetComponentsInChildren<Transform>(false))
                                    if (t.name.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0 && t.GetComponent<Renderer>() != null) golemSpots.Add(t);
                });
                if (DeadeyeScript.EagleEyes)
                    DeadeyeScript.Guard("chests.find", () =>
                    {
                        foreach (var mb in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                        {
                            if (mb == null || !mb.isActiveAndEnabled) continue;
                            var n = mb.GetType().Name;
                            if (n.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0 && !chests.Contains(mb.transform)) chests.Add(mb.transform);
                            if (chests.Count > 24) break;
                        }
                    });
            }
            var red = DeadeyeScript.LethalColor();
            foreach (var t in golemSpots) if (t != null) glows.Add(new Glow { t = t, col = red, size = 0.35f });
            if (!DeadeyeScript.EagleEyes) return;
            var gold = new Color(1f, 0.78f, 0.3f);
            foreach (var t in chests) if (t != null) glows.Add(new Glow { t = t, local = Vector3.up * 0.35f, col = gold, size = 0.6f });
            // things you could throw: loose items near you
            var all = Item.allActive; if (all == null) return;
            Vector3 cp = cam.position, fwd = cam.forward; int n2 = 0;
            foreach (var it in all)
            {
                if (it == null || it.mainHandler != null || it.holder != null || it.physicBody == null || it.isFlying) continue;
                if (it.physicBody.mass > 8f) continue;
                Vector3 d = it.transform.position - cp; float dist = d.magnitude;
                if (dist > 15f || Vector3.Dot(fwd, d / Mathf.Max(0.01f, dist)) < 0.3f) continue;
                glows.Add(new Glow { t = it.transform, col = new Color(0.98f, 0.9f, 0.74f, 1f), size = 0.18f });
                if (++n2 >= 30) break;
            }
        }

        static Type Find(string full)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { var t = a.GetType(full, false); if (t != null) return t; } catch { }
            }
            return null;
        }
    }
}
