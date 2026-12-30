using Polhem.Definition;
using Polhem.Definition.Storage;
using Polhem.Hosting.CommonDatabase;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// The definitions <see cref="DefinitionImporter"/> imports: those of a folder, with the framework's defaults for
    /// any the folder lacks.
    /// </summary>
    /// <remarks>
    /// The defaults are written to a temporary folder of their own, so the folder being imported is never changed.
    /// </remarks>
    internal sealed class DefinitionSource : IDisposable
    {
        private const string TableSchemaSuffix = ".TableSchema.xml";
        private const string FormSchemaSuffix = ".FormSchema.xml";
        private const string FormLayoutSuffix = ".FormLayout.xml";
        private const string LanguageSuffix = ".Language.xml";

        private readonly PathOptions _paths;
        private readonly PathOptions? _defaultPaths;
        private readonly bool _includeSettings;

        public DefinitionSource(string definePath, DefinitionSourceScope scope, MaterializeOptions? defaultsOptions)
        {
            _paths = new PathOptions { DefinePath = Path.GetFullPath(definePath) };
            _includeSettings = scope.IncludeSettings;
            if (!scope.IncludeDefaults) return;
            _defaultPaths = new PathOptions
            {
                DefinePath = Path.Combine(Path.GetTempPath(), $"polhem-import-defaults-{Guid.NewGuid():N}"),
            };
            // A fresh folder: overwriting changes nothing there, and the filter is the caller's.
            Defaults.MaterializeTo(_defaultPaths.DefinePath, defaultsOptions);
        }

        public void Dispose()
        {
            if (_defaultPaths is null || !Directory.Exists(_defaultPaths.DefinePath)) return;
            try
            {
                Directory.Delete(_defaultPaths.DefinePath, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A copy of the embedded defaults left in the temporary folder holds nothing of the deployment's, and
                // failing here would hide the outcome of the import.
                System.Diagnostics.Trace.TraceWarning(
                    $"The temporary copy of the default definitions at {_defaultPaths.DefinePath} was not removed: {ex.Message}");
            }
        }

        /// <summary>
        /// Reads every definition, with the settings at the end.
        /// </summary>
        /// <exception cref="FileNotFoundException">A settings file is not in the folder.</exception>
        /// <exception cref="InvalidOperationException">A settings file holds a value the hosts refuse.</exception>
        public List<DefinitionItem> ReadAll()
        {
            // The settings are read first, so a value the hosts refuse stops the import before anything is written,
            // and are written last (see DefinitionImporter).
            var settings = _includeSettings ? ReadSettings() : [];
            var items = new List<DefinitionItem>();
            AddSingletons(items);
            AddTableSchemas(items);
            AddFormSchemas(items);
            AddFormLayouts(items);
            AddLanguages(items);
            items.AddRange(settings);
            return items;
        }

        private List<DefinitionItem> ReadSettings()
        {
            var settingsStorage = new FileSettingsStorage(_paths);
            var systemSettings = settingsStorage.GetSystemSettings();
            CommonDatabaseSettingsStorage.RejectHostOnlyValues(systemSettings, "SystemSettings.xml to import");
            var databaseSettings = settingsStorage.GetDatabaseSettings();
            CommonDatabaseSettingsStorage.RejectCommonItem(databaseSettings, "DatabaseSettings.xml to import");

            return
            [
                new(DefineType.SystemSettings, string.Empty, systemSettings,
                    s => s.GetSystemSettings(), s => s.SaveSystemSettings(systemSettings)),
                new(DefineType.DatabaseSettings, string.Empty, databaseSettings,
                    s => s.GetDatabaseSettings(), s => s.SaveDatabaseSettings(databaseSettings)),
            ];
        }

        private void AddSingletons(List<DefinitionItem> items)
        {
            AddSingleton(items, DefineType.DbCategorySettings, p => p.GetDbCategorySettingsFilePath(),
                f => f.GetDbCategorySettings(), s => s.GetDbCategorySettings(), (s, v) => s.SaveDbCategorySettings(v));
            AddSingleton(items, DefineType.CurrencySettings, p => p.GetCurrencySettingsFilePath(),
                f => f.GetCurrencySettings(), s => s.GetCurrencySettings(), (s, v) => s.SaveCurrencySettings(v));
            AddSingleton(items, DefineType.UnitSettings, p => p.GetUnitSettingsFilePath(),
                f => f.GetUnitSettings(), s => s.GetUnitSettings(), (s, v) => s.SaveUnitSettings(v));
            AddSingleton(items, DefineType.ProgramSettings, p => p.GetProgramSettingsFilePath(),
                f => f.GetProgramSettings(), s => s.GetProgramSettings(), (s, v) => s.SaveProgramSettings(v));
            AddSingleton(items, DefineType.MenuSettings, p => p.GetMenuSettingsFilePath(),
                f => f.GetMenuSettings(), s => s.GetMenuSettings(), (s, v) => s.SaveMenuSettings(v));
            AddSingleton(items, DefineType.PluginSettings, p => p.GetPluginSettingsFilePath(),
                f => f.GetPluginSettings(), s => s.GetPluginSettings(), (s, v) => s.SavePluginSettings(v));
            AddSingleton(items, DefineType.PermissionModels, p => p.GetPermissionModelsFilePath(),
                f => f.GetPermissionModels(), s => s.GetPermissionModels(), (s, v) => s.SavePermissionModels(v));
        }

        private void AddSingleton<T>(List<DefinitionItem> items, DefineType defineType, Func<PathOptions, string> filePath,
            Func<FileDefineStorage, T?> load, Func<Polhem.Db.Storage.DbDefineStorage, T?> read,
            Action<Polhem.Db.Storage.DbDefineStorage, T> write) where T : class
        {
            if (Locate(filePath) is not { } paths) return;
            if (load(new FileDefineStorage(paths)) is not { } value) return;
            items.Add(new DefinitionItem(defineType, string.Empty, value, s => read(s), s => write(s, value)));
        }

        private void AddTableSchemas(List<DefinitionItem> items)
        {
            foreach (var (relative, paths) in Files("TableSchema", TableSchemaSuffix, nested: true))
            {
                string categoryId = relative[0];
                string tableName = relative[1];
                if (new FileDefineStorage(paths).GetTableSchema(categoryId, tableName) is not { } schema) continue;
                schema.TableName = KeyOf(schema.TableName, tableName, paths, "TableName");
                items.Add(new DefinitionItem(DefineType.TableSchema, $"{categoryId}.{schema.TableName}", schema,
                    s => s.GetTableSchema(categoryId, schema.TableName), s => s.SaveTableSchema(categoryId, schema)));
            }
        }

        private void AddFormSchemas(List<DefinitionItem> items)
        {
            foreach (var (relative, paths) in Files("FormSchema", FormSchemaSuffix, nested: false))
            {
                string progId = relative[0];
                if (new FileDefineStorage(paths).GetFormSchema(progId) is not { } schema) continue;
                schema.ProgId = KeyOf(schema.ProgId, progId, paths, "ProgId");
                items.Add(new DefinitionItem(DefineType.FormSchema, schema.ProgId, schema,
                    s => s.GetFormSchema(schema.ProgId), s => s.SaveFormSchema(schema)));
            }
        }

        private void AddFormLayouts(List<DefinitionItem> items)
        {
            foreach (var (relative, paths) in Files("FormLayout", FormLayoutSuffix, nested: false))
            {
                string layoutId = relative[0];
                if (new FileDefineStorage(paths).GetFormLayout(layoutId) is not { } layout) continue;
                layout.LayoutId = KeyOf(layout.LayoutId, layoutId, paths, "LayoutId");
                items.Add(new DefinitionItem(DefineType.FormLayout, layout.LayoutId, layout,
                    s => s.GetFormLayout(layout.LayoutId), s => s.SaveFormLayout(layout)));
            }
        }

        private void AddLanguages(List<DefinitionItem> items)
        {
            foreach (var (relative, paths) in Files("Language", LanguageSuffix, nested: true))
            {
                string lang = relative[0];
                string ns = relative[1];
                if (new FileDefineStorage(paths).GetLanguage(lang, ns) is not { } resource) continue;
                resource.Lang = KeyOf(resource.Lang, lang, paths, "Lang");
                resource.Namespace = KeyOf(resource.Namespace, ns, paths, "Namespace");
                items.Add(new DefinitionItem(DefineType.Language, $"{resource.Lang}.{resource.Namespace}", resource,
                    s => s.GetLanguage(resource.Lang, resource.Namespace), s => s.SaveLanguage(resource)));
            }
        }

        /// <summary>
        /// Returns the key a host reading the folder finds a definition under, its file name, and refuses a definition
        /// whose own value says otherwise: stored under either, one of the two lookups would miss it.
        /// </summary>
        private static string KeyOf(string? declared, string fromFileName, PathOptions paths, string property)
        {
            if (string.IsNullOrEmpty(declared) || string.Equals(declared, fromFileName, StringComparison.Ordinal))
                return fromFileName;
            throw new InvalidOperationException(
                $"The definition file named '{fromFileName}' in {paths.DefinePath} sets {property} to '{declared}'. "
                + "Name the file after its value, or correct the value, before importing it.");
        }

        /// <summary>
        /// Returns the folder that holds the file: the imported one, or else the defaults.
        /// </summary>
        private PathOptions? Locate(Func<PathOptions, string> filePath)
        {
            if (File.Exists(filePath(_paths))) return _paths;
            if (_defaultPaths is not null && File.Exists(filePath(_defaultPaths))) return _defaultPaths;
            return null;
        }

        /// <summary>
        /// Lists the definition files under <paramref name="folder"/>, one per name: the imported folder's, and the
        /// defaults' for a name the imported folder lacks. Each name is returned as its path segments, the file's
        /// stem last; <paramref name="nested"/> files sit one subfolder down.
        /// </summary>
        private IEnumerable<(string[] Relative, PathOptions Paths)> Files(string folder, string suffix, bool nested)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var paths in new[] { _paths, _defaultPaths })
            {
                if (paths is null) continue;
                var root = Path.Combine(paths.DefinePath, folder);
                if (!Directory.Exists(root)) continue;
                var files = Directory.EnumerateFiles(root, "*" + suffix, nested ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);
                foreach (var file in files.Order(StringComparer.Ordinal))
                {
                    if (RelativeSegments(root, file, suffix, nested) is { } relative && seen.Add(string.Join('/', relative)))
                        yield return (relative, paths);
                }
            }
        }

        // The path segments that name a file under `root`; null for a nested file that is not exactly one subfolder down.
        private static string[]? RelativeSegments(string root, string file, string suffix, bool nested)
        {
            var name = Path.GetFileName(file)[..^suffix.Length];
            if (!nested) return [name];
            var parent = Path.GetRelativePath(root, Path.GetDirectoryName(file)!);
            return parent.Contains(Path.DirectorySeparatorChar) || parent == "." ? null : [parent, name];
        }
    }
}
