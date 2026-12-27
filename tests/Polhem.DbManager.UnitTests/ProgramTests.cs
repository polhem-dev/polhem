using System.ComponentModel;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Hosting.Database;
using Polhem.Tests.Shared;

namespace Polhem.DbManager.UnitTests
{
    /// <summary>
    /// The <c>polhem-db</c> command line: how it finds the definition folder, and the db commands run end to end
    /// against SQLite files in a temporary folder.
    /// </summary>
    /// <remarks>
    /// A test that builds the framework's services runs the tool as a child process, as DefineEditor does: the
    /// framework's definition cache is process-wide, so a second definition folder in the same process would be served
    /// the first one's settings.
    /// </remarks>
    public sealed class ProgramTests : IDisposable
    {
        private readonly string _definePath = Path.Combine(Path.GetTempPath(), $"polhem-dbmanager-{Guid.NewGuid():N}");

        public ProgramTests() => Directory.CreateDirectory(_definePath);

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(_definePath, recursive: true); } catch (IOException) { /* best effort */ }
        }

        private int Run(params string[] args) => Program.Run(args, new StringWriter(), _definePath);

        private static (int ExitCode, string Output) RunTool(string workingDirectory, params string[] args)
            => RunTool(workingDirectory, new Dictionary<string, string>(), args);

        private static (int ExitCode, string Output) RunTool(
            string workingDirectory, IReadOnlyDictionary<string, string> environment, params string[] args)
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo("dotnet")
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (var (name, value) in environment) startInfo.Environment[name] = value;
            startInfo.ArgumentList.Add(typeof(Program).Assembly.Location);
            foreach (var arg in args) startInfo.ArgumentList.Add(arg);
            using var process = System.Diagnostics.Process.Start(startInfo)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail($"polhem-db {string.Join(' ', args)} did not finish within two minutes.");
            }
            return (process.ExitCode, output.Result + error.Result);
        }

        private string RunForOutput(params string[] args)
        {
            var output = new StringWriter();
            Program.Run(args, output, _definePath);
            return output.ToString();
        }

        /// <summary>The variables that point the tool at a SQLite common database in the test folder.</summary>
        private Dictionary<string, string> CommonDatabaseVariables() => new()
        {
            ["Polhem__CommonDatabase__DatabaseType"] = "SQLite",
            ["Polhem__CommonDatabase__ConnectionString"] = $"Data Source={Path.Combine(_definePath, "common.db")}",
        };

        /// <summary>A definition folder with the defaults and SQLite company and log databases.</summary>
        private string DeploymentFolder()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = "company_a",
                CategoryId = DbCategoryIds.Company,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_definePath, "company_a.db")}",
            });
            settings.Items.Add(new DatabaseItem
            {
                Id = "log",
                CategoryId = DbCategoryIds.Log,
                DatabaseType = DatabaseType.SQLite,
                ConnectionString = $"Data Source={Path.Combine(_definePath, "log.db")}",
            });
            Polhem.Core.Serialization.XmlCodec.SerializeToFile(settings, Path.Combine(definePath, "DatabaseSettings.xml"));
            return definePath;
        }

        [Fact]
        [DisplayName("A first deployment from the common database runs import, create, upgrade and check in turn")]
        public void Run_CommonDatabase_FirstDeployment()
        {
            var definePath = DeploymentFolder();
            var variables = CommonDatabaseVariables();

            var dryRun = RunTool(_definePath, variables, "import", "--dry-run", "--define", definePath);
            Assert.Equal(DatabaseCommandLine.Success, dryRun.ExitCode);
            Assert.Contains("Dry run:", dryRun.Output, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(_definePath, "common.db")));

            var import = RunTool(_definePath, variables, "import", "--define", definePath);
            Assert.True(import.ExitCode == DatabaseCommandLine.Success, import.Output);
            Assert.Contains("st_define: created", import.Output, StringComparison.Ordinal);

            // The other commands read the stored settings, so the folder they are given needs none.
            var empty = Path.Combine(_definePath, "Empty");
            Directory.CreateDirectory(empty);
            foreach (var command in new[] { "create", "upgrade", "check" })
            {
                var result = RunTool(_definePath, variables, command, "--define", empty);
                Assert.True(result.ExitCode == DatabaseCommandLine.Success, $"{command}: {result.Output}");
                Assert.Contains("read from the common database (SQLite)", result.Output, StringComparison.Ordinal);
            }
            Assert.True(File.Exists(Path.Combine(_definePath, "company_a.db")));

            var again = RunTool(_definePath, variables, "import", "--define", definePath);
            Assert.Equal(DatabaseCommandLine.Success, again.ExitCode);
            Assert.Contains("common database: exists", again.Output, StringComparison.Ordinal);
            Assert.Contains("\n0 added, 0 changed,", again.Output, StringComparison.Ordinal);

            var settings = Path.Combine(definePath, "SystemSettings.xml");
            var system = new SystemSettings();
            system.CommonConfiguration.DefaultLanguage = "en-US";
            Polhem.Core.Serialization.XmlCodec.SerializeToFile(system, settings);
            var refused = RunTool(_definePath, variables, "import", "--define", definePath);
            Assert.Equal(DatabaseCommandLine.Failure, refused.ExitCode);
            Assert.Contains("--replace-settings", refused.Output, StringComparison.Ordinal);
            var replaced = RunTool(_definePath, variables, "import", "--replace-settings", "--define", definePath);
            Assert.True(replaced.ExitCode == DatabaseCommandLine.Success, replaced.Output);
            Assert.Contains("SystemSettings: changed", replaced.Output, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("In common mode the master key comes from the hosts' Polhem:MasterKeySource section")]
        public void Run_CommonDatabase_UsesMasterKeySourceSection()
        {
            var definePath = DeploymentFolder();
            var variables = CommonDatabaseVariables();
            Assert.Equal(DatabaseCommandLine.Success, RunTool(_definePath, variables, "import", "--define", definePath).ExitCode);
            variables["Polhem__MasterKeySource__Type"] = "File";
            variables["Polhem__MasterKeySource__Value"] = "hosts.key";

            var missing = RunTool(_definePath, variables, "check", "--define", definePath);
            Assert.Equal(DatabaseCommandLine.Failure, missing.ExitCode);
            Assert.Contains("hosts.key", missing.Output, StringComparison.Ordinal);

            variables["Polhem__MasterKeySource__AutoCreate"] = "true";
            var notCreated = RunTool(_definePath, variables, "check", "--define", definePath);
            Assert.Equal(DatabaseCommandLine.Failure, notCreated.ExitCode);
            Assert.False(File.Exists(Path.Combine(definePath, "hosts.key")));

            var created = RunTool(_definePath, variables, "create", "--define", definePath);
            Assert.True(created.ExitCode == DatabaseCommandLine.Success, created.Output);
            Assert.True(File.Exists(Path.Combine(definePath, "hosts.key")));
            Assert.Contains("master key: created", created.Output, StringComparison.Ordinal);
            Assert.Equal(DatabaseCommandLine.Success, RunTool(_definePath, variables, "check", "--define", definePath).ExitCode);
        }

        [Fact]
        [DisplayName("A command against a common database that was never imported fails and points to import")]
        public void Run_CommonDatabaseNotImported_PointsToImport()
        {
            var empty = Path.Combine(_definePath, "Empty");
            Directory.CreateDirectory(empty);

            var (exitCode, output) = RunTool(_definePath, CommonDatabaseVariables(), "check", "--define", empty);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("polhem-db import", output, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("import without the common database variables is a usage error")]
        public void Run_ImportWithoutCommonDatabase_IsUsageError()
        {
            var output = new StringWriter();
            var environment = new ConfigurationBuilder().Build();

            var exitCode = Program.Run(["import", "--define", DeploymentFolder()], output, _definePath, environment);

            Assert.Equal(DatabaseCommandLine.UsageError, exitCode);
            Assert.Contains("Polhem__CommonDatabase__ConnectionString", output.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("import refuses a relative SQLite path for the common database")]
        public void Run_ImportRelativeSqlitePath_Fails()
        {
            var output = new StringWriter();
            var environment = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Polhem:CommonDatabase:DatabaseType"] = "SQLite",
                    ["Polhem:CommonDatabase:ConnectionString"] = "Data Source=common.db",
                })
                .Build();

            var exitCode = Program.Run(["import", "--define", DeploymentFolder()], output, _definePath, environment);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("relative", output.ToString(), StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(_definePath, "common.db")));
        }

        [Fact]
        [DisplayName("No arguments prints the usage and is a usage error; --help prints it and succeeds")]
        public void Run_NoArgumentsOrHelp_PrintsUsage()
        {
            Assert.Equal(DatabaseCommandLine.UsageError, Run());
            Assert.Equal(DatabaseCommandLine.Success, Run("--help"));
            Assert.Contains("polhem-db <command>", RunForOutput("--help"), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("--version prints the version and succeeds")]
        public void Run_Version_PrintsVersion()
        {
            Assert.Equal(DatabaseCommandLine.Success, Run("--version"));
            Assert.NotEmpty(RunForOutput("--version").Trim());
        }

        [Fact]
        [DisplayName("A folder without SystemSettings.xml is a usage error that names the folder")]
        public void Run_FolderWithoutSystemSettings_IsUsageError()
        {
            Assert.Equal(DatabaseCommandLine.UsageError, Run("check"));
            Assert.Contains(_definePath, RunForOutput("check"), StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("--define without a value is a usage error")]
        public void Run_DefineWithoutValue_IsUsageError()
        {
            Assert.Equal(DatabaseCommandLine.UsageError, Run("check", "--define"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("create, check and upgrade run against the folder named by --define, and --table limits the upgrade")]
        public void Run_SqliteFolder_CreatesChecksAndUpgrades()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            SaveSqliteSettings(definePath);
            var other = Path.Combine(_definePath, "elsewhere");
            Directory.CreateDirectory(other);

            Assert.Equal(DatabaseCommandLine.Success, RunTool(other, "create", "--define", definePath).ExitCode);
            Assert.Equal(DatabaseCommandLine.Success, RunTool(other, "check", "--define", "../Define").ExitCode);
            Assert.Equal(DatabaseCommandLine.Success, RunTool(other, "upgrade", "--table", "st_company", "--define", definePath).ExitCode);

            Assert.True(TableExists(definePath, DbCategoryIds.Common, "st_company"));
            Assert.False(TableExists(definePath, DbCategoryIds.Common, "st_session"));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A SQLite item with a relative path fails with an explanation and creates no file")]
        public void Run_RelativeSqlitePath_FailsWithoutCreatingFile()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = DbCategoryIds.Common, CategoryId = DbCategoryIds.Common, DatabaseType = DatabaseType.SQLite,
                ConnectionString = "Data Source=relative.db",
            });
            File.WriteAllText(Path.Combine(definePath, "DatabaseSettings.xml"), Polhem.Core.Serialization.XmlCodec.Serialize(settings));
            var (exitCode, output) = RunTool(_definePath, "check", "--define", definePath);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("'relative.db' is relative", output, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(_definePath, "relative.db")));
            Assert.False(File.Exists(Path.Combine(definePath, "relative.db")));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A |DataDirectory| SQLite path opens the file in the folder that holds the definition folder")]
        public void Run_DataDirectorySqlitePath_UsesFolderAboveDefine()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            var settings = new DatabaseSettings();
            settings.Items!.Add(new DatabaseItem
            {
                Id = DbCategoryIds.Common, CategoryId = DbCategoryIds.Common, DatabaseType = DatabaseType.SQLite,
                ConnectionString = "Data Source=|DataDirectory|app.db",
            });
            File.WriteAllText(Path.Combine(definePath, "DatabaseSettings.xml"), Polhem.Core.Serialization.XmlCodec.Serialize(settings));
            var other = Path.Combine(_definePath, "elsewhere");
            Directory.CreateDirectory(other);

            var (exitCode, output) = RunTool(other, "check", "--define", definePath);

            Assert.True(exitCode == DatabaseCommandLine.Success, output);
            Assert.True(File.Exists(Path.Combine(_definePath, "app.db")));
            Assert.False(File.Exists(Path.Combine(other, "app.db")));
        }

        [Fact]
        [DisplayName("An unset master key variable fails with its name when SystemSettings holds an encrypted key")]
        public void Run_MissingMasterKeyWithEncryptedKey_NamesVariable()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            var variable = $"POLHEM_TEST_UNSET_{Guid.NewGuid():N}";
            var systemSettings = Path.Combine(definePath, "SystemSettings.xml");
            var document = System.Xml.Linq.XDocument.Load(systemSettings);
            var keys = document.Descendants("SecurityKeySettings").Single();
            keys.Add(new System.Xml.Linq.XElement("ConfigEncryptionKey", "encrypted-value"));
            document.Save(systemSettings);
            var (exitCode, output) = RunTool(_definePath, "check", "--define", definePath, "--master-key-env", variable);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains(variable, output, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("create makes a missing master key file, owner-only, and reports its path without the key")]
        public void Run_CreateWithoutKeyFile_CreatesKeyFile()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            SaveSqliteSettings(definePath);
            var keyFile = Path.Combine(definePath, "Master.key");

            var (exitCode, output) = RunTool(_definePath, "create", "--define", definePath, "--master-key-file", keyFile);

            Assert.Equal(DatabaseCommandLine.Success, exitCode);
            Assert.True(File.Exists(keyFile));
            Assert.Contains($"master key: created {keyFile}", output, StringComparison.Ordinal);
            Assert.DoesNotContain(File.ReadAllText(keyFile).Trim(), output, StringComparison.Ordinal);
            if (!OperatingSystem.IsWindows())
            {
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(keyFile));
            }

            var key = File.ReadAllText(keyFile);
            var (again, secondOutput) = RunTool(_definePath, "create", "--define", definePath, "--master-key-file", keyFile);
            Assert.Equal(DatabaseCommandLine.Success, again);
            Assert.Equal(key, File.ReadAllText(keyFile));
            Assert.DoesNotContain("master key: created", secondOutput, StringComparison.Ordinal);
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("Commands other than create fail without the master key file and do not create it")]
        public void Run_CheckWithoutKeyFile_FailsWithoutCreating()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            SaveSqliteSettings(definePath);
            var keyFile = Path.Combine(definePath, "Master.key");

            var (exitCode, output) = RunTool(_definePath, "check", "--define", definePath, "--master-key-file", keyFile);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("Master key file not found", output, StringComparison.Ordinal);
            Assert.False(File.Exists(keyFile));
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("rebuild-group-accounts writes the missing copies of granted accounts, goes on after a company that fails, and refuses without an enabled head company")]
        public void Run_RebuildGroupAccounts_WritesMissingCopies()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            SaveSqliteSettings(definePath, "east");
            (int ExitCode, string Output) Tool(params string[] args)
                => RunTool(_definePath, new Dictionary<string, string> { [DatabaseCommandLine.PasswordVariable] = "Start-Pass-1" }, [.. args, "--define", definePath]);
            Assert.Equal(DatabaseCommandLine.Success, Tool("create").ExitCode);
            Assert.Equal(DatabaseCommandLine.Success, Tool("upgrade").ExitCode);
            foreach (var (company, database) in new[] { ("hq", "company"), ("far", "east"), ("gone", "east"), ("near", "company") })
            {
                var seeded = Tool("seed-admin", "--company", company, "--company-database", database);
                Assert.True(seeded.ExitCode == DatabaseCommandLine.Success, seeded.Output);
            }
            Sql(definePath, "common", "UPDATE st_company SET company_database_id = 'missing' WHERE sys_id = 'gone'");
            Sql(definePath, "company", "INSERT INTO st_user_access (sys_rowid, sys_company_id, user_rowid, enabled) " +
                "SELECT sys_rowid, 'far', sys_rowid, 1 FROM st_user WHERE sys_company_id = 'hq'");

            var alone = Tool("rebuild-group-accounts");
            Assert.Equal(DatabaseCommandLine.Failure, alone.ExitCode);
            Assert.Contains("not a company group", alone.Output, StringComparison.Ordinal);

            var systemSettings = Path.Combine(definePath, "SystemSettings.xml");
            var document = System.Xml.Linq.XDocument.Load(systemSettings);
            document.Root!.Element("CommonConfiguration")!.SetElementValue("IsGroupDeployment", true);
            document.Root!.Element("BackendConfiguration")!.SetElementValue("HeadCompanyId", "hq");
            document.Save(systemSettings);

            var first = Tool("rebuild-group-accounts");
            Assert.Equal(DatabaseCommandLine.Failure, first.ExitCode);
            Assert.Contains("far (database east): 1 written", first.Output, StringComparison.Ordinal);
            Assert.Contains("gone (database missing): FAILED: ", first.Output, StringComparison.Ordinal);
            Assert.Contains("near (database company): skipped", first.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("  hq ", first.Output, StringComparison.Ordinal);
            Assert.Equal(1L, Sql(definePath, "east", "SELECT COUNT(*) FROM st_user WHERE sys_company_id = 'hq' AND is_projection = 1 AND password = ''"));

            Sql(definePath, "common", "DELETE FROM st_company WHERE sys_id = 'gone'");
            var second = Tool("rebuild-group-accounts");
            Assert.True(second.ExitCode == DatabaseCommandLine.Success, second.Output);
            Assert.Contains("far (database east): 0 written", second.Output, StringComparison.Ordinal);

            // A database made from a copy of the head company's holds the accounts themselves until they are turned into copies.
            Sql(definePath, "east", "UPDATE st_user SET is_projection = 0, password = 'hash' WHERE sys_company_id = 'hq'");
            var split = Tool("rebuild-group-accounts");
            Assert.Equal(DatabaseCommandLine.Failure, split.ExitCode);
            Assert.Contains("turn the head company's accounts in it into copies first", split.Output, StringComparison.Ordinal);
            Sql(definePath, "east", "UPDATE st_user SET is_projection = 1, password = '' WHERE sys_company_id = 'hq'");
            Assert.Equal(DatabaseCommandLine.Success, Tool("rebuild-group-accounts").ExitCode);

            Sql(definePath, "common", "UPDATE st_company SET company_database_id = '' WHERE sys_id = 'hq'");
            var homeless = Tool("rebuild-group-accounts");
            Assert.Equal(DatabaseCommandLine.Failure, homeless.ExitCode);
            Assert.Contains("names no database", homeless.Output, StringComparison.Ordinal);

            Sql(definePath, "common", "UPDATE st_company SET enabled = 0 WHERE sys_id = 'hq'");
            var disabled = Tool("rebuild-group-accounts");
            Assert.Equal(DatabaseCommandLine.Failure, disabled.ExitCode);
            Assert.Contains("'hq'", disabled.Output, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("Passing both --master-key-file and --master-key-env is a usage error")]
        public void Run_BothMasterKeyOptions_IsUsageError()
        {
            var (exitCode, output) = RunTool(
                _definePath, "check", "--master-key-file", "Master.key", "--master-key-env", "SOME_VARIABLE");

            Assert.Equal(DatabaseCommandLine.UsageError, exitCode);
            Assert.Contains("--master-key-file or --master-key-env", output, StringComparison.Ordinal);
        }

        [Fact]
        [DisplayName("A SystemSettings.xml that still names a master key source fails and says where the source is set now")]
        public void Run_SystemSettingsWithMasterKeySource_Fails()
        {
            var definePath = Path.Combine(_definePath, "Define");
            Defaults.MaterializeTo(definePath);
            var systemSettings = Path.Combine(definePath, "SystemSettings.xml");
            var document = System.Xml.Linq.XDocument.Load(systemSettings);
            document.Descendants("SecurityKeySettings").Single().Add(new System.Xml.Linq.XElement("MasterKeySource",
                new System.Xml.Linq.XElement("Type", "File"), new System.Xml.Linq.XElement("Value", "Master.key")));
            document.Save(systemSettings);

            var (exitCode, output) = RunTool(_definePath, "check", "--define", definePath);

            Assert.Equal(DatabaseCommandLine.Failure, exitCode);
            Assert.Contains("Polhem:MasterKeySource", output, StringComparison.Ordinal);
        }

        private static object? Sql(string definePath, string database, string sql)
        {
            using var connection = new SqliteConnection($"Data Source={DatabaseFile(definePath, database)};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            return command.ExecuteScalar();
        }

        private static void SaveSqliteSettings(string definePath, params string[] otherCompanyDatabases)
        {
            var settings = new DatabaseSettings();
            foreach (var id in new[] { DbCategoryIds.Common, DbCategoryIds.Company, DbCategoryIds.Log }.Concat(otherCompanyDatabases))
            {
                settings.Items!.Add(new DatabaseItem
                {
                    Id = id,
                    CategoryId = otherCompanyDatabases.Contains(id) ? DbCategoryIds.Company : id,
                    DatabaseType = DatabaseType.SQLite,
                    ConnectionString = $"Data Source={DatabaseFile(definePath, id)};Pooling=False",
                });
            }
            File.WriteAllText(Path.Combine(definePath, "DatabaseSettings.xml"),
                Polhem.Core.Serialization.XmlCodec.Serialize(settings));
        }

        private static string DatabaseFile(string definePath, string category)
            => Path.Combine(definePath, "data", category + ".db");

        private static bool TableExists(string definePath, string category, string table)
        {
            using var connection = new SqliteConnection($"Data Source={DatabaseFile(definePath, category)};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
            command.Parameters.AddWithValue("$name", table);
            return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0;
        }
    }
}
