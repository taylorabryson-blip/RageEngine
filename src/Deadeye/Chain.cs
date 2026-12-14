using UnityEngine;

namespace Deadeye
{
    /// Instinct Chain (from tier 2): every marked hit in one Deadeye builds the chain - a bell that climbs with it,
    /// and from the third hit on each one hands a little core back. Ending Deadeye breaks the chain.
    internal static class Chain
    {
        internal static int Count;
        internal static void Hit()
        {
            Count++;
            if (DeadeyeScript.chainBells) Sfx.Play2D("DE_Bell", Mathf.Min(0.2f + 0.08f * Count, 0.55f), Mathf.Min(1f + 0.06f * (Count - 1), 1.5f));
            if (Count >= 3) Core.Add(0.03f);
        }
        internal static void Reset() { Count = 0; }
    }
}
