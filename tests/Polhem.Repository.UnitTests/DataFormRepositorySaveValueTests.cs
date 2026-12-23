using System.ComponentModel;
using System.Data;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Repository.Abstractions.Form;
using Polhem.Tests.Shared;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// <c>DataFormRepository.Save</c> writes a value only when it can be read as the type its field declares, whatever
    /// column type the payload carries it in.
    /// </summary>
    public class DataFormRepositorySaveValueTests : IClassFixture<SharedDbFixture>
    {
        private static readonly string[] s_columns = [SysFields.RowId, "qty", "price", "active", "day", "ref_rowid"];

        private readonly SharedDbFixture _fx;

        public DataFormRepositorySaveValueTests(SharedDbFixture fx) { _fx = fx; }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("qty")]
        [InlineData("price")]
        [InlineData("active")]
        [InlineData("day")]
        [InlineData("ref_rowid")]
        [DisplayName("SQLite: text that is not a value of the declared type is refused, and the list still opens")]
        public void Save_SqliteInvalidText_IsRefused(string fieldName) => RunInvalid(DatabaseType.SQLite, fieldName);

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData("qty")]
        [InlineData("price")]
        [InlineData("active")]
        [InlineData("day")]
        [InlineData("ref_rowid")]
        [DisplayName("SQL Server: text that is not a value of the declared type is refused, and the list still opens")]
        public void Save_SqlServerInvalidText_IsRefused(string fieldName) => RunInvalid(DatabaseType.SQLServer, fieldName);

        private void RunInvalid(DatabaseType databaseType, string fieldName)
        {
            var form = NewForm(databaseType);
            string progId = form.Schema.ProgId;
            form.CreateTables();
            try
            {
                var dataSet = form.Repository.GetNewData();
                var table = dataSet.Tables[progId]!;
                table.Rows[0][SysFields.RowId] = Guid.NewGuid();
                table.Columns.Remove(fieldName);
                table.Columns.Add(fieldName, typeof(string));
                table.Rows[0][fieldName] = "garbage";

                var save = Record.Exception(() => form.Repository.Save(dataSet));
                var read = Record.Exception(() => form.Repository.GetList(string.Empty, null, null));

                Assert.Null(read);
                Assert.IsType<InvalidRequestValueException>(save);
            }
            finally
            {
                form.DropTables();
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("SQLite: readable values in text columns are stored as the declared types")]
        public void Save_SqliteTextColumns_StoresDeclaredTypes() => RunTextColumns(DatabaseType.SQLite);

        [DbFact(DatabaseType.SQLServer)]
        [DisplayName("SQL Server: readable values in text columns are stored as the declared types")]
        public void Save_SqlServerTextColumns_StoresDeclaredTypes() => RunTextColumns(DatabaseType.SQLServer);

        [DbFact(DatabaseType.PostgreSQL)]
        [DisplayName("PostgreSQL: readable values in text columns are stored as the declared types")]
        public void Save_PostgreSqlTextColumns_StoresDeclaredTypes() => RunTextColumns(DatabaseType.PostgreSQL);

        [DbFact(DatabaseType.MySQL)]
        [DisplayName("MySQL: readable values in text columns are stored as the declared types")]
        public void Save_MySqlTextColumns_StoresDeclaredTypes() => RunTextColumns(DatabaseType.MySQL);

        [DbFact(DatabaseType.Oracle)]
        [DisplayName("Oracle: readable values in text columns are stored as the declared types")]
        public void Save_OracleTextColumns_StoresDeclaredTypes() => RunTextColumns(DatabaseType.Oracle);

        // Inserts, edits and deletes a record whose every column carries text.
        private void RunTextColumns(DatabaseType databaseType)
        {
            var form = NewForm(databaseType);
            string progId = form.Schema.ProgId;
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                var reference = Guid.NewGuid();
                var table = NewTextTable(progId);
                table.Rows.Add(rowId.ToString(), "3", "2.0", "true", "2026-12-23", reference.ToString());
                form.Repository.Save(AsDataSet(table));

                AssertRow(form, rowId, 3, 2m, reference);

                table.AcceptChanges();
                table.Rows[0]["qty"] = "4";
                form.Repository.Save(AsDataSet(table));

                AssertRow(form, rowId, 4, 2m, reference);

                var again = NewTextTable(progId);
                again.Rows.Add(rowId.ToString(), "4", "2.0", "true", "2026-12-23", reference.ToString());
                again.AcceptChanges();
                again.Rows[0].Delete();
                var (_, affected) = form.Repository.Save(AsDataSet(again));

                Assert.Equal(1, affected[progId]);
                Assert.Null(form.Repository.GetData(rowId));
            }
            finally
            {
                form.DropTables();
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A record read from the database already has the declared types, so its save replaces no column")]
        public void Normalize_StoredRecord_KeepsItsColumns()
        {
            var form = NewForm(DatabaseType.SQLite);
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                InsertRecord(form, rowId, Guid.NewGuid().ToString());
                var loaded = form.Repository.GetData(rowId)!;
                var before = loaded.Tables[form.Schema.ProgId]!.Columns.Cast<DataColumn>().ToList();
                loaded.Tables[form.Schema.ProgId]!.Rows[0]["qty"] = 9;

                form.Repository.Save(loaded);

                Assert.Equal(before, loaded.Tables[form.Schema.ProgId]!.Columns.Cast<DataColumn>());
            }
            finally
            {
                form.DropTables();
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("GUID text that is no GUID is kept in an edited row when the database already holds it")]
        public void Save_StoredInvalidGuidUnchanged_SavesOtherField()
        {
            var form = NewForm(DatabaseType.SQLite);
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                InsertRecord(form, rowId, "legacy");
                var loaded = form.Repository.GetData(rowId)!;
                loaded.Tables[form.Schema.ProgId]!.Rows[0]["qty"] = 9;

                form.Repository.Save(loaded);

                var row = form.Repository.GetData(rowId)!.Tables[form.Schema.ProgId]!.Rows[0];
                Assert.Equal(9, row["qty"]);
                Assert.Equal("legacy", row["ref_rowid"]);
            }
            finally
            {
                form.DropTables();
            }
        }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("GUID text that is no GUID is refused when only the payload says it is the original value")]
        public void Save_InvalidGuidClaimedAsOriginal_IsRefused()
        {
            var form = NewForm(DatabaseType.SQLite);
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                InsertRecord(form, rowId, Guid.NewGuid().ToString());
                var loaded = form.Repository.GetData(rowId)!;
                var row = loaded.Tables[form.Schema.ProgId]!.Rows[0];
                row["ref_rowid"] = "garbage";
                row.AcceptChanges();
                row["qty"] = 9;

                Assert.Throws<InvalidRequestValueException>(() => form.Repository.Save(loaded));
            }
            finally
            {
                form.DropTables();
            }
        }

        [Fact]
        [DisplayName("Replacing a column keeps every row's state and both versions of an edited row")]
        public void Normalize_TextColumn_KeepsRowStates()
        {
            var form = NewForm(DatabaseType.SQLite);
            var table = NewTextTable(form.Schema.ProgId);
            foreach (string qty in new[] { "1", "2", "3" })
                table.Rows.Add(Guid.NewGuid().ToString(), qty, "0", "false", "", "");
            table.AcceptChanges();
            table.Rows[1]["qty"] = "20";
            table.Rows[2].Delete();
            table.Rows.Add(Guid.NewGuid().ToString(), "4", "0", "false", "", "");
            table.PrimaryKey = [table.Columns["qty"]!];

            SaveValueNormalizer.Normalize(form.Schema, AsDataSet(table), form.Repository, keepGuidText: true);

            Assert.Equal(typeof(int), table.Columns["qty"]!.DataType);
            Assert.Equal(1, table.Columns["qty"]!.Ordinal);
            Assert.Equal([DataRowState.Unchanged, DataRowState.Modified, DataRowState.Deleted, DataRowState.Added],
                table.Rows.Cast<DataRow>().Select(row => row.RowState));
            Assert.Equal(1, table.Rows[0]["qty"]);
            Assert.Equal(2, table.Rows[1]["qty", DataRowVersion.Original]);
            Assert.Equal(20, table.Rows[1]["qty"]);
            Assert.Equal(3, table.Rows[2]["qty", DataRowVersion.Original]);
            Assert.Equal(4, table.Rows[3]["qty"]);
        }

        [Fact]
        [DisplayName("A refused save leaves every column of the data set as it was")]
        public void Normalize_RefusedValue_ChangesNothing()
        {
            var form = NewForm(DatabaseType.SQLite);
            var table = NewTextTable(form.Schema.ProgId);
            table.Rows.Add(Guid.NewGuid().ToString("N"), "1", "0", "garbage", "", "");
            string rowId = (string)table.Rows[0][SysFields.RowId];

            Assert.Throws<InvalidRequestValueException>(
                () => SaveValueNormalizer.Normalize(form.Schema, AsDataSet(table), form.Repository, keepGuidText: true));

            Assert.All(table.Columns.Cast<DataColumn>(), column => Assert.Equal(typeof(string), column.DataType));
            Assert.Equal(rowId, table.Rows[0][SysFields.RowId]);
        }

        [Fact]
        [DisplayName("A column that a relation and a key name is converted, and keeps its default")]
        public void Normalize_RelatedColumn_IsConverted()
        {
            var form = NewForm(DatabaseType.SQLite);
            var table = NewTextTable(form.Schema.ProgId);
            table.Columns["qty"]!.DefaultValue = "7";
            var dataSet = AsDataSet(table);
            var other = dataSet.Tables.Add("Other");
            other.Columns.Add("qty", typeof(string));
            table.PrimaryKey = [table.Columns["qty"]!];
            dataSet.Relations.Add("Link", table.Columns["qty"]!, other.Columns["qty"]!);
            table.Rows.Add(Guid.NewGuid().ToString(), "1", "0", "false", "", "");

            SaveValueNormalizer.Normalize(form.Schema, dataSet, form.Repository, keepGuidText: true);

            Assert.Equal(1, table.Rows[0]["qty"]);
            Assert.Equal(7, table.NewRow()["qty"]);
        }

        [Fact]
        [DisplayName("A GUID is rewritten in the standard form in a column that is read-only and too short for it")]
        public void Normalize_ConstrainedGuidColumn_IsRewritten()
        {
            var form = NewForm(DatabaseType.SQLite);
            var table = NewTextTable(form.Schema.ProgId);
            var rowId = Guid.NewGuid();
            table.Rows.Add(rowId.ToString("N"), "1", "0", "false", "", "");
            table.Columns[SysFields.RowId]!.MaxLength = 32;
            table.Columns[SysFields.RowId]!.ReadOnly = true;

            SaveValueNormalizer.Normalize(form.Schema, AsDataSet(table), form.Repository, keepGuidText: true);

            Assert.Equal(rowId.ToString(), table.Rows[0][SysFields.RowId]);
        }

        [Fact]
        [DisplayName("Blank text in a new row is left to the default expression of the field")]
        public void Normalize_BlankWithDefaultExpression_IsNull()
        {
            var form = NewForm(DatabaseType.SQLite);
            form.Schema.MasterTable!.Fields!["qty"].DefaultValueExpression = "5";
            var table = NewTextTable(form.Schema.ProgId);
            table.Rows.Add(Guid.NewGuid().ToString(), "", "0", "false", "", "");

            SaveValueNormalizer.Normalize(form.Schema, AsDataSet(table), form.Repository, keepGuidText: true);

            Assert.Equal(DBNull.Value, table.Rows[0]["qty"]);
        }

        [Fact]
        [DisplayName("A column whose name only a culture comparison takes for a field is refused")]
        public void Normalize_LookAlikeColumnName_IsRefused()
        {
            var form = NewForm(DatabaseType.SQLite);
            var table = NewTextTable(form.Schema.ProgId);
            table.Columns["qty"]!.ColumnName = "Other";
            table.Columns["Other"]!.ColumnName = "\uFF51ty";

            Assert.Throws<InvalidRequestValueException>(
                () => SaveValueNormalizer.Normalize(form.Schema, AsDataSet(table), form.Repository, keepGuidText: true));
        }

        private TransientForm NewForm(DatabaseType databaseType)
        {
            string progId = TransientForm.NewTableName("tb_svv_");
            var schema = new FormSchema(progId, "Save values") { CategoryId = TransientForm.CategoryId };
            var fields = schema.Tables!.Add(progId, "Save values").Fields!;
            fields.Add(SysFields.RowId, "Row ID", FieldDbType.Guid);
            fields.Add("qty", "Quantity", FieldDbType.Integer);
            fields.Add("price", "Price", FieldDbType.Decimal);
            fields.Add("active", "Active", FieldDbType.Boolean);
            fields.Add("day", "Day", FieldDbType.Date);
            fields.Add("ref_rowid", "Reference", FieldDbType.Guid);
            return new TransientForm(_fx, databaseType, schema);
        }

        private static DataTable NewTextTable(string progId)
        {
            var table = new DataTable(progId);
            foreach (string name in s_columns) { table.Columns.Add(name, typeof(string)); }
            return table;
        }

        private static DataSet AsDataSet(DataTable table)
        {
            var dataSet = table.DataSet ?? new DataSet();
            if (table.DataSet is null) { dataSet.Tables.Add(table); }
            return dataSet;
        }

        private static void InsertRecord(TransientForm form, Guid rowId, string reference)
        {
            var dataSet = form.Repository.GetNewData();
            dataSet.Tables[form.Schema.ProgId]!.Rows[0][SysFields.RowId] = rowId;
            form.Repository.Save(dataSet);
            form.DbAccess.ExecuteNonQuery(
                $"UPDATE {form.Quote(form.Schema.ProgId)} SET {form.Quote("ref_rowid")}={{0}} WHERE {form.Quote(SysFields.RowId)}={{1}}",
                reference, rowId);
        }

        private static void AssertRow(TransientForm form, Guid rowId, int qty, decimal price, Guid reference)
        {
            var row = form.Repository.GetData(rowId)!.Tables[form.Schema.ProgId]!.Rows[0];
            Assert.Equal(qty, ValueUtilities.CInt(row["qty"]));
            Assert.Equal(price, ValueUtilities.CDecimal(row["price"]));
            Assert.True(ValueUtilities.CBool(row["active"]));
            Assert.Equal(new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Unspecified), ValueUtilities.CDateTime(row["day"]));
            Assert.Equal(reference, ValueUtilities.CGuid(row["ref_rowid"]));
        }
    }
}
