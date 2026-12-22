namespace Polhem.Web.Blazor.Server.DependencyInjection
{
    /// <summary>
    /// Provider mode selected via <see cref="PolhemBlazorOptions"/>.
    /// </summary>
    public enum PolhemBlazorProviderMode
    {
        /// <summary>
        /// In-process: the host is also the API backend; each circuit's client is created by
        /// <see cref="Polhem.Api.Client.PolhemApiClient.CreateLocal(IServiceProvider)"/>.
        /// </summary>
        /// <remarks>
        /// WARNING: every call made in this mode is a trusted local call, whichever browser user caused
        /// it. The backend skips the protection level and the <c>LocalOnly</c> restriction for it. The framework's
        /// methods that act on the whole deployment (saving definitions, managing API keys or operator accounts,
        /// upgrading a table) refuse the session of a company, but a call without an access token, which is what a
        /// visitor who has not signed in makes, passes them as the host's own, and <c>CreateSession</c> issues it a session,
        /// without credentials, for the accounts the host lists. Use this mode
        /// only when every user of the site is trusted with the whole backend; otherwise use
        /// <see cref="Remote"/>, where calls pass the same checks as any other API client. A call that
        /// carries the signed-in user's access token still needs a live session: an expired one is refused,
        /// and the shell returns to its sign-in screen. A call without a token, such as one made before
        /// signing in, is not checked against any session.
        /// </remarks>
        Local = 0,

        /// <summary>
        /// Over HTTP: each circuit's client is created by <see cref="Polhem.Api.Client.PolhemApiClient.CreateRemote(string, string)"/>
        /// against <see cref="PolhemBlazorOptions.Endpoint"/>.
        /// </summary>
        Remote = 1,
    }
}
