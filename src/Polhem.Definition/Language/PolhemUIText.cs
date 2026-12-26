using Microsoft.Extensions.Localization;

namespace Polhem.Definition.Language
{
    /// <summary>
    /// The framework's own UI text — button captions, placeholders and labels the built-in views
    /// render — and the language namespace it is translated in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The type doubles as the marker of <see cref="LanguageResourceStringLocalizer{T}"/>, whose
    /// namespace is the marker's name: an <see cref="IStringLocalizer{T}"/> of this type resolves keys
    /// in the <see cref="Namespace"/> namespace. The UI heads resolve their text through such a
    /// localizer over <see cref="FrameworkLanguageService"/>, which answers from the host's own
    /// resources first and from the translations shipped inside the framework second.
    /// </para>
    /// <para>
    /// The English text is the base: <see cref="DefaultTexts"/> holds it, and it is what
    /// <see cref="Get"/> returns when no culture of the fall-back chain translates a key. A host
    /// overrides or adds a language by supplying its own language resource of that namespace or
    /// its own localizer. <c>PolhemTextResourceTests</c> keeps the keys, the English defaults and the
    /// shipped translations in step.
    /// </para>
    /// </remarks>
    public sealed class PolhemUIText
    {
        /// <summary>The language namespace of the framework's UI text.</summary>
        public const string Namespace = nameof(PolhemUIText);

        /// <summary>Key of the loading indicator text.</summary>
        public const string Loading = "Loading";
        /// <summary>Key of the empty-list text.</summary>
        public const string NoData = "NoData";
        /// <summary>Key of the notice that a lookup shows only some of its candidates; <c>{0}</c> is the rows shown.</summary>
        public const string LookupResultsTruncated = "LookupResultsTruncated";
        /// <summary>Key of the notice that a scrolling list stopped reading rows; <c>{0}</c> is the rows shown.</summary>
        public const string ListRowsLimited = "ListRowsLimited";

        /// <summary>The accessible name of a column's filter button, with the column's caption.</summary>
        public const string FilterColumn = "FilterColumn";

        /// <summary>The start of a filter range.</summary>
        public const string FilterFrom = "FilterFrom";

        /// <summary>The end of a filter range.</summary>
        public const string FilterTo = "FilterTo";

        /// <summary>The command that applies a filter.</summary>
        public const string FilterApply = "FilterApply";

        /// <summary>The command that removes a column's filter.</summary>
        public const string FilterClear = "FilterClear";

        /// <summary>The message for a filter value that cannot be read.</summary>
        public const string FilterInvalid = "FilterInvalid";

        /// <summary>The note that a list is filtered.</summary>
        public const string ListFiltered = "ListFiltered";

        /// <summary>The command that removes every filter of a list.</summary>
        public const string ClearFilters = "ClearFilters";
        /// <summary>Key of the previous-page command.</summary>
        public const string PreviousPage = "PreviousPage";
        /// <summary>Key of the next-page command.</summary>
        public const string NextPage = "NextPage";
        /// <summary>Key of the current-page text; <c>{0}</c> is the page.</summary>
        public const string PageNumber = "PageNumber";
        /// <summary>Key of the current-page text when the row count is known; <c>{0}</c> is the page, <c>{1}</c> the pages, <c>{2}</c> the rows.</summary>
        public const string PageNumberOfTotal = "PageNumberOfTotal";
        /// <summary>Key of the rows-per-page label.</summary>
        public const string RowsPerPage = "RowsPerPage";
        /// <summary>Key of the view-record command.</summary>
        public const string View = "View";
        /// <summary>Key of the new-record command.</summary>
        public const string New = "New";
        /// <summary>Key of the add-row command.</summary>
        public const string Add = "Add";
        /// <summary>Key of the edit command.</summary>
        public const string Edit = "Edit";
        /// <summary>Key of the delete command.</summary>
        public const string Delete = "Delete";
        /// <summary>Key of the save command.</summary>
        public const string Save = "Save";
        /// <summary>Key of the cancel command.</summary>
        public const string Cancel = "Cancel";
        /// <summary>Key of the back command.</summary>
        public const string Back = "Back";
        /// <summary>Key of the confirm command.</summary>
        public const string Ok = "OK";
        /// <summary>Key of the command that dismisses a message.</summary>
        public const string Dismiss = "Dismiss";
        /// <summary>Key of the search command and placeholder.</summary>
        public const string Search = "Search";
        /// <summary>Key of the unsaved-changes marker.</summary>
        public const string Unsaved = "Unsaved";
        /// <summary>Key of the text a true Boolean value displays as.</summary>
        public const string True = "True";
        /// <summary>Key of the text a false Boolean value displays as.</summary>
        public const string False = "False";
        /// <summary>Key of the user-id label of the sign-in panel.</summary>
        public const string UserId = "UserId";
        /// <summary>Key of the password label of the sign-in panel.</summary>
        public const string Password = "Password";
        /// <summary>Key of the sign-in command.</summary>
        public const string SignIn = "SignIn";
        /// <summary>Key of the message shown when a sign-in returns no access token.</summary>
        public const string SignInEmptyToken = "SignInEmptyToken";
        /// <summary>
        /// Key of the prompt shown when a save is held back because required fields are empty;
        /// argument 0 is the list of their captions.
        /// </summary>
        public const string RequiredFieldsEmpty = "RequiredFieldsEmpty";

