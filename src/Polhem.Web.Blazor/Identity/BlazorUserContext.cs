using Polhem.Api.Client;
using Polhem.Api.Core.Messages.System;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.UI.Core;

namespace Polhem.Web.Blazor.Identity
{
    /// <summary>
    /// The signed-in user's context for one circuit: who signed in, the company they signed in to and their capabilities.
    /// <c>FormPage</c> reads it to hide the commands the user may not run,
    /// to degrade sensitive fields, and to preview numbers with the company's decimals.
    /// </summary>
    /// <remarks>
    /// <c>AddPolhemBlazor</c> registers it scoped, next to the circuit's
    /// <see cref="PolhemApiClient"/>, and as the circuit's <see cref="IUserContext"/>. It is the multi-user counterpart
    /// of the desktop client's process-wide context: each circuit has its own, so one user's capabilities never reach
    /// another user's page.
    /// <para>
    /// <c>PolhemLoginPanel</c> applies the sign-in itself, the company context included. A host signs out through
    /// <see cref="SignOut"/>, which keeps the context and the client in step. A sign-in made by calling the client's
    /// <c>System.LoginAsync</c> directly is recorded only once its response is passed to <see cref="ApplyLoginResult"/>;
    /// until then the pages treat the user as unrestricted. The capabilities only shape the UI; the backend still
    /// checks every call.
    /// </para>
    /// </remarks>
    public sealed class BlazorUserContext : IUserContext
    {
        private readonly PolhemApiClient _client;
        private readonly string _defaultLanguage;

        /// <summary>
        /// Initializes a new instance of <see cref="BlazorUserContext"/> over a circuit's client.
        /// </summary>
        /// <param name="client">The circuit's client.</param>
        /// <param name="defaultLanguage">The value of <see cref="DefaultLanguage"/>.</param>
        public BlazorUserContext(PolhemApiClient client, string defaultLanguage)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(defaultLanguage);
            _client = client;
            _defaultLanguage = defaultLanguage;
            // The client and this context share the circuit's lifetime, so the subscription needs no removal.
            _client.SessionRejected += (_, _) => SessionRejected?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Raised when the server refused a call because the session it carried has ended, for example because it
        /// expired. Nothing is cleared yet: the handler calls <see cref="SignOut"/>.
        /// </summary>
        /// <remarks>
        /// It is raised on the thread of the refused call, while the circuit may be rendering from this context, so
        /// the handler signs out on the circuit's dispatcher (<c>InvokeAsync</c>), as <see cref="Shell.ShellLayoutBase"/>
        /// does before it returns to its sign-in screen.
        /// </remarks>
        public event EventHandler? SessionRejected;

        /// <inheritdoc/>
        public UserInfo? User { get; private set; }

        /// <inheritdoc/>
        public IReadOnlyDictionary<string, PermissionActions>? Capabilities { get; private set; }

        /// <inheritdoc/>
        public IReadOnlyDictionary<string, PermissionActions>? ProgramCapabilities { get; private set; }

        /// <inheritdoc/>
        public CompanyInfo? Company { get; private set; }

        /// <inheritdoc/>
        public string DefaultLanguage => _defaultLanguage;

        /// <inheritdoc/>
        public UserIdentity? Identity { get; private set; }

        /// <summary>
        /// Gets whether the circuit is signed in with a deployment operator account (<see cref="ApplyOperatorLoginResult"/>).
        /// </summary>
        /// <remarks>
        /// An operator session belongs to no company, so <see cref="Company"/> stays <c>null</c> and the capabilities
        /// are empty.
        /// </remarks>
        public bool IsOperator { get; private set; }

        /// <summary>
        /// Records the user a sign-in returned, the company the session is bound to, the capabilities the server
        /// returned and the row ids that stand for the user there. They replace whatever a previous sign-in recorded.
        /// </summary>
        /// <param name="response">The response of the sign-in.</param>
        public void ApplyLoginResult(LoginResponse response)
        {
            ArgumentNullException.ThrowIfNull(response);
            User = new UserInfo
            {
                UserId = response.UserId,
                UserName = response.UserName,
                TimeZone = response.TimeZone ?? string.Empty,
                Culture = response.Culture ?? string.Empty,
            };
            Company = response.Company;
            Capabilities = new Dictionary<string, PermissionActions>(response.Capabilities, StringComparer.Ordinal);
            ProgramCapabilities = new Dictionary<string, PermissionActions>(response.ProgramCapabilities, StringComparer.Ordinal);
            Identity = new UserIdentity(response.UserRowId, response.EmployeeRowId);
            IsOperator = false;
        }

        /// <summary>
        /// Records the deployment operator an operator sign-in returned. It replaces whatever a previous sign-in recorded:
        /// the session belongs to no company, so the company is cleared and the capabilities are empty.
        /// </summary>
        /// <param name="response">The response of the operator sign-in.</param>
        public void ApplyOperatorLoginResult(OperatorLoginResponse response)
        {
            ArgumentNullException.ThrowIfNull(response);
            ApplyOperator(response.OperatorId, response.OperatorName, response.TimeZone, response.Culture);
        }

        /// <summary>
        /// Records the deployment operator any kind of operator sign-in returned.
        /// </summary>
        /// <param name="operatorId">The operator's login id.</param>
        /// <param name="operatorName">The operator's display name.</param>
        /// <param name="timeZone">The session's time zone.</param>
        /// <param name="culture">The session's culture.</param>
        internal void ApplyOperator(string operatorId, string operatorName, string? timeZone, string? culture)
        {
            User = new UserInfo
            {
                UserId = operatorId,
                UserName = operatorName,
                TimeZone = timeZone ?? string.Empty,
                Culture = culture ?? string.Empty,
            };
            Company = null;
            // Empty rather than null: a null set means "not recorded", which the pages read as unrestricted.
            Capabilities = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            ProgramCapabilities = new Dictionary<string, PermissionActions>(StringComparer.Ordinal);
            Identity = null;
            IsOperator = true;
        }

        /// <summary>
        /// Signs the circuit's client out and clears this context.
        /// </summary>
        /// <remarks>
        /// It does not call the server, where the session stays valid until it expires. Call
        /// <see cref="Polhem.Api.Client.Connectors.SystemApiConnector.LogoutAsync"/> first to end it there, as the shell does.
        /// </remarks>
        public void SignOut()
        {
            _client.SignOut();
            User = null;
            Company = null;
            Capabilities = null;
            ProgramCapabilities = null;
            Identity = null;
            IsOperator = false;
        }
    }
}
