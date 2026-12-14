using System;
using System.Diagnostics;

namespace GameEngine.Core.Time
{
    /// <summary>
    /// Provides the current Unix timestamp in seconds. Abstracted for deterministic testing and fast-forward simulations.
    /// </summary>
    public interface ITimeProvider
    {
        long GetCurrentUnixTimeSeconds();
    }

    public sealed class SystemTimeProvider : ITimeProvider
    {
        public long GetCurrentUnixTimeSeconds()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }
    }

    /// <summary>
    /// Monotonic, server-anchored time provider for Unity clients.
    /// Once synced to an authoritative server Unix timestamp, elapsed time advances solely from a
    /// monotonic clock (Stopwatch by default, or Unity's Time.realtimeSinceStartupAsDouble),
    /// preventing players from spoofing offline rewards or cooldowns by changing the device clock.
    /// </summary>
    public sealed class SyncedTimeProvider : ITimeProvider
    {
        private readonly Func<double> _monotonicSecondsProvider;
        private long _anchorServerUnixSeconds;
        private double _anchorMonotonicSeconds;
        private long _lastReturnedUnixSeconds;

        public bool IsSyncedWithServer { get; private set; }

        public SyncedTimeProvider(
            long? initialServerUnixSeconds = null,
            Func<double> monotonicSecondsProvider = null)
        {
            _monotonicSecondsProvider = monotonicSecondsProvider ?? GetStopwatchSeconds;
            _anchorMonotonicSeconds = _monotonicSecondsProvider();

            if (initialServerUnixSeconds.HasValue)
            {
                _anchorServerUnixSeconds = initialServerUnixSeconds.Value;
                IsSyncedWithServer = true;
            }
            else
            {
                _anchorServerUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                IsSyncedWithServer = false;
            }

            _lastReturnedUnixSeconds = _anchorServerUnixSeconds;
        }

        public void SyncWithServerUnixTime(long serverUnixSeconds, bool allowBackwardsJump = false)
        {
            double nowMonotonic = _monotonicSecondsProvider();
            long effective = allowBackwardsJump
                ? serverUnixSeconds
                : System.Math.Max(_lastReturnedUnixSeconds, serverUnixSeconds);

            _anchorServerUnixSeconds = effective;
            _anchorMonotonicSeconds = nowMonotonic;
            _lastReturnedUnixSeconds = effective;
            IsSyncedWithServer = true;
        }

        public long GetCurrentUnixTimeSeconds()
        {
            double elapsedSeconds = _monotonicSecondsProvider() - _anchorMonotonicSeconds;
            if (elapsedSeconds < 0.0)
            {
                elapsedSeconds = 0.0;
            }

            long computed = _anchorServerUnixSeconds + (long)elapsedSeconds;
            if (computed > _lastReturnedUnixSeconds)
            {
                _lastReturnedUnixSeconds = computed;
            }

            return _lastReturnedUnixSeconds;
        }

        private static double GetStopwatchSeconds()
        {
            return (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;
        }
    }

    public sealed class SimulatedTimeProvider : ITimeProvider
    {
        private long _currentUnixTime;

        public SimulatedTimeProvider(long initialUnixTimeSeconds)
        {
            _currentUnixTime = initialUnixTimeSeconds;
        }

        public long GetCurrentUnixTimeSeconds() => _currentUnixTime;

        public void SetTime(long unixTimeSeconds)
        {
            _currentUnixTime = unixTimeSeconds;
        }

        public void AdvanceSeconds(long seconds)
        {
            if (seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds), "Cannot advance time backwards.");
            _currentUnixTime += seconds;
        }

        public void AdvanceMinutes(double minutes)
        {
            AdvanceSeconds((long)(minutes * 60.0));
        }

        public void AdvanceHours(double hours)
        {
            AdvanceSeconds((long)(hours * 3600.0));
        }

        public void AdvanceDays(double days)
        {
            AdvanceSeconds((long)(days * 86400.0));
        }
    }
}