        /// <summary>Key of the command that puts a property back to its default value.</summary>
        public const string ResetValue = "ResetValue";

        /// <summary>Key of the summary shown for a collection property; argument 0 is the number of items.</summary>
        public const string CollectionSummary = "CollectionSummary";

        /// <summary>Key of the command that moves an item one place up in a list.</summary>
        public const string MoveUp = "MoveUp";

        /// <summary>Key of the command that moves an item one place down in a list.</summary>
        public const string MoveDown = "MoveDown";

        /// <summary>Key of the message shown when an item of a keyed collection has no key.</summary>
        public const string CollectionKeyMissing = "CollectionKeyMissing";

        /// <summary>Key of the message shown when several items of a keyed collection share a key; argument 0 is the key.</summary>
        public const string CollectionKeyDuplicate = "CollectionKeyDuplicate";

        /// <summary>
        /// Key of the message shown when a key is refused because another item of the collection already has it;
        /// argument 0 is the key.
        /// </summary>
        public const string CollectionKeyTaken = "CollectionKeyTaken";

        /// <summary>
        /// Key of the message shown when a form stops computing its fields as the user edits; argument 0 names
        /// the field, argument 1 is the reason.
        /// </summary>
        public const string LiveComputationStopped = "LiveComputationStopped";

        /// <summary>Key of the command that closes a dialog.</summary>
        public const string Close = "Close";

        /// <summary>Key of the hint a relation field on a read-only form shows: a double-click opens its record.</summary>
        public const string OpenRelatedRecord = "OpenRelatedRecord";

        /// <summary>
        /// Key of the message shown when a relation field's record is not opened because the user may not read its
        /// form; argument 0 is the form's display name.
        /// </summary>
        public const string RelatedRecordDenied = "RelatedRecordDenied";

        /// <summary>Key of the question asked before a record is deleted.</summary>
        public const string DeleteRecordPrompt = "DeleteRecordPrompt";

