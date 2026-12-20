// Deadeye - adds a "Deadeye" choice to Crystal Hunt's starting kits (Deadeye crystal + slow-mo, plus the Colt Police .38 when that mod is installed).
// The game mode isn't overwritten: the choice is added to its list at runtime, so other mods and game updates are left alone.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;

namespace Deadeye
{
    internal static class StarterKit
    {
        internal static bool WildWestPack;
        internal const string ContainerId = "CrystalHuntStartingEquipmentDeadeye";
        static bool done;

        internal static void TryAdd()
        {
            if (done) return;
            object gmCat;
            try { gmCat = Enum.Parse(typeof(Category), "GameMode"); } catch { done = true; DeadeyeScript.Log("starter kit: no GameMode catalog category"); return; }
            var list = Catalog.GetDataList((Category)gmCat);
            if (list == null || list.Count == 0) return;                     // catalog not ready yet; try again later
            done = true;
            try { ArmGunslingers(); } catch (Exception e) { DeadeyeScript.Log("gunslingers: " + e.Message); }
            try { Western(); } catch (Exception e) { DeadeyeScript.Log("western clothes: " + e.Message); }
            CatalogData kit = null;
            var cons = Catalog.GetDataList(Category.Container);
            if (cons != null) foreach (var x in cons) if (x != null && x.id == ContainerId) { kit = x; break; }
            if (kit == null) { DeadeyeScript.Log("starter kit container not loaded"); return; }
            bool colt = false;
            try { colt = AddColt(kit); } catch (Exception e) { DeadeyeScript.Log("starter kit revolver: " + e.Message); }
            // no hat in the kit: a hat is clothing, and as a kit item the game parked it in your left slot, where it could never be taken out
            // (that left slot looked broken). It comes back as clothing once Deadeye's own hat is built.
            foreach (var d in list)
            {
                if (d == null || d.id != "CrystalHunt") continue;
                var f = d.GetType().GetField("playerInventoryStart", BindingFlags.Public | BindingFlags.Instance);
                if (!(f?.GetValue(d) is IList starts) || starts.Count == 0) { DeadeyeScript.Log("starter kit: CrystalHunt has no playerInventoryStart list"); return; }
                foreach (var s in starts) if ((s.GetType().GetField("containerID")?.GetValue(s) as string) == ContainerId) return;
                var template = starts[1 < starts.Count ? 1 : 0];                // Body's entry
                var t = template.GetType();
                var mine = Activator.CreateInstance(t);
                foreach (var fi in t.GetFields(BindingFlags.Public | BindingFlags.Instance)) fi.SetValue(mine, fi.GetValue(template));
                Set(t, mine, "containerID", ContainerId);
                Set(t, mine, "titleTextID", null);
                Set(t, mine, "titleText", "Deadeye");
                Set(t, mine, "descriptionTextID", null);
                Set(t, mine, "descriptionText", colt
                    ? "Start with Deadeye already learned (it replaces your slow-mo), the Deadeye crystal core and a Colt Police .38 Special with speed loaders. Unlearn Deadeye to get plain slow-mo back."
                    : "Start with Deadeye already learned (it replaces your slow-mo) and the Deadeye crystal core. Unlearn Deadeye to get plain slow-mo back.");
                starts.Add(mine);
                DeadeyeScript.Log("added the Deadeye starting kit to Crystal Hunt");
                return;
            }
        }
        // The Colt Police .38 Special (vyvince1997's mod) is found by its prefab address, so its item id doesn't matter.
        // Without that mod installed nothing is added and the kit stays crystal + slow-mo.
        const string ColtPrefab = "vy.ColtPolice", LoaderPrefab = "vy.ColtPolice_LoaderPouch", AmmoPrefab = "vy.ColtPolice_AmmoPouch";
        internal const string LoaderPrefabPublic = LoaderPrefab, AmmoPrefabPublic = AmmoPrefab;

