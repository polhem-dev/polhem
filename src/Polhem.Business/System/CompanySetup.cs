using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.Business.System
{
    /// <summary>
    /// The rules for setting up a company and its first administrator, which the operator console's
    /// <see cref="SystemBusinessObject.AddCompany"/> and the host's <c>db seed-admin</c> command share.
    /// </summary>
    internal static class CompanySetup
    {
        // Column widths of the framework's st_user and st_company definitions; the login id's is
        // `UserInfo.UserIdMaxLength`. A longer value would be truncated or refused by the engine, which is a worse
        // message than one that names the limit.
        internal const int UserNameMaxLength = 20;
        internal const int CompanyNameMaxLength = 50;

        /// <summary>The currency of a new company whose creator names none.</summary>
        internal const string DefaultCurrency = "USD";

        /// <summary>The id of the role that holds every action of every permission model.</summary>
        internal const string AdministratorRoleId = "Administrator";

        /// <summary>
        /// Returns the company databases a new company may use.
        /// </summary>
        /// <param name="companyDatabases">The database items of the company category.</param>
        /// <param name="companies">The companies that exist, enabled or not.</param>
        /// <param name="group">The group the server runs.</param>
        /// <remarks>
        /// All of them when there is no group. A group in single mode uses the head company's database, or, before the head
        /// company exists, the one its companies already use; in multiple mode, a database no company uses. A company
        /// added elsewhere would keep the host from starting again.
        /// </remarks>
        internal static IReadOnlyList<string> GetAvailableDatabases(
            IReadOnlyList<string> companyDatabases, IReadOnlyCollection<CompanySummary> companies, GroupDeployment group)
        {
            var used = companies.Select(company => company.CompanyDatabaseId).ToHashSet(StringComparer.OrdinalIgnoreCase);
            switch (group.DatabaseMode)
            {
                case GroupDatabaseMode.Single:
                    var head = companies.FirstOrDefault(company => group.IsHeadCompany(company.CompanyId));
                    if (head is not null)
                        return [.. companyDatabases.Where(id => string.Equals(id, head.CompanyDatabaseId, StringComparison.OrdinalIgnoreCase))];
                    return used.Count == 0 ? companyDatabases : [.. companyDatabases.Where(used.Contains)];
                case GroupDatabaseMode.Multiple:
                    return [.. companyDatabases.Where(id => !used.Contains(id))];
                default:
                    return companyDatabases;
            }
        }

        /// <summary>
        /// Returns whether a currency may be a company's default: listed in the currency settings, or any when the
        /// deployment has none.
        /// </summary>
        /// <param name="defineAccess">Reads the currency settings.</param>
        /// <param name="currencyCode">The ISO 4217 alpha-3 code.</param>
        internal static bool IsUsableCurrency(IDefineAccess defineAccess, string currencyCode)
        {
            try
            {
                var currencies = defineAccess.GetCurrencySettings();
                return currencies.Count == 0 || currencies.Find(currencyCode) is not null;
            }
            catch (DefinitionNotFoundException)
            {
                // A deployment without its own currency file has nothing to check the code against.
                return true;
            }
        }

        /// <summary>
        /// Returns every action of every model the definitions compose, each with the <see cref="ScopeStrategy.All"/>
        /// scope: the grants of the administrator role.
        /// </summary>
        /// <param name="defineAccess">Reads the program registry and the permission models.</param>
        /// <remarks>
        /// The models are the ones <see cref="ComposedPermissionModels.Compose"/> builds from the registry and the
        /// <see cref="PermissionModels"/> definition, implicit models included. A company's own models live in its
        /// database and are not read here: a role editor grants them.
        /// </remarks>
        internal static List<RoleGrantRow> ComposeAdministratorGrants(IDefineAccess defineAccess)
        {
            var programs = ReadOrEmpty(defineAccess.GetProgramSettings, () => new ProgramSettings());
            var definition = ReadOrEmpty(defineAccess.GetPermissionModels, () => new PermissionModels());
            var composed = ComposedPermissionModels.Compose(programs, definition, null);

            var grants = new List<RoleGrantRow>();
            foreach (var model in composed.Models.Models ?? [])
            {
                var actions = model.Actions;
                foreach (var action in Enum.GetValues<PermissionActions>())
                {
                    if (action != PermissionActions.None && actions.HasFlag(action))
                        grants.Add(new RoleGrantRow(AdministratorRoleId, model.ModelId, action, ScopeStrategy.All));
                }
            }
            return grants;
        }

        private static T ReadOrEmpty<T>(Func<T?> read, Func<T> empty) where T : class
        {
            try
            {
                return read() ?? empty();
            }
            catch (FileNotFoundException)
            {
                return empty();
            }
        }
    }
}
