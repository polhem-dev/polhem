# ADR-073: Operators can sign in through an OpenID Connect provider, relayed by the server

## Status

**Accepted (2027-01-01)**. The implementation is tracked in
[#762](https://github.com/polhem-dev/polhem/issues/762).

Extends [ADR-071](adr-071-user-accounts-owned-by-a-company.md) decision 10, which gives the deployment operators accounts
of their own in `st_operator`. Accounts of a company are left to
[#887](https://github.com/polhem-dev/polhem/issues/887).

## Context

Operators manage the deployment itself: API keys, companies, tenants. Their only credential was a password. An
organization that already signs its people in through Entra ID or Google Workspace, with a second factor, wants the same
here.

Front ends are of several kinds: Blazor Server, Avalonia on the desktop, WebAssembly. Most of them cannot keep a client
secret, and each would need its own registration at the provider.

## Decision

### 1. The server is the client of the provider, and the front end gets a one-time code

The browser opens a start address on the server, goes to the provider and comes back to the server, which exchanges the
provider's code, verifies the ID token and redirects to the front end with a code of its own. The front end exchanges
that code through JSON-RPC. The client secret and the provider's tokens stay on the server, every kind of front end works
the same way, and the provider needs one registration.

The code is removed when it is exchanged, lasts a minute by default, and works only with the verifier whose hash opened the sign-in. Somebody who sees
the redirect cannot use it.

### 2. Polhem.OAuth2 runs the OpenID Connect flow

`Polhem.OAuth2.AspNetCore` has the relay and lets a host supply its clients at run time. What Polhem lacked was added
there ([polhem-oauth2#120](https://github.com/polhem-dev/polhem-oauth2/issues/120)), not worked around here. The version
range covers one minor, because a 1.x minor of that package may contain breaking changes.

### 3. An identity is an issuer and a subject, linked to one account with its password

`st_operator_identity` links an issuer and subject to an operator. The first sign-in of an identity gives a ticket and no
session; the operator proves the account with its id and password, and the link is made. Afterwards the identity alone
signs in.

- **Never by email or name.** A provider may let its users choose either, and a tenant's administrator can assign an
  address that belongs to someone else.
- **No account is created.** Being known to the provider does not make anyone an operator.
- **The pair is unique by a hash.** `identity_key` is the SHA-256 of issuer and subject. Subjects are case-sensitive, and the
  collations of some databases are not, so an index on the columns themselves would take two people for one.

### 4. The providers are data, and their secrets are encrypted

Operators maintain the providers in `st_identity_provider` while the host runs. The client secret is encrypted with the
deployment's configuration encryption key, and no call returns it. Changing a provider's address requires the secret
again: otherwise whoever holds an operator's session could point the address at a server of their own and receive the
stored secret.

Changing the address or the client id can leave linked identities unable to sign in, so the save reports how many there
are and waits for a confirmation.

For Entra ID only the address of one organization is accepted. Under the shared addresses anyone with a Microsoft account
would reach the linking step. Google has one address for everybody, so there the organization limits the
application at Google; the linking step needs the operator's password either way.

### 5. The password stays

It links an identity, and it signs in when the provider is unreachable. The consequence is that disabling a person
at the provider does not disable the operator account, which the public documents say.

A password reset on the host unlinks the account's identities, because whoever knew the old password may have linked one.
An operator who changes the password keeps them.

### 6. Every refusal looks the same

An anonymous caller learns only that the sign-in was not accepted. Whether the code, the provider or the account was the
cause is in the sign-in log.

### 7. A package of its own

`Polhem.Hosting.ExternalSignIn` holds the endpoints. `Polhem.Hosting` has no ASP.NET Core dependency and keeps it that way,
and a host without external sign-in gets no OAuth2 package. The rules are in `Polhem.Business`, behind
`IExternalSignInService`, whose absence turns the feature off.

## Consequences

- A host on several servers must share an `IDistributedCache` and the Data Protection keys.
- A front end that loads the backend in its own process has no address a provider can return to, and no external sign-in.
- `DeploymentAction` gains `ManageIdentityProvider`. Like the company actions it accepts only an operator's session or the host itself,
  whatever a host's own `IDeploymentAuthorizationService` grants.
- Linking and unlinking are recorded on the change axis, and sign-ins on the sign-in axis.

## Alternatives considered

**Each front end is a client of the provider.** It removes the relay, but a desktop or WebAssembly client cannot keep a
secret, the server would have to verify tokens issued to several clients, and each front end needs its registration.

**Link by a verified email address.** It saves the operator one step and makes the provider's address book an authority
over who operates the deployment.

**Providers in `SystemSettings.xml`.** It needs access to the host and a restart to add a provider or replace an expired
secret.
