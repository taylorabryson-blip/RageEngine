// Deadeye - The Natives: a second faction of the West, at war with the Frontier (and with you).
//   Warrior            - a knife or a tomahawk, close and fast.
//   Eagle Eyed Warrior - the ranged one: bow and arrows, a spear, and now and then a rifle or revolver.
//   Shaman             - poisoned arrows and a poison-tipped knife: a cut keeps hurting for a few seconds. Whispers when near.
//   War Chief          - a bigger, tougher man with a spear and a bow. His braves fight harder while he stands.
//   Dog Fighter        - the most aggressive: double axes, more often a gun, no retreat.
// Every brave looks different: skin, eyes and hair are drawn from a wide range, so no two look alike.
// Where they come from: Deadeye's own "The Natives" waves (Deadeye_Native* containers), and - with "Native lands" on - the game's
// own Wildfolk (Tribal) camps and dungeons in Crystal Hunt, which become Native lands. With Maurerlmao's Native Americans mod
// installed, braves carry its tomahawks, knives and clothes too.
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(40)]
        [ModOption("Natives", "The Native faction: warriors, eagle eyed warriors, shamans, dog fighters and war chiefs, at war with the Frontier. War cries, their own battle music.", defaultValueIndex = 1)]
        public static bool natives = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(41)]
        [ModOption("Native braves among the Wildfolk", "The Natives live in Native Canyon on the Crystal Hunt map. With this on, a dungeon's Wildfolk are now and then Native braves too (how often: 'Where the West shows up').", defaultValueIndex = 1)]
        public static bool nativeLands = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(42)]
        [ModOption("War cries", "Natives cry out as they charge, and the war party raises a cry together when it finds you.", defaultValueIndex = 1)]
        public static bool warCries = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(43)]
        [ModOption("War paint", "Native braves wear war paint over their own skin - a face design and a body design (chest, shoulders, arms), mixed at random from 15 of each. Dog fighters and war chiefs always, shamans mostly, about half the others.", defaultValueIndex = 1)]
        public static bool warPaint = true;
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(45)]
        [ModOption("Native outfits", "Male braves wear Deadeye's own Native outfit: painted skin and face, long hair with a feather, headband, necklace, breechcloth, leggings and moccasins. Off: they keep the game's own body and clothes.", defaultValueIndex = 1)]
        public static bool nativeOutfit = true;
    }

    internal static class Natives
    {
        internal enum Role { Warrior, EagleEye, Shaman, WarChief, DogFighter }
        internal sealed class Brave { public Creature c; public Role role; public TextMesh tag; public float nextYell, nextWhisper; public int tier = 1; public float nextDart, nextBlessing, nextSmoke, nextSong, blessedUntil, blessing = 1f; }
        internal static readonly Dictionary<Creature, Brave> braves = new Dictionary<Creature, Brave>();
        static readonly List<(Creature c, float at)> pending = new List<(Creature, float)>();
        static int faction = int.MinValue; static float groupCryAt = -99f, lastYell = -99f; static int spawnedRecently; static float spawnWindow;
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static bool On => DeadeyeScript.natives;
        internal static bool Is(Creature c) => c != null && braves.ContainsKey(c);
        internal static bool IsPending(Creature c) { foreach (var p in pending) if (p.c == c) return true; return false; }
        /// Natives alive and close: their music plays instead of the Frontier's.
        internal static bool Near(Vector3 at, float r)
        {
            foreach (var b in braves.Values) if (b.c != null && !b.c.isKilled && (b.c.transform.position - at).sqrMagnitude < r * r) return true;
            return false;
        }

        // ------------------------------------------------------------------ who is a brave
        /// Braves Deadeye spawned itself: the container it asked for, in case the game hands back a body made with another.
        internal static readonly Dictionary<Creature, string> forced = new Dictionary<Creature, string>();
        internal static string Container(Creature c) => ContainerOf(c);
        static int unknownLogged; static bool sourceLogged;
        static string ContainerOf(Creature c)
        {
            if (c == null) return null;
            if (forced.TryGetValue(c, out var fc)) return fc;
            string id = null, src = null;
            if (c.data != null && c.data.id != null && c.data.id.StartsWith("Deadeye"))     // 0.36: Deadeye's own creatures carry it in their data
            {
                id = c.data.GetType().GetField("containerID", F)?.GetValue(c.data) as string;
                if (!string.IsNullOrEmpty(id)) return id;
            }
            try
            {
                // 1) the Container component on him
                var cont = c.GetType().GetField("container", F)?.GetValue(c) ?? c.GetType().GetProperty("container", F)?.GetValue(c);
                if (cont != null)
                {
                    id = (cont.GetType().GetField("containerID", F)?.GetValue(cont) ?? cont.GetType().GetProperty("containerID", F)?.GetValue(cont)) as string; src = "container";
                    if (string.IsNullOrEmpty(id))                                        // any text on it naming a Deadeye container
                        foreach (var f in cont.GetType().GetFields(F))
                            if (f.FieldType == typeof(string) && f.GetValue(cont) is string v && v.StartsWith("Deadeye")) { id = v; src = "container." + f.Name; break; }
                }
                // 2) his creature data (a wave's container override is written there)
                if (string.IsNullOrEmpty(id) && c.data != null)
                {
                    id = c.data.GetType().GetField("containerID", F)?.GetValue(c.data) as string; src = "data";
                }
            }
            catch { }
            if (!string.IsNullOrEmpty(id) && id.StartsWith("Deadeye") && !sourceLogged) { sourceLogged = true; DeadeyeScript.Log($"natives: containers read from {src} ({id})"); }
            if (string.IsNullOrEmpty(id) && unknownLogged < 3) { unknownLogged++; DeadeyeScript.Log($"natives: no container id on {c.data?.id}"); }
            return id;
        }
        static bool RoleOf(string cid, out Role r)
        {
            r = Role.Warrior; if (string.IsNullOrEmpty(cid)) return false;
            if (cid.StartsWith("DeadeyeNative"))
            {
                if (cid.Contains("Shaman")) r = Role.Shaman; else if (cid.Contains("Eagle")) r = Role.EagleEye; else if (cid.Contains("Chief")) r = Role.WarChief;
                else if (cid.Contains("Dog")) r = Role.DogFighter; else r = Role.Warrior;
                return true;
            }
            if (!DeadeyeScript.nativeLands || !cid.StartsWith("Tribal") || !Lands.WildfolkAreNatives) return false;
            if (cid.Contains("Druid")) r = Role.Shaman;
            else if (cid.Contains("Stalker") || cid.Contains("Tracker")) r = Role.EagleEye;
            else if (cid.Contains("Champion")) r = Role.WarChief;
            else if (cid.Contains("Berserker") || cid.Contains("Raider")) r = Role.DogFighter;
            else r = Role.Warrior;
            return true;
        }

        /// Native lands, whatever the game names its containers: anyone on the game's Wildfolk / tribal side is a brave.
        static bool WildfolkByFaction(Creature c, string cid, out Role r)
        {
            r = Role.Warrior;
            if (!DeadeyeScript.nativeLands || !Lands.IsWildfolk(c) || !Lands.WildfolkAreNatives) return false;
            var k = (cid ?? "").ToLowerInvariant();
            if (k.Contains("druid") || k.Contains("shaman") || k.Contains("mage") || k.Contains("caster")) r = Role.Shaman;
            else if (k.Contains("archer") || k.Contains("bow") || k.Contains("ranged") || k.Contains("hunter") || k.Contains("stalker")) r = Role.EagleEye;
            else if (k.Contains("chief") || k.Contains("champion") || k.Contains("elite") || k.Contains("boss")) r = Role.WarChief;
            else if (k.Contains("berserk") || k.Contains("raider") || k.Contains("heavy")) r = Role.DogFighter;
            else { float v = Random.value; r = v < 0.55f ? Role.Warrior : v < 0.8f ? Role.EagleEye : v < 0.93f ? Role.DogFighter : Role.Shaman; }
            return true;
        }

        internal static void OnSpawn(Creature c)
        {
            if (c != null) DeadeyeScript.Guard("natives.paint.clear", () => { WarPaint.Clear(c); Gear.Clear(c); });          // pooled bodies come back clean
            if (!On || c == null || c.isPlayer) return;
            pending.Add((c, Time.time + 0.3f));                                        // the container is read once he's fully up
        }
        internal static void OnKilled(Creature c)
        {
            if (braves.TryGetValue(c, out var b)) { if (b.tag != null) Object.Destroy(b.tag.gameObject); braves.Remove(c); }
        }
        static string stickId; static bool stickLooked;
        static string ShamanStick()
        {
            if (stickLooked) return stickId; stickLooked = true;
            var items = Catalog.GetDataList(Category.Item); if (items == null) return null;
            string spear = null;
            foreach (var d in items)
            {
                if (!(d is ItemData it) || it.id == null || it.type != ItemData.Type.Weapon) continue;
                var n = it.id.ToLowerInvariant();
                if (n.Contains("staff") && !n.Contains("npc")) { stickId = it.id; break; }
                if (spear == null && n.Contains("spear") && !n.Contains("npc")) spear = it.id;
            }
            stickId = stickId ?? spear;
            DeadeyeScript.Log("natives: the shaman's stick is " + (stickId ?? "nothing"));
            return stickId;
        }
        static readonly List<Creature> shamanList = new List<Creature>();
        static List<Creature> Shamans() { shamanList.Clear(); foreach (var kv in braves) if (kv.Value.role == Role.Shaman && kv.Key != null && !kv.Key.isKilled) shamanList.Add(kv.Key); return shamanList; }
        internal static void OnLevelUnload() { forced.Clear(); ShamanPoison.OnLevelUnload(); foreach (var b in braves.Values) if (b.tag != null) Object.Destroy(b.tag.gameObject); braves.Clear(); pending.Clear(); spawnedRecently = 0; }

        static void Make(Creature c)
        {
            var cid = ContainerOf(c);
            if (!RoleOf(cid, out var role) && !WildfolkByFaction(c, cid, out role)) return;
            var me = Player.local != null ? Player.local.creature : null;
            if (me != null && c.factionId == me.factionId) return;
            var b = new Brave { c = c, role = role, nextYell = Time.unscaledTime + Random.Range(2f, 6f), nextWhisper = Time.unscaledTime + Random.Range(3f, 8f) };
            if (role == Role.Shaman)
            {
                float rr = Random.value; b.tier = rr < 0.6f ? 1 : rr < 0.9f ? 2 : 3;          // apprentice, elder, great shaman
                float n0 = Time.unscaledTime; b.nextDart = n0 + Random.Range(4f, 8f); b.nextBlessing = n0 + Random.Range(6f, 12f); b.nextSmoke = n0 + Random.Range(10f, 16f); b.nextSong = n0 + Random.Range(18f, 28f);
            }
            braves[c] = b;
            DeadeyeScript.Guard("natives.faction", () => { int f = Faction(); if (f != int.MinValue && c.factionId != f) c.SetFaction(f); });
            Gear.Try(c, () => Outfit(c, role));                                       // 0.35: the brave's own body, face paint and dress
            DeadeyeScript.Guard("natives.look", () => Look(c, role));
            bool gearRoll = Random.value < (role == Role.DogFighter ? 0.6f : 0.3f);
            Gear.Try(c, () =>                                                         // 0.34: gear from the user's own models
            {
                if (role == Role.Shaman) { bool ok = Gear.Wear(c, "DeerSkull"); Gear.Wear(c, "Beads"); Gear.Wear(c, "Bangles"); Gear.Wear(c, "Pipe"); return ok; }
                if (role == Role.WarChief) { bool ok = Gear.Wear(c, "Warbonnet"); Gear.Wear(c, "Bangles"); return ok; }
                if (role == Role.DogFighter) return !gearRoll || Gear.Wear(c, "Bangles");
                return !gearRoll || Gear.Wear(c, "Beads");
            });
            DeadeyeScript.Guard("natives.hp", () =>
            {
                float hp = role == Role.WarChief ? 1.8f : role == Role.DogFighter ? 1.25f : role == Role.Shaman ? 0.9f : 1f;
                if (hp != 1f) { float k = c.maxHealth > 0f ? c.currentHealth / c.maxHealth : 1f; c.maxHealth *= hp; c.currentHealth = c.maxHealth * k; }
            });
            if (role == Role.WarChief) DeadeyeScript.Guard("natives.size", () => c.SetHeight(Mathf.Max(1.9f, c.GetHeight() * 1.12f)));
            // guns: dog fighters most often, eagle eyed warriors sometimes
            float gun = role == Role.DogFighter ? 0.45f : role == Role.EagleEye ? 0.3f : 0f;
            if (gun > 0f && Random.value < gun) NpcGuns.ArmNow(c, false, 1.0f);
            else if (role == Role.Warrior || role == Role.DogFighter) NpcGuns.ArmWithAny(c, role == Role.Warrior ? WarriorWeapons : DogWeapons, 0.8f);
            if (role == Role.Shaman)
            {
                Sfx.PlayAt("DE_ShamanSpell", c.transform.position, 0.6f);
                // his stick: the game's own staff (or a spear if this game has none) - no spells; it's for show and for the fight
                var stick = ShamanStick(); if (stick != null) NpcGuns.ArmWithAny(c, new[] { stick }, 0.9f);
            }
            // the war party: a few of them arriving together raise a cry
            float now = Time.unscaledTime;
            if (now - spawnWindow > 10f) { spawnWindow = now; spawnedRecently = 0; }
            spawnedRecently++;
            if (spawnedRecently >= 3 && now - groupCryAt > 25f && DeadeyeScript.warCries) { groupCryAt = now; Sfx.PlayAt("DE_NativeWarCry", c.transform.position, 1f); }
            DeadeyeScript.Log($"natives: {Label(b)}");
        }
        // ------------------------------------------------------------------ the brave's outfit (built in - no other mod needed)
        // A whole Native body: painted skin, face (blue or red paint), eyes, long hair with a feather, headband, necklace, breechcloth,
        // leggings and moccasins - from the Native Americans models the user gave, rebuilt as Deadeye runtime garments (male rig).
        // The NPC's own body and clothes are hidden under it. Women keep their own body with war paint and Deadeye's gear.
        static readonly Color[] SkinTint =
        {
            new Color(0.86f, 0.70f, 0.58f), new Color(0.80f, 0.63f, 0.50f), new Color(0.74f, 0.56f, 0.44f), new Color(0.68f, 0.50f, 0.38f), new Color(0.62f, 0.45f, 0.34f)
        };
        static bool Outfit(Creature c, Role role)
        {
            if (!DeadeyeScript.gearOn || !DeadeyeScript.nativeOutfit) return true;
            if (c.data != null && c.data.gender == CreatureData.Gender.Female) return true;
            var skin = SkinTint[Random.Range(0, SkinTint.Length)];
            if (!Gear.Wear(c, "NativeBody", skin)) return false;                             // not yet: try again in a moment
            bool red = role == Role.DogFighter || role == Role.WarChief ? Random.value < 0.7f : Random.value < 0.35f;
            Gear.Wear(c, "NativeHead", skin, red ? "DE_Gear_NativeHeadRed.png" : null);
            Gear.Wear(c, "NativeEyes");
            Gear.Wear(c, "NativeClothes");
            if (role != Role.WarChief && role != Role.Shaman) { Gear.Wear(c, "NativeHair"); Gear.Wear(c, "NativeFeather"); Gear.Wear(c, "NativeHeadband"); }
            else Gear.Wear(c, "NativeHair");                                                    // the warbonnet / skull sits on the hair
            if (role != Role.Shaman) Gear.Wear(c, "NativeNecklace");
            Gear.HideBody(c);
            return true;
        }

        // Maurerlmao's Native Americans items first (if installed), then the game's own
        static readonly string[] WarriorWeapons = { "TOMOHAWK", "NativeDagger", "BoneClaw" };
        static readonly string[] DogWeapons = { "TOMOHAWK", "BoneClaw" };

        /// The Natives' side: the game's own Wildfolk faction if it has one, else a faction that's neither yours nor the Frontier's.
        static int Faction()
        {
            if (faction != int.MinValue) return faction;
            var gd = Catalog.gameData; var me = Player.local != null ? Player.local.creature : null;
            int mine = me != null ? me.factionId : 0;
            if (gd == null || gd.factions == null) return faction;
            foreach (var f in gd.factions)
            {
                var n = (f.name ?? "").ToLowerInvariant();
                if (f.id != mine && (n.Contains("tribal") || n.Contains("wild") || n.Contains("native"))) { faction = f.id; break; }
            }
            if (faction == int.MinValue)
                foreach (var f in gd.factions)
                    if (f.id != mine && f.id != 4 && f.id > 1 && f.attackBehaviour != GameData.Faction.AttackBehaviour.Ignored && f.attackBehaviour != GameData.Faction.AttackBehaviour.Passive) { faction = f.id; break; }
            DeadeyeScript.Log("natives: faction " + faction);
            return faction;
        }

        // ------------------------------------------------------------------ every face different
        static readonly Color[] Skin =
        {
            new Color(0.96f, 0.84f, 0.74f), new Color(0.92f, 0.76f, 0.62f), new Color(0.85f, 0.66f, 0.5f), new Color(0.78f, 0.57f, 0.42f),
            new Color(0.7f, 0.5f, 0.36f), new Color(0.62f, 0.42f, 0.3f), new Color(0.52f, 0.35f, 0.24f), new Color(0.43f, 0.28f, 0.19f),
            new Color(0.34f, 0.22f, 0.15f), new Color(0.27f, 0.17f, 0.12f)
        };
        static readonly Color[] Eyes =
        {
            new Color(0.22f, 0.13f, 0.07f), new Color(0.32f, 0.2f, 0.1f), new Color(0.45f, 0.3f, 0.12f), new Color(0.6f, 0.42f, 0.15f),   // browns, amber
            new Color(0.4f, 0.38f, 0.2f), new Color(0.3f, 0.42f, 0.25f), new Color(0.38f, 0.45f, 0.5f), new Color(0.25f, 0.38f, 0.6f)     // hazel, green, grey, blue
        };
        static readonly Color[] Hair =
        {
            new Color(0.03f, 0.03f, 0.03f), new Color(0.08f, 0.06f, 0.05f), new Color(0.16f, 0.1f, 0.06f), new Color(0.27f, 0.17f, 0.1f),
            new Color(0.4f, 0.22f, 0.12f), new Color(0.5f, 0.3f, 0.15f), new Color(0.62f, 0.48f, 0.3f), new Color(0.55f, 0.55f, 0.55f)
        };
        static void Look(Creature c, Role role)
        {
            var skin = Skin[Random.Range(0, Skin.Length)];
            skin = Color.Lerp(skin, Skin[Random.Range(0, Skin.Length)], Random.value * 0.35f);              // in between, too
            var eye = Eyes[Random.Range(0, Random.value < 0.75f ? 4 : Eyes.Length)];                         // mostly brown, sometimes not
            var hair = role == Role.WarChief && Random.value < 0.4f ? Hair[7] : Hair[Random.Range(0, Random.value < 0.7f ? 3 : 7)];
            c.SetColor(skin, Creature.ColorModifier.Skin, false);
            c.SetColor(eye, Creature.ColorModifier.EyesIris, false);
            c.SetColor(hair, Creature.ColorModifier.Hair, false);
            c.SetColor(Color.Lerp(hair, Color.black, 0.3f), Creature.ColorModifier.HairSecondary, true);
            // war paint: a face decal and a body decal, each picked at random - dog fighters and war chiefs always paint face and body,
            // shamans mostly, the others about half the time
            float pf = role == Role.DogFighter || role == Role.WarChief ? 1f : role == Role.Shaman ? 0.85f : role == Role.EagleEye ? 0.6f : 0.5f;
            float pb = role == Role.DogFighter || role == Role.WarChief ? 1f : role == Role.Shaman ? 0.6f : 0.45f;
            // each role draws from the face paints that fit it (after the user's face paint chart); now and then any of them
            int[] set = role == Role.Warrior ? new[] { 1, 8, 15, 16, 17, 21 } : role == Role.EagleEye ? new[] { 3, 9, 12, 19, 21, 22 }
                      : role == Role.Shaman ? new[] { 5, 10, 25, 26, 26 } : role == Role.WarChief ? new[] { 2, 4, 11, 18, 27 } : new[] { 6, 13, 14, 20, 23, 24, 28 };
            int face = Random.value < pf ? (Random.value < 0.8f ? set[Random.Range(0, set.Length)] : Random.Range(1, WarPaint.FaceCount + 1)) : 0;
            int body = Random.value < pb ? Random.Range(1, WarPaint.BodyCount + 1) : 0;
            if ((face > 0 || body > 0) && DeadeyeScript.warPaint && !Gear.BodyHidden(c)) DeadeyeScript.Guard("natives.paint", () => WarPaint.Apply(c, face, body));
        }

        // ------------------------------------------------------------------ shaman poison: a cut or an arrow from him keeps hurting
        sealed class Poison { public float until, next, lastTick = -9f; public int stacks; }
        static readonly Poison poison = new Poison();
        internal static void OnPlayerHit(CollisionInstance hit)
        {
            if (!On || hit == null || hit.sourceCollider == null || braves.Count == 0) return;
            var item = hit.sourceCollider.GetComponentInParent<Item>();
            Creature from = null;
            if (item != null) { var h = item.mainHandler != null ? item.mainHandler : item.lastHandler; from = h != null ? h.creature : null; }
            if (from == null || !braves.TryGetValue(from, out var b) || b.role != Role.Shaman) return;
            float now = Time.time;
            poison.stacks = now < poison.until ? Mathf.Min(3, poison.stacks + 1) : 1;
            poison.until = now + 6f; poison.next = now + 1f;
            Sfx.Play2D("DE_ShamanSpell", 0.5f, 1.3f);
            DeadeyeScript.Log($"poisoned by a shaman (x{poison.stacks})");
        }

        // ------------------------------------------------------------------ every frame
        internal static void Tick(bool deadeye)
        {
            if (!On) { if (braves.Count > 0) OnLevelUnload(); return; }
            float t = Time.time;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var p = pending[i];
                if (p.c == null || p.c.isKilled) { pending.RemoveAt(i); continue; }
                if (t < p.at) continue;
                pending.RemoveAt(i);
                if (!braves.ContainsKey(p.c)) DeadeyeScript.Guard("natives.make", () => Make(p.c));
            }
            var pl = Player.local; var me = pl != null ? pl.creature : null;
            if (me != null && !me.isKilled && t < poison.until && t >= poison.next)
            {
                poison.next = t + 1f;
                DeadeyeScript.Guard("natives.poison", () => me.Damage(1.5f * poison.stacks));
                poison.lastTick = t;
                if (poison.stacks >= 2) Sfx.Play2D("DE_Heartbeat", 0.25f + 0.15f * poison.stacks, 1.1f);
            }
            DeadeyeScript.Guard("natives.poison.view", () => ShamanPoison.View(poison.stacks, poison.until, poison.lastTick));
            DeadeyeScript.Guard("natives.darts", ShamanPoison.TickDarts);
            if (braves.Count == 0) return;
            DeadeyeScript.Guard("natives.venom", () => ShamanPoison.Tick(Shamans()));
            var cam = pl != null && pl.head != null && pl.head.cam != null ? pl.head.cam.transform : null;
            float now = Time.unscaledTime;
            List<Creature> gone = null;
            foreach (var kv in braves)
            {
                var b = kv.Value; var c = kv.Key;
                if (c == null || c.isKilled) { (gone ??= new List<Creature>()).Add(c); continue; }
                bool awake = true; try { awake = c.brain != null && !c.brain.isUnconscious; } catch { }
                float d = cam != null ? Vector3.Distance(cam.position, c.transform.position) : 99f;
                // a cry as he comes at you
                if (awake && DeadeyeScript.warCries && d < 14f && now >= b.nextYell && now - lastYell > 3.5f && !deadeye)
                {
                    b.nextYell = now + Random.Range(10f, 18f); lastYell = now;
                    bool dog = b.role == Role.DogFighter && Sfx.Has("DE_NativeDogCry");          // 0.34: dog fighters' own war whoops, more often
                    if (dog) b.nextYell = now + Random.Range(6f, 11f);
                    Sfx.PlayAt(dog ? "DE_NativeDogCry" : "DE_NativeYell", c.transform.position, dog ? 1f : 0.9f, Random.Range(0.94f, 1.06f));
                }
                if (awake && b.role == Role.Shaman) DeadeyeScript.Guard("natives.shaman", () => ShamanPoison.Act(b, d, now, deadeye));
                if (b.blessedUntil > 0f && now > b.blessedUntil) { b.blessedUntil = 0f; b.blessing = 1f; if (c.animator != null) c.animator.speed = 1f; }
                // the shaman whispers when you're near him
                if (awake && b.role == Role.Shaman && d < 9f && now >= b.nextWhisper)
                {
                    b.nextWhisper = now + Random.Range(7f, 12f);
                    Sfx.PlayAt("DE_ShamanWhisper", c.transform.position, 0.7f);
                }
                // name tag in Deadeye
                bool show = deadeye && DeadeyeScript.frontierTags && cam != null && c.ragdoll != null && c.ragdoll.headPart != null;
                if (show && b.tag == null) b.tag = Tag(Label(b), b.role == Role.WarChief ? new Color(1f, 0.55f, 0.2f) : b.role == Role.Shaman ? new Color(0.55f, 1f, 0.45f) : new Color(0.98f, 0.86f, 0.7f));
                if (b.tag != null)
                {
                    b.tag.gameObject.SetActive(show);
                    if (show)
                    {
                        var head = c.ragdoll.headPart.transform.position + Vector3.up * 0.38f;
                        b.tag.transform.position = head;
                        b.tag.transform.rotation = Quaternion.LookRotation(head - cam.position, Vector3.up);
                        b.tag.transform.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(cam.position, head) * 0.0035f, 0.006f, 0.05f);
                    }
                }
            }
            if (gone != null) foreach (var c in gone) OnKilled(c);
        }

        /// The War Chief's braves take less damage while he stands near them.
        internal static float DamageTaken(Creature c)
        {
            if (!braves.TryGetValue(c, out var b)) return 1f;
            float k = b.blessedUntil > Time.unscaledTime ? b.blessing : 1f;                  // a shaman's blessing
            if (b.role == Role.WarChief) return k;
            foreach (var o in braves.Values)
                if (o.role == Role.WarChief && o.c != null && !o.c.isKilled && Vector3.Distance(o.c.transform.position, c.transform.position) < 12f) return 0.85f * k;
            return k;
        }

        internal static string Label(Brave b) => "Native · " + (b.role == Role.EagleEye ? "Eagle Eyed Warrior" : b.role == Role.WarChief ? "War Chief" : b.role == Role.DogFighter ? "Dog Fighter"
            : b.role == Role.Shaman ? (b.tier == 3 ? "Great Shaman" : b.tier == 2 ? "Elder Shaman" : "Shaman") : b.role.ToString());
        internal static IEnumerable<Brave> All => braves.Values;
        internal static void AddPoison(int n) { float t = Time.time; poison.stacks = t < poison.until ? Mathf.Min(3, poison.stacks + n) : Mathf.Min(3, n); poison.until = t + 6f; poison.next = t + 1f; }

        static Font font;
        static TextMesh Tag(string text, Color col)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var go = new GameObject("Deadeye_NativeTag");
            var t = go.AddComponent<TextMesh>();
            t.font = font; t.text = text; t.fontSize = 48; t.characterSize = 1f; t.anchor = TextAnchor.LowerCenter; t.alignment = TextAlignment.Center; t.color = col;
            var r = go.GetComponent<MeshRenderer>();
            if (tagMat == null) { tagMat = new Material(font.material) { renderQueue = 4040 }; tagMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always); }
            r.sharedMaterial = tagMat;
            return t;
        }
        static Material tagMat;
    }
}
