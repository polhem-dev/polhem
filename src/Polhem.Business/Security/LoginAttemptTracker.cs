using System.Collections.Concurrent;
using System.Globalization;
using Polhem.Definition.Security;

namespace Polhem.Business.Security
{
    /// <summary>
    /// In-memory login attempt tracker that enforces account lockout after consecutive failed attempts.
    /// </summary>
    /// <remarks>
    /// Default policy: locks the account for <see cref="LockoutDuration"/> after
    /// <see cref="MaxFailedAttempts"/> failures inside <see cref="LockoutDuration"/>.
    /// <para>
    /// WARNING: The key is whatever company and user id the caller supplied, and <c>System.Login</c> is
    /// anonymous — so every entry in this map is attacker-chosen. Two properties follow from that
    /// and must survive any rewrite:
    /// </para>
    /// <para>
    /// <b>Entries expire on their own.</b> Removal cannot depend on a later call naming the same
    /// user, because an attacker never repeats a user id. Before this was bounded, an entry below
    /// the lockout threshold had no expiry at all and nothing ever removed it: a stream of random
    /// user ids against the anonymous login endpoint grew the map without limit.
    /// </para>
    /// <para>
    /// <b>The failure count is windowed.</b> A count that only ever increased would eventually lock
    /// out a legitimate user for typos spread across months.
    /// </para>
    /// <para>
    /// <b>A full map evicts, it does not refuse.</b> When <see cref="MaxTrackedAccounts"/> is reached,
    /// a new account takes the place of the entry whose window opened longest ago, and locked
    /// entries go only when every entry is locked. Refusing new accounts instead meant that one
    /// burst of random user ids switched lockout off for every account not already tracked. Eviction
    /// is not free of that lever either, but pushing out one chosen account now costs a full map's
    /// worth of fresh failed sign-ins, each paying the full password hashing cost.
    /// </para>
    /// <para>
    /// <b>Attempts under way count too.</b> <see cref="TryBeginAttempt"/> refuses once the failures and the attempts
    /// still being verified reach <see cref="MaxFailedAttempts"/>, so requests sent at the same time cannot try more
    /// passwords than that. Only recorded failures start a lockout. The attempts under way are kept apart from the
    /// failures, where neither eviction nor <see cref="Reset"/> can drop them, and are bounded by the requests in flight.
    /// </para>
    /// <para>
    /// The state is per process: with several nodes, each one keeps its own count.
    /// </para>
    /// </remarks>
    public sealed class LoginAttemptTracker : ILoginAttemptTracker
    {
        /// <summary>
        /// Default maximum number of consecutive failed attempts before lockout.
        /// </summary>
        public static readonly int DefaultMaxFailedAttempts = 5;

        /// <summary>
        /// Default lockout duration in minutes.
        /// </summary>
        public static readonly int DefaultLockoutMinutes = 15;

        /// <summary>
        /// Default upper bound on the number of accounts tracked at once.
        /// </summary>
        /// <remarks>
        /// Well above any real concurrent-login population, and low enough that the map cannot
        /// become a memory-exhaustion lever for an unauthenticated caller.
        /// </remarks>
        public static readonly int DefaultMaxTrackedAccounts = 10_000;

        private readonly ConcurrentDictionary<string, AttemptInfo> _attempts
            = new ConcurrentDictionary<string, AttemptInfo>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, int> _underWay = new(StringComparer.OrdinalIgnoreCase);
        private readonly Lock _underWayLock = new();

        private readonly TimeProvider _timeProvider;
        private readonly Lock _sweepLock = new();
        private DateTime _nextSweepUtc = DateTime.MinValue;

        /// <summary>
        /// Gets the maximum number of consecutive failed attempts before lockout.
        /// </summary>
        public int MaxFailedAttempts { get; }

        /// <summary>
        /// Gets the lockout duration. It is also the counting window and the lifetime of an entry
        /// that has not reached the threshold.
        /// </summary>
        public TimeSpan LockoutDuration { get; }

        /// <summary>
        /// Gets the upper bound on the number of accounts tracked at once.
        /// </summary>
        public int MaxTrackedAccounts { get; init; } = DefaultMaxTrackedAccounts;

