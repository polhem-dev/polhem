using System.Data.Common;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Repository.Abstractions.System;

namespace Polhem.Hosting.Database
{
    /// <content>
    /// Linking the detail rows of the framework's company forms to their master, for tables that shipped before the
    /// forms existed and named their master by business id only.
    /// </content>
    internal sealed partial class DatabaseInitializer
    {
        /// <summary>
        /// The detail tables that gained <c>sys_master_rowid</c> after they shipped: the grants and user roles of a role
        /// (1.17), which name the role by <c>role_id</c>.
        /// </summary>
        private static readonly (string Detail, string Master, string MasterIdField)[] s_masterLinks =
        [
            ("st_role_grant", "st_role", "role_id"),
            ("st_user_role", "st_role", "role_id"),
        ];

        /// <summary>
        /// Gives the rows of each <see cref="s_masterLinks"/> table that are not linked to a master the row id of the
        /// role they name. Rows already linked are left as they are, so running it again changes nothing.
        /// </summary>
        /// <remarks>
        /// Runs after every company row has its company, since a row is matched to the master of its own company. A dry
        /// run changes nothing.
        /// </remarks>
        private void LinkDetailRows(DatabaseSettings settings, IReadOnlyCollection<string>? tableNames, bool dryRun, List<string> problems)
        {
            if (dryRun) return;
            var links = s_masterLinks
                .Where(link => tableNames is not { Count: > 0 } || tableNames.Contains(link.Detail, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (links.Count == 0) return;

            foreach (var databaseId in GetCategoryDatabases(settings, DbCategoryIds.Company))
            {
                try
                {
                    LinkDatabase(databaseId, links);
                }
                catch (DbException ex)
                {
                    problems.Add($"Could not link the role details of {databaseId} to their role: {ex.Message}");
                }
                catch (KeyNotFoundException ex)
                {
                    problems.Add($"Could not link the role details of {databaseId} to their role: {ex.Message}");
                }
            }
        }

        private void LinkDatabase(string databaseId, List<(string Detail, string Master, string MasterIdField)> links)
        {
            var databaseType = _connectionManager.GetConnectionInfo(databaseId).DatabaseType;
            var schemaProvider = DbDialectRegistry.Get(databaseType).CreateTableSchemaProvider(databaseId, _connectionManager);
            var repository = _repositoryFactory.Value.Create<IDetailRowLinkRepository>();
            foreach (var (detail, master, masterIdField) in links)
            {
                // A table that failed to upgrade is reported on its own; without the link column there is nothing to fill.
                var actual = schemaProvider.GetTableSchema(detail);
                if (actual is null || !actual.Fields!.Contains(SysFields.MasterRowId)) continue;
                if (schemaProvider.GetTableSchema(master) is null) continue;
                repository.LinkUnlinkedRows(databaseId, detail, master, masterIdField);
            }
        }
    }
}
