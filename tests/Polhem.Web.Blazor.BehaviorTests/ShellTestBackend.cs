using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Core.Messages.System;
using Polhem.Core.Exceptions;
using Polhem.Core.Serialization;
using Polhem.Definition;
using Polhem.Definition.Identity;
using Polhem.Definition.Settings;
using Polhem.UI.Core;
using Polhem.Web.Blazor.Components;
using Polhem.Web.Blazor.Identity;
using Polhem.Web.Blazor.Shell;

namespace Polhem.Web.Blazor.BehaviorTests
{
    /// <summary>
    /// Stands in for the backend of the shell: one company, one menu, and a language switch that records what it is
    /// asked for, for the shared shell tests and the browser tests.
    /// </summary>
    public sealed class ShellTestBackend
    {
        public const string Company = "ACME";

        /// <summary>A second company the account can sign in to.</summary>
        public const string OtherCompany = "GLOBEX";

        /// <summary>
        /// Initializes a new instance of <see cref="ShellTestBackend"/>.
        /// </summary>
        public ShellTestBackend()
        {
            Server = new FakeApiServer()
                .On<LoginRequest>($"{SysProgIds.System}.{SystemActions.Login}", request =>
                {
                    LastLogin = (request.CompanyId, request.UserId, request.Password);
                    LoginCount++;
                    return string.Equals(request.CompanyId, Company, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(request.CompanyId, OtherCompany, StringComparison.OrdinalIgnoreCase)
                        ? new LoginResponse
                        {
                            AccessToken = Guid.NewGuid(),
                            UserId = request.UserId,
                            UserName = "Demo User",
                            ProgramCapabilities = new Dictionary<string, PermissionActions> { [SysProgIds.User] = PermissionActions.Read },
                            Company = new CompanyInfo
                            {
                                CompanyId = request.CompanyId,
                                CompanyName = request.CompanyId == OtherCompany ? "Globex" : "Acme Corp",
                                IsInGroup = IsInGroup,
                                IsHeadCompany = IsHeadCompany,
                            },
                        }
                        : throw new UserMessageException("Invalid username or password.");
                })
                .On<OperatorLoginRequest>($"{SysProgIds.System}.{SystemActions.OperatorLogin}", request =>
                {
                    LastOperatorLogin = (request.OperatorId, request.Password);
                    return request.OperatorId == OperatorId
                        ? new OperatorLoginResponse { AccessToken = Guid.NewGuid(), OperatorId = OperatorId, OperatorName = "Ops" }
                        : throw new UserMessageException("Invalid username or password.");
                })
                .On<ListSignInProvidersRequest>($"{SysProgIds.System}.{SystemActions.ListSignInProviders}",
                    _ => new ListSignInProvidersResponse { StartUrl = StartUrl, Providers = [.. SignInProviders] })
                .On<OperatorExternalLoginRequest>($"{SysProgIds.System}.{SystemActions.OperatorExternalLogin}", request =>
                {
                    ExternalLogins.Add((request.ProviderId, request.Code, request.CodeVerifier));
                    return request.Code switch
                    {
                        LinkedCode => new OperatorExternalLoginResponse { AccessToken = Guid.NewGuid(), OperatorId = OperatorId, OperatorName = "Ops" },
                        NewIdentityCode => new OperatorExternalLoginResponse { LinkTicket = LinkTicket, IdentityName = "pat@example.com" },
                        _ => throw new UserMessageException("The external sign-in was not accepted."),
                    };
                })
                .On<LinkOperatorIdentityRequest>($"{SysProgIds.System}.{SystemActions.LinkOperatorIdentity}", request =>
                {
                    Links.Add((request.LinkTicket, request.CodeVerifier, request.OperatorId));
                    return request.Password == CurrentPassword
                        ? new LinkOperatorIdentityResponse { AccessToken = Guid.NewGuid(), OperatorId = OperatorId, OperatorName = "Ops" }
                        : throw new UserMessageException("Invalid username or password.");
                })
                .On<LogoutRequest>($"{SysProgIds.System}.{SystemActions.Logout}", _ =>
                {
                    LogoutTokens.Add(Server!.LastAccessToken);
                    return new LogoutResponse();
                })
                .On<ChangePasswordRequest>($"{SysProgIds.System}.{SystemActions.ChangePassword}", request =>
                {
                    if (request.CurrentPassword != CurrentPassword) throw new UserMessageException("The current password is incorrect.");
                    PasswordChanges.Add(request.NewPassword);
                    return new ChangePasswordResponse();
                })
                .On<GetDefineRequest>($"{SysProgIds.System}.{SystemActions.GetDefine}",
                    _ => MenuFailure is not null
                        ? throw new UserMessageException(MenuFailure)
                        : new GetDefineResponse { Xml = XmlCodec.Serialize(Menu ?? BuildMenu()) });
        }

        /// <summary>The id of the one deployment operator the backend signs in.</summary>
        public const string OperatorId = "ops1";

        /// <summary>The password the backend accepts as the current one when a user changes it.</summary>
        public const string CurrentPassword = "secret";

        /// <summary>The code of an identity that is linked to the operator.</summary>
        public const string LinkedCode = "linked-code";

        /// <summary>The code of an identity that is linked to no operator.</summary>
        public const string NewIdentityCode = "new-identity-code";

        /// <summary>The ticket the backend issues for that identity.</summary>
        public const string LinkTicket = "link-ticket";

        /// <summary>Gets or sets the address that starts an external sign-in, empty for a server without one.</summary>
        public string StartUrl { get; set; } = "https://erp.example.com/auth/external/operator/start";

        /// <summary>Gets the identity providers the sign-in page offers.</summary>
        public List<SignInProvider> SignInProviders { get; } =
        [
            new() { ProviderId = "entra", ProviderName = "Contoso Entra" },
            new() { ProviderId = "google", ProviderName = "Google" },
        ];

        /// <summary>Gets the codes the front end sent, with the verifier of each.</summary>
        public List<(string ProviderId, string Code, string Verifier)> ExternalLogins { get; } = [];

        /// <summary>Gets the links the front end asked for.</summary>
        public List<(string Ticket, string Verifier, string OperatorId)> Links { get; } = [];

        /// <summary>Gets or sets whether the company signed in to belongs to a group.</summary>
        public bool IsInGroup { get; set; }

        /// <summary>Gets or sets whether the company signed in to is the head company.</summary>
        public bool IsHeadCompany { get; set; }

        /// <summary>Gets the passwords users changed theirs to, in order.</summary>
        public List<string> PasswordChanges { get; } = [];

        /// <summary>How many sessions were ended on the server.</summary>
        public int LogoutCount => LogoutTokens.Count;

        /// <summary>The access tokens of the sessions that were ended on the server.</summary>
        public List<Guid> LogoutTokens { get; } = [];

        public FakeApiServer Server { get; }

        public (string OperatorId, string Password)? LastOperatorLogin { get; private set; }

        public (string CompanyId, string UserId, string Password)? LastLogin { get; private set; }

        public int LoginCount { get; private set; }

        public MenuSettings? Menu { get; set; }

        public string? MenuFailure { get; set; }

        public List<string> SwitchedTo { get; } = [];

        /// <summary>Registers what the shell needs, with its client calling this backend.</summary>
        /// <param name="services">The service collection.</param>
        /// <param name="configure">Changes the options.</param>
        /// <param name="withSwitcher">Whether the host offers a language switch.</param>
        public void Register(IServiceCollection services, Action<PolhemShellOptions>? configure = null, bool withSwitcher = true)
        {
            var options = new PolhemShellOptions
            {
                AppTitle = "Acme App",
                SignInHint = "Use demo / demo.",
                DefaultCompanyId = Company,
                DefaultUserId = "demo",
            };
            configure?.Invoke(options);
            services.AddSingleton(options);
            services.AddSingleton<IBlazorDefinitionOptions>(new DefinitionOptions());
            services.AddScoped(_ => Server.CreateClient());
            services.AddScoped(sp => new BlazorUserContext(sp.GetRequiredService<Polhem.Api.Client.PolhemApiClient>(), string.Empty));
            services.AddScoped<IUserContext>(sp => sp.GetRequiredService<BlazorUserContext>());
            if (withSwitcher) services.AddSingleton<IShellLanguageSwitcher>(new Switcher(SwitchedTo));
        }

        private static MenuSettings BuildMenu()
        {
            var settings = new MenuSettings();
            var folder = new MenuFolder("sales", "Sales");
            folder.Items!.Add(new MenuEntry("order", "Order", "Orders"));
            settings.Items!.Add(folder);
            return settings;
        }

        private sealed class DefinitionOptions : IBlazorDefinitionOptions
        {
            public string DefaultLanguage => string.Empty;

            public bool UseDefinitionLoader => false;
        }

        private sealed class Switcher(List<string> switchedTo) : IShellLanguageSwitcher
        {
            public void Switch(PolhemShellLanguage language) => switchedTo.Add(language.Culture);
        }
    }
}
