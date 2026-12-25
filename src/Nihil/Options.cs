// Nihil Force - Mod Options (Mod Options > Nihil Force). Kept short on purpose.
using ThunderRoad;

namespace Nihil
{
    public sealed partial class NihilScript
    {
        const string Cat = "Nihil Force";

        public static ModOptionString[] maxValues = {
            new ModOptionString("1", null, "1"), new ModOptionString("2", null, "2"), new ModOptionString("3", null, "3"), new ModOptionString("4", null, "4"),
            new ModOptionString("5", null, "5"), new ModOptionString("6", null, "6"), new ModOptionString("8", null, "8"), new ModOptionString("10", null, "10") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(0)]
        [ModOption("Max risen", "How many risen can follow you at once. Raising one more sends the oldest back to the void.", valueSourceName = nameof(maxValues), defaultValueIndex = 2)]
        public static string maxRisen = "3";
        public static ModOptionString[] wristValues = { new ModOptionString("Left wrist", null, "left"), new ModOptionString("Right wrist", null, "right") };
        [ModOptionCategory(Cat, 0), ModOptionOrder(1)]
        [ModOption("Darkness counter", "Which wrist shows what you've swallowed: a pale light per person, a grey speck per object.", valueSourceName = nameof(wristValues), defaultValueIndex = 0)]
        public static string wrist = "left";
        /// 1.0: both hands carry the same darkness.
        internal static bool IsDarkness(HandState hs) => true;

        internal static int MaxRisen => int.TryParse(maxRisen, out var n) && n > 0 ? n : 3;
    }
}
