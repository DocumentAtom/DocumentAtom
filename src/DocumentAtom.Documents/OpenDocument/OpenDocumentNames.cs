namespace DocumentAtom.Documents.OpenDocument
{
    using System.Xml.Linq;

    /// <summary>
    /// XML namespaces used by OpenDocument files.
    /// </summary>
    internal static class OpenDocumentNames
    {
        #region Public-Members

        public static XNamespace Office { get; } = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";

        public static XNamespace Text { get; } = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

        public static XNamespace Table { get; } = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";

        public static XNamespace Draw { get; } = "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0";

        public static XNamespace Style { get; } = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";

        public static XNamespace Presentation { get; } = "urn:oasis:names:tc:opendocument:xmlns:presentation:1.0";

        public static XNamespace Meta { get; } = "urn:oasis:names:tc:opendocument:xmlns:meta:1.0";

        public static XNamespace DublinCore { get; } = "http://purl.org/dc/elements/1.1/";

        public static XNamespace XLink { get; } = "http://www.w3.org/1999/xlink";

        #endregion
    }
}
