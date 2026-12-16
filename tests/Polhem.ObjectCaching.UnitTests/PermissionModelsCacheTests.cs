using System.ComponentModel;
using System.Reflection;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;
using Polhem.ObjectCaching.Define;

namespace Polhem.ObjectCaching.UnitTests
{
    /// <summary>
    /// <see cref="PermissionModelsCache"/> and the permission-model paths of <see cref="CacheDefineAccess"/> read and
    /// write through the configured <see cref="IDefineStorage"/>, not through <c>PermissionModels.xml</c> directly.
    /// </summary>
    public class PermissionModelsCacheTests
    {
        private const string NotifyKey = "PermissionModels:*";

        /// <summary>An in-memory storage that holds only the permission models and reports a notify key for them.</summary>
        private sealed class InMemoryPermissionStorage : IDefineStorage
        {
            public PermissionModels? Models { get; set; }
            public int SaveCount { get; private set; }

            public PermissionModels? GetPermissionModels() => Models;
            public void SavePermissionModels(PermissionModels models) { Models = models; SaveCount++; }

            public DefineChangeSource GetChangeSource(DefineType defineType, params string[] keys)
                => defineType == DefineType.PermissionModels
                    ? new DefineChangeSource { NotifyKey = NotifyKey }
                    : DefineChangeSource.None;

            public DbCategorySettings? GetDbCategorySettings() => throw new NotImplementedException();
            public void SaveDbCategorySettings(DbCategorySettings settings) => throw new NotImplementedException();
            public CurrencySettings? GetCurrencySettings() => throw new NotImplementedException();
            public void SaveCurrencySettings(CurrencySettings settings) => throw new NotImplementedException();
            public UnitSettings? GetUnitSettings() => throw new NotImplementedException();
            public void SaveUnitSettings(UnitSettings settings) => throw new NotImplementedException();
            public ProgramSettings? GetProgramSettings() => throw new NotImplementedException();
            public void SaveProgramSettings(ProgramSettings settings) => throw new NotImplementedException();
            public MenuSettings? GetMenuSettings() => throw new NotImplementedException();
            public void SaveMenuSettings(MenuSettings settings) => throw new NotImplementedException();
            public PluginSettings? GetPluginSettings() => throw new NotImplementedException();
            public void SavePluginSettings(PluginSettings settings) => throw new NotImplementedException();
            public TableSchema? GetTableSchema(string categoryId, string tableName) => throw new NotImplementedException();
            public void SaveTableSchema(string categoryId, TableSchema tableSchema) => throw new NotImplementedException();
            public FormSchema? GetFormSchema(string progId) => throw new NotImplementedException();
            public void SaveFormSchema(FormSchema formSchema) => throw new NotImplementedException();
            public FormLayout? GetFormLayout(string layoutId) => throw new NotImplementedException();
            public void SaveFormLayout(FormLayout formLayout) => throw new NotImplementedException();
            public LanguageResource? GetLanguage(string lang, string ns) => throw new NotImplementedException();
            public void SaveLanguage(LanguageResource resource) => throw new NotImplementedException();
        }

        private static PermissionModels Sample(string modelId, ScopeStrategy readScope)
        {
            var models = new PermissionModels();
            models.Models!.Add(modelId, modelId).Rules!.Add(PermissionActions.Read, readScope);
            return models;
        }

        /// <summary>
        /// Calls the cache's policy override, which is <c>protected</c> on a sealed type, through the base declaration.
        /// </summary>
        private static CacheItemPolicy GetCachePolicy(PermissionModelsCache cache)
        {
            var method = typeof(ObjectCache<PermissionModels>).GetMethod(
                "GetPolicy", BindingFlags.Instance | BindingFlags.NonPublic, Type.EmptyTypes);
            Assert.NotNull(method);
            return Assert.IsType<CacheItemPolicy>(method.Invoke(cache, []));
        }

        [Fact]
        [DisplayName("The constructor rejects a null storage")]
        public void Constructor_NullStorage_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new PermissionModelsCache(null!));
        }

        [Fact]
        [DisplayName("GetPolicy takes the notify key from the storage's change source and watches no file")]
        public void GetPolicy_StorageReportsNotifyKey_UsesNotifyKey()
        {
            var policy = GetCachePolicy(new PermissionModelsCache(new InMemoryPermissionStorage()));

            Assert.Equal(NotifyKey, policy.ChangeNotifyKey);
            Assert.Null(policy.ChangeMonitorFilePaths);
        }

        [Fact]
        [DisplayName("GetPolicy watches the PermissionModels file the file storage reports")]
        public void GetPolicy_FileDefineStorage_WatchesPermissionModelsFile()
        {
            var paths = new PathOptions();

            var policy = GetCachePolicy(new PermissionModelsCache(new FileDefineStorage(paths)));

            Assert.Equal(paths.GetPermissionModelsFilePath(), Assert.Single(policy.ChangeMonitorFilePaths!));
        }

        [Fact]
        [DisplayName("SavePermissionModels writes through the storage and the next read returns the saved models")]
        public void SavePermissionModels_NonFileStorage_RoundTripsThroughStorage()
        {
            var storage = new InMemoryPermissionStorage { Models = Sample("Before", ScopeStrategy.All) };
            var options = new PathOptions { DefinePath = Path.Combine(Path.GetTempPath(), $"polhem-nofile-{Guid.NewGuid():N}") };
            var access = new CacheDefineAccess(storage, options,
                new CacheContainerService(storage, options, Guid.NewGuid().ToString("N")), []);
            Assert.NotNull(access.GetPermissionModels().Models!.GetOrDefault("Before"));

            access.SavePermissionModels(Sample("After", ScopeStrategy.Own));

            Assert.Equal(1, storage.SaveCount);
            Assert.NotNull(access.GetPermissionModels().Models!.GetOrDefault("After"));
            Assert.False(File.Exists(options.GetPermissionModelsFilePath()));
        }

        [Fact]
        [DisplayName("Get rejects an invalid registry returned by the storage")]
        public void Get_StorageReturnsInvalidRegistry_Throws()
        {
            var models = new PermissionModels();
            models.Models!.Add("Bad", "Bad").Rules!.Add(PermissionActions.Export, ScopeStrategy.Own);
            var cache = new PermissionModelsCache(new InMemoryPermissionStorage { Models = models }, Guid.NewGuid().ToString("N"));

            Assert.Throws<InvalidOperationException>(() => cache.Get());
        }
    }
}