        static bool AddColt(CatalogData kit)
        {
            ItemData gun = null, pouch = null, ammo = null, holster = null; int holsterScore = -1;
            var items = Catalog.GetDataList(Category.Item);
            if (items == null) return false;
            foreach (var d in items)
            {
                if (!(d is ItemData it)) continue;
                string a = Prefab(it);
                if (a == ColtPrefab) gun = it; else if (a == LoaderPrefab) pouch = it; else if (a == AmmoPrefab) ammo = it;
                // a holster with the gun in it, from the gun pack: found by name so any version of the pack works
                var n = ((it.id ?? "") + " " + (a ?? "") + " " + (it.displayName ?? "")).ToLowerInvariant();
                // 0.36: only the Colt Police's own holster - any other holster carries a different gun than the ammo we hand out
                var nn = n.Replace(" ", "").Replace("_", "").Replace(".", "");
                if (n.Contains("holster") && !n.Contains("npc") && nn.Contains("coltpolice"))
                {
                    int sc = ((a ?? "").StartsWith("vy.") ? 2 : 0) + 1;
                    if (sc > holsterScore) { holsterScore = sc; holster = it; }
                }
            }
            if (holster != null) DeadeyeScript.Log("starter kit: holster found - " + holster.id + " (" + Prefab(holster) + ")");
            if (gun == null && holster == null) { DeadeyeScript.Log("starter kit: Colt Police .38 not installed, kit stays crystal + slow-mo"); return false; }
            var first = holster ?? gun;                                           // the holster comes with its gun in it
            if (!(kit.GetType().GetField("containerContents")?.GetValue(kit) is IList contents)) return false;
            object template = null;
            foreach (var c in contents)
            {
                if (c == null) continue;
                var r = c.GetType().GetField("referenceID")?.GetValue(c) as string;
                if (r == first.id) return true;                                   // already added
                if (template == null && c.GetType().Name == "ItemContent") template = c;
            }
            if (template == null) return false;
            // a gunslinger's kit: the holstered revolver, a speed-loader pouch for fast reloads, and an ammo pack of spare rounds
            Add(contents, template, first, "de0a0003");
            if (pouch != null) Add(contents, template, pouch, "de0a0004");
            if (ammo != null && ammo != pouch) Add(contents, template, ammo, "de0a0005");
            DeadeyeScript.Log("starter kit: added " + first.id + (pouch != null ? " + " + pouch.id : "") + (ammo != null ? " + " + ammo.id : ""));
            return true;
        }

