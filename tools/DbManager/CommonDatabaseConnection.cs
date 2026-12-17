using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Settings;
using Polhem.Hosting.DependencyInjection;

namespace Polhem.DbManager;

/// <summary>
/// The database settings of the common database alone, for reading the stored settings before the services exist.
/// </summary>
internal sealed class CommonDatabaseConnection : IDatabaseSettingsProvider
{
    private readonly DatabaseSettings _settings = new();

    private CommonDatabaseConnection(CommonDatabaseOptions database)
    {
        _settings.Items!.Add(new DatabaseItem
        {
            Id = DbCategoryIds.Common,
            CategoryId = DbCategoryIds.Common,
            DatabaseType = database.DatabaseType,
            ConnectionString = database.ConnectionString,
        });
    }

    /// <summary>Reads the system settings stored in the common database.</summary>
    /// <exception cref="Polhem.Definition.Storage.DefinitionNotFoundException">They are not stored.</exception>
    public static SystemSettings ReadSystemSettings(CommonDatabaseOptions database)
    {
        using var connections = new DbConnectionManagerService(new CommonDatabaseConnection(database));
        return new DbDefineStorage(connections, new CacheNotifyService(), DbCategoryIds.Common).GetSystemSettings();
    }

    public DatabaseSettings Get() => _settings;

    public DatabaseItem GetItem(string databaseId)
        => _settings.Items!.GetOrDefault(databaseId) ?? throw new KeyNotFoundException($"DatabaseItem '{databaseId}' not found.");

    public void ValidateRequired()
    {
        // The only item is the common one.
    }
}
