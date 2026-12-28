using System.Reflection;
using Microsoft.Extensions.Configuration;
using Polhem.Db.Manager;
using Polhem.Definition.Database;
using Polhem.Hosting.Database;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.DbManager;

/// <summary>
/// Entry point of <c>polhem-db</c>: runs a <c>db</c> command of <see cref="DatabaseCommandLine"/> against the definition
/// folder named by <c>--define</c>, or the current directory, or, when the hosts' common database is configured, against
/// the settings stored there.
/// </summary>
internal static class Program
{
    private const string Usage =
        "Usage: polhem-db <command> [options] [--define <DefinePath>]\n" +
        "\n" +
        "Commands:\n" +
        "  import [--dry-run] [--replace-settings] [--no-defaults]\n" +
        "                               Write every definition of --define into st_define in the common database,\n" +
        "                               creating the database and the table when they are missing. Stored settings\n" +
        "                               that differ are replaced only with --replace-settings; --no-defaults\n" +
        "                               leaves out the framework's default definitions.\n" +
        "                               Needs the common database variables below.\n" +
        "  create                       Create the databases named in DatabaseSettings that do not exist, and the\n" +
        "                               master key file --master-key-file names when it is missing.\n" +
        "  check                        Open a connection to each database in DatabaseSettings.\n" +
        "  upgrade [--dry-run] [--allow-narrowing] [--full-compare] [--table <name>]...\n" +
        "                               Build or upgrade the tables registered in DbCategorySettings.\n" +
        "                               --full-compare also compares the tables whose upgrade record matches.\n" +
        "  add-company-column [--dry-run]\n" +
        "                               Add the company column to the company table schemas that lack it.\n" +
        "  seed-admin --company <id> [options]\n" +
        "                               Create the first administrator, a company and the access between them.\n" +
        "  rebuild-group-accounts       For each tenant with a head company, write the copies of its accounts in\n" +
        "                               the other companies' databases again.\n" +
        "  operator add|disable|reset --id <id> [--name <name>]\n" +
        "                               Add a deployment operator account, disable one and end its sessions, or set\n" +
        "                               a new password and enable it. The password is read from\n" +
        "                               POLHEM_OPERATOR_PASSWORD or prompted for.\n" +
        "\n" +
        "Options:\n" +
        "  --define <DefinePath>        The definition folder (holds SystemSettings.xml). Default: the current directory.\n" +
        "  --master-key-file <path>     Read the master key from this file (a relative path is under --define).\n" +
        "  --master-key-env <name>      Read the master key from this environment variable. Default: POLHEM_MASTER_KEY.\n" +
        "  --help, -h                   Print this help text.\n" +
        "  --version                    Print the version.\n" +
        "\n" +
        "Common database:\n" +
        "  With " + CommonDatabaseTypeVariable + " and\n" +
        "  " + CommonDatabaseConnectionVariable + " set, as for the hosts that read their\n" +
        "  settings from the common database, every command but import reads the settings stored there, and\n" +
        "  --define names only the folder relative paths are under.\n";

    private const string CommonDatabaseTypeVariable = "Polhem__CommonDatabase__DatabaseType";
    private const string CommonDatabaseConnectionVariable = "Polhem__CommonDatabase__ConnectionString";

    public static int Main(string[] args) => Run(args, Console.Out, Environment.CurrentDirectory);

    /// <summary>Runs the command line with its output and working directory supplied by the caller.</summary>
    internal static int Run(string[] args, TextWriter output, string currentDirectory)
        => Run(args, output, currentDirectory, new ConfigurationBuilder().AddEnvironmentVariables().Build());

