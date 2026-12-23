// Rage Engine 0.97 - the serums, toxins, organs, chunks, punch-through, relic weapons, fibres and carving are gone.
// These are the empty stand-ins the rest of the code still calls; they do nothing.
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        internal enum Comp { None }
        internal sealed class BioFx { public Comp comp; public float start, dur, inten, dose; public int stage; public string outcome = ""; public bool used; public bool on93; public float next93; public int n93; }
        internal sealed class ActiveRx { public int rx; public float until; }
        void Clear78(NpcState s) { }
        internal void Open78(NpcState s, Vector3 p, float radius, Vector3 dir, float len) { }
        internal void RevealBones78(NpcState s, RagdollPart part) { }
        internal void RevealBrain78(NpcState s) { }
        internal void Spill78(NpcState s, Vector3 p, float radius, Vector3 outward, bool bonesToo = false) { }
        internal void SpillPart78(NpcState s, RagdollPart part) { }
        void TickGrab78() { }
        public static bool anatomy78 = false;
        static readonly Dictionary<NpcState, object> bodies78 = new Dictionary<NpcState, object>();
        void TickArsenal55() { }
        static readonly object BioHandler = new object(), BioDmgHandler = new object();
        void ClearBio(NpcState s) { }
        internal static bool IsSerum(Comp c) => default;
        void MaybeSpawnEnhanced(NpcState s) { }
        static Texture2D SoftDot()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f; float a = Mathf.Clamp01(1f - d); a *= a; t.SetPixel(x, y, new Color(1f, 1f, 1f, a)); }
            t.Apply(); return t;
        }
        void TickBio(NpcState s, float now) { }
        float AddHeadLoss75(NpcState s, float radius) => default;
        bool Carve75(NpcState s, RagdollPart part, Vector3 at, Vector3 outward, Vector3 throwDir, float radius, float depthIn, float hangChance) => default;
        void ChunkHit93(NpcState s, RagdollPart part, Vector3 point, Vector3 dir, float speed, bool fist, bool kick, float mass, DamageType dt) { }
        void ChunkSlam93(NpcState s, RagdollPart part, Vector3 point, Vector3 dir, float slam) { }
        bool PickUpPiece93(RagdollHand hand, int k, Vector3 palm) => default;
        void TickTear93() { }
        void BrittleHit93(NpcState s, RagdollPart part, Vector3 point, float speed, DamageType dt) { }
        void DeviceHit(NpcState s, CollisionInstance hit, RagdollPart part) { }
        void TickDevices() { }
        void TickIcons90() { }
        internal void OrganHit93(NpcState s, string name, string how) { }
        internal void OrganLost93(NpcState s, string name, string how) { }
        void TickOrgans93(NpcState s, float now) { }
        void Perk56(NpcState s, CollisionInstance hit, RagdollPart part, RagdollPart.Type t, float severity) { }
        void TickAgony90(NpcState s, float now) { }
        void TickPoison90(NpcState s, float now) { }
        void PullOut93(Impale49 im, Vector3 front, Vector3 n) { }
        void PunchHole93(NpcState s, Impale49 im, RagdollPart chest, Vector3 point, Vector3 dir, float speed) { }
        void Bio43Hit(NpcState s, CollisionInstance hit, RagdollPart part, RagdollPart.Type t, float severity) { }
        void Gesture43(NpcState s, int pose, float seconds) { }
        void HoldGesture43(NpcState s, float now) { }
        static bool IncomingSwing43(Creature c) => default;
        bool Lazarus43(NpcState s) => default;
        static void ProfOnRelease(NpcState s) { }
        void ProfOnTrack(NpcState s) { }
        void Tick43(NpcState s, float now) { }
        public static string desperation = "2";
        void SelfHit57(NpcState s, CollisionInstance hit, RagdollPart part, RagdollPart.Type t, float severity) { }
        void TickSelf() { }
        internal static float selfPower = 1f;
        static readonly Color AllyEyes = new Color(0.3f, 0.75f, 1f);
        void MarkInjected(NpcState s, Color col, Vector3 site) { }
        internal static bool RegenActive(NpcState s) => default;
        bool SpineShrug(NpcState s, RagdollPart part, Vector3 point) => default;
        void TickSerum25(NpcState s, float now) { }
        void ClearLab(NpcState s) { }
        void ForgetCarve75(NpcState s) { }
        void TickLab(NpcState s, float now) { }
        public static string labColor = "Auto (blend)";
        void ClearFibres71(NpcState s) { }
        void CutFibres71(RagdollPart stump, RagdollPart limb, Vector3 at, NpcState s) { }
        void Fibre71(RagdollPart pa, Vector3 wa, RagdollPart pb, Vector3 wb, float width, NpcState s, float snapLen = -1f, bool red = false) { }
        void FibreT71(Transform pa, Vector3 wa, Transform pb, Vector3 wb, float width, NpcState s, float snapLen = -1f, bool red = false) { }
        void KillFibre71(int i) { }
        void TickFibres71() { }
        static readonly List<object> fibres71 = new List<object>();
        static RagdollPart PartOf(Creature c, RagdollPart.Type t) { foreach (var p in c.ragdoll.parts) if (p != null && p.type == t) return p; return null; }
        static void ScaleByHp(NpcState s)
        {
            if (s.hpScaled) return;
            var c = s.creature;
            if (c == null || c.maxHealth <= 1f) return;
            s.hpScaled = true;
            float T = Mathf.Clamp(1f + 0.01f * (c.maxHealth - 100f), 0.6f, 12f);
            s.hpT = T; s.hpK = Mathf.InverseLerp(100f, 1000f, c.maxHealth);
            float r = Mathf.Sqrt(T);
            s.toughness *= r; s.painSensitivity /= r; s.balanceStability *= r;
        }
        static void TickCoats() { }
        void TickToxin(NpcState s, float now) { }
        static readonly object ToxHandler = new object();
        void ToxinHit(NpcState s, CollisionInstance hit, RagdollPart part) { }
        public static bool toxinsKill = true;
    }
}
