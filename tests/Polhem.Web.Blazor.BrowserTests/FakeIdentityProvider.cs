using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Polhem.Web.Blazor.BrowserTests
{
    /// <summary>
    /// Stands in for the back end's start address and the identity provider: it sends the browser straight back.
    /// </summary>
    public sealed class FakeIdentityProvider
    {
        /// <summary>The path of the start address.</summary>
        public const string StartPath = "/fake-provider/start";

        /// <summary>Gets or sets what the browser brings back, such as <c>code=abc</c>.</summary>
        public string Answer { get; set; } = string.Empty;

        /// <summary>Gets the hash the last sign-in was started with.</summary>
        public string? Challenge { get; private set; }

        /// <summary>Maps the start address.</summary>
        /// <param name="app">The site.</param>
        public void Map(WebApplication app) => app.MapGet(StartPath, (HttpContext context) =>
        {
            Challenge = context.Request.Query["code_challenge"];
            return Results.Redirect($"{context.Request.Query["return_url"]}?{Answer}");
        });
    }
}
