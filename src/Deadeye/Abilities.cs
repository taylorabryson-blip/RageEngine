// Deadeye - the tier 3/4 abilities, self-started Deadeye, consumables (Snake Oil, Cigar) and the shop.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    public sealed partial class DeadeyeScript
    {
        static AnimationCurve instantCurve, easeCurve;
        internal static AnimationCurve InstantCurve => instantCurve ??= new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 1f));
        // the higher your tier, the faster Deadeye takes hold: a slow ease at tier 1, a snap at tier 4
        static AnimationCurve c2, c3;
        internal static AnimationCurve EnterCurve => instantOnOff || OneMan || Level >= 4 ? InstantCurve
            : Level == 3 ? (c3 ??= new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.25f, 1f), new Keyframe(1f, 1f)))
            : Level == 2 ? (c2 ??= AnimationCurve.EaseInOut(0f, 0f, 0.55f, 1f))
            : (easeCurve ??= AnimationCurve.EaseInOut(0f, 0f, 1f, 1f));
        /// How fast the Deadeye look comes and goes (per second), and how quickly your slow-mo is noticed.
        internal static float FadeIn => instantOnOff || OneMan || Level >= 4 ? 30f : Level == 3 ? 8f : Level == 2 ? 5f : 3.5f;
        internal static float FadeOut => instantOnOff || Level >= 4 ? 30f : Level == 3 ? 7f : Level == 2 ? 4f : 2.8f;
        internal static float NoticeDelay => instantOnOff || OneMan || Level >= 4 ? 0.02f : Level == 3 ? 0.05f : 0.08f;

        // ------------------------------------------------------------------ Deadeye that starts itself (Faster Reactions, Dirt and Grit)
        static float ownUntil = -1f;
        static void StartOwn(string why, float seconds)
        {
            if (state != State.Idle || Level < 1 || Core.Value + Core.Over < 0.1f) return;
            if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) return;
            TimeManager.SetSlowMotion(true, WorldScale, InstantCurve, null, true, false);
            thisSlowmoSeen = true;
            Begin();
            ownUntil = Time.unscaledTime + seconds;
            Log(why);
        }

        static void TickAbilities()
        {
            float now = Time.unscaledTime;
            var pl = Player.local; var me = pl != null ? pl.creature : null;
            if (me == null) return;
            if (state == State.Active && ownUntil > 0f && now > ownUntil) End(false);
            if (autoStart) Guard("reactions", () => Reactions(me, now));
            if (autoStart || (PerfectTiming && perfectTiming)) Guard("danger", () => Danger(me, now));   // Perfect Timing: only when a man is about to shoot you
            Guard("grit", () => Grit(me, now));
            Guard("grip", () => Grip(me));
            Guard("consume", () => Consumables(me, now));
        }

        // ---- Faster Reactions: anything thrown or shot at you starts Deadeye
        static float nextReact, reactReady;
        static void Reactions(Creature me, float now)
        {
            if (!FasterReactions || state != State.Idle || now < nextReact || now < reactReady) return;
            nextReact = now + 0.1f;
            var all = Item.allActive; if (all == null || Player.local.head == null) return;
            Vector3 head = Player.local.head.transform.position;
            foreach (var it in all)
            {
                if (it == null || it.physicBody == null || it.mainHandler != null || it.holder != null) continue;
                var lh = it.lastHandler; if (lh != null && lh.creature != null && lh.creature.isPlayer) continue;
                Vector3 v = it.physicBody.velocity; float sp = v.magnitude; if (sp < 7f) continue;
                Vector3 d = head - it.transform.position; float dist = d.magnitude;
                if (dist > 12f || dist / sp > 0.9f) continue;
                if (Vector3.Dot(v / sp, d / dist) < 0.93f) continue;
                reactReady = now + 4f;
                StartOwn("Faster Reactions", 6f);
                return;
            }
        }

        // ---- Dirt and Grit: 40% more health, and low health throws you into Deadeye instead of a second wind
        static Creature gritOn; static float gritBase, nextGrit;
        static void Grit(Creature me, float now)
        {
            if (DirtAndGrit)
            {
                if (gritOn != me || me.maxHealth < gritBase * 1.39f)
                {
                    gritOn = me; gritBase = me.maxHealth;
                    float k = me.maxHealth > 0f ? me.currentHealth / me.maxHealth : 1f;
                    me.maxHealth = gritBase * 1.4f; me.currentHealth = me.maxHealth * k;
                }
                if (!me.isKilled && me.maxHealth > 0f && me.currentHealth / me.maxHealth < 0.25f && now > nextGrit)
                {
                    nextGrit = now + 45f;
                    Core.Add(1f);                                                   // nearly dead: a full core, ready when you are
                    if (autoStart && state == State.Idle) StartOwn("Dirt and Grit", 8f);
                }
            }
            else if (gritOn != null)
            {
                if (gritOn == me) { float k = me.currentHealth / Mathf.Max(1f, me.maxHealth); me.maxHealth = gritBase; me.currentHealth = gritBase * k; }
                gritOn = null;
            }
        }

        // ---- Gunslinger: anything handles like a one-hander (dual wield shotguns, two-handed weapons...)
        static readonly Dictionary<Item, float> lightened = new Dictionary<Item, float>();
        static readonly List<Item> gripTmp = new List<Item>();
        static void Grip(Creature me)
        {
            var held0 = me.handRight != null && me.handRight.grabbedHandle != null ? me.handRight.grabbedHandle.item : null;
            var held1 = me.handLeft != null && me.handLeft.grabbedHandle != null ? me.handLeft.grabbedHandle.item : null;
            gripTmp.Clear();
            foreach (var kv in lightened) if (kv.Key == null || !Gunslinger || (kv.Key != held0 && kv.Key != held1)) gripTmp.Add(kv.Key);
            foreach (var it in gripTmp) { if (it != null && it.physicBody != null) it.physicBody.mass = lightened[it]; lightened.Remove(it); }
            if (!Gunslinger) return;
            foreach (var it in new[] { held0, held1 })
            {
                if (it == null || it.physicBody == null || lightened.ContainsKey(it)) continue;
                float m = it.physicBody.mass;
                if (m <= 1.1f) continue;
                lightened[it] = m; it.physicBody.mass = Mathf.Max(1.0f, m * 0.35f);
            }
        }

        // ---- Snake Oil and Cigars: bring one to your mouth
        internal const string SnakeOilId = "DeadeyeSnakeOil", CigarId = "DeadeyeCigar";
        static float mouthSince = -1f; static Item mouthItem; static float nextPuff;
        static void Consumables(Creature me, float now)
        {
            SnakeOilDrink.Watch();
            var head = Player.local.head; if (head == null) return;
            Vector3 mouth = head.transform.position - head.transform.up * 0.08f + head.transform.forward * 0.06f;
            Item near = null;
            foreach (var h in new[] { me.handRight, me.handLeft })
            {
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it == null || it.data == null || (it.data.id != SnakeOilId && it.data.id != CigarId)) continue;
                if (Vector3.Distance(it.transform.position, mouth) < 0.13f) near = it;
            }
            if (near != mouthItem) { mouthItem = near; mouthSince = near != null ? now : -1f; }
            if (near == null) return;
            if (near.data.id == SnakeOilId)
            {
                // 0.35: a real bottle - pop the cork, tip it to your lips and drink what pours out (put the cork back to save
                // the rest). Deadeye reads how much has left the bottle while it's at your mouth.
                float lvl = SnakeOilDrink.Level(near);
                if (lvl < 0f)
                {
                    if (now - mouthSince > 0.6f)                                              // no liquid found: the old sip
                    {
                        Core.SnakeOil(); mouthItem = null; mouthSince = -1f;
                        Guard("snakeoil.despawn", () => near.Despawn()); Log("Snake Oil (sip)");
                    }
                    return;
                }
                if (SnakeOilDrink.Drank(near, lvl) >= 1.5f && !SnakeOilDrink.used.Contains(near))
                {
                    SnakeOilDrink.used.Add(near);
                    Core.SnakeOil(); Sfx.Play2D("DE_Paint", 0.6f, 0.8f); Log("Snake Oil (drunk)");
                }
            }
            else if (near.data.id == CigarId && now - mouthSince > 0.8f && now > nextPuff)
            {
                nextPuff = now + 3f;
                Core.boostUntil = Mathf.Max(Core.boostUntil, now) + 20f;           // each puff: 20 s of half drain, half-price marks
                Core.Add(0.15f);
                float hurt = me.maxHealth * 0.1f;                                   // ...and it costs you
                me.currentHealth = Mathf.Max(1f, me.currentHealth - hurt);
                Sfx.Play2D(DeadeyeScript.RdrSounds ? "DE_RdrExit" : "DE_Exit", 0.35f, 0.6f);
                Log("Cigar puff");
            }
        }
    }
}
