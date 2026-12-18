using System.Collections.Concurrent;
using HwoodiwissReverseProxy.Features.BotDefence.Detection;

namespace HwoodiwissReverseProxy.Features.BotDefence.Tracking;

/// <summary>Bounded, expiring per-client strike counter.</summary>
internal sealed class StrikeStore(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private long _lastSweep;

    public int Count => _entries.Count;

    /// <summary>
    /// Records a strike and returns the count within the current window. When the store is full and
    /// nothing has expired, returns <see cref="int.MaxValue"/> so hostile requests fail closed.
    /// </summary>
    public int Record(string key, StrikeSettings settings, int maxTracked)
    {
        var now = timeProvider.GetUtcNow().UtcTicks;

        if (!_entries.TryGetValue(key, out var entry))
        {
            if (_entries.Count >= maxTracked)
            {
                Sweep(now);
                if (_entries.Count >= maxTracked)
                {
                    return int.MaxValue;
                }
            }

            entry = _entries.GetOrAdd(key, static _ => new Entry());
        }

        lock (entry)
        {
            if (entry.Count == 0 || now - entry.WindowStart > settings.Window.Ticks)
            {
                entry.WindowStart = now;
                entry.Count = 0;
            }

            entry.Count++;

            if (settings.CoolDown > TimeSpan.Zero && entry.Count >= settings.Threshold)
            {
                entry.FlaggedUntil = now + settings.CoolDown.Ticks;
            }

            entry.ExpiresAt = Math.Max(now + settings.Window.Ticks, entry.FlaggedUntil);
            return entry.Count;
        }
    }

    public bool IsFlagged(string key)
    {
        if (!_entries.TryGetValue(key, out var entry))
        {
            return false;
        }

        var now = timeProvider.GetUtcNow().UtcTicks;
        lock (entry)
        {
            return entry.FlaggedUntil > now;
        }
    }

    private void Sweep(long now)
    {
        var last = Interlocked.Read(ref _lastSweep);
        if (now - last < TimeSpan.TicksPerSecond || Interlocked.CompareExchange(ref _lastSweep, now, last) != last)
        {
            return;
        }

        foreach (var (key, entry) in _entries)
        {
            bool expired;
            lock (entry)
            {
                expired = entry.ExpiresAt < now;
            }

            if (expired)
            {
                _entries.TryRemove(key, out _);
            }
        }
    }

    private sealed class Entry
    {
        public long WindowStart;
        public int Count;
        public long FlaggedUntil;
        public long ExpiresAt;
    }
}