        /// <summary>Key of the toolbar button that shows or hides a list's query conditions.</summary>
        public const string Query = "Query";
        /// <summary>Key of that button while conditions are in effect; <c>{0}</c> is how many.</summary>
        public const string QueryWithCount = "QueryWithCount";
        /// <summary>Key of the button that adds a query condition row.</summary>
        public const string AddCondition = "AddCondition";
        /// <summary>The accessible name of the button that removes a query condition row.</summary>
        public const string RemoveCondition = "RemoveCondition";
        /// <summary>The accessible name of the button that removes a picked value; <c>{0}</c> is the value.</summary>
        public const string RemoveItem = "RemoveItem";
        /// <summary>Key of the query operator that matches text a field contains.</summary>
        public const string CriteriaContains = "CriteriaContains";
        /// <summary>Key of the query operator that matches text a field starts with.</summary>
        public const string CriteriaStartsWith = "CriteriaStartsWith";
        /// <summary>Key of the query operator that matches a field equal to the value.</summary>
        public const string CriteriaEqual = "CriteriaEqual";
        /// <summary>Key of the query operator that matches a field between two values.</summary>
        public const string CriteriaRange = "CriteriaRange";
        /// <summary>Key of the query operator that matches a field equal to any picked value.</summary>
        public const string CriteriaIn = "CriteriaIn";
        /// <summary>Key of the yes / no choice that leaves a condition unset.</summary>
        public const string CriteriaAny = "CriteriaAny";
        /// <summary>Key of the button that picks a related record for a query condition.</summary>
        public const string PickValue = "PickValue";
        /// <summary>Key of the value of a query condition that stands for the signed-in user, and of the button that adds it.</summary>
        public const string CurrentUser = "CurrentUser";
        /// <summary>Key of the button that lists the date periods named relative to today.</summary>
        public const string DatePeriod = "DatePeriod";
        /// <summary>Key of the date period today.</summary>
        public const string DateToday = "DateToday";
        /// <summary>Key of the date period yesterday.</summary>
        public const string DateYesterday = "DateYesterday";
        /// <summary>Key of the date period this week.</summary>
        public const string DateThisWeek = "DateThisWeek";
        /// <summary>Key of the date period last week.</summary>
        public const string DateLastWeek = "DateLastWeek";
        /// <summary>Key of the date period this month.</summary>
        public const string DateThisMonth = "DateThisMonth";
        /// <summary>Key of the date period last month.</summary>
        public const string DateLastMonth = "DateLastMonth";
        /// <summary>Key of the date period this quarter.</summary>
        public const string DateThisQuarter = "DateThisQuarter";
        /// <summary>Key of the date period this year.</summary>
        public const string DateThisYear = "DateThisYear";
        /// <summary>Key of the date period of the last days ending today; <c>{0}</c> is the number of days.</summary>
        public const string DateLastDays = "DateLastDays";
        /// <summary>Key of the message that required query conditions are empty; <c>{0}</c> lists them.</summary>
        public const string QueryRequiredMissing = "QueryRequiredMissing";

