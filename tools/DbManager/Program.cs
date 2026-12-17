using System.Reflection;
using Polhem.Hosting.Database;

namespace Polhem.DbManager;

/// <summary>
/// Entry point of <c>polhem-db</c>: runs a <c>db</c> command of <see cref="DatabaseCommandLine"/> against the definition
/// folder named by <c>--define</c>, or the current directory.
/// </summary>
internal static class Program
{
    private const string Usage =
        "Usage: polhem-db <command> [options] [--define <DefinePath>]\n" +
        "\n" +
        "Commands:\n" +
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
        "\n" +
        "Options:\n" +
        "  --define <DefinePath>        The definition folder (holds SystemSettings.xml). Default: the current directory.\n" +
        "  --master-key-file <path>     Read the master key from this file (a relative path is under --define).\n" +
        "  --master-key-env <name>      Read the master key from this environment variable. Default: POLHEM_MASTER_KEY.\n" +
        "  --help, -h                   Print this help text.\n" +
        "  --version                    Print the version.\n";

    public static int Main(string[] args) => Run(args, Console.Out, Environment.CurrentDirectory);

    /// <summary>Runs the command line with its output and working directory supplied by the caller.</summary>
    internal static int Run(string[] args, TextWriter output, string currentDirectory)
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

        if (!File.Exists(Path.Combine(definePath, "SystemSettings.xml")))
        {
            output.WriteLine($"No SystemSettings.xml in {definePath}; pass the definition folder with --define.");
            return DatabaseCommandLine.UsageError;
        }

        try
        {
            var command = rest.FirstOrDefault(a => !a.StartsWith('-'));
            using var host = DbManagerHost.Build(
                definePath, keyFile, keyVariable, createKeyFile: command == "create", out var createdKeyFile);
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
