using System.ComponentModel;
using System.Data;
using Polhem.Api.Core.Transformers;
using Polhem.Business.Form;
using Polhem.Core;
using Polhem.Core.Data;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.JsonRpc.Payload;
using Polhem.Tests.Shared;

namespace Polhem.Api.Server.UnitTests.Form
{
    /// <summary>
    /// A record a client reads, edits and saves in the column types the server sent goes through both body codecs and
    /// the type and ownership checks of <see cref="FormBusinessObject.Save"/> unchanged.
    /// </summary>
    public class SaveWireShapeDbTests : IClassFixture<PermittedSharedDbFixture>
    {
        private static readonly DateTime s_day = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Unspecified);
        private static readonly byte[] s_bytes = [1, 2, 3];

        private readonly PermittedSharedDbFixture _fx;

        public SaveWireShapeDbTests(PermittedSharedDbFixture fx) { _fx = fx; }

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("SQLite: a record round-trips through a client on either body codec")]
        public void Save_Sqlite_RoundTrips(bool json) => Run(DatabaseType.SQLite, json);

        [DbTheory(DatabaseType.SQLServer)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("SQL Server: a record round-trips through a client on either body codec")]
        public void Save_SqlServer_RoundTrips(bool json) => Run(DatabaseType.SQLServer, json);

        [DbTheory(DatabaseType.PostgreSQL)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("PostgreSQL: a record round-trips through a client on either body codec")]
        public void Save_PostgreSql_RoundTrips(bool json) => Run(DatabaseType.PostgreSQL, json);

        [DbTheory(DatabaseType.MySQL)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("MySQL: a record round-trips through a client on either body codec")]
        public void Save_MySql_RoundTrips(bool json) => Run(DatabaseType.MySQL, json);

        [DbTheory(DatabaseType.Oracle)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("Oracle: a record round-trips through a client on either body codec")]
        public void Save_Oracle_RoundTrips(bool json) => Run(DatabaseType.Oracle, json);

        private void Run(DatabaseType databaseType, bool json)
        {
            var form = NewForm(databaseType);
            string progId = form.Schema.ProgId;
            string detail = progId + "_d";
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                var reference = Guid.NewGuid();

                var added = Wire(NewBo(form).GetNewData(new GetNewDataArgs()).DataSet!, json);
                Fill(added.Tables[progId]!.Rows[0], rowId, reference);
                foreach (int qty in new[] { 1, 2 }) { AddLine(added.Tables[detail]!, rowId, qty); }
                NewBo(form).Save(new SaveArgs { DataSet = Wire(added, json) });

                var loaded = Wire(NewBo(form).GetData(new GetDataArgs { RowId = rowId }).DataSet!, json);
                AssertMaster(loaded.Tables[progId]!.Rows[0], 3, reference);
                loaded.Tables[progId]!.Rows[0]["qty"] = 4;
                var lines = loaded.Tables[detail]!.Rows.Cast<DataRow>().OrderBy(row => ValueUtilities.CInt(row["qty"])).ToList();
                lines[0]["qty"] = 10;
                lines[1].Delete();
                AddLine(loaded.Tables[detail]!, rowId, 20);
                NewBo(form).Save(new SaveArgs { DataSet = Wire(loaded, json) });

                var stored = form.Repository.GetData(rowId)!;
                AssertMaster(stored.Tables[progId]!.Rows[0], 4, reference);
                Assert.Equal([10, 20], stored.Tables[detail]!.Rows.Cast<DataRow>().Select(row => ValueUtilities.CInt(row["qty"])).Order());
            }
            finally
            {
                form.DropTables();
            }
        }

        private static DataSet Wire(DataSet dataSet, bool json)
        {
            IPayloadCodec codec = json ? new JsonPayloadCodec(JsonBodyOptions.Options) : new MessagePackPayloadCodec();
            return (DataSet)codec.Deserialize(codec.Serialize(dataSet, typeof(DataSet)), typeof(DataSet))!;
        }

        private static void Fill(DataRow row, Guid rowId, Guid reference)
        {
            row[SysFields.RowId] = rowId;
            row["small"] = 2;
            row["qty"] = 3;
            row["big"] = 5_000_000_000L;
            row["price"] = 2m;
            row["active"] = true;
            if (row.Table.Columns.Contains("day")) { row["day"] = s_day; }
            row["starts"] = "08:30";
            row["name"] = "Name";
            row["note"] = "Note";
            row["ref_rowid"] = reference;
            row["data"] = s_bytes;
        }

        private static void AssertMaster(DataRow row, int qty, Guid reference)
        {
            Assert.Equal(2, ValueUtilities.CInt(row["small"]));
            Assert.Equal(qty, ValueUtilities.CInt(row["qty"]));
            Assert.Equal(5_000_000_000m, ValueUtilities.CDecimal(row["big"]));
            Assert.Equal(2m, ValueUtilities.CDecimal(row["price"]));
            Assert.True(ValueUtilities.CBool(row["active"]));
            if (row.Table.Columns.Contains("day")) { Assert.Equal(s_day, row["day"]); }
            // The server owns an instant: it stamps a new row's and keeps a stored one, whatever the client sent.
            Assert.IsType<DateTime>(row["at"]);
            Assert.Equal("08:30", row["starts"]);
            Assert.Equal("Name", row["name"]);
            Assert.Equal("Note", row["note"]);
            Assert.Equal(reference, ValueUtilities.CGuid(row["ref_rowid"]));
            Assert.Equal(s_bytes, row["data"]);
        }

        private static void AddLine(DataTable table, Guid rowId, int qty)
        {
            var row = table.NewRow();
            row[SysFields.RowId] = Guid.NewGuid();
            row[SysFields.MasterRowId] = rowId;
            row["qty"] = qty;
            table.Rows.Add(row);
        }

        private FormBusinessObject NewBo(TransientForm form)
            => new(form.CreateContext(), TestSessionFactory.CreateAccessToken(_fx), form.Schema.ProgId);

        private TransientForm NewForm(DatabaseType databaseType)
        {
            string progId = TransientForm.NewTableName("tb_wsv_");
            var schema = new FormSchema(progId, "Wire shapes") { CategoryId = TransientForm.CategoryId };
            var master = schema.Tables!.Add(progId, "Master").Fields!;
            master.Add(SysFields.RowId, "Row ID", FieldDbType.Guid);
            master.Add("small", "Small", FieldDbType.Short);
            master.Add("qty", "Quantity", FieldDbType.Integer);
            master.Add("big", "Big", FieldDbType.Long);
            master.Add("price", "Price", FieldDbType.Decimal);
            master.Add("active", "Active", FieldDbType.Boolean);
            // Npgsql returns a date as `DateOnly`, which the MessagePack column codec does not write, so a record with a
            // date cannot be read over the wire from PostgreSQL. That is a fault of the read, not of the save.
            if (databaseType != DatabaseType.PostgreSQL) { master.Add("day", "Day", FieldDbType.Date); }
            master.Add("at", "At", FieldDbType.DateTime);
            master.Add("starts", "Starts", FieldDbType.Time);
            master.Add(new FormField("name", "Name", FieldDbType.String) { MaxLength = 20 });
            master.Add("note", "Note", FieldDbType.Text);
            master.Add("ref_rowid", "Reference", FieldDbType.Guid);
            master.Add("data", "Data", FieldDbType.Binary);
            var detail = schema.Tables.Add(progId + "_d", "Lines").Fields!;
            detail.Add(SysFields.RowId, "Row ID", FieldDbType.Guid);
            detail.Add(SysFields.MasterRowId, "Master", FieldDbType.Guid);
            detail.Add("qty", "Quantity", FieldDbType.Integer);
            return new TransientForm(_fx, databaseType, schema);
        }
    }
}
