using Polhem.Hosting.ExternalSignIn;
using Polhem.Northwind.Backend;
using Polhem.Northwind.Blazor.Components;
using Polhem.Northwind.Blazor.Demo;
using Polhem.Northwind.Demo;
using Polhem.Web.Blazor.Mud.DependencyInjection;
using Polhem.Web.Blazor.Server.DependencyInjection;
using Polhem.Web.Blazor.Server.Shell;
using Polhem.Web.Blazor.Shell;

var builder = WebApplication.CreateBuilder(args);

// Local, the default, runs the Northwind backend in this process, as a Blazor Server site usually does: the same
// definitions and the same database as Polhem.Northwind.Server, which serves the Avalonia heads. Remote calls a
// running Polhem.Northwind.Server over JSON-RPC instead, with the demo's API key. Local treats every call as
// trusted (see PolhemBlazorProviderMode.Local); the form permissions are still checked against the signed-in user.
var northwind = builder.Configuration.GetSection("Northwind");
bool isRemote = string.Equals(northwind["Mode"], "Remote", StringComparison.OrdinalIgnoreCase);

// The Demo environment is the public demo site: this host also serves the JSON-RPC endpoint and the Avalonia WASM
// bundle, same-origin (see NorthwindDemo). The endpoint needs the backend in this process.
bool isDemo = builder.Environment.IsEnvironment(NorthwindDemo.EnvironmentName);
if (isDemo && isRemote)
{
    throw new InvalidOperationException(
        "The Demo environment serves the JSON-RPC endpoint from this process and needs Northwind:Mode=Local.");
}

// Operators can sign in through an identity provider. That needs the address browsers reach this host at, and the demo
// site has no operators.
string publicBaseUrl = (northwind["PublicBaseUrl"] ?? string.Empty).TrimEnd('/');
bool hasExternalSignIn = !isRemote && !isDemo && publicBaseUrl.Length > 0;

if (isRemote)
{
    builder.Services.AddPolhemBlazor(options => options.UseRemoteProvider(
        northwind["Endpoint"] ?? string.Empty, northwind["ApiKey"] ?? string.Empty));
}
else
{
    // Before the backend is added: it falls back to the demo key published in source when none is set.
    if (isDemo)
        NorthwindDemo.EnsureMasterKey();
    builder.AddNorthwindBackend();
    builder.Services.AddPolhemBlazor(options => options.UseLocalProvider());
    if (isDemo)
        builder.AddNorthwindDemo();
    if (hasExternalSignIn)
    {
        builder.Services.AddPolhemExternalSignIn(options =>
        {
            options.PublicBaseUrl = publicBaseUrl;
            // A return address over plain http is accepted only on 127.0.0.1, with any port, so a local run is opened there.
            string site = new Uri(publicBaseUrl).IsLoopback ? "http://127.0.0.1" : publicBaseUrl;
            options.ReturnUrls.Add(site + PolhemShellOperatorHome.Route);
        });
    }
}

builder.Services.AddPolhemShell(shell =>
{
    shell.AppTitle = "Polhem.Northwind";
    // demo-tw is left out: this head signs every account in under the language the sign-in switch shows.
    shell.SignInHint = "Use demo / demo, or demo-ro / demo for the read-only account."
        + " demo also signs in to the company nwasia.";
    shell.DefaultCompanyId = NorthwindCredentials.CompanyId;
    if (isDemo)
    {
        // The sign-in screen leaves out the link to itself.
        shell.SignInLinksTitle = NorthwindDemoSite.LinksTitle;
        foreach (var (text, href) in NorthwindDemoSite.FrontEnds)
            shell.SignInLinks.Add(new PolhemShellLink(text, href));
    }
});

builder.Services.AddPolhemMud();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

if (!isRemote)
    app.UseNorthwindBackend();
if (isDemo)
    app.UseNorthwindDemo();

app.UsePolhemShellLocalization();
app.UseStaticFiles();
app.UseAntiforgery();

app.MapPolhemShellCulture();
if (hasExternalSignIn)
    app.MapPolhemExternalSignIn();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.Run();
