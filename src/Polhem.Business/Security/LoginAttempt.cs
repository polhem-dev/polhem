using Polhem.Definition.Security;

namespace Polhem.Business.Security
{
    /// <summary>
    /// One password check under the lockout policy: it holds a place in <see cref="ILoginAttemptTracker"/> from before
    /// the password is verified until it is disposed, which also happens when the verification throws.
    /// </summary>
    internal sealed class LoginAttempt : IDisposable
    {
        private readonly ILoginAttemptTracker? _tracker;
        private readonly string _companyId;
        private readonly string _userId;

        private LoginAttempt(ILoginAttemptTracker? tracker, string companyId, string userId)
        {
            _tracker = tracker;
            _companyId = companyId;
            _userId = userId;
        }

        /// <summary>Begins an attempt, or returns <c>null</c> when the account may not try a password now.</summary>
        /// <param name="tracker">The tracker, or <c>null</c> when the host has none and every attempt is let through.</param>
        /// <param name="companyId">The company the attempt counts under.</param>
        /// <param name="userId">The id the attempt counts under.</param>
        internal static LoginAttempt? TryBegin(ILoginAttemptTracker? tracker, string companyId, string userId)
            => tracker is null || tracker.TryBeginAttempt(companyId, userId)
                ? new LoginAttempt(tracker, companyId, userId)
                : null;

        /// <summary>Counts the attempt as a failure.</summary>
        internal void RecordFailure() => _tracker?.RecordFailure(_companyId, _userId);

        /// <summary>Clears the account's failures after the password was accepted.</summary>
        internal void Succeed() => _tracker?.Reset(_companyId, _userId);

        /// <inheritdoc />
        public void Dispose() => _tracker?.EndAttempt(_companyId, _userId);
    }
}
