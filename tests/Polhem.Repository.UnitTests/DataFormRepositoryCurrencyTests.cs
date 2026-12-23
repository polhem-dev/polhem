using System.ComponentModel;
using System.Globalization;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// <c>DataFormRepository.Save</c> writes a <see cref="FieldDbType.Currency"/> value with every digit its
    /// <c>(19,4)</c> column holds.
    /// </summary>
    public class DataFormRepositoryCurrencyTests : IClassFixture<SharedDbFixture>
    {
        private const string AmountColumn = "amount";

        private readonly SharedDbFixture _fx;

        public DataFormRepositoryCurrencyTests(SharedDbFixture fx) { _fx = fx; }

        // The last value is the largest a (19,4) column holds, which is more than a `money` value can carry. SQLite
        // stores a decimal as a floating-point number, so its last value stops at 15 significant digits.
        [DbTheory(DatabaseType.SQLServer)]
        [InlineData("1234.5678")]
        [InlineData("-0.0001")]
        [InlineData("999999999999999.9999")]
        [DisplayName("SQL Server: a currency value reads back unchanged after an insert and an update")]
        public void Save_SqlServerCurrency_ReadsBackUnchanged(string value) => RunRoundTrip(DatabaseType.SQLServer, value);

        [DbTheory(DatabaseType.PostgreSQL)]
        [InlineData("1234.5678")]
        [InlineData("-0.0001")]
        [InlineData("999999999999999.9999")]
        [DisplayName("PostgreSQL: a currency value reads back unchanged after an insert and an update")]
        public void Save_PostgreSqlCurrency_ReadsBackUnchanged(string value) => RunRoundTrip(DatabaseType.PostgreSQL, value);

        [DbTheory(DatabaseType.MySQL)]
        [InlineData("1234.5678")]
        [InlineData("-0.0001")]
        [InlineData("999999999999999.9999")]
        [DisplayName("MySQL: a currency value reads back unchanged after an insert and an update")]
        public void Save_MySqlCurrency_ReadsBackUnchanged(string value) => RunRoundTrip(DatabaseType.MySQL, value);

        [DbTheory(DatabaseType.Oracle)]
        [InlineData("1234.5678")]
        [InlineData("-0.0001")]
        [InlineData("999999999999999.9999")]
        [DisplayName("Oracle: a currency value reads back unchanged after an insert and an update")]
        public void Save_OracleCurrency_ReadsBackUnchanged(string value) => RunRoundTrip(DatabaseType.Oracle, value);

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("1234.5678")]
        [InlineData("-0.0001")]
        [InlineData("99999999999.9999")]
        [DisplayName("SQLite: a currency value reads back unchanged after an insert and an update")]
        public void Save_SqliteCurrency_ReadsBackUnchanged(string value) => RunRoundTrip(DatabaseType.SQLite, value);

        private void RunRoundTrip(DatabaseType databaseType, string text)
        {
            decimal value = decimal.Parse(text, CultureInfo.InvariantCulture);
            string progId = TransientForm.NewTableName("tb_cur_");
            var schema = new FormSchema(progId, "Currency") { CategoryId = TransientForm.CategoryId };
            var fields = schema.Tables!.Add(progId, "Currency").Fields!;
            fields.Add(SysFields.No, "No", FieldDbType.AutoIncrement);
            fields.Add(SysFields.RowId, "Row ID", FieldDbType.Guid);
            fields.Add(AmountColumn, "Amount", FieldDbType.Currency);

            var form = new TransientForm(_fx, databaseType, schema);
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                var added = form.Repository.GetNewData();
                var row = added.Tables[progId]!.Rows[0];
                row[SysFields.RowId] = rowId;
                row[AmountColumn] = value;
                form.Repository.Save(added);
                Assert.Equal(value, ReadAmount(form, rowId));

                var edited = form.Repository.GetData(rowId)!;
                edited.Tables[progId]!.Rows[0][AmountColumn] = 1m;
                form.Repository.Save(edited);
                Assert.Equal(1m, ReadAmount(form, rowId));

                edited = form.Repository.GetData(rowId)!;
                edited.Tables[progId]!.Rows[0][AmountColumn] = value;
                form.Repository.Save(edited);
                Assert.Equal(value, ReadAmount(form, rowId));

                // A client may send the value as text, which the save converts before it writes.
                var textRowId = Guid.NewGuid();
                var asText = form.Repository.GetNewData();
                var table = asText.Tables[progId]!;
                table.Columns.Remove(AmountColumn);
                table.Columns.Add(AmountColumn, typeof(string));
                table.Rows[0][SysFields.RowId] = textRowId;
                table.Rows[0][AmountColumn] = text;
                form.Repository.Save(asText);
                Assert.Equal(value, ReadAmount(form, textRowId));
            }
            finally
            {
                form.DropTables();
            }
        }

        private static object ReadAmount(TransientForm form, Guid rowId)
            => form.Repository.GetData(rowId)!.Tables[form.Schema.ProgId]!.Rows[0][AmountColumn];
    }
}
