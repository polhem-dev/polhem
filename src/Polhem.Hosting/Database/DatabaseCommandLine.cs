using System.Data.Common;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Polhem.Business;
using Polhem.Core.Exceptions;
using Polhem.Business.System;
using Polhem.Db.Manager;
using Polhem.Definition;
using Polhem.Db.Schema;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// Runs the <c>db</c> commands of a host: <c>db create</c>, <c>db check</c>, <c>db upgrade</c>,
    /// <c>db add-company-column</c> and <c>db seed-admin</c>, backed by <see cref="IDatabaseInitializer"/>, and
    /// <c>db operator</c>, which manages the deployment operator accounts through the local-only methods of
    /// <see cref="ISystemBusinessObject"/>. <c>db rebuild-group-accounts</c> writes the copies of the head company's accounts in
    /// the other databases of each company group again.
    /// </summary>
    /// <remarks>
    /// A host calls <see cref="TryRun(IServiceProvider, string[])"/> after building its service
    /// provider and before it starts serving, and exits with the returned code when there is one:
    /// <code>
    /// if (DatabaseCommandLine.TryRun(app.Services, args) is int exitCode) return exitCode;
    /// </code>
    /// The commands do not start the host, so its hosted services never run.
    /// <para>
    /// A password is never taken from the command line, where it would stay in the shell history. It is
    /// read from an environment variable (<see cref="PasswordVariable"/> for the administrator,
    /// <see cref="OperatorPasswordVariable"/> for an operator), or typed at a prompt that does not echo it.
    /// </para>
    /// </remarks>
    public static partial class DatabaseCommandLine
    {
        /// <summary>The environment variable <c>db seed-admin</c> reads the password from.</summary>
        public const string PasswordVariable = "POLHEM_ADMIN_PASSWORD";

        /// <summary>The environment variable <c>db operator add</c> and <c>db operator reset</c> read the password from.</summary>
        public const string OperatorPasswordVariable = "POLHEM_OPERATOR_PASSWORD";

        /// <summary>The exit code for a command that completed.</summary>
        public const int Success = 0;

        /// <summary>The exit code for a command that ran and had at least one item fail.</summary>
        public const int Failure = 1;

        /// <summary>The exit code for a command line that could not be understood.</summary>
        public const int UsageError = 2;

        private const string CreatedText = "created";
        private const string DoneText = "Done.";

        private const string Usage =
            "Usage:\n" +
            "  db create                     Create the databases named in DatabaseSettings that do not exist.\n" +
            "  db check                      Open a connection to each database in DatabaseSettings.\n" +
            "  db upgrade [--dry-run] [--allow-narrowing] [--full-compare] [--table <name>]...\n" +
            "                                Build or upgrade the tables registered in DbCategorySettings: every\n" +
            "                                table, or only the ones named with --table. A table whose upgrade\n" +
            "                                record matches its definition is not compared with the database;\n" +
            "                                --full-compare compares every table, finding changes made by hand.\n" +
            "  db add-company-column [--dry-run]\n" +
            "                                Add the company column and company-led unique indexes to the table\n" +
            "                                schemas registered under the company category that lack them.\n" +
            "  db seed-admin --company <id> [--company-name <name>] [--company-database <id>]\n" +
            "                [--tenant <id>] [--tenant-name <name>] [--head-company]\n" +
            "                [--user <id>] [--name <name>] [--currency <code>]\n" +
            "                [--no-admin-role]\n" +
            "                                Create a company and its first administrator account,\n" +
            "                                and give the administrator the Administrator role, holding every action\n" +
            "                                of every permission model. Running it again adds the grants of forms\n" +
            "                                registered since; --no-admin-role leaves roles alone.\n" +
            "                                --tenant names the tenant of the company and creates it when missing;\n" +
            "                                it is required for a new company when CommonConfiguration.IsMultiTenant\n" +
            "                                is true, and not allowed when it is false. --head-company makes the company the head company of\n" +
            "                                its tenant.\n" +
            "                                The password is read from " + PasswordVariable + " or prompted for.\n" +
            "  db rebuild-group-accounts     For each tenant with a head company, write the copies of that company's\n" +
            "                                accounts in the databases of the tenant's other companies again, for\n" +
            "                                instance after a database\n" +
            "                                was moved or restored.\n" +
            "  db operator add --id <id> [--name <name>]\n" +
            "  db operator disable --id <id>\n" +
            "  db operator reset --id <id>\n" +
            "                                Manage the deployment operator accounts, which sign in with\n" +
            "                                OperatorLogin and belong to no company: add one, disable one and end\n" +
            "                                its sessions, or set a new password, which ends its\n" +
            "                                sessions too and enables the account again.\n" +
            "                                The password is read from " + OperatorPasswordVariable + " or prompted for.\n";

        /// <summary>
        /// Runs a <c>db</c> command when the arguments start with <c>db</c>.
        /// </summary>
        /// <param name="services">The host's service provider.</param>
        /// <param name="args">The command-line arguments.</param>
        /// <returns>
        /// The exit code, or <c>null</c> when the arguments are not a <c>db</c> command and the host
        /// should start as usual.
        /// </returns>
        public static int? TryRun(IServiceProvider services, string[] args)
            => TryRun(services, args, Console.Out, ReadSecretFromConsole, Environment.GetEnvironmentVariable);

        /// <summary>
        /// Runs a <c>db</c> command with its input and output supplied by the caller.
        /// </summary>
        /// <param name="services">The service provider.</param>
        /// <param name="args">The command-line arguments.</param>
        /// <param name="output">Where the report is written.</param>
        /// <param name="readSecret">Prompts for a secret without echoing it; returns <c>null</c> when it cannot prompt.</param>
        /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
        internal static int? TryRun(
            IServiceProvider services, string[] args, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(args);
            if (args.Length == 0 || !string.Equals(args[0], "db", StringComparison.Ordinal)) return null;

            var command = args.Length > 1 ? args[1] : string.Empty;
            var options = args.Skip(2).ToArray();
            try
            {
                return command switch
                {
                    "create" => RunCreate(services, options, output),
                    "check" => RunCheck(services, options, output),
                    "upgrade" => RunUpgrade(services, options, output),
                    "add-company-column" => RunAddCompanyColumn(services, options, output),
                    "seed-admin" => RunSeedAdmin(services, options, output, readSecret, getEnvironmentVariable),
                    "rebuild-group-accounts" => RunRebuildGroupAccounts(services, options, output),
                    "operator" => RunOperator(services, options, output, readSecret, getEnvironmentVariable),
                    _ => WriteUsage(output, command.Length == 0 || command == "help"
                        ? null : $"Unknown command 'db {command}'."),
                };
            }
            catch (ArgumentException ex)
            {
                return WriteUsage(output, ex.Message);
            }
            catch (DbException ex)
            {
                return WriteFailure(output, ex);
            }
            catch (InvalidOperationException ex)
            {
                return WriteFailure(output, ex);
            }
            catch (KeyNotFoundException ex)
            {
                // A database id with no item, or an engine with no registered provider.
                return WriteFailure(output, ex);
            }
            catch (IOException ex)
            {
                // A definition file that is missing or unreadable, or a SQLite directory that cannot be made.
                return WriteFailure(output, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                return WriteFailure(output, ex);
            }
            catch (NotSupportedException ex)
            {
                // A repository factory of the host's own that cannot create a framework repository the commands use.
                return WriteFailure(output, ex);
            }
        }

        private static int WriteFailure(TextWriter output, Exception exception)
        {
            output.WriteLine($"Failed: {exception.Message}");
            return Failure;
        }

        private static int RunCreate(IServiceProvider services, string[] options, TextWriter output)
        {
            RejectUnknown(options);
            var entries = services.GetRequiredService<IDatabaseInitializer>().CreateDatabases();
            if (entries.Count == 0)
            {
                output.WriteLine("DatabaseSettings has no database items; nothing to create.");
                return Failure;
            }

            foreach (var entry in entries)
            {
                var status = entry.Result switch
                {
                    DatabaseCreateResult.Created => CreatedText,
                    DatabaseCreateResult.AlreadyExists => "exists",
                    DatabaseCreateResult.NotApplicable => "skipped (nothing to create on this engine)",
                    _ => "FAILED: " + entry.Error,
                };
                var name = entry.DatabaseName.Length == 0 ? string.Empty : $" ({entry.DatabaseName})";
                output.WriteLine($"  {entry.DatabaseId}{name}: {status}");
            }

            var failed = entries.Count(e => e.Result is null);
            output.WriteLine(failed == 0 ? DoneText : $"{failed} database(s) failed.");
            return failed == 0 ? Success : Failure;
        }

        private static int RunCheck(IServiceProvider services, string[] options, TextWriter output)
        {
            RejectUnknown(options);
            var entries = services.GetRequiredService<IDatabaseInitializer>().CheckConnections();
            if (entries.Count == 0)
            {
                output.WriteLine("DatabaseSettings has no database items; nothing to check.");
                return Failure;
            }

            foreach (var entry in entries)
            {
                var name = entry.DatabaseName.Length == 0 ? string.Empty : $" ({entry.DatabaseName})";
                output.WriteLine($"  {entry.DatabaseId}{name}: {(entry.Succeeded ? "ok" : "FAILED: " + entry.Error)}");
                output.Flush();
            }

            var failed = entries.Count(e => !e.Succeeded);
            output.WriteLine(failed == 0 ? DoneText : $"{failed} database(s) failed.");
            return failed == 0 ? Success : Failure;
        }

        private static int RunUpgrade(IServiceProvider services, string[] options, TextWriter output)
        {
            var dryRun = TakeFlag(ref options, "--dry-run");
            var allowNarrowing = TakeFlag(ref options, "--allow-narrowing");
            var fullCompare = TakeFlag(ref options, "--full-compare");
            var tableNames = new List<string>();
            while (TakeValue(ref options, "--table") is { } tableName)
                tableNames.Add(tableName);
            RejectUnknown(options);

            var upgradeOptions = new UpgradeOptions
            {
                AllowColumnNarrowing = allowNarrowing,
                CompareMode = fullCompare ? UpgradeCompareMode.Full : UpgradeCompareMode.Fast,
            };
            // Each table is written as it completes, so a caller showing the output live (DefineEditor
            // runs this command as a child process) sees progress rather than one block at the end.
            var report = services.GetRequiredService<IDatabaseInitializer>().UpgradeTables(new TableUpgradeRequest
            {
                Options = upgradeOptions,
                DryRun = dryRun,
                TableCompleted = table => WriteTable(output, table),
                TableNames = tableNames,
            });

            foreach (var assignment in report.TenantAssignments)
            {
                output.WriteLine($"  {assignment.DatabaseId}: company '{assignment.CompanyId}' " +
                    $"{(dryRun ? "would be given" : "given")} tenant '{assignment.TenantId}'");
            }
            foreach (var assignment in report.CompanyAssignments)
            {
                output.WriteLine($"  {assignment.DatabaseId}.{assignment.TableName}: {assignment.Rows} rows " +
                    $"{(dryRun ? "would be given" : "given")} company '{assignment.CompanyId}'");
            }
            foreach (var problem in report.Problems)
                output.WriteLine($"  {problem}");

            var summary = new StringBuilder();
            summary.Append(report.Tables.Count(t => t.Outcome == TableUpgradeOutcome.Created)).Append(" created, ")
                .Append(report.Tables.Count(t => t.Outcome == TableUpgradeOutcome.Upgraded)).Append(" upgraded, ")
                .Append(report.Tables.Count(t => t.Outcome == TableUpgradeOutcome.Unchanged)).Append(" unchanged");
            int byRecord = report.Tables.Count(t => t.UnchangedByRecord);
            if (byRecord > 0)
                summary.Append(" (").Append(byRecord).Append(" by upgrade record)");
            if (dryRun)
                summary.Append(", ").Append(report.Tables.Count(t => t.Outcome == TableUpgradeOutcome.Planned)).Append(" planned");
            summary.Append(", ").Append(report.Tables.Count(t => t.Outcome == TableUpgradeOutcome.Failed)).Append(" failed.");
            output.WriteLine(summary.ToString());
            return report.Succeeded ? Success : Failure;
        }

        private static int RunAddCompanyColumn(IServiceProvider services, string[] options, TextWriter output)
        {
            var dryRun = TakeFlag(ref options, "--dry-run");
            RejectUnknown(options);

            var defineAccess = services.GetRequiredService<Polhem.Definition.Storage.IDefineAccess>();
            var changed = CompanyScopeDefinitions.AddMissing(defineAccess, dryRun);
            foreach (var table in changed)
                output.WriteLine($"  company.{table}: {(dryRun ? "would add" : "added")} the company column");
            if (changed.Count == 0)
            {
                output.WriteLine("Every company table schema already has the company column.");
                return Success;
            }
            var verb = dryRun ? "would change" : "changed";
            output.WriteLine($"{changed.Count} table schemas {verb}. Run 'db upgrade' to apply them to the databases.");
            return Success;
        }

        private static void WriteTable(TextWriter output, TableUpgradeEntry table)
        {
            var status = table.Outcome switch
            {
                TableUpgradeOutcome.Created => CreatedText,
                TableUpgradeOutcome.Upgraded => "upgraded",
                TableUpgradeOutcome.Unchanged when table.UnchangedByRecord => "unchanged (upgrade record)",
                TableUpgradeOutcome.Unchanged => "unchanged",
                TableUpgradeOutcome.Planned => "planned",
                _ => "FAILED: " + table.Error,
            };
            var previous = table.PreviousStatus switch
            {
                TableUpgradeStatus.Failed => " (the previous upgrade failed)",
                TableUpgradeStatus.Upgrading => " (the previous upgrade did not finish)",
                _ => string.Empty,
            };
            output.WriteLine($"  {table.DatabaseId}.{table.TableName}: {status}{previous}");
            if (table.Outcome == TableUpgradeOutcome.Planned)
                output.WriteLine(Indent(table.CommandText));
            output.Flush();
        }

        private static int RunSeedAdmin(
            IServiceProvider services, string[] options, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            var seed = new AdministratorSeed
            {
                AdministratorRole = !TakeFlag(ref options, "--no-admin-role"),
                IsHeadCompany = TakeFlag(ref options, "--head-company"),
            };
            seed.UserId = TakeValue(ref options, "--user") ?? seed.UserId;
            seed.UserName = TakeValue(ref options, "--name") ?? string.Empty;
            seed.CompanyId = TakeValue(ref options, "--company") ?? string.Empty;
            seed.CompanyName = TakeValue(ref options, "--company-name") ?? string.Empty;
            seed.CompanyDatabaseId = TakeValue(ref options, "--company-database") ?? string.Empty;
            seed.TenantId = TakeValue(ref options, "--tenant") ?? string.Empty;
            seed.TenantName = TakeValue(ref options, "--tenant-name") ?? string.Empty;
            seed.DefaultCurrency = TakeValue(ref options, "--currency") ?? seed.DefaultCurrency;
            RejectUnknown(options);
            if (string.IsNullOrWhiteSpace(seed.CompanyId))
                throw new ArgumentException("--company is required.");

            seed.Password = ReadPassword(output, readSecret, getEnvironmentVariable, PasswordVariable, "Administrator password: ");

            var result = services.GetRequiredService<IDatabaseInitializer>().SeedAdministrator(seed);
            if (seed.TenantId.Length > 0)
                output.WriteLine($"  tenant {result.TenantId}: " + (result.TenantCreated ? CreatedText : "exists"));
            output.WriteLine($"  user {seed.UserId}: " + (result.UserCreated
                ? CreatedText
                : "exists, left unchanged (the password was not applied)"));
            output.WriteLine($"  company {seed.CompanyId} (database {result.CompanyDatabaseId}): " +
                             (result.CompanyCreated ? CreatedText : "exists, left unchanged"));
            if (seed.IsHeadCompany)
                output.WriteLine($"  company {seed.CompanyId}: head company of its tenant");
            if (seed.AdministratorRole)
            {
                output.WriteLine($"  role {AdministratorSeed.AdministratorRoleId}: " +
                                 (result.AdministratorRoleCreated ? CreatedText : "exists") +
                                 (result.AdministratorRoleAssigned ? $", assigned to {seed.UserId}" : string.Empty) +
                                 $", {result.AdministratorRoleGrantsAdded} grant(s) added");
            }
            output.WriteLine(DoneText);
            return Success;
        }

        private static int RunOperator(
            IServiceProvider services, string[] options, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            var action = options.Length > 0 && !options[0].StartsWith("--", StringComparison.Ordinal) ? options[0] : string.Empty;
            options = options.Skip(action.Length == 0 ? 0 : 1).ToArray();
            if (action is not ("add" or "disable" or "reset"))
                throw new ArgumentException(action.Length == 0
                    ? "db operator needs add, disable or reset."
                    : $"Unknown command 'db operator {action}'.");

            var operatorId = TakeValue(ref options, "--id");
            var operatorName = action == "add" ? TakeValue(ref options, "--name") : null;
            RejectUnknown(options, OperatorPasswordVariable);
            if (string.IsNullOrWhiteSpace(operatorId))
                throw new ArgumentException("--id is required.");

            // Creating the business object here, without a session, acts as the host itself. A client could not do this:
            // the API requires an operator's session for these methods.
            var system = services.GetRequiredService<IBusinessObjectFactory>().CreateSystemBO(Guid.Empty, isLocalCall: true);
            try
            {
                RunOperatorAction(system, action, operatorId, operatorName, output, readSecret, getEnvironmentVariable);
            }
            catch (UserMessageException ex)
            {
                // A password of an unacceptable length: the message is meant for the person at the prompt.
                return WriteFailure(output, ex);
            }
            output.WriteLine(DoneText);
            return Success;
        }

        private static void RunOperatorAction(
            ISystemBusinessObject system, string action, string operatorId, string? operatorName, TextWriter output,
            Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable)
        {
            switch (action)
            {
                case "add":
                    system.AddOperator(new AddOperatorArgs
                    {
                        OperatorId = operatorId,
                        OperatorName = operatorName ?? string.Empty,
                        Password = ReadPassword(output, readSecret, getEnvironmentVariable, OperatorPasswordVariable, "Operator password: "),
                    });
                    output.WriteLine($"  operator {operatorId}: {CreatedText}");
                    break;
                case "disable":
                    system.DisableOperator(new DisableOperatorArgs { OperatorId = operatorId });
                    output.WriteLine($"  operator {operatorId}: disabled, its sessions ended");
                    break;
                default:
                    system.ResetOperatorPassword(new ResetOperatorPasswordArgs
                    {
                        OperatorId = operatorId,
                        Password = ReadPassword(output, readSecret, getEnvironmentVariable, OperatorPasswordVariable, "New operator password: "),
                    });
                    output.WriteLine($"  operator {operatorId}: password set, enabled, its sessions ended");
                    break;
            }
        }

        private static string ReadPassword(
            TextWriter output, Func<string, string?> readSecret, Func<string, string?> getEnvironmentVariable,
            string variable, string prompt)
        {
            var fromEnvironment = getEnvironmentVariable(variable);
            if (!string.IsNullOrEmpty(fromEnvironment)) return fromEnvironment;

            var first = readSecret(prompt)
                ?? throw new ArgumentException(
                    $"No password: set {variable}, or run the command in an interactive terminal.");
            var second = readSecret("Repeat the password: ") ?? string.Empty;
            if (!string.Equals(first, second, StringComparison.Ordinal))
                throw new ArgumentException("The two passwords do not match.");
            output.WriteLine();
            return first;
        }

        /// <summary>
        /// Reads a line from the console without echoing it, or returns <c>null</c> when input is
        /// redirected and nobody can be prompted.
        /// </summary>
        private static string? ReadSecretFromConsole(string prompt)
        {
            if (Console.IsInputRedirected) return null;

            Console.Write(prompt);
            var secret = new StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter) break;
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (secret.Length > 0) secret.Length--;
                    continue;
                }
                if (!char.IsControl(key.KeyChar)) secret.Append(key.KeyChar);
            }
            Console.WriteLine();
            return secret.ToString();
        }

        private static bool TakeFlag(ref string[] options, string name)
        {
            var index = Array.IndexOf(options, name);
            if (index < 0) return false;
            options = options.Where((_, i) => i != index).ToArray();
            return true;
        }

        private static string? TakeValue(ref string[] options, string name)
        {
            var index = Array.IndexOf(options, name);
            if (index < 0) return null;
            if (index + 1 >= options.Length || options[index + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"{name} needs a value.");
            var value = options[index + 1];
            options = options.Where((_, i) => i != index && i != index + 1).ToArray();
            return value;
        }

        private static void RejectUnknown(string[] options) => RejectUnknown(options, PasswordVariable);

        private static void RejectUnknown(string[] options, string passwordVariable)
        {
            if (options.Length == 0) return;
            // Only an option name is echoed, never a value: a password typed on the command line by
            // mistake (`--password=x`, or a bare argument) must not reach the terminal or a CI log.
            var first = options[0];
            if (first.StartsWith("--password", StringComparison.Ordinal))
                throw new ArgumentException($"There is no --password option; set {passwordVariable} or answer the prompt.");
            if (!first.StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Unexpected argument; values follow the option they belong to.");
            var equals = first.IndexOf('=', StringComparison.Ordinal);
            throw new ArgumentException($"Unknown option '{(equals < 0 ? first : first[..equals])}'.");
        }

        private static int WriteUsage(TextWriter output, string? error)
        {
            if (error is not null) output.WriteLine(error);
            output.Write(Usage);
            return error is null ? Success : UsageError;
        }

        private static string Indent(string text)
            => string.Join(Environment.NewLine, text.Split('\n').Select(line => "      " + line.TrimEnd('\r')));
    }
}
