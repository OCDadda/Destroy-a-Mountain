using System;
using System.Collections.Generic;

namespace DestroyAMountain.Core
{
    /// <summary>
    /// Explicit composition root container. Services are registered once by the bootstrapper
    /// and resolved by interface. This replaces a forest of singletons with one well-known registry
    /// whose lifetime is owned by the bootstrapper.
    /// </summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T instance) where T : class
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            _services[typeof(T)] = instance;
        }

        public T Get<T>() where T : class
        {
            if (_services.TryGetValue(typeof(T), out var s)) return (T)s;
            throw new InvalidOperationException("Service not registered: " + typeof(T).Name);
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var s))
            {
                service = (T)s;
                return true;
            }
            service = null;
            return false;
        }

        public void Clear() => _services.Clear();
    }
}
