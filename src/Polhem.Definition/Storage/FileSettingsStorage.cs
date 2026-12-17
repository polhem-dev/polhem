using Polhem.Core;
using Polhem.Core.Serialization;
using Polhem.Definition.Settings;

namespace Polhem.Definition.Storage
{
    /// <summary>
    /// <see cref="ISettingsStorage"/> over <c>SystemSettings.xml</c> and <c>DatabaseSettings.xml</c> in the
    /// definition folder.
    /// </summary>
    public sealed class FileSettingsStorage : ISettingsStorage
    {
        private readonly PathOptions _paths;

        /// <summary>
        /// Initializes a new <see cref="FileSettingsStorage"/>.
        /// </summary>
        /// <param name="paths">Locates the definition folder.</param>
        public FileSettingsStorage(PathOptions paths)
        {
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        }

        /// <inheritdoc/>
        /// <remarks>
        /// The file is read through <see cref="SystemSettingsLoader"/>, which refuses a leftover master key source as
        /// it does at startup.
        /// </remarks>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        public SystemSettings GetSystemSettings()
        {
            string filePath = _paths.GetSystemSettingsFilePath();
            FileUtilities.EnsureFileExists(filePath);
            return SystemSettingsLoader.Load(filePath);
        }

        /// <inheritdoc/>
        public void SaveSystemSettings(SystemSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            XmlCodec.SerializeToFile(settings, _paths.GetSystemSettingsFilePath());
        }

        /// <inheritdoc/>
        /// <exception cref="FileNotFoundException">The file does not exist.</exception>
        public DatabaseSettings GetDatabaseSettings()
        {
            string filePath = _paths.GetDatabaseSettingsFilePath();
            FileUtilities.EnsureFileExists(filePath);
            return XmlCodec.DeserializeFromFile<DatabaseSettings>(filePath)
                ?? throw new InvalidOperationException($"{Path.GetFileName(filePath)} does not hold DatabaseSettings.");
        }

        /// <inheritdoc/>
        public void SaveDatabaseSettings(DatabaseSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            XmlCodec.SerializeToFile(settings, _paths.GetDatabaseSettingsFilePath());
        }

        /// <inheritdoc/>
        public DefineChangeSource GetChangeSource(DefineType defineType) => defineType switch
        {
            DefineType.SystemSettings => new DefineChangeSource { FilePaths = [_paths.GetSystemSettingsFilePath()] },
            DefineType.DatabaseSettings => new DefineChangeSource { FilePaths = [_paths.GetDatabaseSettingsFilePath()] },
            _ => DefineChangeSource.None,
        };
    }
}
