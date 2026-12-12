using System;

namespace Extinction.World
{
    /// <summary>
    /// Processes registered items from newest to oldest and centralizes
    /// expiration, update, and removal ordering.
    /// The owner remains responsible for item-specific cleanup and behavior.
    /// </summary>
    public sealed class ActiveEventLifecycle<T>
    {
        private readonly ActiveEventRegistry<T> _items;

        public ActiveEventLifecycle(ActiveEventRegistry<T> items)
        {
            _items = items ?? throw new ArgumentNullException(nameof(items));
        }

        /// <summary>Removes expired items in reverse order after owner cleanup.</summary>
        public void RemoveExpired(Func<T, bool> isExpired, Action<T> cleanup)
        {
            if (isExpired == null) throw new ArgumentNullException(nameof(isExpired));
            if (cleanup == null) throw new ArgumentNullException(nameof(cleanup));

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                T item = _items[i];
                if (!isExpired(item)) continue;

                cleanup(item);
                _items.RemoveAt(i);
            }
        }

        /// <summary>Cleans and removes every registered item in reverse order.</summary>
        public void Clear(Action<T> cleanup)
        {
            if (cleanup == null) throw new ArgumentNullException(nameof(cleanup));

            for (int i = _items.Count - 1; i >= 0; i--)
                cleanup(_items[i]);

            _items.Clear();
        }

        /// <summary>
        /// Processes items in reverse order. An expired item can be retained
        /// by the owner (for example, while an event performs a final phase).
        /// </summary>
        public void Process(
            Func<T, bool> isExpired,
            Func<T, bool> retainExpired,
            Action<T> onExpired,
            Func<T, bool> update,
            Action<Exception> onUpdateError)
        {
            if (isExpired == null) throw new ArgumentNullException(nameof(isExpired));
            if (retainExpired == null) throw new ArgumentNullException(nameof(retainExpired));
            if (onExpired == null) throw new ArgumentNullException(nameof(onExpired));
            if (update == null) throw new ArgumentNullException(nameof(update));
            if (onUpdateError == null) throw new ArgumentNullException(nameof(onUpdateError));

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                T item = _items[i];
                if (isExpired(item))
                {
                    if (retainExpired(item)) continue;

                    onExpired(item);
                    _items.RemoveAt(i);
                    continue;
                }

                try
                {
                    if (update(item)) _items.RemoveAt(i);
                }
                catch (Exception ex)
                {
                    onUpdateError(ex);
                }
            }
        }
    }
}
