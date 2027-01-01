# Polhem.Hosting.ExternalSignIn

> External sign-in of the deployment operators of a Polhem backend through OpenID Connect, for hosts on ASP.NET Core.

[繁體中文](README.zh-TW.md)

## Architecture Position

- **Layer**: Composition root (ASP.NET Core)
- **Position in the dependency graph**: see [Project Dependency Map](../../docs/en/architecture/dependency-map.md).
- The sign-in rules are in `Polhem.Business`, behind `IExternalSignInService`; this package implements that interface over
  `Polhem.OAuth2.AspNetCore`. What external sign-in does and does not do is in
  [Permission & Authorization, Part 3](../../docs/en/security/permission-authorization.md#external-sign-in-of-operators).

## Target Framework

- `net10.0`

## Setup

```csharp
builder.Services.AddPolhemExternalSignIn(options =>
{
    // The address browsers reach this host at.
    options.PublicBaseUrl = "https://erp.example.com";

    // Where a front end takes the one-time code.
    options.ReturnUrls.Add("https://erp.example.com/operator/sign-in");
});

var app = builder.Build();
app.MapPolhemExternalSignIn();
```

`/operator/sign-in` is the operator page of the Blazor Server shell, which takes the code itself. When that site runs on
another host than the backend, this is still the backend's configuration, with the site's address in `ReturnUrls`.

To develop without https, `PublicBaseUrl` can be `http://localhost:5300`, which providers accept as a redirect address. The
return address must then be `http://127.0.0.1/operator/sign-in`, which matches any port, and the site is opened at `127.0.0.1`.

Then:

1. **Set a configuration encryption key** for the deployment. The client secrets are encrypted with it, and saving a provider
   is refused without one.
2. **Update the common database** with `db upgrade`, which creates `st_identity_provider` and `st_operator_identity`. An existing
   deployment also adds both tables to its `DbCategorySettings.xml`.
3. **Register an application at the provider** as a web application, with `{PublicBaseUrl}/auth/external/callback` as its
   redirect address, which the console's **Sign-in providers** page shows. The provider must return an ID token.
4. **Add the provider** on that page, or with `SaveIdentityProvider`, as a signed-in operator: an id, a name, the address, the
   client id and the client secret. Microsoft Entra ID is set up for one organization: the page asks for its directory
   (tenant) ID, and the address is `https://login.microsoftonline.com/{directory id}/v2.0`. The shared addresses such as
   `common` are refused.

## Calling It From a Front End

1. Call `ListSignInProviders` and show a button for each provider.
2. Create a random verifier, keep it, and open `StartUrl` in the browser with `provider`, `return_url` and `code_challenge`, the
   base64url SHA-256 of the verifier.
3. The browser comes back to the return address with `code`, or with `error` when the sign-in failed.
4. Call `OperatorExternalLogin` with the provider, the code and the verifier. A result with a `LinkTicket` has no session: ask
   for the operator id and password, and call `LinkOperatorIdentity` with the ticket and the same verifier.

`SystemApiConnector` in `Polhem.Api.Client` has a method for each call. A desktop application registers a loopback return
address, `http://127.0.0.1/path`, which matches any port.

## Running on Several Servers

The start, the callback and the redemption of one sign-in may reach different servers, so they must share:

- an `IDistributedCache`, registered before `AddPolhemExternalSignIn`. Without one, codes and tickets are in the memory of each
  process.
- the ASP.NET Core Data Protection keys, which protect the cookie of a sign-in in progress and the codes and tickets in the cache.

## Security Notes

- Both endpoints are open to anyone, as signing in needs. `MapPolhemExternalSignIn` returns a builder, so the host can limit
  their rate.
- Anyone with a Google account can reach the step that links an identity, which still needs an operator's password. To keep it
  to one organization, register the application at Google as internal.
- A client from `HttpClientFactory` must not follow redirects.
- A host that loads the backend in its own process and serves no HTTP has no address a provider can return to, so external
  sign-in is not available there.
- The server sends requests to the address an operator enters as a provider. Only a signed-in operator can set it.
