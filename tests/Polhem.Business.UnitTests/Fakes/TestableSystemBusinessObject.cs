using Polhem.Business.System;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Business.UnitTests.Fakes
{
    /// <summary>
    /// A test subclass of <see cref="SystemBusinessObject"/> that lets the test decide whether <c>AuthenticateUser</c>
    /// accepts the credentials, so unit tests can run the Login flow through its success or failure branch.
    /// </summary>
    /// <remarks>
    /// An accepted sign-in still needs a real account: the override answers with the row id of the account the
    /// company finds for <see cref="LoginArgs.UserId"/>, and the session takes the account's name from that row, so the
    /// name the authenticator returns is not used. A test that signs in an account no company has fails as a wrong
    /// password would.
    /// </remarks>
    public class TestableSystemBusinessObject : SystemBusinessObject
    {
        private readonly Func<LoginArgs, (bool Authenticated, string UserName)> _authenticator;

        public TestableSystemBusinessObject(
            IBusinessObjectContext ctx,
            Guid accessToken,
            Func<LoginArgs, (bool Authenticated, string UserName)> authenticator,
            bool isLocalCall = true)
            : base(ctx, accessToken, SysProgIds.System, isLocalCall)
        {
            _authenticator = authenticator;
        }

        protected override Guid AuthenticateUser(LoginArgs args, CompanyInfo company)
        {
            if (!_authenticator(args).Authenticated) { return Guid.Empty; }
            return Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
                .FindAccount(company.CompanyDatabaseId, company.CompanyId, args.UserId)?.RowId ?? Guid.Empty;
        }
    }
}
