using System;
using System.Collections.Generic;

namespace Extinction.Core
{
    /// <summary>
    /// A minimal, dependency-light service locator. Systems register an
    /// interface-to-instance mapping and resolve dependencies without tight
    /// coupling. Kept intentionally small to avoid unnecessary abstraction.
    /// </summary>
    public sealed class ServiceContainer
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        /// <summary>Registers an instance against its interface type.</summary>
        public void Register<TInterface>(TInterface instance) where TInterface : class
        {
            _services[typeof(TInterface)] = instance;
        }

        /// <summary>Registers an instance against an explicit type.</summary>
        public void Register(Type type, object instance)
        {
            _services[type] = instance;
        }

        /// <summary>Resolves a registered service; returns null when not registered.</summary>
        public TInterface Resolve<TInterface>() where TInterface : class
        {
            return _services.TryGetValue(typeof(TInterface), out var instance)
                ? instance as TInterface
                : null;
        }

        /// <summary>Returns true when a service of the given type is registered.</summary>
        public bool IsRegistered<TInterface>() where TInterface : class
        {
            return _services.ContainsKey(typeof(TInterface));
        }

        /// <summary>Removes a registered service.</summary>
        public bool Unregister<TInterface>() where TInterface : class
        {
            return _services.Remove(typeof(TInterface));
        }

        /// <summary>Clears all registered services.</summary>
        public void Clear()
        {
            _services.Clear();
        }
    }
}
