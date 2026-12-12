using System.Collections;
using System.Collections.Generic;

namespace Extinction.World
{
    /// <summary>
    /// Ordered registry for currently active world events.
    /// Keeps collection operations in one place without owning event
    /// lifetimes or GTA entity cleanup.
    /// </summary>
    public sealed class ActiveEventRegistry<T> : IEnumerable<T>
    {
        private readonly List<T> _items = new List<T>();

        public int Count => _items.Count;

        public T this[int index] => _items[index];

        public void Add(T item)
        {
            _items.Add(item);
        }

        public void RemoveAt(int index)
        {
            _items.RemoveAt(index);
        }

        public void Clear()
        {
            _items.Clear();
        }

        public IEnumerator<T> GetEnumerator()
        {
            return _items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