        /// <summary>
        /// Initializes a new instance of the <see cref="LoginAttemptTracker"/> class with default policy.
        /// </summary>
        public LoginAttemptTracker()
            : this(DefaultMaxFailedAttempts, TimeSpan.FromMinutes(DefaultLockoutMinutes))
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LoginAttemptTracker"/> class with the specified policy.
        /// </summary>
        /// <param name="maxFailedAttempts">The maximum number of consecutive failed attempts before lockout.</param>
        /// <param name="lockoutDuration">The duration of the lockout period.</param>
        public LoginAttemptTracker(int maxFailedAttempts, TimeSpan lockoutDuration)
            : this(maxFailedAttempts, lockoutDuration, TimeProvider.System)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="LoginAttemptTracker"/> class with the specified
        /// policy and time source.
        /// </summary>
        /// <param name="maxFailedAttempts">The maximum number of consecutive failed attempts before lockout.</param>
        /// <param name="lockoutDuration">The duration of the lockout period.</param>
        /// <param name="timeProvider">
        /// The time source used to evaluate lockout expiry. Inject a fake provider in tests so lockout
        /// windows advance by logical time instead of the wall clock.
        /// </param>
        public LoginAttemptTracker(int maxFailedAttempts, TimeSpan lockoutDuration, TimeProvider timeProvider)
        {
            if (maxFailedAttempts <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxFailedAttempts), "Must be greater than zero.");
            if (lockoutDuration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(lockoutDuration), "Must be greater than zero.");
            ArgumentNullException.ThrowIfNull(timeProvider);

            MaxFailedAttempts = maxFailedAttempts;
            LockoutDuration = lockoutDuration;
            _timeProvider = timeProvider;
        }

        /// <inheritdoc />
        public bool IsLockedOut(string companyId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return false;

            string key = Key(companyId, userId);
            if (!_attempts.TryGetValue(key, out var info))
                return false;

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            if (info.ExpiresUtc <= now)
            {
                _attempts.TryRemove(new KeyValuePair<string, AttemptInfo>(key, info));
                return false;
            }

            return info.LockedUntilUtc.HasValue && info.LockedUntilUtc.Value > now;
        }

        /// <inheritdoc />
        public bool TryBeginAttempt(string companyId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return true;

            string key = Key(companyId, userId);
            // A failure is recorded before its attempt ends, and ending takes this lock too, so an attempt that failed is
            // seen here as under way, as a failure, or briefly as both, but never as neither.
            lock (_underWayLock)
            {
                if (IsLockedOut(companyId, userId))
                    return false;

                int underWay = _underWay.GetValueOrDefault(key);
                int failed = _attempts.TryGetValue(key, out var info) ? info.FailedCount : 0;
                if (failed + underWay >= MaxFailedAttempts)
                    return false;

                _underWay[key] = underWay + 1;
                return true;
            }
        }

        /// <inheritdoc />
        public void EndAttempt(string companyId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return;

            string key = Key(companyId, userId);
            lock (_underWayLock)
            {
                if (!_underWay.TryGetValue(key, out int underWay))
                    return;
                if (underWay > 1)
                    _underWay[key] = underWay - 1;
                else
                    _underWay.Remove(key);
            }
        }

        /// <inheritdoc />
        public void RecordFailure(string companyId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return;

            string key = Key(companyId, userId);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            SweepIfDue(now);

            // The cap applies to *new* accounts only: an account already being tracked keeps
            // accumulating without displacing anything.
            if (!_attempts.ContainsKey(key) && _attempts.Count >= MaxTrackedAccounts)
                MakeRoom(now);

            _attempts.AddOrUpdate(key,
                _ => CreateFailure(1, now, now),
                (_, existing) => IncrementFailure(existing, now));
        }

        /// <inheritdoc />
        public void Reset(string companyId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
                return;

            _attempts.TryRemove(Key(companyId, userId), out _);
        }

        // The company's length leads the key, so no company and user id pair spells another pair's key whatever
        // characters either holds.
        private static string Key(string? companyId, string userId)
        {
            companyId ??= string.Empty;
            return string.Create(CultureInfo.InvariantCulture, $"{companyId.Length}:{companyId}{userId}");
        }

