using Polhem.Definition.Logging;

namespace Polhem.Web.Blazor.Shell
{
    // The keys of the operator console. The English resources say what each one shows.
    internal static partial class PolhemShellText
    {
        public const string OperatorApiKeys = nameof(OperatorApiKeys);
        public const string OperatorAuditLog = nameof(OperatorAuditLog);
        public const string OperatorChangePassword = nameof(OperatorChangePassword);
        public const string OperatorPages = nameof(OperatorPages);
        public const string OperatorCompanies = nameof(OperatorCompanies);
        public const string OperatorCompanyGroupSingle = nameof(OperatorCompanyGroupSingle);
        public const string OperatorCompanyGroupMultiple = nameof(OperatorCompanyGroupMultiple);
        public const string OperatorCompanyHead = nameof(OperatorCompanyHead);
        public const string OperatorCompanyEmpty = nameof(OperatorCompanyEmpty);
        public const string OperatorCompanyAdd = nameof(OperatorCompanyAdd);
        public const string OperatorCompanyAddAccept = nameof(OperatorCompanyAddAccept);
        public const string OperatorCompanyId = nameof(OperatorCompanyId);
        public const string OperatorCompanyName = nameof(OperatorCompanyName);
        public const string OperatorCompanyNoDatabase = nameof(OperatorCompanyNoDatabase);
        public const string OperatorCompanyAdministrator = nameof(OperatorCompanyAdministrator);
        public const string OperatorCompanyAdministratorId = nameof(OperatorCompanyAdministratorId);
        public const string OperatorCompanyPassword = nameof(OperatorCompanyPassword);
        public const string OperatorCompanyPasswordConfirm = nameof(OperatorCompanyPasswordConfirm);
        public const string OperatorCompanyPasswordMismatch = nameof(OperatorCompanyPasswordMismatch);
        public const string OperatorCompanyRename = nameof(OperatorCompanyRename);
        public const string OperatorCompanyRenameTitle = nameof(OperatorCompanyRenameTitle);
        public const string OperatorCompanyDisableMessage = nameof(OperatorCompanyDisableMessage);
        public const string OperatorKeySearch = nameof(OperatorKeySearch);
        public const string OperatorKeyIssue = nameof(OperatorKeyIssue);
        public const string OperatorKeyId = nameof(OperatorKeyId);
        public const string OperatorKeyIdHint = nameof(OperatorKeyIdHint);
        public const string OperatorKeyName = nameof(OperatorKeyName);
        public const string OperatorKeyType = nameof(OperatorKeyType);
        public const string OperatorKeyTypeInternal = nameof(OperatorKeyTypeInternal);
        public const string OperatorKeyTypeThirdParty = nameof(OperatorKeyTypeThirdParty);
        public const string OperatorKeyContact = nameof(OperatorKeyContact);
        public const string OperatorKeyStatus = nameof(OperatorKeyStatus);
        public const string OperatorKeyEnabled = nameof(OperatorKeyEnabled);
        public const string OperatorKeyDisabled = nameof(OperatorKeyDisabled);
        public const string OperatorKeyExpires = nameof(OperatorKeyExpires);
        public const string OperatorKeyExpiresHint = nameof(OperatorKeyExpiresHint);
        public const string OperatorKeyIssued = nameof(OperatorKeyIssued);
        public const string OperatorKeyEmpty = nameof(OperatorKeyEmpty);
        public const string OperatorKeyEnable = nameof(OperatorKeyEnable);
        public const string OperatorKeyDisable = nameof(OperatorKeyDisable);
        public const string OperatorKeyExpiry = nameof(OperatorKeyExpiry);
        public const string OperatorKeyDisableTitle = nameof(OperatorKeyDisableTitle);
        public const string OperatorKeyDisableMessage = nameof(OperatorKeyDisableMessage);
        public const string OperatorKeyDisableLast = nameof(OperatorKeyDisableLast);
        public const string OperatorKeyEnableTitle = nameof(OperatorKeyEnableTitle);
        public const string OperatorKeyEnableFirst = nameof(OperatorKeyEnableFirst);
        public const string OperatorKeyIssueFirst = nameof(OperatorKeyIssueFirst);
        public const string OperatorKeyExpiryTitle = nameof(OperatorKeyExpiryTitle);
        public const string OperatorKeySecret = nameof(OperatorKeySecret);
        public const string OperatorKeySecretHint = nameof(OperatorKeySecretHint);
        public const string OperatorKeyCopy = nameof(OperatorKeyCopy);
        public const string OperatorKeyCopied = nameof(OperatorKeyCopied);
        public const string OperatorKeyCopyFailed = nameof(OperatorKeyCopyFailed);
        public const string OperatorKeyStored = nameof(OperatorKeyStored);
        public const string OperatorSave = nameof(OperatorSave);
        public const string OperatorCancel = nameof(OperatorCancel);
        public const string OperatorClose = nameof(OperatorClose);
        public const string OperatorSignIns = nameof(OperatorSignIns);
        public const string OperatorApiAnomalies = nameof(OperatorApiAnomalies);
        public const string OperatorDatabaseAnomalies = nameof(OperatorDatabaseAnomalies);
        public const string OperatorFrom = nameof(OperatorFrom);
        public const string OperatorTo = nameof(OperatorTo);
        public const string OperatorDateInvalid = nameof(OperatorDateInvalid);
        public const string OperatorPeriodInvalid = nameof(OperatorPeriodInvalid);
        public const string OperatorCompany = nameof(OperatorCompany);
        public const string OperatorCompanyAll = nameof(OperatorCompanyAll);
        public const string OperatorCompanyOperators = nameof(OperatorCompanyOperators);
        public const string OperatorUserId = nameof(OperatorUserId);
        public const string OperatorUserName = nameof(OperatorUserName);
        public const string OperatorEvent = nameof(OperatorEvent);
        public const string OperatorEventAll = nameof(OperatorEventAll);
        public const string OperatorKind = nameof(OperatorKind);
        public const string OperatorKindAll = nameof(OperatorKindAll);
        public const string OperatorSearch = nameof(OperatorSearch);
        public const string OperatorTime = nameof(OperatorTime);
        public const string OperatorMethod = nameof(OperatorMethod);
        public const string OperatorDatabase = nameof(OperatorDatabase);
        public const string OperatorElapsed = nameof(OperatorElapsed);
        public const string OperatorThreshold = nameof(OperatorThreshold);
        public const string OperatorSource = nameof(OperatorSource);
        public const string OperatorReason = nameof(OperatorReason);
        public const string OperatorErrorType = nameof(OperatorErrorType);
        public const string OperatorErrorMessage = nameof(OperatorErrorMessage);
        public const string OperatorCommand = nameof(OperatorCommand);
        public const string OperatorAffectedRows = nameof(OperatorAffectedRows);
        public const string OperatorResultRows = nameof(OperatorResultRows);
        public const string OperatorDetails = nameof(OperatorDetails);
        public const string OperatorAuditEmpty = nameof(OperatorAuditEmpty);
        public const string OperatorAuditHint = nameof(OperatorAuditHint);
        public const string OperatorPrevious = nameof(OperatorPrevious);
        public const string OperatorNext = nameof(OperatorNext);
        public const string OperatorPageNumber = nameof(OperatorPageNumber);
        public const string OperatorPasswordCurrent = nameof(OperatorPasswordCurrent);
        public const string OperatorPasswordNew = nameof(OperatorPasswordNew);
        public const string OperatorPasswordConfirm = nameof(OperatorPasswordConfirm);
        public const string OperatorPasswordHint = nameof(OperatorPasswordHint);
        public const string OperatorPasswordRequired = nameof(OperatorPasswordRequired);
        public const string OperatorPasswordMismatch = nameof(OperatorPasswordMismatch);
        public const string OperatorPasswordChanged = nameof(OperatorPasswordChanged);
        public const string OperatorUnsupported = nameof(OperatorUnsupported);

        /// <summary>Returns the text of a sign-in event.</summary>
        public static string Get(LoginEvent value) => Get($"OperatorEvent_{value}");

        /// <summary>Returns the text of a kind of anomaly.</summary>
        public static string Get(AnomalyKind value) => Get($"OperatorKind_{value}");
    }
}
