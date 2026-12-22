using System.ComponentModel;
using System.Globalization;
using Polhem.Core.Security;
using Polhem.Db;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Definition.Identity;
using Polhem.Repository.System;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Tests of how <see cref="SessionRepository"/> ends sessions on each provider: which rows go, and that each one is
    /// announced on the cache-notify channel in the same transaction.
    /// </summary>
    public class SessionRepositoryEndTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;
        public SessionRepositoryEndTests(SharedDbFixture fx) { _fx = fx; }

        private sealed class FailingNotify : ICacheNotifyService
        {
            public void Touch(string cacheKey, global::System.Data.Common.DbTransaction transaction, DatabaseType databaseType)
                => throw new InvalidOperationException("The announcement failed.");

            public Task TouchAsync(string cacheKey, global::System.Data.Common.DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        private SessionRepository CreateRepo(DatabaseType databaseType, ICacheNotifyService? cacheNotify)
            => new SessionRepository(
                TestRepositoryContext.Create(
                    _fx.GetRequiredService<IDbConnectionManager>(),
                    router: new ProviderScopedRouter(databaseType),
                    cacheNotify: cacheNotify),
                Guid.Empty,
                string.Empty);

        private DbAccess CreateDbAccess(DatabaseType databaseType)
            => new(TestDbConventions.GetDatabaseId(databaseType, DbCategoryIds.Common), _fx.GetRequiredService<IDbConnectionManager>());

        private static SessionUser CreateSeed(Guid userRowId, string companyId) => new()
        {
            AccessToken = Guid.NewGuid(),
            UserId = "001",
            UserName = "001",
            EndTime = DateTime.UtcNow.AddHours(1),
            CompanyId = companyId,
            UserRowId = userRowId,
        };

        private static string NotifyKey(SessionUser seed)
            => SessionRepository.NotifyKey(AccessTokenHasher.ComputeStorageKey(seed.AccessToken));

        private long ReadVersion(DatabaseType databaseType, string notifyKey)
        {
            var scalar = CreateDbAccess(databaseType).Execute(new DbCommandSpec(DbCommandKind.Scalar,
                "SELECT cache_version FROM st_cache_notify WHERE cache_key = {0}", notifyKey)).Scalar;
            return scalar is null or DBNull ? 0 : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
        }

        private void RunDeleteUserSessions(DatabaseType databaseType)
        {
            RunDeleteUserSessions(databaseType, "C002");
            // Oracle stores the empty company as `NULL`.
            RunDeleteUserSessions(databaseType, string.Empty);
        }

        private void RunDeleteUserSessions(DatabaseType databaseType, string otherCompanyId)
        {
            var repo = CreateRepo(databaseType, new CacheNotifyService());
            Guid account = Guid.NewGuid(), otherAccount = Guid.NewGuid();
            var first = CreateSeed(account, "C001");
            var second = CreateSeed(account, "C001");
            var otherCompany = CreateSeed(account, otherCompanyId);
            var otherUser = CreateSeed(otherAccount, "C001");
            var all = new[] { first, second, otherCompany, otherUser };
            foreach (var seed in all) { repo.InsertSession(seed); }
            try
            {
                // The stored company is in lower case, and the argument is matched whatever its case.
                var ended = new List<Guid>();
                Assert.Equal(2, repo.DeleteUserSessions(account, "C001", ended.Add));

                Assert.Equal(
                    new[] { first, second }.Select(seed => AccessTokenHasher.ComputeStorageKey(seed.AccessToken)).Order(),
                    ended.Order());
                Assert.All([first, second], seed =>
                {
                    Assert.Null(repo.GetSession(seed.AccessToken));
                    Assert.Equal(1, ReadVersion(databaseType, NotifyKey(seed)));
                });
                Assert.All([otherCompany, otherUser], seed =>
                {
                    Assert.NotNull(repo.GetSession(seed.AccessToken));
                    Assert.Equal(0, ReadVersion(databaseType, NotifyKey(seed)));
                });

                ended.Clear();
                Assert.Equal(1, repo.DeleteUserSessions(account, ended.Add));
                Assert.Equal(AccessTokenHasher.ComputeStorageKey(otherCompany.AccessToken), Assert.Single(ended));
                Assert.Null(repo.GetSession(otherCompany.AccessToken));
                Assert.NotNull(repo.GetSession(otherUser.AccessToken));
                Assert.Equal(0, repo.DeleteUserSessions(account, ended.Add));
                Assert.Equal(0, repo.DeleteUserSessions(Guid.Empty, ended.Add));

                // A single session is announced once, however often it is ended.
                repo.DeleteSession(otherUser.AccessToken);
                repo.DeleteSession(otherUser.AccessToken);
                Assert.Equal(1, ReadVersion(databaseType, NotifyKey(otherUser)));
            }
            finally
            {
                foreach (var seed in all) { repo.DeleteSession(seed.AccessToken); }
            }
        }

        private void RunDeleteOutdatedUserSessions(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType, new CacheNotifyService());
            Guid account = Guid.NewGuid();
            SessionUser Seed(string companyId, string stamp, string replaced = "")
            {
                var seed = CreateSeed(account, companyId);
                seed.AccountStamp = stamp;
                seed.ReplacedAccountStamp = replaced;
                repo.InsertSession(seed);
                return seed;
            }
            var kept = Seed("C001", "new", "old");
            var outdated = Seed("C001", "old");
            var unstamped = Seed("C001", string.Empty);
            var otherCompany = Seed("C002", "old");
            try
            {
                var ended = new List<Guid>();
                Assert.Equal(2, repo.DeleteOutdatedUserSessions(account, "C001", () => "new", ended.Add));

                Assert.Equal(2, ended.Count);
                Assert.Null(repo.GetSession(outdated.AccessToken));
                Assert.Null(repo.GetSession(unstamped.AccessToken));
                Assert.NotNull(repo.GetSession(otherCompany.AccessToken));
                var stored = repo.GetSession(kept.AccessToken)!;
                Assert.True(stored.MatchesAccountStamp("new"));
                Assert.True(stored.MatchesAccountStamp("old"));
                Assert.False(stored.MatchesAccountStamp(string.Empty));

                stored.AccountStamp = "newer";
                Assert.False(repo.TryUpdateSession(stored, "new", string.Empty));
                Assert.False(repo.TryUpdateSession(stored, "old", "old"));
                Assert.True(repo.GetSession(kept.AccessToken)!.MatchesAccountStamp("new"));
                Assert.True(repo.TryUpdateSession(stored, "new", "old"));
                Assert.True(repo.GetSession(kept.AccessToken)!.MatchesAccountStamp("newer"));
                Assert.False(repo.TryUpdateSession(outdated, "old", string.Empty));
            }
            finally
            {
                foreach (var seed in new[] { kept, outdated, unstamped, otherCompany }) { repo.DeleteSession(seed.AccessToken); }
            }
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteOutdatedUserSessions keeps the sessions with the current password's stamp, and TryUpdateSession writes only over the expected stamps (SQL Server)")]
        public void DeleteOutdatedUserSessions_KeepsTheCurrentStamp_SqlServer() => RunDeleteOutdatedUserSessions(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteOutdatedUserSessions keeps the sessions with the current password's stamp, and TryUpdateSession writes only over the expected stamps (PostgreSQL)")]
        public void DeleteOutdatedUserSessions_KeepsTheCurrentStamp_PostgreSql() => RunDeleteOutdatedUserSessions(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteOutdatedUserSessions keeps the sessions with the current password's stamp, and TryUpdateSession writes only over the expected stamps (SQLite)")]
        public void DeleteOutdatedUserSessions_KeepsTheCurrentStamp_Sqlite() => RunDeleteOutdatedUserSessions(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteOutdatedUserSessions keeps the sessions with the current password's stamp, and TryUpdateSession writes only over the expected stamps (MySQL)")]
        public void DeleteOutdatedUserSessions_KeepsTheCurrentStamp_MySql() => RunDeleteOutdatedUserSessions(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteOutdatedUserSessions keeps the sessions with the current password's stamp, and TryUpdateSession writes only over the expected stamps (Oracle)")]
        public void DeleteOutdatedUserSessions_KeepsTheCurrentStamp_Oracle() => RunDeleteOutdatedUserSessions(DatabaseType.Oracle);

        private sealed class FailingSecondNotify(CacheNotifyService inner) : ICacheNotifyService
        {
            private int _calls;

            public void Touch(string cacheKey, global::System.Data.Common.DbTransaction transaction, DatabaseType databaseType)
            {
                if (++_calls == 2) { throw new InvalidOperationException("The announcement failed."); }
                inner.Touch(cacheKey, transaction, databaseType);
            }

            public Task TouchAsync(string cacheKey, global::System.Data.Common.DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A failure half way keeps the ended sessions ended and announced, and a second call ends the rest")]
        public void DeleteUserSessions_FailsHalfWay_SecondCallEndsTheRest()
        {
            const DatabaseType databaseType = DatabaseType.SQLServer;
            var repo = CreateRepo(databaseType, new FailingSecondNotify(new CacheNotifyService()));
            Guid account = Guid.NewGuid();
            var seeds = Enumerable.Range(0, 3).Select(_ => CreateSeed(account, "C001")).ToList();
            foreach (var seed in seeds) { repo.InsertSession(seed); }

            var reported = new List<Guid>();
            Assert.Throws<InvalidOperationException>(() => repo.DeleteUserSessions(account, reported.Add));

            var ended = Assert.Single(seeds, seed => repo.GetSession(seed.AccessToken) is null);
            // Without this the caller could never drop the session from its own cache: its row is gone.
            Assert.Equal(AccessTokenHasher.ComputeStorageKey(ended.AccessToken), Assert.Single(reported));
            Assert.Equal(1, ReadVersion(databaseType, NotifyKey(ended)));
            Assert.Equal(2, repo.DeleteUserSessions(account, reported.Add));
            Assert.Equal(seeds.Select(seed => AccessTokenHasher.ComputeStorageKey(seed.AccessToken)).Order(), reported.Order());
            Assert.All(seeds, seed => Assert.Equal(1, ReadVersion(databaseType, NotifyKey(seed))));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("An operator's session whose seed cannot be read does not stop the others from being ended")]
        public void DeleteOperatorSessions_UnreadableSeed_EndsTheOthers()
        {
            var repo = CreateRepo(DatabaseType.SQLServer, new CacheNotifyService());
            Guid operatorRowId = Guid.NewGuid();
            var seeds = Enumerable.Range(0, 2).Select(_ => new SessionUser
            {
                AccessToken = Guid.NewGuid(),
                UserId = "ops",
                EndTime = DateTime.UtcNow.AddHours(1),
                OperatorRowId = operatorRowId,
                OperatorStamp = "stamp",
            }).ToList();
            foreach (var seed in seeds) { repo.InsertSession(seed); }
            try
            {
                CreateDbAccess(DatabaseType.SQLServer).Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_session SET session_user_xml = {0} WHERE access_token = {1}", "<broken",
                    AccessTokenHasher.ComputeStorageKey(seeds[0].AccessToken)));

                var ended = new List<Guid>();
                Assert.Equal(1, repo.DeleteOperatorSessions(operatorRowId, "stamp", ended.Add));
                Assert.Equal(AccessTokenHasher.ComputeStorageKey(seeds[1].AccessToken), Assert.Single(ended));
                // An account's sessions never include an operator's, whatever the row id.
                Assert.Equal(0, repo.DeleteUserSessions(operatorRowId, ended.Add));
            }
            finally
            {
                repo.DeleteOperatorSessions(operatorRowId, string.Empty, _ => { });
            }
        }

        private void RunFailedAnnouncement(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType, new FailingNotify());
            var seed = CreateSeed(Guid.NewGuid(), "C001");
            repo.InsertSession(seed);
            try
            {
                Assert.Throws<InvalidOperationException>(() => repo.DeleteSession(seed.AccessToken));
                Assert.Throws<InvalidOperationException>(() => repo.DeleteUserSessions(seed.UserRowId, _ => { }));
                Assert.NotNull(repo.GetSession(seed.AccessToken));
            }
            finally
            {
                CreateRepo(databaseType, null).DeleteSession(seed.AccessToken);
            }
        }

        private void RunCleanup(DatabaseType databaseType)
        {
            var repo = CreateRepo(databaseType, new CacheNotifyService());
            var old = CreateSeed(Guid.NewGuid(), "C001");
            var recent = CreateSeed(old.UserRowId, "C001");
            string otherKey = "CompanyInfo:" + Guid.NewGuid().ToString("N");
            foreach (var seed in new[] { old, recent }) { repo.InsertSession(seed); repo.DeleteSession(seed.AccessToken); }
            var dbAccess = CreateDbAccess(databaseType);
            var past = DateTime.UtcNow - SessionRepository.NotifyRetention - TimeSpan.FromHours(1);
            try
            {
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "INSERT INTO st_cache_notify (cache_key, cache_version, sys_update_time) VALUES ({0}, {1}, {2})", otherKey, 7L, past));
                dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery,
                    "UPDATE st_cache_notify SET sys_update_time = {0} WHERE cache_key = {1}", past, NotifyKey(old)));

                repo.DeleteExpiredSessions();

                Assert.Equal(0, ReadVersion(databaseType, NotifyKey(old)));
                Assert.Equal(1, ReadVersion(databaseType, NotifyKey(recent)));
                // The keys of other caches are reused, so their rows stay whatever their age.
                Assert.Equal(7, ReadVersion(databaseType, otherKey));
            }
            finally
            {
                foreach (string key in new[] { otherKey, NotifyKey(old), NotifyKey(recent) })
                    dbAccess.Execute(new DbCommandSpec(DbCommandKind.NonQuery, "DELETE FROM st_cache_notify WHERE cache_key = {0}", key));
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [DisplayName("DeleteUserSessions refuses a blank company instead of ending the account's sessions everywhere")]
        public void DeleteUserSessions_BlankCompany_Throws(string companyId)
        {
            var repo = new SessionRepository(TestRepositoryContext.Create(), Guid.Empty, string.Empty);
            Assert.Throws<ArgumentException>(() => repo.DeleteUserSessions(Guid.NewGuid(), companyId, _ => { }));
        }

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteUserSessions ends and announces the account's sessions, in one company or in all, and no other (SQL Server)")]
        public void DeleteUserSessions_EndsAndAnnounces_SqlServer() => RunDeleteUserSessions(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteUserSessions ends and announces the account's sessions, in one company or in all, and no other (PostgreSQL)")]
        public void DeleteUserSessions_EndsAndAnnounces_PostgreSql() => RunDeleteUserSessions(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteUserSessions ends and announces the account's sessions, in one company or in all, and no other (SQLite)")]
        public void DeleteUserSessions_EndsAndAnnounces_Sqlite() => RunDeleteUserSessions(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteUserSessions ends and announces the account's sessions, in one company or in all, and no other (MySQL)")]
        public void DeleteUserSessions_EndsAndAnnounces_MySql() => RunDeleteUserSessions(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteUserSessions ends and announces the account's sessions, in one company or in all, and no other (Oracle)")]
        public void DeleteUserSessions_EndsAndAnnounces_Oracle() => RunDeleteUserSessions(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("A session whose end cannot be announced is not deleted either (SQL Server)")]
        public void EndSession_AnnouncementFails_KeepsSession_SqlServer() => RunFailedAnnouncement(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("A session whose end cannot be announced is not deleted either (PostgreSQL)")]
        public void EndSession_AnnouncementFails_KeepsSession_PostgreSql() => RunFailedAnnouncement(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A session whose end cannot be announced is not deleted either (SQLite)")]
        public void EndSession_AnnouncementFails_KeepsSession_Sqlite() => RunFailedAnnouncement(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("A session whose end cannot be announced is not deleted either (MySQL)")]
        public void EndSession_AnnouncementFails_KeepsSession_MySql() => RunFailedAnnouncement(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("A session whose end cannot be announced is not deleted either (Oracle)")]
        public void EndSession_AnnouncementFails_KeepsSession_Oracle() => RunFailedAnnouncement(DatabaseType.Oracle);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("DeleteExpiredSessions removes the old announcements of ended sessions and nothing else (SQL Server)")]
        public void DeleteExpiredSessions_RemovesOldAnnouncements_SqlServer() => RunCleanup(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("DeleteExpiredSessions removes the old announcements of ended sessions and nothing else (PostgreSQL)")]
        public void DeleteExpiredSessions_RemovesOldAnnouncements_PostgreSql() => RunCleanup(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("DeleteExpiredSessions removes the old announcements of ended sessions and nothing else (SQLite)")]
        public void DeleteExpiredSessions_RemovesOldAnnouncements_Sqlite() => RunCleanup(DatabaseType.SQLite);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("DeleteExpiredSessions removes the old announcements of ended sessions and nothing else (MySQL)")]
        public void DeleteExpiredSessions_RemovesOldAnnouncements_MySql() => RunCleanup(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("DeleteExpiredSessions removes the old announcements of ended sessions and nothing else (Oracle)")]
        public void DeleteExpiredSessions_RemovesOldAnnouncements_Oracle() => RunCleanup(DatabaseType.Oracle);
    }
}
