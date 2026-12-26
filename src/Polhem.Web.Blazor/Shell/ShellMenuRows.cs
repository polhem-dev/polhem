using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Api.Client;
using Polhem.Api.Client.Definitions;
using Polhem.Core.Serialization;
using Polhem.Definition.Language;
using Polhem.Definition.Settings;
using Polhem.UI.Core;
using Polhem.UI.Core.Accounts;
using Polhem.UI.Core.Navigation;
using Polhem.Web.Blazor.Components;

namespace Polhem.Web.Blazor.Shell
{
    /// <summary>
    /// Turns the server's <see cref="MenuSettings"/> into the flat rows the shell's menu shows.
    /// </summary>
    /// <remarks>
    /// The rows follow <see cref="MenuRows.Flatten"/>, which every UI head shares. Captions follow the circuit's UI culture through the
    /// menu's language resources when the definition loader is on.
    /// </remarks>
    internal static class ShellMenuRows
    {
        /// <summary>
        /// Fetches the menu over the circuit's client and returns its rows.
        /// </summary>
        /// <param name="client">The circuit's client.</param>
        /// <param name="options">The package options, which decide whether captions are localized.</param>
        /// <param name="cancellationToken">A token that cancels the fetches.</param>
        public static async Task<IReadOnlyList<ShellMenuRow>> LoadAsync(PolhemApiClient client, IBlazorDefinitionOptions options,
            CancellationToken cancellationToken = default)
        {
            var access = new ClientDefineAccess(client.System);
            var settings = await access.GetMenuSettingsAsync(cancellationToken).ConfigureAwait(true);
            string lang = CultureInfo.CurrentUICulture.Name;
            MenuLocalizer? localizer = options.UseDefinitionLoader
                ? await new FormDefinitionLoader(access, options.DefaultLanguage)
                    .GetMenuLocalizerAsync(lang, cancellationToken).ConfigureAwait(true)
                : null;

            return Flatten(settings.Items, node => localizer?.GetCaption(node, lang) ?? node.Caption);
        }

        /// <summary>
        /// Loads the rows like <see cref="LoadAsync"/>, or returns the message of the failure instead of throwing it.
        /// </summary>
        /// <remarks>
        /// A component that lets the exception escape its initialization tears the circuit down, so the shell's
        /// components show the message instead.
        /// </remarks>
        public static async Task<(IReadOnlyList<ShellMenuRow>? Rows, string? Error)> TryLoadAsync(PolhemApiClient client,
            IBlazorDefinitionOptions options, CancellationToken cancellationToken = default)
        {
            try
            {
                return (await LoadAsync(client, options, cancellationToken).ConfigureAwait(true), null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Boundary: as in the other components, the failure may be a user message, a refusal, a
                // JSON-RPC error or an unreachable server, and each is reported by its message.
                return (null, ex.Message);
            }
        }

        /// <summary>
        /// Loads the rows like <see cref="TryLoadAsync"/>, with the page of the head company's accounts for a user of another
        /// company of its group.
        /// </summary>
        /// <param name="client">The circuit's client.</param>
        /// <param name="options">The package options, which decide whether captions are localized.</param>
        /// <param name="services">The circuit's services, for the user's context and the text.</param>
        /// <remarks>
        /// The server is asked whether the deployment is a group, and only for a user who could see the page.
        /// <see cref="Polhem.Core.SysInfo.IsGroupDeployment"/> does not say: a Blazor head that calls a server over JSON-RPC
        /// never sets it.
        /// </remarks>
        public static async Task<(IReadOnlyList<ShellMenuRow>? Rows, string? Error)> TryLoadMenuAsync(PolhemApiClient client,
            IBlazorDefinitionOptions options, IServiceProvider? services)
        {
            var (rows, error) = await TryLoadAsync(client, options).ConfigureAwait(true);
            if (rows is null || !GroupAccountRules.IsOffered(isGroupDeployment: true, services?.GetService<IUserContext>()))
                return (rows, error);
            try
            {
                var response = await client.System.GetCommonConfigurationAsync().ConfigureAwait(true);
                return XmlCodec.Deserialize<CommonConfiguration>(response.CommonConfiguration) is { IsGroupDeployment: true }
                    ? (WithGroupAccounts(rows, PolhemUIText.Get(PolhemBlazorText.GetLocalizer(services), PolhemUIText.GroupAccounts)), null)
                    : (rows, null);
            }
            catch (Exception)
            {
                // Boundary: the same failures as in `TryLoadAsync`. The menu itself was read, so only the page is left out.
                return (rows, null);
            }
        }

        /// <summary>Adds the page of the head company's accounts after the form of the login accounts.</summary>
        /// <param name="rows">The menu's rows.</param>
        /// <param name="caption">The page's caption.</param>
        internal static IReadOnlyList<ShellMenuRow> WithGroupAccounts(IReadOnlyList<ShellMenuRow> rows, string caption)
            => GroupAccountRules.AddToMenu(rows, row => row.ProgId, () => new ShellMenuRow(caption, GroupAccountRules.PageId));

        internal static IReadOnlyList<ShellMenuRow> Flatten(MenuNodeCollection? nodes, Func<MenuNodeBase, string> caption)
            => MenuRows.Flatten(nodes, caption, header => new ShellMenuRow(header, null),
                (text, progId) => new ShellMenuRow(text, progId));
    }
}
