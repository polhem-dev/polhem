namespace Polhem.Definition.Identity
{
    /// <summary>
    /// How the back end sends its client secret to an external identity provider.
    /// </summary>
    public enum IdentityProviderClientAuthentication
    {
        /// <summary>As the discovery document of the provider says.</summary>
        Automatic = 0,

        /// <summary>In the body of the token request (<c>client_secret_post</c>).</summary>
        Post = 1,

        /// <summary>In the authorization header of the token request (<c>client_secret_basic</c>).</summary>
        Basic = 2
    }
}
