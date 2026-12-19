using System.ComponentModel;
using System.Data;
using Polhem.UI.Core.Fields;

namespace Polhem.UI.Core.UnitTests.Fields
{
    /// <summary>
    /// When <see cref="FieldValueChangeNotice"/> lets a clean server answer take down the message an earlier answer
    /// showed.
    /// </summary>
    public class FieldValueChangeNoticeTests
    {
        private static readonly IReadOnlyDictionary<string, string> s_none = new Dictionary<string, string>();

        private static DataTable NewTable()
        {
            var table = new DataTable("Member");
            table.Columns.Add("prog_id", typeof(string));
            table.Columns.Add("note", typeof(string));
            return table;
        }

        private static FieldValueChangeAppliedEventArgs Warning(DataRow row, string fieldName = "prog_id")
            => new("Member", fieldName, row, s_none, new Dictionary<string, string> { [fieldName] = "Not registered." });

        private static FieldValueChangeAppliedEventArgs Clean(DataRow row, string fieldName = "prog_id")
            => new("Member", fieldName, row, s_none, s_none);

        [Fact]
        [DisplayName("Remember returns the formatted messages of the answer")]
        public void Remember_AnswerWithMessages_ReturnsFormattedMessages()
        {
            var notice = new FieldValueChangeNotice();

            var shown = notice.Remember(Warning(NewTable().Rows.Add("Shiper")), table: null);

            Assert.Equal("prog_id: Not registered.", shown);
        }

        [Fact]
        [DisplayName("A clean answer for the same field of the same row takes down the message that field showed")]
        public void TakesDown_CleanAnswerForSameField_ReturnsTrue()
        {
            var notice = new FieldValueChangeNotice();
            var row = NewTable().Rows.Add("Shiper");
            var shown = notice.Remember(Warning(row), table: null);

            Assert.True(notice.TakesDown(Clean(row), shown));
        }

        [Fact]
        [DisplayName("A clean answer leaves a message another source showed since")]
        public void TakesDown_MessageReplacedSince_ReturnsFalse()
        {
            var notice = new FieldValueChangeNotice();
            var row = NewTable().Rows.Add("Shiper");
            notice.Remember(Warning(row), table: null);

            Assert.False(notice.TakesDown(Clean(row), "Fill in the required fields: Model Id"));
        }

        [Fact]
        [DisplayName("A clean answer for another field leaves the message")]
        public void TakesDown_CleanAnswerForOtherField_ReturnsFalse()
        {
            var notice = new FieldValueChangeNotice();
            var row = NewTable().Rows.Add("Shiper");
            var shown = notice.Remember(Warning(row), table: null);

            Assert.False(notice.TakesDown(Clean(row, "note"), shown));
        }

        [Fact]
        [DisplayName("A clean answer for the same field of another row leaves the message")]
        public void TakesDown_CleanAnswerForOtherRow_ReturnsFalse()
        {
            var notice = new FieldValueChangeNotice();
            var table = NewTable();
            var shown = notice.Remember(Warning(table.Rows.Add("Shiper")), table: null);

            Assert.False(notice.TakesDown(Clean(table.Rows.Add("Shipper")), shown));
        }

        [Fact]
        [DisplayName("An answer with messages does not take the message down")]
        public void TakesDown_AnswerWithMessages_ReturnsFalse()
        {
            var notice = new FieldValueChangeNotice();
            var row = NewTable().Rows.Add("Shiper");
            var shown = notice.Remember(Warning(row), table: null);

            Assert.False(notice.TakesDown(Warning(row), shown));
        }

        [Fact]
        [DisplayName("A message is taken down once, so a later clean answer leaves a message that happens to read the same")]
        public void TakesDown_SecondCleanAnswer_ReturnsFalse()
        {
            var notice = new FieldValueChangeNotice();
            var row = NewTable().Rows.Add("Shiper");
            var shown = notice.Remember(Warning(row), table: null);
            notice.TakesDown(Clean(row), shown);

            Assert.False(notice.TakesDown(Clean(row), shown));
        }
    }
}
