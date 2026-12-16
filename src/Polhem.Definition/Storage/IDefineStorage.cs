using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
namespace Polhem.Definition.Storage
{
    /// <summary>
    /// Interface for a define data storage provider.
    /// </summary>
    public interface IDefineStorage
    {
        /// <summary>
        /// Gets the database category settings.
        /// </summary>
        DbCategorySettings? GetDbCategorySettings();

        /// <summary>
        /// Saves the database category settings.
        /// </summary>
        /// <param name="settings">The database category settings.</param>
        void SaveDbCategorySettings(DbCategorySettings settings);

        /// <summary>
        /// Gets the system-level currency master.
        /// </summary>
        CurrencySettings? GetCurrencySettings();

        /// <summary>
        /// Saves the system-level currency master.
        /// </summary>
        /// <param name="settings">The currency master.</param>
        void SaveCurrencySettings(CurrencySettings settings);

        /// <summary>
        /// Gets the system-level unit-of-measure master.
        /// </summary>
        UnitSettings? GetUnitSettings();

        /// <summary>
        /// Saves the system-level unit-of-measure master.
        /// </summary>
        /// <param name="settings">The unit master.</param>
        void SaveUnitSettings(UnitSettings settings);

        /// <summary>
        /// Gets the program settings.
        /// </summary>
        ProgramSettings? GetProgramSettings();

        /// <summary>
        /// Saves the program settings.
        /// </summary>
        /// <param name="settings">The program settings.</param>
        void SaveProgramSettings(ProgramSettings settings);

        /// <summary>
        /// Gets the menu definition.
        /// </summary>
        MenuSettings? GetMenuSettings();

        /// <summary>
        /// Saves the menu definition.
        /// </summary>
        /// <param name="settings">The menu definition.</param>
        void SaveMenuSettings(MenuSettings settings);

        /// <summary>
        /// Gets the business plugin bindings; <c>null</c> when the deployment defines none.
        /// </summary>
        PluginSettings? GetPluginSettings();

        /// <summary>
        /// Saves the business plugin bindings.
        /// </summary>
        /// <param name="settings">The plugin bindings.</param>
        void SavePluginSettings(PluginSettings settings);

        /// <summary>
        /// Gets the permission model registry.
        /// </summary>
        /// <remarks>
        /// Required, like <see cref="GetProgramSettings"/>: every permission check resolves its scope
        /// through the registry, so a deployment without one is misconfigured. An implementation throws
        /// <see cref="DefinitionNotFoundException"/> when it holds none.
        /// </remarks>
        PermissionModels? GetPermissionModels();

        /// <summary>
        /// Saves the permission model registry.
        /// </summary>
        /// <param name="models">The permission model registry.</param>
        void SavePermissionModels(PermissionModels models);

        /// <summary>
        /// Gets the table schema for the specified category and table.
        /// </summary>
        /// <param name="categoryId">The database category id.</param>
        /// <param name="tableName">The table name.</param>
        TableSchema? GetTableSchema(string categoryId, string tableName);

        /// <summary>
        /// Saves the table schema for the specified category.
        /// </summary>
        /// <param name="categoryId">The database category id.</param>
        /// <param name="tableSchema">The table schema.</param>
        void SaveTableSchema(string categoryId, TableSchema tableSchema);

        /// <summary>
        /// Gets the form schema for the specified program.
        /// </summary>
        /// <param name="progId">The program ID.</param>
        FormSchema? GetFormSchema(string progId);

        /// <summary>
        /// Lists the program ids of the base-layer form schemas the storage holds.
        /// </summary>
        /// <remarks>
        /// For startup diagnostics that must see every form a caller can reach, including the ones
        /// <see cref="Settings.ProgramSettings"/> does not list. The default implementation returns an
        /// empty list, for a storage that cannot enumerate what it holds; such a caller then sees only
        /// the forms the registry names.
        /// </remarks>
        IReadOnlyList<string> GetFormSchemaIds() => [];

        /// <summary>
        /// Saves the form schema.
        /// </summary>
        /// <param name="formSchema">The form schema.</param>
        void SaveFormSchema(FormSchema formSchema);

        /// <summary>
        /// Gets the form layout for the specified layout ID.
        /// </summary>
        /// <param name="layoutId">The form layout ID.</param>
        FormLayout? GetFormLayout(string layoutId);

        /// <summary>
        /// Saves the form layout.
        /// </summary>
        /// <param name="formLayout">The form layout.</param>
        void SaveFormLayout(FormLayout formLayout);

        /// <summary>
        /// Gets the language resource for the specified language and namespace.
        /// </summary>
        /// <param name="lang">The BCP-47 language code.</param>
        /// <param name="ns">The resource namespace.</param>
        LanguageResource? GetLanguage(string lang, string ns);

        /// <summary>
        /// Saves the language resource.
        /// </summary>
        /// <param name="resource">The language resource.</param>
        void SaveLanguage(LanguageResource resource);

        /// <summary>
        /// Returns the signal by which a consumer can tell that the specified define has changed.
        /// </summary>
        /// <remarks>
        /// Each implementation reports whatever its own backing provides — a file-backed storage
        /// reports the files to watch, a database-backed storage reports its cache-notify key. This
        /// lets a consumer (typically a cache) react to changes without knowing which storage
        /// implementation it is talking to. The default reports no signal, so an implementation that
        /// offers none needs no code.
        /// </remarks>
        /// <param name="defineType">The define type in question.</param>
        /// <param name="keys">
        /// The define keys, in the same order the matching getter takes them (for example
        /// <c>progId</c> for a form schema, or <c>categoryId</c> then <c>tableName</c> for a table schema).
        /// </param>
        DefineChangeSource GetChangeSource(DefineType defineType, params string[] keys)
            => DefineChangeSource.None;
    }
}
