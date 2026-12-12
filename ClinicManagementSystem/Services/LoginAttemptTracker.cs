using Microsoft.Extensions.Caching.Memory;

namespace ClinicManagementSystem.Services;

public interface ILoginAttemptTracker
{
    /// <summary>Counts one failed sign-in and returns true when the lockout warning should be shown.</summary>
    bool RecordFailure(string email);

    /// <summary>Forgets the failed attempts after a successful sign-in.</summary>
    void Reset(string email);
}

/// <summary>
/// Decides when the sign-in page warns about the lockout. It counts failures per TYPED e-mail, whether or
/// not an account exists: using Identity's own counter would show the warning for real accounts only and
/// so reveal which e-mails are registered. This is only for the message – the actual lockout (5 wrong
/// passwords, 10 minutes) is still done by Identity. Kept in memory, so a restart clears it.
/// </summary>
public sealed class LoginAttemptTracker : ILoginAttemptTracker, IDisposable
{
    private const int WarnFrom = 4;
    private const int LockoutAt = 5; // same as Lockout.MaxFailedAccessAttempts in Program.cs
    private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    // Size limit: made-up e-mails cannot fill the server's memory.
    private readonly MemoryCache _attempts = new(new MemoryCacheOptions { SizeLimit = 10_000 });
    private readonly object _lock = new();

    public bool RecordFailure(string email)
    {
        var key = Key(email);
        lock (_lock)
        {
            var count = _attempts.Get<int>(key) + 1;
            // Past the 5th failure the entry is left alone, so it ends together with the 10-minute lockout.
            if (count <= LockoutAt)
                _attempts.Set(key, count, new MemoryCacheEntryOptions
                {
                    Size = 1,
                    AbsoluteExpirationRelativeToNow = count == LockoutAt ? LockoutTime : KeepFor
                });
            return count >= WarnFrom;
        }
    }

    public void Reset(string email)
    {
        lock (_lock) _attempts.Remove(Key(email));
    }

    public void Dispose() => _attempts.Dispose();

    private static string Key(string email) => email.Trim().ToUpperInvariant();
}
