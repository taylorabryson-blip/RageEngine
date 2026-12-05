// Deadeye - Mod Options (one tab, "Deadeye") and the settings file that keeps them between sessions.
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

        [ModOptionCategory(Cat, 0), ModOptionOrder(0)]
        [ModOption("Deadeye", "Master switch.", defaultValueIndex = 1)]
        public static bool modEnabled = true;

        public static ModOptionString[] levelValues = { new ModOptionString("I - Steady", null, "1"), new ModOptionString("II - Marked", null, "2"), new ModOptionString("III - Mastery", null, "3") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(1)]
        [ModOption("Deadeye level", "I Steady: slow time, the Deadeye look, harder hits. II Marked: weak spots light up - hit them for criticals. III Mastery: aim at marks to paint them, thrown and shot weapons fly to your paints, and when Deadeye ends every paint left gets hit.", valueSourceName = nameof(levelValues), defaultValueIndex = 2)]
        public static string level = "3";
        internal static int Level => level == "1" ? 1 : level == "2" ? 2 : 3;

        public static ModOptionString[] activationValues = { new ModOptionString("Slow-mo + temple tap", null, "both"), new ModOptionString("Game slow-mo only", null, "game"), new ModOptionString("Temple tap only", null, "tap") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(2)]
        [ModOption("Activate with", "Game slow-mo: your normal slow-mo becomes Deadeye and your focus is the Deadeye core. Temple tap: empty hand beside your head + trigger, with its own core (tap again to let go).", valueSourceName = nameof(activationValues), defaultValueIndex = 0)]
        public static string activation = "both";
        internal static bool UseGameSlowmo => activation != "tap";
        internal static bool UseTempleTap => activation != "game";

        public static ModOptionString[] slowValues = { new ModOptionString("Heavy (0.2x)", null, "0.2"), new ModOptionString("Classic (0.3x)", null, "0.3"), new ModOptionString("Light (0.45x)", null, "0.45") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(3)]
        [ModOption("Time slow (temple tap)", "How slow the world gets when you start Deadeye with the temple tap. Game slow-mo keeps the game's own speed.", valueSourceName = nameof(slowValues), defaultValueIndex = 1)]
        public static string slow = "0.3";
        internal static float SlowScale => F(slow, 0.3f);

        public static ModOptionString[] lengthValues = { new ModOptionString("6 seconds", null, "6"), new ModOptionString("9 seconds", null, "9"), new ModOptionString("12 seconds", null, "12"), new ModOptionString("16 seconds", null, "16"), new ModOptionString("Endless", null, "0") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(4)]
        [ModOption("Core length (temple tap)", "How long a full Deadeye core lasts. Kills and critical hits refill it; it also refills slowly on its own.", valueSourceName = nameof(lengthValues), defaultValueIndex = 1)]
        public static string coreLength = "9";
        internal static bool InfiniteCore => coreLength == "0";
        internal static float CoreSeconds => Mathf.Max(2f, F(coreLength, 9f));

        // ---- the look ----
        public static ModOptionString[] worldColorValues = {
            new ModOptionString("Classic sepia", null, "sepia"), new ModOptionString("Gold rush", null, "gold"), new ModOptionString("Blood red", null, "red"),
            new ModOptionString("Cold blue", null, "blue"), new ModOptionString("Ghost green", null, "green"), new ModOptionString("Violet", null, "violet"), new ModOptionString("Shadow", null, "shadow") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(10)]
        [ModOption("World color", "The tint the world takes while Deadeye is on.", valueSourceName = nameof(worldColorValues), defaultValueIndex = 0)]
        public static string worldColor = "sepia";

        public static ModOptionString[] strengthValues = { new ModOptionString("Light", null, "0.55"), new ModOptionString("Normal", null, "0.8"), new ModOptionString("Strong", null, "1") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(11)]
        [ModOption("Color strength", "", valueSourceName = nameof(strengthValues), defaultValueIndex = 1)]
        public static string colorStrength = "0.8";

        public static ModOptionString[] vignetteValues = { new ModOptionString("Off", null, "0"), new ModOptionString("Light", null, "0.35"), new ModOptionString("Normal", null, "0.6"), new ModOptionString("Heavy", null, "0.82") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(12)]
        [ModOption("Dark edges", "The darkened edges of your view.", valueSourceName = nameof(vignetteValues), defaultValueIndex = 2)]
        public static string vignette = "0.6";

        public static ModOptionString[] markColorValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("White", null, "white"), new ModOptionString("Gold", null, "gold"),
            new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Green", null, "green"), new ModOptionString("Match world color", null, "world") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(13)]
        [ModOption("Weak spot color", "The glowing weak spots (level II and III) and the Deadeye core on your wrist.", valueSourceName = nameof(markColorValues), defaultValueIndex = 1)]
        public static string markColor = "white";

        public static ModOptionString[] paintColorValues = {
            new ModOptionString("Red", null, "red"), new ModOptionString("Crimson", null, "crimson"), new ModOptionString("White", null, "white"),
            new ModOptionString("Gold", null, "gold"), new ModOptionString("Cyan", null, "cyan"), new ModOptionString("Green", null, "green") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(14)]
        [ModOption("Painted X color", "The X on a painted target (level III).", valueSourceName = nameof(paintColorValues), defaultValueIndex = 0)]
        public static string paintColor = "red";

        // ---- mastery ----
        public static ModOptionString[] paintModeValues = { new ModOptionString("Hold use button + aim", null, "hold"), new ModOptionString("Just aim", null, "auto") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(20)]
        [ModOption("Paint by", "Level III. Hold use button + aim: hold the spell/use button with anything in your hand and sweep it over the glowing spots - each one gets an X. Just aim: point at a spot for a moment. With a gun you always just aim (its trigger shoots).", valueSourceName = nameof(paintModeValues), defaultValueIndex = 0)]
        public static string paintMode = "hold";

        public static ModOptionString[] paintWithValues = { new ModOptionString("Hand or weapon", null, "hand"), new ModOptionString("Your eyes", null, "eyes") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(21)]
        [ModOption("Paint with", "Level III. Hand or weapon: what you hold (or your hand) points at the spot. Your eyes: look at it (and hold the use button if painting by holding).", valueSourceName = nameof(paintWithValues), defaultValueIndex = 0)]
        public static string paintWith = "hand";

        public static ModOptionString[] aimHelpValues = { new ModOptionString("Light", null, "4"), new ModOptionString("Strong", null, "8"), new ModOptionString("Max", null, "13") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(22)]
        [ModOption("Aim help", "How close you have to be to a glowing spot for it to count. Once you're on a spot it sticks.", valueSourceName = nameof(aimHelpValues), defaultValueIndex = 1)]
        public static string aimHelp = "8";
        internal static float AimHelp => F(aimHelp, 8f);

        [ModOptionCategory(Cat, 0), ModOptionOrder(23)]
        [ModOption("Aim lines", "A faint line from what you're holding, so you can see where it points.", defaultValueIndex = 1)]
        public static bool aimLines = true;

        public static ModOptionString[] releaseValues = { new ModOptionString("Hit every paint", null, "all"), new ModOptionString("Only guide thrown & shot weapons", null, "guide") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(24)]
        [ModOption("When Deadeye ends", "Level III. Hit every paint: every paint left gets struck as time comes back, with whatever you're holding. Only guide: paints only steer what you throw or shoot.", valueSourceName = nameof(releaseValues), defaultValueIndex = 0)]
        public static string release = "all";

        public static ModOptionString[] powerValues = { new ModOptionString("Light", null, "0.6"), new ModOptionString("Normal", null, "1"), new ModOptionString("Brutal", null, "1.5") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(25)]
        [ModOption("Strike power", "How hard Deadeye strikes and criticals hit. Scales with the NPC's health, so it works with Rage Engine's tougher NPCs too.", valueSourceName = nameof(powerValues), defaultValueIndex = 1)]
        public static string power = "1";
        internal static float StrikePower => F(power, 1f);

        public static ModOptionString[] gunValues = { new ModOptionString("Realistic (jolt, no flying)", null, "real"), new ModOptionString("Game default", null, "game") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(26)]
        [ModOption("Gun hits", "Works with gun mods. Realistic: a bullet jolts the NPC instead of launching him across the room. Always on, in or out of Deadeye.", valueSourceName = nameof(gunValues), defaultValueIndex = 0)]
        public static string gunHits = "real";

        // ---- sound / hud ----
        public static ModOptionString[] heartValues = { new ModOptionString("Off", null, "0"), new ModOptionString("Quiet", null, "0.4"), new ModOptionString("Normal", null, "0.75"), new ModOptionString("Loud", null, "1") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(30)]
        [ModOption("Heartbeat", "The heartbeat you hear in Deadeye.", valueSourceName = nameof(heartValues), defaultValueIndex = 2)]
        public static string heartbeat = "0.75";
        internal static float HeartVolume => F(heartbeat, 0.75f);

        [ModOptionCategory(Cat, 0), ModOptionOrder(31)]
        [ModOption("Core on your wrist", "The Deadeye core ring on the back of your left hand.", defaultValueIndex = 1)]
        public static bool wristCore = true;

        static float F(string s, float d) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;

        // ------------------------------------------------------------------ colors
        internal static Color WorldTint()
        {
            switch (worldColor)
            {
                case "gold": return new Color(1f, 0.86f, 0.42f);
                case "red": return new Color(1f, 0.42f, 0.36f);
                case "blue": return new Color(0.52f, 0.72f, 1f);
                case "green": return new Color(0.6f, 1f, 0.62f);
                case "violet": return new Color(0.8f, 0.58f, 1f);
                case "shadow": return new Color(0.62f, 0.62f, 0.66f);
                default: return new Color(1f, 0.78f, 0.5f);       // classic sepia
            }
        }
        internal static Color MarkColor()
        {
            switch (markColor)
            {
                case "red": return new Color(1f, 0.2f, 0.14f);
                case "gold": return new Color(1f, 0.82f, 0.25f);
                case "cyan": return new Color(0.3f, 0.92f, 1f);
                case "green": return new Color(0.35f, 1f, 0.4f);
                case "world": { var t = WorldTint(); return Color.Lerp(t, Color.white, 0.25f); }
                default: return new Color(1f, 0.97f, 0.9f);
            }
        }
        internal static Color PaintColor()
        {
            switch (paintColor)
            {
                case "crimson": return new Color(0.7f, 0.02f, 0.06f);
                case "white": return Color.white;
                case "gold": return new Color(1f, 0.8f, 0.15f);
                case "cyan": return new Color(0.2f, 0.9f, 1f);
                case "green": return new Color(0.3f, 1f, 0.35f);
                default: return new Color(0.95f, 0.08f, 0.05f);
            }
        }
    }

    /// Saves every Deadeye option to Deadeye_settings.txt and puts them back next session.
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
