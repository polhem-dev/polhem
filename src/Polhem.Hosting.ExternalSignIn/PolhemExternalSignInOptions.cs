namespace Polhem.Hosting.ExternalSignIn
{
    /// <summary>
    /// What external sign-in needs to know about the deployment. The identity providers are not here: an operator manages
    /// them while the host runs.
    /// </summary>
    public sealed class PolhemExternalSignInOptions
    {
        /// <summary>
        /// Gets or sets the address browsers reach this host at, such as <c>https://erp.example.com</c>, with the path base
        /// when it has one. It must use https, except on a loopback address.
        /// </summary>
        /// <remarks>
        /// It is configured rather than taken from a request, whose Host header the caller chooses.
        /// </remarks>
        public string PublicBaseUrl { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the path the endpoints are under. The address to register at a provider is
        /// <see cref="PublicBaseUrl"/>, this path and <c>/callback</c>.
        /// </summary>
        public string PathPrefix { get; set; } = "/auth/external";

        /// <summary>
        /// Gets the addresses a front end may be sent back to with a one-time code.
        /// </summary>
        /// <remarks>
        /// Each is an https address, a custom scheme, or for a desktop application <c>http://127.0.0.1/path</c>, which matches
        /// any port. They are compared exactly.
        /// </remarks>
        public IList<string> ReturnUrls { get; } = [];

        /// <summary>
        /// Gets or sets how long a one-time code can be redeemed. Ten minutes at most.
        /// </summary>
        public TimeSpan CodeLifetime { get; set; } = TimeSpan.FromMinutes(1);

        /// <summary>
        /// Gets or sets how the client for the requests to the identity providers is obtained, for example for a proxy;
        /// <c>null</c> uses one of the package's own.
        /// </summary>
        public Func<IServiceProvider, HttpClient>? HttpClientFactory { get; set; }
    }
}
