namespace DocumentAtom.Documents.RichText
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;

    /// <summary>
    /// Reads the information group of rich text documents.
    /// </summary>
    internal static class RtfInfoReader
    {
        #region Private-Members

        private static readonly Dictionary<string, string> _TextProperties = new Dictionary<string, string>
        {
            { "title", "title" },
            { "author", "author" },
            { "subject", "subject" },
            { "keywords", "keywords" },
            { "doccomm", "comments" },
            { "operator", "operator" }
        };

        private static readonly Dictionary<string, string> _TimeProperties = new Dictionary<string, string>
        {
            { "creatim", "createTime" },
            { "revtim", "revisionTime" }
        };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read the information group.
        /// </summary>
        /// <param name="rtf">Rich text, decoded such that each character holds one byte.</param>
        /// <returns>Property names and values.  Empty if the document has no information group.</returns>
        public static Dictionary<string, string> Read(string rtf)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();

            int index = FindControlWord(rtf, "{\\info");
            if (index < 0) return ret;

            Encoding encoding = GetEncoding(rtf);
            index += "{\\info".Length;

            while (index < rtf.Length && rtf[index] != '}')
            {
                if (rtf[index] != '{')
                {
                    index++;
                    continue;
                }

                int end = FindGroupEnd(rtf, index);
                ReadGroup(rtf.Substring(index + 1, end - index - 1), encoding, ret);
                index = end + 1;
            }

            return ret;
        }

        #endregion

        #region Private-Methods

        private static void ReadGroup(string group, Encoding encoding, Dictionary<string, string> properties)
        {
            if (group.StartsWith("\\*", StringComparison.Ordinal)) group = group.Substring(2);
            if (!group.StartsWith('\\')) return;

            int end = 1;
            while (end < group.Length && Char.IsAsciiLetter(group[end])) end++;

            string word = group.Substring(1, end - 1);
            string content = group.Substring(end);

            if (_TextProperties.TryGetValue(word, out string? name))
            {
                string text = Decode(content, encoding);
                if (text.Length > 0) properties.TryAdd(name, text);
            }
            else if (_TimeProperties.TryGetValue(word, out name))
            {
                string? time = ReadTime(content);
                if (time != null) properties.TryAdd(name, time);
            }
        }

        private static int FindControlWord(string rtf, string word)
        {
            int index = rtf.IndexOf(word, StringComparison.Ordinal);
            while (index >= 0)
            {
                int next = index + word.Length;
                if (next >= rtf.Length || !Char.IsAsciiLetter(rtf[next])) return index;
                index = rtf.IndexOf(word, next, StringComparison.Ordinal);
            }

            return -1;
        }

        private static int FindGroupEnd(string rtf, int start)
        {
            int depth = 0;
            for (int i = start; i < rtf.Length; i++)
            {
                if (rtf[i] == '\\') i++;
                else if (rtf[i] == '{') depth++;
                else if (rtf[i] == '}' && --depth == 0) return i;
            }

            return rtf.Length;
        }

        private static Encoding GetEncoding(string rtf)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            int index = rtf.IndexOf("\\ansicpg", StringComparison.Ordinal);
            if (index >= 0 && ReadNumber(rtf, index + "\\ansicpg".Length, out int codePage, out _))
            {
                try
                {
                    return Encoding.GetEncoding(codePage);
                }
                catch (Exception e) when (e is ArgumentException || e is NotSupportedException)
                {
                    // Fall through to the default
                }
            }

            return Encoding.GetEncoding(1252);
        }

        private static string Decode(string content, Encoding encoding)
        {
            StringBuilder sb = new StringBuilder();
            List<byte> bytes = new List<byte>();
            int skip = 0;
            int substituteLength = 1;
            int index = content.StartsWith(' ') ? 1 : 0;

            while (index < content.Length)
            {
                char c = content[index++];

                if (c == '{' || c == '}' || c == '\r' || c == '\n') continue;

                if (c != '\\' || index >= content.Length)
                {
                    if (skip > 0) skip--;
                    else bytes.Add((byte)c);
                    continue;
                }

                c = content[index++];

                if (c == '\'' && index + 2 <= content.Length)
                {
                    bool valid = Byte.TryParse(content.AsSpan(index, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte value);
                    index += 2;
                    if (skip > 0) skip--;
                    else if (valid) bytes.Add(value);
                }
                else if (!Char.IsAsciiLetter(c))
                {
                    if (c == '\\' || c == '{' || c == '}') bytes.Add((byte)c);
                    else if (c == '~') bytes.Add((byte)' ');
                }
                else
                {
                    int start = index - 1;
                    while (index < content.Length && Char.IsAsciiLetter(content[index])) index++;
                    string word = content.Substring(start, index - start);
                    bool hasNumber = ReadNumber(content, index, out int number, out int end);
                    index = end;
                    if (index < content.Length && content[index] == ' ') index++;

                    if (word == "u" && hasNumber)
                    {
                        // A Unicode character is followed by a substitute for readers that do not support Unicode
                        Flush(sb, bytes, encoding);
                        sb.Append((char)(ushort)number);
                        skip = substituteLength;
                    }
                    else if (word == "uc" && hasNumber)
                    {
                        substituteLength = Math.Clamp(number, 0, 16);
                    }
                }
            }

            Flush(sb, bytes, encoding);
            return sb.ToString().Trim();
        }

        private static void Flush(StringBuilder sb, List<byte> bytes, Encoding encoding)
        {
            if (bytes.Count == 0) return;
            sb.Append(encoding.GetString(bytes.ToArray()));
            bytes.Clear();
        }

        private static string? ReadTime(string content)
        {
            int year = ReadField(content, "\\yr", 0);
            int month = ReadField(content, "\\mo", 1);
            int day = ReadField(content, "\\dy", 1);
            int hour = ReadField(content, "\\hr", 0);
            int minute = ReadField(content, "\\min", 0);
            int second = ReadField(content, "\\sec", 0);

            if (year < 1 || year > 9999 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)
                || hour < 0 || hour > 23 || minute < 0 || minute > 59 || second < 0 || second > 59) return null;

            return new DateTime(year, month, day, hour, minute, second).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static int ReadField(string content, string word, int defaultValue)
        {
            int index = content.IndexOf(word, StringComparison.Ordinal);
            return index >= 0 && ReadNumber(content, index + word.Length, out int value, out _) ? value : defaultValue;
        }

        private static bool ReadNumber(string text, int start, out int value, out int end)
        {
            end = start;
            if (end < text.Length && text[end] == '-') end++;
            while (end < text.Length && Char.IsAsciiDigit(text[end])) end++;
            return Int32.TryParse(text.AsSpan(start, end - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
        }

        #endregion
    }
}
