// Rage Engine 0.57 - where Rage Engine's things turn up.
//   CHESTS       Outpost and Dalgarian-ruin chests, side rooms and what enemies drop roll our serums, super serums,
//                toxin daggers, oils, noisemakers and faction weapons, at the chances in DropRates57 (higher tier = better).
//   NPCS         Each faction's fighters sometimes carry that faction's own Rage Engine weapon (8 in 100).
//   DUNGEONS     Each dungeon hides its own faction's treasure (as 0.56), and - rarely - one of nine secret finds,
//                more often the harder the dungeon.
//   FACTION MAPS The gold reward of a faction map is, very rarely, a faction weapon, treasure or secret find instead.
// All chances are per roll of the game's own tables (a chest rolls a few times).
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;
using Random = UnityEngine.Random;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        const float Kit57 = 0.08f;

        internal static readonly string[] Secrets57 = { "RE_Secret_Starheart", "RE_Secret_Crown", "RE_Secret_WormTooth", "RE_Secret_BlackPearl", "RE_Secret_ClockHeart", "RE_Secret_AntlerCrown", "RE_Secret_Watcher", "RE_Secret_DragonSeal", "RE_Secret_SkullGoblet" };
        /// each faction's own secret (index = FactionOf56 tag): twice as likely in its own dungeons
        static readonly string[] OwnSecret57 = { null, "RE_Secret_Crown", "RE_Secret_SkullGoblet", "RE_Secret_AntlerCrown", "RE_Secret_Watcher", "RE_Secret_DragonSeal", "RE_Secret_BlackPearl", "RE_Secret_WormTooth" };
        static readonly string[] Noise57Ids = { "RE_Bell_Eraden", "RE_Pouch_Outlaw", "RE_Rattle_Wildfolk", "RE_Fork_Eye", "RE_Conch_Rakta", "RE_Pipe_Sentari" };

        /// Chance (0-1) per roll for each group, by table kind and tier. Rows: main T0..T3, side T0..T3.
        /// Columns: serums, super serums, toxin daggers, oils, noisemakers, faction weapons, Captain's Compass.
        internal static readonly float[,] DropRates57 =
        {
            // main loot (chests, enemy drops)
            { 0.010f, 0.000f, 0.000f, 0.020f, 0.010f, 0.000f, 0.000f },
            { 0.020f, 0.005f, 0.010f, 0.020f, 0.010f, 0.015f, 0.000f },
            { 0.030f, 0.010f, 0.015f, 0.020f, 0.005f, 0.030f, 0.002f },
            { 0.030f, 0.020f, 0.020f, 0.020f, 0.005f, 0.050f, 0.004f },
            // side rooms
            { 0.010f, 0.000f, 0.000f, 0.040f, 0.020f, 0.000f, 0.000f },
            { 0.020f, 0.000f, 0.005f, 0.040f, 0.020f, 0.000f, 0.000f },
            { 0.020f, 0.005f, 0.010f, 0.040f, 0.020f, 0.000f, 0.000f },
            { 0.020f, 0.010f, 0.010f, 0.040f, 0.020f, 0.000f, 0.000f },
        };

        static List<string>[] groups57;
        static List<string>[] Groups57()
        {
            if (groups57 != null) return groups57;
            var g = new List<string>[7]; for (int i = 0; i < 7; i++) g[i] = new List<string>();
            List<ItemData> all = null; { if (On("loot57.items")) try { all = Catalog.GetDataList<ItemData>(); } catch (System.Exception __ge) { Fail42("loot57.items", __ge); } }
            if (all != null)
                foreach (var d in all)
                {
                    var id = d?.id; if (id == null || !id.StartsWith("RE_")) continue;
                    if (id.StartsWith("RE_Bio_X")) g[1].Add(id);
                    else if (id.StartsWith("RE_Bio_") && id != "RE_Bio_Empty") g[0].Add(id);
                    else if (id.StartsWith("RE_Toxin_")) g[2].Add(id);
                    else if (id.StartsWith("RE_Oil_")) g[3].Add(id);
                    else if (System.Array.IndexOf(Noise57Ids, id) >= 0) g[4].Add(id);
                    else if (id == CompassId55) g[6].Add(id);
                }
            return groups57 = g;
        }

        static bool Chest57(string low, LootTable.DropLevel lvl, ref int added)
        {
            int row;
            bool main = low.StartsWith("outpost_mainloot_t") || low.StartsWith("dalgarian_mainloot_t");
            bool side = low.StartsWith("outpost_sideloot_t") || low.StartsWith("dalgarian_sideloot_t");
            if (!main && !side) return false;
            char tc = low[low.Length - 1]; if (!char.IsDigit(tc)) return false;
            int tier = Mathf.Clamp(tc - '0', 0, 3);
            row = (side ? 4 : 0) + tier;
            float total = 0f; foreach (var d in lvl.drops) if (d != null && !(d.referenceID ?? "").StartsWith("RE_")) total += d.probabilityWeight;
            if (total <= 0f) return false;
            var g = Groups57();
            // the faction weapons of the right tier for this chest
            var weapons = new List<string>();
            foreach (var d in Defs55) if (d.fit == Fit55.Blade && (tier <= 1 ? d.tier == 2 : tier == 2 ? d.tier >= 2 : d.tier >= 3)) weapons.Add(d.id);
            float F = 0f; for (int c = 0; c < 7; c++) F += DropRates57[row, c];
            bool changed = false;
            for (int c = 0; c < 7; c++)
            {
                float f = DropRates57[row, c]; var ids = c == 5 ? weapons : g[c];
                if (f <= 0f || ids.Count == 0) continue;
                float each = f * total / (1f - F) / ids.Count;
                foreach (var id in ids) changed |= AddDrop57(lvl, id, each, ref added);
            }
            return changed;
        }

        static bool AddDrop57(LootTable.DropLevel lvl, string id, float weight, ref int added)
        {
            foreach (var d in lvl.drops) if (d != null && d.referenceID == id) return false;
            lvl.drops.Add(new LootTable.Drop { reference = LootTable.Drop.Reference.Item, referenceID = id, probabilityWeight = Mathf.Max(0.0001f, weight) });
            added++; return true;
        }

        /// How hard this dungeon is, from the best treasure the game put in it (its own tiers 1-4).
        static int TierGuess57()
        {
            int best = 1;
            if (Item.allActive != null)
                foreach (var it in Item.allActive)
                    if (it != null && it.data != null && it.data.type == ItemData.Type.Valuable && it.data.id != null && !it.data.id.StartsWith("RE_")) best = Mathf.Max(best, it.data.tier);
            return best;
        }

        /// Once per dungeon (from TickRare55): maybe a secret find. Own faction's secret twice as likely.
        static void SecretRoll57(int faction)
        {
            int tier = TierGuess57();
            float chance = tier >= 4 ? 0.02f : tier == 3 ? 0.01f : 0.006f;
            if (Random.value >= chance) return;
            string own = faction > 0 && faction < OwnSecret57.Length ? OwnSecret57[faction] : null;
            var pool = new List<string>(Secrets57); if (own != null) pool.Add(own);
            string pick = pool[Random.Range(0, pool.Count)];
            rareWant55.Insert(0, pick);
            Log($"dungeon: a SECRET find is hidden here ({pick}, tier {tier})");
        }

        // ================================================================== faction map rewards
        static readonly HashSet<int> bagsSeen57 = new HashSet<int>();
        static float nextBag57;
        const float BagSwap57 = 0.04f;

        void TickRewards57(float now)
        {
            if (now < nextBag57 || Item.allActive == null) return;
            nextBag57 = now + 1f;
            if (InDungeon55()) return;
            foreach (var it in Item.allActive)
            {
                if (it == null || it.data == null || it.data.id != "CoinBag") continue;
                int key = it.GetInstanceID();
                if (!bagsSeen57.Add(key)) continue;
                if (it.holder != null || it.IsHanded() || Random.value >= BagSwap57) continue;
                // the faction holding this map
                var counts = new int[8];
                if (Creature.allActive != null) foreach (var c in Creature.allActive) if (c != null && !c.isPlayer) { int t = FactionOf56(c); if (t > 0 && t < 8) counts[t]++; }
                int top = 0; for (int i = 1; i < 8; i++) if (counts[i] > counts[top]) top = i;
                string pick = null; float r = Random.value;
                var own = new List<string>(); foreach (var d in Defs55) if (d.fit == Fit55.Blade && FactionIndex57(d.faction) == top) own.Add(d.id);
                if (r < 0.55f && own.Count > 0) pick = own[Random.Range(0, own.Count)];
                else if (r < 0.85f && top > 0 && FactionTreasure56[top] != null) pick = FactionTreasure56[top];
                else pick = Secrets57[Random.Range(0, Secrets57.Length)];
                var data = Catalog.GetData<ItemData>(pick, false); if (data == null) continue;
                Vector3 p = it.transform.position; Quaternion q = it.transform.rotation; var bag = it;
                { if (On("reward57.spawn")) try { data.SpawnAsync(n => { if (n != null) { Notify($"A rare reward: {data.displayName}"); Log($"faction reward: {pick} instead of the gold"); } }, p + Vector3.up * 0.05f, q); } catch (System.Exception __ge) { Fail42("reward57.spawn", __ge); } }
                { if (On("reward57.despawn")) try { bag.Despawn(); } catch (System.Exception __ge) { Fail42("reward57.despawn", __ge); } }
                return;
            }
            if (bagsSeen57.Count > 512) bagsSeen57.Clear();
        }

        static int FactionIndex57(string f)
        {
            switch (f) { case "Eraden": return 1; case "Outlaws": return 2; case "Wildfolk": return 3; case "The Eye": return 4; case "Rakta": return 5; case "Sentari": return 6; case "Khar-Tib": return 7; default: return 0; }
        }
    }
}
