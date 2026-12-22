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
    }
}
