using System;
using System.Collections.Generic;

namespace AxiomForce.Compat
{
    /// <summary>
    /// Engine-free stand-in for the original's message queue behind <c>CallDeferred</c>: calls run later, in the
    /// order they were queued, when <see cref="Flush"/> is called at the end of a frame.
    /// </summary>
    /// <remarks>
    /// Phase 5a port. The original's <c>MessageQueue::flush</c> also runs calls that are queued while it is
    /// flushing, in the same flush; <see cref="Flush"/> does the same. An exception in one call is
    /// reported to <see cref="OnError"/> and the remaining calls still run, as the original logs and continues.
    /// </remarks>
    public sealed class AxDeferredQueue
    {
        private readonly Queue<Action> _calls = new Queue<Action>();

        /// <summary>Receives an exception thrown by a deferred call. Default: rethrown after the flush.</summary>
        public Action<Exception>? OnError { get; set; }

        /// <summary>Number of calls waiting.</summary>
        public int Count => _calls.Count;

        /// <summary>Queues <paramref name="call"/> to run at the next <see cref="Flush"/>.</summary>
        public void Call(Action call)
        {
            if (call == null) throw new ArgumentNullException(nameof(call));
            _calls.Enqueue(call);
        }

        /// <summary>Runs every queued call, including ones queued during the flush.</summary>
        public void Flush()
        {
            Exception? first = null;
            while (_calls.Count > 0)
            {
                Action call = _calls.Dequeue();
                try { call(); }
                catch (Exception ex)
                {
                    if (OnError != null) OnError(ex);
                    else first ??= ex;
                }
            }
            if (first != null) throw first;
        }
    }
}
