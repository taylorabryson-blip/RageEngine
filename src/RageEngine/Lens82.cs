// Rage Engine 0.82 - the Personality Lens. A brass magnifying glass in the item book: hold it and every man near you
// shows what kind he is above his head - Calm, Confident, Nervous, Aggressive, Cautious or Unpredictable.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static readonly HashSet<Item> lenses82 = new HashSet<Item>();
        static readonly Dictionary<NpcState, GameObject> tags82 = new Dictionary<NpcState, GameObject>();
        static readonly Dictionary<PersonalityType, Material> tagMats82 = new Dictionary<PersonalityType, Material>();
        static float nextLensScan82;

        Material TagMat82(PersonalityType t)
        {
            if (tagMats82.TryGetValue(t, out var m) && m != null) return m;
            var tex = GoreTex.MeshTex("Labels/RE_Label_P_" + t + ".png");
            return tagMats82[t] = tex != null ? Mats.MakeTextured(tex, null, Color.white, 0.2f, true) : Mats.Make(Color.white, 0.2f);
        }

        void TickLens82()
        {
            float now = Time.time;
            if (now > nextLensScan82)
            {
                nextLensScan82 = now + 0.5f;
                lenses82.RemoveWhere(x => x == null);
                var all = Item.allActive;
                if (all != null) foreach (var it in all) if (it != null && it.data != null && it.data.id == "RE_Lens" && !lenses82.Contains(it)) { lenses82.Add(it); { if (On("lens.dress")) try { DressLens82(it); } catch (System.Exception __ge) { Fail42("lens.dress", __ge); } } }
            }
            // held?
            bool held = false;
            var pc = Player.local != null ? Player.local.creature : null;
            if (pc != null)
                foreach (var h in new[] { pc.handLeft, pc.handRight })
                    if (h != null && h.grabbedHandle != null && h.grabbedHandle.item != null && h.grabbedHandle.item.data != null && h.grabbedHandle.item.data.id == "RE_Lens") held = true;
            var cam = Camera.main;
            for (int i = 0; i < MaxTracked; i++)
            {
                var s = pool[i];
                tags82.TryGetValue(s, out var tag);
                bool show = held && s.active && s.creature != null && !s.creature.isKilled && pc != null && s.creature.ragdoll != null && s.creature.ragdoll.headPart != null
                            && (s.creature.transform.position - pc.transform.position).sqrMagnitude < 30f * 30f;
                if (!show) { if (tag != null) tag.SetActive(false); continue; }
                if (tag == null)
                {
                    tag = new GameObject("RageEngine_PersonalityTag");
                    tag.AddComponent<MeshFilter>().sharedMesh = Quad();
                    var r = tag.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                    tags82[s] = tag;
                }
                var mr = tag.GetComponent<MeshRenderer>(); var want = TagMat82(s.personality.type);
                if (mr.sharedMaterial != want) mr.sharedMaterial = want;
                tag.SetActive(true);
                Vector3 at = s.creature.ragdoll.headPart.transform.position + Vector3.up * 0.32f;
                tag.transform.position = at;
                if (cam != null) tag.transform.rotation = Quaternion.LookRotation(at - cam.transform.position);
                float d = cam != null ? Vector3.Distance(cam.transform.position, at) : 3f;
                float w = Mathf.Clamp(0.32f + d * 0.035f, 0.32f, 1.1f);                                   // stays readable far away
                tag.transform.localScale = new Vector3(w, w * 0.1875f, 1f);
            }
        }

        /// The lens itself: a brass ring and glass on a dark wooden handle, held by the handle.
        static void DressLens82(Item it)
        {
            foreach (var r in it.GetComponentsInChildren<Renderer>(true)) if (r != null) r.enabled = false;
            Handle h = null; try { h = it.GetMainHandle(Side.Right); } catch { }
            if (h == null) h = it.mainHandleRight != null ? it.mainHandleRight : it.mainHandleLeft;
            Transform at = h != null ? h.transform : it.transform;
            var root = new GameObject("RageEngine_Lens").transform;
            root.SetParent(it.transform, false);
            root.position = at.position; root.rotation = Quaternion.LookRotation(it.transform.forward, it.transform.up);
            void Part(string mesh, Material m, Vector3 pos)
            {
                var mm = BoneModels.Get(mesh); if (mm == null) return;
                var g = new GameObject("RageEngine_LensPart"); g.transform.SetParent(root, false); g.transform.localPosition = pos;
                g.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);       // handle in the hand, the glass standing up beyond it
                g.AddComponent<MeshFilter>().sharedMesh = mm;
                var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            }
            var off = new Vector3(0f, 0f, 0.09f);
            Part("RE_Lens_Handle", Mats.Make(new Color(0.22f, 0.13f, 0.07f), 0.35f), off);
            Part("RE_Lens_Ring", Mats.Make(new Color(0.78f, 0.6f, 0.25f), 0.85f), off);
            Part("RE_Lens_Glass", GlassMat(), off);
        }
    }
}
