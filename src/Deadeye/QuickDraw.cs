// Deadeye - Quick Draw (tier 2 side skill): pull a gun from one of your holsters and Deadeye starts by itself for a moment.
// It costs core like any Deadeye (and needs a quarter of a core). It starts its own slow-mo and stops it again after 3 seconds.
// The game's unsnap event tells us the moment a gun leaves a holster; if this game version doesn't have it, the hands are
// watched instead (a gun that was holstered a moment ago is now in your hand).
using System.Collections.Generic;
using ThunderRoad;
using UnityEngine;

namespace Deadeye
{
    internal static class QuickDraw
    {
        internal const float Seconds = 3f, MinCore = 0.25f, Cooldown = 6f, Scale = 0.3f;

        static readonly HashSet<Item> hooked = new HashSet<Item>();        // holstered guns we listen to
        static readonly HashSet<Item> holstered = new HashSet<Item>();     // holstered guns seen on the last scan
        static readonly Item[] lastHeld = new Item[2];
        static float nextScan, lastFire = -100f, until = -1f;
        static bool drawn, eventOk = true;
        static AnimationCurve curve;

        /// True while a Quick Draw Deadeye is running (its slow-mo is ours to stop).
        internal static bool Running => until > 0f;

        internal static void Tick()
        {
            float now = Time.unscaledTime;
            if (until > 0f && (now >= until || DeadeyeScript.state != DeadeyeScript.State.Active))
            {
                until = -1f;
                if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled && TimeManager.slowMotionState != TimeManager.SlowMotionState.Stopping)
                    DeadeyeScript.Guard("quickdraw.stop", TimeManager.StopSlowMotion);
            }
            var pl = Player.local; var me = pl != null ? pl.creature : null;
            if (me == null || !DeadeyeScript.QuickDrawOn) { drawn = false; return; }

            if (now >= nextScan) { nextScan = now + 0.25f; Scan(me); }

            // fallback: a gun that was in a holster a moment ago is now in your hand
            for (int s = 0; s < 2; s++)
            {
                var h = s == 0 ? me.handRight : me.handLeft;
                var it = h != null && h.grabbedHandle != null ? h.grabbedHandle.item : null;
                if (it != null && it != lastHeld[s] && holstered.Contains(it)) { holstered.Remove(it); drawn = true; }
                lastHeld[s] = it;
            }
            if (drawn) { drawn = false; Fire(now); }
        }

        static void Scan(Creature me)
        {
            holstered.Clear();
            var all = Item.allActive; if (all == null) return;
            foreach (var it in all)
            {
                if (it == null || it.holder == null || !Guns.IsGun(it)) continue;
                var owner = it.holder.GetComponentInParent<Creature>();
                if (owner != me) continue;
                holstered.Add(it);
                if (eventOk && !hooked.Contains(it))
                {
                    hooked.Add(it);
                    // in its own method: if the event isn't in this game version, only that method fails to load
                    try { Listen(it, me); }
                    catch (System.Exception e) when (e is System.MissingMemberException || e is System.TypeLoadException)
                    { eventOk = false; DeadeyeScript.Log("quick draw: no unsnap event in this game version, watching the hands instead"); }
                }
            }
            if (hooked.Count > 64) hooked.RemoveWhere(x => x == null);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void Listen(Item it, Creature me)
        {
            it.OnUnSnapEvent += holder => { if (holder != null && holder.GetComponentInParent<Creature>() == me) drawn = true; };
        }

        static void Fire(float now)
        {
            if (DeadeyeScript.state != DeadeyeScript.State.Idle || now - lastFire < Cooldown) return;
            if (Core.Value < MinCore) { Sfx.Play2D("DE_Paint", 0.5f, 0.7f); Core.showUntil = now + 2f; return; }
            if (TimeManager.slowMotionState != TimeManager.SlowMotionState.Disabled) return;        // some other slow-mo is running
            lastFire = now;
            DeadeyeScript.Guard("quickdraw.slowmo", () =>
            {
                if (curve == null) curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
                TimeManager.SetSlowMotion(true, Scale, curve, null, true, false);
                until = now + Seconds;
                DeadeyeScript.BeginQuickDraw();
            });
        }

        internal static void Clear() { hooked.Clear(); holstered.Clear(); lastHeld[0] = lastHeld[1] = null; until = -1f; drawn = false; }
    }
}
