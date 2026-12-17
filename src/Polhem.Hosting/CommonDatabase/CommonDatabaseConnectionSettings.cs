using Polhem.Definition;
using Polhem.Definition.Settings;

namespace Polhem.Hosting.CommonDatabase
{
    /// <summary>
    /// The database settings of the connection that reads the stored settings: the <c>common</c> item alone.
    /// </summary>
    /// <remarks>
    /// The stored settings cannot be read through the host's own connection manager, which takes its settings from
    /// the cache this connection fills.
    /// </remarks>
    internal sealed class CommonDatabaseConnectionSettings : IDatabaseSettingsProvider
    {
        private readonly DatabaseSettings _settings;

        public CommonDatabaseConnectionSettings(DatabaseItem commonItem)
        {
            ArgumentNullException.ThrowIfNull(commonItem);
            _settings = new DatabaseSettings();
            _settings.Items!.Add(commonItem.Clone());
        }

        public DatabaseSettings Get() => _settings;

        public DatabaseItem GetItem(string databaseId)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);
            return _settings.Items!.GetOrDefault(databaseId)
                ?? throw new KeyNotFoundException($"DatabaseItem '{databaseId}' not found.");
        }

        public void ValidateRequired()
        {
            // The only item is the common one.
        }
    }
}
