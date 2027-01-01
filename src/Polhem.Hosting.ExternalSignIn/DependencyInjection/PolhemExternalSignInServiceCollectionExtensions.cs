using Microsoft.Extensions.DependencyInjection.Extensions;
using Polhem.Business.Security;
using Polhem.Hosting.ExternalSignIn;
using Polhem.Hosting.ExternalSignIn.Internal;

namespace Microsoft.Extensions.DependencyInjection
{
    /// <summary>
    /// Registers external sign-in for the deployment operators.
    /// </summary>
    public static class PolhemExternalSignInServiceCollectionExtensions
    {
        /// <summary>
        /// Registers external sign-in. Map its endpoints with
        /// <see cref="Microsoft.AspNetCore.Builder.PolhemExternalSignInEndpointRouteBuilderExtensions.MapPolhemExternalSignIn"/>.
        /// </summary>
        /// <param name="services">The service collection, which also gets the Polhem framework.</param>
        /// <param name="configure">Sets the options; the public address and a return address are required.</param>
        /// <returns>The service collection.</returns>
        /// <remarks>
        /// A host that runs on several servers must share the ASP.NET Core Data Protection keys between them and register an
        /// <c>IDistributedCache</c> they share before this call: the callback, the code and the ticket of one sign-in
        /// may reach different servers. Without one, the cache is in the memory of each process.
        /// </remarks>
        /// <exception cref="ArgumentException">An option is missing or not acceptable.</exception>
        /// <exception cref="InvalidOperationException">
        /// External sign-in is already registered, or the host registers a client source or a relay of Polhem.OAuth2 itself.
        /// </exception>
        public static IServiceCollection AddPolhemExternalSignIn(
            this IServiceCollection services, Action<PolhemExternalSignInOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);
            var options = new PolhemExternalSignInOptions();
            configure(options);
            var settings = ExternalSignInSettings.Create(options);

            services.AddOAuth2AppRelay(relay =>
            {
                foreach (string url in options.ReturnUrls) { relay.AppRedirectUris.Add(url); }
                relay.CodeLifetime = options.CodeLifetime;
            });
            services.AddOAuth2ClientSource<OperatorClientSource>(options.HttpClientFactory);
            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton(settings);
            services.AddSingleton<DiscoveryReader>();
            services.AddSingleton<LinkTicketStore>();
            services.AddSingleton<IExternalSignInService, ExternalSignInService>();
            return services;
        }
    }
}
