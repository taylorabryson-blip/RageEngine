using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Spells on guns: a gun you hold can be imbued like a sword (fire, lightning, gravity...), and every bullet it fires carries
    /// that imbue to its target. Everything here goes through reflection on the game's own imbue code, so a game update that
    /// renames something only turns this off (and says so in the log) - it never breaks Deadeye.
    internal static class GunImbue
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly HashSet<Item> done = new HashSet<Item>();
        static float next;
        static bool warned;

        internal static void Tick()
        {
            if (!DeadeyeScript.imbueGuns || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;
            var pc = Player.local != null ? Player.local.creature : null; if (pc == null) return;
            var g = Guns.HeldGun(pc);
            // 0.34: only when a hand with a spell ready comes to the gun - setting a gun up for spells rebuilds its colliders, which
            // is a hitch, so it no longer happens the moment you pick a gun up
            if (g != null && !done.Contains(g) && SpellHandNear(pc, g)) { done.Add(g); MakeImbuable(g); }
            if (done.Count > 64) done.RemoveWhere(i => i == null);
        }

        static bool SpellHandNear(Creature pc, Item gun)
        {
            foreach (var h in new[] { pc.handLeft, pc.handRight })
            {
                if (h == null || (h.grabbedHandle != null && h.grabbedHandle.item == gun)) continue;
                var caster = Get(h, "caster"); if (caster == null) continue;
                var spell = Get(caster, "spellInstance"); if (spell == null) continue;
                if ((h.transform.position - gun.transform.position).sqrMagnitude < 0.35f * 0.35f) return true;
            }
            return false;
        }

        static IList Groups(Item item) => item == null ? null : item.GetType().GetField("colliderGroups", F)?.GetValue(item) as IList;
        static object Get(object o, string n) { if (o == null) return null; var t = o.GetType(); var f = t.GetField(n, F); if (f != null) return f.GetValue(o); var p = t.GetProperty(n, F); return p != null && p.CanRead ? p.GetValue(o) : null; }

        /// Gives each part of the gun an imbue slot (as if it were metal) when its maker didn't.
        static void MakeImbuable(Item gun)
        {
            var groups = Groups(gun); if (groups == null) { Warn("no colliderGroups on items"); return; }
            int made = 0, had = 0;
            foreach (var cg in groups)
            {
                if (cg == null) continue;
                if (Get(cg, "imbue") != null) { had++; continue; }
                var data = Get(cg, "data"); if (data == null) continue;
                var tf = data.GetType().GetField("imbueType", F); if (tf == null || !tf.FieldType.IsEnum) continue;
                try
                {
                    var metal = Enum.Parse(tf.FieldType, "Metal");
                    var copy = data.GetType().GetMethod("MemberwiseClone", F).Invoke(data, null);   // this gun only, not every gun of its kind
                    tf.SetValue(copy, metal);
                    var load = cg.GetType().GetMethod("Load", F, null, new[] { data.GetType() }, null);
                    if (load == null) continue;
                    load.Invoke(cg, new[] { copy });
                    if (Get(cg, "imbue") != null) made++;
                }
                catch (Exception e) { Warn("imbue setup: " + (e.InnerException ?? e).Message); }
            }
            DeadeyeScript.Log($"imbue: {gun.data?.id} - {had} part(s) already took spells, {made} made to take them");
        }

        /// The spell on the gun right now (and how much), if any.
        static bool Spell(Item gun, out object spell, out float energy)
        {
            spell = null; energy = 0f;
            var groups = Groups(gun); if (groups == null) return false;
            foreach (var cg in groups)
            {
                var im = Get(cg, "imbue"); if (im == null) continue;
                var s = Get(im, "spellCastBase"); var e = Get(im, "energy");
                if (s != null && e is float f && f > 0.5f && f > energy) { spell = s; energy = f; }
            }
            return spell != null;
        }

        /// A bullet just left an imbued gun: give it the same spell.
        internal static void OnBullet(Item gun, Item bullet)
        {
            if (!DeadeyeScript.imbueGuns || gun == null || bullet == null) return;
            if (!Spell(gun, out var spell, out var energy)) return;
            if (!done.Contains(bullet)) { done.Add(bullet); MakeImbuable(bullet); }
            var groups = Groups(bullet); if (groups == null) return;
            var pc = Player.local != null ? Player.local.creature : null;
            foreach (var cg in groups)
            {
                var im = Get(cg, "imbue"); if (im == null) continue;
                foreach (var m in im.GetType().GetMethods(F))
                {
                    if (m.Name != "Transfer") continue;
                    var ps = m.GetParameters(); if (ps.Length < 2 || !ps[0].ParameterType.IsInstanceOfType(spell)) continue;
                    var args = new object[ps.Length]; args[0] = spell; args[1] = Mathf.Max(energy, 50f);
                    for (int i = 2; i < ps.Length; i++) args[i] = ps[i].ParameterType.IsInstanceOfType(pc) ? pc : ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
                    try { m.Invoke(im, args); } catch (Exception e) { Warn("imbue transfer: " + (e.InnerException ?? e).Message); }
                    break;
                }
            }
        }

        static void Warn(string s) { if (warned) return; warned = true; DeadeyeScript.Log("imbue: " + s + " - guns can't take spells in this game version"); }
    }
}
