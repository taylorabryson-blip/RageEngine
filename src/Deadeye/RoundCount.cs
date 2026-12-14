using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    /// Count Your Rounds (skill): bring a gun up close and look at it, and the rounds left in it show beside it -
    /// a row of brass cartridges, spent ones dark. Only what Deadeye can read from the gun's own script (see Guns.Ammo).
    internal static class RoundCount
    {
        static TextMesh[] tags = new TextMesh[2];
        static Font font;

        internal static void Tick()
        {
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
                if (!show) { if (tags[i] != null) tags[i].gameObject.SetActive(false); continue; }
                var t = tags[i] ?? (tags[i] = Make());
                if (t == null) continue;
                t.gameObject.SetActive(true);
                t.text = n < 0 ? "?" : n == 0 ? "empty" : new string('|', Mathf.Min(n, 12)) + "  " + n;
                t.color = n == 0 ? new Color(1f, 0.3f, 0.2f) : new Color(0.95f, 0.78f, 0.4f);
                t.transform.position = at + Vector3.up * 0.09f;
                t.transform.rotation = Quaternion.LookRotation(t.transform.position - cam.position, Vector3.up);
                t.transform.localScale = Vector3.one * 0.0022f;
            }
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
