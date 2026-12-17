using System.ComponentModel;
using System.Data.Common;
using Polhem.Db.CacheNotify;
using Polhem.Db.Manager;
using Polhem.Db.Storage;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.Tests.Shared;

namespace Polhem.Db.UnitTests
{
    /// <summary>
    /// Pins <see cref="DbDefineStorage.GetChangeSource"/> to the cache-notify key each save actually touches, for every
    /// <see cref="DefineType"/>, so a type the storage saves but does not report cannot slip through.
    /// </summary>
    public class DbDefineStorageChangeSourceTests : IClassFixture<SharedDbFixture>
    {
        private readonly SharedDbFixture _fx;

        public DbDefineStorageChangeSourceTests(SharedDbFixture fx) { _fx = fx; }

        /// <summary>The types this storage never saves, each with the reason.</summary>
        private static readonly Dictionary<DefineType, string> s_notSavedHere = [];

        private sealed record SaveCase(Action<DbDefineStorage> Save, string[] Keys);

        private static Dictionary<DefineType, SaveCase> SaveCases()
        {
            string suffix = Guid.NewGuid().ToString("N");
            string progId = "CS_" + suffix;
            string layoutId = "CSL_" + suffix;
            string tableName = "cs_" + suffix;
            string lang = "cs-" + suffix[..8];

            return new Dictionary<DefineType, SaveCase>
            {
                [DefineType.SystemSettings] = new(s => s.SaveSystemSettings(new SystemSettings()), []),
                [DefineType.DatabaseSettings] = new(s => s.SaveDatabaseSettings(new DatabaseSettings()), []),
                [DefineType.DbCategorySettings] = new(s => s.SaveDbCategorySettings(new DbCategorySettings()), []),
                [DefineType.ProgramSettings] = new(s => s.SaveProgramSettings(new ProgramSettings()), []),
                [DefineType.CurrencySettings] = new(s => s.SaveCurrencySettings([]), []),
                [DefineType.UnitSettings] = new(s => s.SaveUnitSettings([]), []),
                [DefineType.MenuSettings] = new(s => s.SaveMenuSettings(new MenuSettings()), []),
                [DefineType.PluginSettings] = new(s => s.SavePluginSettings(new PluginSettings()), []),
                [DefineType.PermissionModels] = new(s => s.SavePermissionModels(new PermissionModels()), []),
                [DefineType.TableSchema] = new(
                    s => s.SaveTableSchema("common", new TableSchema { TableName = tableName }), ["common", tableName]),
                [DefineType.FormSchema] = new(s => s.SaveFormSchema(new FormSchema(progId, "Change Source")), [progId]),
                [DefineType.FormLayout] = new(s => s.SaveFormLayout(new FormLayout { LayoutId = layoutId }), [layoutId]),
                [DefineType.Language] = new(
                    s => s.SaveLanguage(new LanguageResource { Lang = lang, Namespace = "common" }), [lang, "common"]),
            };
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("For every DefineType the storage saves, GetChangeSource reports the notify key that save touches")]
        public void GetChangeSource_EverySavedType_MatchesTouchedKey()
        {
            var cases = SaveCases();
            var notify = new RecordingCacheNotify();
            var storage = new DbDefineStorage(_fx.GetRequiredService<IDbConnectionManager>(), notify,
                TestDbConventions.GetDatabaseId(DatabaseType.SQLite));

            int checkedTypes = 0;
            foreach (var defineType in Enum.GetValues<DefineType>())
            {
                if (s_notSavedHere.ContainsKey(defineType))
                {
                    Assert.False(cases.ContainsKey(defineType), $"{defineType} is both excluded and covered.");
                    continue;
                }

                Assert.True(cases.TryGetValue(defineType, out var saveCase),
                    $"{defineType} has no save case: add one, or list it as not saved here with the reason.");

                notify.Keys.Clear();
                saveCase.Save(storage);

                string touched = Assert.Single(notify.Keys);
                Assert.Equal(touched, storage.GetChangeSource(defineType, saveCase.Keys).NotifyKey);
                checkedTypes++;
            }

            Assert.Equal(cases.Count, checkedTypes);
        }

        /// <summary>Records the touched keys instead of writing the notify table.</summary>
        private sealed class RecordingCacheNotify : ICacheNotifyService
        {
            public List<string> Keys { get; } = [];

            public void Touch(string cacheKey, DbTransaction transaction, DatabaseType databaseType)
                => Keys.Add(cacheKey);

            public Task TouchAsync(string cacheKey, DbTransaction transaction, DatabaseType databaseType,
                CancellationToken cancellationToken = default)
            {
                Keys.Add(cacheKey);
                return Task.CompletedTask;
            }
        }
    }
}
