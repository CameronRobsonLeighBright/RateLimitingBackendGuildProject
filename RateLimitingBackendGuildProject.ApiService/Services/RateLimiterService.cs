using System.Collections.Concurrent;
using RateLimitingBackendGuildProject.ApiService.Config;

namespace RateLimitingBackendGuildProject.ApiService.Services;

public class RateLimiterService
{
    private readonly ConcurrentDictionary<string, TokenBucket> _clientBuckets = new();
    private readonly TimeSpan _timeWindow;

    public RateLimiterService(TimeSpan? timeWindow = null)
    {
        _timeWindow = timeWindow ?? TimeSpan.FromMinutes(1);
    }

    public bool IsAllowed(string clientId, SubscriptionTier tier)
    {
        var limit = GetLimitForTier(tier);
        var refillRate = limit / _timeWindow.TotalSeconds;
        var bucket = _clientBuckets.GetOrAdd(clientId, _ => new TokenBucket(limit, refillRate));
        return bucket.TryConsume();
    }

    public RateLimitInfo GetRateLimitInfo(string clientId, SubscriptionTier tier)
    {
        var limit = GetLimitForTier(tier);
        var refillRate = limit / _timeWindow.TotalSeconds;
        var bucket = _clientBuckets.GetOrAdd(clientId, _ => new TokenBucket(limit, refillRate));
        return bucket.GetInfo(limit, refillRate);
    }

    private static int GetLimitForTier(SubscriptionTier tier)
    
    {
        return tier switch
        {
            SubscriptionTier.Premium => 1000,
            SubscriptionTier.Free => 100,
            _ => 100
        };
    }

    private class TokenBucket
    {
        private double _tokens;
        private DateTime _lastRefill;
        private readonly double _capacity;
        private readonly double _refillRate;
        private readonly object _lock = new();

        public TokenBucket(double capacity, double refillRate)
        {
            _capacity = capacity;
            _refillRate = refillRate;
            _tokens = capacity; // Start with full bucket
            _lastRefill = DateTime.UtcNow;
        }

        public bool TryConsume()
        {
            lock (_lock)
            {
                Refill();

                // Try to consume 1 token
                if (_tokens >= 1.0)
                {
                    _tokens -= 1.0;
                    return true;
                }

                return false; // Not enough tokens
            }
        }

        public RateLimitInfo GetInfo(int capacity, double refillRate)
        {
            lock (_lock)
            {
                Refill();

                var remaining = (int)Math.Floor(_tokens);
                var secondsUntilFull = _tokens >= capacity 
                    ? 0 
                    : (int)Math.Ceiling((capacity - _tokens) / refillRate);

                return new RateLimitInfo
                {
                    Limit = capacity,
                    Remaining = remaining,
                    ResetAt = DateTime.UtcNow.AddSeconds(secondsUntilFull)
                };
            }
        }

        private void Refill()
        {
            var now = DateTime.UtcNow;
            var elapsed = (now - _lastRefill).TotalSeconds;

            if (elapsed > 0)
            {
                var tokensToAdd = elapsed * _refillRate;
                _tokens = Math.Min(_capacity, _tokens + tokensToAdd);
                _lastRefill = now;
            }
        }
    }
}

public record RateLimitInfo
{
    public int Limit { get; init; }
    public int Remaining { get; init; }
    public DateTime ResetAt { get; init; }
}
