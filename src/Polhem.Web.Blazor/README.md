# Polhem.Web.Blazor

> The shared layer of the Polhem Blazor head: component and field editor bases, live computation, the shell's state and the user context.

[繁體中文](README.zh-TW.md)

An application does not use this package alone. It references one host package, such as
[`Polhem.Web.Blazor.Server`](../Polhem.Web.Blazor.Server/README.md), which brings this one in. The reasons for the split are in
[ADR-059](../../maintainers/adr/adr-059-blazor-shared-layer.md).

## Contents

The component bases (the types ending in `Base`) are public because the components of `.Mud` and `.Fluent` derive
from them. Apart from their parameters, their members serve those packages only (ADR-059 decision 4): an application
uses the components, not the bases. New field editors are the exception and derive from `FieldEditorBase`. The list below names the main types, not every base.

- `FormLiveComputation` (`Polhem.Web.Blazor.DataObjects`). The components bind the `FormDataObject` of
  [`Polhem.UI.Core`](../Polhem.UI.Core/README.md), which every head shares.
- `FieldEditorBase` and `FormScope` (`Polhem.Web.Blazor.Controls.Editors`), the base of every field editor, which implements
  `IFieldEditor` from `Polhem.UI.Core.Editing`.
- `TextEditorBase`, `NumericEditorBase`, `CheckEditorBase`, `DropDownEditorBase`, `DateEditorBase`, `TimeEditorBase` and `DateTimeEditorBase`, the value and commit rules of each editor kind. A UI package supplies the markup.
- `ButtonEditorBase`, `LookupPanelBase` and `LookupDialogBase` (`Polhem.Web.Blazor.Controls.Editors`), the lookup flow.
- `RowEditPanelBase`, the edit form's session.
- `FormPageBase` (`Polhem.Web.Blazor.Components`), the state and commands of a form page.
- `GridControlBase` and `GridEditorHost` (`Polhem.Web.Blazor.Controls`), the state and commands of a grid, and keeping one
  editor open in it; its editing model is `GridEditMode` from `Polhem.UI.Core.Editing`.
- `FormLayoutPresenterBase` (`Polhem.Web.Blazor.Controls`), the rules of a record rendered from a `FormLayout`.
- `RelatedRecordDialogBase`, `LoginPanelBase` and `CompactViewportObserver` (`Polhem.Web.Blazor.Components`).
- `PolhemShellOptions`, `PolhemShellHome`, `PolhemShellSignInLinks`, `ShellLayoutBase`, `ShellNavMenuBase`, `ShellSignInBase`, `ShellOperatorSignInBase`, `ShellOperatorConsoleBase` with the bases of its pages and dialogs, `PolhemShellOperatorHome` and `PolhemShellLanguage` (`Polhem.Web.Blazor.Shell`), the shell's state; a host package supplies the language switch.
- `BlazorUserContext` (`Polhem.Web.Blazor.Identity`), the signed-in user's context for one scope.

## Data objects and the user context

- `BlazorUserContext` -- the signed-in user, company and capabilities of one circuit. The host records a sign-in
  with `ApplyLoginResult` and signs out with `SignOut`, which keep the context and the client in step.
  `SignOut` does not call the server: call `Client.System.LogoutAsync` first to end the session there. Signing in
  through the client without recording the result leaves the context without capabilities, so the pages treat the
  user as unrestricted. A deployment operator's sign-in is recorded with `ApplyOperatorLoginResult`, which sets
  `IsOperator`, leaves the company empty and records empty capabilities, so the form pages refuse everything.
- `FormDataObject` (`Polhem.UI.Core.DataObjects`) -- the pages construct it with a connector of the circuit's
  client and the circuit's time zone (`Client.Session.Credentials.UserTimeZoneId`), which a new row's dates default
  to. A page of its own does the same; never pass a process-wide time zone.
- `FormLiveComputation` -- recomputes a form's computed fields and evaluates new-row default expressions, with the
  same rules as the Avalonia head (the engine both heads share in `Polhem.UI.Core`). A page of its own subscribes
  `FieldValueChanged` and calls `Recompute`; pass the circuit's time zone, never a process-wide one.

## The operator sign-in page

Deployment operators sign in on a page of their own, not on the regular sign-in page, which has no link to it. The
shell layout shows the operator sign-in, with an id and a password and no company, while the address is
`PolhemShellOperatorHome.Route` (`/operator/sign-in`), and the operator console once an operator has signed in: the
companies and the head company of their group, or the tenants when the deployment serves several, the API keys, the sign-ins
and anomalies of every company, and the operator's own password. The console opens no form and offers no company. A host enables it by adding a page with that route that renders `PolhemShellOperatorHome`:

```razor
@attribute [Route(PolhemShellOperatorHome.Route)]
<PolhemShellOperatorHome />
```

The server accepts the console's calls only with an encrypted payload, which a client running in the browser
(WebAssembly) cannot send. There the page says so instead of offering a sign-in; use the Blazor Server version or the
Avalonia shell on the desktop.

## Dependency Constraints

This package references no UI framework and no ASP.NET Core host, so it can load in WebAssembly. `POLHEM9001` enforces it.

It references `Polhem.Api.Client`, `Polhem.Expressions` and [`Polhem.UI.Core`](../Polhem.UI.Core/README.md), which
supplies the form value rules every head shares (`FormValueBinding`, the element capability
resolver) among the rest of its contracts and rules. Its process-wide parts are off limits: a Blazor Server site serves
several users from one process, so the Blazor packages must not use `UIServices` or reference `Polhem.UI.ApiBridge`,
both of which hold one user per process. `UIServicesUsageGateTests` (`tests/Polhem.Web.Blazor.Server.UnitTests`)
reads the references of this package, the Server host and both UI packages and fails when one does. The WebAssembly
host is not in that scan: `POLHEM9001` keeps `Polhem.UI.ApiBridge` out of it, and nothing checks its use of
`UIServices`. See
[ADR-054](../../maintainers/adr/adr-054-front-end-decoupled-from-api-client.md).

## License

MIT
