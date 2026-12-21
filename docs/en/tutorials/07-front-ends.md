# One Backend, Two Front Ends

[繁體中文](../../zh-TW/tutorials/07-front-ends.md)

About 30 minutes · Complete code: [`samples/Tutorial/Step07`](../../../samples/Tutorial/Step07/) and
[`samples/Tutorial/Step07.Desktop`](../../../samples/Tutorial/Step07.Desktop/)

> Put a desktop application in front of the same backend. The site keeps its Blazor screens; a second project, an
> Avalonia desktop client, signs in over JSON-RPC and draws the same forms from the same definitions. Neither front
> end has a form of its own.

You continue with the project of [chapter 6](06-languages-and-customization.md). To start here instead, copy
`samples/Tutorial/Step06` and set it up as that chapter describes.

## 1. What the site already is

The site has had two front ends since chapter 1:

| Front end | Reaches the backend | Set up in `Program.cs` by |
|-----------|---------------------|---------------------------|
| The Blazor screens, drawn with MudBlazor | In the same process | `AddPolhemBlazor(options => options.UseLocalProvider())`, `AddPolhemShell` and `AddPolhemMud` |
| Any other client | Over JSON-RPC at `/api` | `AddJsonRpcServer` and `MapJsonRpc("/api")` |

The second row is what `call-api.sh` used. A desktop application is one more client of `/api`: it reads the
definitions from the server, so the forms, the menu, the languages and the permissions you defined reach it with no
change to the site.

## 2. Create the desktop project

Create it beside the site's folder, not inside it: a project inside the site's folder would be compiled into the site.

```bash
cd ..
dotnet new console -o Northwind.Desktop
cd Northwind.Desktop
dotnet add package Polhem.UI.Avalonia.Shell
dotnet add package Avalonia.Desktop
dotnet add package Avalonia.Fonts.Inter
```

| Package | What it brings |
|---------|----------------|
| `Polhem.UI.Avalonia.Shell` | A ready-made desktop front end: connect, sign in, and the forms of the server's menu, drawn with Avalonia |
| `Avalonia.Desktop` | Runs Avalonia on Windows, macOS and Linux |
| `Avalonia.Fonts.Inter` | The font the window draws with. The shell adds none, so the application chooses |

In `Northwind.Desktop.csproj`, change `<OutputType>Exe</OutputType>` to `<OutputType>WinExe</OutputType>`, so Windows
opens no console window beside the application.

The sample of this chapter is `samples/Tutorial/Step07.Desktop`; like the site, it references the Polhem projects of
the repository instead of the packages.

## 3. Write the application

The whole application is a class that derives from the shell and gives it its options. Create `NorthwindApp.cs`:

[NorthwindApp.cs](../../../samples/Tutorial/Step07.Desktop/NorthwindApp.cs#app "snippet")

- `DefaultEndpoint` is the site's JSON-RPC address, and `DefaultApiKey` the value of the `X-Api-Key` header, as in
  `call-api.sh`.
- `DefaultCompanyId` and `DefaultUserId` fill in the sign-in screen. A deployment with one company can set
  `HideCompanyField`, and the screen then always signs in to `DefaultCompanyId`.

The endpoint and the API key are defaults for the first run. The application remembers what was used last, in a
folder of the user's profile named after the application, and offers that the next time.

Replace `Program.cs`:

[Program.cs](../../../samples/Tutorial/Step07.Desktop/Program.cs#main "snippet")

## 4. Run both

Start the site in its folder, then the desktop application in its own:

```bash
dotnet run
```

The desktop application opens on its connect screen. Choose **Connect**: it calls the site, and moves on to sign in
when the site answers. Sign in to `northwind` as `admin`. The menu of chapter 1 appears, and every form opens as a list
in a tab, with the record form behind it.

Both front ends work on the same database through the same backend. Save a category in the browser, then open
**Categories** in the desktop application: it is there. The rules of chapter 4 and the permissions of chapter 5 are
checked by the backend, so they hold in both. Sign in as `viewer` and a delete is refused, whichever front end sends it.

The connect and sign-in screens have a language switch, like the site's sign-in screen; the forms follow the
language resources of chapter 6.

## What you have

Two front ends over one backend, and no form written twice. The site draws the definitions with Blazor in the
browser; the desktop application draws them with Avalonia in a window. A new form, a translated caption or a changed
permission reaches both from the server.

The next chapter takes the site out of development: a container image, the master key from the environment, and a
production database.
