using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AdoDataService.Services;

/// <summary>Bound from the "CacheSettings" section of appsettings.json (configurable expiration).</summary>
public class CacheSettings
{
    public int ProductExpirationSeconds { get; set; } = 30;
    public int CatalogExpirationSeconds { get; set; } = 60;
    public int SalesSummaryExpirationSeconds { get; set; } = 120;
}

public interface IDataCache
{
    CacheSettings Settings { get; }

    /// <summary>Returns the cached value or loads it. 'hit' tells the caller which happened.</summary>
    Task<(T Value, bool Hit)> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory);

    /// <summary>Evicts every entry created through this cache (called after writes).</summary>
    void InvalidateAll();
}

public class DataCache : IDataCache
{
    private readonly IMemoryCache _cache;
    private CancellationTokenSource _resetToken = new();
    private readonly object _lock = new();

    // Per-key locks prevent a "cache stampede" (many concurrent DB hits for the same missing key).
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public CacheSettings Settings { get; }

    public DataCache(IMemoryCache cache, IOptions<CacheSettings> options)
    {
        _cache = cache;
        Settings = options.Value;
    }

    public async Task<(T Value, bool Hit)> GetOrCreateAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        if (_cache.TryGetValue(key, out T? cached) && cached is not null)
            return (cached, true);

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            // Double-check after acquiring the lock.
            if (_cache.TryGetValue(key, out cached) && cached is not null)
                return (cached, true);

            var value = await factory();

            var options = new MemoryCacheEntryOptions().SetAbsoluteExpiration(ttl);
            lock (_lock) options.AddExpirationToken(new Microsoft.Extensions.Primitives.CancellationChangeToken(_resetToken.Token));
            _cache.Set(key, value, options);

            return (value, false);
        }
        finally
        {
            gate.Release();
        }
    }

    public void InvalidateAll()
    {
        lock (_lock)
        {
            _resetToken.Cancel();
            _resetToken.Dispose();
            _resetToken = new CancellationTokenSource();
        }
    }
}
