using System.ComponentModel.DataAnnotations;
using InsuranceApp.Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace InsuranceApp.Infrastructure.Security;

public sealed class LoginProtectionOptions
{
    public const string SectionName = "Security:LoginProtection";

    [Range(1, 100)] public int MaxFailedAttempts { get; set; } = 5;
    [Range(1, 86400)] public int WindowSeconds { get; set; } = 900;
}

/// <summary>
/// Failed-login counter in process memory. Good for one API instance.
/// With several instances, move the counter to a shared store such as Redis.
/// </summary>
public sealed class MemoryLoginAttemptTracker(IMemoryCache cache, IOptions<LoginProtectionOptions> options)
    : ILoginAttemptTracker
{
    public bool IsLockedOut(string clientKey) =>
        cache.TryGetValue(Key(clientKey), out Counter? counter) &&
        counter!.Count >= options.Value.MaxFailedAttempts;

    public void RecordFailure(string clientKey)
    {
        var counter = cache.GetOrCreate(Key(clientKey), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(options.Value.WindowSeconds);
            return new Counter();
        })!;
        Interlocked.Increment(ref counter.Count);
    }

    public void Reset(string clientKey) => cache.Remove(Key(clientKey));

    private static string Key(string clientKey) => $"login-failures:{clientKey}";

    private sealed class Counter
    {
        public int Count;
    }
}
