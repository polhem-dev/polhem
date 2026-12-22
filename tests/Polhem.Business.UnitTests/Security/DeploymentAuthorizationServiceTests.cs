using System.ComponentModel;
using Polhem.Business.Security;
using Polhem.Definition.Identity;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>
    /// Checks <see cref="DeploymentAuthorizationService"/>: only the session of an enabled deployment operator may change
    /// the deployment, and a company session never may.
    /// </summary>
    public class DeploymentAuthorizationServiceTests
    {
        private readonly InMemorySessionInfoService _sessions = new();
        private readonly InMemoryOperatorInfoService _operators = new();

        private DeploymentAuthorizationService CreateService() => new(_sessions, _operators);

        [Fact]
        [DisplayName("An enabled operator's session may change the deployment")]
        public void Can_EnabledOperatorSession_ReturnsTrue()
        {
            var token = AddOperatorSession(out _);

            Assert.True(CreateService().Can(token, DeploymentAction.ManageApiKey));
        }

        [Fact]
        [DisplayName("A disabled operator's session may not change the deployment")]
        public void Can_DisabledOperatorSession_ReturnsFalse()
        {
            var token = AddOperatorSession(out var account);
            _operators.Remove(account.RowId);

            Assert.False(CreateService().Can(token, DeploymentAction.ManageApiKey));
        }

        [Fact]
        [DisplayName("A session signed in before the operator's password changed may not change the deployment")]
        public void Can_PasswordChangedSinceSignIn_ReturnsFalse()
        {
            var token = AddOperatorSession(out var account);
            _operators.ChangeStamp(account);

            Assert.False(CreateService().Can(token, DeploymentAction.ManageApiKey));
            Assert.Null(_sessions.Get(token));
        }

        [Fact]
        [DisplayName("An expired operator session may not change the deployment")]
        public void Can_ExpiredOperatorSession_ReturnsFalse()
        {
            var account = _operators.Add("ops01");
            var token = Guid.NewGuid();
            _sessions.Set(new SessionInfo
            {
                AccessToken = token,
                OperatorRowId = account.RowId,
                OperatorStamp = account.SessionStamp,
                UserId = account.OperatorId,
                ExpiredAt = DateTime.UtcNow.AddMinutes(-1),
            });

            Assert.False(CreateService().Can(token, DeploymentAction.ManageApiKey));
        }

        [Fact]
        [DisplayName("A company session may not change the deployment")]
        public void Can_CompanySession_ReturnsFalse()
        {
            var token = Guid.NewGuid();
            _sessions.Set(new SessionInfo
            {
                AccessToken = token,
                UserId = "admin",
                CompanyId = "acme",
                ExpiredAt = DateTime.UtcNow.AddHours(1),
            });

            Assert.False(CreateService().Can(token, DeploymentAction.ManageApiKey));
        }

        [Theory]
        [InlineData(true, DeploymentAction.ManageApiKey)]
        [InlineData(false, DeploymentAction.ManageApiKey)]
        [DisplayName("An empty or unknown token may not change the deployment")]
        public void Can_NoSession_ReturnsFalse(bool emptyToken, DeploymentAction action)
        {
            Assert.False(CreateService().Can(emptyToken ? Guid.Empty : Guid.NewGuid(), action));
        }

        [Fact]
        [DisplayName("No session is authorized for DeploymentAction.None")]
        public void Can_ActionNone_ReturnsFalse()
        {
            var token = AddOperatorSession(out _);

            Assert.False(CreateService().Can(token, DeploymentAction.None));
        }

        private Guid AddOperatorSession(out OperatorInfo account)
        {
            account = _operators.Add("ops01");
            var token = Guid.NewGuid();
            _sessions.Set(new SessionInfo
            {
                AccessToken = token,
                OperatorRowId = account.RowId,
                OperatorStamp = account.SessionStamp,
                UserId = account.OperatorId,
                ExpiredAt = DateTime.UtcNow.AddHours(1),
            });
            return token;
        }
    }
}
