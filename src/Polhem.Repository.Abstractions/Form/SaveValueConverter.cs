using System.Globalization;
using Polhem.Core;
using Polhem.Core.Data;

namespace Polhem.Repository.Abstractions.Form
{
    /// <summary>
    /// Converts one value of a save to the CLR type its field declares.
    /// </summary>
    /// <remarks>
    /// Stricter than the <c>Cxxx</c> family of <see cref="ValueUtilities"/>, which answers a value it cannot read with a
    /// default: here such a value is an error, since a default stored in its place would hide it.
    /// </remarks>
    internal static class SaveValueConverter
    {
        // The ISO 8601 forms a client writes, as in `FilterValueCoercion` of Polhem.Db. A free parse would read
        // "01/02/2026" as January 2.
        private static readonly string[] s_dateFormats =
        [
            "yyyy-MM-dd",
            "yyyy-MM-dd' 'HH:mm:ss.FFFFFFF",
            "yyyy-MM-dd'T'HH:mmK",
            "yyyy-MM-dd'T'HH:mm:ssK",
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
        ];

        private const NumberStyles DecimalStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

        /// <summary>
        /// Converts a value to the type <see cref="DbTypeConverter.ToType"/> gives for <paramref name="declared"/>.
        /// </summary>
        /// <param name="value">The value the data set holds.</param>
        /// <param name="declared">The type the field declares.</param>
        /// <returns>
        /// The converted value; <see cref="DBNull"/> for a null; <c>null</c> when the value cannot be read as the type.
        /// Blank text in a field of another type is what an empty field holds: zero, <c>false</c> or the empty GUID, since
        /// those columns take no NULL, and <see cref="DBNull"/> for a date or binary data.
        /// </returns>
        public static object? Convert(object value, FieldDbType declared)
        {
            if (value is DBNull) { return value; }
            if (declared is FieldDbType.String or FieldDbType.Text) { return ToText(value); }
            if (value is string text && string.IsNullOrWhiteSpace(text)) { return EmptyValue(declared); }

            return declared switch
            {
                FieldDbType.Boolean => ToBoolean(value),
                FieldDbType.Short => ToWholeNumber(value, short.MinValue, short.MaxValue) is { } s ? (short)s : null,
                FieldDbType.Integer or FieldDbType.AutoIncrement
                    => ToWholeNumber(value, int.MinValue, int.MaxValue) is { } i ? (int)i : null,
                FieldDbType.Long => ToWholeNumber(value, long.MinValue, long.MaxValue) is { } l ? (long)l : null,
                FieldDbType.Decimal or FieldDbType.Currency => ToDecimal(value),
                FieldDbType.Date => ToInstant(value, isDate: true)?.Date,
                FieldDbType.DateTime => ToInstant(value, isDate: false),
                FieldDbType.Time => ValueUtilities.CTimeString(value) is { Length: > 0 } time ? time : null,
                FieldDbType.Guid => ToGuid(value),
                FieldDbType.Binary => value as byte[],
                _ => value,
            };
        }

        private static object EmptyValue(FieldDbType declared) => declared switch
        {
            FieldDbType.Boolean => false,
            FieldDbType.Short => (short)0,
            FieldDbType.Integer or FieldDbType.AutoIncrement => 0,
            FieldDbType.Long => 0L,
            FieldDbType.Decimal or FieldDbType.Currency => 0m,
            FieldDbType.Guid => Guid.Empty,
            FieldDbType.Time => string.Empty,
            _ => DBNull.Value,
        };

        private static string? ToText(object value) => value switch
        {
            string text => text,
            byte[] => null,
            Guid guid => guid.ToString(),
            // The invariant culture writes the month first, which reads as another day.
            DateTime instant => instant.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
            DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => global::System.Convert.ToString(value, CultureInfo.InvariantCulture),
        };

        private static bool? ToBoolean(object value) => value switch
        {
            bool flag => flag,
            string text when bool.TryParse(text, out var flag) => flag,
            _ => ToDecimal(value) switch { 0m => false, 1m => true, _ => null },
        };

        private static decimal? ToWholeNumber(object value, decimal minimum, decimal maximum)
            => ToDecimal(value) is { } number && number == decimal.Truncate(number) && number >= minimum && number <= maximum
                ? number
                : null;

        private static decimal? ToDecimal(object value)
        {
            if (value is string text)
            {
                return decimal.TryParse(text.Trim(), DecimalStyles, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;
            }
            if (value is not IConvertible || value is DateTime or char) { return null; }
            try
            {
                return global::System.Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                // A double that is not a number, is infinite, or is beyond the range of a decimal.
                return null;
            }
        }

        // A date with an offset is the day written, while an instant with one is moved to UTC by it, as in a filter.
        private static DateTime? ToInstant(object value, bool isDate)
        {
            switch (value)
            {
                case DateTime instant:
                    return DateTime.SpecifyKind(instant, DateTimeKind.Unspecified);
                case DateOnly day:
                    return day.ToDateTime(TimeOnly.MinValue);
                case DateTimeOffset offset:
                    return isDate ? offset.DateTime : DateTime.SpecifyKind(offset.UtcDateTime, DateTimeKind.Unspecified);
                case string text when DateTimeOffset.TryParseExact(text.Trim(), s_dateFormats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var parsed):
                    return isDate ? parsed.DateTime : DateTime.SpecifyKind(parsed.UtcDateTime, DateTimeKind.Unspecified);
                default:
                    return null;
            }
        }

        private static Guid? ToGuid(object value) => value switch
        {
            Guid guid => guid,
            byte[] { Length: 16 } bytes => new Guid(bytes),
            string text when Guid.TryParse(text, out var parsed) => parsed,
            _ => null,
        };
    }
}
