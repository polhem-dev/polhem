using System.ComponentModel;
using System.Data;
using Polhem.Definition.Logging;
using Polhem.Definition.Security;
using Polhem.UI.Core.Operators;

namespace Polhem.UI.Core.UnitTests.Operators
{
    /// <summary>The rules both shells' operator consoles share.</summary>
    public class OperatorConsoleRulesTests
    {
        private static ApiKeySummary Key(string id, bool enabled) => new() { SysId = id, SysName = "Name of " + id, Enabled = enabled };

        [Fact]
        [DisplayName("A day of the user covers its first to its last instant in UTC")]
        public void DayBounds_TimeZone_CoverTheUsersDay()
        {
            var day = new DateOnly(2026, 12, 21);

            Assert.Equal(new DateTime(2026, 12, 20, 16, 0, 0, DateTimeKind.Utc), OperatorConsoleRules.StartOfDayUtc(day, "Asia/Taipei"));
            Assert.Equal(new DateTime(2026, 12, 21, 16, 0, 0, DateTimeKind.Utc).AddMicroseconds(-1), OperatorConsoleRules.EndOfDayUtc(day, "Asia/Taipei"));
            Assert.Equal(new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc), OperatorConsoleRules.StartOfDayUtc(day, null));
        }

        [Fact]
        [DisplayName("A day that starts in a daylight saving gap starts when the gap ends")]
        public void StartOfDayUtc_MidnightSkipped_UsesFirstValidTime()
            => Assert.Equal(new DateTime(2018, 11, 4, 3, 0, 0, DateTimeKind.Utc),
                OperatorConsoleRules.StartOfDayUtc(new DateOnly(2018, 11, 4), "America/Sao_Paulo"));

        [Fact]
        [DisplayName("An expiry day survives the round trip through UTC")]
        public void ExpiryUtc_RoundTrip_KeepsTheDay()
        {
            var day = new DateOnly(2030, 1, 31);

            Assert.Equal(day, OperatorConsoleRules.ToDay(OperatorConsoleRules.ExpiryUtc(day, "Asia/Taipei"), "Asia/Taipei"));
            Assert.Null(OperatorConsoleRules.ToDay(null, "Asia/Taipei"));
        }

        [Fact]
        [DisplayName("The last day of the calendar does not overflow")]
        public void EndOfDayUtc_LastDay_DoesNotThrow()
            => Assert.Equal(DateOnly.MaxValue, DateOnly.FromDateTime(OperatorConsoleRules.EndOfDayUtc(DateOnly.MaxValue, "Asia/Taipei")));

        [Fact]
        [DisplayName("Only the single enabled key is the last one")]
        public void IsLastEnabled_CountsEnabledKeys()
        {
            Assert.True(OperatorConsoleRules.IsLastEnabled([Key("a", true), Key("b", false)], "a"));
            Assert.False(OperatorConsoleRules.IsLastEnabled([Key("a", true), Key("b", true)], "a"));
            Assert.False(OperatorConsoleRules.IsLastEnabled([Key("a", true), Key("b", false)], "b"));
        }

        [Fact]
        [DisplayName("No key is enabled when there is none or every one is disabled")]
        public void HasNoneEnabled_CountsEnabledKeys()
        {
            Assert.True(OperatorConsoleRules.HasNoneEnabled([]));
            Assert.True(OperatorConsoleRules.HasNoneEnabled([Key("a", false)]));
            Assert.False(OperatorConsoleRules.HasNoneEnabled([Key("a", false), Key("b", true)]));
        }

        [Theory]
        [InlineData(null, true)]
        [InlineData("  ", true)]
        [InlineData("ERP", true)]
        [InlineData("name OF", true)]
        [InlineData("other", false)]
        [DisplayName("The search matches the id or the name in any case")]
        public void Matches_Search_IgnoresCase(string? search, bool expected)
            => Assert.Equal(expected, OperatorConsoleRules.Matches(Key("erp", true), search));

