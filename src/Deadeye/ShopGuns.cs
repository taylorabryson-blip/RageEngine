using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Guns in the shop: once you have Deadeye, the shop's weapon racks stock guns - a revolver and its ammo from the first tier on,
    /// shotguns from tier 2, more of them the higher the tier. They're weighted so heavily that a rack of weapons all but always
    /// holds at least one gun or box of rounds. Needs the gun mods installed (it uses whatever of them it finds).
    internal static class ShopGuns
    {
        static bool done; static float next;
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static int stockedFor = 99;
        internal static void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 5f;
            if (DeadeyeScript.Level < 1 || !DeadeyeScript.shopGuns) return;
            if (!done) { done = true; DeadeyeScript.Guard("shop.stock", Stock); }
            int standing = Honor.Standing;                                          // 1 high, 0 middling, -1 low
            if (standing != stockedFor) { stockedFor = standing; DeadeyeScript.Guard("shop.honor", () => HonorStock(standing)); }
        }

        // ------------------------------------------------------------------ what your honor puts on the racks
        //   high honor - the lawman's stock: rifles, repeaters and carbines, the coach gun, more rounds, Snake Oil
        //   low honor  - the outlaw's stock: sawed-offs, extra pistols and revolvers, more rounds, cigars
        static readonly List<string> honorAdded = new List<string>(); static readonly HashSet<string> baseIds = new HashSet<string>();
        static readonly string[] rifleWords = { "rifle", "repeater", "carbine", "winchester", "springfield", "henry", "lancaster", "litchfield", "evans", "bolt", "musket" };
        static readonly string[] pistolWords = { "revolver", "pistol", "colt", "schofield", "cattleman", "lemat", "volcanic", "mauser", "navy", "deringer", "derringer" };
        static bool Has(string s, string[] w) { foreach (var x in w) if (s.Contains(x)) return true; return false; }
        static void HonorStock(int standing)
        {
            var tables = new List<LootTable>();
            for (int tier = 0; tier <= 4; tier++) { var t = Catalog.GetData<LootTable>("Shop_WeaponRack_T" + tier, false); if (t != null) tables.Add(t); }
            foreach (var t in tables) Remove(t, honorAdded);
            honorAdded.Clear();
            if (standing == 0) { DeadeyeScript.Log("shop: middling honor - the plain stock"); return; }
            var items = Catalog.GetDataList(Category.Item); if (items == null) return;
            var want = new List<string>(); string ammo = null;
            foreach (var d in items)
            {
                if (!(d is ItemData it) || it.id == null) continue;
                var pf = it.GetType().GetField("prefabAddress")?.GetValue(it) as string ?? "";
                if (pf == StarterKit.LoaderPrefabPublic || pf == StarterKit.AmmoPrefabPublic) ammo = ammo ?? it.id;
                if (it.type != ItemData.Type.Weapon && it.id != DeadeyeScript.SnakeOilId && it.id != DeadeyeScript.CigarId) continue;
                var n = ((it.id ?? "") + " " + (it.displayName ?? "")).ToLowerInvariant();
                if (n.Contains("gunpowder") || n.Contains("npc")) continue;
                if (standing > 0 && (Has(n, rifleWords) || it.id == "CoachGun" || it.id == DeadeyeScript.SnakeOilId)) want.Add(it.id);
                if (standing < 0 && (n.Contains("sawoff") || n.Contains("sawed") || (Has(n, pistolWords) && !Has(n, rifleWords)) || it.id == DeadeyeScript.CigarId)) want.Add(it.id);
            }
            want.RemoveAll(x => baseIds.Contains(x));                                  // the plain stock stays as it is
            int added = 0;
            for (int i = 0; i < tables.Count; i++)
            {
                var picks = new List<(string, float)>(); foreach (var id in want) picks.Add((id, 0.3f / Mathf.Max(1, want.Count) * (1 + i * 0.5f)));
                added += Add(tables[i], picks);
            }
            honorAdded.AddRange(want);
            DeadeyeScript.Log($"shop: {(standing > 0 ? "high" : "low")} honor stock - {want.Count} items, {added} entries");
        }
        static void Remove(LootTable table, List<string> ids)
        {
            if (ids.Count == 0) return;
            var levels = table.GetType().GetField("levelledDrops", F)?.GetValue(table) as IList; if (levels == null) return;
            foreach (var lvl in levels)
            {
                var drops = lvl.GetType().GetField("drops", F)?.GetValue(lvl) as IList; if (drops == null) continue;
                for (int i = drops.Count - 1; i >= 0; i--)
                {
                    var d = drops[i]; var id = d.GetType().GetField("referenceID", F)?.GetValue(d) as string;
                    if (id != null && ids.Contains(id) && drops.Count > 1) drops.RemoveAt(i);
                }
            }
        }

        static void Stock()
        {
            string colt = null, ammo = null; var shotguns = new List<string>();
            var items = Catalog.GetDataList(Category.Item); if (items == null) return;
            foreach (var d in items)
            {
                if (!(d is ItemData it) || it.id == null) continue;
                var pf = it.GetType().GetField("prefabAddress")?.GetValue(it) as string ?? "";
                if (pf == "vy.ColtPolice") colt = it.id;
                else if (pf == StarterKit.LoaderPrefabPublic || pf == StarterKit.AmmoPrefabPublic) ammo = ammo ?? it.id;
                foreach (var s in new[] { "CoachGun", "DoubleBarrelShotgun", "SawOffShotgun", "DoubleBarrelShotgun2" }) if (it.id == s) shotguns.Add(s);
            }
            if (colt != null) baseIds.Add(colt); baseIds.Add(DeadeyeScript.SnakeOilId); if (ammo != null) baseIds.Add(ammo); foreach (var sg in shotguns) baseIds.Add(sg);
            if (colt == null && shotguns.Count == 0) { DeadeyeScript.Log("shop: no gun mods installed, nothing to stock"); return; }
            int added = 0;
            for (int tier = 0; tier <= 4; tier++)
            {
                var table = Catalog.GetData<LootTable>("Shop_WeaponRack_T" + tier, false);
                if (table == null) continue;
                var picks = new List<(string id, float share)>();
                if (colt != null) picks.Add((colt, tier <= 1 ? 0.35f : 0.2f));
                if (ammo != null) picks.Add((ammo, 0.2f));
                if (Catalog.GetData<ItemData>(DeadeyeScript.SnakeOilId, false) != null) picks.Add((DeadeyeScript.SnakeOilId, 0.08f));   // a bottle now and then
                if (tier >= 2) foreach (var s in shotguns) picks.Add((s, 0.25f / Mathf.Max(1, shotguns.Count) * (tier - 1)));
                added += Add(table, picks);
            }
            DeadeyeScript.Log($"shop: {added} gun entries on the weapon racks");
        }

        /// Adds drops so that these items take `share` of each level's total weight (0.35 = about a third of picks).
        static int Add(LootTable table, List<(string id, float share)> picks)
        {
            var levels = table.GetType().GetField("levelledDrops", F)?.GetValue(table) as IList; if (levels == null) return 0;
            int n = 0;
            foreach (var lvl in levels)
            {
                var drops = lvl.GetType().GetField("drops", F)?.GetValue(lvl) as IList; if (drops == null || drops.Count == 0) continue;
                var proto = drops[0]; var dt = proto.GetType();
                float total = 0f; foreach (var d in drops) total += (float)(dt.GetField("probabilityWeight", F)?.GetValue(d) ?? 0f);
                foreach (var (id, share) in picks)
                {
                    bool have = false; foreach (var d in drops) if ((dt.GetField("referenceID", F)?.GetValue(d) as string) == id) have = true;
                    if (have) continue;
                    var c = typeof(object).GetMethod("MemberwiseClone", F).Invoke(proto, null);
                    dt.GetField("referenceID", F)?.SetValue(c, id);
                    var refF = dt.GetField("reference", F); if (refF != null && refF.FieldType.IsEnum) refF.SetValue(c, Enum.Parse(refF.FieldType, "Item"));
                    dt.GetField("probabilityWeight", F)?.SetValue(c, Mathf.Max(0.5f, total * share / Mathf.Max(0.05f, 1f - share)));
                    foreach (var f in dt.GetFields(F)) if (f.FieldType == typeof(ItemData)) f.SetValue(c, Catalog.GetData<ItemData>(id, false));
                    drops.Add(c); n++;
                }
            }
            // let the table recount its weights and look up its items again
            foreach (var mn in new[] { "OnCatalogRefresh", "CalculateWeight", "CalculateWeights" })
            {
                var m = table.GetType().GetMethod(mn, F, null, Type.EmptyTypes, null);
                if (m != null) { try { m.Invoke(table, null); } catch { } }
            }
            return n;
        }
    }
}
