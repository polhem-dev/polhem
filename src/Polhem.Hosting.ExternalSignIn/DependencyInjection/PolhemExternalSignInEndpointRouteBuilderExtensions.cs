using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polhem.Hosting.ExternalSignIn;
using Polhem.Hosting.ExternalSignIn.Internal;
using Polhem.OAuth2.AspNetCore;

namespace Microsoft.AspNetCore.Builder
{
    /// <summary>
    /// Maps the endpoints of external sign-in.
    /// </summary>
    public static class PolhemExternalSignInEndpointRouteBuilderExtensions
    {
        /// <summary>
        /// Maps the endpoint that starts an operator's sign-in, <c>operator/start</c>, and the one the provider returns to,
        /// <c>callback</c>, under <see cref="PolhemExternalSignInOptions.PathPrefix"/>.
        /// </summary>
        /// <param name="endpoints">The endpoint route builder.</param>
        /// <returns>A builder for both endpoints, for example to limit their rate.</returns>
        /// <remarks>Both are open to anyone, as signing in needs.</remarks>
        /// <exception cref="InvalidOperationException">External sign-in is not registered.</exception>
        public static IEndpointConventionBuilder MapPolhemExternalSignIn(this IEndpointRouteBuilder endpoints)
        {
            ArgumentNullException.ThrowIfNull(endpoints);
            var services = endpoints.ServiceProvider;
            var settings = services.GetService<ExternalSignInSettings>()
                ?? throw new InvalidOperationException("External sign-in is not registered. Call AddPolhemExternalSignIn.");
            var manager = services.GetRequiredService<OAuth2Manager>();
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ExternalSignInEndpoints).Namespace!);

            var group = endpoints.MapGroup(string.Empty);
            group.MapGet(settings.StartPath, context => ExternalSignInEndpoints.StartAsync(context, manager, logger));
            // A provider may answer with a form post.
            group.MapMethods(settings.CallbackPath, [HttpMethods.Get, HttpMethods.Post],
                context => ExternalSignInEndpoints.CallbackAsync(context, manager, logger));
            group.AllowAnonymous();
            return group;
        }
    }
}
