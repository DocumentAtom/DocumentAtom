namespace DocumentAtom.Documents.Email
{
    using System;
    using System.Buffers.Binary;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using DocumentAtom.Core.Ole;

    /// <summary>
    /// Reads Microsoft Outlook messages (MSG), as described by MS-OXMSG.
    /// </summary>
    internal static class MsgReader
    {
        #region Private-Members

        private static readonly string _PropertiesStream = "__properties_version1.0";
        private static readonly string _AttachmentPrefix = "__attach_version1.0_#";
        private static readonly string _RecipientPrefix = "__recip_version1.0_#";

        // Sizes of the header that precedes the entries of a property stream
        private static readonly int _RootHeaderSize = 32;
        private static readonly int _EmbeddedHeaderSize = 24;
        private static readonly int _ChildHeaderSize = 8;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a message.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>Message.</returns>
        /// <exception cref="InvalidDataException">Thrown when the data is not an Outlook message.</exception>
        public static EmailContent Read(byte[] data)
        {
            OleCompoundFile file = new OleCompoundFile(data);
            if (file.Root.Find(_PropertiesStream) == null) throw new InvalidDataException("The file is not an Outlook message.");

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return ReadMessage(file, file.Root, _RootHeaderSize);
        }

        #endregion

        #region Private-Methods

        private static EmailContent ReadMessage(OleCompoundFile file, OleEntry storage, int headerSize)
        {
            Dictionary<ushort, long> properties = ReadProperties(file, storage, headerSize);
            Encoding encoding = GetEncoding(properties, 0x3FFD) ?? GetEncoding(properties, 0x3FDE) ?? Encoding.Latin1;

            EmailContent ret = new EmailContent
            {
                Subject = ReadString(file, storage, 0x0037, encoding),
                From = FormatAddress(
                    ReadString(file, storage, 0x0042, encoding) ?? ReadString(file, storage, 0x0C1A, encoding),
                    ReadString(file, storage, 0x5D02, encoding) ?? ReadString(file, storage, 0x5D01, encoding)
                        ?? ReadString(file, storage, 0x0065, encoding) ?? ReadString(file, storage, 0x0C1F, encoding)),
                To = ReadRecipients(file, storage, 1, encoding) ?? ReadString(file, storage, 0x0E04, encoding),
                Cc = ReadRecipients(file, storage, 2, encoding) ?? ReadString(file, storage, 0x0E03, encoding),
                Date = GetDate(properties, 0x0039) ?? GetDate(properties, 0x0E06),
                MessageId = TrimId(ReadString(file, storage, 0x1035, encoding)),
                InReplyTo = TrimId(ReadString(file, storage, 0x1042, encoding)),
                References = ReadReferences(ReadString(file, storage, 0x1039, encoding))
            };

            EmailBody body = new EmailBody
            {
                Text = ReadString(file, storage, 0x1000, encoding),
                Html = ReadHtml(file, storage, properties, encoding)
            };

            if (String.IsNullOrWhiteSpace(body.Text) && String.IsNullOrWhiteSpace(body.Html))
            {
                byte[]? compressed = ReadBinary(file, storage, 0x1009);
                if (compressed != null) body.Rtf = CompressedRtf.Decompress(compressed);
            }

            ret.Bodies.Add(body);

            foreach (OleEntry attachment in storage.Children.Where(c => c.IsStorage && c.Name.StartsWith(_AttachmentPrefix, StringComparison.OrdinalIgnoreCase)))
            {
                ret.Attachments.Add(ReadAttachment(file, attachment, encoding));
            }

            return ret;
        }

        private static EmailAttachment ReadAttachment(OleCompoundFile file, OleEntry storage, Encoding encoding)
        {
            string? name = ReadString(file, storage, 0x3707, encoding)
                ?? ReadString(file, storage, 0x3704, encoding)
                ?? ReadString(file, storage, 0x3001, encoding);

            EmailAttachment ret = new EmailAttachment
            {
                Name = String.IsNullOrWhiteSpace(name) ? "attachment" : name,
                ContentType = ReadString(file, storage, 0x370E, encoding)
            };

            OleEntry? embedded = storage.Find("__substg1.0_3701000D");
            if (embedded != null && embedded.IsStorage && embedded.Find(_PropertiesStream) != null)
                ret.ReadMessage = () => ReadMessage(file, embedded, _EmbeddedHeaderSize);
            else
                ret.ReadData = () => ReadBinary(file, storage, 0x3701) ?? throw new InvalidDataException("The attachment is not stored in the message.");

            return ret;
        }

        private static string? ReadRecipients(OleCompoundFile file, OleEntry storage, int type, Encoding encoding)
        {
            List<string> recipients = new List<string>();

            foreach (OleEntry recipient in storage.Children.Where(c => c.IsStorage && c.Name.StartsWith(_RecipientPrefix, StringComparison.OrdinalIgnoreCase)))
            {
                // The upper bits of the recipient type are flags
                Dictionary<ushort, long> properties = ReadProperties(file, recipient, _ChildHeaderSize);
                if (!properties.TryGetValue(0x0C15, out long value) || (value & 0x0F) != type) continue;

                string? address = FormatAddress(
                    ReadString(file, recipient, 0x3001, encoding),
                    ReadString(file, recipient, 0x39FE, encoding) ?? ReadString(file, recipient, 0x3003, encoding));

                if (address != null) recipients.Add(address);
            }

            return recipients.Count > 0 ? String.Join(", ", recipients) : null;
        }

        private static string? FormatAddress(string? name, string? address)
        {
            // Addresses within an Exchange organization are directory paths rather than email addresses
            if (String.IsNullOrWhiteSpace(address) || !address.Contains('@')) address = null;
            if (String.IsNullOrWhiteSpace(name) || name == address) return address;
            if (address == null) return name;

            return name.IndexOfAny(new char[] { ',', ';', '<', '>', '"' }) >= 0
                ? "\"" + name.Replace("\"", "'") + "\" <" + address + ">"
                : name + " <" + address + ">";
        }

        private static string? TrimId(string? value)
        {
            // The EML reader omits the angle brackets as well
            return value?.Trim().TrimStart('<').TrimEnd('>');
        }

        private static string? ReadReferences(string? value)
        {
            if (value == null) return null;
            return String.Join(" ", value.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(TrimId));
        }

        private static Dictionary<ushort, long> ReadProperties(OleCompoundFile file, OleEntry storage, int headerSize)
        {
            Dictionary<ushort, long> ret = new Dictionary<ushort, long>();
            OleEntry? entry = storage.Find(_PropertiesStream);
            if (entry == null || entry.IsStorage) return ret;

            byte[] data = file.ReadStream(entry);
            for (int i = headerSize; i + 16 <= data.Length; i += 16)
            {
                // Each entry holds the property type, identifier, flags, and either a value or the size of a value stored elsewhere
                ushort type = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i));
                ushort id = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(i + 2));

                if (type == 0x0003) ret[id] = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(i + 8));
                else if (type == 0x0040) ret[id] = BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(i + 8));
            }

            return ret;
        }

        private static DateTimeOffset? GetDate(Dictionary<ushort, long> properties, ushort id)
        {
            if (!properties.TryGetValue(id, out long value) || value <= 0 || value > DateTime.MaxValue.ToFileTimeUtc()) return null;
            return new DateTimeOffset(DateTime.FromFileTimeUtc(value));
        }

        private static Encoding? GetEncoding(Dictionary<ushort, long> properties, ushort id)
        {
            if (!properties.TryGetValue(id, out long codePage) || codePage <= 0 || codePage > 65535) return null;

            try
            {
                return Encoding.GetEncoding((int)codePage);
            }
            catch (Exception e) when (e is ArgumentException || e is NotSupportedException)
            {
                return null;
            }
        }

        private static string? ReadString(OleCompoundFile file, OleEntry storage, ushort id, Encoding encoding)
        {
            byte[]? unicode = ReadValue(file, storage, id, "001F");
            string? ret = unicode != null ? Encoding.Unicode.GetString(unicode) : null;

            if (ret == null)
            {
                byte[]? ansi = ReadValue(file, storage, id, "001E");
                if (ansi != null) ret = encoding.GetString(ansi);
            }

            ret = ret?.TrimEnd('\0');
            return String.IsNullOrWhiteSpace(ret) ? null : ret;
        }

        private static string? ReadHtml(OleCompoundFile file, OleEntry storage, Dictionary<ushort, long> properties, Encoding encoding)
        {
            byte[]? data = ReadBinary(file, storage, 0x1013);
            if (data == null) return ReadString(file, storage, 0x1013, encoding);

            // Binary HTML is in the code page of the original message, unless it has a byte order mark
            using (StreamReader reader = new StreamReader(new MemoryStream(data), GetEncoding(properties, 0x3FDE) ?? encoding, true))
            {
                return reader.ReadToEnd().TrimEnd('\0');
            }
        }

        private static byte[]? ReadBinary(OleCompoundFile file, OleEntry storage, ushort id)
        {
            return ReadValue(file, storage, id, "0102");
        }

        private static byte[]? ReadValue(OleCompoundFile file, OleEntry storage, ushort id, string type)
        {
            OleEntry? entry = storage.Find("__substg1.0_" + id.ToString("X4", CultureInfo.InvariantCulture) + type);
            return entry == null || entry.IsStorage ? null : file.ReadStream(entry);
        }

        #endregion
    }
}
