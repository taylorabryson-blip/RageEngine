// Rage Engine 0.90 - small shared helpers that used to live in files that were cut in the 0.90 rework.
using System;
using ThunderRoad;

namespace RageEngine
{
    public sealed partial class RageEngineScript
    {
        static bool Contains(string s, string sub) => s != null && s.IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0;

        static ItemData FindItem(Func<ItemData, bool> pred)
        {
            var list = Catalog.GetDataList(Category.Item);
            if (list == null) return null;
            foreach (var cd in list) if (cd is ItemData d && pred(d)) return d;
            return null;
        }
    }
}
