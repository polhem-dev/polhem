# Business Object + custom credential check

Replace `Xxx` with your project name. Based on `apps/Polhem.Northwind/Polhem.Northwind.Backend`; when this file and that
project disagree, the project wins.

## args / result (plain POCOs)

Inherit `BusinessArgs` / `BusinessResult`; **no** serialization attributes.

```csharp
using Polhem.Business;

namespace Xxx.Server.Contracts;

public sealed class GetLevelsArgs : BusinessArgs { }          // empty args still need a type

public sealed class GetLevelsResult : BusinessResult
{
    public List<Level> Levels { get; set; } = [];            // use settable properties
}
```

Where these types live decides what a client can do with them:

- **Plain calls** (Public actions) carry JSON and are bound by property name, so a client can declare its own
  look-alike DTOs.
- **Encoded / Encrypted calls** name the body type on the envelope, and the server decodes the body into the action's
  parameter type. The client must send that exact type, so put args/results in an assembly both sides reference, and
  add its namespace to `AllowedTypeNamespaces` (define-config.md).

## Custom BO — pick the right base class

**Two base classes; choose by purpose**:

| Base class | When to use | What it brings |
|---|---|---|
| **`BusinessObject`** (`Polhem.Business`) | **Custom RPC BO** — you only want to expose your own actions | Minimal base, no CRUD; clean |
| `FormBusinessObject` (`Polhem.Business.Form`) | **ERP definition-driven form** — you want the framework's built-in `GetList`/`GetData`/`Save`/`Delete` for CRUD on a table | A full set of FormSchema-driven CRUD actions |

Most "the app's own business endpoints" should use **`BusinessObject`**; `FormBusinessObject` is for standard data
forms. (The resolver accepts any `BusinessObject` subclass for an ordinary progId.)

```csharp
using Polhem.Business;                 // BusinessObject
using Polhem.Definition;               // IBusinessObjectContext
using Polhem.Definition.Attributes;    // ApiAccessControlAttribute
using Polhem.Definition.Security;      // ApiProtectionLevel / ApiAccessRequirement
using Xxx.Server.Contracts;

namespace Xxx.Server.BusinessObjects;

public sealed class GameBO : BusinessObject
{
    // The factory calls Activator.CreateInstance(type, ctx, token, progId, isLocalCall), and the
    // BusinessObject base takes the same four arguments. Keep isLocalCall's default false: the base
    // documents why a hand-constructed BO must not be treated as a trusted local caller by default.
    public GameBO(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall) { }

    // Every action must be marked [ApiAccessControl] or it is rejected. Single args in, single result out.
    [ApiAccessControl(ApiProtectionLevel.Public, ApiAccessRequirement.Anonymous)]
    public GetLevelsResult GetLevels(GetLevelsArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return new GetLevelsResult { Levels = /* seed or DB */ };
    }
}
```

**`ApiProtectionLevel` / `ApiAccessRequirement`**: the values and what each one admits are in their XML docs
(`src/Polhem.Definition/Security/ApiProtectionLevel.cs`, `ApiAccessRequirement.cs`); this file does not copy them.
How a protection level combines with the `PayloadFormat` the client sends is in `ApiAccessValidator.ValidateAccess`:
a Plain call reaches only the lowest level, and a local call bypasses the protection level but not the access requirement:
an `Authenticated` method needs a live access token in process too.

Put `[ApiAccessControl]` on each method. A class-level attribute publishes every public one-parameter method of the
class, including ones added later for internal use (`rules/security.md`).

## progId → BO: `ProgramSettings.xml`

```xml
<ProgramItem ProgId="Game" DisplayName="Game" BusinessObject="Xxx.Server.BusinessObjects.GameBO, Xxx.Server" />
```

`BusinessObject` is an **assembly-qualified type name** (`"Namespace.Type, AssemblyName"`). The whole file is in
define-config.md. `ProgramSettingsBoTypeResolver` reads it; its remarks describe the rules:

- no entry, or an empty `BusinessObject` → the framework default (`FormBusinessObject`, or the framework's own type
  for a reserved progId);
- a name that does not load, or a type that does not derive from the expected base → the request fails with a
  message naming the progId and the layer that declared it;
- a reserved progId (the list is `ReservedProgIds` in `Polhem.Business`, `System` among them) accepts only a type
  derived from the base that list names for it.

## Custom credential check (optional)

By default `System.Login` checks the password against the hash stored in `st_user` of the company's database. An account
created by `db seed-admin` signs in without any code, a demo included (backend-bootstrap.md).

Override the check only when the password is kept somewhere else, such as a directory service. The account itself still
comes from `st_user`: the override returns its row id, or `Guid.Empty` to refuse. `Login` then binds the session to the
company through that row, reads the account's roles, employee and locale from the company's database, and refuses an
account that is disabled or that the company cannot see, whatever the override answered. So a constant credential with
no matching account cannot sign in.

### Authenticating System BO

```csharp
using Polhem.Business.System;                       // SystemBusinessObject, LoginArgs
using Polhem.Definition;                             // IBusinessObjectContext
using Polhem.Definition.Identity;                    // CompanyInfo
using Polhem.Repository.Abstractions.Factories;      // IRepositoryFactory
using Polhem.Repository.Abstractions.System;         // ICompanyUserRepository

namespace Xxx.Server.Auth;

// Your own service, registered in Program.cs.
public interface IXxxDirectory
{
    bool Verify(string userId, string password);
}

public sealed class XxxAuthenticatingSystemBusinessObject : SystemBusinessObject
{
    public XxxAuthenticatingSystemBusinessObject(IBusinessObjectContext ctx, Guid accessToken, string progId, bool isLocalCall = false)
        : base(ctx, accessToken, progId, isLocalCall) { }

    protected override Guid AuthenticateUser(LoginArgs args, CompanyInfo company)
    {
        // Ask the directory first, for every id, so an id without an account does not return early.
        if (!Services.GetRequiredService<IXxxDirectory>().Verify(args.UserId, args.Password))
            return Guid.Empty;

        // An account the company owns, or one its group's head company granted to it.
        var account = Services.GetRequiredService<IRepositoryFactory>().Create<ICompanyUserRepository>()
            .FindAccount(company.CompanyDatabaseId, company.CompanyId, args.UserId);

        // The database may match an id that differs by more than letter case; the lockout counts those apart.
        return account is not null && string.Equals(account.UserId, args.UserId, StringComparison.OrdinalIgnoreCase)
            ? account.RowId
            : Guid.Empty;
    }
}
```

Read the WARNING remarks on `SystemBusinessObject.AuthenticateUser` before writing a real override: an unknown user and a
wrong password must stay indistinguishable to the caller, and an override that does not call the base limits failed
attempts across the companies of a group itself.

### Binding

Bind the reserved progId `System` to the subclass; no DI registration is involved:

```xml
<ProgramItem ProgId="System" DisplayName="System" BusinessObject="Xxx.Server.Auth.XxxAuthenticatingSystemBusinessObject, Xxx.Server" />
```

## System methods (built into the framework, available to the client directly)

The full list is `SystemActions` (`src/Polhem.Definition/SystemActions.cs`) with each method's access declared on
`SystemBusinessObject`. The ones a new client meets first:

- `System.Ping` (anonymous, no API key required) → health check
- `System.GetCommonConfiguration` (anonymous) → the payload options a remote client adopts
  (`SystemApiConnector.InitializeAsync`)
- `System.Login` (anonymous) → exchanges a company id, user id and password for an `AccessToken` (Guid) + a per-session encryption key
- Later calls carry `Authorization: Bearer <token>`
