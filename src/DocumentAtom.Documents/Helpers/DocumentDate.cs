namespace DocumentAtom.Documents.Helpers
{
    using System;
    using System.Globalization;

    /// <summary>
    /// Parses dates found in documents.
    /// </summary>
    internal static class DocumentDate
    {
        #region Public-Methods

        /// <summary>
        /// Parse an ISO 8601 date.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Date, in UTC if the value states a time zone, or null if the value is missing or malformed.</returns>
        public static DateTime? Parse(string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;

            if (DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out DateTime result)) return result;
            return null;
        }

        #endregion
    }
}