        // Gunslinger NPCs: their hip slot holds a dagger in the JSON; with the Colt installed it becomes the Colt.
        const string GunSlot = "de0b0001", ShotgunSlot = "de0b0002";
        // vyvince1997's Shotgun Pack item ids, per gunslinger loadout
        static readonly Dictionary<string, string> Shotguns = new Dictionary<string, string>
        { { "DeadeyeGunslingerCoach", "CoachGun" }, { "DeadeyeGunslingerDouble", "DoubleBarrelShotgun" }, { "DeadeyeGunslingerSawOff", "SawOffShotgun" } };
        // The gunslingers' cowboy clothes come from the Wild West Armor Pack. With it installed, their plain clothes and beards
        // make way for it; without it, Deadeye's western tables are taken out so nothing points at missing items.
        static readonly string[] PlainClothes = { "ApparelCivilianChest", "ApparelRuggedTrousers", "ApparelCivilianBoots", "ApparelSentaraBandana",
                                                  "ApparelOfficerChest", "ApparelOfficerLegs", "ApparelOfficerBoots", "BeardsScavenger", "BeardsSoldier" };
        static void Western()
        {
            bool pack = Catalog.GetData<ItemData>("ApparelCattlemanHat.Black", false) != null && Catalog.GetData<ItemData>("ApparelCattlemanShirt.Brown", false) != null;
            WildWestPack = pack;
            var cons = Catalog.GetDataList(Category.Container); if (cons == null) return;
            int changed = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null || !c.id.StartsWith("DeadeyeGunslinger")) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                for (int i = contents.Count - 1; i >= 0; i--)
                {
                    var x = contents[i]; if (x == null) continue;
                    var id = x.GetType().GetField("referenceID")?.GetValue(x) as string ?? "";
                    // 0.35: Deadeye dresses them itself (hat, bandana, boots, vest or duster, gun belt) - they keep only a plain shirt
                    // and trousers from the game, and never point at another mod's items
                    bool west = id.StartsWith("DeadeyeWest") || id.StartsWith("ApparelCattleman");
                    bool covered = id.IndexOf("Boots", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Bandana", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Hat", StringComparison.OrdinalIgnoreCase) >= 0 || id.StartsWith("Beards");
                    if (west || covered) { contents.RemoveAt(i); changed++; }
                }
            }
            DeadeyeScript.Log($"gunslingers: {changed} pieces left to Deadeye's own cowboy armor" + (pack ? " (the Wild West Armor Pack is installed but not used - it isn't needed)" : ""));
            HuntingKnife(cons);
            try { NativeHair(); } catch (Exception e) { DeadeyeScript.Log("natives hair: " + e.Message); }
            try { NativeWear(cons); } catch (Exception e) { DeadeyeScript.Log("natives wear: " + e.Message); }
            try { CowboyArmor(cons); } catch (Exception e) { DeadeyeScript.Log("cowboy armor: " + e.Message); }
        }

        // The Frontier's men without the Wild West Armor Pack: the game's own pirate hats, boots and bandanas mixed with civilian
        // clothes - found by name in the catalog, so whatever pirate gear this version of the game has gets used.
        /// The braves' hair and beard tables list every hair set a game might have; keep only the ones this game really has
        /// (a table pointing at a missing set would leave a brave bald), and add any other "Hairs..." / "Beards..." sets it has.
        static void NativeHair()
        {
            var tables = Catalog.GetDataList(Category.LootTable); if (tables == null) return;
            var have = new HashSet<string>(); foreach (var t in tables) if (t != null && t.id != null) have.Add(t.id);
            foreach (var (mine, prefix) in new[] { ("DeadeyeNativeHair", "Hairs"), ("DeadeyeNativeBeard", "Beards") })
            {
                var tb = Catalog.GetData<LootTable>(mine, false); if (tb == null) continue;
                var levels = tb.GetType().GetField("levelledDrops", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(tb) as IList; if (levels == null) continue;
                foreach (var lvl in levels)
                {
                    var drops = lvl.GetType().GetField("drops", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(lvl) as IList; if (drops == null || drops.Count == 0) continue;
                    var dt = drops[0].GetType(); var f = dt.GetField("referenceID"); var proto = drops[0];
                    var listed = new HashSet<string>();
                    for (int i = drops.Count - 1; i >= 0; i--) { var r = f?.GetValue(drops[i]) as string; if (r == null || !have.Contains(r)) drops.RemoveAt(i); else listed.Add(r); }
                    foreach (var id in have)
                        if (id.StartsWith(prefix) && !listed.Contains(id) && id.IndexOf("Female", StringComparison.OrdinalIgnoreCase) < 0 && id.IndexOf("Bald", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            var c = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(proto, null);
                            f?.SetValue(c, id); dt.GetField("probabilityWeight")?.SetValue(c, 1f); drops.Add(c); listed.Add(id);
                        }
                    if (drops.Count == 0) { var c = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(proto, null); f?.SetValue(c, prefix + "Tribal"); drops.Add(c); }
                    DeadeyeScript.Log($"natives: {mine} draws from {string.Join(", ", listed)}");
                }
                foreach (var mn in new[] { "OnCatalogRefresh", "CalculateWeight", "CalculateWeights" })
                { var m = tb.GetType().GetMethod(mn, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null); if (m != null) try { m.Invoke(tb, null); } catch { } }
            }
        }

        /// With Maurerlmao's Native Americans mod installed, the braves wear its outfits: warriors its first, eagle eyed warriors the
        /// second, dog fighters the third with the red war paint. Shamans and war chiefs keep their own dress. Without the mod, nothing changes.
        static void NativeWear(List<CatalogData> cons)
        {
            if (Catalog.GetData<ItemData>("NATIVEBODY1", false) == null) { DeadeyeScript.Log("natives: Native Americans mod not installed - braves keep the game's tribal wear"); return; }
            var wear = new Dictionary<string, string[]>
            {
                // the bodies only, so every brave keeps his own face, skin, eyes and hair - except the dog fighters, who wear the red war paint
                { "DeadeyeNativeWarrior", new[] { "NATIVEBODY1" } }, { "DeadeyeNativeEagle", new[] { "NATIVEBODY2" } },
                { "DeadeyeNativeEagleSpear", new[] { "NATIVEBODY2" } }, { "DeadeyeNativeDogFighter", new[] { "NATIVEBODY3", "NATIVEHEAD3" } }
            };
            var wornType = Type.GetType("ThunderRoad.ContentStateWorn, ThunderRoad"); int n = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null || !wear.TryGetValue(c.id, out var ids)) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                object template = null; var drop = new List<object>();
                foreach (var x in contents)
                {
                    if (x == null || x.GetType().Name != "ItemContent") continue;
                    if (x.GetType().GetField("state")?.GetValue(x)?.GetType().Name != "ContentStateWorn") continue;
                    template = template ?? x;
                    var id = x.GetType().GetField("referenceID")?.GetValue(x) as string ?? "";
                    if (id.StartsWith("NATIVE")) { drop.Clear(); template = null; break; }               // already dressed
                    if (id.StartsWith("ApparelGladiator")) drop.Add(x);                                   // his outfit takes the game's jacket, headband, boots' place
                }
                if (template == null || wornType == null) continue;
                foreach (var x in drop) contents.Remove(x);
                foreach (var wid in ids)
                {
                    var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(template, null);
                    var t = clone.GetType();
                    Set(t, clone, "referenceID", wid); Set(t, clone, "mergeKey", "de0e" + (n++).ToString("x4")); Set(t, clone, "state", Activator.CreateInstance(wornType));
                    for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                        foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                            if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(clone, Catalog.GetData<ItemData>(wid, false));
                    contents.Add(clone);
                }
            }
            DeadeyeScript.Log($"natives: dressed in the Native Americans mod's outfits ({n} pieces)");
        }

        static void PirateMix(List<CatalogData> cons)
        {
            var items = Catalog.GetDataList(Category.Item); if (items == null) return;
            var hats = new List<string>(); var boots = new List<string>(); var bandanas = new List<string>();
            foreach (var d in items)
            {
                var id = (d as ItemData)?.id; if (id == null || id.IndexOf("Pirate", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (id.IndexOf("Hat", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Tricorn", StringComparison.OrdinalIgnoreCase) >= 0) hats.Add(id);
                else if (id.IndexOf("Boot", StringComparison.OrdinalIgnoreCase) >= 0) boots.Add(id);
                else if (id.IndexOf("Bandana", StringComparison.OrdinalIgnoreCase) >= 0 || id.IndexOf("Scarf", StringComparison.OrdinalIgnoreCase) >= 0) bandanas.Add(id);
            }
            if (hats.Count + boots.Count + bandanas.Count == 0) { DeadeyeScript.Log("frontier outfits: no pirate gear in this game version"); return; }
            var wornType = Type.GetType("ThunderRoad.ContentStateWorn, ThunderRoad");
            int k = 0, n = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null || !c.id.StartsWith("DeadeyeGunslinger")) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                k++;
                object template = null;
                foreach (var x in contents)
                {
                    if (x == null || x.GetType().Name != "ItemContent") continue;
                    if (x.GetType().GetField("state")?.GetValue(x)?.GetType().Name == "ContentStateWorn") { template = template ?? x; }
                    var f = x.GetType().GetField("referenceID"); var id = f?.GetValue(x) as string ?? "";
                    // every other kind of frontiersman swaps his boots and bandana for pirate ones: a mix, not a uniform
                    if (k % 2 == 0 && boots.Count > 0 && id.IndexOf("Boots", StringComparison.OrdinalIgnoreCase) >= 0) { f.SetValue(x, boots[k % boots.Count]); n++; }
                    if (k % 2 == 1 && bandanas.Count > 0 && id.IndexOf("Bandana", StringComparison.OrdinalIgnoreCase) >= 0) { f.SetValue(x, bandanas[k % bandanas.Count]); n++; }
                }
                if (hats.Count > 0 && template != null && wornType != null)
                {
                    var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(template, null);
                    var t = clone.GetType(); var hid = hats[k % hats.Count];
                    Set(t, clone, "referenceID", hid); Set(t, clone, "mergeKey", "de0d00h" + k); Set(t, clone, "state", Activator.CreateInstance(wornType));
                    for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                        foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                            if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(clone, Catalog.GetData<ItemData>(hid, false));
                    contents.Add(clone); n++;
                }
            }
            DeadeyeScript.Log($"frontier outfits: {n} pirate pieces mixed in (hats {hats.Count}, boots {boots.Count}, bandanas {bandanas.Count})");
        }

        // The user's cowboy hat and boots (built as wearable armor by the Unity step): gunslingers wear them in place of their
        // boots and hats, and the Crystal Hunt kit starts you wearing them - worn, never as a loose item (a loose hat once sat in
        // the left slot forever).
        const string CowboyHat = "DeadeyeCowboyHead", CowboyBoots = "DeadeyeCowboyFeet";
        static void CowboyArmor(List<CatalogData> cons)
        {
            if (Catalog.GetData<ItemData>(CowboyHat, false) == null || Catalog.GetData<ItemData>(CowboyBoots, false) == null)
            { DeadeyeScript.Log("cowboy armor not built yet: hat and boots stay as they are"); return; }
            var wornType = Type.GetType("ThunderRoad.ContentStateWorn, ThunderRoad");
            int n = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null) continue;
                bool gunslinger = c.id.StartsWith("DeadeyeGunslinger"), kit = c.id == ContainerId;
                if (!gunslinger && !kit) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                bool hasHat = false, hasBoots = false; object template = null;
                foreach (var x in contents)
                {
                    if (x == null || x.GetType().Name != "ItemContent") continue;
                    var f = x.GetType().GetField("referenceID"); var id = f?.GetValue(x) as string ?? "";
                    bool worn = x.GetType().GetField("state")?.GetValue(x)?.GetType().Name == "ContentStateWorn";
                    if (template == null) template = x;
                    if (!worn) continue;
                    if (id == CowboyHat) hasHat = true; else if (id == CowboyBoots) hasBoots = true;
                    else if (id.IndexOf("Boots", StringComparison.OrdinalIgnoreCase) >= 0) { f.SetValue(x, CowboyBoots); hasBoots = true; n++; }
                    else if (id.IndexOf("Hat", StringComparison.OrdinalIgnoreCase) >= 0) { f.SetValue(x, CowboyHat); hasHat = true; n++; }
                }
                if (template == null || wornType == null) continue;
                foreach (var (id, key, has) in new[] { (CowboyHat, "de0c0001", hasHat), (CowboyBoots, "de0c0002", hasBoots) })
                {
                    if (has) continue;
                    var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(template, null);
                    var t = clone.GetType();
                    Set(t, clone, "referenceID", id); Set(t, clone, "mergeKey", key); Set(t, clone, "quantity", 1);
                    Set(t, clone, "state", Activator.CreateInstance(wornType)); Set(t, clone, "customDataList", null);
                    for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                        foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                            if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(clone, Catalog.GetData<ItemData>(id, false));
                    contents.Add(clone); n++;
                }
            }
            DeadeyeScript.Log($"cowboy armor: {n} pieces put on gunslingers and the Crystal Hunt kit");
        }

        // The RDR2 hunting knife (Jaslet's model, shipped next to Deadeye): the gunslingers carry it on the hip instead of a dagger,
        // and the Crystal Hunt kit starts with it. Without it they keep the game's daggers.
        const string KnifeId = "RDR2HuntingKnife";
        static void HuntingKnife(List<CatalogData> cons)
        {
            var knife = Catalog.GetData<ItemData>(KnifeId, false);
            if (knife == null) { DeadeyeScript.Log("hunting knife not installed: daggers stay"); return; }
            // the knife takes the dagger's place on your hip, so it must fit the dagger's holster - otherwise that slot holds an item
            // it can't take, and stops working
            var dagger = Catalog.GetData<ItemData>("DaggerCommon", false);
            var sf = typeof(ItemData).GetField("slot");
            if (dagger != null && sf != null && sf.FieldType == typeof(string))
            {
                var want = sf.GetValue(dagger) as string; var had = sf.GetValue(knife) as string;
                if (!string.IsNullOrEmpty(want) && want != had) { sf.SetValue(knife, want); DeadeyeScript.Log($"hunting knife: holster slot '{had}' -> '{want}'"); }
            }
            int n = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null || !(c.id.StartsWith("DeadeyeGunslinger") || c.id == ContainerId)) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                foreach (var x in contents)
                {
                    if (x == null) continue;
                    var t = x.GetType();
                    var id = t.GetField("referenceID")?.GetValue(x) as string;
                    if (id != "DaggerCommon" && id != "DaggerAntique") continue;
                    Set(t, x, "referenceID", KnifeId);
                    for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                        foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                            if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(x, knife);
                    n++;
                }
            }
            DeadeyeScript.Log($"hunting knife: {n} daggers swapped for it");
            // Arthur's knife always goes in the Crystal Hunt kit, dagger or not
            foreach (var c in cons)
            {
                if (c == null || c.id != ContainerId || !(c.GetType().GetField("containerContents")?.GetValue(c) is IList kc)) continue;
                bool has = false; object template = null;
                foreach (var x in kc)
                {
                    if (x == null) continue;
                    var id = x.GetType().GetField("referenceID")?.GetValue(x) as string;
                    if (id == KnifeId) has = true;
                    if (template == null && x.GetType().Name == "ItemContent") template = x;
                }
                if (!has && template != null) { Add(kc, template, knife, "de0b00k1"); DeadeyeScript.Log("starter kit: Arthur's hunting knife"); }
            }
        }

        static void ArmGunslingers()
        {
            ItemData colt = null;
            var byId = new Dictionary<string, ItemData>();
            var items = Catalog.GetDataList(Category.Item);
            if (items != null) foreach (var d in items) if (d is ItemData it) { if (Prefab(it) == ColtPrefab) colt = it; if (it.id != null) byId[it.id] = it; }
            if (colt == null) DeadeyeScript.Log("gunslingers: Colt not installed, they carry daggers");
            var cons = Catalog.GetDataList(Category.Container);
            if (cons == null) return;
            int n = 0;
            foreach (var c in cons)
            {
                if (c == null || c.id == null || !c.id.StartsWith("DeadeyeGunslinger")) continue;
                if (!(c.GetType().GetField("containerContents")?.GetValue(c) is IList contents)) continue;
                foreach (var x in contents)
                {
                    if (x == null) continue;
                    var t = x.GetType();
                    string key = t.GetField("mergeKey")?.GetValue(x) as string;
                    ItemData gun = null;
                    if (key == GunSlot) gun = colt;
                    else if (key == ShotgunSlot && Shotguns.TryGetValue(c.id, out var sid)) byId.TryGetValue(sid, out gun);
                    if (gun == null) continue;
                    Set(t, x, "referenceID", gun.id);
                    for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                        foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                            if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(x, gun);
                    n++;
                }
            }
            DeadeyeScript.Log($"gunslingers: {n} guns handed out" + (byId.ContainsKey("CoachGun") ? "" : " (Shotgun Pack not installed: shotgunners carry short swords)"));
        }

        // A cowboy hat for the Crystal Hunt kit: Deadeye's own hat once it's built, otherwise one from the Wild West Armor Pack.
        static readonly string[] HatIds = { "DeadeyeCowboyHat", "ApparelCattlemanHat.Brown.Black", "ApparelCattlemanHat.Black", "ApparelCattlemanHat.Buckskin.Black" };
        static void AddHat(CatalogData kit)
        {
            ItemData hat = null;
            foreach (var id in HatIds) { hat = Catalog.GetData<ItemData>(id, false); if (hat != null) break; }
            if (hat == null) { DeadeyeScript.Log("starter kit: no cowboy hat installed"); return; }
            if (!(kit.GetType().GetField("containerContents")?.GetValue(kit) is IList contents)) return;
            object template = null;
            foreach (var x in contents)
            {
                if (x == null) continue;
                if ((x.GetType().GetField("mergeKey")?.GetValue(x) as string) == "de0b00h1") return;          // already there
                if (template == null && x.GetType().Name == "ItemContent") template = x;
            }
            if (template == null) return;
            Add(contents, template, hat, "de0b00h1");
            DeadeyeScript.Log("starter kit: cowboy hat " + hat.id);
        }

        static string Prefab(ItemData it)
        {
            var t = it.GetType();
            var f = t.GetField("prefabAddress", BindingFlags.Public | BindingFlags.Instance);
            if (f != null) return f.GetValue(it) as string;
            var p = t.GetProperty("prefabAddress", BindingFlags.Public | BindingFlags.Instance);
            return p?.GetValue(it) as string;
        }

        static void Add(IList contents, object template, ItemData data, string key)
        {
            var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(template, null);
            var t = clone.GetType();
            Set(t, clone, "referenceID", data.id);
            Set(t, clone, "mergeKey", key);
            Set(t, clone, "quantity", 1);
            Set(t, clone, "state", null);                 // straight into your inventory, not placed somewhere in the level
            Set(t, clone, "customDataList", null);
            // point any cached item reference at the new item (fields or properties typed ItemData)
            for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                foreach (var fi in bt.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                    if (fi.FieldType.IsAssignableFrom(typeof(ItemData)) && fi.FieldType != typeof(object)) fi.SetValue(clone, data);
            contents.Add(clone);
        }

        static void Set(Type t, object o, string field, object v) { var f = t.GetField(field); if (f != null) f.SetValue(o, v); }
    }
}
