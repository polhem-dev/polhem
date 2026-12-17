using System.ComponentModel;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.Definition.UnitTests.Storage
{
    /// <summary>
    /// Tests for <see cref="FileSettingsStorage"/>. Each test works in its own temp directory.
    /// </summary>
    public sealed class FileSettingsStorageTests : IDisposable
    {
        private readonly string _root;
        private readonly PathOptions _paths;

        public FileSettingsStorageTests()
        {
            _root = Path.Combine(Path.GetTempPath(), $"polhem-settings-storage-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);
            _paths = new PathOptions { DefinePath = _root };
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { /* best effort */ }
        }

        [Fact]
        [DisplayName("FileSettingsStorage round-trips both settings through the files of the definition folder")]
        public void SaveThenGet_RoundTripsBothSettings()
        {
            var storage = new FileSettingsStorage(_paths);
            var system = new SystemSettings();
            system.CommonConfiguration.DefaultLanguage = "en-US";
            var database = new DatabaseSettings();
            database.Items!.Add(new DatabaseItem { Id = "common", ConnectionString = "Data Source=common.db" });

            storage.SaveSystemSettings(system);
            storage.SaveDatabaseSettings(database);

            Assert.True(File.Exists(_paths.GetSystemSettingsFilePath()));
            Assert.Equal("en-US", storage.GetSystemSettings().CommonConfiguration.DefaultLanguage);
            Assert.Equal("Data Source=common.db", storage.GetDatabaseSettings().Items!["common"].ConnectionString);
        }

        [Fact]
        [DisplayName("FileSettingsStorage reports a missing file as FileNotFoundException")]
        public void Get_MissingFiles_ThrowFileNotFound()
        {
            var storage = new FileSettingsStorage(_paths);

            Assert.ThrowsAny<FileNotFoundException>(storage.GetSystemSettings);
            Assert.ThrowsAny<FileNotFoundException>(storage.GetDatabaseSettings);
        }

        [Fact]
        [DisplayName("FileSettingsStorage asks the caches to watch each settings file, and nothing for other types")]
        public void GetChangeSource_WatchesTheSettingsFiles()
        {
            var storage = new FileSettingsStorage(_paths);

            Assert.Equal([_paths.GetSystemSettingsFilePath()], storage.GetChangeSource(DefineType.SystemSettings).FilePaths!);
            Assert.Equal([_paths.GetDatabaseSettingsFilePath()], storage.GetChangeSource(DefineType.DatabaseSettings).FilePaths!);
            Assert.Null(storage.GetChangeSource(DefineType.SystemSettings).NotifyKey);
            Assert.Equal(DefineChangeSource.None, storage.GetChangeSource(DefineType.FormSchema));
        }
    }
}
