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
                .On<GetCommonConfigurationRequest>($"{SysProgIds.System}.{SystemActions.GetCommonConfiguration}", _ =>
                {
                    ConfigurationReads++;
                    if (ConfigurationFailure is not null) throw new UserMessageException(ConfigurationFailure);
                    return new GetCommonConfigurationResponse
                    {
                        CommonConfiguration = XmlCodec.Serialize(new CommonConfiguration { IsGroupDeployment = IsGroupDeployment }),
                    };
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

        /// <summary>Gets or sets whether the server's companies form a group.</summary>
        public bool IsGroupDeployment { get; set; }

        /// <summary>Gets or sets whether the company signed in to is the head company.</summary>
        public bool IsHeadCompany { get; set; }

        /// <summary>Gets or sets the message the server refuses to give its configuration with, or <c>null</c>.</summary>
        public string? ConfigurationFailure { get; set; }

        /// <summary>Gets how often the server was asked for its configuration.</summary>
        public int ConfigurationReads { get; private set; }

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
