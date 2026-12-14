// Deadeye - Mod Options: only the look and the effects. Everything else is fixed in code (or comes from the Deadeye skill tree).
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        const string Cat = "Deadeye", CatLook = "Deadeye - Visuals & Sounds", CatExtras = "Deadeye - Extras", CatHonor = "Deadeye - Honor", CatDebug = "Deadeye - Debug";

        // ---------------------------------------------------------------- Honor
        [ModOptionCategory(CatHonor, 2), ModOptionOrder(0)]
        [ModOption("Honor", "Red Dead's honor: killing men who are down or your allies, or attacking the Baron, costs honor; sparing a man (putting him down with non-fatal hits and letting him live) earns it. High honor refills your core faster; low honor makes your Deadeye shots hit harder. Kept between sessions.", defaultValueIndex = 1)]
        public static bool honorSystem = true;

        public static ModOptionString[] honorBarValues = { new ModOptionString("When it changes", null, "change"), new ModOptionString("In Deadeye too", null, "deadeye"), new ModOptionString("Off", null, "off") };
        [ModOptionCategory(CatHonor, 2), ModOptionOrder(1)]
        [ModOption("Honor bar", "When the honor bar shows, low in your view.", valueSourceName = nameof(honorBarValues), defaultValueIndex = 0)]
        public static string honorBar = "change";

        public static ModOptionString[] honorIconValues = { new ModOptionString("Cowboy & skull", null, "cowboy"), new ModOptionString("Deer & wolf", null, "animals") };
        [ModOptionCategory(CatHonor, 2), ModOptionOrder(4)]
        [ModOption("Honor icons", "The icon on the honor bar: a cowboy (high) and a skull (low), or a deer and a wolf.", valueSourceName = nameof(honorIconValues), defaultValueIndex = 0)]
        public static string honorIcons = "cowboy";

        [ModOptionCategory(CatHonor, 2), ModOptionOrder(5)]
        [ModOption("Professionalism", "Clear a fight or dungeon taking few or no lives and you earn honor: most if nobody ever saw you, still plenty if they did.", defaultValueIndex = 1)]
        public static bool honorProfessional = true;

        [ModOptionCategory(CatHonor, 2), ModOptionOrder(6)]
        [ModOption("Brutality costs honor", "Taking a man's head or limbs off as he dies, or a bloodbath (six kills in fifteen seconds), costs honor.", defaultValueIndex = 1)]
        public static bool honorBrutal = true;

        [ModOptionCategory(CatHonor, 2), ModOptionOrder(2)]
        [ModOption("Honor sounds", "A sound when you gain or lose honor.", defaultValueIndex = 1)]
        public static bool honorSounds = true;

        [ModOptionCategory(CatHonor, 2), ModOptionOrder(3)]
        [ModOption("Reset honor", "Switch on to put your honor back in the middle.", defaultValueIndex = 0)]
        public static bool resetHonor = false;
        internal static void TickHonorReset() { if (resetHonor) { resetHonor = false; Honor.Reset(); } }

        public static ModOptionString[] frontierValues = { new ModOptionString("Everywhere", null, "everywhere"), new ModOptionString("Western levels only", null, "western"), new ModOptionString("Off", null, "off") };
        [ModOptionCategory(CatExtras, 1), ModOptionOrder(5)]
        [ModOption("The Frontier", "Human enemies become men of the West: outlaws, lawmen and bounty hunters, with ranks and specialties (Quickdraw, Fast Hands, Veteran, Hardcase, Gang Leader, the rare Deadeye Resistant) and now and then a notorious man by name. The fight builds as you kill.", valueSourceName = nameof(frontierValues), defaultValueIndex = 0)]
        public static string frontier = "everywhere";

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(7)]
        [ModOption("Guns in the shop", "Once you have Deadeye, the shop's weapon racks stock a revolver and rounds from the first tier, shotguns from tier 2.", defaultValueIndex = 1)]
        public static bool shopGuns = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(6)]
        [ModOption("Frontier name tags", "In Deadeye, a tag over each man says who he is.", defaultValueIndex = 1)]
        public static bool frontierTags = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(1)]
        [ModOption("Perfect Timing", "With the Perfect Timing skill, Deadeye kicks in for a moment when a man is about to shoot you (if your core has enough). Off: never.", defaultValueIndex = 1)]
        public static bool perfectTiming = true;

        [ModOptionCategory(CatLook, 0), ModOptionOrder(30)]
        [ModOption("Show organs (tier 3)", "From the third tier, see the organs themselves. Off: glowing spots at every tier.", defaultValueIndex = 1)]
        public static bool showOrgans = true;

        [ModOptionCategory(CatLook, 0), ModOptionOrder(31)]
        [ModOption("Chain bells", "The Instinct Chain: a bell that climbs with every marked hit in one Deadeye.", defaultValueIndex = 1)]
        public static bool chainBells = true;

        // (order kept from older versions so saved choices still match: new looks are added at the end)
        public static ModOptionString[] worldValues = {
            new ModOptionString("Blackout", null, "dark"), new ModOptionString("Old Western", null, "western"), new ModOptionString("Crimson Noir", null, "crimson"),
            new ModOptionString("Day for Night", null, "night"), new ModOptionString("Night Vision", null, "nv"), new ModOptionString("Bleach Bypass", null, "bleach"),
            new ModOptionString("Noir", null, "noir"), new ModOptionString("Desert Heat", null, "desert"), new ModOptionString("Teal & Orange", null, "teal"),
            new ModOptionString("Cold Steel", null, "steel"), new ModOptionString("Faded Photograph", null, "sepia"), new ModOptionString("Blood Moon", null, "bloodmoon"),
            new ModOptionString("Gunsmoke", null, "gunsmoke"), new ModOptionString("Golden Hour", null, "golden"), new ModOptionString("Ghost Town", null, "ghost"),
            new ModOptionString("Purple Haze", null, "purple"), new ModOptionString("Emerald", null, "emerald"), new ModOptionString("Pitch Black", null, "ink"),
            new ModOptionString("None", null, "off") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(0)]
        [ModOption("World", "The film look the world takes in Deadeye. Blackout: everything goes black so only the enemies show.", valueSourceName = nameof(worldValues), defaultValueIndex = 0)]
        public static string worldColor = "dark";

        public static ModOptionString[] worldStrengthValues = { new ModOptionString("Light", null, "0.7"), new ModOptionString("Normal", null, "1"), new ModOptionString("Strong", null, "1.2") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(11)]
        [ModOption("World strength", "How strongly the World look covers the world in Deadeye.", valueSourceName = nameof(worldStrengthValues), defaultValueIndex = 1)]
        public static string worldStrength = "1";

        public static ModOptionString[] glowValues = {
            new ModOptionString("White", null, "white"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Blue", null, "blue"),
            new ModOptionString("Green", null, "green"), new ModOptionString("Off", null, "off"), new ModOptionString("Red", null, "red"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Lime", null, "lime"), new ModOptionString("Teal", null, "teal"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Purple", null, "purple"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Pink", null, "pink"), new ModOptionString("Magenta", null, "magenta"), new ModOptionString("Silver", null, "silver"), new ModOptionString("Bone", null, "bone") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(1)]
        [ModOption("Enemy glow", "How enemies are lit up in Deadeye.", valueSourceName = nameof(glowValues), defaultValueIndex = 0)]
        public static string enemyGlow = "white";

        [ModOptionCategory(CatLook, 0), ModOptionOrder(2)]
        [ModOption("Body glow", "On: the whole enemy glows. Off: enemies don't glow at all - only their fatal spots show.", defaultValueIndex = 1)]
        public static bool bodyGlow = true;

        public static ModOptionString[] lethalValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Pink", null, "pink"),
            new ModOptionString("Purple", null, "purple"), new ModOptionString("White", null, "white"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Lime", null, "lime"), new ModOptionString("Green", null, "green"), new ModOptionString("Teal", null, "teal"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Blue", null, "blue"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Magenta", null, "magenta"), new ModOptionString("Silver", null, "silver"), new ModOptionString("Bone", null, "bone") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(3)]
        [ModOption("Lethal spots", "Red: brain, eyes, throat and heart - a hit here always kills.", valueSourceName = nameof(lethalValues), defaultValueIndex = 0)]
        public static string lethalColor = "red";

        public static ModOptionString[] injuryValues = {
            new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Green", null, "green"),
            new ModOptionString("Blue", null, "blue"), new ModOptionString("White", null, "white"), new ModOptionString("Red", null, "red"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Lime", null, "lime"), new ModOptionString("Teal", null, "teal"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Purple", null, "purple"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Pink", null, "pink"), new ModOptionString("Magenta", null, "magenta"), new ModOptionString("Silver", null, "silver"), new ModOptionString("Bone", null, "bone") };
        public static ModOptionString[] criticalValues = {
            new ModOptionString("Orange", null, "orange"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Pink", null, "pink"),
            new ModOptionString("Purple", null, "purple"), new ModOptionString("White", null, "white"), new ModOptionString("Red", null, "red"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Lime", null, "lime"), new ModOptionString("Green", null, "green"), new ModOptionString("Teal", null, "teal"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Blue", null, "blue"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Magenta", null, "magenta"), new ModOptionString("Silver", null, "silver"), new ModOptionString("Bone", null, "bone") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(4)]
        [ModOption("Critical spots", "Orange: lungs, liver, kidneys, stomach, spleen, guts - a hit here might kill.", valueSourceName = nameof(criticalValues), defaultValueIndex = 0)]
        public static string criticalColor = "orange";

        [ModOptionCategory(CatLook, 0), ModOptionOrder(5)]
        [ModOption("Injury spots", "Yellow: arms, legs and feet - hits here cripple and disarm.", valueSourceName = nameof(injuryValues), defaultValueIndex = 0)]
        public static string injuryColor = "yellow";

        public static ModOptionString[] zoneStyleValues = { new ModOptionString("Glow", null, "glow"), new ModOptionString("Solid", null, "solid") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(6)]
        [ModOption("Zone look", "Glow: a soft glow over each body part. Solid: the zones are painted right onto the body.", valueSourceName = nameof(zoneStyleValues), defaultValueIndex = 0)]
        public static string zoneStyle = "glow";
        internal static bool ZoneSolid => zoneStyle == "solid";

        public static ModOptionString[] markValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("White", null, "white"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Blue", null, "blue"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Lime", null, "lime"), new ModOptionString("Green", null, "green"), new ModOptionString("Teal", null, "teal"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Purple", null, "purple"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Pink", null, "pink"), new ModOptionString("Magenta", null, "magenta"), new ModOptionString("Silver", null, "silver"), new ModOptionString("Bone", null, "bone") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(7)]
        [ModOption("Marks", "The X on a marked target.", valueSourceName = nameof(markValues), defaultValueIndex = 0)]
        public static string markColor = "red";

        public static ModOptionString[] edgeValues = { new ModOptionString("Off", null, "0"), new ModOptionString("Light", null, "0.4"), new ModOptionString("Normal", null, "0.65"), new ModOptionString("Heavy", null, "0.85") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(8)]
        [ModOption("Dark edges", "Darkens the edges of your view in Deadeye.", valueSourceName = nameof(edgeValues), defaultValueIndex = 2)]
        public static string vignette = "0.65";

        public static ModOptionString[] npcGunValues = {
            new ModOptionString("Off", null, "off"), new ModOptionString("Some (30%)", null, "some"),
            new ModOptionString("Most (60%)", null, "most"), new ModOptionString("All", null, "all") };
        public static ModOptionString[] styleValues = { new ModOptionString("My colors", null, "custom"), new ModOptionString("John Marston", null, "marston") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(0)]
        [ModOption("Color style", "My colors: the settings below. John Marston: Red Dead's own Deadeye - an amber world, cream-white bodies, every vital spot red-orange, no injury colors.", valueSourceName = nameof(styleValues), defaultValueIndex = 0)]
        public static string colorStyle = "custom";
        internal static bool Marston => colorStyle == "marston";

        internal const bool meterInView = true;   // the core meter always shows in view (the wrist meter is gone)

        public static ModOptionString[] versionValues = { new ModOptionString(Version, null, Version) };
        [ModOptionCategory(CatDebug, 3), ModOptionOrder(0)]
        [ModOption("Installed version", "The Deadeye version the game has loaded. If this isn't the newest, an old copy is installed.", valueSourceName = nameof(versionValues), defaultValueIndex = 0)]
        public static string installedVersion = Version;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(-2)]
        [ModOption("Instant on and off", "Deadeye snaps on the moment you hit slow-mo and snaps off the moment you let go, like Red Dead. Off: it eases in and out, faster at higher tiers.", defaultValueIndex = 1)]
        public static bool instantOnOff = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(0)]
        [ModOption("Spells on guns", "Imbue a gun you're holding like a sword - fire, lightning, gravity - and its bullets carry the spell. Experimental.", defaultValueIndex = 1)]
        public static bool imbueGuns = true;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(-1)]
        [ModOption("Starts on its own", "Deadeye may start by itself: drawing a weapon with an enemy in sight, an enemy aiming at you, something flying at your head, or low health. Off: it only starts when you use slow-mo.", defaultValueIndex = 0)]
        public static bool autoStart = false;

        [ModOptionCategory(CatDebug, 3), ModOptionOrder(1)]
        [ModOption("Infinite Deadeye", "Your Deadeye core and your focus never run out, so Deadeye lasts as long as you hold it.", defaultValueIndex = 0)]
        public static bool infiniteDeadeye = false;

        [ModOptionCategory(CatExtras, 1), ModOptionOrder(10)]
        [ModOption("NPC guns", "How many enemy humans spawn with a revolver or shotgun (and shoot it). Needs VY's guns.", valueSourceName = nameof(npcGunValues), defaultValueIndex = 2)]
        public static string npcGuns = "most";

        public static ModOptionString[] soundValues = { new ModOptionString("Red Dead", null, "rdr"), new ModOptionString("Hawk", null, "hawk") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(17)]
        [ModOption("Deadeye sounds", "Red Dead: Arthur's own Deadeye sounds. Hawk: a hawk's cry going in and out, a heartbeat while it's on.", valueSourceName = nameof(soundValues), defaultValueIndex = 0)]
        public static string deadeyeSounds = "rdr";
        internal static bool RdrSounds => deadeyeSounds != "hawk" && Sfx.Has("DE_RdrEnter");

        [ModOptionCategory(CatLook, 0), ModOptionOrder(9)]
        [ModOption("Heartbeat", "The heartbeat (Hawk sounds) or Arthur's ticking drone (Red Dead sounds) you hear in Deadeye.", defaultValueIndex = 1)]
        public static bool heartbeat = true;

        // ------------------------------------------------------------------ fixed tuning (not in the menu)
        internal const float HeartVolume = 0.75f;
        internal const float AimAreaMetres = 1.5f;        // aim help: how far off a spot (in metres at the target) still counts
        internal const float PlayerSpeedUp = 1.45f;       // you move this much faster while Deadeye is on
        internal const float ThrowSpeedUp = 1.35f;        // things you throw in Deadeye leave your hand this much faster
        internal static float CoreSeconds => Segments * SegmentSeconds;

        static float F(string s, float d) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
        internal static float Vignette => F(vignette, 0.65f);

        // ------------------------------------------------------------------ colors
        /// One palette for every color setting.
        internal static bool Pal(string key, out Color c)
        {
            switch (key)
            {
                case "red": c = new Color(1f, 0.08f, 0.06f); return true;
                case "crimson": c = new Color(0.75f, 0.02f, 0.12f); return true;
                case "orange": c = new Color(1f, 0.42f, 0.04f); return true;
                case "amber": c = new Color(1f, 0.62f, 0.05f); return true;
                case "gold": c = new Color(1f, 0.8f, 0.2f); return true;
                case "yellow": c = new Color(1f, 0.92f, 0.12f); return true;
                case "lime": c = new Color(0.7f, 1f, 0.15f); return true;
                case "green": c = new Color(0.3f, 1f, 0.35f); return true;
                case "teal": c = new Color(0.1f, 0.85f, 0.75f); return true;
                case "cyan": c = new Color(0.25f, 0.95f, 1f); return true;
                case "blue": c = new Color(0.25f, 0.6f, 1f); return true;
                case "purple": c = new Color(0.7f, 0.25f, 1f); return true;
                case "violet": c = new Color(0.55f, 0.4f, 1f); return true;
                case "pink": c = new Color(1f, 0.4f, 0.65f); return true;
                case "magenta": c = new Color(1f, 0.15f, 0.85f); return true;
                case "white": c = Color.white; return true;
                case "silver": c = new Color(0.78f, 0.82f, 0.88f); return true;
                case "bone": c = new Color(0.98f, 0.9f, 0.74f); return true;
            }
            c = Color.white; return false;
        }
        static Color PalOr(string key, Color d) => Pal(key, out var c) ? c : d;

        /// The World look: a color laid over the world, and how much of the world it covers.
        internal static Color WorldTint() { WorldLook(out var c, out _); return c; }
        internal static void WorldLook(out Color c, out float strength)
        {
            if (Marston) { c = new Color(0.74f, 0.54f, 0.29f); strength = Mathf.Clamp01(0.56f * F(worldStrength, 1f)); return; }   // Red Dead's amber world
            switch (worldColor)
            {
                case "western":   c = new Color(0.74f, 0.54f, 0.29f); strength = 0.56f; break;   // Old Western: the amber wash of Red Dead's own Deadeye
                case "crimson":   c = new Color(0.25f, 0.02f, 0.02f); strength = 0.72f; break;   // Crimson Noir: black and blood red
                case "night":     c = new Color(0.03f, 0.06f, 0.16f); strength = 0.7f; break;    // Day for Night
                case "nv":        c = new Color(0.06f, 0.35f, 0.06f); strength = 0.62f; break;   // Night Vision
                case "bleach":    c = new Color(0.45f, 0.47f, 0.42f); strength = 0.5f; break;    // Bleach Bypass
                case "noir":      c = new Color(0.12f, 0.12f, 0.12f); strength = 0.68f; break;   // Noir
                case "desert":    c = new Color(0.62f, 0.45f, 0.15f); strength = 0.5f; break;    // Desert Heat
                case "teal":      c = new Color(0.03f, 0.22f, 0.26f); strength = 0.62f; break;   // Teal & Orange
                case "steel":     c = new Color(0.12f, 0.18f, 0.26f); strength = 0.62f; break;   // Cold Steel
                case "sepia":     c = new Color(0.68f, 0.58f, 0.42f); strength = 0.6f; break;    // Faded Photograph
                case "bloodmoon": c = new Color(0.4f, 0.05f, 0.02f); strength = 0.6f; break;     // Blood Moon
                case "gunsmoke":  c = new Color(0.35f, 0.36f, 0.38f); strength = 0.55f; break;   // Gunsmoke
                case "golden":    c = new Color(0.75f, 0.48f, 0.12f); strength = 0.45f; break;   // Golden Hour
                case "ghost":     c = new Color(0.7f, 0.72f, 0.7f); strength = 0.55f; break;     // Ghost Town: pale and washed out
                case "purple":    c = new Color(0.22f, 0.06f, 0.3f); strength = 0.62f; break;    // Purple Haze
                case "emerald":   c = new Color(0.02f, 0.25f, 0.12f); strength = 0.62f; break;   // Emerald
                case "ink":       c = Color.black; strength = 0.95f; break;                       // Pitch Black: only the enemies exist
                case "off":       c = Color.black; strength = 0f; break;                          // None
                default:          c = new Color(0.03f, 0.018f, 0.008f); strength = 0.86f; break;  // Blackout: near black with a brown cast
            }
            strength = Mathf.Clamp01(strength * F(worldStrength, 1f));
        }
        // sampled from Red Dead's Deadeye: a cream-white body, red-orange vitals
        static readonly Color MarstonRed = new Color(1f, 0.32f, 0.12f), MarstonGlow = new Color(1f, 0.9f, 0.72f);
        internal static Color GlowColor() => Marston ? MarstonGlow : enemyGlow == "off" ? new Color(0f, 0f, 0f, 0f) : PalOr(enemyGlow, new Color(0.98f, 0.9f, 0.74f));
        internal static Color CriticalColor() => Marston ? MarstonRed : PalOr(criticalColor, new Color(1f, 0.42f, 0.04f));
        internal static Color LethalColor() => Marston ? MarstonRed : PalOr(lethalColor, new Color(1f, 0.08f, 0.06f));
        internal static Color InjuryColor() => Marston ? MarstonGlow : PalOr(injuryColor, new Color(1f, 0.88f, 0.1f));
        internal static Color MarkColor() => Marston ? MarstonRed : PalOr(markColor, new Color(0.95f, 0.08f, 0.05f));
    }

    /// Saves the Deadeye options to Deadeye_settings.txt and puts them back next session.
    internal static class Settings
    {
        static bool applied; static float readyAt = -1f, nextCheck; static string snapshot;
        static string PathTxt => string.IsNullOrEmpty(DeadeyeScript.modFolder) ? null : Path.Combine(DeadeyeScript.modFolder, "Deadeye_settings.txt");

        static List<ModOption> Mine()
        {
            var l = new List<ModOption>();
            var md = DeadeyeScript.myModData;
            if (md == null || md.modOptions == null) return l;
            foreach (var o in md.modOptions) if (o != null && !string.IsNullOrEmpty(o.name) && o.interactionType != ModOption.InteractionType.ButtonList) l.Add(o);
            return l;
        }
        static string Snap(List<ModOption> l)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var o in l) sb.Append(o.name).Append('=').Append(o.currentValueIndex).Append('\n');
            return sb.ToString();
        }

        internal static void Tick()
        {
            var md = DeadeyeScript.myModData;
            if (md == null || md.modOptions == null || md.modOptions.Count == 0) return;
            float now = Time.unscaledTime;
            if (!applied)
            {
                if (readyAt < 0f) { readyAt = now + 2f; return; }
                if (now < readyAt) return;
                applied = true; Restore(); snapshot = Snap(Mine()); nextCheck = now + 3f; return;
            }
            if (now < nextCheck) return;
            nextCheck = now + 3f;
            string s = Snap(Mine());
            if (s == snapshot) return;
            snapshot = s;
            Visuals.SettingsChanged();
            try { var p = PathTxt; if (p != null) File.WriteAllText(p, "# Deadeye settings - written by the mod, delete to reset\n" + s); }
            catch (System.Exception e) { DeadeyeScript.Log("settings save failed: " + e.Message); }
        }

        static void Restore()
        {
            var p = PathTxt; if (p == null || !File.Exists(p)) return;
            var saved = new Dictionary<string, int>();
            foreach (var line in File.ReadAllLines(p))
            {
                if (line.StartsWith("#")) continue;
                int eq = line.LastIndexOf('=');
                if (eq > 0 && int.TryParse(line.Substring(eq + 1), out int i)) saved[line.Substring(0, eq)] = i;
            }
            int n = 0;
            foreach (var o in Mine())
            {
                if (!saved.TryGetValue(o.name, out int idx) || idx < 0 || idx == o.currentValueIndex) continue;
                try { o.Apply(idx); o.RefreshUI(); n++; } catch (System.Exception e) { DeadeyeScript.Log($"'{o.name}' not restored: {e.Message}"); }
            }
            try { ModManager.RefreshModOptionsUI(); } catch { }
            Visuals.SettingsChanged();
            DeadeyeScript.Log($"restored {n} setting(s)");
        }
    }
}
