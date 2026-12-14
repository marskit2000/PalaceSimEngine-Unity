using GameEngine.Core.Time;
using UnityEngine;

namespace PalaceSim.Unity
{
    /// <summary>
    /// Unity-backed monotonic time provider. Anchors Unix time against Time.realtimeSinceStartupAsDouble
    /// so players cannot fast-forward offline rewards or cooldowns by changing their device clock.
    /// Call SyncWithServerUnixTime() whenever an authoritative server timestamp arrives (e.g., UGS Cloud Code).
    /// </summary>
    public sealed class UnityServerTimeProvider : ITimeProvider
    {
        private readonly SyncedTimeProvider _inner;

        public bool IsSyncedWithServer => _inner.IsSyncedWithServer;

        public UnityServerTimeProvider(long? initialServerUnixSeconds = null)
        {
            _inner = new SyncedTimeProvider(
                initialServerUnixSeconds,
                () => Time.realtimeSinceStartupAsDouble);
        }

        public void SyncWithServerUnixTime(long serverUnixSeconds, bool allowBackwardsJump = false)
        {
            _inner.SyncWithServerUnixTime(serverUnixSeconds, allowBackwardsJump);
        }

        public long GetCurrentUnixTimeSeconds()
        {
            return _inner.GetCurrentUnixTimeSeconds();
        }
    }
}
