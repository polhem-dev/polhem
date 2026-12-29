# Polhem — Samples

**English** | [繁體中文](README.zh-TW.md)

One control demo center per UI framework. Each runs without a backend or sign-in, and they share most of their topics, cases and sample data, so the same control behavior usually has a matching example in each. A future UI package gets its own demo center when it is added.

| Project | UI package | Run it |
|---------|------------|--------|
| [`Avalonia.DemoCenter`](Avalonia.DemoCenter/README.md) | `Polhem.UI.Avalonia` | `dotnet run --project samples/Avalonia.DemoCenter` |
| [`Blazor.Mud.DemoCenter`](Blazor.Mud.DemoCenter/README.md) | `Polhem.Web.Blazor.Mud` | `dotnet run --project samples/Blazor.Mud.DemoCenter` → <http://localhost:5055> |
| [`Blazor.Fluent.DemoCenter`](Blazor.Fluent.DemoCenter/README.md) | `Polhem.Web.Blazor.Fluent` | `dotnet run --project samples/Blazor.Fluent.DemoCenter` → <http://localhost:5056> |

Which cases differ, and which have no counterpart, is in the README of each Blazor demo center: [MudBlazor](Blazor.Mud.DemoCenter/README.md#topics-and-cases), [Fluent UI](Blazor.Fluent.DemoCenter/README.md#topics-and-cases).

For a complete application with a backend, sign-in and a database, see [`apps/Polhem.Northwind`](../apps/Polhem.Northwind/README.md). To build a backend from an empty folder, see [Getting Started](../docs/en/getting-started/getting-started.md).

## Tutorial

[`Tutorial`](Tutorial/README.md) holds the complete code of each chapter of the [Northwind from Scratch](../docs/en/tutorials/README.md) tutorial, one application per chapter. It has its own solution, `Tutorial/Tutorial.slnx`.

## Build

```bash
dotnet build samples/Polhem.Samples.slnx
```

The projects reference `src/` directly, so a change to a library shows on the next run. The main `Polhem.slnx` and `./test.sh` do not include them, nor the tutorial chapters.
