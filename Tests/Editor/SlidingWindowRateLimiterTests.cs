using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unichan.Editor.Server;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class SlidingWindowRateLimiterTests
    {
        // -----------------------------------------------------------------------
        // TryAcquire: basic limit enforcement
        // -----------------------------------------------------------------------

        [Test]
        public void TryAcquire_UnderLimit_ReturnsTrue()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 10, windowMs: 1000, subWindowCount: 10);

            var result = limiter.TryAcquire();

            Assert.IsTrue(result);
        }

        [Test]
        public void TryAcquire_AtExactLimit_LastCallReturnsTrue()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 1000, subWindowCount: 10);

            for (int i = 0; i < 4; i++)
            {
                limiter.TryAcquire();
            }

            Assert.IsTrue(limiter.TryAcquire());
        }

        [Test]
        public void TryAcquire_ExceedsLimit_ReturnsFalse()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 1000, subWindowCount: 10);

            for (int i = 0; i < 5; i++)
            {
                limiter.TryAcquire();
            }

            Assert.IsFalse(limiter.TryAcquire());
        }

        [Test]
        public void TryAcquire_100Requests_101stReturnsFalse()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 100, windowMs: 1000, subWindowCount: 10);

            for (int i = 0; i < 100; i++)
            {
                Assert.IsTrue(limiter.TryAcquire(), $"Request {i + 1} should succeed");
            }

            Assert.IsFalse(limiter.TryAcquire(), "Request 101 should be rejected");
        }

        // -----------------------------------------------------------------------
        // TryAcquire: window expiry recovery
        // -----------------------------------------------------------------------

        [Test]
        public void TryAcquire_AfterWindowExpires_AllowsAgain()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 200, subWindowCount: 10);

            for (int i = 0; i < 5; i++)
            {
                limiter.TryAcquire();
            }

            Assert.IsFalse(limiter.TryAcquire(), "Should be limited before window expires");

            // Wait for the full window to expire
            Thread.Sleep(250);

            Assert.IsTrue(limiter.TryAcquire(), "Should allow again after window expires");
        }

        [Test]
        public void TryAcquire_AfterPartialWindowExpires_AllowsPartially()
        {
            // 5 requests max, 200ms window, 2 sub-windows of 100ms each
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 200, subWindowCount: 2);

            // Fill up to limit
            for (int i = 0; i < 5; i++)
            {
                limiter.TryAcquire();
            }

            Assert.IsFalse(limiter.TryAcquire(), "Should be limited");

            // Wait for one sub-window to expire (100ms + margin)
            Thread.Sleep(150);

            // After advancing one sub-window, the oldest sub-window's counts are cleared.
            // Since all 5 requests were in the first sub-window, they should be freed.
            Assert.IsTrue(limiter.TryAcquire(), "Should allow after sub-window expires");
        }

        // -----------------------------------------------------------------------
        // EstimatedRetryAfterMs
        // -----------------------------------------------------------------------

        [Test]
        public void EstimatedRetryAfterMs_WhenNotLimited_ReturnsZero()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 10, windowMs: 1000, subWindowCount: 10);

            Assert.AreEqual(0, limiter.EstimatedRetryAfterMs());
        }

        [Test]
        public void EstimatedRetryAfterMs_WhenLimited_ReturnsPositiveValue()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 1000, subWindowCount: 10);

            for (int i = 0; i < 5; i++)
            {
                limiter.TryAcquire();
            }

            var retryAfter = limiter.EstimatedRetryAfterMs();

            Assert.Greater(retryAfter, 0, "Should return positive retry-after when limited");
        }

        [Test]
        public void EstimatedRetryAfterMs_WhenLimited_DoesNotExceedSubWindowMs()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 5, windowMs: 1000, subWindowCount: 10);

            for (int i = 0; i < 5; i++)
            {
                limiter.TryAcquire();
            }

            var retryAfter = limiter.EstimatedRetryAfterMs();

            // Sub-window is 100ms; retry should be at most that
            Assert.LessOrEqual(retryAfter, 100, "Retry-after should not exceed sub-window duration");
        }

        // -----------------------------------------------------------------------
        // Thread safety: concurrent access
        // -----------------------------------------------------------------------

        [Test]
        public void TryAcquire_ConcurrentAccess_DoesNotExceedLimit()
        {
            const int maxRequests = 100;
            var limiter = new SlidingWindowRateLimiter(maxRequests: maxRequests, windowMs: 5000, subWindowCount: 10);

            int successCount = 0;
            var barrier = new Barrier(10);

            var tasks = new Task[10];
            for (int t = 0; t < 10; t++)
            {
                tasks[t] = Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    for (int i = 0; i < 20; i++)
                    {
                        if (limiter.TryAcquire())
                        {
                            Interlocked.Increment(ref successCount);
                        }
                    }
                });
            }

            Task.WaitAll(tasks);

            // 10 threads x 20 attempts = 200 attempts, but only 100 should succeed
            Assert.AreEqual(maxRequests, successCount,
                "Exactly maxRequests should succeed under concurrent access");
        }

        [Test]
        public void TryAcquire_ConcurrentAccess_NoExceptions()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 50, windowMs: 1000, subWindowCount: 10);

            var tasks = new Task[20];
            for (int t = 0; t < 20; t++)
            {
                tasks[t] = Task.Run(() =>
                {
                    for (int i = 0; i < 100; i++)
                    {
                        limiter.TryAcquire();
                        limiter.EstimatedRetryAfterMs();
                    }
                });
            }

            Assert.DoesNotThrow(() => Task.WaitAll(tasks));
        }

        // -----------------------------------------------------------------------
        // Constructor validation
        // -----------------------------------------------------------------------

        [Test]
        public void Constructor_ZeroMaxRequests_Throws()
        {
            Assert.That(() => new SlidingWindowRateLimiter(maxRequests: 0),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void Constructor_NegativeWindowMs_Throws()
        {
            Assert.That(() => new SlidingWindowRateLimiter(windowMs: -1),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }

        [Test]
        public void Constructor_ZeroSubWindowCount_Throws()
        {
            Assert.That(() => new SlidingWindowRateLimiter(subWindowCount: 0),
                Throws.TypeOf<System.ArgumentOutOfRangeException>());
        }

        // -----------------------------------------------------------------------
        // Default parameters
        // -----------------------------------------------------------------------

        [Test]
        public void Constructor_DefaultParameters_Allows100Requests()
        {
            var limiter = new SlidingWindowRateLimiter();

            for (int i = 0; i < 100; i++)
            {
                Assert.IsTrue(limiter.TryAcquire(), $"Request {i + 1} should succeed with defaults");
            }

            Assert.IsFalse(limiter.TryAcquire(), "Request 101 should fail with defaults");
        }

        // -----------------------------------------------------------------------
        // Custom parameters via constructor injection
        // -----------------------------------------------------------------------

        [Test]
        public void Constructor_CustomParameters_RespectsMaxRequests()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 3, windowMs: 500, subWindowCount: 5);

            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsFalse(limiter.TryAcquire());
        }

        // -----------------------------------------------------------------------
        // Edge case: single sub-window
        // -----------------------------------------------------------------------

        [Test]
        public void TryAcquire_SingleSubWindow_WorksCorrectly()
        {
            var limiter = new SlidingWindowRateLimiter(maxRequests: 3, windowMs: 200, subWindowCount: 1);

            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsTrue(limiter.TryAcquire());
            Assert.IsFalse(limiter.TryAcquire());

            Thread.Sleep(250);

            Assert.IsTrue(limiter.TryAcquire(), "Should allow after full window with single sub-window");
        }
    }
}
