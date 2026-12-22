using Polhem.Definition.Settings;
using Polhem.Definition.Collections;
using Polhem.Business.Attributes;
using Polhem.Repository.Abstractions.Factories;
using Polhem.Repository.Abstractions.System;
using Polhem.Definition.Security;

namespace Polhem.Business.System
{
    /// <summary>
    /// Custom method handler for system-level business logic objects.
    /// </summary>
    internal class SystemExecFuncHandler : IExecFuncHandler
    {
        private readonly IRepositoryFactory _repositoryFactory;
        private readonly Action _requireDatabaseManagement;

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="SystemExecFuncHandler"/> class.
        /// </summary>
        /// <param name="accessToken">The access token.</param>
        /// <param name="repositoryFactory">Factory that builds framework repositories on demand.</param>
        /// <param name="requireDatabaseManagement">Throws when the caller may not manage the deployment's databases.</param>
        public SystemExecFuncHandler(Guid accessToken, IRepositoryFactory repositoryFactory, Action requireDatabaseManagement)
        {
            AccessToken = accessToken;
            _repositoryFactory = repositoryFactory ?? throw new ArgumentNullException(nameof(repositoryFactory));
            _requireDatabaseManagement = requireDatabaseManagement ?? throw new ArgumentNullException(nameof(requireDatabaseManagement));
        }

        #endregion

        /// <summary>
        /// Gets or sets the access token.
        /// </summary>
        public Guid AccessToken { get; private set; }

        /// <summary>
        /// A hello test method.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <param name="result">The output result.</param>
        [ExecFuncAccessControl(ApiAccessRequirement.Anonymous)]
        public static void Hello(ExecFuncArgs args, ExecFuncResult result)
        {
            result.Parameters.Add("Hello", "Hello system-level BusinessObject");
        }

        /// <summary>
        /// Upgrades the table schema for the specified table.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <param name="result">The output result.</param>
        /// <remarks>
        /// WARNING: local calls only. The caller names the target `DatabaseId`, and an upgrade that
        /// cannot be expressed as an ALTER falls back to rebuilding the table — create a temporary
        /// copy, drop the original, rename. Authentication alone is not an adequate gate for a
        /// destructive operation against a caller-chosen database.
        /// A local call that carries an access token also needs a signed-in operator's session, because a front end hosting
        /// the backend makes local calls for the users of a company.
        /// </remarks>
        [ExecFuncAccessControl(ApiAccessRequirement.Authenticated, LocalOnly = true)]
        public void UpgradeTableSchema(ExecFuncArgs args, ExecFuncResult result)
        {
            _requireDatabaseManagement();

            string databaseId = args.Parameters.GetValue<string>("DatabaseId");
            string categoryId = args.Parameters.GetValue<string>("CategoryId");
            string tableName = args.Parameters.GetValue<string>("TableName");

            var repo = _repositoryFactory.Create<IDatabaseRepository>();
            bool upgraded = repo.UpgradeTableSchema(databaseId, categoryId, tableName);
            result.Parameters.Add("Upgraded", upgraded);
        }

        /// <summary>
        /// Tests the database connection.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        /// <param name="result">The output result.</param>
        /// <remarks>
        /// WARNING: local calls only. The supplied `DatabaseItem` can carry a complete connection
        /// string, so a remote caller would be able to make the server open an outbound connection to
        /// any host and port it names, and to substitute values into the server's own connection
        /// string. Both are server-side reach that authentication does not constrain.
        /// A local call that carries an access token also needs a signed-in operator's session, because a front end hosting
        /// the backend makes local calls for the users of a company.
        /// </remarks>
        [ExecFuncAccessControl(ApiAccessRequirement.Authenticated, LocalOnly = true)]
        public void TestConnection(ExecFuncArgs args, ExecFuncResult result)
        {
            _requireDatabaseManagement();

            var item = args.Parameters.GetValue<DatabaseItem>("DatabaseItem");

            var repo = _repositoryFactory.Create<IDatabaseRepository>();
            repo.TestConnection(item);
        }

    }
}
