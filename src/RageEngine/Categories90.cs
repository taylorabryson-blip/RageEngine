// Rage Engine 0.91 - real item-book categories: Syringe and Toxins.
//
// HOW THE GAME DOES IT (1.4 SDK, GameData.cs + Game.json):
//   The item book's categories are a list on the game's global data: Catalog.gameData.categories, a List of
//   GameData.Category { name, group, iconAddress, itemsCount }. The base game's Game.json fills it. A mod adds its own by
//   shipping a Game.json of type ThunderRoad.GameData in its folder (the game merges every mod's Game.json into the
//   base, "categories added by overriders"). The Shotgun Pack and Carnage Reborn register theirs this way.
//   An item joins a category through its ItemData.category, which must match a category's name exactly.
//
// WHAT RAGE ENGINE DOES:
//   1. mod/RageEngine/Game.json registers "Syringe" and "Toxins" (group Consumables, a vanilla icon address that's
//      always loadable). Items/Item_RE_*.json reference them by that name.
//   2. Here, once the catalog is ready, each one is checked against the game's live list. If the Game.json merge
//      didn't happen, the category is added to Catalog.gameData.categories directly (the same list), with its item count.
//   3. If a category still can't be registered, our items that reference it are moved to its fallback vanilla
//      category (Potions) so they're never lost from the book. Every outcome is written to the log.
//   4. Icons: the book shows the category's own sprite on its tab (UiItemSpawnerCategoryElement.iconSprite). We have no
//      addressable sprite of our own, so Icons90 swaps our PNG onto that tab at runtime; without it the vanilla icon stays.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        internal sealed class Cat90
        {
            public string id;          // GameData.Category.name - what items reference and the game keys the tab by
            public string display;     // what the tab should read
            public string group;       // vanilla group it's listed under
            public string fallback;    // vanilla category our items move to if this one can't be registered
            public string icon;        // Textures/Icons/<icon>.png, put on the tab at runtime
            public string vanillaIcon; // iconAddress the game loads (always exists)
            public bool registered, byJson, byCode; public int items, movedToFallback;
        }

        internal static readonly Cat90[] Cats90 =
        {
            new Cat90 { id = "Syringe", display = "Syringe", group = "Consumables", fallback = "Potions", icon = "RE_Cat_Syringe", vanillaIcon = "Bas.Icon.potions[ui_ItemPotions]" },
            new Cat90 { id = "Toxins",  display = "Toxins",  group = "Consumables", fallback = "Potions", icon = "RE_Cat_Toxins",  vanillaIcon = "Bas.Icon.potions[ui_ItemPotions]" },
        };

        static bool catsDone90;

        internal static Cat90 CatById90(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var c in Cats90) if (c.id == id) return c;
            return null;
        }

        static GameData.Category LiveCat90(GameData gd, string name)
        {
            if (gd == null || gd.categories == null) return null;
            foreach (var c in gd.categories) if (c != null && c.name == name) return c;
            return null;
        }

        /// Once per session, when the catalog is up: make sure our categories are in the game's category list and our
        /// items point at categories that exist.
        static void EnsureCategories90()
        {
            if (catsDone90) return;
            var gd = Catalog.gameData;
            var items = Catalog.GetDataList(Category.Item);
            if (gd == null || items == null || items.Count == 0) return;        // catalog not loaded yet - try again later
            catsDone90 = true;
            if (gd.categories == null) gd.categories = new List<GameData.Category>();

            foreach (var def in Cats90)
            {
                def.items = 0;
                foreach (var cd in items) if (cd is ItemData d && d.category == def.id) def.items++;
                var live = LiveCat90(gd, def.id);
                if (live != null) { def.registered = def.byJson = true; }
                else
                {
                    try
                    {
                        live = new GameData.Category { name = def.id, group = def.group, iconAddress = def.vanillaIcon };
                        gd.categories.Add(live);
                        def.registered = def.byCode = true;
                    }
                    catch (System.Exception e) { Log($"categories: couldn't register {def.id}: {e.Message}"); }
                }
                if (live != null && live.itemsCount < def.items) live.itemsCount = def.items;
            }

            // fallback: an item of ours whose category isn't in the game's list (missing, misspelt, or failed above)
            foreach (var cd in items)
            {
                if (!(cd is ItemData d) || d.id == null || !d.id.StartsWith("RE_")) continue;
                if (LiveCat90(gd, d.category) != null) continue;
                var def = CatById90(d.category);
                string to = def != null ? def.fallback : "Misc";
                if (LiveCat90(gd, to) == null) to = "Unknown";
                Log($"categories: {d.id} names category '{d.category}', which isn't registered - shown under {to}");
                if (def != null) def.movedToFallback++;
                d.category = to;
            }

            foreach (var def in Cats90)
                Log($"categories: {def.id} - {(def.byJson ? "registered by Game.json" : def.byCode ? "registered at runtime (Game.json wasn't merged)" : "NOT registered")}, {def.items} items{(def.movedToFallback > 0 ? $", {def.movedToFallback} moved to {def.fallback}" : "")}");
        }
    }
}
