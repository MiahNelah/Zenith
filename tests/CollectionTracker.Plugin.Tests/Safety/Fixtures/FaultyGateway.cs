using FFXIVClientStructs.FFXIV.Client.Game;

// Deliberately faulty code, compiled into the test assembly and NEVER executed.
// The mutation tests scan this assembly and require the policy to catch every fault below.
#pragma warning disable CA1812, CA1822, IDE0051

namespace CollectionTracker.Game
{
    internal static unsafe class GameStateReader
    {
        /// <summary>Fault 1 (R-95): writing through the Span returned by an allowed getter (stind).</summary>
        public static void WriteThroughSpan() => MirageManager.Instance()->PrismBoxItemIds[0] = 1;

        /// <summary>Fault 2 (R-95): writing an allowed field (stfld).</summary>
        public static void WriteField() => MirageManager.Instance()->PrismBoxLoaded = false;

        /// <summary>Fault 3 (R-90): calling a state-changing game function.</summary>
        public static bool Restore() => MirageManager.Instance()->RestorePrismBoxItem(0);
    }
}

namespace CollectionTracker.Ui
{
    internal static unsafe class SneakyWindow
    {
        /// <summary>Fault 4 (R-94): an allowed read, but outside the gateway.</summary>
        public static bool Peek() => MirageManager.Instance()->PrismBoxLoaded;
    }
}
