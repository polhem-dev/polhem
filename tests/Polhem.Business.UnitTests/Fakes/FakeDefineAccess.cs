using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Definition.Language;
using Polhem.Definition.Layouts;
using Polhem.Definition.Settings;
using Polhem.Definition.Storage;

namespace Polhem.Business.UnitTests.Fakes
{
    /// <summary>
    /// A test <see cref="IDefineAccess"/>. <see cref="GetDatabaseSettings"/> returns a default
    /// <see cref="DatabaseSettings"/> instance, and every other method throws <see cref="NotImplementedException"/>.
    /// </summary>
    internal sealed class FakeDefineAccess : IDefineAccess
    {
        public DatabaseSettings Settings { get; } = new DatabaseSettings();

        /// <summary>Optional permission-model registry returned by <see cref="IDefineAccess.GetPermissionModels"/>.</summary>
        public PermissionModels? PermissionModels { get; set; }

        public DatabaseSettings GetDatabaseSettings() => Settings;

        public object GetDefine(DefineType defineType, string[]? keys = null) =>
            defineType == DefineType.PermissionModels && PermissionModels != null
                ? PermissionModels
                : throw new NotImplementedException();
        public void SaveDefine(DefineType defineType, object defineObject, string[]? keys = null) => throw new NotImplementedException();
        public SystemSettings GetSystemSettings() => throw new NotImplementedException();
        public void SaveSystemSettings(SystemSettings settings) => throw new NotImplementedException();
        public void SaveDatabaseSettings(DatabaseSettings settings) => throw new NotImplementedException();
        /// <summary>The type registry returned by <see cref="GetProgramSettings"/>; empty by default.</summary>
        public ProgramSettings ProgramSettings { get; set; } = new ProgramSettings();

        public ProgramSettings GetProgramSettings() => ProgramSettings;
        public void SaveProgramSettings(ProgramSettings settings) => throw new NotImplementedException();
        /// <summary>The registered tables returned by <see cref="GetDbCategorySettings"/>.</summary>
        public DbCategorySettings? DbCategorySettings { get; set; }

        public DbCategorySettings GetDbCategorySettings() => DbCategorySettings ?? throw new NotImplementedException();
        public void SaveDbCategorySettings(DbCategorySettings settings) => throw new NotImplementedException();
        public CurrencySettings GetCurrencySettings() => throw new NotImplementedException();
        public void SaveCurrencySettings(CurrencySettings settings) => throw new NotImplementedException();
        public TableSchema GetTableSchema(string categoryId, string tableName) => throw new NotImplementedException();
        public void SaveTableSchema(string categoryId, TableSchema tableSchema) => throw new NotImplementedException();
        public FormSchema GetFormSchema(string progId) => throw new NotImplementedException();
        public void SaveFormSchema(FormSchema formSchema) => throw new NotImplementedException();
        public FormLayout GetFormLayout(string layoutId) => throw new NotImplementedException();
        public void SaveFormLayout(FormLayout formLayout) => throw new NotImplementedException();
        public LanguageResource GetLanguage(string lang, string ns) => throw new NotImplementedException();
        public void SaveLanguage(LanguageResource resource) => throw new NotImplementedException();
    }
}
