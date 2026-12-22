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
        /// it. The backend skips the protection level and the <c>LocalOnly</c> restriction for it, so a page can reach
        /// methods no remote client can. Among them, <c>CreateSession</c> issues a visitor who has not signed in a
        /// session, without credentials, for the accounts the host lists. Use this mode
        /// only when every user of the site is trusted with the whole backend; otherwise use
        /// <see cref="Remote"/>, where calls pass the same checks as any other API client.
        /// <para>
        /// Signing in is not skipped: a method declared <c>Authenticated</c> needs a live session in this mode too. A
        /// visitor who has not signed in is refused, and when a session has expired the shell returns to its sign-in
        /// screen. The framework's methods that act on the whole deployment (saving definitions, managing API keys or
        /// operator accounts, upgrading a table) need an operator's session.
        /// </para>
        /// </remarks>
        Local = 0,

        /// <summary>
        /// Over HTTP: each circuit's client is created by <see cref="Polhem.Api.Client.PolhemApiClient.CreateRemote(string, string)"/>
        /// against <see cref="PolhemBlazorOptions.Endpoint"/>.
        /// </summary>
        Remote = 1,
    }
}
