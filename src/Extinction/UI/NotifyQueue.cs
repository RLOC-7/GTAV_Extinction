using System.Collections.Generic;

namespace Extinction.UI
{
    public sealed class NotifyItem
    {
        public NotifyItem(string text, long expireMs)
        {
            Text = text;
            ExpireMs = expireMs;
        }

        public string Text { get; }
        public long ExpireMs { get; }
    }

    public sealed class NotifyQueue
    {
        private readonly List<NotifyItem> _items = new List<NotifyItem>();
        private int _maxVisible = 5;

        public int MaxVisible
        {
            get => _maxVisible;
            set => _maxVisible = value < 1 ? 1 : (value > 10 ? 10 : value);
        }

        public int Count => _items.Count;

        public void Show(string text, long nowMs, long durationMs)
        {
            if (string.IsNullOrEmpty(text)) return;
            Prune(nowMs);
            _items.Add(new NotifyItem(text, nowMs + durationMs));
            while (_items.Count > _maxVisible) _items.RemoveAt(0);
        }

        public void Prune(long nowMs)
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (nowMs >= _items[i].ExpireMs) _items.RemoveAt(i);
            }
        }

        public IReadOnlyList<NotifyItem> Visible(long nowMs)
        {
            Prune(nowMs);
            return _items;
        }

        public void Clear()
        {
            _items.Clear();
        }
    }
}