        /// <summary>
        /// Drops entries that have outlived their window, at most once per <see cref="LockoutDuration"/>.
        /// </summary>
        /// <remarks>
        /// Lazy per-key cleanup is not enough here. It only runs when someone names the same user
        /// again, and the caller driving the growth never does — every request carries a fresh user
        /// id. The sweep is what makes removal independent of the attacker's choices.
        /// </remarks>
        private void SweepIfDue(DateTime now)
        {
            if (now < _nextSweepUtc)
                return;

            lock (_sweepLock)
            {
                if (now < _nextSweepUtc)
                    return;
                _nextSweepUtc = now.Add(LockoutDuration);
            }

            foreach (var pair in _attempts)
            {
                if (pair.Value.ExpiresUtc <= now)
                    _attempts.TryRemove(pair);
            }
        }

        /// <summary>
        /// Frees one slot for a new account: drops expired entries first, then the unlocked entry whose
        /// window opened earliest, and a locked entry only when nothing else is left.
        /// </summary>
        /// <remarks>
        /// A linear scan, which is affordable because it runs only when the map is full and each call
        /// follows a failed sign-in that has already paid for a password hash. Concurrent callers may
        /// each evict, or each find room, so the map can briefly exceed the cap by the number of
        /// sign-ins in flight; that bound is what matters here, not an exact count.
        /// </remarks>
        private void MakeRoom(DateTime now)
        {
            KeyValuePair<string, AttemptInfo>? oldestUnlocked = null;
            KeyValuePair<string, AttemptInfo>? soonestUnlock = null;
            foreach (var pair in _attempts)
            {
                var info = pair.Value;
                if (info.ExpiresUtc <= now)
                {
                    _attempts.TryRemove(pair);
                    continue;
                }

                bool locked = info.LockedUntilUtc.HasValue && info.LockedUntilUtc.Value > now;
                if (!locked)
                {
                    if (oldestUnlocked is null || info.WindowStartUtc < oldestUnlocked.Value.Value.WindowStartUtc)
                        oldestUnlocked = pair;
                }
                else if (soonestUnlock is null || info.ExpiresUtc < soonestUnlock.Value.Value.ExpiresUtc)
                {
                    soonestUnlock = pair;
                }
            }

            if (_attempts.Count < MaxTrackedAccounts)
                return;

            var victim = oldestUnlocked ?? soonestUnlock;
            if (victim.HasValue)
                _attempts.TryRemove(victim.Value);
        }

        private AttemptInfo IncrementFailure(AttemptInfo existing, DateTime now)
        {
            // Keep an active lockout as it stands: further failures must not extend it, or an
            // attacker could hold a legitimate account locked indefinitely.
            if (existing.LockedUntilUtc.HasValue && existing.LockedUntilUtc.Value > now)
                return existing;

            // Failures older than one lockout window start the count over, so a legitimate user is
            // not locked out by typos spread across months.
            var withinWindow = now - existing.WindowStartUtc < LockoutDuration;
            var windowStart = withinWindow ? existing.WindowStartUtc : now;
            var newCount = withinWindow ? existing.FailedCount + 1 : 1;

            return CreateFailure(newCount, windowStart, now);
        }

        private AttemptInfo CreateFailure(int count, DateTime windowStart, DateTime now)
        {
            DateTime? lockedUntil = count >= MaxFailedAttempts ? now.Add(LockoutDuration) : null;

            return new AttemptInfo
            {
                FailedCount = count,
                WindowStartUtc = windowStart,
                LockedUntilUtc = lockedUntil,
                ExpiresUtc = lockedUntil ?? windowStart.Add(LockoutDuration)
            };
        }

        /// <summary>
        /// Tracks the state of login attempts for a single user.
        /// </summary>
        private sealed class AttemptInfo
        {
            /// <summary>Number of failures inside the current window.</summary>
            public int FailedCount { get; init; }

            /// <summary>When the current counting window opened.</summary>
            public DateTime WindowStartUtc { get; init; }

            /// <summary>When the lockout ends, or <c>null</c> when not locked out.</summary>
            public DateTime? LockedUntilUtc { get; init; }

            /// <summary>When this entry may be dropped, whether or not it is ever named again.</summary>
            public DateTime ExpiresUtc { get; init; }
        }
    }
}