        /// <summary>Key of a condition chip that names a field and its value; <c>{0}</c> is the field, <c>{1}</c> the value.</summary>
        public const string CriteriaLabeledValue = "CriteriaLabeledValue";
        /// <summary>Key of a range in a condition chip; <c>{0}</c> is the start, <c>{1}</c> the end.</summary>
        public const string CriteriaRangeValue = "CriteriaRangeValue";
        /// <summary>Key of the separator between the values listed in a condition chip.</summary>
        public const string CriteriaValueSeparator = "CriteriaValueSeparator";
        /// <summary>Key of a condition chip with many values; <c>{0}</c> is the first value, <c>{1}</c> how many there are, <c>{2}</c> how many more.</summary>
        public const string CriteriaMoreValues = "CriteriaMoreValues";
        /// <summary>Key of the heading of the query condition pane.</summary>
        public const string QueryConditions = "QueryConditions";
        /// <summary>Key of the placeholder of the saved-query picker when no query is applied.</summary>
        public const string UserQueryNone = "UserQueryNone";
        /// <summary>Key of the accessible name of the saved-query actions button.</summary>
        public const string UserQueryActions = "UserQueryActions";
        /// <summary>Key of overwriting the applied saved query.</summary>
        public const string UserQuerySave = "UserQuerySave";
        /// <summary>Key of saving the conditions as a new query.</summary>
        public const string UserQuerySaveAs = "UserQuerySaveAs";
        /// <summary>Key of renaming the applied saved query.</summary>
        public const string UserQueryRename = "UserQueryRename";
        /// <summary>Key of deleting the applied saved query.</summary>
        public const string UserQueryDelete = "UserQueryDelete";
        /// <summary>Key of making the applied query the one the list opens with.</summary>
        public const string UserQuerySetDefault = "UserQuerySetDefault";
        /// <summary>Key of no longer opening the list with the applied query.</summary>
        public const string UserQueryClearDefault = "UserQueryClearDefault";
        /// <summary>Key of sharing the applied query with the company.</summary>
        public const string UserQueryShare = "UserQueryShare";
        /// <summary>Key of no longer sharing the applied query.</summary>
        public const string UserQueryUnshare = "UserQueryUnshare";
        /// <summary>Key of the marker of a shared query in the picker.</summary>
        public const string UserQueryShared = "UserQueryShared";
        /// <summary>Key of the marker of the default query in the picker.</summary>
        public const string UserQueryDefault = "UserQueryDefault";
        /// <summary>Key of a query name with its markers in the picker; argument 0 is the name, 1 the markers.</summary>
        public const string UserQueryWithMarkers = "UserQueryWithMarkers";
        /// <summary>Key of the tooltip of the marker shown when the applied query was changed.</summary>
        public const string UserQueryModified = "UserQueryModified";
        /// <summary>Key of the name field of the save dialog.</summary>
        public const string UserQueryName = "UserQueryName";
        /// <summary>Key of the share option of the save dialog.</summary>
        public const string UserQueryShareOption = "UserQueryShareOption";
        /// <summary>Key of the delete question; argument 0 is the query name.</summary>
        public const string UserQueryDeletePrompt = "UserQueryDeletePrompt";
        /// <summary>Key of the note after applying a query whose definition changed; argument 0 lists the fields left out.</summary>
        public const string UserQuerySkipped = "UserQuerySkipped";
        /// <summary>Key of the note when a saved query cannot be read.</summary>
        public const string UserQueryUnreadable = "UserQueryUnreadable";
        /// <summary>Key of the command that sets a new password on an account.</summary>
        public const string ResetPassword = "ResetPassword";
        /// <summary>Key of the note that resetting a password signs the account out.</summary>
        public const string ResetPasswordHint = "ResetPasswordHint";
        /// <summary>Key of the command that changes the signed-in user's own password.</summary>
        public const string ChangePassword = "ChangePassword";
        /// <summary>Key of the note that changing a password signs the other devices out.</summary>
        public const string ChangePasswordHint = "ChangePasswordHint";
        /// <summary>Key of the current password box.</summary>
        public const string CurrentPassword = "CurrentPassword";
        /// <summary>Key of the new password box.</summary>
        public const string NewPassword = "NewPassword";
        /// <summary>Key of the box that takes the new password again.</summary>
        public const string ConfirmNewPassword = "ConfirmNewPassword";
        /// <summary>Key of the message for an empty current password.</summary>
        public const string CurrentPasswordRequired = "CurrentPasswordRequired";
        /// <summary>Key of the message for an empty new password.</summary>
        public const string NewPasswordRequired = "NewPasswordRequired";
        /// <summary>Key of the message for new passwords that differ.</summary>
        public const string NewPasswordMismatch = "NewPasswordMismatch";
        /// <summary>Key of the command that sets which companies of the group an account may enter.</summary>
        public const string CompanyAccess = "CompanyAccess";
        /// <summary>Key of that dialog's title; <c>{0}</c> is the login id.</summary>
        public const string CompanyAccessTitle = "CompanyAccessTitle";
        /// <summary>Key of the note on what clearing a company does.</summary>
        public const string CompanyAccessHint = "CompanyAccessHint";
        /// <summary>Key of the question before grants are deleted; <c>{0}</c> is the companies.</summary>
        public const string CompanyAccessRemovePrompt = "CompanyAccessRemovePrompt";
        /// <summary>Key of the state of the head company, which its accounts always enter.</summary>
        public const string CompanyAccessHead = "CompanyAccessHead";
        /// <summary>Key of the state of a company the account may enter.</summary>
        public const string CompanyAccessGranted = "CompanyAccessGranted";
        /// <summary>Key of the state of a grant the company turned off.</summary>
        public const string CompanyAccessDisabled = "CompanyAccessDisabled";
        /// <summary>Key of the page of the accounts the head company lets in.</summary>
        public const string GroupAccounts = "GroupAccounts";
        /// <summary>Key of the note under that page's title.</summary>
        public const string GroupAccountsHint = "GroupAccountsHint";
        /// <summary>Key of the text shown when no account is let in.</summary>
        public const string GroupAccountsEmpty = "GroupAccountsEmpty";
        /// <summary>Key of the login id column.</summary>
        public const string GroupAccountId = "GroupAccountId";
        /// <summary>Key of the account name column.</summary>
        public const string GroupAccountName = "GroupAccountName";
        /// <summary>Key of the column of the account's roles in the company.</summary>
        public const string GroupAccountRoles = "GroupAccountRoles";
        /// <summary>Key of the text for an account without a role in the company.</summary>
        public const string GroupAccountNoRoles = "GroupAccountNoRoles";
        /// <summary>Key of the status column.</summary>
        public const string GroupAccountStatus = "GroupAccountStatus";
        /// <summary>Key of the status of an account the company turned off.</summary>
        public const string GroupAccountDisabled = "GroupAccountDisabled";
        /// <summary>Key of the status of an account the head company disabled everywhere.</summary>
        public const string GroupAccountDisabledByHead = "GroupAccountDisabledByHead";
        /// <summary>Key of the command that shuts the account out of the company.</summary>
        public const string GroupAccountDisable = "GroupAccountDisable";
        /// <summary>Key of the command that lets the account in again.</summary>
        public const string GroupAccountEnable = "GroupAccountEnable";

