namespace HwoodiwissReverseProxy.Features.BotDefence.Tracking;

/// <summary>Caps concurrent held connections, globally and per client.</summary>
internal sealed class TarpitLimiter
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, int> _perClient = new(StringComparer.Ordinal);
    private int _total;

    public int Active
    {
        get
        {
            lock (_lock)
            {
                return _total;
            }
        }
    }

    public bool TryAcquire(string clientKey, LimitsOptions limits, out Lease lease)
    {
        lock (_lock)
        {
            _perClient.TryGetValue(clientKey, out var clientCount);
            if (_total >= limits.MaxConcurrentTarpits || clientCount >= limits.MaxTarpitsPerClient)
            {
                lease = default;
                return false;
            }

            _total++;
            _perClient[clientKey] = clientCount + 1;
        }

        lease = new Lease(this, clientKey);
        return true;
    }

    private void Release(string clientKey)
    {
        lock (_lock)
        {
            _total--;
            if (_perClient.TryGetValue(clientKey, out var count))
            {
                if (count <= 1)
                {
                    _perClient.Remove(clientKey);
                }
                else
                {
                    _perClient[clientKey] = count - 1;
                }
            }
        }
    }

    public readonly struct Lease(TarpitLimiter limiter, string clientKey) : IDisposable
    {
        public void Dispose() => limiter?.Release(clientKey);
    }
}
