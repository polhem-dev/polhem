using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polhem.Business.Security;
using Polhem.Core.Security;
using Polhem.Definition.Identity;
using Polhem.Definition.Security;

namespace Polhem.Hosting.ExternalSignIn.UnitTests
{
    /// <summary>
    /// A host with external sign-in, a <see cref="FakeProvider"/>, and a browser that keeps cookies and follows no redirect.
    /// </summary>
    internal sealed class SignInHost : IAsyncDisposable, IIdentityProviderService
    {
        public const string ReturnUrl = "https://erp.example.com/signed-in";
        public const string ClientSecret = "the-client-secret";

        private readonly WebApplication _app;
        private readonly HttpClient _browser = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
        private readonly Dictionary<string, string> _cookies = [];

        private SignInHost(Action<PolhemExternalSignInOptions>? configure)
        {
            var protector = new ConfigSecretProtector(AesCbcHmacKeyGenerator.GenerateCombinedKey());
            Info = new IdentityProviderInfo
            {
                ProviderId = "google", ProviderName = "Corp", Issuer = FakeProvider.Issuer, ClientId = "client",
                ProtectedClientSecret = protector.Protect(ClientSecret), Enabled = true,
            };
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders().AddProvider(new LogRecorder(Logs)).SetMinimumLevel(LogLevel.Trace);
            builder.Services.AddSingleton<IIdentityProviderService>(this);
            builder.Services.AddSingleton<IConfigSecretProtector>(protector);
            builder.Services.AddSingleton<TimeProvider>(Clock);
            builder.Services.AddPolhemExternalSignIn(options =>
            {
                options.PublicBaseUrl = "https://erp.example.com/";
                options.ReturnUrls.Add(ReturnUrl);
                options.ReturnUrls.Add("http://127.0.0.1/callback");
                options.HttpClientFactory = _ => new HttpClient(Provider, disposeHandler: false);
                configure?.Invoke(options);
            });
            _app = builder.Build();
            _app.MapPolhemExternalSignIn();
        }

        public FakeProvider Provider { get; } = new();

        public ShiftedClock Clock { get; } = new();

        public ConcurrentQueue<string> Logs { get; } = [];

        public IdentityProviderInfo Info { get; set; }

        /// <summary>Gets or sets what reading the providers throws.</summary>
        public Exception? ReadFailure { get; set; }

        public string Verifier { get; } = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        public IExternalSignInService Service => _app.Services.GetRequiredService<IExternalSignInService>();

        public static async Task<SignInHost> StartAsync(Action<PolhemExternalSignInOptions>? configure = null)
        {
            var host = new SignInHost(configure);
            await host._app.StartAsync();
            return host;
        }

        public IdentityProviderSet Get(string scope)
            => ReadFailure is null ? new IdentityProviderSet(scope, [Info]) : throw ReadFailure;

        public void Remove(string scope) { }

        /// <summary>Opens the address that starts a sign-in.</summary>
        public Task<HttpResponseMessage> OpenStartAsync(string provider = "google", string returnUrl = ReturnUrl, string? challenge = null)
            => SendAsync(QueryHelpers.AddQueryString("/auth/external/operator/start", new Dictionary<string, string?>
            {
                ["provider"] = provider,
                ["return_url"] = returnUrl,
                ["code_challenge"] = challenge ?? WebEncoders.Base64UrlEncode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(Verifier))),
            }));

        /// <summary>Starts a sign-in and returns from the provider, with a code or the given error.</summary>
        public async Task<HttpResponseMessage> SignInAsync(string returnUrl = ReturnUrl, string? error = null, Action? beforeCallback = null)
        {
            var start = await OpenStartAsync(returnUrl: returnUrl);
            Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
            var query = QueryHelpers.ParseQuery(start.Headers.Location!.Query);
            beforeCallback?.Invoke();
            return await SendAsync(QueryHelpers.AddQueryString("/auth/external/callback", new Dictionary<string, string?>
            {
                ["state"] = query["state"].ToString(),
                [error is null ? "code" : "error"] = error ?? "provider-code",
            }));
        }

        public static string ReadReturned(HttpResponseMessage response, string name)
            => QueryHelpers.ParseQuery(response.Headers.Location!.Query).GetValueOrDefault(name).ToString();

        public async Task<HttpResponseMessage> SendAsync(string pathAndQuery)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, _app.Urls.First() + pathAndQuery);
            // The cookies are marked secure, which a cookie container would not send to this plain test address.
            if (_cookies.Count > 0) { request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(pair => $"{pair.Key}={pair.Value}"))); }
            var response = await _browser.SendAsync(request);
            if (response.Headers.TryGetValues("Set-Cookie", out var values))
            {
                foreach (string[] parts in values.Select(value => value.Split(';')[0].Split('=', 2))) { _cookies[parts[0]] = parts[1]; }
            }
            return response;
        }

        public async ValueTask DisposeAsync()
        {
            _browser.Dispose();
            await _app.DisposeAsync();
            Provider.Dispose();
        }

        /// <summary>The system clock, which a test moves forward.</summary>
        internal sealed class ShiftedClock : TimeProvider
        {
            public TimeSpan Shift { get; set; }
            public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Shift;
        }

        private sealed class LogRecorder(ConcurrentQueue<string> logs) : ILoggerProvider, ILogger
        {
            public ILogger CreateLogger(string categoryName) => new Category(logs, categoryName);
            public void Dispose() { }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }

            // The server's own request log writes the address of each request; only what the package logs is recorded.
            private sealed class Category(ConcurrentQueue<string> logs, string name) : ILogger
            {
                public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
                public bool IsEnabled(LogLevel logLevel) => name.StartsWith("Polhem.", StringComparison.Ordinal);
                public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                {
                    if (IsEnabled(logLevel)) { logs.Enqueue(formatter(state, exception) + exception); }
                }
            }
        }
    }
}
