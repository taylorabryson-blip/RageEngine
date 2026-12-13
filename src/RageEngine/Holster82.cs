// Rage Engine 0.82 - your left hip holster works again with VY's Shotgun Pack installed. That pack replaces the game's
// hip holster settings with ones that only take a bayonet - so nothing else would go on your hip. Rage Engine puts
// the game's own rule back (anything goes), and a bayonet still fits.
using System;
using System.Collections;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static float nextHolster82; static int holsterFixed82;
        void TickHolster82()
        {
            if (Time.time < nextHolster82 || holsterFixed82 >= 3) return;
            nextHolster82 = Time.time + 10f;
            var asm = typeof(Item).Assembly;
            var hd = asm.GetType("ThunderRoad.HolderData"); var cat = asm.GetType("ThunderRoad.Catalog");
            if (hd == null || cat == null) { holsterFixed82 = 3; return; }
            MethodInfo get = null;
            foreach (var m in cat.GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (m.Name == "GetData" && m.IsGenericMethodDefinition && m.GetParameters().Length >= 1 && m.GetParameters()[0].ParameterType == typeof(string)) { get = m; break; }
            if (get == null) { holsterFixed82 = 3; return; }
            var g = get.MakeGenericMethod(hd);
            foreach (var id in new[] { "HolderHips", "HolderHipsLeft", "HolderHipsRight" })
            {
                object data = null;
                try { var ps = g.GetParameters(); var args = new object[ps.Length]; args[0] = id; for (int i = 1; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : (ps[i].ParameterType == typeof(bool) ? (object)false : null); data = g.Invoke(null, args); } catch { }
                if (data == null) continue;
                var tf = hd.GetField("tagFilter"); var slots = hd.GetField("slots");
                if (tf == null || slots == null) continue;
                var list = slots.GetValue(data) as IList;
                string mode = tf.GetValue(data)?.ToString();
                // a holster that only takes a bayonet: give it back the game's own rule
                if (mode == "NoneExcept" && list != null && list.Count == 1 && list[0] is string s0 && s0 == "Bayonet")
                {
                    try { tf.SetValue(data, Enum.Parse(tf.FieldType, "AnyExcept")); list.Clear(); holsterFixed82++; Log($"holster: {id} was bayonet-only (another mod) - put back to take anything"); } catch (Exception e) { Fail42("holster82", e); }
                }
            }
        }
    }
}
