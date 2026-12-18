using Microsoft.Data.Sqlite;
using Polhem.Db.Manager;
using Polhem.Db.Providers.PostgreSql;
using Polhem.Db.Providers.Sqlite;
using Polhem.Definition.Database;
using Polhem.Hosting.Database;
using Polhem.Hosting.DependencyInjection;
using Polhem.JsonRpc.AspNetCore;
using Polhem.Web.Blazor.Mud.DependencyInjection;
using Polhem.Web.Blazor.Server.DependencyInjection;
using Northwind.Components;

// The framework ships no database driver: register the ones this application uses. SQLite in development,
// PostgreSQL in production; DatabaseSettings.xml decides which one each database uses.
// #region drivers
DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());
DbProviderRegistry.Register(DatabaseType.PostgreSQL, Npgsql.NpgsqlFactory.Instance);
DbDialectRegistry.Register(DatabaseType.PostgreSQL, new PgDialectFactory());
// #endregion

var builder = WebApplication.CreateBuilder(args);

// Points the framework at the Define folder of this project, adds the framework's default definitions the folder does
// not have yet, reads SystemSettings.xml and registers the framework.
// #region backend
builder.AddPolhemBackend(options =>
{
    options.DefinePath = Path.Combine(builder.Environment.ContentRootPath, "Define");
    // What a company with a customization code changes: Customize/{code}/ holds only the files that differ.
    options.CustomizePath = Path.Combine(builder.Environment.ContentRootPath, "Customize");
});
// #endregion

// The pages call the backend in this process. Such calls are trusted local calls: the forms still check the signed-in
// user, but a page of your own must not pass what the browser sends into the system calls a remote client may not make.
builder.Services.AddPolhemBlazor(options => options.UseLocalProvider());
builder.Services.AddPolhemShell(shell =>
{
    shell.AppTitle = "Northwind";
    shell.DefaultCompanyId = "northwind";
    shell.DefaultUserId = "admin";
});
builder.Services.AddPolhemMud();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// The same backend, served to other clients over JSON-RPC at /api.
builder.Services.AddJsonRpcServer();

var app = builder.Build();

// `dotnet run -- db create | upgrade | seed-admin` runs a database command and exits without starting the site.
if (DatabaseCommandLine.TryRun(app.Services, args) is int exitCode) return exitCode;

app.UsePolhemShellLocalization();
app.UseStaticFiles();
app.UseAntiforgery();
app.MapPolhemShellCulture();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.MapJsonRpc("/api");
app.Run();
return 0;
