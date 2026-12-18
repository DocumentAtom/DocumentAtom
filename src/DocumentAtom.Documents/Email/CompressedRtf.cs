namespace DocumentAtom.Documents.Email
{
    using System;
    using System.Buffers.Binary;
    using System.IO;
    using System.Text;

    /// <summary>
    /// Decompresses the rich text bodies of Outlook messages, as described by MS-OXRTFCP.
    /// </summary>
    internal static class CompressedRtf
    {
        #region Private-Members

        private static readonly uint _Compressed = 0x75465A4C;
        private static readonly uint _Uncompressed = 0x414C454D;
        private static readonly int _HeaderSize = 16;
        private static readonly int _DictionarySize = 4096;
        private static readonly string _InitialDictionary =
            "{\\rtf1\\ansi\\mac\\deff0\\deftab720{\\fonttbl;}{\\f0\\fnil \\froman \\fswiss \\fmodern \\fscript \\fdecor MS Sans SerifSymbolArialTimes New RomanCourier{\\colortbl\\red0\\green0\\blue0\r\n\\par \\pard\\plain\\f0\\fs20\\b\\i\\u\\tab\\tx";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Decompress data.
        /// Each input byte yields at most a few output bytes, so the output cannot be disproportionately large.
        /// </summary>
        /// <param name="data">Data.</param>
        /// <returns>Rich text.</returns>
        /// <exception cref="InvalidDataException">Thrown when the data is malformed.</exception>
        public static byte[] Decompress(byte[] data)
        {
            if (data.Length < _HeaderSize) throw new InvalidDataException("The rich text body is truncated.");

            uint type = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(8));
            if (type == _Uncompressed) return data.AsSpan(_HeaderSize).ToArray();
            if (type != _Compressed) throw new InvalidDataException("The rich text body uses an unknown compression type.");

            byte[] dictionary = new byte[_DictionarySize];
            int write = Encoding.ASCII.GetBytes(_InitialDictionary, dictionary);
            int index = _HeaderSize;

            using (MemoryStream output = new MemoryStream())
            {
                while (index < data.Length)
                {
                    int control = data[index++];

                    for (int bit = 0; bit < 8 && index < data.Length; bit++)
                    {
                        if ((control & (1 << bit)) == 0)
                        {
                            Write(output, dictionary, ref write, data[index++]);
                            continue;
                        }

                        if (index + 1 >= data.Length) return output.ToArray();

                        int token = (data[index] << 8) | data[index + 1];
                        index += 2;

                        int offset = token >> 4;
                        if (offset == write) return output.ToArray();

                        int length = (token & 0x0F) + 2;
                        for (int i = 0; i < length; i++) Write(output, dictionary, ref write, dictionary[(offset + i) % _DictionarySize]);
                    }
                }

                return output.ToArray();
            }
        }

        #endregion

        #region Private-Methods

        private static void Write(MemoryStream output, byte[] dictionary, ref int write, byte value)
        {
            output.WriteByte(value);
            dictionary[write] = value;
            write = (write + 1) % _DictionarySize;
        }

        #endregion
    }
}
