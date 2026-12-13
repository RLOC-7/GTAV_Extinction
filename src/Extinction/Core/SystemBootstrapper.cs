using System;
using System.Collections.Generic;

namespace Extinction.Core
{
    /// <summary>
    /// Declares one game system for the boot sequence: how to build it,
    /// which service types to expose it as, and optional post-registration
    /// wiring (e.g. event subscriptions between systems).
    /// </summary>
    public sealed class SystemDescriptor
    {
        public SystemDescriptor(
            string name,
            Func<GameContext, IGameSystem> factory,
            Type[] services = null,
            Action<GameContext, IGameSystem> wire = null)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Descriptor needs a name.", nameof(name));
            }

            Name = name;
            Factory = factory ?? throw new ArgumentNullException(nameof(factory));
            Services = services ?? new Type[0];
            Wire = wire;
        }

        /// <summary>Unique name, used for duplicate detection and diagnostics.</summary>
        public string Name { get; }

        /// <summary>Builds the system instance. Runs inside <see cref="GameContext"/> scope.</summary>
        public Func<GameContext, IGameSystem> Factory { get; }

        /// <summary>Service types the instance is registered as (may be empty).</summary>
        public Type[] Services { get; }

        /// <summary>Optional wiring executed after registration (in order).</summary>
        public Action<GameContext, IGameSystem> Wire { get; }
    }

    /// <summary>
    /// Runs the declared boot sequence: builds each system in order, registers
    /// it on the context, exposes it under its service types, then runs its
    /// wiring step. Has no GTA types; the caller (entry point) supplies the
    /// factories. A factory failure propagates, matching the previous
    /// fail-fast boot behavior.
    /// </summary>
    public sealed class SystemBootstrapper
    {
        private readonly List<SystemDescriptor> _descriptors;

        public SystemBootstrapper(IEnumerable<SystemDescriptor> descriptors)
        {
            if (descriptors == null)
            {
                throw new ArgumentNullException(nameof(descriptors));
            }

            _descriptors = new List<SystemDescriptor>(descriptors);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var descriptor in _descriptors)
            {
                if (descriptor == null)
                {
                    throw new ArgumentException("Descriptor list contains a null entry.", nameof(descriptors));
                }

                if (!seen.Add(descriptor.Name))
                {
                    throw new ArgumentException(
                        "Duplicate system descriptor: " + descriptor.Name, nameof(descriptors));
                }
            }
        }

        /// <summary>Declared boot order (registration = init order; shutdown is its reverse).</summary>
        public IReadOnlyList<string> Names
        {
            get
            {
                var names = new List<string>(_descriptors.Count);
                foreach (var descriptor in _descriptors)
                {
                    names.Add(descriptor.Name);
                }

                return names;
            }
        }

        /// <summary>Executes the boot sequence against the context.</summary>
        public IReadOnlyList<IGameSystem> Run(GameContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var instances = new List<IGameSystem>(_descriptors.Count);
            foreach (var descriptor in _descriptors)
            {
                var system = descriptor.Factory(context);
                if (system == null)
                {
                    throw new InvalidOperationException(
                        "Factory for '" + descriptor.Name + "' returned null.");
                }

                context.RegisterSystem(system);

                foreach (var service in descriptor.Services)
                {
                    context.Services.Register(service, system);
                }

                if (descriptor.Wire != null)
                {
                    descriptor.Wire(context, system);
                }

                instances.Add(system);
            }

            return instances;
        }
    }
}
