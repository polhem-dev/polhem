using System.ComponentModel;
using System.Reflection;
using Polhem.Business.Security;
using Polhem.Business.System;
using Polhem.Business.UnitTests.Fakes;
using Polhem.Core.Exceptions;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Definition.Language;
using Polhem.Definition.Security;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.Form;
using Polhem.Repository.Abstractions.System;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests
{
    /// <summary>
    /// Tests that sign-ins and password changes sent at the same time cannot try more passwords than the lockout allows.
    /// </summary>
    public class LoginLockoutConcurrencyTests : IClassFixture<SharedDbFixture>
    {
        private const int MaxFailedAttempts = 3;
        private const int Requests = 12;

        private readonly SharedDbFixture _fx;

        public LoginLockoutConcurrencyTests(SharedDbFixture fx) { _fx = fx; }

        [Fact]
        [DisplayName("Login verifies at most MaxFailedAttempts wrong passwords sent at the same time")]
        public void Login_ConcurrentWrongPasswords_VerifiesAtMostTheLimit()
        {
            var companyId = CacheOnlyCompany();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), NewTracker()));

            var outcome = SendTogether(verify =>
            {
                var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ => { verify(); return (false, string.Empty); });
                bo.Login(new LoginArgs { CompanyId = companyId, UserId = "victim", Password = "wrong" });
            });

            AssertLimited(outcome, PolhemMessages.LoginInvalidCredentials);
        }

        [Fact]
        [DisplayName("A sign-in whose verification throws gives its attempt back and counts no failure")]
        public void Login_VerificationThrows_GivesTheAttemptBack()
        {
            var companyId = CacheOnlyCompany();
            var tracker = NewTracker();
            var ctx = TestBusinessObjectContext.CreateWithOverrides(_fx, (typeof(ILoginAttemptTracker), tracker));
            var bo = new TestableSystemBusinessObject(ctx, Guid.Empty, _ => throw new TimeoutException());

            for (int i = 0; i <= MaxFailedAttempts; i++)
            {
                Assert.Throws<TimeoutException>(
                    () => bo.Login(new LoginArgs { CompanyId = companyId, UserId = "victim", Password = "x" }));
            }

            Assert.False(tracker.IsLockedOut(companyId, "victim"));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("OperatorLogin verifies at most MaxFailedAttempts wrong passwords sent at the same time")]
        public void OperatorLogin_ConcurrentWrongPasswords_VerifiesAtMostTheLimit()
        {
            var tracker = NewTracker();
            AssertLimited(SendTogether(verify => NewBo<IOperatorRepository>(tracker, verify)
                .OperatorLogin(new OperatorLoginArgs { OperatorId = "victim", Password = "wrong" })),
                PolhemMessages.LoginInvalidCredentials);
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangeOperatorPassword verifies at most MaxFailedAttempts wrong passwords sent at the same time")]
        public void ChangeOperatorPassword_ConcurrentWrongPasswords_VerifiesAtMostTheLimit()
        {
            var operators = Repositories.Create<IOperatorRepository>();
            string operatorId = "op" + Guid.NewGuid().ToString("N")[..16];
            Guid rowId = operators.Insert(operatorId, "Ops", PasswordHasher.HashPassword(Password));
            try
            {
                Guid token = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), Guid.Empty, SysProgIds.System)
                    .OperatorLogin(new OperatorLoginArgs { OperatorId = operatorId, Password = Password }).AccessToken;
                var tracker = NewTracker();
                AssertLimited(SendTogether(verify => NewBo<IOperatorRepository>(tracker, verify, token)
                    .ChangeOperatorPassword(new ChangeOperatorPasswordArgs { CurrentPassword = "wrong", NewPassword = "another " + Password })),
                    PolhemMessages.PasswordIncorrect);
            }
            finally
            {
                Repositories.Create<ISessionRepository>().DeleteOperatorSessions(rowId, string.Empty,
                    _fx.GetRequiredService<ISessionInfoService>().RemoveByStorageKey);
                _fx.GetRequiredService<IOperatorInfoService>().Remove(rowId);
                _fx.NewDbAccess(TestDbConventions.GetDatabaseId(DatabaseType.SQLServer, DbCategoryIds.Common))
                    .Execute(new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_operator WHERE sys_id = {0}", operatorId));
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("ChangePassword verifies at most MaxFailedAttempts wrong passwords sent at the same time")]
        public void ChangePassword_ConcurrentWrongPasswords_VerifiesAtMostTheLimit()
        {
            var connections = _fx.GetRequiredService<IDbConnectionManager>();
            string userId = TestUsers.Create(connections, "pw");
            Guid rowId = TestUsers.GetRowId(connections, userId);
            try
            {
                TestUsers.SetPasswordHash(connections, userId, PasswordHasher.HashPassword(Password));
                Guid token = new SystemBusinessObject(TestBusinessObjectContext.Create(_fx), Guid.Empty, SysProgIds.System)
                    .Login(new LoginArgs { CompanyId = SharedDatabaseState.SeedCompanyId, UserId = userId, Password = Password }).AccessToken;
                var tracker = NewTracker();
                AssertLimited(SendTogether(verify => NewBo<ICompanyUserRepository>(tracker, verify, token)
                    .ChangePassword(new ChangePasswordArgs { CurrentPassword = "wrong", NewPassword = "another " + Password })),
                    PolhemMessages.PasswordIncorrect);
            }
            finally
            {
                Repositories.Create<ISessionRepository>().DeleteUserSessions(rowId,
                    _fx.GetRequiredService<ISessionInfoService>().RemoveByStorageKey);
                TestUsers.Delete(connections, userId);
            }
        }

        private const string Password = "correct horse battery staple";

        private IRepositoryFactory Repositories => _fx.GetRequiredService<IRepositoryFactory>();

        private static LoginAttemptTracker NewTracker() => new(MaxFailedAttempts, TimeSpan.FromMinutes(15));

        // A company kept only in the process cache, so the sign-in reaches `AuthenticateUser` without a database.
        private string CacheOnlyCompany()
        {
            var companyId = "c" + Guid.NewGuid().ToString("N")[..9];
            _fx.GetRequiredService<ICompanyInfoService>().Set(new CompanyInfo { CompanyId = companyId, CompanyName = "Cached" });
            return companyId;
        }

        private SystemBusinessObject NewBo<TRepository>(ILoginAttemptTracker tracker, Action verify, Guid accessToken = default)
            where TRepository : class
        {
            var repository = DispatchProxy.Create<TRepository, RefusingRepository>();
            var proxy = (RefusingRepository)(object)repository;
            proxy.Inner = Repositories.Create<TRepository>();
            proxy.Verify = verify;
            return new SystemBusinessObject(TestBusinessObjectContext.CreateWithOverrides(_fx,
                (typeof(ILoginAttemptTracker), tracker),
                (typeof(IRepositoryFactory), new OverridingFactory(Repositories, repository))), accessToken, SysProgIds.System);
        }

        private static void AssertLimited((int Verified, List<string?> Errors) outcome, string wrongPassword)
        {
            Assert.Equal(MaxFailedAttempts, outcome.Verified);
            Assert.Equal(MaxFailedAttempts, outcome.Errors.Count(e => e == wrongPassword));
            Assert.Equal(Requests - MaxFailedAttempts, outcome.Errors.Count(e => e == PolhemMessages.LoginAccountLocked));
        }

        /// <summary>The real repository, except that verifying a password runs an action and refuses the password.</summary>
        public class RefusingRepository : DispatchProxy
        {
            internal object Inner { get; set; } = null!;
            internal Action Verify { get; set; } = null!;

            /// <inheritdoc />
            protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            {
                if (targetMethod!.Name != nameof(IOperatorRepository.VerifyPassword)) { return targetMethod.Invoke(Inner, args); }
                Verify();
                args![^1] = string.Empty;
                return false;
            }
        }

        private sealed class OverridingFactory(IRepositoryFactory inner, object repository) : IRepositoryFactory
        {
            public T Create<T>(Guid accessToken = default) where T : class => repository as T ?? inner.Create<T>(accessToken);
            public T CreateFormRepository<T>(Guid accessToken, string progId) where T : class, IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId);
            public T CreateFormRepository<T>(Guid accessToken, string progId, SessionCompanyScope companyScope) where T : class, IDataFormRepository
                => inner.CreateFormRepository<T>(accessToken, progId, companyScope);
        }

        /// <summary>
        /// Sends every request on a thread of its own and holds each verification until all requests have either reached
        /// one or been refused, so the outcome does not depend on timing.
        /// </summary>
        private static (int Verified, List<string?> Errors) SendTogether(Action<Action> request)
        {
            using var arrived = new CountdownEvent(Requests);
            int verified = 0;
            var errors = new List<string?>();
            var threads = Enumerable.Range(0, Requests).Select(_ => new Thread(() =>
            {
                bool counted = false;
                string? error = null;
                try
                {
                    request(() =>
                    {
                        Interlocked.Increment(ref verified);
                        counted = true;
                        arrived.Signal();
                        // Bounded, so that a regression that never lets the others arrive fails instead of hanging.
                        arrived.Wait(TimeSpan.FromSeconds(30));
                    });
                }
                catch (UserMessageException ex)
                {
                    error = ex.MessageKey;
                }
                finally
                {
                    if (!counted) { arrived.Signal(); }
                }
                lock (errors) { errors.Add(error); }
            })).ToList();
            threads.ForEach(t => t.Start());
            threads.ForEach(t => t.Join());
            return (verified, errors);
        }
    }
}
