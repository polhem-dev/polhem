using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Polhem.Hosting.ExternalSignIn.UnitTests
{
    /// <summary>
    /// An OpenID Connect provider that answers the requests of the host in memory.
    /// </summary>
    internal sealed class FakeProvider : HttpMessageHandler
    {
        public const string Issuer = "https://login.example.com";
        public const string AccessToken = "provider-access-token";

        private static readonly string[] s_authenticationMethods = ["client_secret_basic"];

        public string DocumentIssuer { get; set; } = Issuer;
        public string? DiscoveryBody { get; set; }
        public HttpStatusCode DiscoveryStatus { get; set; } = HttpStatusCode.OK;
        public bool Unreachable { get; set; }
        public bool ReturnIdToken { get; set; } = true;
        public string Subject { get; set; } = "subject-1";
        public int Requests { get; private set; }
        public int DiscoveryRequests { get; private set; }

        /// <summary>Gets the Authorization header and the body of the last token request.</summary>
        public (string? Authorization, string Body) TokenRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            if (Unreachable) { throw new HttpRequestException("refused", new IOException("10.0.0.1")); }
            switch (request.RequestUri!.AbsolutePath)
            {
                case "/.well-known/openid-configuration":
                    DiscoveryRequests++;
                    return Json(DiscoveryStatus, DiscoveryBody ?? JsonSerializer.Serialize(new Dictionary<string, object>
                    {
                        ["issuer"] = DocumentIssuer,
                        ["authorization_endpoint"] = Issuer + "/authorize",
                        ["token_endpoint"] = Issuer + "/token",
                        ["userinfo_endpoint"] = Issuer + "/userinfo",
                        ["token_endpoint_auth_methods_supported"] = s_authenticationMethods,
                    }));
                case "/token":
                    TokenRequest = (request.Headers.Authorization?.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken));
                    var token = new Dictionary<string, object> { ["access_token"] = AccessToken, ["token_type"] = "Bearer", ["expires_in"] = 3600 };
                    if (ReturnIdToken) { token["id_token"] = CreateIdToken(); }
                    return Json(HttpStatusCode.OK, JsonSerializer.Serialize(token));
                case "/userinfo":
                    return Json(HttpStatusCode.OK, JsonSerializer.Serialize(new { sub = Subject, name = "Pat Example", email = "pat@example.com" }));
                default:
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
            }
        }

        private string CreateIdToken()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return Encode(new { alg = "RS256", typ = "JWT" }) + "." + Encode(new
            {
                iss = Issuer, aud = "client", sub = Subject, iat = now, exp = now + 300, name = "Pat Example",
            }) + "." + WebEncoders.Base64UrlEncode([1, 2, 3]);
        }

        private static string Encode(object value) => WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(value));

        private static HttpResponseMessage Json(HttpStatusCode status, string body)
            => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
