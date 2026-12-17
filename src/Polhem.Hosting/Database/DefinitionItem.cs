using Polhem.Db.Storage;
using Polhem.Definition;

namespace Polhem.Hosting.Database
{
    /// <summary>
    /// One definition <see cref="DefinitionImporter"/> reads from a folder, with how to read and write its stored row.
    /// </summary>
    internal sealed class DefinitionItem
    {
        private readonly Func<DbDefineStorage, object?> _read;
        private readonly Action<DbDefineStorage> _write;

        public DefinitionItem(
            DefineType defineType, string key, object value, Func<DbDefineStorage, object?> read, Action<DbDefineStorage> write)
        {
            DefineType = defineType;
            Key = key;
            Value = value;
            _read = read;
            _write = write;
        }

        public DefineType DefineType { get; }

        public string Key { get; }

        public object Value { get; }

        public object? Read(DbDefineStorage storage) => _read(storage);

        public void Write(DbDefineStorage storage) => _write(storage);
    }
}
