namespace DocumentAtom.Core.Helpers
{
    using System;
    using System.IO;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>
    /// XML parsing for documents from untrusted sources.
    /// External resources are never resolved, DTDs are skipped so entities cannot expand, and nesting depth is bounded.
    /// </summary>
    internal static class UntrustedXmlHelper
    {
        #region Public-Members

        /// <summary>
        /// Maximum element nesting depth.  This bounds recursion in code that walks the parsed document.
        /// </summary>
        public static int MaxDepth { get; } = 256;

        /// <summary>
        /// Maximum size of an XML document, in bytes.  A parsed document occupies several times this much memory.
        /// </summary>
        public static int MaxBytes { get; } = 268435456;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Parse an XML document.
        /// </summary>
        /// <param name="data">XML data.</param>
        /// <param name="name">Name of the document, used in error messages.</param>
        /// <returns>XML document.</returns>
        /// <exception cref="InvalidDataException">Thrown when the XML is malformed or nested too deeply.</exception>
        public static XDocument Parse(byte[] data, string name)
        {
            ArgumentNullException.ThrowIfNull(data);
            if (data.Length > MaxBytes) throw new InvalidDataException("The XML in " + name + " exceeds the limit of " + MaxBytes + " bytes.");

            try
            {
                using (MemoryStream depthStream = new MemoryStream(data))
                using (XmlReader depthReader = XmlReader.Create(depthStream, CreateSettings()))
                {
                    while (depthReader.Read())
                    {
                        if (depthReader.Depth > MaxDepth)
                            throw new InvalidDataException("The XML in " + name + " is nested more than " + MaxDepth + " levels deep.");
                    }
                }

                using (MemoryStream stream = new MemoryStream(data))
                using (XmlReader reader = XmlReader.Create(stream, CreateSettings()))
                {
                    return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
                }
            }
            catch (XmlException e)
            {
                throw new InvalidDataException("The XML in " + name + " is malformed: " + e.Message, e);
            }
        }

        #endregion

        #region Private-Methods

        private static XmlReaderSettings CreateSettings()
        {
            return new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Ignore,
                XmlResolver = null,
                MaxCharactersFromEntities = 1024,
                CloseInput = false
            };
        }

        #endregion
    }
}
