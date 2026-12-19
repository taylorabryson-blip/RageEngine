using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Count Your Rounds (skill): bring a gun up close and look at it, and the rounds left in it show beside it.
    ///   Shotgun - a row of the user's red shells.  Revolvers and every other gun - a row of the user's .45 rounds.
    ///   One per round left, with the count under it; "empty" in red when there are none.
    /// Only what Deadeye can read from the gun's own script (see Guns.Ammo).
    internal static class RoundCount
    {
        static TextMesh[] tags = new TextMesh[2];
        static Transform[] icons = new Transform[2]; static Material[] iconMats = new Material[2];
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> tex = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static Font font;
        static readonly System.Collections.Generic.Dictionary<Item, string> kinds = new System.Collections.Generic.Dictionary<Item, string>();
        static Texture2D Tex(string name) { if (!tex.TryGetValue(name, out var t)) tex[name] = t = Visuals.LoadTexture(name + ".png"); return t; }
        static Transform Icon(int i)
        {
            if (icons[i] != null) return icons[i];
            var sh = Shader.Find("UI/Default"); if (sh == null) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Deadeye_RoundIcon"; Object.DontDestroyOnLoad(go);
            Object.Destroy(go.GetComponent<Collider>());
            iconMats[i] = new Material(sh) { renderQueue = 4040 }; iconMats[i].SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = iconMats[i]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return icons[i] = go.transform;
        }

        internal static void Tick()
        {
            CheckShots();
            var pl = Player.local; var pc = pl != null ? pl.creature : null;
            Transform cam = pl != null && pl.head != null && pl.head.cam != null ? pl.head.cam.transform : null;
            for (int i = 0; i < 2; i++)
            {
                RagdollHand hand = pc == null ? null : i == 0 ? pc.handLeft : pc.handRight;
                Item gun = null;
                if (DeadeyeScript.CountRounds && cam != null && hand != null && hand.grabbedHandle != null && hand.grabbedHandle.item != null && Guns.IsGun(hand.grabbedHandle.item))
                    gun = hand.grabbedHandle.item;
                bool show = false; Vector3 at = default;
                if (gun != null)
                {
                    at = gun.transform.position;
                    Vector3 to = at - cam.position;
                    show = to.magnitude < 0.5f && Vector3.Angle(cam.forward, to) < 22f;    // held close, looked at
                }
                int n = show ? Guns.Ammo.Left(gun) : -1;
                bool infinite = show && Infinite(gun, n);
                if (!show) { if (tags[i] != null) tags[i].gameObject.SetActive(false); if (icons[i] != null) icons[i].gameObject.SetActive(false); continue; }
                var t = tags[i] ?? (tags[i] = Make());
                if (t == null) continue;
                // which picture: the gun's kind decides
                if (!kinds.TryGetValue(gun, out var kind)) { if (kinds.Count > 64) kinds.Clear(); kinds[gun] = kind = Guns.ShotSound(gun); }
                // a row of the user's own rounds: red shells for a shotgun, .45s for everything else - one per round left
                bool row = true;
                if (infinite) n = int.MaxValue;
                string pic = n <= 0 || infinite ? null : kind == "DE_ShotShotgun" ? "DE_Rounds_Shells_" + Mathf.Min(n, 8) : "DE_Rounds_Bullets_" + Mathf.Min(n, 12);
                var icon = pic != null ? Icon(i) : null; var tx = pic != null ? Tex(pic) : null;
                Vector3 above = at + Vector3.up * 0.1f;
                Quaternion face = Quaternion.LookRotation(above - cam.position, Vector3.up);
                if (icon != null && tx != null)
                {
                    icon.gameObject.SetActive(true); iconMats[i].mainTexture = tx;
                    icon.SetPositionAndRotation(above, face);
                    icon.localScale = row ? new Vector3(0.032f * tx.width / Mathf.Max(1f, tx.height), 0.032f, 1f) : Vector3.one * 0.07f;   // a row of your rounds, or the cylinder / breech
                }
                else if (icons[i] != null) icons[i].gameObject.SetActive(false);
                t.gameObject.SetActive(true);
                bool pictured = icon != null && tx != null;
                t.text = infinite ? "\u221E" : n < 0 ? "can't count" : n == 0 ? "empty" : n.ToString();     // infinite ammo: the infinity sign
                t.color = infinite ? new Color(0.95f, 0.78f, 0.4f) : n == 0 ? new Color(1f, 0.3f, 0.2f) : n < 0 ? new Color(0.8f, 0.8f, 0.8f) : new Color(0.95f, 0.78f, 0.4f);
                t.transform.position = pictured ? above - Vector3.up * (row ? 0.03f : 0.045f) : above;
                t.transform.rotation = face;
                t.transform.localScale = Vector3.one * (infinite ? 0.0045f : pictured ? 0.0016f : 0.0022f);
            }
        }

        // infinite ammo: a gun that never says how many rounds it has (nothing to count, never needs loading), or one whose count
        // doesn't go down when it fires
        sealed class Watch { public int shots; public int drops; }
        static readonly System.Collections.Generic.Dictionary<Item, Watch> watch = new System.Collections.Generic.Dictionary<Item, Watch>();
        static readonly System.Collections.Generic.List<(Item gun, int before, float at)> fired = new System.Collections.Generic.List<(Item, int, float)>();
        /// Every pull of the trigger: what the gun said before, checked again a moment later.
        internal static void NoteShot(Item gun)
        {
            if (gun == null || fired.Count > 16) return;
            int n = Guns.Ammo.Left(gun); if (n > 0) fired.Add((gun, n, Time.unscaledTime));
        }
        static void CheckShots()
        {
            for (int i = fired.Count - 1; i >= 0; i--)
            {
                var f = fired[i]; if (Time.unscaledTime - f.at < 0.35f) continue;
                fired.RemoveAt(i); if (f.gun == null) continue;
                if (!watch.TryGetValue(f.gun, out var w)) { if (watch.Count > 32) watch.Clear(); watch[f.gun] = w = new Watch(); }
                int after = Guns.Ammo.Left(f.gun);
                if (after >= 0 && after < f.before) w.drops++; else if (after >= f.before) w.shots++;
            }
        }
        static bool Infinite(Item gun, int n)
        {
            if (n < 0) return true;                                                   // nothing to count: it never runs dry
            return watch.TryGetValue(gun, out var w) && w.shots >= 3 && w.drops == 0;   // fired three times, the count never moved
        }

        static TextMesh Make()
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return null;
            var go = new GameObject("Deadeye_RoundCount"); Object.DontDestroyOnLoad(go);
            var t = go.AddComponent<TextMesh>();
            t.font = font; t.fontSize = 48; t.characterSize = 1f; t.anchor = TextAnchor.LowerCenter; t.alignment = TextAlignment.Center; t.fontStyle = FontStyle.Bold;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = new Material(font.material) { renderQueue = 4041 };
            r.sharedMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
            return t;
        }
    }
}
