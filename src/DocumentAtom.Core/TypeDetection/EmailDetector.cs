namespace DocumentAtom.Core.TypeDetection
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Recognizes RFC 5322 email messages (EML) from their header block.
    /// </summary>
    internal static class EmailDetector
    {
        #region Private-Members

        private static readonly int _MaxHeaderBytes = 262144;

        private static readonly HashSet<string> _TransportHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Message-ID", "MIME-Version", "Received", "Return-Path", "Delivered-To", "DKIM-Signature"
        };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Determine whether data is an email message.
        /// The data must begin with a block of well-formed header fields that includes From, along with either a field that
        /// is specific to email transport or a Date in the format that email uses.  Plain text that merely starts with
        /// lines such as "From: Bob" does not qualify.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>True if the data is an email message.</returns>
        public static bool IsEmail(byte[] data)
        {
            if (data == null || data.Length < 5) return false;

            int start = data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF ? 3 : 0;
            if (!IsFieldNameByte(data[start])) return false;

            string text = Encoding.Latin1.GetString(data, start, Math.Min(data.Length - start, _MaxHeaderBytes));
            bool truncated = data.Length - start > _MaxHeaderBytes;
            bool hasFrom = false;
            bool hasEvidence = false;
            bool first = true;
            int index = 0;

            while (index < text.Length)
            {
                int end = text.IndexOf('\n', index);
                if (end < 0)
                {
                    if (truncated) break;
                    end = text.Length;
                }

                string line = text.Substring(index, end - index).TrimEnd('\r');
                index = end + 1;

                // An empty line ends the header block
                if (line.Length == 0) break;

                // Some mail stores put an mbox separator ahead of the header block
                if (first && line.StartsWith("From ", StringComparison.Ordinal))
                {
                    first = false;
                    continue;
                }

                if (line[0] == ' ' || line[0] == '\t')
                {
                    if (first) return false;
                    continue;
                }

                first = false;

                int colon = line.IndexOf(':');
                if (colon < 1) return false;

                string name = line.Substring(0, colon).TrimEnd();
                foreach (char c in name)
                {
                    if (c <= 32 || c >= 127) return false;
                }

                if (String.Equals(name, "From", StringComparison.OrdinalIgnoreCase)) hasFrom = true;
                else if (_TransportHeaders.Contains(name)) hasEvidence = true;
                else if (String.Equals(name, "Date", StringComparison.OrdinalIgnoreCase) && IsEmailDate(line.Substring(colon + 1))) hasEvidence = true;
            }

            return hasFrom && hasEvidence;
        }

        #endregion

        #region Private-Methods

        private static bool IsFieldNameByte(byte b)
        {
            return b > 32 && b < 127 && b != ':';
        }

        private static bool IsEmailDate(string value)
        {
            // For example "Tue, 3 Mar 2026 10:15:00 -0800"; the numeric or GMT zone distinguishes it from a typed memo date
            string[] parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int index = parts.Length > 0 && parts[0].EndsWith(',') ? 1 : 0;
            if (parts.Length < index + 5) return false;

            return Int32.TryParse(parts[index], NumberStyles.None, CultureInfo.InvariantCulture, out _)
                && parts[index + 1].Length == 3
                && parts[index + 3].Contains(':')
                && (parts[index + 4].StartsWith('+') || parts[index + 4].StartsWith('-') || parts[index + 4] == "GMT" || parts[index + 4] == "UT");
        }

        #endregion
    }
}
