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
        const string Cat = "Deadeye";

        // (order kept from older versions so saved choices still match: new looks are added at the end)
        public static ModOptionString[] worldValues = {
            new ModOptionString("Blackout", null, "dark"), new ModOptionString("Old Western", null, "western"), new ModOptionString("Crimson Noir", null, "crimson"),
            new ModOptionString("Day for Night", null, "night"), new ModOptionString("Night Vision", null, "nv"), new ModOptionString("Bleach Bypass", null, "bleach"),
            new ModOptionString("Noir", null, "noir"), new ModOptionString("Desert Heat", null, "desert"), new ModOptionString("Teal & Orange", null, "teal"),
            new ModOptionString("Cold Steel", null, "steel") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(0)]
        [ModOption("World", "The film look the world takes in Deadeye. Blackout: everything goes black so only the enemies show.", valueSourceName = nameof(worldValues), defaultValueIndex = 0)]
        public static string worldColor = "dark";

        public static ModOptionString[] glowValues = {
            new ModOptionString("White", null, "white"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Blue", null, "blue"),
            new ModOptionString("Green", null, "green"), new ModOptionString("Off", null, "off") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(1)]
        [ModOption("Enemy glow", "How enemies are lit up in Deadeye.", valueSourceName = nameof(glowValues), defaultValueIndex = 0)]
        public static string enemyGlow = "white";

        [ModOptionCategory(Cat, 0), ModOptionOrder(2)]
        [ModOption("Body glow", "On: the whole enemy glows. Off: enemies don't glow at all - only their fatal spots show.", defaultValueIndex = 1)]
        public static bool bodyGlow = true;

        public static ModOptionString[] lethalValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Pink", null, "pink"),
            new ModOptionString("Purple", null, "purple"), new ModOptionString("White", null, "white") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(3)]
        [ModOption("Lethal spots", "Red: brain, eyes, throat and heart - a hit here always kills.", valueSourceName = nameof(lethalValues), defaultValueIndex = 0)]
        public static string lethalColor = "red";

        public static ModOptionString[] injuryValues = {
            new ModOptionString("Yellow", null, "yellow"), new ModOptionString("Orange", null, "orange"), new ModOptionString("Green", null, "green"),
            new ModOptionString("Blue", null, "blue"), new ModOptionString("White", null, "white") };
        public static ModOptionString[] criticalValues = {
            new ModOptionString("Orange", null, "orange"), new ModOptionString("Amber", null, "amber"), new ModOptionString("Pink", null, "pink"),
            new ModOptionString("Purple", null, "purple"), new ModOptionString("White", null, "white") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(4)]
        [ModOption("Critical spots", "Orange: lungs, liver, kidneys, stomach, spleen, guts - a hit here might kill.", valueSourceName = nameof(criticalValues), defaultValueIndex = 0)]
        public static string criticalColor = "orange";

        [ModOptionCategory(Cat, 0), ModOptionOrder(5)]
        [ModOption("Injury spots", "Yellow: arms, legs and feet - hits here cripple and disarm.", valueSourceName = nameof(injuryValues), defaultValueIndex = 0)]
        public static string injuryColor = "yellow";

        public static ModOptionString[] zoneStyleValues = { new ModOptionString("Glow", null, "glow"), new ModOptionString("Solid", null, "solid") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(6)]
        [ModOption("Zone look", "Glow: a soft glow over each body part. Solid: the zones are painted right onto the body.", valueSourceName = nameof(zoneStyleValues), defaultValueIndex = 0)]
        public static string zoneStyle = "glow";
        internal static bool ZoneSolid => zoneStyle == "solid";

        public static ModOptionString[] markValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("White", null, "white"), new ModOptionString("Gold", null, "gold"), new ModOptionString("Blue", null, "blue") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(7)]
        [ModOption("Marks", "The X on a marked target.", valueSourceName = nameof(markValues), defaultValueIndex = 0)]
        public static string markColor = "red";

        public static ModOptionString[] edgeValues = { new ModOptionString("Off", null, "0"), new ModOptionString("Light", null, "0.4"), new ModOptionString("Normal", null, "0.65"), new ModOptionString("Heavy", null, "0.85") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(8)]
        [ModOption("Dark edges", "Darkens the edges of your view in Deadeye.", valueSourceName = nameof(edgeValues), defaultValueIndex = 2)]
        public static string vignette = "0.65";

        public static ModOptionString[] npcGunValues = {
            new ModOptionString("Off", null, "off"), new ModOptionString("Some (30%)", null, "some"),
            new ModOptionString("Most (60%)", null, "most"), new ModOptionString("All", null, "all") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(10)]
        [ModOption("NPC guns", "How many enemy humans spawn with a revolver or shotgun (and shoot it). Needs VY's guns.", valueSourceName = nameof(npcGunValues), defaultValueIndex = 2)]
        public static string npcGuns = "most";

        [ModOptionCategory(Cat, 0), ModOptionOrder(9)]
        [ModOption("Heartbeat", "The heartbeat you hear in Deadeye.", defaultValueIndex = 1)]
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
        internal static Color WorldTint()
        {
            switch (worldColor)
            {
                case "western": return new Color(0.52f, 0.33f, 0.14f);   // Old Western: deep sepia, like an old photograph
                case "crimson": return new Color(0.3f, 0.05f, 0.04f);    // Crimson Noir: black and blood red
                case "night":   return new Color(0.07f, 0.11f, 0.24f);   // Day for Night: the old movie trick, daylight shot dark blue
                case "nv":      return new Color(0.08f, 0.3f, 0.08f);    // Night Vision: phosphor green
                case "bleach":  return new Color(0.34f, 0.36f, 0.31f);   // Bleach Bypass: drained, grey-green, harsh
                case "noir":    return new Color(0.27f, 0.27f, 0.27f);   // Noir: grey, high contrast with the glowing bodies
                case "desert":  return new Color(0.5f, 0.38f, 0.12f);    // Desert Heat: yellow-brown, sun-baked
                case "teal":    return new Color(0.08f, 0.27f, 0.3f);    // Teal & Orange: teal world, the bodies glow warm against it
                case "steel":   return new Color(0.16f, 0.22f, 0.3f);    // Cold Steel: blue-grey, cold
                default:        return new Color(0.11f, 0.07f, 0.035f);  // Blackout: near black with a western brown cast
            }
        }
        internal static Color GlowColor()
        {
            switch (enemyGlow)
            {
                case "gold": return new Color(1f, 0.85f, 0.45f);
                case "blue": return new Color(0.55f, 0.8f, 1f);
                case "green": return new Color(0.55f, 1f, 0.6f);
                case "off": return new Color(0f, 0f, 0f, 0f);
                default: return new Color(0.98f, 0.9f, 0.74f);          // warm, sun-bleached white
            }
        }
        internal static Color CriticalColor()
        {
            switch (criticalColor)
            {
                case "amber": return new Color(1f, 0.62f, 0.05f);
                case "pink": return new Color(1f, 0.4f, 0.55f);
                case "purple": return new Color(0.75f, 0.3f, 1f);
                case "white": return Color.white;
                default: return new Color(1f, 0.42f, 0.04f);
            }
        }
        internal static Color LethalColor()
        {
            switch (lethalColor)
            {
                case "orange": return new Color(1f, 0.45f, 0.08f);
                case "pink": return new Color(1f, 0.3f, 0.65f);
                case "purple": return new Color(0.7f, 0.25f, 1f);
                case "white": return Color.white;
                default: return new Color(1f, 0.08f, 0.06f);
            }
        }
        internal static Color InjuryColor()
        {
            switch (injuryColor)
            {
                case "orange": return new Color(1f, 0.55f, 0.1f);
                case "green": return new Color(0.35f, 1f, 0.35f);
                case "blue": return new Color(0.3f, 0.7f, 1f);
                case "white": return Color.white;
                default: return new Color(1f, 0.88f, 0.1f);
            }
        }
        internal static Color MarkColor()
        {
            switch (markColor)
            {
                case "white": return Color.white;
                case "gold": return new Color(1f, 0.8f, 0.15f);
                case "blue": return new Color(0.25f, 0.75f, 1f);
                default: return new Color(0.95f, 0.08f, 0.05f);
            }
        }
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
