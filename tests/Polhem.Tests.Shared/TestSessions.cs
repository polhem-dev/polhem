using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Definition;

namespace Polhem.Tests.Shared
{
    /// <summary>
    /// Issues company sessions for tests through <see cref="SystemBusinessObject.CreateSession"/>.
    /// </summary>
    public static class TestSessions
    {
        /// <summary>
        /// Creates a session for an account, listing that account for the one call, and returns its access token.
        /// </summary>
        /// <param name="services">The backend services the session is created in.</param>
        /// <param name="companyId">The company the session signs in to.</param>
        /// <param name="userId">The account's stored login id.</param>
        /// <param name="expiresIn">The lifetime in seconds.</param>
        public static Guid Create(IServiceProvider services, string companyId, string userId, int expiresIn = 600)
        {
            var allowList = new ServiceSessionAllowList([new ServiceSessionAccount(companyId, userId)]);
            var context = TestBusinessObjectContext.CreateFrom(
                new TestOverrideServiceProvider(services, (typeof(ServiceSessionAllowList), allowList)));
            return new SystemBusinessObject(context, Guid.Empty, SysProgIds.System, isLocalCall: true)
                .CreateSession(new CreateSessionArgs { CompanyId = companyId, UserId = userId, ExpiresIn = expiresIn })
                .AccessToken;
        }
    }
}
