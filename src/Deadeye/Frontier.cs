// Deadeye - The Frontier: every human enemy is a man of the West, not the same NPC in a different hat.
//   Who he is  - Outlaw (most), Lawman (steady, armed, costs honor to kill), Bounty Hunter (tough, hard to rattle).
//   His rank   - Common, Experienced, Elite, Leader.
//   Specialties (0-2) - Quickdraw (armed the moment he arrives), Fast Hands (quicker in everything), Veteran (tougher, harder to hurt),
//                       Hardcase (much tougher), Gang Leader (his men take less damage while he stands), Deadeye Resistant (rare:
//                       Deadeye barely slows him - he glows cold blue so you know).
//   Notorious men - rarely one of four named characters walks in: The Drifter, The Marshal, The Butcher, The Tracker.
//   The fight builds like waves: plain outlaws first, then specialists, leaders, lawmen, bounty hunters, then all of them.
// In Deadeye, each man's name tag shows who he is. Everything here is script on top of the game's own NPCs.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class Frontier
    {
        internal enum Role { Outlaw, Lawman, BountyHunter }
        internal enum Rank { Common, Experienced, Elite, Leader }
        [System.Flags] internal enum Trait { None = 0, Quickdraw = 1, FastHands = 2, Veteran = 4, Hardcase = 8, GangLeader = 16, DeadeyeResistant = 32, Deadeye = 64 }

        internal sealed class Man
        {
            public Creature c; public Role role; public Rank rank; public Trait traits; public string name;
            public float resist;                 // 0 = Deadeye slows him like anyone, 1 = not at all
            public TextMesh tag; public bool tagged;
            public float ownEyeUntil, ownEyeNext;  // his own Deadeye: a few seconds at full speed, now and then
        }
        internal static readonly Dictionary<Creature, Man> men = new Dictionary<Creature, Man>();
        static readonly List<(Creature c, float at)> pending = new List<(Creature, float)>();
        static int heat;                         // kills this level: the fight builds as it climbs
        static bool notoriousThisLevel;

        internal static bool On => DeadeyeScript.frontier != "off";
        static bool InWestern { get { var id = Level.current != null && Level.current.data != null ? Level.current.data.id : null; return id != null && id.IndexOf("Western", System.StringComparison.OrdinalIgnoreCase) >= 0; } }
        /// 0.34: whether this man is one of the Frontier. Deadeye's own gunslinger waves always; in their own town always;
        /// in the game's dungeons only now and then, and only the bandits (see Lands).
        static bool AppliesTo(Creature c)
        {
            if (BountyHunters.called.Contains(c)) return true;
            if (c.data != null && c.data.id != null && (c.data.id.StartsWith("DeadeyeOutlaw") || c.data.id.StartsWith("DeadeyeLawman"))) return true;
            if (c.data != null && c.data.id != null && c.data.id.StartsWith("DeadeyeNative")) return false;
            var cid = Natives.Container(c) ?? "";
            if (cid.StartsWith("DeadeyeGunslinger")) return true;
            if (Lands.InFrontierLand) return true;
            return Lands.IsBandit(c) && Lands.BanditsAreFrontier;
        }

        internal static void OnSpawn(Creature c)
        {
            if (c != null) DeadeyeScript.Guard("frontier.gear.clear", () => Gear.Clear(c));
            if (!On || c == null || c.isPlayer || c.data == null || c.data.id == null) return;
            if (c.data.id.IndexOf("Human", System.StringComparison.OrdinalIgnoreCase) < 0 && !c.data.id.StartsWith("Deadeye")) return;
            pending.Add((c, Time.time + 0.6f));
        }
        internal static void OnKilled(Creature c, bool byPlayer)
        {
            if (!men.TryGetValue(c, out var m)) return;
            if (byPlayer) heat++;
            if (byPlayer && m.role == Role.Lawman) Honor.Change(-0.05f, "killed a lawman");
            if (byPlayer && m.name == "The Tracker") Tracker(+1);
            if (m.tag != null) Object.Destroy(m.tag.gameObject);
            men.Remove(c);
        }
        internal static void OnLevelUnload() { heat = 0; notoriousThisLevel = false; foreach (var m in men.Values) if (m.tag != null) Object.Destroy(m.tag.gameObject); men.Clear(); pending.Clear(); }

        /// Damage a man takes (in the game's damage event, before it lands): leaders' men and veterans take less.
        internal static float DamageTaken(Creature c)
        {
            if (!men.TryGetValue(c, out var m)) return 1f;
            float k = 1f;
            if ((m.traits & Trait.Veteran) != 0) k *= 0.85f;
            if (m.role == Role.Outlaw && m.rank != Rank.Leader && LeaderNear(c)) k *= 0.85f;
            return k;
        }
        static bool LeaderNear(Creature c)
        {
            foreach (var m in men.Values)
                if (m.c != null && m.c != c && !m.c.isKilled && (m.traits & Trait.GangLeader) != 0 && Vector3.Distance(m.c.transform.position, c.transform.position) < 12f) return true;
            return false;
        }
        internal static bool Resistant(Creature c, out float resist) { resist = men.TryGetValue(c, out var m) ? m.resist : 0f; return resist > 0f; }

        // ------------------------------------------------------------------ who he is
        static void Make(Creature c)
        {
            var me = Player.local != null ? Player.local.creature : null;
            if (me != null && c.factionId == me.factionId) return;                      // your own side stays as it is
            if (Natives.Is(c) || Natives.IsPending(c)) return;                          // a Native brave, not a man of the Frontier
            var m = new Man { c = c };
            // the fight builds: 0-5 kills plain outlaws, then specialists, leaders (12+), lawmen (18+), bounty hunters (25+), all of it (35+)
            float r = Random.value;
            m.role = heat >= 25 && r < 0.18f ? Role.BountyHunter : heat >= 18 && r < 0.4f ? Role.Lawman : Role.Outlaw;
            bool called = BountyHunters.called.Contains(c);                              // came for the bounty on your head
            if (called) m.role = Role.BountyHunter;
            if (m.role == Role.BountyHunter) m.rank = Random.value < 0.4f ? Rank.Elite : Rank.Experienced;
            else if (m.role == Role.Lawman) m.rank = heat >= 30 && Random.value < 0.15f ? Rank.Leader : Random.value < 0.5f ? Rank.Experienced : Rank.Common;
            else m.rank = heat >= 12 && Random.value < 0.12f ? Rank.Leader : heat >= 6 && Random.value < 0.35f ? Rank.Experienced : heat >= 35 && Random.value < 0.25f ? Rank.Elite : Rank.Common;
            int n = called ? (Random.value < 0.5f ? 2 : 1) : heat < 6 ? 0 : m.rank == Rank.Common ? (Random.value < 0.35f ? 1 : 0) : m.rank == Rank.Experienced ? 1 : 2;
            for (int i = 0; i < n; i++) m.traits |= Pick(m);
            if (m.rank == Rank.Leader) m.traits |= Trait.GangLeader;
            if (m.role == Role.BountyHunter) m.resist = Mathf.Max(m.resist, 0.35f);   // experienced: Deadeye bites less
            // a notorious man, rarely, once a level
            if (!notoriousThisLevel && heat >= 8 && Random.value < 0.06f) Notorious(m);
            Apply(m);
            men[c] = m;
            DeadeyeScript.Log($"frontier: {Label(m)}");
        }
        static Trait Pick(Man m)
        {
            float r = Random.value;
            if (r < 0.03f && heat >= 20) return Trait.DeadeyeResistant;                // extremely rare
            if (r < 0.07f && heat >= 15) return Trait.Deadeye;                         // rare: a gunman with his own Deadeye
            if (r < 0.28f) return Trait.Quickdraw;
            if (r < 0.50f) return Trait.FastHands;
            if (r < 0.75f) return Trait.Veteran;
            return Trait.Hardcase;
        }
        static void Notorious(Man m)
        {
            notoriousThisLevel = true;
            switch (Random.Range(0, 4))
            {
                case 0: m.name = "The Drifter"; m.role = Role.Outlaw; m.rank = Rank.Elite; m.traits = Trait.Quickdraw | Trait.DeadeyeResistant | Trait.Deadeye; break;
                case 1: m.name = "The Marshal"; m.role = Role.Lawman; m.rank = Rank.Leader; m.traits = Trait.Veteran | Trait.GangLeader; break;
                case 2: m.name = "The Butcher"; m.role = Role.Outlaw; m.rank = Rank.Leader; m.traits = Trait.Hardcase | Trait.GangLeader; break;
                default: m.name = "The Tracker"; m.role = Role.BountyHunter; m.rank = Rank.Elite; m.traits = Trait.FastHands | Trait.Veteran; break;
            }
            Sfx.Play2D("DE_HonorDown", 0.5f, 0.7f);                                   // a low note: someone dangerous has arrived
        }
        static void Apply(Man m)
        {
            var c = m.c;
            float hp = 1f;
            if (m.rank == Rank.Experienced) hp *= 1.2f; else if (m.rank == Rank.Elite) hp *= 1.5f; else if (m.rank == Rank.Leader) hp *= 1.6f;
            if (m.role == Role.Lawman) hp *= 1.15f; else if (m.role == Role.BountyHunter) hp *= 1.35f;
            if ((m.traits & Trait.Veteran) != 0) hp *= 1.2f;
            if ((m.traits & Trait.Hardcase) != 0) hp *= 1.45f;
            if (m.name == "The Tracker") hp *= 1f + 0.2f * Mathf.Min(5, Tracker(0));     // he remembers you - each time he's back, he's tougher
            if (m.name != null) hp *= 1.5f;
            if (hp > 1.01f) DeadeyeScript.Guard("frontier.hp", () => { float k = c.maxHealth > 0f ? c.currentHealth / c.maxHealth : 1f; c.maxHealth *= hp; c.currentHealth = c.maxHealth * k; });
            if ((m.traits & Trait.DeadeyeResistant) != 0) m.resist = m.name != null || m.rank == Rank.Elite ? 1f : 0.7f;
            // 0.35: Deadeye's own cowboy armor, every time - no other mod needed
            Gear.Try(c, () => Outfit(m));
            // lawmen, bounty hunters and quickdraws always carry iron, holstered: quickdraws clear leather in a blink
            NpcGuns.drawSpeed[c] = (m.traits & Trait.Quickdraw) != 0 ? Random.Range(0.12f, 0.25f) : m.role == Role.BountyHunter ? Random.Range(0.4f, 0.7f) : Random.Range(0.7f, 1.3f);
            if (m.role != Role.Outlaw || (m.traits & Trait.Quickdraw) != 0) NpcGuns.ArmNow(c, m.role == Role.BountyHunter && Random.value < 0.5f, (m.traits & Trait.Quickdraw) != 0 ? 0.1f : 1.2f);
        }
        // ------------------------------------------------------------------ cowboy armor (built in)
        static readonly Color[] HatTints = { new Color(0.78f, 0.64f, 0.5f), new Color(0.5f, 0.4f, 0.31f), new Color(0.32f, 0.28f, 0.25f), new Color(0.9f, 0.84f, 0.72f), new Color(0.2f, 0.19f, 0.18f) };
        static readonly Color[] BandTints = { new Color(0.12f, 0.1f, 0.09f), new Color(0.35f, 0.1f, 0.08f), new Color(0.45f, 0.38f, 0.3f) };
        static readonly Color[] BandanaTints = { new Color(0.42f, 0.07f, 0.06f), new Color(0.12f, 0.16f, 0.34f), new Color(0.16f, 0.15f, 0.15f), new Color(0.72f, 0.62f, 0.48f), new Color(0.75f, 0.42f, 0.2f) };
        static readonly Color[] CoatTints = { new Color(0.5f, 0.37f, 0.27f), new Color(0.22f, 0.2f, 0.19f), new Color(0.52f, 0.5f, 0.47f), new Color(0.82f, 0.7f, 0.54f), new Color(0.36f, 0.26f, 0.2f) };
        static readonly Color[] VestTints = { new Color(1f, 1f, 1f), new Color(0.7f, 0.5f, 0.36f), new Color(0.45f, 0.35f, 0.28f), new Color(0.6f, 0.6f, 0.62f) };
        static readonly Color[] BootTints = { new Color(0.62f, 0.42f, 0.27f), new Color(0.42f, 0.3f, 0.22f), new Color(0.25f, 0.21f, 0.19f), new Color(0.7f, 0.55f, 0.4f) };
        static Color Pick(Color[] p) => p[Random.Range(0, p.Length)];
        static bool Outfit(Man m)
        {
            var c = m.c; if (!DeadeyeScript.gearOn) return true;
            if (!Gear.Wear(c, "WestHat", Pick(HatTints))) return false;                     // not dressed yet (body still building): again in a moment
            Gear.HideWorn(c, "helm", "hat", "hood", "cap", "mask", "bandana", "scarf", "boot", "shoe", "sandal");   // what our pieces replace
            bool female = c.data != null && c.data.gender == CreatureData.Gender.Female;
            // hat: one of two cowboy hats, a hatband in a darker colour
            Gear.Wear(c, "WestHatBand", Pick(BandTints));
            if (Random.value < (m.role == Role.Outlaw ? 0.65f : 0.3f)) Gear.Wear(c, "WestBandana", Pick(BandanaTints));
            Gear.Wear(c, "WestBoots", Pick(BootTints));
            if (female) return true;                                                          // the rest is cut for the male body
            Gear.Wear(c, "WestBelt"); Gear.Wear(c, "WestBuckle");
            bool duster = m.role != Role.Outlaw || m.rank == Rank.Leader || m.rank == Rank.Elite || Random.value < 0.25f;
            if (duster) { var t = Pick(CoatTints); Gear.Wear(c, "WestCoat", t); Gear.Wear(c, "WestCoatInner", t); }
            else if (Random.value < 0.8f) Gear.Wear(c, "WestVest", Pick(VestTints));
            if (m.role == Role.BountyHunter || (m.role == Role.Outlaw && Random.value < 0.25f)) Gear.Wear(c, "WestBandolier");
            return true;
        }

        internal static string Label(Man m)
        {
            var parts = new List<string>();
            if (m.name != null) parts.Add(m.name);
            parts.Add((m.rank == Rank.Common ? "" : m.rank + " ") + (m.role == Role.BountyHunter ? "Bounty Hunter" : m.role.ToString()));
            foreach (Trait t in System.Enum.GetValues(typeof(Trait)))
                if (t != Trait.None && t != Trait.GangLeader && (m.traits & t) != 0) parts.Add(Pretty(t));
            if ((m.traits & Trait.GangLeader) != 0 && m.role == Role.Outlaw) parts.Add("Gang Leader");
            return string.Join(" · ", parts);
        }
        static string Pretty(Trait t) => t == Trait.FastHands ? "Fast Hands" : t == Trait.DeadeyeResistant ? "Deadeye Resistant" : t == Trait.Deadeye ? "Has Deadeye" : t.ToString();

        // The Tracker remembers you between sessions: how many times he's come for you.
        static int Tracker(int add)
        {
            int n = 0; var p = string.IsNullOrEmpty(DeadeyeScript.modFolder) ? null : Path.Combine(DeadeyeScript.modFolder, "Deadeye_tracker.txt");
            try { if (p != null && File.Exists(p)) int.TryParse(File.ReadAllText(p).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n); } catch { }
            if (add != 0) { n += add; try { if (p != null) File.WriteAllText(p, n.ToString(CultureInfo.InvariantCulture)); } catch { } }
            return n;
        }

        // ------------------------------------------------------------------ every frame
        internal static void Tick(bool deadeye, float timeScale)
        {
            if (pending.Count > 0)
            {
                float now = Time.time;
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    if (pending[i].c == null || pending[i].c.isKilled) { pending.RemoveAt(i); continue; }
                    if (now < pending[i].at) continue;
                    var c = pending[i].c; pending.RemoveAt(i);
                    if (!AppliesTo(c)) continue;
                    if (!men.ContainsKey(c)) DeadeyeScript.Guard("frontier.make", () => Make(c));
                }
            }
            var cam = Player.local != null && Player.local.head != null && Player.local.head.cam != null ? Player.local.head.cam.transform : null;
            List<Creature> gone = null;
            foreach (var kv in men)
            {
                var m = kv.Value; var c = kv.Key;
                if (c == null || c.isKilled) { (gone ??= new List<Creature>()).Add(c); continue; }
                // Deadeye resistance: his body keeps (some of) its own pace while the world slows
                float speed = 1f;
                if (deadeye && m.resist > 0f && timeScale > 0.01f) speed = Mathf.Lerp(1f, 1f / timeScale, m.resist);
                if ((m.traits & Trait.FastHands) != 0) speed *= 1.15f;
                // his own Deadeye: every 12-20 s, when you're close, his eyes go red (a low hawk cry) and for 3 s he moves at double speed
                if ((m.traits & Trait.Deadeye) != 0 && cam != null)
                {
                    float now = Time.unscaledTime;
                    if (now > m.ownEyeNext && Vector3.Distance(cam.position, c.transform.position) < 20f)
                    {
                        m.ownEyeNext = now + Random.Range(12f, 20f); m.ownEyeUntil = now + 3f;
                        Sfx.PlayAt(DeadeyeScript.RdrSounds ? "DE_RdrEnter" : "DE_Enter", c.transform.position, 0.5f, 0.7f);
                    }
                    if (now < m.ownEyeUntil) speed *= deadeye && timeScale > 0.01f ? 1f / timeScale : 2f;
                }
                if (c.animator != null && Mathf.Abs(c.animator.speed - speed) > 0.01f) c.animator.speed = speed;
                // name tag in Deadeye
                bool show = deadeye && DeadeyeScript.frontierTags && cam != null && c.ragdoll != null && c.ragdoll.headPart != null;
                if (show && m.tag == null) m.tag = MakeTag(Label(m), m);
                if (m.tag != null)
                {
                    m.tag.gameObject.SetActive(show);
                    if (show)
                    {
                        var head = c.ragdoll.headPart.transform.position + Vector3.up * 0.38f;
                        m.tag.transform.position = head;
                        m.tag.transform.rotation = Quaternion.LookRotation(head - cam.position, Vector3.up);
                        float d = Vector3.Distance(cam.position, head); m.tag.transform.localScale = Vector3.one * Mathf.Clamp(d * 0.0035f, 0.006f, 0.05f);
                    }
                }
            }
            if (gone != null) foreach (var c in gone) { if (men.TryGetValue(c, out var m) && m.tag != null) Object.Destroy(m.tag.gameObject); men.Remove(c); }
        }

        static Font font;
        static TextMesh MakeTag(string text, Man m)
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var go = new GameObject("Deadeye_FrontierTag");
            var t = go.AddComponent<TextMesh>();
            t.font = font; t.text = text; t.fontSize = 48; t.characterSize = 1f; t.anchor = TextAnchor.LowerCenter; t.alignment = TextAlignment.Center;
            t.color = (m.traits & Trait.DeadeyeResistant) != 0 ? new Color(0.55f, 0.8f, 1f) : m.name != null ? new Color(1f, 0.35f, 0.2f) : m.role == Role.Lawman ? new Color(0.85f, 0.9f, 1f) : new Color(0.98f, 0.93f, 0.82f);
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(font.material) { renderQueue = 4040 };
            r.sharedMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            return t;
        }
    }
}
