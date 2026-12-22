using Polhem.Definition.Identity;

namespace Polhem.Business.UnitTests.Security
{
    /// <summary>An in-memory <see cref="ISessionInfoService"/> for tests that need no database.</summary>
    internal sealed class InMemorySessionInfoService : ISessionInfoService
    {
        private readonly Dictionary<Guid, SessionInfo> _sessions = [];

        public SessionInfo Get(Guid accessToken) => _sessions.GetValueOrDefault(accessToken)!;

        public void Set(SessionInfo sessionInfo) => _sessions[sessionInfo.AccessToken] = sessionInfo;

        public void Remove(Guid accessToken) => _sessions.Remove(accessToken);
    }

    /// <summary>An in-memory <see cref="IOperatorInfoService"/> holding the enabled operators a test adds.</summary>
    internal sealed class InMemoryOperatorInfoService : IOperatorInfoService
    {
        private readonly Dictionary<Guid, OperatorInfo> _operators = [];

        public OperatorInfo Add(string operatorId)
        {
            var info = new OperatorInfo(Guid.NewGuid(), operatorId, operatorId, Guid.NewGuid().ToString("N"));
            _operators[info.RowId] = info;
            return info;
        }

        /// <summary>Gives the account a new stamp, as a changed password does.</summary>
        public void ChangeStamp(OperatorInfo account)
            => _operators[account.RowId] = new OperatorInfo(account.RowId, account.OperatorId, account.OperatorName, Guid.NewGuid().ToString("N"));

        public OperatorInfo? Get(Guid rowId) => _operators.GetValueOrDefault(rowId);

        public void Remove(Guid rowId) => _operators.Remove(rowId);
    }
}
