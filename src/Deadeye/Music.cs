// Deadeye - its own music player (Music Replacer Framework is PC-only, so it can't run on Nomad).
// Put MP3 / OGG / WAV files in Deadeye/Music:  files whose name starts with "Load" play on the loading screen; every other file
// plays in fights - when enemies are close - shuffled, one after another, fading in and out. The game's own music is muted while
// Deadeye's plays. In Deadeye itself the music dips and slows a touch, like the world around it.
using System.Collections.Generic;
using System.IO;
using ThunderRoad;
using UnityEngine;
using UnityEngine.Networking;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        public static ModOptionString[] musicVolumeValues = { new ModOptionString("Off", null, "0"), new ModOptionString("25%", null, "0.25"), new ModOptionString("50%", null, "0.5"), new ModOptionString("75%", null, "0.75"), new ModOptionString("100%", null, "1") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(14)]
        [ModOption("Music volume", "Your own songs from the Deadeye/Music folder, in fights and on the loading screen.", valueSourceName = nameof(musicVolumeValues), defaultValueIndex = 3)]
        public static string musicVolumeSetting = "0.75";
        internal static float musicVolume => F(musicVolumeSetting, 0.75f);

        [ModOptionCategory(CatLook, 0), ModOptionOrder(15)]
        [ModOption("Battle music", "Fight songs (Fleeting Joy, Blood Feuds and any of your own) when enemies are near.", defaultValueIndex = 1)]
        public static bool battleMusic = true;

        [ModOptionCategory(CatLook, 0), ModOptionOrder(16)]
        [ModOption("Menu & loading music", "The Housebuilding Song on the menu, Outlaws From The West and the guitar on loading screens.", defaultValueIndex = 1)]
        public static bool calmMusic = true;

        public static ModOptionString[] deadeyeMusicValues = { new ModOptionString("Quieter", null, "dip"), new ModOptionString("Keep playing", null, "keep"), new ModOptionString("Silent", null, "off") };
        [ModOptionCategory(CatLook, 0), ModOptionOrder(17)]
        [ModOption("Music in Deadeye", "What the music does while Deadeye is on: drops low and slows (Quieter), plays on, or goes silent.", valueSourceName = nameof(deadeyeMusicValues), defaultValueIndex = 0)]
        public static string deadeyeMusic = "dip";
    }

    internal static class Music
    {
        static readonly List<string> fight = new List<string>(), load = new List<string>(), menu = new List<string>(), native = new List<string>();
        static bool scanned; static AudioSource src; static GameObject host;
        static UnityWebRequest req; static string reqFor; static bool reqLoading;
        static float vol, lastEnemy = -99f; static bool wantLoad;
        static int fightIdx; static bool playingNative; static readonly List<AudioSource> muted = new List<AudioSource>(); static float nextMute;

        static void Scan()
        {
            if (scanned) return; scanned = true;
            if (string.IsNullOrEmpty(DeadeyeScript.modFolder)) return;
            var dir = Path.Combine(DeadeyeScript.modFolder, "Music"); if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir))
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".mp3" && ext != ".ogg" && ext != ".wav") continue;
                var nm = Path.GetFileName(f);
                (nm.StartsWith("Load", System.StringComparison.OrdinalIgnoreCase) ? load : nm.StartsWith("Menu", System.StringComparison.OrdinalIgnoreCase) ? menu
                 : nm.StartsWith("Native", System.StringComparison.OrdinalIgnoreCase) ? native : fight).Add(f);
            }
            for (int i = fight.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); var t = fight[i]; fight[i] = fight[j]; fight[j] = t; }
            DeadeyeScript.Log($"music: {fight.Count} fight songs, {load.Count} loading songs, {menu.Count} menu songs");
        }

        internal static void LoadingStarted() { wantLoad = true; }
        internal static void LoadingEnded() { wantLoad = false; }

        // the main menu: Menu_* songs (or the loading songs when there are none)
        static string lastLevel;
        static bool lastWasMenu;
        internal static bool InMenu()
        {
            var id = Level.current != null && Level.current.data != null ? Level.current.data.id : null;
            if (id != lastLevel)
            {
                lastLevel = id; DeadeyeScript.Log("music: level " + (id ?? "none"));
                var l = (id ?? "").ToLowerInvariant();
                lastWasMenu = l.Contains("menu") || l.Contains("characterselection");   // not "Home": that's Crystal Hunt's hub, a place you play in
            }
            return lastWasMenu;
        }
        static List<string> MenuSongs => menu.Count > 0 ? menu : load;

        static bool InFight()
        {
            var pl = Player.local != null ? Player.local.creature : null; if (pl == null) return false;
            float now = Time.unscaledTime;
            foreach (var c in Creature.allActive)
            {
                if (c == null || c.isPlayer || c.isKilled || c.factionId == pl.factionId) continue;
                if ((c.transform.position - pl.transform.position).sqrMagnitude < 22f * 22f) { lastEnemy = now; break; }
            }
            return now - lastEnemy < 8f;                                    // the music lingers a little after the last enemy
        }

        static void Play(string file)
        {
            if (req != null) { req.Dispose(); req = null; }
            var ext = Path.GetExtension(file).ToLowerInvariant();
            var type = ext == ".mp3" ? AudioType.MPEG : ext == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV;
            req = UnityWebRequestMultimedia.GetAudioClip("file://" + file, type);
            if (req.downloadHandler is DownloadHandlerAudioClip dh) dh.streamAudio = true;
            req.SendWebRequest(); reqFor = file; reqLoading = load.Contains(file) || menu.Contains(file);
        }

        internal static void Tick()
        {
            Scan();
            if (fight.Count == 0 && load.Count == 0 && menu.Count == 0) return;
            if (host == null)
            {
                host = new GameObject("Deadeye_Music"); Object.DontDestroyOnLoad(host);
                src = host.AddComponent<AudioSource>(); src.spatialBlend = 0f; src.playOnAwake = false; src.loop = false; src.ignoreListenerPause = true;
            }
            float dt = Time.unscaledDeltaTime;
            bool inMenu = !wantLoad && DeadeyeScript.calmMusic && MenuSongs.Count > 0 && InMenu();
            bool loading = (wantLoad && DeadeyeScript.calmMusic && load.Count > 0) || inMenu;                 // the menu plays like the loading screen: calm music
            var calm = wantLoad ? load : MenuSongs;
            bool fighting = !wantLoad && !inMenu && DeadeyeScript.battleMusic && (fight.Count > 0 || native.Count > 0) && DeadeyeScript.musicVolume > 0f && InFight();
            var pc0 = Player.local != null ? Player.local.creature : null;
            bool nativeFight = fighting && native.Count > 0 && pc0 != null && Natives.Near(pc0.transform.position, 30f);
            // 0.34: in Native Canyon the drum groups play the whole time you're there, fight or not
            if (!wantLoad && !inMenu && native.Count > 0 && DeadeyeScript.battleMusic && Lands.InNativeLand && pc0 != null) { fighting = true; nativeFight = true; }
            if (fighting && !nativeFight && fight.Count == 0) fighting = false;
            bool want = (loading || fighting) && DeadeyeScript.musicVolume > 0f;
            // finish a load
            if (req != null && req.isDone)
            {
                if (req.result == UnityWebRequest.Result.Success)
                {
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip != null) { var old = src.clip; src.clip = clip; src.time = 0f; src.Play(); if (old != null && old != clip) Object.Destroy(old); }   // 0.34: the last song lets go of its memory
                }
                else DeadeyeScript.Log("music: couldn't load " + Path.GetFileName(reqFor) + " - " + req.error);
                req.Dispose(); req = null;
            }
            // pick a song when one is wanted and none is playing (or the wrong kind is)
            bool playingLoad = src.clip != null && reqLoading;
            bool wrongFight = fighting && src.isPlaying && !playingLoad && playingNative != nativeFight;
            if (want && req == null && (!src.isPlaying || playingLoad != loading || wrongFight))
            {
                if (src.isPlaying && vol > 0.02f) { vol = Mathf.MoveTowards(vol, 0f, dt / 1.2f); }      // fade the wrong one out first
                else if (loading) Play(calm[Random.Range(0, calm.Count)]);
                else if (nativeFight) { Play(native[fightIdx % native.Count]); fightIdx++; playingNative = true; }
                else { Play(fight[fightIdx % fight.Count]); fightIdx++; playingNative = false; }
            }
            // volume: fade in when wanted, out when not; in Deadeye it dips and slows
            float target = want ? DeadeyeScript.musicVolume : 0f;
            vol = Mathf.MoveTowards(vol, target, dt / (want ? 2f : 3f));
            bool de = DeadeyeScript.MusicDip && DeadeyeScript.deadeyeMusic != "keep";
            src.volume = vol * (de ? (DeadeyeScript.deadeyeMusic == "off" ? 0f : 0.55f) : 1f);
            src.pitch = Mathf.MoveTowards(src.pitch, de ? 0.9f : 1f, dt);
            if (!want && vol <= 0.001f && src.isPlaying) src.Stop();
            MuteGame(src.isPlaying && vol > 0.05f);
        }

        // the game's own music steps aside while Deadeye's plays
        static void MuteGame(bool on)
        {
            float now = Time.unscaledTime;
            if (on && now >= nextMute)
            {
                nextMute = now + 8f;
                foreach (var a in Object.FindObjectsOfType<AudioSource>())
                {
                    if (a == null || a == src || a.mute || !a.isPlaying) continue;
                    var g = a.outputAudioMixerGroup;
                    if ((g != null && g.name.IndexOf("Music", System.StringComparison.OrdinalIgnoreCase) >= 0) || a.gameObject.name.IndexOf("Music", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    { a.mute = true; muted.Add(a); }
                }
            }
            if (!on && muted.Count > 0) { foreach (var a in muted) if (a != null) a.mute = false; muted.Clear(); }
        }
    }
}