        private PolhemUIText()
        {
        }

        /// <summary>
        /// Gets the English text of every key, the base the translations are made from.
        /// </summary>
        public static IReadOnlyDictionary<string, string> DefaultTexts { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Loading] = "Loading…",
            [NoData] = "No data.",
            [LookupResultsTruncated] = "Showing the first {0} rows. Enter a keyword to narrow the results.",
            [ListRowsLimited] = "Showing the first {0} rows.",
            [FilterColumn] = "Filter {0}",
            [FilterFrom] = "From",
            [FilterTo] = "To",
            [FilterApply] = "Apply",
            [FilterClear] = "Clear",
            [FilterInvalid] = "Enter a valid value.",
            [ListFiltered] = "The list is filtered.",
            [ClearFilters] = "Clear filters",
            [PreviousPage] = "Previous",
            [NextPage] = "Next",
            [PageNumber] = "Page {0}",
            [PageNumberOfTotal] = "Page {0} of {1} ({2} rows)",
            [RowsPerPage] = "Rows per page",
            [View] = "View",
            [New] = "New",
            [Add] = "Add",
            [Edit] = "Edit",
            [Delete] = "Delete",
            [Save] = "Save",
            [Cancel] = "Cancel",
            [Back] = "Back",
            [Ok] = "OK",
            [Dismiss] = "Dismiss",
            [Search] = "Search",
            [Unsaved] = "● unsaved",
            [True] = "Yes",
            [False] = "No",
            [UserId] = "User ID",
            [Password] = "Password",
            [SignIn] = "Sign in",
            [SignInEmptyToken] = "Login failed: the server returned an empty access token.",
            [RequiredFieldsEmpty] = "Fill in the required fields: {0}",
            [ResetValue] = "Reset",
            [CollectionSummary] = "(Collection) {0} items",
            [MoveUp] = "Move up",
            [MoveDown] = "Move down",
            [CollectionKeyMissing] = "An item has no key.",
            [CollectionKeyDuplicate] = "More than one item has the key \"{0}\".",
            [CollectionKeyTaken] = "Another item already has the key \"{0}\".",
            [LiveComputationStopped] = "{0} is no longer calculated as you edit; it will be calculated when you save. Reason: {1}",
            [Close] = "Close",
            [OpenRelatedRecord] = "Double-click to open this record",
            [RelatedRecordDenied] = "You do not have permission to view {0}.",
            [DeleteRecordPrompt] = "Delete this record?",
            [Query] = "Query",
            [QueryWithCount] = "Query ({0})",
            [AddCondition] = "Add condition",
            [RemoveCondition] = "Remove condition",
            [RemoveItem] = "Remove {0}",
            [CriteriaContains] = "contains",
            [CriteriaStartsWith] = "starts with",
            [CriteriaEqual] = "equals",
            [CriteriaRange] = "between",
            [CriteriaIn] = "is any of",
            [CriteriaAny] = "Any",
            [PickValue] = "Pick…",
            [CurrentUser] = "Me",
            [DatePeriod] = "Period",
            [DateToday] = "Today",
            [DateYesterday] = "Yesterday",
            [DateThisWeek] = "This week",
            [DateLastWeek] = "Last week",
            [DateThisMonth] = "This month",
            [DateLastMonth] = "Last month",
            [DateThisQuarter] = "This quarter",
            [DateThisYear] = "This year",
            [DateLastDays] = "Last {0} days",
            [QueryRequiredMissing] = "Fill in the required conditions: {0}",
            [CriteriaLabeledValue] = "{0}: {1}",
            [CriteriaRangeValue] = "{0} – {1}",
            [CriteriaValueSeparator] = ", ",
            [CriteriaMoreValues] = "{0} and {2} more",
            [QueryConditions] = "Query conditions",
            [UserQueryNone] = "No saved query",
            [UserQueryActions] = "Saved query actions",
            [UserQuerySave] = "Save query",
            [UserQuerySaveAs] = "Save as new query…",
            [UserQueryRename] = "Rename…",
            [UserQueryDelete] = "Delete query",
            [UserQuerySetDefault] = "Open the list with this query",
            [UserQueryClearDefault] = "Stop opening the list with this query",
            [UserQueryShare] = "Share with everyone",
            [UserQueryUnshare] = "Stop sharing",
            [UserQueryShared] = "shared",
            [UserQueryDefault] = "default",
            [UserQueryWithMarkers] = "{0} ({1})",
            [UserQueryModified] = "Changed since it was saved",
            [UserQueryName] = "Query name",
            [UserQueryShareOption] = "Share with every user of the company",
            [UserQueryDeletePrompt] = "Delete the query \"{0}\"?",
            [UserQuerySkipped] = "Some conditions no longer apply and were left out: {0}",
            [UserQueryUnreadable] = "This query was saved in a format this version cannot read.",
            [ResetPassword] = "Reset password",
            [ResetPasswordHint] = "Every device signed in with this account is signed out.",
            [ChangePassword] = "Change password",
            [ChangePasswordHint] = "This device stays signed in; the others are signed out.",
            [CurrentPassword] = "Current password",
            [NewPassword] = "New password",
            [ConfirmNewPassword] = "Confirm new password",
            [CurrentPasswordRequired] = "Enter the current password.",
            [NewPasswordRequired] = "Enter the new password.",
            [NewPasswordMismatch] = "The new passwords do not match.",
            [CompanyAccess] = "Company access",
            [CompanyAccessTitle] = "Companies \"{0}\" may enter",
            [CompanyAccessHint] = "Clearing a company deletes the grant, removes the account's roles there and signs it out at once.",
            [CompanyAccessRemovePrompt] = "Delete the grant to {0}? The account loses its roles there and is signed out at once.",
            [CompanyAccessHead] = "Head company, always",
            [CompanyAccessGranted] = "Can enter",
            [CompanyAccessDisabled] = "Disabled by the company",
            [GroupAccounts] = "Group accounts",
            [GroupAccountsHint] = "Accounts the head company lets into this company. Assign their roles on the Role form.",
            [GroupAccountsEmpty] = "The head company has let no account into this company.",
            [GroupAccountId] = "Login id",
            [GroupAccountName] = "Name",
            [GroupAccountRoles] = "Roles here",
            [GroupAccountNoRoles] = "None",
            [GroupAccountStatus] = "Status",
            [GroupAccountDisabled] = "Disabled",
            [GroupAccountDisabledByHead] = "Disabled by the head company",
            [GroupAccountDisable] = "Disable",
            [GroupAccountEnable] = "Enable",
        };

        /// <summary>
        /// Returns the text of <paramref name="key"/> in the localizer's culture, or the English
        /// default when no culture of the fall-back chain translates it.
        /// </summary>
        /// <param name="localizer">The localizer to resolve through.</param>
        /// <param name="key">One of the key constants of this type.</param>
        /// <returns>The localized text, else the English default, else the key itself.</returns>
        public static string Get(IStringLocalizer localizer, string key)
        {
            ArgumentNullException.ThrowIfNull(localizer);
            ArgumentNullException.ThrowIfNull(key);

            var localized = localizer[key];
            if (!localized.ResourceNotFound)
                return localized.Value;
            return DefaultTexts.TryGetValue(key, out string? text) ? text : key;
        }
    }
}
