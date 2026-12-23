using System.ComponentModel;
using System.Data;
using Polhem.Business.Form;
using Polhem.Core.Data;
using Polhem.Core.Exceptions;
using Polhem.Definition;
using Polhem.Definition.Database;
using Polhem.Definition.Forms;
using Polhem.Tests.Shared;

namespace Polhem.Business.UnitTests.Form
{
    /// <summary>
    /// <see cref="FormBusinessObject.Save"/> gives every value the type its field declares before any rule reads it, and
    /// refuses a detail row that names no master of the save.
    /// </summary>
    public class FormBusinessObjectSaveValueTests : IClassFixture<PermittedSharedDbFixture>
    {
        private const string Qty = "qty";

        private readonly PermittedSharedDbFixture _fx;

        public FormBusinessObjectSaveValueTests(PermittedSharedDbFixture fx) { _fx = fx; }

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("The rules of a save read a number sent as text in the type the field declares")]
        public void Save_NumberSentAsText_RulesReadTheDeclaredType() => Run((form, dataSet, _) =>
        {
            SetAsText(dataSet.Tables[form.Schema.ProgId]!, Qty, "12");
            var bo = new RecordingBo(form, _fx);

            bo.Save(new SaveArgs { DataSet = dataSet });

            Assert.Equal(12, bo.Seen);
        });

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(Qty)]
        [InlineData(SysFields.RowId)]
        [DisplayName("A value that is not of the declared type is refused as an invalid request naming the field, not the value")]
        public void Save_UnreadableValue_IsRefusedNamingTheField(string fieldName) => Run((form, dataSet, _) =>
        {
            SetAsText(dataSet.Tables[form.Schema.ProgId]!, fieldName, "garbage");
            var bo = new RecordingBo(form, _fx);

            var ex = Assert.Throws<InvalidRequestValueException>(() => bo.Save(new SaveArgs { DataSet = dataSet }));

            Assert.Contains(fieldName, ex.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("garbage", ex.Message, StringComparison.Ordinal);
            Assert.Null(bo.Seen);
        });

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A detail row that names its master is saved")]
        public void Save_DetailOfItsMaster_IsSaved() => Run((form, dataSet, rowId) =>
        {
            dataSet.Tables[form.Schema.ProgId + "_d"]!.Rows.Add(Guid.NewGuid(), rowId, 1);

            var result = new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet });

            Assert.Single(result.DataSet!.Tables[form.Schema.ProgId + "_d"]!.Rows);
        });

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A detail row with an empty master row id is refused")]
        public void Save_DetailWithEmptyMaster_IsRefused() => Run((form, dataSet, _) =>
        {
            dataSet.Tables[form.Schema.ProgId + "_d"]!.Rows.Add(Guid.NewGuid(), Guid.Empty, 1);

            Assert.Throws<ForbiddenException>(() => new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet }));
        });

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A detail table without the master row id column is refused")]
        public void Save_DetailWithoutMasterColumn_IsRefused() => Run((form, dataSet, rowId) =>
        {
            var detail = dataSet.Tables[form.Schema.ProgId + "_d"]!;
            detail.Rows.Add(Guid.NewGuid(), rowId, 1);
            detail.Columns.Remove(SysFields.MasterRowId);

            Assert.Throws<ForbiddenException>(() => new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet }));
        });

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("_\uFF44")]
        [InlineData("_d\u200D")]
        [DisplayName("A table whose name only a culture comparison takes for the detail table is refused")]
        public void Save_LookAlikeTableName_IsRefused(string suffix) => Run((form, dataSet, _) =>
        {
            var detail = dataSet.Tables[form.Schema.ProgId + "_d"]!;
            // The setter ignores a name its own culture comparison takes for the current one.
            detail.TableName = "Other";
            detail.TableName = form.Schema.ProgId + suffix;
            Assert.Same(detail, dataSet.Tables[form.Schema.ProgId + "_d"]);
            detail.Rows.Add(Guid.NewGuid(), Guid.Empty, 1);

            Assert.Throws<InvalidRequestValueException>(() => new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet }));
        });

        [DbFact(DatabaseType.SQLite)]
        [DisplayName("A detail row cannot be added to a master that one of its two rows in the payload deletes")]
        public void Save_DetailOfMasterListedTwice_IsRefused() => Run((form, dataSet, rowId) =>
        {
            new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet });
            var stored = form.Repository.GetData(rowId)!;
            var master = stored.Tables[form.Schema.ProgId]!;
            master.PrimaryKey = [];
            master.ImportRow(master.Rows[0]);
            master.Rows[1].Delete();
            stored.Tables[form.Schema.ProgId + "_d"]!.Rows.Add(Guid.NewGuid(), rowId, 1);

            Assert.Throws<ForbiddenException>(() => new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = stored }));
        });

        [DbTheory(DatabaseType.SQLite)]
        [InlineData("N")]
        [InlineData("B")]
        [DisplayName("A master row id in another spelling is stored in the standard one, so the record shows the detail row")]
        public void Save_MasterRowIdInAnotherSpelling_StaysInItsRecord(string format) => Run((form, dataSet, rowId) =>
        {
            var detail = dataSet.Tables[form.Schema.ProgId + "_d"]!;
            detail.Rows.Add(Guid.NewGuid(), rowId, 1);
            SetAsText(detail, SysFields.MasterRowId, rowId.ToString(format));

            new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet });

            Assert.Single(form.Repository.GetData(rowId)!.Tables[form.Schema.ProgId + "_d"]!.Rows);
        });

        [DbTheory(DatabaseType.SQLite)]
        [InlineData(true)]
        [InlineData(false)]
        [DisplayName("A rule changes a row sent as unchanged only when the payload carries its master")]
        public void Save_RuleChangesUnchangedDetail_NeedsItsMaster(bool withMaster) => Run((form, dataSet, rowId) =>
        {
            string detailName = form.Schema.ProgId + "_d";
            dataSet.Tables[detailName]!.Rows.Add(Guid.NewGuid(), rowId, 1);
            new RecordingBo(form, _fx).Save(new SaveArgs { DataSet = dataSet });
            var stored = form.Repository.GetData(rowId)!;
            if (!withMaster)
            {
                stored.Relations.Clear();
                stored.Tables[detailName]!.Constraints.Clear();
                stored.Tables.Remove(form.Schema.ProgId);
            }

            var ex = Record.Exception(() => new DetailEditingBo(form, _fx).Save(new SaveArgs { DataSet = stored }));

            if (withMaster) { Assert.Null(ex); }
            else { Assert.IsType<ForbiddenException>(ex); }
            Assert.Equal(withMaster ? 9 : 1, form.Repository.GetData(rowId)!.Tables[detailName]!.Rows[0][Qty]);
        });

        private void Run(Action<TransientForm, DataSet, Guid> test)
        {
            string progId = TransientForm.NewTableName("tb_bsv_");
            var schema = new FormSchema(progId, "Save values") { CategoryId = TransientForm.CategoryId };
            var master = schema.Tables!.Add(progId, "Master");
            master.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
            master.Fields!.Add(Qty, "Quantity", FieldDbType.Integer);
            var detail = schema.Tables.Add(progId + "_d", "Lines");
            detail.Fields!.Add(SysFields.RowId, "Row Id", FieldDbType.Guid);
            detail.Fields!.Add(SysFields.MasterRowId, "Master Row Id", FieldDbType.Guid);
            detail.Fields!.Add(Qty, "Quantity", FieldDbType.Integer);

            var form = new TransientForm(_fx, DatabaseType.SQLite, schema);
            form.CreateTables();
            try
            {
                var rowId = Guid.NewGuid();
                var dataSet = form.Repository.GetNewData();
                dataSet.Tables[progId]!.Rows[0][SysFields.RowId] = rowId;
                test(form, dataSet, rowId);
            }
            finally
            {
                form.DropTables();
            }
        }

        private static void SetAsText(DataTable table, string fieldName, string value)
        {
            table.Columns.Remove(fieldName);
            table.Columns.Add(fieldName, typeof(string));
            table.Rows[0][fieldName] = value;
        }

        /// <summary>A business object whose rule sets the quantity of every detail row.</summary>
        private sealed class DetailEditingBo(TransientForm form, PermittedSharedDbFixture fx)
            : FormBusinessObject(form.CreateContext(), TestSessionFactory.CreateAccessToken(fx), form.Schema.ProgId)
        {
            protected override void DoBeforeSave(SaveContext context)
            {
                base.DoBeforeSave(context);
                foreach (DataRow row in context.DataSet.Tables[form.Schema.ProgId + "_d"]!.Rows) { row[Qty] = 9; }
            }
        }

        /// <summary>A business object that records the quantity its rule reads.</summary>
        private sealed class RecordingBo(TransientForm form, PermittedSharedDbFixture fx)
            : FormBusinessObject(form.CreateContext(), TestSessionFactory.CreateAccessToken(fx), form.Schema.ProgId)
        {
            public object? Seen { get; private set; }

            protected override void DoBeforeSave(SaveContext context)
            {
                base.DoBeforeSave(context);
                Seen = context.DataSet.Tables[form.Schema.ProgId]!.Rows[0][Qty];
            }
        }
    }
}
