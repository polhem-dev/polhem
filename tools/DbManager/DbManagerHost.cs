using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Polhem.Core;
using Polhem.Db.Manager;
using Polhem.Db.Providers.MySql;
using Polhem.Db.Providers.Oracle;
using Polhem.Db.Providers.PostgreSql;
using Polhem.Db.Providers.Sqlite;
using Polhem.Db.Providers.SqlServer;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Security;
using Polhem.Definition.Settings;
using Polhem.Hosting.Database;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.DbManager;

/// <summary>
/// Builds the services the <c>db</c> commands need, the way an application's server does: from a definition folder, or
/// from the settings stored in the common database. The driver of every supported database is registered.
/// </summary>
internal static class DbManagerHost
{
    /// <summary>Builds the host for <paramref name="definePath"/>, or for <paramref name="commonDatabase"/> when it is
    /// given. The host is not started.</summary>
    /// <remarks>
    /// The master key comes from <paramref name="masterKeyFile"/> when it is given. Otherwise, with a common database
    /// whose hosts name a source in their <c>Polhem:MasterKeySource</c> section, it comes from that source, resolved
    /// as <see cref="PolhemHostApplicationBuilderExtensions.AddPolhemBackend"/> resolves it for a host, with a relative
    /// file path under <paramref name="definePath"/>; its <c>AutoCreate</c> is honoured only when
    /// <paramref name="createKeyFile"/> is set. Otherwise it comes from the environment
    /// variable <paramref name="masterKeyVariable"/> (<c>POLHEM_MASTER_KEY</c> when it is <see langword="null"/>), as the
    /// server reads it. When the variable has no key and SystemSettings holds no encrypted key, a key for this process
    /// only is enough, since nothing has to be decrypted; with an encrypted key the variable is required. A missing key
    /// file is created only when <paramref name="createKeyFile"/> is set (the <c>create</c> command, which sets up a new
    /// deployment), as <see cref="FileMasterKeyProvider"/> creates one: a new key in an owner-only file. For the other
    /// commands it fails, so a mistyped path does not leave a second key behind.
    /// <para><c>|DataDirectory|</c> is pointed at the folder that holds <paramref name="definePath"/>, as
    /// <c>AddPolhemBackend</c> points it for the server (<see cref="DataDirectory.EnsureDefault"/>).</para>
    /// </remarks>
    /// <param name="definePath">The definition folder; with a common database, only the folder a relative master key
    /// file and <c>|DataDirectory|</c> are under.</param>
    /// <param name="commonDatabase">The common database the settings are read from, or <see langword="null"/> to read
    /// them from <paramref name="definePath"/>.</param>
    /// <param name="hostConfiguration">With a common database, the configuration the hosts read, added whole to the
    /// host's configuration as a host has it; its <c>Polhem:MasterKeySource</c> and <c>Polhem:Security</c> sections
    /// are what the framework reads from it. Otherwise <see langword="null"/>.</param>
    /// <param name="masterKeyFile">The full path of the master key file, or <see langword="null"/> to use a variable.</param>
    /// <param name="masterKeyVariable">The variable that holds the master key, or <see langword="null"/> for the default.</param>
    /// <param name="createKeyFile">Whether a missing master key file may be created.</param>
    /// <param name="createdKeyFile">The key file this call created, or <see langword="null"/>.</param>
    /// <exception cref="InvalidOperationException">The master key is needed and cannot be found.</exception>
    public static IHost Build(string definePath, CommonDatabaseOptions? commonDatabase, IConfiguration? hostConfiguration,
        string? masterKeyFile, string? masterKeyVariable, bool createKeyFile, out string? createdKeyFile)
    {
        RegisterProviders();
        DataDirectory.EnsureDefault(definePath);

        var paths = new PathOptions { DefinePath = definePath };
        var settings = commonDatabase is null
            ? SystemSettingsLoader.Load(paths)
            : CommonDatabaseConnection.ReadSystemSettings(commonDatabase);

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Logging.AddSimpleConsole(options => options.SingleLine = true).SetMinimumLevel(LogLevel.Warning);

        IMasterKeyProvider? provider;
        createdKeyFile = null;
        bool createFile = false;
        if (hostConfiguration is not null)
            builder.Configuration.AddConfiguration(hostConfiguration);
        string? configuredKeyFile = null;
        if (masterKeyFile is null && masterKeyVariable is null && commonDatabase is not null
            && !string.IsNullOrWhiteSpace(builder.Configuration["Polhem:MasterKeySource:Type"]))
        {
            // The hosts name their master key source in configuration: AddPolhemBackend resolves it the same way.
            // Only create may make a key, as with --master-key-file, so a command run from the wrong folder does not
            // leave a second key behind.
            provider = null;
            if (!createKeyFile)
            {
                builder.Configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { ["Polhem:MasterKeySource:AutoCreate"] = "false" });
            }
            else if (string.Equals(builder.Configuration["Polhem:MasterKeySource:Type"], "File", StringComparison.OrdinalIgnoreCase))
            {
                var value = builder.Configuration["Polhem:MasterKeySource:Value"];
                var path = Path.Combine(definePath,
                    string.IsNullOrWhiteSpace(value) ? FileMasterKeyProvider.DefaultFileName : value);
                if (!File.Exists(path)) configuredKeyFile = path;
            }
        }
        else if (masterKeyFile is not null)
        {
            createFile = createKeyFile && !File.Exists(masterKeyFile);
            provider = new FileMasterKeyProvider(masterKeyFile, createFile);
        }
        else
        {
            var variable = masterKeyVariable ?? EnvironmentMasterKeyProvider.DefaultVariableName;
            provider = new EnvironmentMasterKeyProvider(
                variable, AllowProcessMasterKey(variable, settings.BackendConfiguration.SecurityKeySettings));
        }
        if (commonDatabase is null)
        {
            SysInfo.Initialize(settings.CommonConfiguration);
            builder.Services.AddPolhemPayload(
                settings.CommonConfiguration.ApiPayloadOptions, settings.CommonConfiguration.IsDebugMode);
            builder.Services.AddPolhemFramework(settings.BackendConfiguration, paths,
                new PolhemFrameworkOptions { MasterKeyProvider = provider });
        }
        else
        {
            // The way a host that reads the common database starts, with the same checks of the stored settings.
            builder.AddPolhemBackend(options =>
            {
                options.DefinePath = definePath;
                options.CommonDatabase = commonDatabase;
                if (provider is not null) options.MasterKeyProvider = provider;
            });
        }
        var host = builder.Build();
        if (createFile && File.Exists(masterKeyFile)) createdKeyFile = masterKeyFile;
        if (configuredKeyFile is not null && File.Exists(configuredKeyFile)) createdKeyFile = configuredKeyFile;
        return host;
    }

    private static bool AllowProcessMasterKey(string variable, SecurityKeySettings keys)
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) return false;
        // The keys decrypted with the master key when the framework starts.
        if (!string.IsNullOrEmpty(keys.ApiEncryptionKey) || !string.IsNullOrEmpty(keys.ConfigEncryptionKey))
        {
            throw new InvalidOperationException(
                $"The master key environment variable '{variable}' is not set, and SystemSettings holds encrypted keys "
                + "that need it. Set it to the key the server uses, or pass --master-key-file.");
        }
        return true;
    }

    /// <summary>Registers the provider and dialect of every supported database.</summary>
    public static void RegisterProviders()
    {
        DbProviderRegistry.Register(DatabaseType.SQLServer, Microsoft.Data.SqlClient.SqlClientFactory.Instance);
        DbDialectRegistry.Register(DatabaseType.SQLServer, new SqlDialectFactory());
        DbProviderRegistry.Register(DatabaseType.PostgreSQL, Npgsql.NpgsqlFactory.Instance);
        DbDialectRegistry.Register(DatabaseType.PostgreSQL, new PgDialectFactory());
        DbProviderRegistry.Register(DatabaseType.MySQL, MySqlConnector.MySqlConnectorFactory.Instance);
        DbDialectRegistry.Register(DatabaseType.MySQL, new MySqlDialectFactory());
        DbProviderRegistry.Register(DatabaseType.Oracle, Oracle.ManagedDataAccess.Client.OracleClientFactory.Instance);
        DbDialectRegistry.Register(DatabaseType.Oracle, new OracleDialectFactory());
        DbProviderRegistry.Register(DatabaseType.SQLite, new SqliteProviderFactory(SqliteFactory.Instance));
        DbDialectRegistry.Register(DatabaseType.SQLite, new SqliteDialectFactory());
    }
}
