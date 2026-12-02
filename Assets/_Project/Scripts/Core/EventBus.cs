using System;
using System.Collections.Generic;

namespace DestroyAMountain.Core
{
    /// <summary>
    /// Minimal typed publish/subscribe bus (Observer pattern) used to decouple systems
    /// (e.g. the HUD listens for <c>MountainChanged</c> without knowing who mined).
    /// Not thread-safe by design: publish from the main thread only.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _handlers.TryGetValue(typeof(T), out var existing);
            _handlers[typeof(T)] = Delegate.Combine(existing, handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            if (_handlers.TryGetValue(typeof(T), out var existing))
            {
                var remaining = Delegate.Remove(existing, handler);
                if (remaining == null) _handlers.Remove(typeof(T));
                else _handlers[typeof(T)] = remaining;
            }
        }

        public void Publish<T>(T evt)
        {
            if (_handlers.TryGetValue(typeof(T), out var d))
            {
                ((Action<T>)d).Invoke(evt);
            }
        }

        public void Clear() => _handlers.Clear();
    }
}
