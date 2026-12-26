namespace Polhem.Definition
{
    /// <summary>
    /// Action names of the account maintenance form (<see cref="SysProgIds.User"/>), besides the ones every form has
    /// (<see cref="FormActions"/>).
    /// </summary>
    public static class UserActions
    {
        /// <summary>
        /// Sets a new password on an account of the caller's company.
        /// </summary>
        public const string ResetUserPassword = "ResetUserPassword";

        /// <summary>
        /// Lists the companies of the group and whether an account of the head company may enter them.
        /// </summary>
        public const string GetCompanyAccess = "GetCompanyAccess";

        /// <summary>
        /// Grants an account of the head company access to other companies of the group, or takes it back.
        /// </summary>
        public const string SetCompanyAccess = "SetCompanyAccess";

        /// <summary>
        /// Lists the head company's accounts that were granted access to the caller's company.
        /// </summary>
        public const string GetGroupAccounts = "GetGroupAccounts";

        /// <summary>
        /// Turns the access of a head-company account to the caller's company on or off.
        /// </summary>
        public const string SetGroupAccountEnabled = "SetGroupAccountEnabled";
    }
}
