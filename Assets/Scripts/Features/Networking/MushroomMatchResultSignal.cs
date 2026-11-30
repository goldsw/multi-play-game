using System;

namespace MushroomSurvival
{
    /// <summary>Delivers the server-announced final ranking to scene-authored client UI.</summary>
    public static class MushroomMatchResultSignal
    {
        public static event Action<ulong[]> Received;

        internal static void Publish(ulong[] orderedClientIds)
        {
            if (orderedClientIds == null)
                return;

            Received?.Invoke((ulong[])orderedClientIds.Clone());
        }
    }
}
