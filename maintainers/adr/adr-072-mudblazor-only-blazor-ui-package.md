# ADR-072: MudBlazor is the only Blazor UI package

## Status

**Accepted (2026-12-29)**. The implementation is tracked in
[#876](https://github.com/polhem-dev/polhem/issues/876).

Supersedes [ADR-061](adr-061-fluent-ui-second-ui-package.md). The package split of
[ADR-059](adr-059-blazor-shared-layer.md) and the choice of MudBlazor in
[ADR-060](adr-060-mudblazor-first-ui-package.md) stand.

## Context

`Polhem.Web.Blazor.Fluent` was written to test a claim: that `Polhem.Web.Blazor` can carry more than one Blazor UI
framework. It did. The component bases and the behavior tests served both packages, and what differed stayed in the
markup and in the workarounds ADR-061 lists.

With the claim tested, the package had no role of its own. Both UI packages drew the same pages for the same
applications, while every behavior change was written twice in markup, and every upgrade of either framework had to be
verified at run time. The front end so far has the form pages. Pages for reports, queries, batch jobs, parameters and
wizards are still to come, and each would have been built and verified twice as well.

## Decision

### 1. Polhem ships one Blazor UI package, `Polhem.Web.Blazor.Mud`

`Polhem.Web.Blazor.Fluent` is removed in 1.19.0 with its tests, the Northwind heads, the sample, the templates and the
DefineEditor preview built on it. MudBlazor stays because it was the first package and the default everywhere, and because
it needs fewer workarounds: its inputs are ordinary elements, so the grid's script, password managers and Enter work on
them directly.

There is no release that only deprecates it. [ADR-052](adr-052-breaking-changes-in-1-x-minors.md) allows a breaking
change in a 1.x minor version, and a deprecated package would still have to be kept working.

### 2. The split into shared layer, UI package and host package stays

Rules and state go into `Polhem.Web.Blazor` and only markup into the UI package, as before. The split still separates the
two hosts from the UI, keeps the rules testable without a browser, and leaves the way open for another framework.

With one UI package left, nothing exercises that the shared layer is independent of its framework.
`BlazorSharedLayerDependencyGateTests` still fails on a reference to a UI framework, but a parameter or a concept that
only MudBlazor needs would pass it. That is a review check, recorded in `.claude/rules/blazor.md`.

### 3. Blazor and Avalonia Browser serve different cases

| Front end | For |
|---|---|
| Avalonia (Desktop, iOS, Android) | Native applications |
| Avalonia Browser | A desktop program that offers the same interface on the web, from the same UI project |
| Blazor (Server, WebAssembly) | An application that is a web site first |

### 4. Another UI framework is considered once the front end is mostly complete

The question is opened again when the pages named above exist on Avalonia and MudBlazor and the shared layer has stopped
moving. It then needs an actual demand for a particular framework. Fluent UI is not assumed to be the answer.

## What was removed from the shared layer

Three things in the grid's editor script existed only because a Fluent input is a web component. A framework built on web
components will need them again:

- **Looking into shadow roots.** `polhem-grid-editor.js` searched the open shadow root of every element in the cell when a
  selector from outside found no input.
- **Waiting for the input.** A web component can add its input a moment after it renders, so the script retried for up to
  ten animation frames before it gave up.
- **Delaying the replay of held keys.** A Fluent input wrote its value back just after it took the focus, which undid
  text inserted before that. The replay waited 50 ms, measured and not traced to its source: 16 ms and 0 ms were not
  enough. Enter had to stay queued while the replay was pending.

The code is in the 1.18.0 release (`v1.18.0`).

## Consequences

- An application on `Polhem.Web.Blazor.Fluent` moves to `Polhem.Web.Blazor.Mud`. Definition-driven pages move by changing
  the package, the registration and the `@using` lines; pages written with Fluent UI components are rewritten.
- An application that cannot move keeps **every** Polhem package on 1.18.x. The Fluent package uses internal members of
  the shared layer, so mixing it with a later `Polhem.Web.Blazor` can fail at run time (ADR-059 decision 4).
- The demo site redirects the paths of the removed heads to the MudBlazor heads
  (`apps/Polhem.Northwind/Shared/NorthwindDemoSite.cs`).
- DefineEditor reads a stored Fluent UI preview setting as MudBlazor.
