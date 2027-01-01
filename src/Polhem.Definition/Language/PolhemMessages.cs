namespace Polhem.Definition.Language
{
    /// <summary>
    /// The language keys of the framework's own user-facing messages — sign-in, session, company,
    /// permission and concurrency failures — in the language namespace <see cref="Namespace"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A throw site passes one of these keys with the English text to an exception that implements
    /// <see cref="Polhem.Core.Exceptions.ILocalizableMessage"/>; the JSON-RPC server then resolves
    /// the key in the session's culture. Translations are looked up in the host's own
    /// language resource of that namespace first, then in the ones shipped inside the framework
    /// (<see cref="FrameworkLanguageService"/>); the English text is the fall-back.
    /// </para>
    /// <para>
    /// Messages meant for developers — a malformed request, a missing argument, a plugin that
    /// cannot be loaded — carry no key and stay English. <c>PolhemTextResourceTests</c> checks that
    /// every key here has a shipped translation and that the translations name no key that is not
    /// here.
    /// </para>
    /// </remarks>
    public static class PolhemMessages
    {
        /// <summary>The language namespace of the framework's messages.</summary>
        public const string Namespace = nameof(PolhemMessages);

        /// <summary>
        /// The account is locked after too many failed sign-ins, or too many sign-ins to it are being verified at once.
        /// </summary>
        public const string LoginAccountLocked = Namespace + ".Login.AccountLocked";
        /// <summary>The user id or password is wrong.</summary>
        public const string LoginInvalidCredentials = Namespace + ".Login.InvalidCredentials";

        /// <summary>The operation is open to a signed-in deployment operator only.</summary>
        public const string OperatorSessionRequired = Namespace + ".Operator.SessionRequired";
        /// <summary>An external sign-in was not accepted; the reason is in the sign-in log only.</summary>
        public const string ExternalSignInRefused = Namespace + ".ExternalSignIn.Refused";
        /// <summary>The request to link an external identity is no longer valid.</summary>
        public const string ExternalSignInLinkExpired = Namespace + ".ExternalSignIn.LinkExpired";
        /// <summary>The operator has no such linked identity.</summary>
        public const string OperatorIdentityNotFound = Namespace + ".OperatorIdentity.NotFound";
        /// <summary>A new identity provider's id is not acceptable; argument 0 is the maximum length.</summary>
        public const string IdentityProviderInvalidId = Namespace + ".IdentityProvider.InvalidId";
        /// <summary>An identity provider's name is blank or too long; argument 0 is the maximum length.</summary>
        public const string IdentityProviderNameInvalid = Namespace + ".IdentityProvider.NameInvalid";
        /// <summary>The address is not acceptable for the kind of identity provider.</summary>
        public const string IdentityProviderIssuerInvalid = Namespace + ".IdentityProvider.IssuerInvalid";
        /// <summary>A client id is blank or too long; argument 0 is the maximum length.</summary>
        public const string IdentityProviderClientIdInvalid = Namespace + ".IdentityProvider.ClientIdInvalid";
        /// <summary>A client secret is missing, too long or not ASCII, or has to be entered again because the address changed; argument 0 is the maximum length.</summary>
        public const string IdentityProviderSecretRequired = Namespace + ".IdentityProvider.SecretRequired";
        /// <summary>The deployment has no configuration encryption key, so it cannot store a client secret.</summary>
        public const string IdentityProviderKeyMissing = Namespace + ".IdentityProvider.KeyMissing";
        /// <summary>No identity provider has the id; argument 0 is the id.</summary>
        public const string IdentityProviderNotFound = Namespace + ".IdentityProvider.NotFound";
        /// <summary>An identity provider with the id already exists; argument 0 is the id.</summary>
        public const string IdentityProviderAlreadyExists = Namespace + ".IdentityProvider.AlreadyExists";
        /// <summary>Someone else changed the identity provider meanwhile.</summary>
        public const string IdentityProviderChanged = Namespace + ".IdentityProvider.Changed";

        /// <summary>The current password given to change one's own password is wrong.</summary>
        public const string PasswordIncorrect = Namespace + ".Password.Incorrect";
        /// <summary>A new password is too short or too long; arguments are the minimum and maximum length.</summary>
        public const string PasswordLength = Namespace + ".Password.Length";

        /// <summary>A call that needs a session carried no access token.</summary>
        public const string SessionAccessTokenRequired = Namespace + ".Session.AccessTokenRequired";
        /// <summary>The access token is missing or not valid.</summary>
        public const string SessionAccessTokenInvalid = Namespace + ".Session.AccessTokenInvalid";
        /// <summary>No session, or no session key, exists for the access token.</summary>
        public const string SessionNotFound = Namespace + ".Session.NotFound";
        /// <summary>The session has expired.</summary>
        public const string SessionExpired = Namespace + ".Session.Expired";
        /// <summary>An executable function requires a signed-in caller; argument 0 is the function id.</summary>
        public const string FuncAuthenticationRequired = Namespace + ".Func.AuthenticationRequired";

        /// <summary>The user may not work in the requested company.</summary>
        public const string CompanyAccessDenied = Namespace + ".Company.AccessDenied";
        /// <summary>The call needs a company and the session has none.</summary>
        public const string CompanyNotEntered = Namespace + ".Company.NotEntered";
        /// <summary>The session's company information cannot be read.</summary>
        public const string CompanyInfoUnavailable = Namespace + ".Company.InfoUnavailable";

        /// <summary>A new company's id is not acceptable; argument 0 is the maximum length.</summary>
        public const string CompanyInvalidId = Namespace + ".Company.InvalidId";
        /// <summary>A company name is blank or too long; argument 0 is the maximum length.</summary>
        public const string CompanyNameInvalid = Namespace + ".Company.NameInvalid";
        /// <summary>A company with the id already exists; argument 0 is the company id.</summary>
        public const string CompanyAlreadyExists = Namespace + ".Company.AlreadyExists";
        /// <summary>No company has the id; argument 0 is the company id.</summary>
        public const string CompanyNotFound = Namespace + ".Company.NotFound";
        /// <summary>A new company cannot use the database; argument 0 is the database id.</summary>
        public const string CompanyDatabaseNotAvailable = Namespace + ".Company.DatabaseNotAvailable";
        /// <summary>
        /// The database holds accounts under the id of a company that does not exist; arguments are the database id and the
        /// company id.
        /// </summary>
        public const string CompanyDatabaseHoldsAccounts = Namespace + ".Company.DatabaseHoldsAccounts";
        /// <summary>The currency a new company uses is not in the currency settings; argument 0 is its code.</summary>
        public const string CompanyCurrencyNotListed = Namespace + ".Company.CurrencyNotListed";
        /// <summary>The first administrator's login id is blank or too long; argument 0 is the maximum length.</summary>
        public const string CompanyAdministratorIdInvalid = Namespace + ".Company.AdministratorIdInvalid";
        /// <summary>The first administrator's name is too long; argument 0 is the maximum length.</summary>
        public const string CompanyAdministratorNameTooLong = Namespace + ".Company.AdministratorNameTooLong";

        /// <summary>A new tenant's id is not acceptable; argument 0 is the maximum length.</summary>
        public const string TenantInvalidId = Namespace + ".Tenant.InvalidId";
        /// <summary>A tenant name is blank or too long; argument 0 is the maximum length.</summary>
        public const string TenantNameInvalid = Namespace + ".Tenant.NameInvalid";
        /// <summary>A tenant with the id already exists; argument 0 is the tenant id.</summary>
        public const string TenantAlreadyExists = Namespace + ".Tenant.AlreadyExists";
        /// <summary>No tenant has the id; argument 0 is the tenant id.</summary>
        public const string TenantNotFound = Namespace + ".Tenant.NotFound";
        /// <summary>A company is added without naming its tenant in a deployment that serves several.</summary>
        public const string TenantRequired = Namespace + ".Tenant.Required";
        /// <summary>The deployment serves one organization, so it takes no other tenant.</summary>
        public const string TenantSingleOnly = Namespace + ".Tenant.SingleOnly";
        /// <summary>The company to become head company belongs to another tenant; arguments are the company id and the tenant id.</summary>
        public const string TenantCompanyNotInTenant = Namespace + ".Tenant.CompanyNotInTenant";
        /// <summary>The company is the head company of its tenant, so it cannot leave it; argument 0 is the company id.</summary>
        public const string TenantCompanyIsHead = Namespace + ".Tenant.CompanyIsHead";
        /// <summary>Accounts of a head company are granted to other companies, so the change is refused.</summary>
        public const string TenantGrantsExist = Namespace + ".Tenant.GrantsExist";
        /// <summary>The database of a head company does not answer, so its grants cannot be checked.</summary>
        public const string TenantHeadUnavailable = Namespace + ".Tenant.HeadUnavailable";

        /// <summary>The action is not granted; arguments are the action and the permission model.</summary>
        public const string PermissionDenied = Namespace + ".Permission.Denied";
        /// <summary>A detail save lacks its master row; arguments are the master table and the model.</summary>
        public const string PermissionMasterRowMissing = Namespace + ".Permission.MasterRowMissing";
        /// <summary>A saved record would leave the caller's scope; arguments are the action and the model.</summary>
        public const string PermissionSavedRecordOutOfScope = Namespace + ".Permission.SavedRecordOutOfScope";
        /// <summary>A record is outside the caller's scope; arguments are the action and the model.</summary>
        public const string PermissionRecordOutOfScope = Namespace + ".Permission.RecordOutOfScope";
        /// <summary>A row changes its key; arguments are the table, the key field and the model.</summary>
        public const string PermissionRowKeyChanged = Namespace + ".Permission.RowKeyChanged";
        /// <summary>A detail row belongs to a record the save does not carry; arguments are the table and the model.</summary>
        public const string PermissionDetailOutOfScope = Namespace + ".Permission.DetailOutOfScope";

        /// <summary>Someone else changed or deleted the record while it was open.</summary>
        public const string SaveConcurrencyConflict = Namespace + ".Save.ConcurrencyConflict";
        /// <summary>A required master field is empty; argument 0 is the field caption.</summary>
        public const string SaveFieldRequired = Namespace + ".Save.FieldRequired";
        /// <summary>A required detail field is empty; arguments are the field caption and the table name.</summary>
        public const string SaveDetailFieldRequired = Namespace + ".Save.DetailFieldRequired";
        /// <summary>
        /// A save changes detail rows a master total or rule reads without carrying the master row; arguments are the
        /// master table and the detail table.
        /// </summary>
        public const string SaveMasterRowMissing = Namespace + ".Save.MasterRowMissing";
        /// <summary>
        /// A save of a form whose totals or rules aggregate a detail table carries more than one record; arguments are
        /// the master table and the detail table.
        /// </summary>
        public const string SaveOneRecordRequired = Namespace + ".Save.OneRecordRequired";
        /// <summary>
        /// A save carries a row of a detail table the totals or rules aggregate that has no row id or does not belong
        /// to the record it carries; arguments are the detail table and the master table.
        /// </summary>
        public const string SaveDetailRecordMismatch = Namespace + ".Save.DetailRecordMismatch";
        /// <summary>
        /// A save of a form whose totals or rules aggregate a detail table changes the row id of a row; arguments are
        /// the table and the key field.
        /// </summary>
        public const string SaveRowKeyChanged = Namespace + ".Save.RowKeyChanged";

        /// <summary>The caller may not read the audit log.</summary>
        public const string AuditLogReadDenied = Namespace + ".AuditLog.ReadDenied";
        /// <summary>The caller may not read the database anomaly log.</summary>
        public const string AuditLogAnomalyReadDenied = Namespace + ".AuditLog.AnomalyReadDenied";
        /// <summary>The requested change record does not exist.</summary>
        public const string AuditLogChangeNotFound = Namespace + ".AuditLog.ChangeNotFound";

        /// <summary>A save changes the id of a saved permission model.</summary>
        public const string PermissionModelIdChanged = Namespace + ".PermissionModel.IdChanged";
        /// <summary>A rule of a permission model names no action, several, or one that does not exist.</summary>
        public const string PermissionModelRuleInvalidAction = Namespace + ".PermissionModel.RuleInvalidAction";
        /// <summary>A permission model lists an action twice; the argument is the action.</summary>
        public const string PermissionModelRuleDuplicated = Namespace + ".PermissionModel.RuleDuplicated";
        /// <summary>A member of a permission model is not a registered function; the argument is the ProgId.</summary>
        public const string PermissionModelMemberNotRegistered = Namespace + ".PermissionModel.MemberNotRegistered";
        /// <summary>A permission model lists a function twice; the argument is the ProgId.</summary>
        public const string PermissionModelMemberDuplicated = Namespace + ".PermissionModel.MemberDuplicated";
        /// <summary>
        /// A member of a permission model belongs to another of the company's models; arguments are the ProgId and
        /// the other model's id.
        /// </summary>
        public const string PermissionModelMemberInOtherModel = Namespace + ".PermissionModel.MemberInOtherModel";
        /// <summary>
        /// A member of a permission model offers actions the model does not grant; arguments are the ProgId and the
        /// actions.
        /// </summary>
        public const string PermissionModelActionsUncovered = Namespace + ".PermissionModel.ActionsUncovered";

        /// <summary>A save changes the id of a saved role.</summary>
        public const string RoleIdChanged = Namespace + ".Role.IdChanged";
        /// <summary>A grant names a permission model the company does not have; the argument is the model id.</summary>
        public const string RoleGrantModelUnknown = Namespace + ".Role.GrantModelUnknown";
        /// <summary>A grant names no action, several, or one that does not exist.</summary>
        public const string RoleGrantInvalidAction = Namespace + ".Role.GrantInvalidAction";
        /// <summary>A grant names an action its permission model cannot grant; arguments are the model id and the action.</summary>
        public const string RoleGrantActionNotGranted = Namespace + ".Role.GrantActionNotGranted";
        /// <summary>A role grants the same action of a permission model twice; arguments are the model id and the action.</summary>
        public const string RoleGrantDuplicated = Namespace + ".Role.GrantDuplicated";
        /// <summary>A user of a role does not exist or cannot sign in to the company; the argument is the user id.</summary>
        public const string RoleUserUnknown = Namespace + ".Role.UserUnknown";
        /// <summary>A role lists a user twice; the argument is the user id.</summary>
        public const string RoleUserDuplicated = Namespace + ".Role.UserDuplicated";

        /// <summary>A save or a call names an account that the company does not maintain.</summary>
        public const string UserNotMaintained = Namespace + ".User.NotMaintained";
        /// <summary>An account cannot be deleted, only disabled.</summary>
        public const string UserDeleteRefused = Namespace + ".User.DeleteRefused";
        /// <summary>A save changes the login id of a saved account.</summary>
        public const string UserIdChanged = Namespace + ".User.IdChanged";
        /// <summary>A new account has a login id that is taken; the argument is the login id.</summary>
        public const string UserIdDuplicated = Namespace + ".User.IdDuplicated";
        /// <summary>The caller disables their own account.</summary>
        public const string UserDisablesSelf = Namespace + ".User.DisablesSelf";
        /// <summary>An account names a time zone that does not exist; the argument is the time zone id.</summary>
        public const string UserTimeZoneUnknown = Namespace + ".User.TimeZoneUnknown";
        /// <summary>The signed-in account cannot change its password in this company.</summary>
        public const string UserPasswordNotChangeable = Namespace + ".User.PasswordNotChangeable";
        /// <summary>A group account action is called in a deployment that is not a company group.</summary>
        public const string UserGrantsUnavailable = Namespace + ".User.GrantsUnavailable";
        /// <summary>A company other than the head company decides which companies an account may enter.</summary>
        public const string UserGrantsHeadOnly = Namespace + ".User.GrantsHeadOnly";
        /// <summary>The head company asks for the accounts granted to it, which there are none of.</summary>
        public const string UserGrantsNotForHead = Namespace + ".User.GrantsNotForHead";
        /// <summary>An account is let into a company that does not exist or is disabled; the argument is the company id.</summary>
        public const string UserGrantCompanyUnknown = Namespace + ".User.GrantCompanyUnknown";
        /// <summary>An account is let into a company where its login id is taken; arguments are the company ids and the login id.</summary>
        public const string UserGrantIdTaken = Namespace + ".User.GrantIdTaken";

        /// <summary>
        /// An account was shut out of a company, but its roles there could not be deleted. {0} is the company ids, {1} the
        /// login id.
        /// </summary>
        public const string UserGrantRolesLeft = Namespace + ".User.GrantRolesLeft";
        /// <summary>
        /// An account was not let into a company, because the group changed meanwhile or could not be asked. {0} is the company ids.
        /// </summary>
        public const string UserGrantTakenBack = Namespace + ".User.GrantTakenBack";
        /// <summary>The account is not granted to the company.</summary>
        public const string UserGrantNotFound = Namespace + ".User.GrantNotFound";

        /// <summary>An employee is linked to an account the company does not have.</summary>
        public const string EmployeeUserUnknown = Namespace + ".Employee.UserUnknown";
        /// <summary>An account is already linked to another employee; the argument is the login id.</summary>
        public const string EmployeeUserLinked = Namespace + ".Employee.UserLinked";

        /// <summary>The API key id is malformed; arguments are the minimum and maximum length.</summary>
        public const string ApiKeyInvalidId = Namespace + ".ApiKey.InvalidId";
        /// <summary>An API key needs an application name.</summary>
        public const string ApiKeyNameRequired = Namespace + ".ApiKey.NameRequired";
        /// <summary>An API key's expiry time is not in the future.</summary>
        public const string ApiKeyExpiryInPast = Namespace + ".ApiKey.ExpiryInPast";
        /// <summary>An API key with the id already exists; argument 0 is the id.</summary>
        public const string ApiKeyAlreadyExists = Namespace + ".ApiKey.AlreadyExists";
        /// <summary>No API key has the id; argument 0 is the id.</summary>
        public const string ApiKeyNotFound = Namespace + ".ApiKey.NotFound";
        /// <summary>The caller may not manage API keys.</summary>
        public const string ApiKeyManagementDenied = Namespace + ".ApiKey.ManagementDenied";

        /// <summary>A related value names no row the caller could pick; argument 0 is the related form's display name.</summary>
        public const string FieldValueChangeRelationNotFound = Namespace + ".FieldValueChange.RelationNotFound";

        /// <summary>A user query needs a name.</summary>
        public const string UserQueryNameRequired = Namespace + ".UserQuery.NameRequired";
        /// <summary>A user query name is too long; argument 0 is the longest name allowed.</summary>
        public const string UserQueryNameTooLong = Namespace + ".UserQuery.NameTooLong";
        /// <summary>A user query holds more criteria than can be stored.</summary>
        public const string UserQueryTooLarge = Namespace + ".UserQuery.TooLarge";
        /// <summary>The user query does not exist, or not on this form.</summary>
        public const string UserQueryNotFound = Namespace + ".UserQuery.NotFound";
        /// <summary>Only the user who created a user query may change or delete it.</summary>
        public const string UserQueryNotOwner = Namespace + ".UserQuery.NotOwner";
    }
}
