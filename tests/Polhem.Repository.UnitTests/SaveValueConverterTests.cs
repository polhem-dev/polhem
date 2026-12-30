using System.ComponentModel;
using System.Globalization;
using Polhem.Core.Data;
using Polhem.Repository.Abstractions.Form;

namespace Polhem.Repository.UnitTests
{
    /// <summary>
    /// Which values <see cref="SaveValueConverter"/> reads as each declared type, and which it refuses.
    /// </summary>
    public class SaveValueConverterTests
    {
        public static TheoryData<object, FieldDbType, object> Readable => new()
        {
            { "12.5", FieldDbType.Decimal, 12.5m },
            { " -3 ", FieldDbType.Integer, -3 },
            { "5.0", FieldDbType.Integer, 5 },
            { 7L, FieldDbType.Integer, 7 },
            { 7m, FieldDbType.Short, (short)7 },
            { 7, FieldDbType.Long, 7L },
            { 1.5d, FieldDbType.Currency, 1.5m },
            { 1, FieldDbType.Boolean, true },
            { "false", FieldDbType.Boolean, false },
            { "0", FieldDbType.Boolean, false },
            { "2026-12-23", FieldDbType.Date, new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Unspecified) },
            { "2026-12-23T23:30:00-08:00", FieldDbType.Date, new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Unspecified) },
            { "2026-12-23T10:20:30Z", FieldDbType.DateTime, new DateTime(2026, 12, 23, 10, 20, 30, DateTimeKind.Unspecified) },
            { "2026-12-23T10:20:30+08:00", FieldDbType.DateTime, new DateTime(2026, 12, 23, 2, 20, 30, DateTimeKind.Unspecified) },
            { 42, FieldDbType.String, "42" },
            { 1.5m, FieldDbType.Text, "1.5" },
            { string.Empty, FieldDbType.String, string.Empty },
            { "  ", FieldDbType.Integer, 0 },
            { string.Empty, FieldDbType.Decimal, 0m },
            { string.Empty, FieldDbType.Boolean, false },
            { string.Empty, FieldDbType.Date, DBNull.Value },
            { new DateTime(2026, 2, 1, 10, 0, 0, DateTimeKind.Unspecified), FieldDbType.String, "2026-02-01 10:00:00" },
            { string.Empty, FieldDbType.Guid, Guid.Empty },
            { DBNull.Value, FieldDbType.Decimal, DBNull.Value },
        };

        public static TheoryData<object, FieldDbType> Unreadable => new()
        {
            { "garbage", FieldDbType.Decimal },
            { "1,234", FieldDbType.Decimal },
            { "1e3", FieldDbType.Decimal },
            { double.NaN, FieldDbType.Decimal },
            { double.PositiveInfinity, FieldDbType.Decimal },
            { "1.5", FieldDbType.Integer },
            { "2147483648", FieldDbType.Integer },
            { 40000, FieldDbType.Short },
            { "9223372036854775808", FieldDbType.Long },
            { 2, FieldDbType.Boolean },
            { "yes", FieldDbType.Boolean },
            { "01/02/2026", FieldDbType.Date },
            { "2026-02-30", FieldDbType.Date },
            { 20261223, FieldDbType.Date },
            { "garbage", FieldDbType.Guid },
            { new byte[] { 1, 2, 3 }, FieldDbType.Guid },
            { new byte[] { 1 }, FieldDbType.String },
            { new byte[] { 1 }, FieldDbType.Integer },
            { "AQID", FieldDbType.Binary },
            { DateTime.UnixEpoch, FieldDbType.Decimal },
        };

        [Theory]
        [MemberData(nameof(Readable), DisableDiscoveryEnumeration = true)]
        [DisplayName("A value that can be read as the declared type is converted to it")]
        public void Convert_ReadableValue_ReturnsDeclaredType(object value, FieldDbType declared, object expected)
        {
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            try
            {
                Assert.Equal(expected, SaveValueConverter.Convert(value, declared));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Theory]
        [MemberData(nameof(Unreadable), DisableDiscoveryEnumeration = true)]
        [DisplayName("A value that cannot be read as the declared type is refused")]
        public void Convert_UnreadableValue_ReturnsNull(object value, FieldDbType declared)
            => Assert.Null(SaveValueConverter.Convert(value, declared));

        [Fact]
        [DisplayName("Sixteen bytes are read as the GUID whose bytes they are")]
        public void Convert_SixteenBytes_ReturnsGuid()
        {
            var expected = Guid.NewGuid();

            Assert.Equal(expected, SaveValueConverter.Convert(expected.ToByteArray(), FieldDbType.Guid));
        }
    }
}
