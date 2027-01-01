namespace Polhem.Definition
{
    /// <summary>
    /// Action name constants for the SystemObject.
    /// </summary>
    public static class SystemActions
    {
        /// <summary>
        /// Ping method — tests whether the API service is available. Data encoding is not enabled for this method.
        /// </summary>
        public const string Ping = "Ping";
        /// <summary>
        /// Gets common configuration parameters and environment settings. Data encoding is not enabled for this method.
        /// </summary>
        public const string GetCommonConfiguration = "GetCommonConfiguration";
        /// <summary>
        /// Signs in to a company and binds the new session to it. Encryption is not enabled for this method.
        /// </summary>
        public const string Login = "Login";
        /// <summary>
        /// Signs a deployment operator in with an operator account (<c>st_operator</c>); the session enters no
        /// company. Encryption is not enabled for this method.
        /// </summary>
        public const string OperatorLogin = "OperatorLogin";
        /// <summary>
        /// Changes the signed-in operator's own password.
        /// </summary>
        public const string ChangeOperatorPassword = "ChangeOperatorPassword";
        /// <summary>
        /// Creates an operator account. Restricted to local calls.
        /// </summary>
        public const string AddOperator = "AddOperator";
        /// <summary>
        /// Disables an operator account and ends its sessions. Restricted to local calls.
        /// </summary>
        public const string DisableOperator = "DisableOperator";
        /// <summary>
        /// Sets a new password on an operator account and enables it. Restricted to local calls.
        /// </summary>
        public const string ResetOperatorPassword = "ResetOperatorPassword";

        /// <summary>
        /// Lists the external identity providers an operator can sign in with.
        /// </summary>
        public const string ListSignInProviders = "ListSignInProviders";

        /// <summary>
        /// Signs a deployment operator in with the one-time code of an external sign-in.
        /// </summary>
        public const string OperatorExternalLogin = "OperatorExternalLogin";

        /// <summary>
        /// Links an external identity to the operator account whose password is given, and signs in.
        /// </summary>
        public const string LinkOperatorIdentity = "LinkOperatorIdentity";

        /// <summary>
        /// Lists the external identities linked to the signed-in operator's account.
        /// </summary>
        public const string ListOperatorIdentities = "ListOperatorIdentities";

        /// <summary>
        /// Unlinks an external identity from the signed-in operator's account.
        /// </summary>
        public const string UnlinkOperatorIdentity = "UnlinkOperatorIdentity";

        /// <summary>
        /// Lists the external identity providers of the operators, disabled ones included.
        /// </summary>
        public const string ListIdentityProviders = "ListIdentityProviders";

        /// <summary>
        /// Adds an external identity provider or changes its settings.
        /// </summary>
        public const string SaveIdentityProvider = "SaveIdentityProvider";

        /// <summary>
        /// Enables or disables an external identity provider.
        /// </summary>
        public const string SetIdentityProviderEnabled = "SetIdentityProviderEnabled";

        /// <summary>
        /// Reads a provider's discovery document and compares its issuer with the address.
        /// </summary>
        public const string TestIdentityProvider = "TestIdentityProvider";

        /// <summary>
        /// Lists the external identities linked to an operator account. Local calls only.
        /// </summary>
        public const string GetOperatorIdentities = "GetOperatorIdentities";

        /// <summary>
        /// Unlinks every external identity of an operator account. Local calls only.
        /// </summary>
        public const string UnlinkOperatorIdentities = "UnlinkOperatorIdentities";
        /// <summary>
        /// Destroys the current session.
        /// </summary>
        public const string Logout = "Logout";
        /// <summary>
        /// Creates a session. Data encoding is not enabled for this method.
        /// </summary>
        public const string CreateSession = "CreateSession";
        /// <summary>
        /// Gets definition data.
        /// </summary>
        public const string GetDefine = "GetDefine";
        /// <summary>
        /// Gets a form schema as a typed JSON-friendly object (sibling to
        /// <see cref="GetDefine"/>; intended for JS / TypeScript frontends that
        /// prefer JSON over the XML envelope <see cref="GetDefine"/> returns).
        /// </summary>
        public const string GetFormSchema = "GetFormSchema";
        /// <summary>
        /// Gets a form layout as a typed JSON-friendly object (intended for
        /// JS / TypeScript frontends that need to render schema-driven UI).
        /// </summary>
        public const string GetFormLayout = "GetFormLayout";

        /// <summary>
        /// Gets the tenant customization layer of a form layout definition. Which tenant is
        /// decided by the session, never by the caller.
        /// </summary>
        public const string GetCustomizeFormLayout = "GetCustomizeFormLayout";

        /// <summary>
        /// Gets the current company's department tree (per-company organisation hierarchy,
        /// JSON-friendly for frontends).
        /// </summary>
        public const string GetDepartmentTree = "GetDepartmentTree";
        /// <summary>
        /// Changes the signed-in company account's own password.
        /// </summary>
        public const string ChangePassword = "ChangePassword";
        /// <summary>
        /// Gets a language resource (localized text and enum entries for one
        /// namespace × one language) as a typed JSON-friendly object; intended
        /// for JS / TypeScript frontends consuming localized UI text.
        /// </summary>
        public const string GetLanguage = "GetLanguage";

        /// <summary>
        /// Gets the tenant customization layer of a language resource. Which tenant is decided
        /// by the session, never by the caller.
        /// </summary>
        public const string GetCustomizeLanguage = "GetCustomizeLanguage";
        /// <summary>
        /// Saves definition data.
        /// </summary>
        public const string SaveDefine = "SaveDefine";
        /// <summary>
        /// Issues a new API key and returns the plaintext key once.
        /// </summary>
        public const string CreateApiKey = "CreateApiKey";
        /// <summary>
        /// Lists the issued API keys, without any credential material.
        /// </summary>
        public const string ListApiKeys = "ListApiKeys";
        /// <summary>
        /// Enables or disables an issued API key.
        /// </summary>
        public const string SetApiKeyEnabled = "SetApiKeyEnabled";
        /// <summary>
        /// Sets or clears an issued API key's expiry.
        /// </summary>
        public const string SetApiKeyExpiry = "SetApiKeyExpiry";
        /// <summary>
        /// Lists the companies, enabled and disabled alike, with the databases a new one may use.
        /// </summary>
        public const string ListCompanies = "ListCompanies";
        /// <summary>
        /// Adds a company with its first administrator.
        /// </summary>
        public const string AddCompany = "AddCompany";
        /// <summary>
        /// Changes a company's name.
        /// </summary>
        public const string RenameCompany = "RenameCompany";
        /// <summary>
        /// Enables or disables a company; disabling ends its sessions.
        /// </summary>
        public const string SetCompanyEnabled = "SetCompanyEnabled";
        /// <summary>
        /// Lists the tenants with their head company and how many companies each has.
        /// </summary>
        public const string ListTenants = "ListTenants";
        /// <summary>
        /// Adds a tenant without companies.
        /// </summary>
        public const string AddTenant = "AddTenant";
        /// <summary>
        /// Changes a tenant's name.
        /// </summary>
        public const string RenameTenant = "RenameTenant";
        /// <summary>
        /// Names the head company of a tenant, which makes its companies a group, or none.
        /// </summary>
        public const string SetTenantHeadCompany = "SetTenantHeadCompany";
        /// <summary>
        /// Moves a company to another tenant.
        /// </summary>
        public const string SetCompanyTenant = "SetCompanyTenant";

        /// <summary>Reads one tenant's business plugin bindings.</summary>
        public const string GetCustomizePluginSettings = "GetCustomizePluginSettings";

        /// <summary>Stores one tenant's business plugin bindings.</summary>
        public const string SaveCustomizePluginSettings = "SaveCustomizePluginSettings";
        /// <summary>
        /// Executes a custom function.
        /// </summary>
        public const string ExecFunc = "ExecFunc";
        /// <summary>
        /// Executes a custom function with anonymous access.
        /// </summary>
        public const string ExecFuncAnonymous = "ExecFuncAnonymous";
    }
}
