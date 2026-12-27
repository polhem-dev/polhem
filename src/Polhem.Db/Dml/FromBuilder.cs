using System.Globalization;
using System.Text;
using Polhem.Definition;
using Polhem.Definition.Database;

namespace Polhem.Db.Dml
{
    /// <summary>
    /// Builds the SQL FROM clause, including any JOIN statements.
    /// </summary>
    public sealed class FromBuilder
    {
        private readonly DatabaseType _databaseType;

        /// <summary>
        /// Initializes a new instance of <see cref="FromBuilder"/>.
        /// </summary>
        /// <param name="databaseType">The database type.</param>
        public FromBuilder(DatabaseType databaseType)
        {
            _databaseType = databaseType;
        }

        /// <summary>
        /// Builds the FROM clause, including any JOIN statements.
        /// </summary>
        /// <param name="mainTableName">The main table name.</param>
        /// <param name="joins">The collection of table JOIN relationships.</param>
        /// <returns>The FROM clause string.</returns>
        public string Build(string mainTableName, TableJoinCollection joins)
        {
            var sb = new StringBuilder();
            sb.Append(CultureInfo.InvariantCulture, $"FROM {QuoteIdentifier(mainTableName)} A");

            if (joins == null || joins.Count == 0)
                return sb.ToString();

            // Ordinal ordering keeps the generated SQL deterministic. `RightAlias` is an
            // identifier, and a culture-aware sort would emit a different JOIN order under
            // a different regional setting, which also defeats plan caching.
            var joinList = joins.OrderBy(j => j.RightAlias, StringComparer.Ordinal);
            foreach (var join in joinList)
            {
                var joinKeyword = join.JoinType.ToString().ToUpperInvariant() + " JOIN";
                sb.AppendLine();
                sb.Append(CultureInfo.InvariantCulture, $"{joinKeyword} {QuoteIdentifier(join.RightTable)} {join.RightAlias} ON {join.LeftAlias}.{QuoteIdentifier(join.LeftField)} = {join.RightAlias}.{QuoteIdentifier(join.RightField)}");
                if (join.MatchCompany)
                {
                    string companyColumn = QuoteIdentifier(SysFields.CompanyId);
                    string sameCompany = $"{join.RightAlias}.{companyColumn} = A.{companyColumn}";
                    string? groupAccount = join.GroupAccounts switch
                    {
                        GroupAccountJoin.Granted => GrantExists(join.RightAlias, companyColumn),
                        GroupAccountJoin.Projected => IsProjection(join.RightAlias),
                        _ => null,
                    };
                    sb.Append(CultureInfo.InvariantCulture, $" AND {(groupAccount is null ? sameCompany : $"({sameCompany} OR {groupAccount})")}");
                }
            }
            return sb.ToString();
        }

        // The alias is longer than any the joins are given, so it cannot hide one of them.
        private string GrantExists(string accountAlias, string companyColumn)
            => $"EXISTS (SELECT 1 FROM {QuoteIdentifier("st_user_access")} acc_grant " +
               $"WHERE acc_grant.{QuoteIdentifier("user_rowid")} = {accountAlias}.{QuoteIdentifier(SysFields.RowId)} " +
               $"AND acc_grant.{companyColumn} = A.{companyColumn})";

        // PostgreSQL alone has a boolean type that does not compare with a number.
        private string IsProjection(string accountAlias)
            => $"{accountAlias}.{QuoteIdentifier(ProtectedFields.Projection)} = {(_databaseType == DatabaseType.PostgreSQL ? "TRUE" : "1")}";

        private string QuoteIdentifier(string identifier)
        {
            return _databaseType.QuoteIdentifier(identifier);
        }
    }
}
