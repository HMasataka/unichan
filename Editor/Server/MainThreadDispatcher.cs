using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Unichan.Editor.Server
{
    /// <summary>
    /// Dispatches work from background threads to Unity's main thread via EditorApplication.update.
    /// Uses a ConcurrentQueue and Stopwatch-based frame budget (16ms) to avoid stalling the editor.
    /// </summary>
    internal sealed class MainThreadDispatcher : IDisposable
    {
        private abstract class QueueItem
        {
            public abstract void Execute();
            public abstract void Cancel();
        }

        private sealed class QueueItem<T> : QueueItem
        {
            private readonly Func<T> _action;
            private readonly TaskCompletionSource<T> _tcs;

            public QueueItem(Func<T> action, TaskCompletionSource<T> tcs)
            {
                _action = action;
                _tcs = tcs;
            }

            public override void Execute()
            {
                try
                {
                    var result = _action();
                    _tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    _tcs.TrySetException(ex);
                }
            }

            public override void Cancel()
            {
                _tcs.TrySetCanceled();
            }
        }

        private sealed class AsyncQueueItem<T> : QueueItem
        {
            private readonly Func<Task<T>> _asyncAction;
            private readonly TaskCompletionSource<T> _tcs;

            public AsyncQueueItem(Func<Task<T>> asyncAction, TaskCompletionSource<T> tcs)
            {
                _asyncAction = asyncAction;
                _tcs = tcs;
            }

            public override void Execute()
            {
                try
                {
                    var task = _asyncAction();
                    task.ContinueWith(t =>
                    {
                        if (t.IsFaulted)
                        {
                            _tcs.TrySetException(t.Exception.InnerExceptions);
                        }
                        else if (t.IsCanceled)
                        {
                            _tcs.TrySetCanceled();
                        }
                        else
                        {
                            _tcs.TrySetResult(t.Result);
                        }
                    }, TaskScheduler.Default);
                }
                catch (Exception ex)
                {
                    _tcs.TrySetException(ex);
                }
            }

            public override void Cancel()
            {
                _tcs.TrySetCanceled();
            }
        }

        private readonly ConcurrentQueue<QueueItem> _queue = new ConcurrentQueue<QueueItem>();
        private volatile int _queueLength;
        private bool _disposed;

        private const int WarnQueueLength = 100;
        private const int MaxQueueLength = 500;
        private const long FrameBudgetMs = 16;

        /// <summary>
        /// Enqueue a synchronous action to be executed on the main thread.
        /// Returns the result via Task.
        /// </summary>
        public Task<T> EnqueueAsync<T>(Func<T> action, CancellationToken cancellationToken, int timeoutMs = 10000)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MainThreadDispatcher));
            }

            var currentLength = Interlocked.Increment(ref _queueLength);

            if (currentLength > MaxQueueLength)
            {
                Interlocked.Decrement(ref _queueLength);
                throw new InvalidOperationException("Server overloaded");
            }

            if (currentLength > WarnQueueLength)
            {
                Debug.LogWarning($"[unichan] MainThreadDispatcher queue length: {currentLength}");
            }

            var tcs = new TaskCompletionSource<T>();

            var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(timeoutMs);

            var registration = linkedCts.Token.Register(() =>
            {
                if (tcs.TrySetCanceled())
                {
                    Interlocked.Decrement(ref _queueLength);
                }
            });

            // Dispose the linked CTS and registration when the task completes
            tcs.Task.ContinueWith(_ =>
            {
                registration.Dispose();
                linkedCts.Dispose();
            }, TaskScheduler.Default);

            var item = new QueueItem<T>(action, tcs);
            _queue.Enqueue(item);

            return tcs.Task;
        }

        /// <summary>
        /// Enqueue an async action to be started on the main thread.
        /// The async action is initiated on the main thread; its awaited result is forwarded.
        /// This overload avoids double-Task wrapping when the action returns Task&lt;T&gt;.
        /// </summary>
        public Task<T> EnqueueAsync<T>(Func<Task<T>> asyncAction, CancellationToken cancellationToken, int timeoutMs = 10000)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(MainThreadDispatcher));
            }

            var currentLength = Interlocked.Increment(ref _queueLength);

            if (currentLength > MaxQueueLength)
            {
                Interlocked.Decrement(ref _queueLength);
                throw new InvalidOperationException("Server overloaded");
            }

            if (currentLength > WarnQueueLength)
            {
                Debug.LogWarning($"[unichan] MainThreadDispatcher queue length: {currentLength}");
            }

            var tcs = new TaskCompletionSource<T>();

            var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(timeoutMs);

            var registration = linkedCts.Token.Register(() =>
            {
                if (tcs.TrySetCanceled())
                {
                    Interlocked.Decrement(ref _queueLength);
                }
            });

            // Dispose the linked CTS and registration when the task completes
            tcs.Task.ContinueWith(_ =>
            {
                registration.Dispose();
                linkedCts.Dispose();
            }, TaskScheduler.Default);

            var item = new AsyncQueueItem<T>(asyncAction, tcs);
            _queue.Enqueue(item);

            return tcs.Task;
        }

        /// <summary>
        /// Processes queued items within a 16ms frame budget.
        /// Called from EditorApplication.update on the main thread.
        /// </summary>
        public void ProcessQueue()
        {
            var sw = Stopwatch.StartNew();

            while (sw.ElapsedMilliseconds < FrameBudgetMs && _queue.TryDequeue(out var item))
            {
                Interlocked.Decrement(ref _queueLength);
                item.Execute();
            }
        }

        /// <summary>
        /// Cancels all pending items in the queue. Used during domain reload.
        /// </summary>
        public void CancelAllPending()
        {
            while (_queue.TryDequeue(out var item))
            {
                Interlocked.Decrement(ref _queueLength);
                item.Cancel();
            }
        }

        /// <summary>
        /// Starts processing by subscribing to EditorApplication.update.
        /// </summary>
        public void Start()
        {
            EditorApplication.update += ProcessQueue;
        }

        /// <summary>
        /// Stops processing, cancels pending items, and unsubscribes from EditorApplication.update.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            EditorApplication.update -= ProcessQueue;
            CancelAllPending();
        }
    }
}
