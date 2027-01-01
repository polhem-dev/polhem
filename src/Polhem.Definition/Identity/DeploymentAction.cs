namespace Polhem.Definition.Identity
{
    /// <summary>
    /// An operation on a deployment-level asset — one that belongs to the installation rather than
    /// to any single company.
    /// </summary>
    /// <remarks>
    /// Deliberately a separate axis from <see cref="Settings.PermissionActions"/>, which is company-scoped:
    /// company roles live in each company's own database, so granting a company administrator any
    /// say over installation-wide assets would let one tenant act for all of them.
    /// <para>
    /// The enumeration lists only the actions the framework performs. Carrying the action in the
    /// signature is the point — a later split into finer grants changes only
    /// <see cref="IDeploymentAuthorizationService"/> implementations, not their callers.
    /// </para>
    /// </remarks>
    public enum DeploymentAction
    {
        /// <summary>
        /// No action: the default value of an unset field.
        /// </summary>
        None = 0,

        /// <summary>
        /// Issue, revoke or inspect API keys (<c>st_api_key</c>).
        /// </summary>
        ManageApiKey = 1,

        /// <summary>
        /// Read the database anomaly log (<c>st_log_anomaly_db</c>). It carries no company and records
        /// every tenant's database ids, SQL command templates and provider error messages, so it is an
        /// installation-wide view rather than part of any one company's audit trail.
        /// </summary>
        ReadDbAnomalyLog = 2,

        /// <summary>
        /// Read the sign-in log (<c>st_log_login</c>) and the API anomaly log (<c>st_log_anomaly_api</c>) of every
        /// company, and the list of companies to filter them by. The change and access logs hold the companies'
        /// business data and are not part of it: no deployment action opens them.
        /// </summary>
        ReadCrossCompanyLog = 3,

        /// <summary>
        /// Create, disable or reset operator accounts (<c>st_operator</c>). Only an in-process call can hold it; a remote
        /// call is refused whatever it carries.
        /// </summary>
        ManageOperator = 4,

        /// <summary>
        /// Save any definition, read the ones no client is served (the server settings among them), and read or save a
        /// tenant's plugin bindings. Only an in-process call can hold it; a remote call is refused
        /// whatever it carries.
        /// </summary>
        ManageDefinition = 5,

        /// <summary>
        /// Upgrade a table or test a connection through the system functions <c>UpgradeTableSchema</c> and
        /// <c>TestConnection</c>. Only an in-process call can hold it; a remote call is refused
        /// whatever it carries.
        /// </summary>
        ManageDatabase = 6,

        /// <summary>
        /// List, add, rename, disable or enable companies (<c>st_company</c>), set up a new company's first administrator,
        /// and manage the tenants (<c>st_tenant</c>) the companies belong to.
        /// </summary>
        ManageCompany = 7,

        /// <summary>
        /// List, save, disable, enable or test the external identity providers the operators sign in with
        /// (<c>st_identity_provider</c>).
        /// </summary>
        ManageIdentityProvider = 8
    }
}
