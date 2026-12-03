using System.Collections.Generic;

namespace DestroyAMountain.Streamer
{
    /// <summary>
    /// Bounded, thread-safe hand-off between the network thread (producers) and the game loop (single consumer).
    /// When full, new events are dropped and counted instead of growing memory without limit.
    /// </summary>
    public sealed class StreamerEventQueue
    {
        private readonly Queue<StreamerEvent> _queue = new Queue<StreamerEvent>();
        private readonly object _lock = new object();

        public int Capacity { get; }
        public long Accepted { get; private set; }
        public long Dropped { get; private set; }

        public StreamerEventQueue(int capacity = 10_000) { Capacity = capacity; }

        public int Count
        {
            get { lock (_lock) return _queue.Count; }
        }

        public bool TryEnqueue(StreamerEvent e)
        {
            if (e == null) return false;
            lock (_lock)
            {
                if (_queue.Count >= Capacity)
                {
                    Dropped++;
                    return false;
                }
                _queue.Enqueue(e);
                Accepted++;
                return true;
            }
        }

        /// <summary>Moves up to <paramref name="max"/> events into <paramref name="into"/>. Returns how many.</summary>
        public int Drain(List<StreamerEvent> into, int max)
        {
            lock (_lock)
            {
                int n = 0;
                while (n < max && _queue.Count > 0)
                {
                    into.Add(_queue.Dequeue());
                    n++;
                }
                return n;
            }
        }

        /// <summary>Emergency: discards everything waiting. Returns how many were discarded.</summary>
        public int Clear()
        {
            lock (_lock)
            {
                int n = _queue.Count;
                _queue.Clear();
                return n;
            }
        }
    }
}
