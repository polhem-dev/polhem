using System.ComponentModel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Northwind.Blazor.Demo;

namespace Polhem.Northwind.Backend.UnitTests
{
    public class DemoSiteRedirectTests
    {
        [Theory]
        [InlineData("/fluent", "/")]
        [InlineData("/fluent/", "/")]
        [InlineData("/fluent/form/Order", "/")]
        [InlineData("/fluent//example.com", "/")]
        [InlineData("/fluent-wasm/", "/wasm/")]
        [InlineData("/fluent-wasm//example.com", "/wasm/")]
        [DisplayName("An address of a removed Fluent UI head redirects to the start page of the MudBlazor head")]
        public async Task RemovedHead_RedirectsToItsReplacement(string path, string target)
        {
            var context = await RequestAsync(path);

            Assert.Equal(StatusCodes.Status301MovedPermanently, context.Response.StatusCode);
            Assert.Equal(target, context.Response.Headers.Location.ToString());
        }

        [Theory]
        [InlineData("/")]
        [InlineData("/wasm/")]
        [InlineData("/fluently")]
        [DisplayName("Any other address reaches the rest of the pipeline")]
        public async Task OtherPath_IsNotRedirected(string path)
        {
            var context = await RequestAsync(path);

            Assert.Equal(StatusCodes.Status204NoContent, context.Response.StatusCode);
        }

        private static async Task<HttpContext> RequestAsync(string path)
        {
            await using var services = new ServiceCollection().BuildServiceProvider();
            var app = new ApplicationBuilder(services);
            app.UseRemovedHeadRedirects();
            app.Run(context =>
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return Task.CompletedTask;
            });
            var context = new DefaultHttpContext { RequestServices = services };
            context.Request.Path = path;

            await app.Build()(context);

            return context;
        }
    }
}
