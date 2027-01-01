namespace Polhem.Business.System
{
    /// <summary>
    /// Cross-BO interface for the system-level business logic object.
    /// </summary>
    /// <remarks>
    /// <see cref="IBusinessObject"/> / <see cref="ISystemBusinessObject"/> exist as
    /// the decoupling layer for <b>BO-to-BO calls</b>: the caller resolves a BO by
    /// <c>progId</c> through <see cref="Polhem.Definition.IBusinessObjectFactory"/>, casts to the axis
    /// interface, and invokes a method without binding to a concrete class (so
    /// host-side BO customisation does not break callers).
    ///
    /// This surface and the API surface are independent: <c>[ApiAccessControl]</c> marks what a
    /// client may call over JSON-RPC, while this interface is what server-side
    /// code calls. Neither implies the other.
    ///
    /// A member belongs here when something inside the process resolves it through
    /// <see cref="Polhem.Definition.IBusinessObjectFactory"/> and calls it — another business object, a background job, a
    /// scheduler. <c>Login</c> qualifies for exactly that reason: a background job signs in as a
    /// given identity to open a session, then acts as that user, filling in a form or running an
    /// operation on their behalf.
    ///
    /// The definition operations are the counter-example. <c>GetDefine</c> / <c>SaveDefine</c> are
    /// still public on <see cref="SystemBusinessObject"/> and still reachable by a client over
    /// JSON-RPC, but they are deliberately not on this interface: server-side code
    /// reads and writes definitions through <see cref="Polhem.Definition.Storage.IDefineAccess"/> directly, so routing that through
    /// another business object would buy nothing. The same reasoning covers the rest of the
    /// definition family (<c>GetFormSchema</c>, <c>GetFormLayout</c>, <c>GetLanguage</c>,
    /// <c>GetCustomize*</c>), which were never on this interface.
    /// </remarks>
    public interface ISystemBusinessObject : IBusinessObject
    {
        /// <summary>
        /// Signs in to a company and binds the new session to it.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        LoginResult Login(LoginArgs args);

        /// <summary>
        /// Creates a new user session in a company, without a credential, for an account the host lists
        /// (<see cref="Polhem.Business.Security.ServiceSessionAllowList"/>).
        /// </summary>
        /// <param name="args">The input arguments.</param>
        CreateSessionResult CreateSession(CreateSessionArgs args);

        /// <summary>
        /// Signs a deployment operator in; the session enters no company.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        OperatorLoginResult OperatorLogin(OperatorLoginArgs args);

        /// <summary>
        /// Creates a deployment operator account. Restricted to local calls; a client needs an operator's session.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        AddOperatorResult AddOperator(AddOperatorArgs args);

        /// <summary>
        /// Disables a deployment operator account and ends its sessions. Restricted to local calls; a client needs an
        /// operator's session.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        DisableOperatorResult DisableOperator(DisableOperatorArgs args);

        /// <summary>
        /// Sets a new password on a deployment operator account and enables it. Restricted to local calls; a client
        /// needs an operator's session.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        ResetOperatorPasswordResult ResetOperatorPassword(ResetOperatorPasswordArgs args);

        /// <summary>
        /// Lists the external identities linked to an operator account. Restricted to local calls; a client needs an
        /// operator's session.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        GetOperatorIdentitiesResult GetOperatorIdentities(GetOperatorIdentitiesArgs args);

        /// <summary>
        /// Unlinks every external identity of an operator account and ends its sessions. Restricted to local calls; a client
        /// needs an operator's session.
        /// </summary>
        /// <param name="args">The input arguments.</param>
        UnlinkOperatorIdentitiesResult UnlinkOperatorIdentities(UnlinkOperatorIdentitiesArgs args);

        /// <summary>
        /// Destroys the current session.
        /// </summary>
        /// <param name="args">The input arguments (currently carries no fields).</param>
        LogoutResult Logout(LogoutArgs args);
    }
}
