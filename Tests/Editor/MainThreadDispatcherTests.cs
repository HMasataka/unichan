using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unichan.Editor.Server;

namespace Unichan.Editor.Tests
{
    [TestFixture]
    internal sealed class MainThreadDispatcherTests
    {
        private MainThreadDispatcher _dispatcher;

        [SetUp]
        public void SetUp()
        {
            _dispatcher = new MainThreadDispatcher();
        }

        [TearDown]
        public void TearDown()
        {
            _dispatcher.Dispose();
        }

        // -----------------------------------------------------------------------
        // EnqueueAsync (Func<T>): basic execution
        // -----------------------------------------------------------------------

        [Test]
        public void EnqueueAsync_SyncAction_EnqueuesAndProcessQueueExecutesAction()
        {
            bool executed = false;
            _dispatcher.EnqueueAsync(() =>
            {
                executed = true;
                return 42;
            }, CancellationToken.None);

            _dispatcher.ProcessQueue();

            Assert.IsTrue(executed);
        }

        [Test]
        public void EnqueueAsync_SyncAction_ReturnsResultViaTask()
        {
            var task = _dispatcher.EnqueueAsync(() => 42, CancellationToken.None);

            _dispatcher.ProcessQueue();

            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual(42, task.Result);
        }

        [Test]
        public void EnqueueAsync_SyncAction_ExceptionIsPropagatedToTask()
        {
            var task = _dispatcher.EnqueueAsync<int>(() => throw new InvalidOperationException("test error"),
                CancellationToken.None);

            _dispatcher.ProcessQueue();

            Assert.IsTrue(task.IsFaulted);
            Assert.IsInstanceOf<InvalidOperationException>(task.Exception.InnerException);
        }

        // -----------------------------------------------------------------------
        // EnqueueAsync (Func<Task<T>>): async action execution
        // -----------------------------------------------------------------------

        [Test]
        public void EnqueueAsync_AsyncAction_EnqueuesAndProcessQueueStartsAction()
        {
            bool started = false;
            _dispatcher.EnqueueAsync(() =>
            {
                started = true;
                return Task.FromResult(99);
            }, CancellationToken.None);

            _dispatcher.ProcessQueue();

            Assert.IsTrue(started);
        }

        [Test]
        public void EnqueueAsync_AsyncAction_ReturnsUnwrappedResult()
        {
            var task = _dispatcher.EnqueueAsync(() => Task.FromResult("hello"), CancellationToken.None);

            _dispatcher.ProcessQueue();

            // Allow ContinueWith to propagate
            task.Wait(1000);

            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual("hello", task.Result);
        }

        // -----------------------------------------------------------------------
        // CancelAllPending
        // -----------------------------------------------------------------------

        [Test]
        public void CancelAllPending_CancelsEnqueuedItems()
        {
            var task = _dispatcher.EnqueueAsync(() => 42, CancellationToken.None);

            _dispatcher.CancelAllPending();

            Assert.IsTrue(task.IsCanceled);
        }

        [Test]
        public void CancelAllPending_MultipleItems_AllAreCanceled()
        {
            var task1 = _dispatcher.EnqueueAsync(() => 1, CancellationToken.None);
            var task2 = _dispatcher.EnqueueAsync(() => 2, CancellationToken.None);
            var task3 = _dispatcher.EnqueueAsync(() => 3, CancellationToken.None);

            _dispatcher.CancelAllPending();

            Assert.IsTrue(task1.IsCanceled);
            Assert.IsTrue(task2.IsCanceled);
            Assert.IsTrue(task3.IsCanceled);
        }

        // -----------------------------------------------------------------------
        // Queue overflow
        // -----------------------------------------------------------------------

        [Test]
        public void EnqueueAsync_Over500Items_ThrowsInvalidOperationException()
        {
            // Fill the queue to 500
            for (int i = 0; i < 500; i++)
            {
                _dispatcher.EnqueueAsync(() => 0, CancellationToken.None);
            }

            // The 501st should throw
            Assert.Throws<InvalidOperationException>(() =>
            {
                _dispatcher.EnqueueAsync(() => 0, CancellationToken.None);
            });
        }

        // -----------------------------------------------------------------------
        // Dispose
        // -----------------------------------------------------------------------

        [Test]
        public void Dispose_ThrowsObjectDisposedExceptionOnSubsequentEnqueue()
        {
            _dispatcher.Dispose();

            Assert.Throws<ObjectDisposedException>(() =>
            {
                _dispatcher.EnqueueAsync(() => 0, CancellationToken.None);
            });
        }

        [Test]
        public void Dispose_CancelsPendingItems()
        {
            var task = _dispatcher.EnqueueAsync(() => 42, CancellationToken.None);

            _dispatcher.Dispose();

            Assert.IsTrue(task.IsCanceled);
        }

        // -----------------------------------------------------------------------
        // ProcessQueue: multiple items
        // -----------------------------------------------------------------------

        [Test]
        public void ProcessQueue_ExecutesMultipleItems()
        {
            int sum = 0;
            _dispatcher.EnqueueAsync(() => { sum += 1; return 0; }, CancellationToken.None);
            _dispatcher.EnqueueAsync(() => { sum += 2; return 0; }, CancellationToken.None);
            _dispatcher.EnqueueAsync(() => { sum += 3; return 0; }, CancellationToken.None);

            _dispatcher.ProcessQueue();

            Assert.AreEqual(6, sum);
        }

        // -----------------------------------------------------------------------
        // Cancellation via CancellationToken
        // -----------------------------------------------------------------------

        [Test]
        public void EnqueueAsync_CancellationTokenCanceled_TaskIsCanceled()
        {
            using (var cts = new CancellationTokenSource())
            {
                var task = _dispatcher.EnqueueAsync(() => 42, cts.Token);

                cts.Cancel();

                // Allow the cancellation callback to fire
                try { task.Wait(1000); } catch { }

                Assert.IsTrue(task.IsCanceled);
            }
        }
    }
}