    /// <summary>Runs the command line with the configuration that names the common database supplied as well.</summary>
    internal static int Run(string[] args, TextWriter output, string currentDirectory, IConfiguration environment)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            output.Write(Usage);
            return args.Length == 0 ? DatabaseCommandLine.UsageError : DatabaseCommandLine.Success;
        }
        if (args[0] == "--version")
        {
            output.WriteLine(typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown");
            return DatabaseCommandLine.Success;
        }

        var rest = args.ToList();
        if (!TakeOption(rest, "--define", output, out var defineValue)
            || !TakeOption(rest, "--master-key-file", output, out var keyFileValue)
            || !TakeOption(rest, "--master-key-env", output, out var keyVariable))
        {
            return DatabaseCommandLine.UsageError;
        }
        if (keyFileValue is not null && keyVariable is not null)
        {
            output.WriteLine("Pass either --master-key-file or --master-key-env, not both.");
            return DatabaseCommandLine.UsageError;
        }
        var definePath = defineValue is null ? currentDirectory : Path.GetFullPath(defineValue, currentDirectory);
        // Resolved against the definition folder, as the server resolves the Value of a File source.
        var keyFile = keyFileValue is null ? null : Path.GetFullPath(keyFileValue, definePath);

        var command = rest.FirstOrDefault(a => !a.StartsWith('-'));
        CommonDatabaseOptions? commonDatabase = null;
        try
        {
            commonDatabase = CommonDatabaseOptions.FromConfiguration(environment);
            if (command == "import")
                return RunImport(rest, definePath, commonDatabase, output);
            if (commonDatabase is null && !File.Exists(Path.Combine(definePath, "SystemSettings.xml")))
            {
                output.WriteLine($"No SystemSettings.xml in {definePath}; pass the definition folder with --define.");
                return DatabaseCommandLine.UsageError;
            }

            // The variables may come from the environment of whatever started the tool, so say where the settings
            // come from; the connection string can hold a password and is not printed.
            if (commonDatabase is not null)
                output.WriteLine($"Settings: read from the common database ({commonDatabase.DatabaseType}).");

            using var host = DbManagerHost.Build(
                definePath, commonDatabase, commonDatabase is null ? null : environment, keyFile, keyVariable, createKeyFile: command == "create", out var createdKeyFile);
            if (createdKeyFile is not null)
            {
                output.WriteLine($"  master key: created {createdKeyFile} (readable by its owner only). The server reads the "
                    + "same file; keep it out of source control and back it up, since anything encrypted with it needs it.");
            }
            var relative = SqlitePathCheck.FindRelativePaths(host.Services);
            if (relative.Count > 0)
            {
                foreach (var line in relative) output.WriteLine(line);
                output.WriteLine("Failed: SQLite database paths must be absolute for polhem-db.");
                return DatabaseCommandLine.Failure;
            }
            return DatabaseCommandLine.TryRun(host.Services, ["db", .. rest]) ?? DatabaseCommandLine.UsageError;
        }
        catch (InvalidOperationException ex)
        {
            // A master key that cannot be found or read, or settings the framework rejects at startup.
            output.WriteLine($"Failed: {ex.Message}");
            return DatabaseCommandLine.Failure;
        }
        catch (Polhem.Definition.Storage.DefinitionNotFoundException ex) when (commonDatabase is not null)
        {
            output.WriteLine($"Failed: {ex.Message} Write the definitions into the common database with "
                + "polhem-db import first.");
            return DatabaseCommandLine.Failure;
        }
        catch (System.Data.Common.DbException ex)
        {
            // The common database cannot be reached, holds no st_define yet, or refused a statement of the import.
            output.WriteLine(commonDatabase is not null && command != "import"
                ? $"Failed: {ex.Message} If the common database has not been set up, run polhem-db import first."
                : $"Failed: {ex.Message}");
            return DatabaseCommandLine.Failure;
        }
        catch (IOException ex)
        {
            output.WriteLine($"Failed: {ex.Message}");
            return DatabaseCommandLine.Failure;
        }
        catch (UnauthorizedAccessException ex)
        {
            output.WriteLine($"Failed: {ex.Message}");
            return DatabaseCommandLine.Failure;
        }
        catch (ArgumentException ex)
        {
            // Settings the framework rejects while the services are built.
            output.WriteLine($"Failed: {ex.Message}");
            return DatabaseCommandLine.Failure;
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            // An encrypted key in SystemSettings that the master key in use cannot decrypt.
            output.WriteLine($"Failed: the master key cannot decrypt the keys in SystemSettings ({ex.Message}). "
                + "Use the master key the server uses.");
            return DatabaseCommandLine.Failure;
        }
    }

    /// <summary>Runs <c>import</c>: writes the definition folder into the common database.</summary>
    private static int RunImport(
        List<string> args, string definePath, CommonDatabaseOptions? commonDatabase, TextWriter output)
    {
        var options = args.Where(arg => arg != "import").ToList();
        bool dryRun = options.Remove("--dry-run");
        bool replaceSettings = options.Remove("--replace-settings");
        bool noDefaults = options.Remove("--no-defaults");
        if (options.Count > 0)
        {
            output.WriteLine($"Unknown argument '{options[0]}' for import.");
            output.Write(Usage);
            return DatabaseCommandLine.UsageError;
        }
        if (commonDatabase is null)
        {
            output.WriteLine($"import writes into the common database: set {CommonDatabaseTypeVariable} and "
                + $"{CommonDatabaseConnectionVariable} to the connection the hosts use.");
            return DatabaseCommandLine.UsageError;
        }
        if (commonDatabase.DatabaseType == DatabaseType.SQLite
            && SqlitePathCheck.RelativePath(commonDatabase.ConnectionString, null) is { } relativePath)
        {
            output.WriteLine($"Failed: the SQLite path '{relativePath}' of the common database is relative. Use the "
                + "absolute path the hosts resolve it to.");
            return DatabaseCommandLine.Failure;
        }

        DbManagerHost.RegisterProviders();
        var report = DefinitionImporter.Import(
            new DefinitionImportRequest
            {
                DefinePath = definePath,
                CommonDatabase = commonDatabase,
                DryRun = dryRun,
                ReplaceSettings = replaceSettings,
                IncludeDefaults = !noDefaults,
            });

        if (report.CommonDatabase is { } created)
        {
            output.WriteLine("  common database: " + created switch
            {
                DatabaseCreateResult.Created => "created",
                DatabaseCreateResult.AlreadyExists => "exists",
                _ => "nothing to create",
            });
        }
        foreach (var table in report.CreatedTables)
            output.WriteLine($"  {table}: {(dryRun ? "would be created" : "created")}");
        foreach (var entry in report.Entries.Where(entry => entry.Outcome != DefinitionImportOutcome.Unchanged))
        {
            string name = entry.DefineKey.Length == 0 ? entry.DefineType.ToString() : $"{entry.DefineType} {entry.DefineKey}";
            string outcome = entry.Outcome == DefinitionImportOutcome.Added ? "added" : "changed";
            output.WriteLine($"  {name}: {(dryRun ? "would be " : string.Empty)}{outcome}");
        }
        foreach (var name in report.UnencryptedPasswords)
        {
            output.WriteLine($"  Warning: {name} holds a password that is not encrypted. Once imported it is stored as it "
                + "is, so anyone who can read the common database can read it.");
        }
        int added = report.Entries.Count(entry => entry.Outcome == DefinitionImportOutcome.Added);
        int changed = report.Entries.Count(entry => entry.Outcome == DefinitionImportOutcome.Changed);
        int unchanged = report.Entries.Count - added - changed;
        output.WriteLine($"{(dryRun ? "Dry run: " : string.Empty)}{added} added, {changed} changed, {unchanged} unchanged.");
        return DatabaseCommandLine.Success;
    }

    /// <summary>Removes <paramref name="name"/> and its value from <paramref name="args"/>.</summary>
    /// <returns><see langword="false"/> when the option is present without a value.</returns>
    private static bool TakeOption(List<string> args, string name, TextWriter output, out string? value)
    {
        value = null;
        var index = args.IndexOf(name);
        if (index < 0) return true;
        if (index + 1 >= args.Count)
        {
            output.WriteLine($"{name} needs a value.");
            output.Write(Usage);
            return false;
        }
        value = args[index + 1];
        args.RemoveRange(index, 2);
        return true;
    }
}
