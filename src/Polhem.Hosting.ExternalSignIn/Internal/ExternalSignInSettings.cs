namespace Polhem.Hosting.ExternalSignIn.Internal
{
    /// <summary>
    /// The checked form of <see cref="PolhemExternalSignInOptions"/>.
    /// </summary>
    internal sealed class ExternalSignInSettings
    {
        private ExternalSignInSettings(string baseUrl, string pathPrefix, Func<IServiceProvider, HttpClient>? httpClientFactory)
        {
            StartPath = pathPrefix + "/operator/start";
            CallbackPath = pathPrefix + "/callback";
            StartUrl = baseUrl + StartPath;
            CallbackUrl = baseUrl + CallbackPath;
            HttpClientFactory = httpClientFactory;
        }

        public string StartPath { get; }

        public string CallbackPath { get; }

        public string StartUrl { get; }

        public string CallbackUrl { get; }

        public Func<IServiceProvider, HttpClient>? HttpClientFactory { get; }

        public static ExternalSignInSettings Create(PolhemExternalSignInOptions options)
        {
            if (!Uri.TryCreate(options.PublicBaseUrl, UriKind.Absolute, out var uri)
                || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
                || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            {
                throw new ArgumentException(
                    $"{nameof(options.PublicBaseUrl)} must be an absolute https address, or http on a loopback address, without a query or fragment.",
                    nameof(options));
            }
            string prefix = options.PathPrefix ?? string.Empty;
            if (prefix.Length < 2 || prefix[0] != '/' || prefix[^1] == '/' || prefix.AsSpan().ContainsAny("?#{} "))
            {
                throw new ArgumentException($"{nameof(options.PathPrefix)} must start with a slash, end without one, and be a plain path.",
                    nameof(options));
            }
            return new ExternalSignInSettings(options.PublicBaseUrl.TrimEnd('/'), prefix, options.HttpClientFactory);
        }
    }
}
