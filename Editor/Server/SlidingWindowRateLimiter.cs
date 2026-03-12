using System;
using System.Diagnostics;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Sliding window rate limiter with sub-window granularity.
    /// Thread-safe via lock (HttpListener handles requests on background threads).
    /// </summary>
    internal sealed class SlidingWindowRateLimiter
    {
        private readonly int _maxRequests;
        private readonly long _windowMs;
        private readonly int _subWindowCount;
        private readonly long _subWindowMs;

        private readonly int[] _subWindowCounts;
        private int _currentSubWindowIndex;
        private long _currentSubWindowStartTicks;
        private int _totalCount;
        private readonly object _lock = new object();

        private static readonly long TicksPerMs = Stopwatch.Frequency / 1000;

        /// <summary>
        /// Creates a new sliding window rate limiter.
        /// </summary>
        /// <param name="maxRequests">Maximum number of requests allowed per window.</param>
        /// <param name="windowMs">Window duration in milliseconds.</param>
        /// <param name="subWindowCount">Number of sub-windows for sliding granularity.</param>
        public SlidingWindowRateLimiter(int maxRequests = 100, long windowMs = 1000, int subWindowCount = 10)
        {
            if (maxRequests <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxRequests), "Must be positive.");
            if (windowMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(windowMs), "Must be positive.");
            if (subWindowCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(subWindowCount), "Must be positive.");

            _maxRequests = maxRequests;
            _windowMs = windowMs;
            _subWindowCount = subWindowCount;
            _subWindowMs = windowMs / subWindowCount;

            _subWindowCounts = new int[subWindowCount];
            _currentSubWindowIndex = 0;
            _currentSubWindowStartTicks = Stopwatch.GetTimestamp();
            _totalCount = 0;
        }

        /// <summary>
        /// Attempts to acquire a permit. Returns true if allowed, false if rate limited.
        /// </summary>
        public bool TryAcquire()
        {
            lock (_lock)
            {
                AdvanceWindow();

                if (_totalCount >= _maxRequests)
                {
                    return false;
                }

                _subWindowCounts[_currentSubWindowIndex]++;
                _totalCount++;
                return true;
            }
        }

        /// <summary>
        /// Returns the estimated number of milliseconds until a permit is expected to be available.
        /// Returns 0 if a permit is currently available.
        /// </summary>
        public long EstimatedRetryAfterMs()
        {
            lock (_lock)
            {
                AdvanceWindow();

                if (_totalCount < _maxRequests)
                {
                    return 0;
                }

                // The oldest sub-window will expire first, freeing its count.
                // Calculate how long until the current sub-window ends (which triggers
                // the next advance, expiring the oldest sub-window).
                var now = Stopwatch.GetTimestamp();
                var elapsedInCurrentSubWindow = (now - _currentSubWindowStartTicks) / TicksPerMs;
                var remainingInCurrentSubWindow = _subWindowMs - elapsedInCurrentSubWindow;

                if (remainingInCurrentSubWindow <= 0)
                {
                    return 1;
                }

                return remainingInCurrentSubWindow;
            }
        }

        /// <summary>
        /// Advances the window by clearing expired sub-windows based on elapsed time.
        /// Must be called under lock.
        /// </summary>
        private void AdvanceWindow()
        {
            var now = Stopwatch.GetTimestamp();
            var elapsed = (now - _currentSubWindowStartTicks) / TicksPerMs;

            if (elapsed < _subWindowMs)
            {
                return;
            }

            var subWindowsToAdvance = (int)(elapsed / _subWindowMs);

            if (subWindowsToAdvance >= _subWindowCount)
            {
                // Entire window has elapsed; reset everything
                Array.Clear(_subWindowCounts, 0, _subWindowCount);
                _totalCount = 0;
                _currentSubWindowIndex = 0;
                _currentSubWindowStartTicks = now;
                return;
            }

            for (int i = 0; i < subWindowsToAdvance; i++)
            {
                _currentSubWindowIndex = (_currentSubWindowIndex + 1) % _subWindowCount;
                _totalCount -= _subWindowCounts[_currentSubWindowIndex];
                _subWindowCounts[_currentSubWindowIndex] = 0;
            }

            if (_totalCount < 0) _totalCount = 0;

            _currentSubWindowStartTicks += subWindowsToAdvance * _subWindowMs * TicksPerMs;
        }
    }
}