        [Theory]
        [InlineData("2026-12-21", true, true)]
        [InlineData("", true, false)]
        [InlineData(null, true, false)]
        [InlineData("21/12/2026", false, false)]
        [InlineData("20271-12-31", false, false)]
        [DisplayName("An empty date input is no day, and a text that is not a day is refused instead of read as empty")]
        public void TryParseDay_Text_TellsEmptyFromInvalid(string? text, bool valid, bool hasDay)
        {
            Assert.Equal(valid, OperatorConsoleRules.TryParseDay(text, out var day));
            Assert.Equal(hasDay, day is not null);
        }

        [Fact]
        [DisplayName("Where midnight happens twice, the day starts at the first one")]
        public void StartOfDayUtc_AmbiguousMidnight_TakesFirst()
            => Assert.Equal(new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc),
                OperatorConsoleRules.StartOfDayUtc(new DateOnly(2026, 10, 25), "Atlantic/Azores"));

        [Fact]
        [DisplayName("A query takes the kind as a sign-in event or as an anomaly, depending on the log")]
        public void AuditQuery_Kind_DependsOnLog()
        {
            var signIn = OperatorAuditQuery.Create(AuditLogView.SignIn, null, null, "*", " ops ", nameof(LoginEvent.LockedOut), null);
            var anomaly = OperatorAuditQuery.Create(AuditLogView.ApiAnomaly, null, null, string.Empty, string.Empty, nameof(AnomalyKind.Slow), null);

            Assert.Equal((LoginEvent.LockedOut, null, "ops"), (signIn.Event, signIn.Kind, signIn.UserId));
            Assert.Equal((null, AnomalyKind.Slow), (anomaly.Event, anomaly.Kind));
        }

        [Fact]
        [DisplayName("An audit row reads whichever numeric type the provider returns, and leaves missing columns empty")]
        public void AuditLogEntry_Read_ToleratesProviderTypes()
        {
            using var table = new DataTable();
            table.Columns.Add("anomaly_kind", typeof(decimal));
            table.Columns.Add("database_id", typeof(string));
            table.Columns.Add("elapsed_ms", typeof(long));
            table.Rows.Add(2m, "company_acme", DBNull.Value);

            var entry = Assert.Single(AuditLogEntry.Read(table));

            Assert.Equal((AnomalyKind.Timeout, "company_acme", string.Empty, string.Empty), (entry.Kind, entry.Source, entry.ElapsedMs, entry.Company));
            Assert.Null(entry.Event);
            Assert.Empty(AuditLogEntry.Read(null));
        }

        [Fact]
        [DisplayName("A sign-in row keeps its source apart from the method of an API anomaly")]
        public void AuditLogEntry_SignIn_ReadsSourceAndReason()
        {
            using var table = new DataTable();
            table.Columns.Add("source", typeof(string));
            table.Columns.Add("fail_reason", typeof(string));
            table.Rows.Add("System.Login", "Credentials not accepted.");
            table.Rows.Add("System.Logout", DBNull.Value);

            var entries = AuditLogEntry.Read(table);

            Assert.Equal(("System.Login", "Credentials not accepted.", string.Empty), (entries[0].RecordedBy, entries[0].FailReason, entries[0].Source));
            Assert.Equal(("System.Logout", string.Empty), (entries[1].RecordedBy, entries[1].FailReason));
        }

        [Theory]
        [InlineData("*", "*", "*")]
        [InlineData("acme", "Acme Ltd", "acme Acme Ltd")]
        [InlineData("acme", null, "acme")]
        [DisplayName("An audit row names its company once")]
        public void AuditLogEntry_Company_IsNotRepeated(string id, string? name, string expected)
        {
            using var table = new DataTable();
            table.Columns.Add("company_id", typeof(string));
            table.Columns.Add("company_name", typeof(string));
            table.Rows.Add(id, name);

            Assert.Equal(expected, Assert.Single(AuditLogEntry.Read(table)).Company);
        }
    }
}
