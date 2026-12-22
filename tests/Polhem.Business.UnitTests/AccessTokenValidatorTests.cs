using System.ComponentModel;
using Polhem.Business.UnitTests.Security;
using Polhem.Business.Validator;
using Polhem.Definition.Identity;
using Polhem.Tests.Shared;
using Polhem.Core.Exceptions;
using Polhem.Definition.Database;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Behavior tests for <see cref="AccessTokenValidator"/>.
    /// </summary>
    public class AccessTokenValidatorTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public AccessTokenValidatorTests(SharedDbFixture fx) { _fx = fx; }
        private AccessTokenValidator CreateValidator()
            => new(_fx.GetRequiredService<ISessionInfoService>(), _fx.GetRequiredService<IOperatorInfoService>());

        [Fact]
        [DisplayName("Validate(Guid.Empty) throws AuthenticationRequiredException")]
        public void Validate_Empty_ThrowsUnauthorized()
        {
            var provider = CreateValidator();
            Assert.Throws<AuthenticationRequiredException>(() => provider.Validate(Guid.Empty));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("Validate with an unknown AccessToken throws AuthenticationRequiredException")]
        public void Validate_UnknownToken_ThrowsUnauthorized()
        {
            var provider = CreateValidator();
            var token = Guid.NewGuid();

            Assert.Throws<AuthenticationRequiredException>(() => provider.Validate(token));
        }

        [Fact]
        [DisplayName("Validate with an expired session throws AuthenticationRequiredException")]
        public void Validate_ExpiredSession_ThrowsUnauthorized()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            var provider = new AccessTokenValidator(sessionService, _fx.GetRequiredService<IOperatorInfoService>());
            var token = Guid.NewGuid();
            var expired = new SessionInfo
            {
                AccessToken = token,
                UserId = "u01",
                UserName = "U01",
                ExpiredAt = DateTime.UtcNow.AddMinutes(-5),
                ApiEncryptionKey = new byte[64]
            };
            sessionService.Set(expired);

            try
            {
                Assert.Throws<AuthenticationRequiredException>(() => provider.Validate(token));
            }
            finally
            {
                sessionService.Remove(token);
            }
        }

        [Fact]
        [DisplayName("Validate with a valid session returns true")]
        public void Validate_ValidSession_ReturnsTrue()
        {
            var sessionService = _fx.GetRequiredService<ISessionInfoService>();
            var provider = new AccessTokenValidator(sessionService, _fx.GetRequiredService<IOperatorInfoService>());
            var token = Guid.NewGuid();
            var session = new SessionInfo
            {
                AccessToken = token,
                UserId = "u01",
                UserName = "U01",
                ExpiredAt = DateTime.UtcNow.AddHours(1),
                ApiEncryptionKey = new byte[64]
            };
            sessionService.Set(session);

            try
            {
                Assert.True(provider.Validate(token));
            }
            finally
            {
                sessionService.Remove(token);
            }
        }

        [Fact]
        [DisplayName("Validate accepts an operator session whose account is enabled")]
        public void Validate_OperatorSessionOfEnabledAccount_ReturnsTrue()
        {
            var sessions = new InMemorySessionInfoService();
            var operators = new InMemoryOperatorInfoService();
            var account = operators.Add("ops01");
            var token = Guid.NewGuid();
            sessions.Set(OperatorSession(token, account));

            Assert.True(new AccessTokenValidator(sessions, operators).Validate(token));
        }

        [Fact]
        [DisplayName("Validate ends an operator session whose account is no longer enabled")]
        public void Validate_OperatorSessionOfDisabledAccount_ThrowsAndRemovesSession()
        {
            var sessions = new InMemorySessionInfoService();
            var operators = new InMemoryOperatorInfoService();
            var account = operators.Add("ops01");
            var token = Guid.NewGuid();
            sessions.Set(OperatorSession(token, account));
            operators.Remove(account.RowId);

            var ex = Assert.Throws<AuthenticationRequiredException>(() => new AccessTokenValidator(sessions, operators).Validate(token));

            Assert.Equal(Polhem.Definition.Language.PolhemMessages.SessionNotFound, ex.MessageKey);
            Assert.Null(sessions.Get(token));
        }

        [Fact]
        [DisplayName("Validate ends an operator session signed in before the account's password changed")]
        public void Validate_OperatorPasswordChanged_ThrowsAndRemovesSession()
        {
            var sessions = new InMemorySessionInfoService();
            var operators = new InMemoryOperatorInfoService();
            var account = operators.Add("ops01");
            var token = Guid.NewGuid();
            sessions.Set(OperatorSession(token, account));
            operators.ChangeStamp(account);

            Assert.Throws<AuthenticationRequiredException>(() => new AccessTokenValidator(sessions, operators).Validate(token));

            Assert.Null(sessions.Get(token));
        }

        [Fact]
        [DisplayName("Validate accepts a session whose password was changed through it on another node, and refuses it once its seed is outdated too")]
        public void Validate_SeedMovedToNewPassword_ReloadsSession()
        {
            var sessions = new InMemorySessionInfoService();
            var operators = new ReloadingOperatorInfoService();
            var token = Guid.NewGuid();
            var validator = new AccessTokenValidator(sessions, operators);
            sessions.Set(OperatorSession(token, operators.Account));
            operators.ChangePassword();
            sessions.Seeds[token] = OperatorSession(token, operators.Account);

            Assert.True(validator.Validate(token));
            Assert.Equal(operators.Account.SessionStamp, sessions.Get(token).OperatorStamp);

            operators.ChangePassword();
            Assert.Throws<AuthenticationRequiredException>(() => validator.Validate(token));
        }

        /// <summary>Loads its one account again after it is dropped, as the real service does.</summary>
        private sealed class ReloadingOperatorInfoService : IOperatorInfoService
        {
            public OperatorInfo Account { get; private set; } = new(Guid.NewGuid(), "ops01", "ops01", Guid.NewGuid().ToString("N"));
            public void ChangePassword() => Account = new(Account.RowId, "ops01", "ops01", Guid.NewGuid().ToString("N"));
            public OperatorInfo? Get(Guid rowId) => rowId == Account.RowId ? Account : null;
            public void Remove(Guid rowId) { /* The next lookup returns the current account anyway. */ }
        }

        private static SessionInfo OperatorSession(Guid token, OperatorInfo account) => new()
        {
            AccessToken = token,
            OperatorRowId = account.RowId,
            OperatorStamp = account.SessionStamp,
            UserId = "ops01",
            UserName = "ops01",
            ExpiredAt = DateTime.UtcNow.AddHours(1),
            ApiEncryptionKey = new byte[64],
        };
    }
}
