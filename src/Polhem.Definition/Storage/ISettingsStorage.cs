using Polhem.Definition.Settings;

namespace Polhem.Definition.Storage
{
    /// <summary>
    /// Reads and writes the two settings a host starts from, <see cref="SystemSettings"/> and
    /// <see cref="DatabaseSettings"/>, and says how their caches learn of a change.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These two are kept apart from <see cref="IDefineStorage"/> because the host reads them before its services
    /// exist: <see cref="DatabaseSettings"/> is what the definition storage connects with. A host either reads them
    /// from its definition folder (<see cref="FileSettingsStorage"/>) or, given a connection to its common database,
    /// from that database, where every host of a deployment reads the same rows.
    /// </para>
    /// <para>
    /// The host chooses the storage once, when it starts, and neither of the framework's storages reads from another
    /// source when its own has no settings.
    /// </para>
    /// </remarks>
    public interface ISettingsStorage
    {
        /// <summary>
        /// Gets the system settings.
        /// </summary>
        /// <exception cref="FileNotFoundException">The settings are not stored. A storage that can name the missing
        /// definition throws the derived <see cref="DefinitionNotFoundException"/>.</exception>
        SystemSettings GetSystemSettings();

        /// <summary>
        /// Saves the system settings.
        /// </summary>
        /// <param name="settings">The system settings.</param>
        void SaveSystemSettings(SystemSettings settings);

        /// <summary>
        /// Gets the database settings the host connects with. Passwords keep their stored form, so an
        /// <c>enc:</c> value is still encrypted.
        /// </summary>
        /// <exception cref="FileNotFoundException">The settings are not stored. A storage that can name the missing
        /// definition throws the derived <see cref="DefinitionNotFoundException"/>.</exception>
        DatabaseSettings GetDatabaseSettings();

        /// <summary>
        /// Saves the database settings as they are given; encrypting passwords is the caller's part.
        /// </summary>
        /// <param name="settings">The database settings.</param>
        void SaveDatabaseSettings(DatabaseSettings settings);

        /// <summary>
        /// Gets what a cache of <paramref name="defineType"/> watches to learn that the stored settings changed: the
        /// files to monitor, or the cache-notify key.
        /// </summary>
        /// <param name="defineType"><see cref="DefineType.SystemSettings"/> or <see cref="DefineType.DatabaseSettings"/>.</param>
        /// <returns><see cref="DefineChangeSource.None"/> for any other type.</returns>
        DefineChangeSource GetChangeSource(DefineType defineType);
    }
}
